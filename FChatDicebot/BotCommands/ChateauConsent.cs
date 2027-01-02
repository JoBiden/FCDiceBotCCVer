using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.SavedData;
using Newtonsoft.Json;
using FChatDicebot.DiceFunctions;
using FChatDicebot.Model;
using FChatDicebot.Preferences;
using FChatDicebot.BotCommands.Discovery;

namespace FChatDicebot.BotCommands
{
    public class ChateauConsent : ChatBotCommand
    {
        public ChateauConsent()
        {
            Name = "consent";
            Aliases = new string[] { "c", "accept" };
            Category = "General";
            ShortDescription = "Consent to a pending interaction";
            LongDescription = "Give your consent to a pending interaction request from another character. When someone requests an interaction with you, you must !consent for it to actually happen and be recorded.\n\nPending requests expire after 10 minutes. If more than one interaction is awaiting your consent, you will be messaged a numbered list of the interactions, and can choose which interaction to consent to, '!consent {name}' to consent to a specific person's request, or '!consent all' to consent to every interaction awaiting your consent.\n\nIf the request is a group interaction, it resolves once everyone has either consented or declined (or the 10-minute timer runs out).";
            Usage = "!consent\nor\n!consent all\nor\n!consent {number}\nor\n!consent {name}\nor\n!c\nor\n!c all\nor\n!c {number}";
            RelatedCommands = new string[] { "kiss", "cuddle", "bully", "no" };
            CooldownDuration = null;
            CooldownAppliesTo = null;
            IdentifierCategory = null;
            RequireBotAdmin = false;
            RequireChannelAdmin = false;
            RequireChannel = true;
            LockCategory = CommandLockCategory.NONE;
            // Usage documents a {name} argument rather than a [user] tag, so the derived
            // default can't see that this command targets someone. Bare names already work
            // here via LifecycleTargeting; the flag adds multi-word and display-name matching.
            AcceptsRecipient = true;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            string characterName = address.character;
            string channel = address.channel;

            // A targeted game-wager proposal awaiting this player takes priority, exactly as
            // !accept already handles it (disposition #2) — !consent and !accept should be
            // interchangeable for accepting a wager, not just the latter.
            string wagerResult = DiceFunctions.Wager.WagerGameSupport.TryAcceptWager(bot, address);
            if (wagerResult != null)
            {
                bot.SendMessageInChannel(wagerResult, address);
                return;
            }

            var database = MonDB.GetDatabase();
            int pendingMinutesKeep = InteractionProcessors.GroupInteractionResolver.PendingMinutesKeep;
            string privateMessage = string.Empty;
            string channelMessage = string.Empty;

            // Sweep expired pendings awaiting this character. A group seat that expires can
            // let its group resolve with whoever else consented, so remember those groupIds.
            var touchedGroups = new HashSet<string>();
            foreach (PendingCommand pendingCommand in MonDB.getPending(characterName))
            {
                if (pendingCommand.startTime.CompareTo(DateTime.UtcNow.AddMinutes(-pendingMinutesKeep)) < 0)
                {
                    if (pendingCommand.IsGroupSeat) touchedGroups.Add(pendingCommand.groupId);
                    MonDB.removePendingInteraction(pendingCommand.Id);
                }
            }

            List<PendingCommand> pendingList = MonDB.getPending(characterName);
            string firstTerm = terms.FirstOrDefault();
            int numToConsent = Utils.GetNumberFromInputs(terms);
            bool all = firstTerm == "all";

            // Resolve the seats this !consent acts on, per the bare / all / # / <name> grammar.
            List<PendingCommand> toActOn = new List<PendingCommand>();
            if (pendingList.Count == 0)
            {
                privateMessage = "No one is awaiting your consent. Maybe you can make the first move?~";
            }
            else if (all)
            {
                toActOn.AddRange(pendingList);
            }
            else if (numToConsent >= 1 && numToConsent <= pendingList.Count)
            {
                toActOn.Add(pendingList.ElementAt(numToConsent - 1));
            }
            else
            {
                PendingCommand named = FindSeatByInitiator(commandController, rawTerms, terms, pendingList);
                if (named != null)
                {
                    toActOn.Add(named);
                }
                else if (pendingList.Count == 1)
                {
                    toActOn.Add(pendingList[0]);
                }
                else
                {
                    privateMessage = "Use '!consent #' to consent to the correct interaction. You have the following interactions awaiting your consent:";
                    int n = 1;
                    foreach (PendingCommand seat in pendingList)
                    {
                        privateMessage += "\n" + n + ": [b]" + seat.pendingInteraction.type + "[/b] initiated by [user]" + seat.pendingInteraction.initiator + "[/user]";
                        if (seat.IsGroupSeat) privateMessage += " (group)";
                        n++;
                    }
                    channelMessage = "There's multiple people awaiting your consent, " + characterName + ". Either '!consent all', or refer to the list we just messaged you.";
                }
            }

            // Group seats defer (mark consented; resolve when the last seat clears); 1:1 seats
            // process immediately as before.
            var consentedGroupIds = new List<string>();
            foreach (PendingCommand seat in toActOn)
            {
                if (seat.IsGroupSeat)
                {
                    InteractionProcessors.GroupInteractionResolver.MarkSeatConsented(database, seat);
                    touchedGroups.Add(seat.groupId);
                    consentedGroupIds.Add(seat.groupId);
                }
                else
                {
                    channelMessage = AppendResult(channelMessage, ProcessOneToOneSeat(bot, seat));
                }
            }

            // Fire any group whose last Pending seat just cleared. The shared helper handles
            // the dropped-seat notifications (H2) and the consolidated "Title Time!" banner.
            foreach (string groupId in touchedGroups)
            {
                string groupMessage = Support.GroupResolutionSupport.ResolveAndFormat(bot, database, groupId);
                channelMessage = AppendResult(channelMessage, groupMessage);
            }

            // Consenting into a group is the one path where saying yes produces nothing visible
            // — the moment is still waiting on someone else — so acknowledge it privately with
            // how long the group can still take to fire on its own. Skipped for a group that
            // just resolved above (its seats are gone), which announced itself in-channel.
            foreach (string groupId in consentedGroupIds.Distinct())
            {
                var remainingSeats = database.GetPendingCommandsByGroupId(groupId);
                if (remainingSeats.Count == 0) continue;

                string waitMessage = InteractionProcessors.GroupInteractionResolver
                    .BuildSeatConsentedWaitMessage(remainingSeats, DateTime.UtcNow);
                if (privateMessage.Contains(waitMessage)) continue; // '!consent all' across groups
                if (privateMessage != string.Empty) privateMessage += "\n\n";
                privateMessage += waitMessage;
            }

            channelMessage = SpoilerIfLong(channelMessage);

            if (channelMessage != string.Empty)
            {
                bot.SendMessageInChannel(channelMessage, channel);
            }
            if (privateMessage != string.Empty)
            {
                bot.SendPrivateMessage(privateMessage, characterName);
            }
        }

        /// <summary>Tucks a long result into a spoiler, so it doesn't fill the channel.</summary>
        internal static string SpoilerIfLong(string channelMessage)
        {
            // Raised from 500: consent readouts were collapsing into a spoiler more often
            // than the length really warranted, hiding ordinary-sized results behind a click.
            const int maxNoSpoilerLength = 1000;
            return channelMessage.Length <= maxNoSpoilerLength ? channelMessage
                : "Consent is such a wonderful thing~ This was a long one though, so the details are in the spoiler below. \n[spoiler]" + channelMessage + "[/spoiler]";
        }

        /// <summary>
        /// Add one resolved interaction's text to the channel message, with a blank line between
        /// results so '!consent all' doesn't run them together. A seat that produced nothing
        /// (declined at validation, aborted payment) adds no gap.
        /// </summary>
        internal static string AppendResult(string channelMessage, string result)
        {
            if (string.IsNullOrEmpty(result)) return channelMessage;
            if (string.IsNullOrEmpty(channelMessage)) return result;
            return channelMessage + "\n\n" + result;
        }

        /// <summary>What consenting to a 1:1 request produced: channel text plus any private notes.</summary>
        internal class SeatOutcome
        {
            public string ChannelMessage = string.Empty;
            public string InitiatorNote;
            public string ConsenterNote;
        }

        /// <summary>Resolve one 1:1 seat, deliver its private notes, and return the channel fragment.</summary>
        internal static string ProcessOneToOneSeat(BotMain bot, PendingCommand toConsent)
        {
            SeatOutcome outcome = ResolveOneToOneSeat(toConsent);
            if (!string.IsNullOrEmpty(outcome.ConsenterNote))
            {
                bot.SendPrivateMessage(outcome.ConsenterNote, toConsent.awaitingConsentFrom);
            }
            if (!string.IsNullOrEmpty(outcome.InitiatorNote))
            {
                bot.SendPrivateMessage(outcome.InitiatorNote, toConsent.pendingInteraction.initiator);
            }
            return outcome.ChannelMessage;
        }

        /// <summary>
        /// Run one consented 1:1 interaction and compose everything the channel sees, in order:
        /// the interaction with its status effects, reminders and eicons, the rate-limit note,
        /// any pledge it kept, then titles. Needs no bot, so tests can check the whole message.
        /// </summary>
        internal static SeatOutcome ResolveOneToOneSeat(PendingCommand toConsent)
        {
            var outcome = new SeatOutcome();
            Interaction interaction = toConsent.pendingInteraction;
            var processor = InteractionProcessors.InteractionProcessorRegistry.GetProcessor(interaction.type);
            if (processor != null)
            {
                // Enforcement spine: re-validate at consent time, not just at request time.
                // ValidateInteraction is side-effect free and already runs the status-effect
                // blocker pipeline (break/curse) plus any processor-specific self-gating
                // (train/golden).
                var validation = processor.ValidateInteraction(interaction.initiator, interaction.recipient, interaction.identifier);
                if (!validation.IsValid)
                {
                    MonDB.removePendingInteraction(toConsent.Id);
                    outcome.ConsenterNote = validation.ErrorMessage;
                    return outcome;
                }

                // Process the interaction (saves to DB, updates profiles)
                string result = processor.ProcessInteraction(toConsent);

                // Drain any out-of-band private note the processor wants sent to the
                // initiator (e.g. corrupt/purify's TOCTOU exhaustion notice, or payment's
                // insufficient-funds-at-consent-time notice).
                outcome.InitiatorNote = processor.GetAndClearInitiatorPrivateMessage();

                if (result == "NoInteraction")
                {
                    // The processor aborted (e.g. a queued payment whose payer can no longer
                    // afford it). Nothing happened, so there's nothing to announce in-channel.
                    return outcome;
                }

                Profile initProfile = MonDB.getProfile(interaction.initiator);
                Profile recipProfile = MonDB.getProfile(interaction.recipient);
                string completion = processor.GetCompletionMessageWithStatusEffects(initProfile, recipProfile, interaction.identifier, interaction.type);
                outcome.ChannelMessage += completion;
                outcome.ChannelMessage += processor.GetAndClearRateLimitMessage();

                if (interaction.type == "monsterize")
                {
                    outcome.ConsenterNote = PreferenceText.SpeciesMismatch(recipProfile, new DiscoveryContext(MonDB.GetDatabase(), null));
                }

                // Settled after the completion text, so reminders can tell which pledge this kept.
                // An empty completion means a lost race: nothing happened, so nothing was kept.
                if (!string.IsNullOrEmpty(completion))
                {
                    outcome.ChannelMessage += PledgeSupport.SettleFor(MonDB.GetDatabase(), interaction, DateTime.UtcNow);
                }
            }
            else
            {
                // Every registered interaction type has a processor; reaching here means the
                // pending's type string doesn't match anything in InteractionProcessorRegistry
                // (e.g. a corrupted/stale document). Drop it rather than silently doing nothing.
                Console.WriteLine("ResolveOneToOneSeat: no processor registered for interaction type '"
                    + interaction.type + "' — dropping pending " + toConsent.Id);
                MonDB.removePendingInteraction(toConsent.Id);
            }

            outcome.ChannelMessage = CheckAchievementsAndAppendToMessage(outcome.ChannelMessage, interaction.initiator);
            outcome.ChannelMessage = CheckAchievementsAndAppendToMessage(outcome.ChannelMessage, interaction.recipient);
            return outcome;
        }

        /// <summary>
        /// By-name targeting (B5.8): match a pending whose initiator equals the typed name —
        /// either an explicit [user] tag or the first plain word. Returns null when no name was
        /// supplied or none matches, so the caller can fall back to bare/list behavior.
        /// </summary>
        private PendingCommand FindSeatByInitiator(BotCommandController commandController, string[] rawTerms, string[] terms, List<PendingCommand> pendingList)
        {
            string tagged = commandController.GetUserNameFromCommandTerms(rawTerms);
            string candidate = !string.IsNullOrEmpty(tagged) ? tagged : terms.FirstOrDefault();
            if (string.IsNullOrEmpty(candidate)) return null;
            if (string.Equals(candidate, "all", StringComparison.OrdinalIgnoreCase)) return null;
            int ignored;
            if (int.TryParse(candidate, out ignored)) return null;

            return pendingList.FirstOrDefault(p =>
                string.Equals(p.pendingInteraction.initiator, candidate, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(MonDB.getDisplayName(p.pendingInteraction.initiator) ?? string.Empty, candidate, StringComparison.OrdinalIgnoreCase));
        }

        private static string CheckAchievementsAndAppendToMessage(string message, string profile)
        {
            // Check for system title achievements
            string titlesText = ChateauSystemTitles.CheckAndGrantTitles(profile);

            // Append title notifications to the message
            if (!string.IsNullOrEmpty(titlesText))
            {
                message += titlesText;
            }

            return message;
        }
    }
}
