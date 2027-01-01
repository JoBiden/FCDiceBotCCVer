using FChatDicebot.Database;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;

namespace FChatDicebot.InteractionProcessors.Involved
{
    /// <summary>
    /// Backs a pair of verbs that put one numbered item in a collection: an asking verb
    /// (<c>!socks</c>, <c>!portrait</c>) and an offering one (<c>!givesocks</c>,
    /// <c>!giveportrait</c>). A subclass supplies the item, its limit and its wording.
    ///
    /// <para>
    /// The resident who didn't type the command consents either way; the verb decides who gives and
    /// who gets. For <see cref="RoleSpec"/> the <b>holder</b> is the acting party, since theirs is
    /// the collection that changes. The <b>subject</b> is who the item is of or from: their name is
    /// frozen onto it, and their eicon shows.
    /// </para>
    /// </summary>
    public abstract class KeepsakeProcessor : InteractionProcessorBase
    {
        protected KeepsakeProcessor(IChateauDatabase database) : base(database) { }
        protected KeepsakeProcessor() : base() { }

        public override string InvestmentLevel => "involved";

        /// <summary>Not about a body part; the custom eicon shows through <see cref="EiconOwner"/>.</summary>
        public override BodypartEiconRule BodypartEiconRule => null;

        /// <summary>A resident decides what their own things look like, whoever ends up with them.</summary>
        public override InteractionEiconOwner EiconOwner => InteractionEiconOwner.Counterpart;

        // No CooldownRule: CooldownSpec can't say "whichever side is giving", so the commands write
        // their own help and the refusal states the limit where it applies.

        /// <summary>
        /// A new item from this subject, without its number, name or date. <paramref name="line"/> is
        /// the one thing decided about it in words, or null: what an autograph says, or what a tissue was
        /// used for.
        /// </summary>
        protected abstract Collectible CreateItem(Profile subject, string line);

        /// <summary>Why the limit stops this exchange, worded for <paramref name="reader"/>, or null.</summary>
        protected abstract string CheckLimit(string holder, string subject, string reader);

        /// <summary>
        /// Why the subject can't part with this right now, or null. <paramref name="line"/> is what
        /// <see cref="CreateItem"/> would be given.
        /// </summary>
        protected virtual string CheckSubject(string subject, string line) => null;

        /// <summary>
        /// Why a request this resident already has waiting stops a new one, or null. Asked only when the
        /// command is typed: at consent, the waiting request is the one being answered.
        /// </summary>
        protected virtual string CheckOpenOffers(string initiator) => null;

        /// <summary>Starts the limit once an item has been made.</summary>
        protected abstract void StartLimit(string holder, string subject, DateTime now);

        /// <summary>Refusal for a self-target. There is no one to ask.</summary>
        public abstract string SelfTargetText { get; }

        protected abstract string CompletionText(Profile holder, Profile subject, int serial, string line);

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
            ValidationResult result = Validate(initiator, recipient, identifier, typedVerb, reader: initiator);
            string openOffer = result.IsValid ? CheckOpenOffers(initiator) : null;
            return openOffer == null ? result : ValidationResult.Failure(openOffer);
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

            string subject = Roles.ResolveCounterpart(typedVerb, initiator, recipient);
            string refusal = CheckLimit(Roles.ResolveActor(typedVerb, initiator, recipient), subject, reader)
                ?? CheckSubject(subject, ParseLineFromIdentifier(identifier));
            return refusal == null ? ValidationResult.Success() : ValidationResult.Failure(refusal);
        }

        // -------------------------------------------------------------------
        // Processing
        // -------------------------------------------------------------------

        public override string ProcessInteraction(PendingCommand command)
        {
            Interaction interaction = command.pendingInteraction;
            string typedVerb = interaction.type;
            _lastTypedVerb = typedVerb;
            string line = ParseLineFromIdentifier(interaction.identifier);

            string holder = Roles.ResolveActor(typedVerb, interaction.initiator, interaction.recipient);
            string subject = Roles.ResolveCounterpart(typedVerb, interaction.initiator, interaction.recipient);

            // A competing request may have been consented to while this one waited. Serial 0 keeps
            // the channel quiet, and the initiator is told privately.
            string refusal = CheckLimit(holder, subject, reader: interaction.initiator);
            if (refusal != null)
            {
                _lastInitiatorPrivateMessage = refusal;
                interaction.identifier = ComposeIdentifier(typedVerb, 0, line);
                Database.AddInteraction(interaction);
                Database.DeletePendingCommand(command.Id);
                return InteractionType;
            }

            DateTime now = DateTime.UtcNow;
            Collectible item = CreateItem(Database.GetProfile(subject), line);
            item.serial = Database.ClaimCollectibleSerials(1);
            item.subjectName = subject;
            item.acquiredAt = now;

            List<Collectible> held = Database.GetProfile(holder).collectibles ?? new List<Collectible>();
            held.Add(item);
            Database.SetCollectibles(holder, held);

            StartLimit(holder, subject, now);

            // The serial reaches GetCompletionMessage on the identifier, as in MilkProcessor.
            interaction.identifier = ComposeIdentifier(typedVerb, item.serial, line);
            Database.AddInteraction(interaction);

            // Like milkgive/milktake: whoever collects takes "give", whoever parts with it "take".
            bool initiatorHolds = !Roles.IsInverted(typedVerb);
            IncrementDifferentCounts(interaction.initiator, interaction.recipient,
                InteractionType + (initiatorHolds ? "give" : "take"),
                InteractionType + (initiatorHolds ? "take" : "give"));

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

            bool initiatorHolds = !Roles.IsInverted(ParseTypeFromIdentifier(identifier));
            return CompletionText(
                initiatorHolds ? initiatorProfile : recipientProfile,
                initiatorHolds ? recipientProfile : initiatorProfile, serial,
                ParseLineFromIdentifier(identifier));
        }

        protected override string ConsentVerb(string identifier) => ParseTypeFromIdentifier(identifier);

        // -------------------------------------------------------------------
        // Identifier payload: "{typedVerb}|{serial}", then "|{line}" if there is one
        // -------------------------------------------------------------------

        public static string ComposeIdentifier(string typedVerb, int serial, string line = null)
        {
            string payload = IdentifierPayload.Compose(typedVerb, serial);
            return string.IsNullOrEmpty(line) ? payload : payload + IdentifierPayload.Separator + line;
        }

        public string ParseTypeFromIdentifier(string identifier)
        {
            string head = IdentifierPayload.ExtractHead(identifier);
            return string.IsNullOrEmpty(head) ? InteractionType : head;
        }

        /// <summary>-1 when no serial was recorded, as opposed to the deliberate 0 of a lost race.</summary>
        public static int ParseSerialFromIdentifier(string identifier)
        {
            string[] parts = Split(identifier);
            return parts.Length > 1 && int.TryParse(parts[1], out int serial) ? serial : -1;
        }

        /// <summary>The line <see cref="CreateItem"/> is given, or null.</summary>
        public static string ParseLineFromIdentifier(string identifier)
        {
            string[] parts = Split(identifier);
            return parts.Length > 2 ? parts[2] : null;
        }

        // At most three parts, so a line can contain the separator.
        private static string[] Split(string identifier)
        {
            return (identifier ?? "").Split(new[] { IdentifierPayload.Separator }, 3);
        }
    }
}
