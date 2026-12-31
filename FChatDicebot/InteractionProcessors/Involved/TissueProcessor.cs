using FChatDicebot.Database;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;

namespace FChatDicebot.InteractionProcessors.Involved
{
    /// <summary>
    /// <c>!tissue</c> / <c>!givetissue</c>: a tissue a resident used on a substance, which whoever
    /// typed the command names. The substance travels as the keepsake's line. The limit is one from
    /// each person per Chateau day, whatever it was used for, and it sits on whoever keeps the tissue.
    /// </summary>
    public class TissueProcessor : KeepsakeProcessor
    {
        /// <summary>The asking verb, which is also the interaction type and the eicon slot.</summary>
        public const string Verb = "tissue";
        public const string GiveVerb = "givetissue";

        /// <summary>The identifier category a tissue can be used on.</summary>
        public const string SubstanceCategory = "substance";

        // Prompts only call a tissue damp when it would be. A new substance is safe left out.
        private static readonly HashSet<string> Wet = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "cum", "drink", "golden", "goo", "lustessence", "milk", "pre", "saliva", "sap", "sweat", "water",
        };

        private static readonly RoleSpec TissueRoles =
            RoleSpec.Invertible(primaryVerb: Verb, invertedVerb: GiveVerb);

        public TissueProcessor(IChateauDatabase database) : base(database) { }
        public TissueProcessor() : base() { }

        public override RoleSpec Roles => TissueRoles;
        public override string InteractionType => Verb;

        /// <summary>Timer on the holder, one per person they have a tissue from.</summary>
        public static string TimerKey(string subject)
        {
            return "tissue_of_" + subject;
        }

        public override string GetPromisePhrase(string typedVerb, string otherName, bool toPledger)
        {
            return Roles.IsInverted(typedVerb)
                ? "give " + otherName + " a used tissue"
                : base.GetPromisePhrase(typedVerb, otherName, toPledger);
        }

        public override string GetInteractionVerb(VerbTense tense)
        {
            const string what = " a used tissue from";
            switch (tense)
            {
                case VerbTense.Past:    return "collected" + what;
                case VerbTense.Present: return "collects" + what;
                case VerbTense.Future:  return "will collect" + what;
                default:                return "collect" + what;
            }
        }

        protected override Collectible CreateItem(Profile subject, string line)
        {
            return new UsedTissue { substance = line ?? UsedTissue.DefaultSubstance };
        }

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
                    + " has already used a tissue for you today! Give them time to make another mess, you can ask again in " + wait + "."
                : (holderProfile.displayName ?? holder)
                    + " already has a tissue from you today! You can offer another in " + wait + ".";
        }

        /// <summary>
        /// Refuses when what makes the substance is broken. Not for saliva: a broken mouth only
        /// drools more.
        /// </summary>
        protected override string CheckSubject(string subject, string line)
        {
            string substance = line ?? UsedTissue.DefaultSubstance;
            return string.Equals(substance, "saliva", StringComparison.OrdinalIgnoreCase)
                ? null
                : SubstanceBodyparts.CheckBreakBlock(Database, subject, substance, "too broken to make a mess of a tissue.");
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
            "Using your own tissues is just good hygiene! Name another resident to ask, or use !" + GiveVerb
            + " to offer yours to someone else.";

        protected override string CompletionText(Profile holder, Profile subject, int serial, string line)
        {
            return (subject?.displayName ?? "Someone") + " wipes up their " + SubstanceText(line) + ", and "
                + (holder?.displayName ?? "someone")
                + " takes their time to appreciate it before putting it away for safekeeping, automagically labeled [b]#"
                + serial + "[/b] for the record books.";
        }

        protected override string BuildConsentWarning(Profile initiatorProfile, Profile recipientProfile, string identifier)
        {
            string initName = initiatorProfile?.displayName ?? "Someone";
            string recName = recipientProfile?.displayName ?? "you";
            string line = ParseLineFromIdentifier(identifier);

            return Roles.IsInverted(ParseTypeFromIdentifier(identifier))
                ? initName + " has a used tissue " + (Wet.Contains(line ?? UsedTissue.DefaultSubstance) ? "still damp with" : "covered in")
                    + " their " + SubstanceText(line) + " for " + recName + "! Do you !consent to keeping it?"
                : initName + " wants a tissue used to clean up " + recName + " " + SubstanceText(line)
                    + " for their collection! Do you !consent to giving it a good wipe?";
        }

        private static string SubstanceText(string line)
        {
            return Utils.SubstanceToText(line ?? UsedTissue.DefaultSubstance);
        }
    }
}
