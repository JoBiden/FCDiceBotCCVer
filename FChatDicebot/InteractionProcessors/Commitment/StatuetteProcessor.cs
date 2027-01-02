using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;
using System;
using System.Linq;

namespace FChatDicebot.InteractionProcessors.Commitment
{
    /// <summary>
    /// <c>!givestatuette</c>: a resident gives away the one statuette of themself they carry. It can't
    /// be asked for, so <see cref="Verb"/> names the interaction and its eicon slot but is no command
    /// and isn't in <see cref="InteractionProcessorRegistry"/>. See <see cref="StatuetteCarry"/>.
    /// </summary>
    public class StatuetteProcessor : KeepsakeProcessor
    {
        public const string Verb = "statuette";
        public const string GiveVerb = "givestatuette";

        private static readonly RoleSpec StatuetteRoles =
            RoleSpec.Invertible(primaryVerb: Verb, invertedVerb: GiveVerb);

        public StatuetteProcessor(IChateauDatabase database) : base(database) { }
        public StatuetteProcessor() : base() { }

        public override RoleSpec Roles => StatuetteRoles;
        public override string InteractionType => Verb;

        /// <summary>Above the other keepsakes, since another to give has to be worked for.</summary>
        public override string InvestmentLevel => "commitment";

        public override string GetPromisePhrase(string typedVerb, string otherName, bool toPledger)
        {
            return "give " + otherName + " a statuette";
        }

        public override string GetInteractionVerb(VerbTense tense)
        {
            const string what = " a statuette to";
            switch (tense)
            {
                case VerbTense.Past:    return "gave" + what;
                case VerbTense.Present: return "gives" + what;
                case VerbTense.Future:  return "will give" + what;
                default:                return "give" + what;
            }
        }

        protected override Collectible CreateItem(Profile subject, string line) => Statuette.Of(subject);

        protected override string CheckLimit(string holder, string subject, string reader)
        {
            if (StatuetteCarry.IsCarrying(Database.GetProfile(subject), DateTime.UtcNow)) return null;

            return string.Equals(subject, reader, StringComparison.Ordinal)
                ? "You've already given your statuette away! Go !work or !volunteer as an artist, and sometimes you'll come away with another. Otherwise, wait for January 1. New year, new statuettes!"
                : (Database.GetDisplayName(subject) ?? subject) + " has already given their statuette to someone else.";
        }

        /// <summary>
        /// There is only one to give, so an unanswered offer holds it. The offer lapses like any other
        /// request, and <c>!oops</c> takes it back sooner.
        /// </summary>
        protected override string CheckOpenOffers(string initiator)
        {
            DateTime cutoff = DateTime.UtcNow.AddMinutes(-GroupInteractionResolver.PendingMinutesKeep);
            PendingCommand offer = Database.GetPendingCommandsByInitiator(initiator)
                .FirstOrDefault(p => p.pendingInteraction?.type == GiveVerb && p.startTime >= cutoff);
            if (offer == null) return null;

            string other = offer.awaitingConsentFrom;
            return "You're already holding your statuette out to " + (Database.GetDisplayName(other) ?? other)
                + ", and you only have the one! Wait for their answer, or use !oops to take the offer back first.";
        }

        protected override void StartLimit(string holder, string subject, DateTime now)
        {
            Database.SetTimer(subject, StatuetteCarry.TimerKey, StatuetteCarry.Given(now));
        }

        public override string SelfTargetText =>
            "You're already the best likeness of you there is! Name another resident to give your statuette to.";

        protected override string CompletionText(Profile holder, Profile subject, int serial, string line)
        {
            return (subject?.displayName ?? "Someone") + " hands " + (holder?.displayName ?? "someone")
                + " a little stone statuette of themself. It's awfully heavy for something that fits in one hand... that must be the sentiment! "
                + StoriedItem.Recognized(serial) + " "
                + "Go !work or !volunteer as an artist, and sometimes you'll come away with another of your own to give, "
                + "or wait for the new year when it's made sure everyone has their own likeness in tiny statue form.";
        }

        protected override string BuildConsentWarning(Profile initiatorProfile, Profile recipientProfile, string identifier)
        {
            return (initiatorProfile?.displayName ?? "Someone") + " wants " + (recipientProfile?.displayName ?? "you")
                + " to have the single statuette of themself they can carry! "
                + "[b]There is no guarantee they will have another to give before the new year. "
                + "Something tells you it would be unbearable to part with it once in your possession.[/b] "
                + "Do you !consent to keeping it?";
        }
    }
}
