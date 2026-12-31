using FChatDicebot.Database;
using FChatDicebot.Model;
using System;

namespace FChatDicebot.InteractionProcessors.Involved
{
    /// <summary>
    /// <c>!portrait</c> / <c>!giveportrait</c>: Chroma, one of the Chateau's NPCs, paints a resident
    /// as they are at that moment. The limit is one portrait of each person a week, and it sits on
    /// whoever keeps the portrait.
    /// </summary>
    public class PortraitProcessor : KeepsakeProcessor
    {
        /// <summary>The asking verb, which is also the interaction type and the eicon slot.</summary>
        public const string Verb = "portrait";
        public const string GiveVerb = "giveportrait";
        public const int LimitDays = 7;

        private static readonly RoleSpec PortraitRoles =
            RoleSpec.Invertible(primaryVerb: Verb, invertedVerb: GiveVerb);

        public PortraitProcessor(IChateauDatabase database) : base(database) { }
        public PortraitProcessor() : base() { }

        public override RoleSpec Roles => PortraitRoles;
        public override string InteractionType => Verb;

        /// <summary>Timer on the holder, one per person they have a portrait of.</summary>
        public static string TimerKey(string subject)
        {
            return "portrait_of_" + subject;
        }

        public override string GetPromisePhrase(string typedVerb, string otherName, bool toPledger)
        {
            return Roles.IsInverted(typedVerb)
                ? "give " + otherName + " a portrait"
                : base.GetPromisePhrase(typedVerb, otherName, toPledger);
        }

        public override string GetInteractionVerb(VerbTense tense)
        {
            const string what = " a portrait of";
            switch (tense)
            {
                case VerbTense.Past:    return "collected" + what;
                case VerbTense.Present: return "collects" + what;
                case VerbTense.Future:  return "will collect" + what;
                default:                return "collect" + what;
            }
        }

        protected override Collectible CreateItem(Profile subject, string line) => Portrait.Of(subject);

        protected override string CheckLimit(string holder, string subject, string reader)
        {
            Profile holderProfile = Database.GetProfile(holder);
            if (holderProfile?.timers == null
                || !holderProfile.timers.TryGetValue(TimerKey(subject), out CoolDown timer)
                || DateTime.UtcNow >= timer.timerEnd)
            {
                return null;
            }

            string wait = Utils.GetWaitPrint(timer.timerEnd - DateTime.UtcNow);
            return string.Equals(holder, reader, StringComparison.Ordinal)
                ? "Your last portrait of " + (Database.GetDisplayName(subject) ?? subject)
                    + " is barely dry! Chroma refuses to make you another, try again in " + wait + "."
                : (holderProfile.displayName ?? holder)
                    + "'s last portrait of you is barely dry! Chroma refuses to make them another, try again in " + wait + ".";
        }

        protected override void StartLimit(string holder, string subject, DateTime now)
        {
            Database.SetTimer(holder, TimerKey(subject), new CoolDown
            {
                timerStart = now,
                timerEnd = now.AddDays(LimitDays),
            });
        }

        public override string SelfTargetText =>
            "You already have a mirror for that! Name another resident to ask, or use !" + GiveVerb
            + " to offer one of yourself to someone else.";

        protected override string CompletionText(Profile holder, Profile subject, int serial, string line)
        {
            Portrait painted = Portrait.Of(subject);
            string sitter = string.IsNullOrEmpty(painted.species) ? "them" : "the " + painted.species;
            if (!string.IsNullOrEmpty(painted.outfit)) sitter += " in " + painted.outfit;

            return (subject?.displayName ?? "Someone") + " poses so Chroma can frame them, capturing " + sitter
                + " perfectly with a few skilled spurts of ink, label [b]#" + serial + "[/b] included. Chroma uses all eight tentacles to pass his work to "
                + (holder?.displayName ?? "someone") + ", who waits for it to dry in both senses of the word.";
        }

        protected override string BuildConsentWarning(Profile initiatorProfile, Profile recipientProfile, string identifier)
        {
            string initName = initiatorProfile?.displayName ?? "Someone";
            string recName = recipientProfile?.displayName ?? "you";

            return Roles.IsInverted(ParseTypeFromIdentifier(identifier))
                ? initName + " wants to give " + recName + " a portrait of themselves! Do you !consent to keeping it?"
                : initName + " wants a portrait of " + recName + " for their collection! "
                    + "Do you !consent to posing for Chroma, the portraitist?";
        }
    }
}
