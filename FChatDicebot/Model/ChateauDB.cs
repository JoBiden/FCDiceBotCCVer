using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Bson;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MongoDB.Driver.Linq;

namespace FChatDicebot.Model
{
    // Tolerates a stale document carrying a since-removed field (disposition #5) instead of
    // throwing FormatException on deserialize — Profile has grown many fields over the
    // project's history and there's no migration step run against old documents.
    [BsonIgnoreExtraElements]
    public class Profile
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public ObjectId Id { get; set; }
        public string userName { get; set; }
        public string displayName { get; set; }

        // True for one of the Chateau's own characters. An NPC is a registered profile like any
        // other, with a real F-List profile behind it; this only marks who duties and events can
        // hand out portraits of and items from.
        [BsonIgnoreIfDefault]
        public bool isNpc { get; set; }

        // What an NPC writes on the autographs that duties and events hand out, one picked at
        // random. Autograph.DateToken in a line becomes the day it was given.
        [BsonIgnoreIfNull]
        public List<string> autographLines { get; set; }

        // The substances on an NPC's used tissues, one picked at random. None means duties and
        // events never hand out a tissue of theirs.
        [BsonIgnoreIfNull]
        public List<string> tissueSubstances { get; set; }

        // What the resident told !preferences. Null until they answer something.
        [BsonIgnoreIfNull]
        public List<ResidentPreference> preferences { get; set; }

        public Dictionary<string, int> counts { get; set; } = new Dictionary<string, int>();
        public Dictionary<string, string> characteristics { get; set; } = new Dictionary<string, string>();
        public Dictionary<string, List<string>> lists { get; set; } = new Dictionary<string, List<string>>();
        public Dictionary<string, CoolDown> timers { get; set; } = new Dictionary<string, CoolDown>();
        public Dictionary<string, int> currencies { get; set; } = new Dictionary<string, int>();
        // Currency committed to an in-flight wager game, debited out of `currencies` at commit
        // time so it can't be double-spent across tables and can be exactly refunded on
        // abandon/crash. Key is a Mongo-safe "{gameKey}|{currency}" label (see WagerEscrow.Key);
        // value is the amount of that currency staked into that game. Entries are cleared when
        // the pot is awarded or refunded. Mutated atomically via IChateauDatabase.ChangeEscrow.
        [BsonIgnoreIfNull]
        public Dictionary<string, int> escrow { get; set; } = new Dictionary<string, int>();
        public Dictionary<string, int> jobExperience { get; set; } = new Dictionary<string, int>();
        public List<Title> titles { get; set; } = new List<Title>();
        public int[] displayedTitleSlots { get; set; } = new int[9] { -1, -1, -1, -1, -1, -1, -1, -1, -1 };
        public List<Pregnancy> pregnancies { get; set; } = new List<Pregnancy>();

        // Sparse daily quota tracker keyed like "corruption_{recipient}_{yyyy-MM-dd}".
        // Each entry records magnitude already spent that UTC day by this profile against
        // a single recipient. Entries with stale date prefixes are dropped on next write
        // (see CorruptionProcessor.PruneStaleQuotaEntries) so the map stays small.
        [BsonIgnoreIfNull]
        public Dictionary<string, int> dailyMagnitudes { get; set; } = new Dictionary<string, int>();

        // Individually-identified items this resident holds — the user-keyed counterpart to
        // the fungible `currencies` dict above. One document per item, each with its own
        // serial and its own subjectName; see Collectible for the shared shape and MilkBottle
        // for the first type. Stored polymorphically, so every element carries a `_t`
        // discriminator and a document without one will not load (scripts/backfill-collectibles.js).
        //
        // The Chateau provides the empty bottles needed to milk.
        public List<Collectible> collectibles { get; set; } = new List<Collectible>();

        // Per-training skill levels (0-100). Key is the training identifier (e.g. "magic"),
        // value is the current level. Populated by TrainProcessor; consumed by !work for
        // task selection / compensation modifiers.
        public Dictionary<string, int> trainings { get; set; } = new Dictionary<string, int>();

        // Per-day climax tally for the climaxer (the person actually orgasming). Key is
        // "yyyy-MM-dd" in UTC; value is how many times this profile climaxed that day.
        // Populated by ClimaxforProcessor for both !climaxfor and !climax. Drives the
        // daily-streak titles (Endurance / Tireless / Inhuman) and weights the flavor
        // descriptor selection. Old entries are pruned on write (keep last 30 days).
        [BsonIgnoreIfNull]
        public Dictionary<string, int> dailyClimaxCounts { get; set; } = new Dictionary<string, int>();

        // Lifetime MANOR kickbacks this profile has earned as an EMPLOYER, keyed by
        // employee userName -> currency -> cumulative amount. Written by !work when an
        // employee (employed by someone other than themselves) completes a duty; read
        // by !business. Persists across employment changes (it is history), so a former
        // employee's entry survives if they later change jobs or bosses. Display names
        // are resolved at render time from the userName key. Lifetime cumulative; never
        // decremented or reset in v1.
        [BsonIgnoreIfNull]
        public Dictionary<string, Dictionary<string, int>> employeeEarnings { get; set; }
            = new Dictionary<string, Dictionary<string, int>>();
    }

    public class Pregnancy
    {
        public string Id { get; set; }
        public string Initiator { get; set; }
        public string MonsterType { get; set; }
        public DateTime ConceivedAt { get; set; }
        public DateTime ReadyAt { get; set; }
        public int BroodSize { get; set; }
        // Snapshot of the monster's categories at breed time. Stored on the pregnancy
        // so birth can update per-category global counters without re-fetching the
        // Identifier (which may have been edited or removed between breed and birth).
        [BsonIgnoreIfNull]
        public List<string> Categories { get; set; }
        // True when the brood-size roll triggered the rare twin event (the monster's
        // resolved min and max were both 1, but the 1% twin chance produced 2 anyway).
        // Used to emit special "rare twins" flavor in the birth message.
        [BsonIgnoreIfDefault]
        public bool IsRareTwins { get; set; }

        // --- Mystery pregnancies (feedback 6a51d2fa) ---
        // "random" (whole brood one rolled species) or "mixed" (each child its own rolled
        // species); null for an ordinary pregnancy. The roll happens at breed time, but
        // every pre-birth display masks the species — the birth announcement reveals it.
        [BsonIgnoreIfNull]
        public string MysteryKind { get; set; }

        // Mixed broods only: one entry per child, rolled at breed time. Mirrors the
        // Categories snapshot above but per child, so birth-time counters don't need to
        // re-fetch Identifiers. Null for ordinary and "random" pregnancies (whose single
        // species lives in MonsterType/Categories as usual).
        [BsonIgnoreIfNull]
        public List<BroodChild> Children { get; set; }

        public const string MysteryRandom = "random";
        public const string MysteryMixed = "mixed";

        public bool IsMystery => !string.IsNullOrEmpty(MysteryKind);
        public bool IsMixedBrood => MysteryKind == MysteryMixed;
    }

    /// <summary>
    /// One child of a mixed-species brood: its rolled species and the category snapshot
    /// taken at breed time (same rationale as <see cref="Pregnancy.Categories"/>).
    /// </summary>
    public class BroodChild
    {
        public string Species { get; set; }
        [BsonIgnoreIfNull]
        public List<string> Categories { get; set; }
    }

    /// <summary>
    /// Aggregate count of all pregnancies conceived and all offspring born for either a
    /// specific monster type or a category. Keys are prefixed with "monster:" or
    /// "category:" so the two namespaces can't collide. Maintained incrementally at
    /// breed/birth time; could in principle be reconstructed by re-scanning every
    /// profile and historical interaction.
    /// </summary>
    public class MonsterStats
    {
        [BsonId]
        public string Id { get; set; } // e.g. "monster:lamia" or "category:snake"
        public int PregnancyCount { get; set; }
        public int OffspringCount { get; set; }
    }

    /// <summary>
    /// Persistent per-machine slots jackpot. Amounts is a per-currency running total (never
    /// converted between currencies) — each currency grows independently from spins made in
    /// that currency, but a jackpot win sweeps every currency's total in this machine into the
    /// payout (see DiceBot.SpinSlotsCurrency), then the whole dictionary resets so every
    /// currency floors back to the machine's StartingJackpotAmount on its next spin. Stored
    /// outside Profile so it never counts as resident wealth in !economics / !populations.
    /// Id is the machine name.
    /// </summary>
    public class SlotsJackpot
    {
        [BsonId]
        public string Id { get; set; }
        public Dictionary<string, int> Amounts { get; set; } = new Dictionary<string, int>();
    }

    public class Title
    {
        public string titleText { get; set; }
        public string givenBy { get; set; } // "system" for system-granted titles, otherwise character name
        public DateTime grantedTime { get; set; } = DateTime.UtcNow;

        // Helper property to check if this is a system title
        public bool IsSystemTitle => givenBy == "Chateau";

        // Get the formatted title text (with or without markers)
        public string GetFormattedTitle()
        {
            if (IsSystemTitle)
            {
                return $"·{titleText}·";
            }
            return titleText;
        }
    }

    public class CoolDown
    {
        public DateTime timerStart { get; set; } = DateTime.UtcNow;
        public DateTime timerEnd { get; set; }

    }

    /// <summary>One answer given to <c>!preferences</c>. PreferenceRules says what they add up to.</summary>
    [BsonIgnoreExtraElements]
    public class ResidentPreference
    {
        /// <summary>The login name of the one resident this is about, or null for everyone.</summary>
        [BsonIgnoreIfNull]
        public string person { get; set; }
        /// <summary>One of PreferenceKind's values.</summary>
        public string kind { get; set; }
        /// <summary>Which one of that kind. Null for a whole person, bills and dares.</summary>
        [BsonIgnoreIfNull]
        public string name { get; set; }
        /// <summary>One of PreferenceAnswer's values.</summary>
        public string answer { get; set; }
    }

    [BsonIgnoreExtraElements]
    public class PendingCommand
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public ObjectId Id { get; set; }
        public Interaction pendingInteraction { get; set; }
        public string awaitingConsentFrom { get; set; }
        public DateTime startTime { get; set; } = DateTime.UtcNow;

        // --- Group interaction fields (B4) ---
        // For an ordinary 1:1 pending these stay null/default and the consent flow ignores
        // them entirely (it processes the moment the single recipient consents). A
        // multi-target casual command instead mints one shared groupId across every
        // recipient's seat; each seat is consented individually but the shared "moment"
        // only resolves once no Pending seat remains. [BsonIgnoreIfNull] keeps the field
        // off legacy 1:1 documents so no migration is needed.

        // Shared id linking every seat of one group invocation. Null/empty for 1:1.
        [BsonIgnoreIfNull]
        public string groupId { get; set; }

        // Channel the group announcement was posted in, so the timeout sweep can post the
        // resolved moment there without anyone typing another command. Only stamped on
        // group seats; null for 1:1 pendings and legacy documents.
        [BsonIgnoreIfNull]
        public string sourceChannel { get; set; }

        // PendingConsent / Consented. Only meaningful for group seats; a 1:1 pending never
        // transitions (it is processed-then-deleted on consent). Default keeps legacy docs
        // and 1:1 seats in the "still waiting" state.
        public string consentState { get; set; } = PendingConsentState;

        // Order in which this seat consented (1,2,3…); 0 until consented / for 1:1. Drives
        // lapsit stack ordering and the serial-comma name order in the combined message.
        [BsonIgnoreIfDefault]
        public int consentedOrder { get; set; }

        public const string PendingConsentState = "Pending";
        public const string ConsentedState = "Consented";

        public bool IsGroupSeat => !string.IsNullOrEmpty(groupId);
        public bool HasConsented => consentState == ConsentedState;
    }

    public class Command
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public ObjectId Id { get; set; }
        public string commandName { get; set; }
        public string[] aliases { get; set; }
        public string[] neededParams { get; set; }
        public string[] extraParams { get; set; }
        public string description { get; set; }
    }
    // Ignoring fields it doesn't know lets a build read a catalog seeded for a newer one.
    [BsonIgnoreExtraElements]
    public class Identifier
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public ObjectId Id { get; set; }
        public string type { get; set; }
        public string description { get; set; }
        public string[] categories { get; set; }
        // Optional flavor-text override consumed by category-specific "ToText" helpers
        // (e.g. Utils.ObjectToText for "object" identifiers) instead of a hardcoded
        // per-type dictionary in code. Unset means "use the identifier's own type" —
        // so adding a new identifier to this collection never requires a code change
        // just to make it render sensibly. [BsonIgnoreIfNull] keeps existing documents
        // untouched — no migration required for identifiers that already read fine as
        // their raw type.
        [BsonIgnoreIfNull]
        public string displayText { get; set; }
        // Optional bot-wide decorative icon for this identifier, stored as the full
        // "[eicon]…[/eicon]" bbcode like every other stored eicon. Set with the admin-only
        // !setidentifiereicon and surfaced in !whatis. Distinct from a resident's *personal*
        // bodypart eicon (!seteicon ass), which is per-profile and is what interaction
        // completions render — this one is the Chateau's own stock icon for the thing.
        // [BsonIgnoreIfNull] keeps existing documents untouched — no migration.
        [BsonIgnoreIfNull]
        public string eicon { get; set; }
        // Per-monster overrides for the breed/birth interaction. Zero = unset; in that
        // case BreedProcessor falls back to its category-defaults table (and finally to
        // 1 day / brood 1 if no category matches). [BsonIgnoreIfDefault] keeps zero
        // values out of the DB so existing identifier docs don't need migration.
        [BsonIgnoreIfDefault]
        public int gestationDays { get; set; } = 0;
        [BsonIgnoreIfDefault]
        public int broodSizeMin { get; set; } = 0;
        [BsonIgnoreIfDefault]
        public int broodSizeMax { get; set; } = 0;
        // Monster-only: what a body of this species makes and has, for suggestions that should fit
        // the character (SpeciesBody). Unset means human; an empty fluids list means none at all.
        // Seeded by scripts/seed-species-bodies.js.
        [BsonIgnoreIfNull]
        public string[] fluids { get; set; }
        [BsonIgnoreIfNull]
        public string[] extraParts { get; set; }
        [BsonIgnoreIfNull]
        public string[] missingParts { get; set; }
    }
    [BsonIgnoreExtraElements]
    public class Interaction
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public ObjectId Id { get; set; }
        public string initiator { get; set; }
        public string recipient { get; set; }
        public string type { get; set; }
        public string identifier { get; set; }
        public string investmentLevel { get; set; }
        public BsonArray extraParameters { get; set; }
        public DateTime interactionTime { get; set; }
    }

    public class PendingDuty
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public ObjectId Id { get; set; }
        public List<DutyResult> dutyResults { get; set; } = new List<DutyResult>();
        public string dutyLabel { get; set; }
        public string job { get; set; }
        public string awaitingInputFrom { get; set; }
        public DateTime startTime { get; set; } = DateTime.UtcNow.Date;

    }

    public class Duty
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public ObjectId Id { get; set; }
        public string label { get; set; }
        public string[] categories { get; set; }
        public string job { get; set; }
        public string startText { get; set; }

        /// <summary>For a rare duty: it is offered one time in this many. 0 or 1 is an ordinary duty.</summary>
        [BsonIgnoreIfDefault]
        public int oneIn { get; set; }
        public Dictionary<string, DutyResult> dutyResults { get; set; } = new Dictionary<string, DutyResult>(); //must have one result with no condition
    }

    public class DutyResult
    {
        public string choiceName { get; set; }
        public string resultText { get; set; }
        public Conditional conditional { get; set; }
        public Dictionary<string, Reward> rewardList { get; set; } = new Dictionary<string, Reward>();

    }

    public class Reward
    {
        // One of these two. A collectible (a ChateauCollectible key, or StatuetteCarry.RewardKey) is always a single item, so
        // min and max don't apply, and it is left out of the roll for a resident who holds one.
        // It can name the NPC it comes from by their F-List profile.
        public string currency { get; set; }
        [BsonIgnoreIfNull]
        public string collectible { get; set; }
        [BsonIgnoreIfNull]
        public string npc { get; set; }

        public int weight { get; set; }
        public int min { get; set; }
        public int max { get; set; }
    }

    public class Conditional
    {
        public string type { get; set; }
        public int value { get; set; }
    }

    /// <summary>
    /// A seeded, data-authored ambient channel event (the B12 "random events" system). Lives in
    /// the read-only <c>RandomEvents</c> collection and mirrors the <see cref="Duty"/> /
    /// <see cref="DutyResult"/> / <see cref="Reward"/> authoring shape so new events ship without
    /// a deploy. The bot fires one of these into an opted-in channel every several hours; residents
    /// join with <c>!random</c>; after the response window resolves, the bot announces the chosen
    /// outcome and grants its rewards to the winner(s). See
    /// <c>BotCommands.Support.RandomEventEngine</c> for selection/validation/resolution.
    /// </summary>
    public class RandomEvent
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public ObjectId Id { get; set; }
        public string label { get; set; }
        public string[] categories { get; set; }
        public int weight { get; set; }                // selection weight among eligible events
        public string announceText { get; set; }       // posted to the channel when the event fires
        public string responseType { get; set; }       // "none" | "keyword" | "challenge"
        // Identifier categories a "keyword" event draws its word from. Unset means the engine's
        // DefaultWordCategory. Unrelated to `categories` above, which groups the events themselves.
        [BsonIgnoreIfNull]
        public string[] wordCategories { get; set; }
        public int responseWindowSeconds { get; set; } // how long !random is accepted (0 => engine default)
        public string winnerRule { get; set; }         // "firstValid" | "allInWindow" | "nth" | "random"
        public int winnerN { get; set; }               // for "nth": which valid responder wins (1-based)
        public List<EventOutcome> outcomes { get; set; } = new List<EventOutcome>(); // weighted roll on resolve
    }

    /// <summary>
    /// One gate on an <see cref="EventOutcome"/>, tested against a winner's profile at resolve
    /// time. Every supported stat projects the winner down to a single integer, and the condition
    /// is an inclusive range on that integer — so there is no operator vocabulary to learn and
    /// signed stats (corruption runs negative-for-corrupt through positive-for-pure) are
    /// expressible in both directions. A null bound is unbounded on that side.
    ///
    /// Deliberately NOT the duty <see cref="Conditional"/>: that one packs its kind into a
    /// three-letter prefix and only ever compares "at least", which cannot express the negative
    /// half of the corruption axis. See <c>BotCommands.Support.EventConditionSupport</c> for the
    /// stat vocabulary and the projection each one performs.
    /// </summary>
    public class EventCondition
    {
        public string stat { get; set; }  // see EventConditionSupport.Stats
        public string key { get; set; }   // which currency/training/title/…; meaning is per-stat
        [BsonIgnoreIfNull]
        public int? min { get; set; }     // inclusive lower bound; null = unbounded
        [BsonIgnoreIfNull]
        public int? max { get; set; }     // inclusive upper bound; null = unbounded
    }

    public class EventOutcome
    {
        public int weight { get; set; }        // weighted pick among the event's outcomes
        // Gates this outcome to winners whose profile satisfies every listed condition. Null or
        // empty (the default, and every pre-existing document) means "eligible to everyone".
        //
        // The presence of conditions on ANY outcome of an event switches that event from one
        // shared outcome roll to a per-winner roll — see RandomEventEngine.ResolveLocked. An
        // event with no conditions anywhere keeps the original single-roll behavior exactly.
        [BsonIgnoreIfNull]
        public List<EventCondition> conditions { get; set; }
        // Announced when this outcome is granted. May include a {winners} placeholder (e.g.
        // "{winners} are now glowing purple.") substituted with every winner's [user] tag —
        // lets a multi-winner outcome (allInWindow/etc.) carry its own combined flavor instead
        // of a generic engine-authored line.
        public string resultText { get; set; }
        public List<EventReward> rewards { get; set; } = new List<EventReward>(); // applied to winner(s)
    }

    public class EventReward
    {
        public string type { get; set; } // "currency" | "title" | "training" | "corruption" | "purity" | "invert" | "curse" | "collectible" | "none"
        public string key { get; set; }  // currency name / title text / training skill / curse id / ChateauCollectible key (unused for corruption/purity/invert/none)
        public int min { get; set; }     // magnitude/amount low  (currency, training, corruption, purity)
        public int max { get; set; }     // magnitude/amount high
        [BsonIgnoreIfNull]
        public string npc { get; set; }  // collectible only: F-List profile of the NPC it comes from
    }

    public class Pledge
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public ObjectId Id { get; set; }
        public string pledger { get; set; }
        public string pledgee { get; set; }
        public string interactionType { get; set; }
        public string identifier { get; set; }
        // Payments only: how much was promised, and how much of it has been handed over so far.
        // Null when the amount was left open.
        public int? amount { get; set; }
        public int amountPaid { get; set; } = 0;
        public string investmentLevel { get; set; }
        public DateTime pledgeTime { get; set; } = DateTime.UtcNow;
        public string status { get; set; } = "active"; // active, fulfilled, released, abandoned
        public DateTime? fulfilledTime { get; set; }
        public bool pledgeHonored { get; set; } = false; // true if fulfilled on a later Chateau day than it was made
        // Set by the first !abandonpledge, which only warns. The pledge stays active while
        // this is set — the warning is a confirmation step, not a lifecycle state, so a
        // pledger who reconsiders can still list and fulfill it.
        public bool abandonWarned { get; set; } = false;

        // Helper to check if this pledge is active
        public bool IsActive => status == "active";

        // What a payment pledge still owes. Zero when no amount was promised.
        public int AmountOwed => Math.Max(0, (amount ?? 0) - amountPaid);
    }

    /// <summary>
    /// One completed <c>!birth</c>, recorded as structured data rather than only as the
    /// human-readable line appended to the carrier's <c>lists["offspring"]</c>.
    ///
    /// That log line predates this record and is still written, because two readouts parse
    /// it (<see cref="BotCommands.Support.ChateauStatisticsSupport.TryParseOffspringEntry"/>
    /// backs the sired/birthed split in <c>!birthrates</c> and <c>!dossier</c>). Parsing a
    /// display string is exactly as fragile as it sounds — a mixed brood's logged type comes
    /// back as the literal <c>"mixed (lamia, harpy)"</c> — so new readers should take the
    /// record and leave the line alone. Each new line carries this record's id (see
    /// <see cref="BotCommands.ChateauBirth.RecordPointer"/>) so the two can be matched up.
    ///
    /// Written once at birth and never edited: it is history, not state.
    /// </summary>
    public class BirthRecord
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public ObjectId Id { get; set; }

        /// <summary>Login name of the resident who carried and birthed the brood.</summary>
        public string carrier { get; set; }

        /// <summary>Login name of whoever initiated the <c>!breed</c>. May equal the carrier.</summary>
        public string sire { get; set; }

        /// <summary>
        /// The brood's species. For a mixed brood this is the literal <c>"mixed"</c> and the
        /// real species live one per entry in <see cref="childSpecies"/>; every other brood
        /// leaves that null and names its single species here.
        /// </summary>
        public string species { get; set; }

        /// <summary>Per-child species for a mixed brood; null for a single-species brood.</summary>
        [BsonIgnoreIfNull]
        public List<string> childSpecies { get; set; }

        public int broodSize { get; set; }
        public DateTime bornAt { get; set; }

        /// <summary>The breed-time category snapshot, carried over from the pregnancy.</summary>
        [BsonIgnoreIfNull]
        public List<string> categories { get; set; }

        /// <summary>The pregnancy was a "random" or "mixed" mystery; null for an ordinary one.</summary>
        [BsonIgnoreIfNull]
        public string mysteryKind { get; set; }

        [BsonIgnoreIfDefault]
        public bool isRareTwins { get; set; }

        /// <summary>
        /// True for a record reconstructed by <c>scripts/backfill-birth-records.js</c> from a
        /// pre-existing log line rather than written by a live birth. Such a record has only
        /// what the line carried: no category snapshot, no mystery/twin flags, and a
        /// date-only <see cref="bornAt"/>.
        /// </summary>
        [BsonIgnoreIfDefault]
        public bool backfilled { get; set; }

        public bool IsMixedBrood => childSpecies != null && childSpecies.Count > 0;
    }

    public class FeedbackEntry
    {
        [BsonId]
        [BsonRepresentation(BsonType.ObjectId)]
        public ObjectId Id { get; set; }
        public string submitterUserName { get; set; }    // login name (survives renames)
        public string submitterDisplayName { get; set; } // snapshot at submit time
        public string category { get; set; }             // "general" | "bug" | "idea" | "other"
        public string text { get; set; }
        [BsonIgnoreIfNull]
        public string sourceChannel { get; set; }        // channel name, or null if PM
        public DateTime submittedAt { get; set; }
    }
}
