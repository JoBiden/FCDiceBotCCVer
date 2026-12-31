using FChatDicebot.Database;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;

namespace FChatDicebot.InteractionProcessors.Involved
{
    /// <summary>
    /// Backs the asking and offering verbs for one <see cref="ClothingKind"/>
    /// (<c>!socks</c> / <c>!givesocks</c>). <see cref="InteractionProcessorRegistry"/> holds one
    /// instance per kind, under both of its verbs.
    ///
    /// <para>
    /// The resident who didn't type the command consents either way; the verb decides who gives and
    /// who gets. For <see cref="RoleSpec"/> the <b>holder</b> is the acting party, since theirs is
    /// the collection that changes. The <b>subject</b> is whose article it was: their name is frozen
    /// onto the item, their eicon shows, and theirs is the daily limit.
    /// </para>
    ///
    /// <para>
    /// The limit is on the giver because it follows from getting dressed: one of each article a day
    /// to part with, whoever receives it. Collecting has no limit.
    /// </para>
    /// </summary>
    public class ClothingProcessor : InteractionProcessorBase
    {
        public ClothingKind Kind { get; }

        public ClothingProcessor(ClothingKind kind, IChateauDatabase database) : base(database)
        {
            Kind = kind;
        }

        public ClothingProcessor(ClothingKind kind) : base()
        {
            Kind = kind;
        }

        public override RoleSpec Roles => Kind.Roles;
        public override string InteractionType => Kind.Verb;
        public override string InvestmentLevel => "involved";

        /// <summary>Clothing isn't a body part; the custom eicon shows through <see cref="EiconOwner"/>.</summary>
        public override BodypartEiconRule BodypartEiconRule => null;

        /// <summary>A resident decides what their own clothes look like, whoever ends up with them.</summary>
        public override InteractionEiconOwner EiconOwner => InteractionEiconOwner.Counterpart;

        // No CooldownRule: CooldownSpec can't say "whichever side is giving", so the commands write
        // their own help and the refusal states the limit where it applies.

        public override string GetPromisePhrase(string typedVerb, string otherName, bool toPledger)
        {
            return Roles.IsInverted(typedVerb)
                ? "give " + otherName + (Kind.IsPair ? " a pair of " + Kind.Plural : " a " + Kind.Article)
                : GetInteractionVerb(VerbTense.Infinitive) + " " + otherName;
        }

        public override string GetInteractionVerb(VerbTense tense)
        {
            string what = (Kind.IsPair ? Kind.Plural : "a " + Kind.Article) + " from";
            switch (tense)
            {
                case VerbTense.Past:    return "collected " + what;
                case VerbTense.Present: return "collects " + what;
                case VerbTense.Future:  return "will collect " + what;
                default:                return "collect " + what;
            }
        }

        /// <summary>
        /// The typed verb, stashed for the base class's status-effect redirect. Null before
        /// <see cref="ProcessInteraction"/> runs, which leaves the base on its recipient default.
        /// </summary>
        protected override string ResolveTypedVerb(string identifier)
        {
            return _lastTypedVerb;
        }

        private string _lastTypedVerb;

        // -------------------------------------------------------------------
        // Validation
        // -------------------------------------------------------------------

        /// <summary>
        /// The consent-time check. The verb travels on the identifier, and a failure is shown to the
        /// resident consenting, so the limit is worded to them.
        /// </summary>
        public override ValidationResult ValidateInteraction(string initiator, string recipient, string identifier)
        {
            return Validate(initiator, recipient, identifier, ParseTypeFromIdentifier(identifier), reader: recipient);
        }

        /// <summary>The command-time check, worded to the resident who typed it.</summary>
        public ValidationResult ValidateInteraction(string initiator, string recipient, string identifier, string typedVerb)
        {
            return Validate(initiator, recipient, identifier, typedVerb, reader: initiator);
        }

        private ValidationResult Validate(
            string initiator, string recipient, string identifier, string typedVerb, string reader)
        {
            var baseValidation = base.ValidateInteraction(initiator, recipient, identifier);
            if (!baseValidation.IsValid) return baseValidation;

            if (string.Equals(initiator, recipient, StringComparison.Ordinal))
            {
                return ValidationResult.Failure(SelfTargetText);
            }

            string refusal = CheckGivenToday(Roles.ResolveCounterpart(typedVerb, initiator, recipient), reader);
            return refusal == null ? ValidationResult.Success() : ValidationResult.Failure(refusal);
        }

        /// <summary>Why this giver has none left today, worded for <paramref name="reader"/>, or null if they do.</summary>
        private string CheckGivenToday(string giver, string reader)
        {
            Profile giverProfile = Database.GetProfile(giver);
            DateTime? until = Kind.GivenAwayUntil(giverProfile);
            if (until == null) return null;

            bool readerIsGiver = string.Equals(giver, reader, StringComparison.Ordinal);
            return GivenTodayMessage(
                readerIsGiver ? null : giverProfile.displayName ?? giver, until.Value - DateTime.UtcNow);
        }

        /// <summary>Refusal for the daily limit. A null <paramref name="giverName"/> addresses the giver.</summary>
        public string GivenTodayMessage(string giverName, TimeSpan remaining)
        {
            string who = giverName == null
                ? "You've already given away your " + Kind.Article + " for today! You"
                : giverName + " has already given away their " + Kind.Article + " for today! They";
            return who + " can part with another" + (Kind.IsPair ? " pair" : "")
                + " in " + Utils.GetHoursMinutesPrint(remaining) + ".";
        }

        /// <summary>Refusal for a self-target. There is no one to ask.</summary>
        public string SelfTargetText =>
            "Your own " + Kind.Article + (Kind.IsPair ? " are" : " is") + " already yours! Name another resident to ask, "
            + "or use !" + Kind.GiveVerb + " to offer " + (Kind.IsPair ? "a pair" : "one") + " to someone else.";

        // -------------------------------------------------------------------
        // Processing
        // -------------------------------------------------------------------

        public override string ProcessInteraction(PendingCommand command)
        {
            Interaction interaction = command.pendingInteraction;
            string typedVerb = interaction.type;
            _lastTypedVerb = typedVerb;

            string holder = Roles.ResolveActor(typedVerb, interaction.initiator, interaction.recipient);
            string giver = Roles.ResolveCounterpart(typedVerb, interaction.initiator, interaction.recipient);

            // Another request for the same giver may have been consented to while this one waited.
            // Serial 0 keeps the channel quiet, and the initiator is told privately.
            string refusal = CheckGivenToday(giver, reader: interaction.initiator);
            if (refusal != null)
            {
                _lastInitiatorPrivateMessage = refusal;
                interaction.identifier = ComposeIdentifier(typedVerb, 0);
                Database.AddInteraction(interaction);
                Database.DeletePendingCommand(command.Id);
                return InteractionType;
            }

            DateTime now = DateTime.UtcNow;
            Clothing item = Kind.Create();
            item.serial = Database.ClaimCollectibleSerials(1);
            item.subjectName = giver;
            item.acquiredAt = now;

            List<Collectible> held = Database.GetProfile(holder).collectibles ?? new List<Collectible>();
            held.Add(item);
            Database.SetCollectibles(holder, held);

            Database.SetTimer(giver, Kind.GivenTimerKey, new CoolDown
            {
                timerStart = now,
                timerEnd = now.Date.AddDays(1),
            });

            // The serial reaches GetCompletionMessage on the identifier, as in MilkProcessor.
            interaction.identifier = ComposeIdentifier(typedVerb, item.serial);
            Database.AddInteraction(interaction);

            // Like milkgive/milktake: whoever collects takes "give", whoever parts with it "take".
            bool initiatorHolds = !Roles.IsInverted(typedVerb);
            IncrementDifferentCounts(interaction.initiator, interaction.recipient,
                Kind.Verb + (initiatorHolds ? "give" : "take"),
                Kind.Verb + (initiatorHolds ? "take" : "give"));

            Database.DeletePendingCommand(command.Id);
            return InteractionType;
        }

        // -------------------------------------------------------------------
        // Messages
        // -------------------------------------------------------------------

        public override string GetCompletionMessage(Profile initiatorProfile, Profile recipientProfile, string identifier)
        {
            int serial = ParseSerialFromIdentifier(identifier);
            if (serial <= 0) return string.Empty;

            string typedVerb = ParseTypeFromIdentifier(identifier);
            Profile holderProfile = Roles.ResolveActorProfile(typedVerb, initiatorProfile, recipientProfile);
            Profile giverProfile = ReferenceEquals(holderProfile, initiatorProfile)
                ? recipientProfile
                : initiatorProfile;

            return (holderProfile?.displayName ?? "Someone") + " thoroughly appreciates the " + Kind.Article
                + " from " + (giverProfile?.displayName ?? "someone")
                + ", automagically labeled [b]#" + serial + "[/b] for the record books.";
        }

        protected override string ConsentVerb(string identifier) => ParseTypeFromIdentifier(identifier);

        protected override string BuildConsentWarning(Profile initiatorProfile, Profile recipientProfile, string identifier)
        {
            string initName = initiatorProfile?.displayName ?? "Someone";
            string recName = recipientProfile?.displayName ?? "you";

            if (Roles.IsInverted(ParseTypeFromIdentifier(identifier)))
            {
                return initName + " wants to give " + recName + " the " + Kind.Article + " they have on them! "
                    + "Do you !consent to keeping " + Kind.Them + "?";
            }

            return initName + " wants to take the " + Kind.Article + " off " + recName + " for their collection! "
                + "Do you !consent to parting with " + Kind.Them + "?";
        }

        // -------------------------------------------------------------------
        // Identifier payload: "{typedVerb}|{serial}"
        // -------------------------------------------------------------------

        public static string ComposeIdentifier(string typedVerb, int serial)
        {
            return IdentifierPayload.Compose(typedVerb, serial);
        }

        public string ParseTypeFromIdentifier(string identifier)
        {
            string head = IdentifierPayload.ExtractHead(identifier);
            return string.IsNullOrEmpty(head) ? InteractionType : head;
        }

        /// <summary>-1 when no serial was recorded, as opposed to the deliberate 0 of a lost race.</summary>
        public static int ParseSerialFromIdentifier(string identifier)
        {
            return IdentifierPayload.ExtractTailOr(identifier, -1);
        }
    }
}
