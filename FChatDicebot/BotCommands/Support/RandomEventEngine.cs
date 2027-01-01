using FChatDicebot.InteractionProcessors.Commitment;
using FChatDicebot.InteractionProcessors.Consequence;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace FChatDicebot.BotCommands.Support
{
    /// <summary>
    /// The whole engine behind the B12 ambient "random events" system. Holds the per-channel
    /// in-memory scheduler state, fires a seeded <see cref="RandomEvent"/> into an opted-in
    /// channel every several hours, validates <c>!random</c> responses (defeating snipers per
    /// the event's anti-snipe rule), resolves the winner(s), and grants the rolled outcome's
    /// rewards to existing profile stores (currency / title / training / corruption / purity /
    /// curse).
    ///
    /// Activity gating uses <b>arm-and-wait</b>: a fire that comes due while the room is quiet is
    /// NOT discarded (the original "skip + reschedule 6-8h" starved low-traffic channels that go
    /// silent for many hours — an event could go weeks without ever firing). Instead the channel
    /// is "armed" and holds its due slot until the next human message, then fires a small random
    /// delay (0..<see cref="WakeDelayMaxMinutes"/>m) after that wake so it doesn't land on the
    /// exact first message. Only after a fire actually lands does the 6-8h cadence restart. A
    /// room that was already active when the fire came due fires immediately (there was no wake).
    ///
    /// Deliberately lives outside <c>FChatDicebot.BotCommands</c> so the reflection-based command
    /// loader in <c>BotCommandController</c> doesn't try to <c>Activator.CreateInstance</c> it.
    ///
    /// Profile reads/writes go through injected delegates (in production, MonDB; in tests, an
    /// in-memory dictionary) so the entire fire → respond → resolve → grant path is unit-testable
    /// away from BotMain and Mongo. Currency rewards go through their own atomic
    /// <c>changeCurrency</c> delegate (prod: <c>ChangeCurrency</c>'s <c>$inc</c>) rather than the
    /// whole-profile write, so granting a reward can't silently revert a concurrent balance
    /// change (wager payout, !work) that landed after this engine read the profile (B12-2).
    /// All in-memory state (active events, per-channel next-fire and
    /// last-activity timestamps, collected responders) is intentionally non-persistent and resets
    /// on restart — only the event definitions and granted rewards are durable.
    ///
    /// Thread-safety: the F-Chat receive thread (<c>!random</c>, activity) and the heartbeat thread
    /// (the scheduler tick) both touch this state, so every public entry point takes the single
    /// instance lock.
    /// </summary>
    public class RandomEventEngine
    {
        // ---- Tuning (owner-review defaults; see Random-Events.md "Open items") ----
        // Cadence: about one event per channel every 6-8 hours, with jitter.
        public const double IntervalMinHours = 6.0;
        public const double IntervalMaxHours = 8.0;
        // Activity gate: only fire into a channel that saw a human message this recently.
        public const int ActivityWindowMinutes = 15;
        // Arm-and-wait: when a fire comes due in a quiet room we don't discard the slot — we
        // "arm" the channel and fire shortly after the next human message instead. The post-wake
        // delay is a small random hold so the event doesn't land on the exact first message.
        // MUST stay strictly below ActivityWindowMinutes: a lone wake message has to still count
        // as "recent activity" when the delay elapses, or the fire would re-arm and never land.
        public const int WakeDelayMaxMinutes = 10;
        // Fallback response window when an event leaves responseWindowSeconds at 0.
        public const int DefaultResponseWindowSeconds = 60;

        public const string ResponseTypeNone = "none";
        public const string ResponseTypeKeyword = "keyword";
        public const string ResponseTypeChallenge = "challenge";

        public const string WinnerRuleFirstValid = "firstValid";
        public const string WinnerRuleAllInWindow = "allInWindow";
        public const string WinnerRuleNth = "nth";
        public const string WinnerRuleRandom = "random";

        // Identifier category the "keyword" anti-snipe word is drawn from when an event names no
        // wordCategories of its own, or names only categories that turn out to hold no words.
        public const string DefaultWordCategory = "monster";

        private readonly object _lock = new object();
        private readonly Random _rng;
        private readonly Func<string, Profile> _getProfile;
        private readonly Action<string, Profile> _setProfile;
        private readonly Func<int> _claimCollectibleSerial;
        private readonly Func<List<Profile>> _getCast;
        private readonly Action<string, string, int> _changeCurrency;
        private readonly Func<string, IEnumerable<string>> _getWordsInCategory;
        // Optional diagnostic sink (prod: Console + Utils.AddToLog; tests: capture list; may be
        // null). Used only for operator-facing scheduler diagnostics (quiet-arm, no-events) —
        // never for player-facing channel text.
        private readonly Action<string> _log;

        // Per-channel state (keys are lowercased channel ids).
        private readonly Dictionary<string, ActiveRandomEvent> _active = new Dictionary<string, ActiveRandomEvent>();
        private readonly Dictionary<string, DateTime> _nextFire = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, DateTime> _lastActivity = new Dictionary<string, DateTime>();
        // Channels whose fire came due while quiet and are now holding until the next message
        // (arm-and-wait). A channel leaves this set when it wakes (fire scheduled just past the
        // wake delay) — it never leaves on its own, so a room that stays silent stays armed.
        private readonly HashSet<string> _armed = new HashSet<string>();

        /// <param name="changeCurrency">Atomic (user, currencyKey, +amount) credit — prod wires
        /// MonDB.changeCurrency ($inc), tests an in-memory dictionary. Passing null falls back to
        /// mutating the currency on the loaded profile and persisting it with the whole-profile
        /// save (the pre-B12-2 behavior, kept only as a degraded mode for a caller that has no
        /// atomic path).</param>
        /// <param name="getWordsInCategory">Every identifier name in a category — the words a
        /// "keyword" event can ask for. Prod reads the Identifiers collection, tests a dictionary.
        /// Only called when a keyword event is actually firing.</param>
        /// <param name="claimCollectibleSerial">Claims the next collectible number. Without it,
        /// collectible rewards grant nothing.</param>
        /// <param name="getCast">Every NPC, for collectible rewards that come from one.</param>
        public RandomEventEngine(Func<string, Profile> getProfile, Action<string, Profile> setProfile,
            Action<string, string, int> changeCurrency, Func<string, IEnumerable<string>> getWordsInCategory,
            Random rng = null, Action<string> log = null, Func<int> claimCollectibleSerial = null,
            Func<List<Profile>> getCast = null)
        {
            _getProfile = getProfile;
            _setProfile = setProfile;
            _changeCurrency = changeCurrency;
            _getWordsInCategory = getWordsInCategory;
            _rng = rng ?? new Random();
            _log = log;
            _claimCollectibleSerial = claimCollectibleSerial;
            _getCast = getCast;
        }

        // ============================ Public entry points ============================

        /// <summary>Record that a human posted in a channel (drives the activity gate).</summary>
        public void RecordActivity(string channel, DateTime utcNow)
        {
            if (string.IsNullOrEmpty(channel)) return;
            lock (_lock)
            {
                _lastActivity[Key(channel)] = utcNow;
            }
        }

        /// <summary>
        /// Handle one <c>!random</c> from a resident. Returns what (if anything) to PM the
        /// responder and what (if anything) to announce publicly. An invalid response is nudged
        /// but does NOT consume the resident's shot (owner-chosen default) — the anti-snipe
        /// protection lives entirely in needing the right keyword/answer; a genuinely fast,
        /// correct response is never penalized just for being quick.
        /// </summary>
        public RandomResponseResult HandleRandom(string channel, string userName, string arg, DateTime utcNow)
        {
            lock (_lock)
            {
                string key = Key(channel);
                ActiveRandomEvent ae;
                if (!_active.TryGetValue(key, out ae) || ae.Resolved)
                    return RandomResponseResult.Reply(NoEventMessage);

                // keyword / challenge validation; a wrong arg is nudged without consuming the shot.
                if (!IsValidArg(ae, arg))
                    return RandomResponseResult.Reply(WrongArgMessage(ae));

                // One shot per resident per event.
                if (ae.Responders.Any(r => string.Equals(r, userName, StringComparison.OrdinalIgnoreCase)))
                    return RandomResponseResult.Reply(AlreadyRespondedMessage);

                ae.Responders.Add(userName);

                // firstValid resolves immediately on the first valid responder.
                if (IsRule(ae, WinnerRuleFirstValid))
                    return RandomResponseResult.Announce(ResolveLocked(key, ae, new List<string> { userName }));

                // nth resolves as soon as the N-th valid responder arrives.
                if (IsRule(ae, WinnerRuleNth) && ae.Responders.Count >= NthTarget(ae))
                    return RandomResponseResult.Announce(ResolveLocked(key, ae, null));

                // allInWindow / random / nth-not-yet: accept and wait for the window to close.
                return RandomResponseResult.Reply(AcceptedWaitMessage);
            }
        }

        /// <summary>
        /// One scheduler heartbeat for a single eligible channel. Seeds the first fire time,
        /// resolves an active event whose window has elapsed, and fires a new event when one is
        /// due and the channel is active. Returns the channel messages to post (0-2). The event
        /// list is loaded lazily so Mongo is only hit when an event is actually about to fire.
        /// </summary>
        public List<string> Tick(string channel, DateTime utcNow, Func<List<RandomEvent>> getEvents)
        {
            var output = new List<string>();
            lock (_lock)
            {
                string key = Key(channel);
                EnsureScheduledLocked(key, utcNow);

                // Resolve / time out any active event whose window has elapsed.
                ActiveRandomEvent ae;
                if (_active.TryGetValue(key, out ae) && !ae.Resolved && utcNow >= ae.WindowEndUtc)
                {
                    if (IsRule(ae, WinnerRuleFirstValid) && ae.Responders.Count == 0)
                    {
                        // firstValid that nobody won in time: close it out (next fire was already
                        // scheduled when this event fired).
                        _active.Remove(key);
                        output.Add(NoWinnerMessage(ae));
                    }
                    else
                    {
                        output.Add(ResolveLocked(key, ae, null));
                    }
                }

                // Fire a new event if one is due and none is active. The 6-8h cadence restarts
                // only when a fire actually lands, so resolution time and quiet stretches don't
                // shorten the gap between events.
                if (!_active.ContainsKey(key) && IsFireDueLocked(key, utcNow))
                {
                    if (IsChannelActiveLocked(key, utcNow))
                    {
                        if (_armed.Contains(key))
                        {
                            // The room just woke while we were holding this due slot. Push the
                            // fire a small random delay out (< the activity window) so it doesn't
                            // land on the exact first message; the next tick after the delay fires
                            // it normally. Don't load events or post yet.
                            _armed.Remove(key);
                            _nextFire[key] = utcNow.Add(RandomWakeDelay());
                        }
                        else
                        {
                            // Room was already active at maturity (or the post-wake delay has just
                            // elapsed): fire now.
                            List<RandomEvent> events = getEvents != null ? getEvents() : null;
                            ActiveRandomEvent fired = OpenEventLocked(key, channel, events, utcNow);
                            RescheduleLocked(key, utcNow);
                            if (fired != null)
                                output.Add(fired.AnnounceText);
                            else if (events == null || events.Count == 0)
                                Log("[random-events] " + channel + ": a fire came due in an active channel but no events are authored (RandomEvents collection is empty); nothing posted, rescheduled for the next interval.");
                        }
                    }
                    else
                    {
                        // Due, but the room is quiet: arm and hold the slot for the next human
                        // message rather than discarding it for another 6-8h (which starved
                        // low-traffic channels). Logged once, on the transition into armed.
                        if (_armed.Add(key))
                            Log("[random-events] " + channel + ": a fire is due but the channel has seen no activity in over " + ActivityWindowMinutes + "m; armed and holding until someone next posts.");
                    }
                }
            }
            return output;
        }

        // ============================ Test / inspection helpers ============================

        public bool HasActiveEvent(string channel)
        {
            lock (_lock) { return _active.ContainsKey(Key(channel)); }
        }

        public ActiveRandomEvent PeekActiveEvent(string channel)
        {
            lock (_lock)
            {
                ActiveRandomEvent ae;
                return _active.TryGetValue(Key(channel), out ae) ? ae : null;
            }
        }

        /// <summary>
        /// Test seam: open a specific event immediately, bypassing the weighted scheduler so a
        /// test can exercise validation / winner / resolution paths deterministically. Not used in
        /// production (the scheduler fires events via <see cref="Tick"/>).
        /// </summary>
        public ActiveRandomEvent ForceOpen(string channel, RandomEvent ev, DateTime utcNow)
        {
            lock (_lock)
            {
                return OpenEventLocked(Key(channel), channel, new List<RandomEvent> { ev }, utcNow);
            }
        }

        // ============================ Resolution ============================

        // Assumes the instance lock is held. Marks the event resolved, removes it from the active
        // map, grants the rolled outcome's rewards to each winner, and returns the public
        // announcement. The next fire was already scheduled when this event fired.
        //
        // Multi-winner support: an outcome's own resultText is expected to carry whatever flavor
        // applies to the winners it covers (via the {winners} placeholder - e.g. "{winners} are
        // now glowing purple."), rather than the engine bolting on a generic "joins in" line.
        // Reward grants are still per-winner (magnitudes are re-rolled per person), but winners
        // who end up with identical reward fragments are combined onto one line so identical
        // grants read as one clean sentence instead of a repeated line per person.
        //
        // Outcome scope depends on whether the event authors any winner conditions:
        //   - no conditions anywhere -> ONE outcome is rolled and shared by every winner. This is
        //     the original behavior, preserved exactly for every event authored before conditions
        //     existed.
        //   - any condition present  -> the outcome is rolled PER WINNER among the outcomes that
        //     winner qualifies for, so the corrupted and the pure can be told apart. Winners are
        //     then grouped by the outcome they landed on, and each group gets its own header
        //     block (count agreement resolved against that group's size) followed by its own
        //     reward lines. A winner who qualifies for nothing is omitted from the announcement;
        //     authors are expected to keep one unconditional outcome as the catch-all.
        private string ResolveLocked(string key, ActiveRandomEvent ae, List<string> winnersOverride)
        {
            ae.Resolved = true;
            _active.Remove(key);

            List<string> winners = winnersOverride ?? ResolveWinners(ae.Event.winnerRule, NthTarget(ae), ae.Responders, _rng);
            if (winners == null || winners.Count == 0)
                return NoWinnerMessage(ae);

            bool perWinnerOutcome = EventConditionSupport.HasAnyConditions(ae.Event);
            EventOutcome sharedOutcome = perWinnerOutcome ? null : SelectOutcome(ae.Event, _rng);

            // Apply rewards per winner (each profile saved at most once) and collect their
            // fragments. Currency grants don't touch the loaded profile at all: they're
            // collected here and applied through the atomic _changeCurrency delegate AFTER
            // the whole-profile save, so the ReplaceOne can neither revert a concurrent
            // balance change nor overwrite our own credit - and a pure-currency outcome
            // (the common case) skips the whole-profile write entirely (B12-2).
            var fragmentsByWinner = new Dictionary<string, List<string>>();
            // Self-verbed rewards (currently just "invert") carry their own verb, so they can't
            // join the "receives" line and are rendered one per line instead.
            var predicatesByWinner = new Dictionary<string, List<string>>();
            // Keyed by outcome REFERENCE, so two structurally identical authored outcomes stay
            // distinct blocks rather than silently merging. Order preserves first-seen winner order.
            var outcomeOrder = new List<EventOutcome>();
            var winnersByOutcome = new Dictionary<EventOutcome, List<string>>();

            foreach (string winner in winners)
            {
                Profile p = _getProfile != null ? _getProfile(winner) : null;
                // Conditions are evaluated against the winner's state BEFORE this event grants
                // anything, so an outcome can gate on a stat it is itself about to move.
                EventOutcome outcome = perWinnerOutcome ? SelectOutcomeFor(ae.Event, p, _rng) : sharedOutcome;
                if (outcome == null)
                    continue;

                var fragments = new List<string>();
                var predicates = new List<string>();
                if (p != null && outcome.rewards != null)
                {
                    var currencyGrants = new List<KeyValuePair<string, int>>();
                    Action<string, int> creditCurrency = _changeCurrency == null
                        ? (Action<string, int>)null // degraded mode: mutate the profile in place
                        : (currencyKey, grantAmount) => currencyGrants.Add(new KeyValuePair<string, int>(currencyKey, grantAmount));

                    bool profileDirty = false;
                    foreach (EventReward reward in outcome.rewards)
                    {
                        int grantsBefore = currencyGrants.Count;
                        string frag = ApplyEventReward(p, reward, _rng, creditCurrency, _claimCollectibleSerial, _getCast);
                        if (string.IsNullOrEmpty(frag))
                            continue;
                        if (IsSelfVerbedReward(reward.type))
                            predicates.Add(frag);
                        else
                            fragments.Add(frag);
                        // A fragment that didn't add a deferred currency grant means the
                        // reward wrote to the profile document itself (title/training/
                        // corruption/purity/invert/curse/collectible - or currency in degraded mode).
                        if (currencyGrants.Count == grantsBefore)
                            profileDirty = true;
                    }

                    if (profileDirty && _setProfile != null)
                        _setProfile(winner, p);
                    foreach (var grant in currencyGrants)
                        _changeCurrency(winner, grant.Key, grant.Value);
                }

                fragmentsByWinner[winner] = fragments;
                predicatesByWinner[winner] = predicates;
                if (!winnersByOutcome.ContainsKey(outcome))
                {
                    winnersByOutcome[outcome] = new List<string>();
                    outcomeOrder.Add(outcome);
                }
                winnersByOutcome[outcome].Add(winner);
            }

            // Nobody landed on an outcome at all - either the event authors none, or its
            // conditions excluded every winner. Announcing nothing after people responded reads
            // as the bot having broken, so close it out with the existing no-winner line.
            if (outcomeOrder.Count == 0)
            {
                Log("[random-events] " + ae.Channel + ": event " + (ae.Event.label ?? "(unlabeled)")
                    + " resolved with " + winners.Count + " winner(s) but no outcome applied to any of them"
                    + (perWinnerOutcome
                        ? " (every outcome was gated out by its conditions; author an unconditional catch-all outcome)"
                        : " (the event has no outcomes authored)")
                    + ".");
                return NoWinnerMessage(ae);
            }

            StringBuilder sb = new StringBuilder();
            foreach (EventOutcome outcome in outcomeOrder)
            {
                List<string> groupWinners = winnersByOutcome[outcome];

                // Count agreement resolves BEFORE the names go in: winner tags are spliced in as
                // [user]Name[/user], and doing the alternation first means the resolver never has
                // to reason about what a name might contain. It agrees with THIS block's winner
                // count, not the event's total, so a per-winner split still reads grammatically.
                string header = SubstituteWinners(
                    ResolveCountAgreement(outcome.resultText, groupWinners.Count), groupWinners);
                if (!string.IsNullOrEmpty(header))
                {
                    if (sb.Length > 0) sb.Append("\n");
                    sb.Append(header);
                }

                // Group winners with identical reward fragments (in first-seen order) into one
                // line each. A winner with no reward at all gets no line - the header already
                // covers the flavor for everyone via {winners}. Grouping is scoped to this
                // outcome block so winners under different headers never merge onto one line.
                var groups = new List<WinnerGroup>();
                foreach (string winner in groupWinners)
                {
                    List<string> fragments = fragmentsByWinner[winner];
                    List<string> predicates = predicatesByWinner[winner];
                    if (fragments.Count == 0 && predicates.Count == 0) continue;

                    WinnerGroup existing = groups.FirstOrDefault(g =>
                        g.Fragments.SequenceEqual(fragments) && g.Predicates.SequenceEqual(predicates));
                    if (existing != null)
                        existing.Names.Add(winner);
                    else
                        groups.Add(new WinnerGroup
                        {
                            Fragments = fragments,
                            Predicates = predicates,
                            Names = new List<string> { winner },
                        });
                }

                foreach (WinnerGroup group in groups)
                {
                    List<string> tags = group.Names.Select(n => "[user]" + n + "[/user]").ToList();
                    if (group.Fragments.Count > 0)
                    {
                        string verb = tags.Count > 1 ? " receive " : " receives ";
                        if (sb.Length > 0) sb.Append("\n");
                        sb.Append(JoinWithAnd(tags) + verb + JoinWithAnd(group.Fragments) + "!");
                    }
                    // Self-verbed rewards each get their own line - they already read as a
                    // complete sentence about the winner, so joining them with "and" onto the
                    // receives line would produce two verbs in one clause.
                    foreach (string predicate in group.Predicates)
                    {
                        if (sb.Length > 0) sb.Append("\n");
                        sb.Append(JoinWithAnd(tags) + " " + ResolveCountAgreement(predicate, tags.Count) + "!");
                    }
                }
            }

            return sb.ToString();
        }

        private class WinnerGroup
        {
            public List<string> Fragments;   // noun phrases, joined onto one "receives" line
            public List<string> Predicates;  // self-verbed, one line each
            public List<string> Names;
        }

        // ============================ Firing / materialization ============================

        // Assumes the instance lock is held. Picks an event by weight, materializes the
        // per-fire anti-snipe state, stores it active, and returns it (null if there are no events,
        // or if a keyword event has no word to ask for).
        private ActiveRandomEvent OpenEventLocked(string key, string channel, List<RandomEvent> events, DateTime utcNow)
        {
            RandomEvent chosen = SelectByWeight(events, _rng);
            if (chosen == null) return null;

            int windowSeconds = chosen.responseWindowSeconds > 0 ? chosen.responseWindowSeconds : DefaultResponseWindowSeconds;
            var ae = new ActiveRandomEvent
            {
                Event = chosen,
                Channel = channel,
                FiredAtUtc = utcNow,
                WindowEndUtc = utcNow.AddSeconds(windowSeconds),
            };

            string template = chosen.announceText ?? "";
            string announce;
            string type = (chosen.responseType ?? ResponseTypeNone).ToLowerInvariant();
            switch (type)
            {
                case ResponseTypeKeyword:
                    ae.Keyword = PickKeyword(chosen);
                    if (ae.Keyword == null)
                    {
                        Log("[random-events] " + channel + ": skipped \"" + chosen.label + "\" because no words were found in its categories or in \"" + DefaultWordCategory + "\".");
                        return null;
                    }
                    announce = Substitute(template, ae.Keyword, "", windowSeconds);
                    // Check whether the *template* actually used the {keyword} placeholder
                    // (B12-4), not whether the substituted output happens to contain the
                    // keyword string — the announce text's unrelated flavor wording could
                    // coincidentally contain the same word (or a case-different form of it,
                    // since this used to be a case-sensitive Contains), silently suppressing
                    // the "Quick, !random X" instruction players need to see to participate.
                    if (!template.Contains("{keyword}"))
                        announce += "\n[sub]Quick, [b]!random " + ae.Keyword + "[/b] to take part![/sub]";
                    break;
                case ResponseTypeChallenge:
                    string problem;
                    GenerateChallenge(_rng, out problem, out string answer);
                    ae.ChallengeAnswer = answer;
                    announce = Substitute(template, "", problem, windowSeconds);
                    if (!template.Contains("{challenge}"))
                        announce += "\n[sub]Quick, [b]!random " + problem + " = ?[/b] to take part![/sub]";
                    break;
                default:
                    announce = Substitute(template, "", "", windowSeconds);
                    break;
            }

            ae.AnnounceText = announce;
            _active[key] = ae;
            return ae;
        }

        // The word a keyword event asks for: any identifier across the event's wordCategories,
        // falling back to DefaultWordCategory. Null when neither holds a single word.
        private string PickKeyword(RandomEvent ev)
        {
            List<string> words = WordsIn(ev.wordCategories);
            if (words.Count == 0)
                words = WordsIn(new[] { DefaultWordCategory });
            return words.Count == 0 ? null : words[_rng.Next(words.Count)];
        }

        // Distinct, so a word sitting in two of the event's categories isn't twice as likely.
        private List<string> WordsIn(IEnumerable<string> categories)
        {
            if (categories == null || _getWordsInCategory == null) return new List<string>();
            return categories
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .SelectMany(c => _getWordsInCategory(c.Trim().ToLowerInvariant()) ?? Enumerable.Empty<string>())
                .Where(w => !string.IsNullOrWhiteSpace(w))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // ============================ Scheduling (lock-held) ============================

        private void EnsureScheduledLocked(string key, DateTime utcNow)
        {
            if (!_nextFire.ContainsKey(key))
                _nextFire[key] = utcNow.Add(RandomInterval());
        }

        private void RescheduleLocked(string key, DateTime utcNow)
        {
            _nextFire[key] = utcNow.Add(RandomInterval());
        }

        private bool IsFireDueLocked(string key, DateTime utcNow)
        {
            DateTime when;
            return _nextFire.TryGetValue(key, out when) && utcNow >= when;
        }

        private bool IsChannelActiveLocked(string key, DateTime utcNow)
        {
            DateTime when;
            return _lastActivity.TryGetValue(key, out when)
                && (utcNow - when) <= TimeSpan.FromMinutes(ActivityWindowMinutes);
        }

        private TimeSpan RandomInterval()
        {
            double hours = IntervalMinHours + _rng.NextDouble() * (IntervalMaxHours - IntervalMinHours);
            return TimeSpan.FromHours(hours);
        }

        // Post-wake hold before an armed channel actually fires: 0..WakeDelayMaxMinutes, kept
        // below the activity window so a single wake message still counts as "active" when it
        // elapses (see WakeDelayMaxMinutes).
        private TimeSpan RandomWakeDelay()
        {
            return TimeSpan.FromMinutes(_rng.NextDouble() * WakeDelayMaxMinutes);
        }

        // ============================ Pure helpers (unit-tested directly) ============================

        /// <summary>Weighted pick over candidate events; null if the list is empty.</summary>
        public static RandomEvent SelectByWeight(List<RandomEvent> events, Random rng)
        {
            if (events == null || events.Count == 0) return null;
            if (events.Count == 1) return events[0];

            int total = events.Sum(e => Math.Max(0, e.weight));
            if (total <= 0) return events[rng.Next(events.Count)]; // all weightless => uniform

            int pick = rng.Next(0, total);
            foreach (RandomEvent e in events)
            {
                pick -= Math.Max(0, e.weight);
                if (pick < 0) return e;
            }
            return events[events.Count - 1];
        }

        /// <summary>Weighted pick over an event's outcomes; null if it has none.</summary>
        public static EventOutcome SelectOutcome(RandomEvent ev, Random rng)
        {
            if (ev == null) return null;
            return SelectFromOutcomes(ev.outcomes, rng);
        }

        /// <summary>
        /// Weighted pick over the outcomes this particular winner is eligible for. An event with
        /// no authored conditions short-circuits to the plain whole-list pick, so the conditional
        /// path costs nothing for the events that don't use it. Null when the winner qualifies for
        /// nothing (the caller omits them from the announcement).
        /// </summary>
        public static EventOutcome SelectOutcomeFor(RandomEvent ev, Profile profile, Random rng)
        {
            if (ev == null || ev.outcomes == null || ev.outcomes.Count == 0) return null;
            if (!EventConditionSupport.HasAnyConditions(ev)) return SelectFromOutcomes(ev.outcomes, rng);
            return SelectFromOutcomes(EventConditionSupport.EligibleOutcomes(ev, profile), rng);
        }

        /// <summary>Shared weighted roll used by both selection entry points.</summary>
        private static EventOutcome SelectFromOutcomes(List<EventOutcome> outcomes, Random rng)
        {
            if (outcomes == null || outcomes.Count == 0) return null;
            if (outcomes.Count == 1) return outcomes[0];

            int total = outcomes.Sum(o => Math.Max(0, o.weight));
            if (total <= 0) return outcomes[rng.Next(outcomes.Count)];

            int pick = rng.Next(0, total);
            foreach (EventOutcome o in outcomes)
            {
                pick -= Math.Max(0, o.weight);
                if (pick < 0) return o;
            }
            return outcomes[outcomes.Count - 1];
        }

        /// <summary>
        /// Resolve the winner list from the collected (ordered, deduped) responders per the rule.
        /// Pure — used by both the immediate firstValid path and the window-close path.
        /// </summary>
        public static List<string> ResolveWinners(string winnerRule, int nthTarget, List<string> responders, Random rng)
        {
            var empty = new List<string>();
            if (responders == null || responders.Count == 0) return empty;

            string rule = (winnerRule ?? WinnerRuleFirstValid).ToLowerInvariant();
            switch (rule)
            {
                case "allinwindow":
                    return new List<string>(responders);
                case "nth":
                    int n = Math.Max(1, nthTarget);
                    return responders.Count >= n ? new List<string> { responders[n - 1] } : empty;
                case "random":
                    return new List<string> { responders[rng.Next(responders.Count)] };
                case "firstvalid":
                default:
                    return new List<string> { responders[0] };
            }
        }

        /// <summary>Inclusive roll in [min, max]; tolerant of an inverted or degenerate range.</summary>
        public static int RollAmount(int min, int max, Random rng)
        {
            if (max < min) { int t = min; min = max; max = t; }
            if (max == min) return min;
            return rng.Next(min, max + 1); // +1: Random.Next upper bound is exclusive
        }

        /// <summary>
        /// Apply one reward to a profile in place and return a short human fragment describing it
        /// (or "" when nothing was granted — e.g. a maxed training, an unknown curse, or "none").
        /// Each branch reuses the same store the corresponding interaction writes to; corruption
        /// and curse are system-granted here, intentionally bypassing the consent flow (the player
        /// opted in by responding). Pure save-free: the caller persists the profile once after all
        /// rewards apply.
        ///
        /// The currency branch is the exception (B12-2): when <paramref name="creditCurrency"/>
        /// is supplied, the rolled amount is handed to it instead of being written onto the
        /// profile, so the caller can grant it atomically ($inc) and keep it out of the
        /// whole-profile save. A null sink falls back to the in-place mutation.
        /// </summary>
        public static string ApplyEventReward(Profile profile, EventReward reward, Random rng,
            Action<string, int> creditCurrency = null, Func<int> claimCollectibleSerial = null,
            Func<List<Profile>> getCast = null)
        {
            if (profile == null || reward == null) return "";
            string type = (reward.type ?? ResponseTypeNone).ToLowerInvariant();
            int amount = RollAmount(reward.min, reward.max, rng);

            switch (type)
            {
                case "currency":
                    if (string.IsNullOrEmpty(reward.key) || amount <= 0) return "";
                    if (creditCurrency != null)
                    {
                        creditCurrency(reward.key, amount);
                    }
                    else
                    {
                        if (profile.currencies == null) profile.currencies = new Dictionary<string, int>();
                        if (profile.currencies.ContainsKey(reward.key)) profile.currencies[reward.key] += amount;
                        else profile.currencies[reward.key] = amount;
                    }
                    return "[b]" + amount + " " + reward.key + "[/b]";

                case "title":
                    if (string.IsNullOrEmpty(reward.key)) return "";
                    if (profile.titles == null) profile.titles = new List<Title>();
                    bool alreadyHas = profile.titles.Any(t =>
                        t.IsSystemTitle && string.Equals(t.titleText, reward.key, StringComparison.OrdinalIgnoreCase));
                    if (alreadyHas) return "";
                    profile.titles.Add(new Title { titleText = reward.key, givenBy = "Chateau", grantedTime = DateTime.UtcNow });
                    return "the title ·" + reward.key + "·";

                case "training":
                    if (string.IsNullOrEmpty(reward.key) || amount <= 0) return "";
                    if (profile.trainings == null) profile.trainings = new Dictionary<string, int>();
                    int current = profile.trainings.ContainsKey(reward.key) ? profile.trainings[reward.key] : 0;
                    int capped = Math.Min(TrainProcessor.LevelCap, Math.Max(0, current + amount));
                    int gained = capped - current;
                    profile.trainings[reward.key] = capped;
                    if (gained <= 0) return "";
                    return "[b]" + gained + "[/b] " + reward.key + " training";

                case "corruption":
                    // Negative on the signed axis = corruption (see CorruptionProcessor).
                    if (amount <= 0) return "";
                    WriteCorruption(profile, CorruptionProcessor.ReadCorruption(profile) - amount);
                    return "[b]" + amount + "[/b] corruption";

                case "purity":
                    // Positive on the signed axis = purity.
                    if (amount <= 0) return "";
                    WriteCorruption(profile, CorruptionProcessor.ReadCorruption(profile) + amount);
                    return "[b]" + amount + "[/b] purity";

                case "invert":
                    // Mirror the whole signed axis: a deeply corrupted resident comes out equally
                    // pure and vice versa. min/max/key are unused - this is always the full flip,
                    // which is what makes it legible as a rare event payoff (and why it dwarfs the
                    // per-day magnitude quota that gates player-driven !corrupt / !purify).
                    {
                        int before = CorruptionProcessor.ReadCorruption(profile);
                        // Nothing to mirror at dead neutral: no write, no fragment, so the winner
                        // simply gets no reward line and the outcome text still covers them.
                        if (before == 0) return "";
                        // Only reachable from a hand-edited characteristic; Math.Abs would throw.
                        if (before == int.MinValue) return "";
                        WriteCorruption(profile, -before);
                        int magnitude = Math.Abs(before);
                        string had = before < 0 ? "corruption" : "purity";
                        string now = before < 0 ? "purity" : "corruption";
                        // A whole predicate rather than a noun phrase - see IsSelfVerbedReward.
                        // The {has|have} alternation is resolved against the line's winner count
                        // by the same ResolveCountAgreement that handles authored resultText.
                        return "now {has|have} [b]" + magnitude + " " + now + "[/b], inverted from [b]"
                            + magnitude + " " + had + "[/b]";
                    }

                case "curse":
                    if (string.IsNullOrEmpty(reward.key) || !CurseProcessor.CatalogMap.ContainsKey(reward.key)) return "";
                    List<CurseInstance> curses = CurseInstance.LoadAll(profile);
                    if (curses.Any(c => string.Equals(c.Curse, reward.key, StringComparison.OrdinalIgnoreCase))) return "";
                    curses.Add(new CurseInstance { Curse = reward.key, AppliedBy = "Chateau", AppliedAt = DateTime.UtcNow });
                    CurseInstance.SaveAll(profile, curses);
                    return "the [b]" + reward.key + "[/b] curse";

                case "collectible":
                    if (StatuetteCarry.IsReward(reward.key))
                    {
                        if (StatuetteCarry.IsCarrying(profile, DateTime.UtcNow)) return "";
                        StatuetteCarry.Refill(profile);
                        return "[b]a statuette in their own likeness[/b] to give away";
                    }
                    ChateauCollectible.Drop drop = ChateauCollectible.Find(reward.key, reward.npc, null, profile, getCast, rng);
                    if (drop == null || claimCollectibleSerial == null) return "";
                    return "[b]" + drop.Noun + " (" + StoriedItem.Label(drop.AddTo(profile, claimCollectibleSerial()).serial) + ")[/b]";

                default: // "none" and anything unrecognized: flavor only, no write.
                    return "";
            }
        }

        /// <summary>
        /// Whether this reward type's fragment is a whole predicate ("now {has|have} X, inverted
        /// from Y") instead of a noun phrase the engine can hang off its shared "receives" verb.
        ///
        /// Every other reward is something a winner *receives*, so they compose onto one line:
        /// "Alice receives 5 rosequartz and the title Lucky!". An inversion is not received - it
        /// happens to what the winner already had - so it carries its own verb and gets its own
        /// line. Keeping the distinction here (rather than sniffing the fragment text) means the
        /// two line shapes stay explicit and a future self-verbed reward is one entry away.
        /// </summary>
        public static bool IsSelfVerbedReward(string type)
        {
            return string.Equals((type ?? "").Trim(), "invert", StringComparison.OrdinalIgnoreCase);
        }

        public bool IsValidArg(ActiveRandomEvent ae, string arg)
        {
            if (ae == null) return false;
            string type = (ae.Event.responseType ?? ResponseTypeNone).ToLowerInvariant();
            string trimmed = (arg ?? "").Trim();
            switch (type)
            {
                case ResponseTypeKeyword:
                    // Spaces are ignored: identifiers are run together ("darkangel"), and a
                    // resident who types it as two words has still clearly read the prompt.
                    return string.Equals(WithoutSpaces(trimmed), WithoutSpaces(ae.Keyword), StringComparison.OrdinalIgnoreCase);
                case ResponseTypeChallenge:
                    return string.Equals(trimmed, ae.ChallengeAnswer, StringComparison.OrdinalIgnoreCase);
                default: // "none" ignores the arg entirely
                    return true;
            }
        }

        // ============================ Small private helpers ============================

        private static void WriteCorruption(Profile profile, int value)
        {
            if (profile.characteristics == null) profile.characteristics = new Dictionary<string, string>();
            profile.characteristics[CorruptionProcessor.CorruptionCharacteristicKey] = value.ToString();
        }

        private static string WithoutSpaces(string text)
        {
            return (text ?? "").Replace(" ", "");
        }

        private static void GenerateChallenge(Random rng, out string problem, out string answer)
        {
            int a = rng.Next(2, 10);
            int b = rng.Next(2, 10);
            problem = a + " + " + b;
            answer = (a + b).ToString();
        }

        private static string Substitute(string template, string keyword, string challenge, int windowSeconds)
        {
            if (string.IsNullOrEmpty(template)) return template ?? "";
            return template
                .Replace("{keyword}", keyword ?? "")
                .Replace("{challenge}", challenge ?? "")
                .Replace("{window}", windowSeconds.ToString())
                .Replace("{seconds}", windowSeconds.ToString());
        }

        private static string JoinWithAnd(List<string> parts)
        {
            if (parts == null || parts.Count == 0) return "";
            if (parts.Count == 1) return parts[0];
            if (parts.Count == 2) return parts[0] + " and " + parts[1];
            return string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[parts.Count - 1];
        }

        /// <summary>
        /// Resolve <c>{singular|plural}</c> alternations in an outcome's result text against the
        /// number of winners: one winner takes the left branch, any other count takes the right.
        /// This is what lets an <c>allInWindow</c> outcome — the only rule whose winner count
        /// varies — be authored for a crowd and still read correctly when one person wins, instead
        /// of "Fia are all officially cuties".
        ///
        /// A <c>{…}</c> containing no <c>|</c> is passed through completely untouched. That is
        /// load-bearing: it is what makes every string authored before this existed safe, and it
        /// is why <c>{winners}</c>, <c>{keyword}</c>, <c>{challenge}</c> and <c>{window}</c> are
        /// unaffected. There is no nesting and no escape mechanism — the first <c>|</c> separates,
        /// and a later one belongs to the plural branch verbatim. An unclosed <c>{</c> ends the
        /// scan and the remainder is copied as-is rather than swallowed.
        ///
        /// Zero winners takes the plural branch ("0 residents are"), which is defensive only:
        /// resultText is not used on the no-winner path.
        ///
        /// Pure. Applied to <c>resultText</c> only — announceText fires before anyone has
        /// responded, so there is no count for it to agree with.
        /// </summary>
        public static string ResolveCountAgreement(string template, int winnerCount)
        {
            if (string.IsNullOrEmpty(template)) return template ?? "";
            if (template.IndexOf('{') < 0) return template;

            bool singular = winnerCount == 1;
            var sb = new StringBuilder(template.Length);
            int i = 0;
            while (i < template.Length)
            {
                if (template[i] != '{')
                {
                    sb.Append(template[i]);
                    i++;
                    continue;
                }

                int close = template.IndexOf('}', i + 1);
                if (close < 0)
                {
                    // Unclosed brace — copy the rest verbatim. An author's typo should cost them
                    // a stray character, not the tail of their sentence.
                    sb.Append(template, i, template.Length - i);
                    break;
                }

                string inner = template.Substring(i + 1, close - i - 1);
                int pipe = inner.IndexOf('|');
                if (pipe < 0)
                {
                    // A plain placeholder, or something the author meant literally. Untouched.
                    sb.Append(template, i, close - i + 1);
                }
                else
                {
                    sb.Append(singular ? inner.Substring(0, pipe) : inner.Substring(pipe + 1));
                }
                i = close + 1;
            }
            return sb.ToString();
        }

        // Lets an outcome's resultText address every winner by name via a {winners} placeholder
        // (e.g. "{winners} {is|are} now glowing purple.") so multi-person flavor is authored
        // per-event rather than invented generically by the engine. A no-op when the placeholder
        // is absent. Count agreement is resolved by ResolveCountAgreement before this runs.
        private static string SubstituteWinners(string template, List<string> winners)
        {
            if (string.IsNullOrEmpty(template)) return template ?? "";
            if (!template.Contains("{winners}")) return template;
            List<string> tags = winners.Select(w => "[user]" + w + "[/user]").ToList();
            return template.Replace("{winners}", JoinWithAnd(tags));
        }

        private static bool IsRule(ActiveRandomEvent ae, string rule)
        {
            return string.Equals(ae.Event.winnerRule, rule, StringComparison.OrdinalIgnoreCase);
        }

        private static int NthTarget(ActiveRandomEvent ae)
        {
            return Math.Max(1, ae.Event.winnerN);
        }

        private static string Key(string channel)
        {
            return (channel ?? "").ToLowerInvariant();
        }

        // Operator-facing diagnostic only (never player-facing). No-op when no sink was injected.
        private void Log(string message)
        {
            if (_log != null) _log(message);
        }

        // ============================ Framework user-facing strings (owner review) ============================

        public const string NoEventMessage =
            "There's no random event for you to respond to right now. When there is, everyone will be explicitly prompted.";
        public const string AlreadyRespondedMessage =
            "You can't participate twice! Wait for next event.";
        public const string AcceptedWaitMessage =
            "You're in! We'll announce the results once everyone has had some time to join.";

        public static string WrongArgMessage(ActiveRandomEvent ae)
        {
            string type = (ae?.Event?.responseType ?? "").ToLowerInvariant();
            if (type == ResponseTypeChallenge)
                return "That's not quite the answer this one's looking for. Give it another read and try again!";
            return "That's not the word this one's looking for. Try again!";
        }

        public static string NoWinnerMessage(ActiveRandomEvent ae)
        {
            return "Time's up for now. Until next time~";
        }
    }

    /// <summary>One in-flight event in a channel. In-memory only; never persisted.</summary>
    public class ActiveRandomEvent
    {
        public RandomEvent Event;
        public string Channel;
        public DateTime FiredAtUtc;
        public DateTime WindowEndUtc;
        public string AnnounceText;          // fully materialized announce string (placeholders resolved)
        public string Keyword;               // required token for the "keyword" type
        public string ChallengeAnswer;       // expected answer for the "challenge" type
        public List<string> Responders = new List<string>(); // valid responders, in order, deduped
        public bool Resolved;
    }

    /// <summary>
    /// The result of one <c>!random</c>: an optional private reply to the responder and an optional
    /// public channel announcement. The command sends whichever are non-empty.
    /// </summary>
    public class RandomResponseResult
    {
        public string ReplyToUser;
        public string ChannelAnnouncement;

        public static RandomResponseResult Reply(string message)
        {
            return new RandomResponseResult { ReplyToUser = message };
        }

        public static RandomResponseResult Announce(string message)
        {
            return new RandomResponseResult { ChannelAnnouncement = message };
        }
    }
}
