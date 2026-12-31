using FChatDicebot.Database;
using FChatDicebot.Model;
using System;

namespace FChatDicebot.InteractionProcessors.Involved
{
    /// <summary>
    /// <c>!autograph</c> / <c>!giveautograph</c>: a resident's signature, with a line of their own if
    /// they like. Asked for one, a resident answers with <c>!consent</c> or with <c>!sign</c>, which
    /// adds the line. The limit is one from each person per Chateau day, and it sits on whoever keeps
    /// the autograph.
    /// </summary>
    public class AutographProcessor : KeepsakeProcessor
    {
        /// <summary>The asking verb, which is also the interaction type and the eicon slot.</summary>
        public const string Verb = "autograph";
        public const string GiveVerb = "giveautograph";
        public const string SignVerb = "sign";

        /// <summary>Longest line that fits, bbcode included.</summary>
        public const int MaxLineLength = 100;

        private static readonly RoleSpec AutographRoles =
            RoleSpec.Invertible(primaryVerb: Verb, invertedVerb: GiveVerb);

        public AutographProcessor(IChateauDatabase database) : base(database) { }
        public AutographProcessor() : base() { }

        public override RoleSpec Roles => AutographRoles;
        public override string InteractionType => Verb;

        /// <summary>Timer on the holder, one per person they have an autograph from.</summary>
        public static string TimerKey(string subject)
        {
            return "autograph_of_" + subject;
        }

        public override string GetPromisePhrase(string typedVerb, string otherName, bool toPledger)
        {
            return Roles.IsInverted(typedVerb)
                ? "give " + otherName + " an autograph"
                : base.GetPromisePhrase(typedVerb, otherName, toPledger);
        }

        public override string GetInteractionVerb(VerbTense tense)
        {
            const string what = " an autograph from";
            switch (tense)
            {
                case VerbTense.Past:    return "collected" + what;
                case VerbTense.Present: return "collects" + what;
                case VerbTense.Future:  return "will collect" + what;
                default:                return "collect" + what;
            }
        }

        protected override Collectible CreateItem(Profile subject, string line) => new Autograph { line = line };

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
                    + " has already signed for you today! Give their hand a rest, you can ask for another in " + wait + "."
                : (holderProfile.displayName ?? holder)
                    + " already has your autograph from today! You can offer another in " + wait + ".";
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
            "Signing your own collection won't make it worth more! Name another resident to ask, or use !" + GiveVerb
            + " to offer yours to someone else.";

        protected override string CompletionText(Profile holder, Profile subject, int serial, string line)
        {
            return (subject?.displayName ?? "Someone") + " signs " + (Autograph.Quote(line) ?? "their name")
                + " with a flourish and hands it to " + (holder?.displayName ?? "someone")
                + ", label [b]#" + serial + "[/b] included.";
        }

        protected override string BuildConsentWarning(Profile initiatorProfile, Profile recipientProfile, string identifier)
        {
            string initName = initiatorProfile?.displayName ?? "Someone";
            string recName = recipientProfile?.displayName ?? "you";

            if (Roles.IsInverted(ParseTypeFromIdentifier(identifier)))
            {
                string quoted = Autograph.Quote(ParseLineFromIdentifier(identifier));
                return initName + " wants to give " + recName + " their autograph"
                    + (quoted == null ? "" : ", signed " + quoted) + "! Do you !consent to keeping it?";
            }

            return initName + " wants an autograph from " + recName + " for their collection! "
                + "Do you !consent to signing your name, or would you like to !" + SignVerb + " " + initName
                + " \"and include custom text\"?";
        }
    }
}
