using FChatDicebot.Database;
using FChatDicebot.Model;
using System;

namespace FChatDicebot.InteractionProcessors.Involved
{
    /// <summary>
    /// <c>!shedding</c> / <c>!giveshedding</c>: something a resident sheds, which depends on their
    /// species as it is given. See <see cref="SheddingPiece"/>. The limit is one from each person per
    /// Chateau day, and it sits on whoever keeps the shedding.
    /// </summary>
    public class SheddingProcessor : KeepsakeProcessor
    {
        /// <summary>The asking verb, which is also the interaction type and the eicon slot.</summary>
        public const string Verb = "shedding";
        public const string GiveVerb = "giveshedding";

        private static readonly RoleSpec SheddingRoles =
            RoleSpec.Invertible(primaryVerb: Verb, invertedVerb: GiveVerb);

        public SheddingProcessor(IChateauDatabase database) : base(database) { }
        public SheddingProcessor() : base() { }

        public override RoleSpec Roles => SheddingRoles;
        public override string InteractionType => Verb;

        /// <summary>Timer on the holder, one per person they have a shedding from.</summary>
        public static string TimerKey(string subject)
        {
            return "shedding_of_" + subject;
        }

        public override string GetPromisePhrase(string typedVerb, string otherName, bool toPledger)
        {
            return Roles.IsInverted(typedVerb)
                ? "give " + otherName + " a shedding"
                : base.GetPromisePhrase(typedVerb, otherName, toPledger);
        }

        public override string GetInteractionVerb(VerbTense tense)
        {
            const string what = " a shedding from";
            switch (tense)
            {
                case VerbTense.Past:    return "collected" + what;
                case VerbTense.Present: return "collects" + what;
                case VerbTense.Future:  return "will collect" + what;
                default:                return "collect" + what;
            }
        }

        protected override Collectible CreateItem(Profile subject, string line) => Shedding.Of(subject);

        protected override string CheckLimit(string holder, string subject, string reader)
        {
            Profile holderProfile = Database.GetProfile(holder);
            if (holderProfile?.timers == null
                || !holderProfile.timers.TryGetValue(TimerKey(subject), out CoolDown timer)
                || DateTime.UtcNow >= timer.timerEnd)
            {
                return null;
            }

            string wait = Utils.GetHoursMinutesPrint(timer.timerEnd - DateTime.UtcNow);
            return string.Equals(holder, reader, StringComparison.Ordinal)
                ? (Database.GetDisplayName(subject) ?? subject)
                    + " has already shed something for you today! Give them time to grow it back, you can ask for another in " + wait + "."
                : (holderProfile.displayName ?? holder)
                    + " already has something you shed today! You can offer another in " + wait + ".";
        }

        protected override void StartLimit(string holder, string subject, DateTime now)
        {
            Database.SetTimer(holder, TimerKey(subject), new CoolDown
            {
                timerStart = now,
                timerEnd = now.Date.AddDays(1),
            });
        }

        public override string SelfTargetText =>
            "You're already covered in your own! Name another resident to ask, or use !" + GiveVerb
            + " to offer yours to someone else.";

        protected override string CompletionText(Profile holder, Profile subject, int serial, string line)
        {
            return (subject?.displayName ?? "Someone") + " sheds " + SheddingPiece.For(subject).OneOf("their")
                + ", and " + (holder?.displayName ?? "someone")
                + " tucks it away for safekeeping, automagically labeled [b]#" + serial + "[/b] for the record books.";
        }

        protected override string BuildConsentWarning(Profile initiatorProfile, Profile recipientProfile, string identifier)
        {
            string initName = initiatorProfile?.displayName ?? "Someone";
            string recName = recipientProfile?.displayName ?? "you";

            return Roles.IsInverted(ParseTypeFromIdentifier(identifier))
                ? initName + " has shed " + SheddingPiece.For(initiatorProfile).OneOf("their") + ", and wants " + recName
                    + " to have it! Do you !consent to keeping it?"
                : initName + " would love a little something " + recName + " has shed for their collection! "
                    + "Do you !consent to parting with " + SheddingPiece.For(recipientProfile).OneOf("your") + "?";
        }
    }
}
