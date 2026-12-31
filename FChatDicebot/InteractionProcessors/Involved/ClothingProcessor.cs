using FChatDicebot.Database;
using FChatDicebot.Model;
using System;

namespace FChatDicebot.InteractionProcessors.Involved
{
    /// <summary>
    /// Backs the asking and offering verbs for one <see cref="ClothingKind"/>
    /// (<c>!socks</c> / <c>!givesocks</c>). <see cref="InteractionProcessorRegistry"/> holds one
    /// instance per kind, under both of its verbs.
    ///
    /// <para>
    /// The limit is on the giver because it follows from getting dressed: one of each article a day
    /// to part with, whoever receives it. Collecting has no limit.
    /// </para>
    /// </summary>
    public class ClothingProcessor : KeepsakeProcessor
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

        protected override Collectible CreateItem(Profile subject, string line) => Kind.Create();

        protected override string CheckLimit(string holder, string subject, string reader)
        {
            Profile giverProfile = Database.GetProfile(subject);
            DateTime? until = Kind.GivenAwayUntil(giverProfile);
            if (until == null) return null;

            bool readerIsGiver = string.Equals(subject, reader, StringComparison.Ordinal);
            return GivenTodayMessage(
                readerIsGiver ? null : giverProfile.displayName ?? subject, until.Value - DateTime.UtcNow);
        }

        protected override void StartLimit(string holder, string subject, DateTime now)
        {
            Database.SetTimer(subject, Kind.GivenTimerKey, new CoolDown
            {
                timerStart = now,
                timerEnd = now.Date.AddDays(1),
            });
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

        public override string SelfTargetText =>
            "Your own " + Kind.Article + (Kind.IsPair ? " are" : " is") + " already yours! Name another resident to ask, "
            + "or use !" + Kind.GiveVerb + " to offer " + (Kind.IsPair ? "a pair" : "one") + " to someone else.";

        protected override string CompletionText(Profile holder, Profile subject, int serial, string line)
        {
            return (holder?.displayName ?? "Someone") + " thoroughly appreciates the " + Kind.Article
                + " from " + (subject?.displayName ?? "someone")
                + ", automagically labeled [b]#" + serial + "[/b] for the record books.";
        }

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
    }
}
