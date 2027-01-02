using System;
using System.Collections.Generic;
using System.Linq;
using FChatDicebot.InteractionProcessors;
using FChatDicebot.Model;

namespace FChatDicebot.Preferences
{
    /// <summary>The four answers a resident can give.</summary>
    public static class PreferenceAnswer
    {
        public const string Ask = "ask";
        public const string Yes = "yes";
        public const string Warn = "warn";
        public const string No = "no";

        /// <summary>The more cautious of two answers, where null means nothing was set.</summary>
        internal static string Worst(string a, string b)
        {
            return Caution(a) >= Caution(b) ? a : b;
        }

        internal static bool IsReluctant(string answer)
        {
            return answer == Warn || answer == No;
        }

        private static int Caution(string answer)
        {
            return answer == No ? 4 : answer == Warn ? 3 : answer == Ask ? 2 : answer == Yes ? 1 : 0;
        }
    }

    /// <summary>What an answer can be about.</summary>
    public static class PreferenceKind
    {
        public const string Interaction = "interaction";
        public const string Tier = "tier";
        public const string Person = "person";
        public const string Part = "part";
        public const string Fluid = "fluid";
        public const string Scent = "scent";
        public const string Vice = "vice";
        public const string Curse = "curse";
        public const string Parasite = "parasite";
        public const string Bill = "bill";
        public const string Dare = "dare";

        /// <summary>Parts and fluids describe a body, so a yes to one never consents to anything.</summary>
        public static bool IsBody(string kind)
        {
            return kind == Part || kind == Fluid;
        }
    }

    /// <summary>
    /// One thing a resident might be asked for: who asks, by which command, and the exact part, fluid,
    /// scent, vice, curse or parasite of it, if it names one.
    /// </summary>
    public class ConsentAsk
    {
        public string Person;
        public string Interaction;
        public string Tier;
        public string ThingKind;
        public string Thing;

        public bool IsBill { get { return ThingKind == PreferenceKind.Bill; } }

        /// <summary>The interaction that <c>!pay</c> is remembered under, whichever way the payment goes.</summary>
        public const string Pay = "pay";
        private const string PaymentGive = "paymentgive";
        private const string PaymentReceive = "paymentreceive";

        public static ConsentAsk From(Interaction interaction)
        {
            return Of(interaction.initiator, interaction.type, interaction.identifier);
        }

        /// <param name="tier">Looked up when left out.</param>
        public static ConsentAsk Of(string person, string interactionType, string identifier, string tier = null)
        {
            string type = (interactionType ?? string.Empty).ToLowerInvariant();
            var ask = new ConsentAsk
            {
                Person = person,
                Interaction = type == PaymentGive || type == PaymentReceive ? Pay : type,
                Tier = tier ?? InteractionProcessorRegistry.GetProcessor(type == Pay ? PaymentGive : type)?.InvestmentLevel.ToLowerInvariant(),
            };

            if (type == PaymentReceive)
            {
                ask.ThingKind = PreferenceKind.Bill;
            }
            else if (ThingKinds.TryGetValue(type, out ask.ThingKind))
            {
                ask.Thing = IdentifierPayload.ExtractHead(identifier);
            }
            return ask;
        }

        /// <summary>
        /// The interactions that name something of the recipient's. Not <c>!feed</c>, <c>!letdrink</c>
        /// or <c>!consume</c>, where the part or fluid belongs to whoever typed it.
        /// </summary>
        private static readonly Dictionary<string, string> ThingKinds = new Dictionary<string, string>
        {
            { "mark", PreferenceKind.Part }, { "golden", PreferenceKind.Part }, { "break", PreferenceKind.Part },
            { "milk", PreferenceKind.Fluid }, { "drinkfrom", PreferenceKind.Fluid },
            { "odorize", PreferenceKind.Scent }, { "dose", PreferenceKind.Vice },
            { "curse", PreferenceKind.Curse }, { "infest", PreferenceKind.Parasite },
        };

        /// <summary>The command that gives someone a scent, vice, curse or parasite.</summary>
        public static string CommandFor(string thingKind)
        {
            return ThingKinds.Where(t => t.Value == thingKind).Select(t => t.Key).FirstOrDefault();
        }

        /// <summary>The kind of thing an interaction gives someone, or null. The other way round from <see cref="CommandFor"/>.</summary>
        public static string KindGivenBy(string interaction)
        {
            string kind;
            return ThingKinds.TryGetValue(interaction, out kind) && !PreferenceKind.IsBody(kind) ? kind : null;
        }

        /// <summary>The names <c>!preferences</c> files interactions under.</summary>
        public static bool IsInteraction(string name)
        {
            string type = (name ?? string.Empty).ToLowerInvariant();
            return type == Pay || (type != PaymentGive && type != PaymentReceive && InteractionProcessorRegistry.HasProcessor(type));
        }
    }

    /// <summary>
    /// What a resident's answers add up to. Kept free of the bot and the database; the rules are
    /// written out under "Which answer wins" in the Resident-Preferences spec.
    /// </summary>
    public static class PreferenceRules
    {
        public static readonly string[] Tiers = { "casual", "involved", "commitment", "consequence" };

        /// <summary>A yes to a whole person goes no further than these.</summary>
        private static readonly string[] CoveredByPerson = { "casual", "involved" };

        public static string Decide(IEnumerable<ResidentPreference> preferences, ConsentAsk ask)
        {
            return Settled(preferences, ask) ?? PreferenceAnswer.Ask;
        }

        private static string Settled(IEnumerable<ResidentPreference> preferences, ConsentAsk ask)
        {
            if (preferences == null) return null;
            List<ResidentPreference> all = preferences.ToList();
            bool body = PreferenceKind.IsBody(ask.ThingKind);

            string personThing = ask.ThingKind == null ? null : Find(all, ask.Person, ask.ThingKind, ask.Thing);
            if (personThing != null && (!body || PreferenceAnswer.IsReluctant(personThing))) return personThing;

            string thing = ask.ThingKind == null ? null : Find(all, null, ask.ThingKind, ask.Thing);
            // Answering about this part for this person lifts what was said about it for everyone.
            string caution = PreferenceAnswer.IsReluctant(thing) && personThing == null ? thing : null;

            // Only a yes to bills themselves covers a bill.
            Func<string, string, string, string> find = (person, kind, name) =>
            {
                string answer = Find(all, person, kind, name);
                return ask.IsBill && answer == PreferenceAnswer.Yes ? null : answer;
            };

            string named = find(ask.Person, PreferenceKind.Interaction, ask.Interaction)
                ?? find(ask.Person, PreferenceKind.Tier, ask.Tier);
            if (named != null) return PreferenceAnswer.Worst(named, caution);

            string whole = find(ask.Person, PreferenceKind.Person, null);
            if (whole == PreferenceAnswer.Yes && !CoveredByPerson.Contains(ask.Tier)) whole = null;

            string general = (body ? null : thing)
                ?? find(null, PreferenceKind.Interaction, ask.Interaction)
                ?? find(null, PreferenceKind.Tier, ask.Tier);
            return PreferenceAnswer.Worst(PreferenceAnswer.Worst(whole, general), caution);
        }

        /// <summary>The answer given to exactly this, or null. A null person means everyone.</summary>
        public static string Find(IEnumerable<ResidentPreference> preferences, string person, string kind, string name)
        {
            ResidentPreference found = preferences?.FirstOrDefault(p => Is(p, person, kind, name));
            return found == null ? null : found.answer;
        }

        /// <summary>Whether this resident can be named in a dare for <paramref name="asker"/>.</summary>
        public static bool CanBeDared(Profile profile, string asker)
        {
            return !PreferenceAnswer.IsReluctant(Find(profile?.preferences, asker, PreferenceKind.Dare, null)
                ?? Find(profile?.preferences, null, PreferenceKind.Dare, null));
        }

        /// <summary>
        /// Saves one answer. "Ask" is what no answer means, so it's only written down where something
        /// broader would otherwise answer instead.
        /// </summary>
        public static void Set(Profile profile, string person, string kind, string name, string answer)
        {
            List<ResidentPreference> kept = (profile.preferences ?? new List<ResidentPreference>())
                .Where(p => !Is(p, person, kind, name)).ToList();
            if (answer != PreferenceAnswer.Ask || BroaderAnswerCovers(kept, person, kind, name))
            {
                kept.Add(new ResidentPreference { person = person, kind = kind, name = name, answer = answer });
            }
            profile.preferences = kept.Count == 0 ? null : kept;
        }

        /// <summary>Back to being asked about every interaction. What the resident has, and dares, stay.</summary>
        public static void AskAll(Profile profile)
        {
            List<ResidentPreference> kept = (profile.preferences ?? new List<ResidentPreference>())
                .Where(p => p.kind == PreferenceKind.Dare || PreferenceKind.IsBody(p.kind)).ToList();
            profile.preferences = kept.Count == 0 ? null : kept;
        }

        /// <summary>Follows a resident to a new login name. Returns whether this profile had answers about them.</summary>
        public static bool Repoint(Profile profile, string oldName, string newName)
        {
            List<ResidentPreference> about = (profile.preferences ?? new List<ResidentPreference>())
                .Where(p => p.person != null && Same(p.person, oldName)).ToList();
            about.ForEach(p => p.person = newName);
            return about.Count > 0;
        }

        private static bool BroaderAnswerCovers(List<ResidentPreference> others, string person, string kind, string name)
        {
            if (kind == PreferenceKind.Dare)
                return person != null && PreferenceAnswer.IsReluctant(Find(others, null, kind, name));
            if (PreferenceKind.IsBody(kind))
                return person != null && Find(others, null, kind, name) != null;

            // Being asked by one person only differs from nothing when everyone else is a yes.
            if (kind == PreferenceKind.Person)
                return others.Any(p => p.person == null && p.answer == PreferenceAnswer.Yes && !PreferenceKind.IsBody(p.kind));

            string tier = null, interaction = null;
            if (kind == PreferenceKind.Interaction) interaction = name;
            else if (kind == PreferenceKind.Tier) tier = name;
            else if (kind == PreferenceKind.Bill) interaction = ConsentAsk.Pay;
            else interaction = ConsentAsk.CommandFor(kind);
            if (interaction != null) tier = ConsentAsk.Of(null, interaction, null).Tier;

            return others.Any(p => p.answer != PreferenceAnswer.Ask
                && (p.person == null || Same(p.person, person))
                && p.kind != PreferenceKind.Dare && !PreferenceKind.IsBody(p.kind)
                && (person != null || kind != PreferenceKind.Tier)
                // Only a yes to bills covers a bill.
                && (kind != PreferenceKind.Bill || p.kind == PreferenceKind.Bill || p.answer != PreferenceAnswer.Yes)
                && (p.kind == PreferenceKind.Person
                    || (p.kind == PreferenceKind.Tier && Same(p.name, tier))
                    || (p.kind == PreferenceKind.Interaction
                        && (interaction != null ? Same(p.name, interaction) : Same(ConsentAsk.Of(null, p.name, null).Tier, tier)))
                    || (p.kind == kind && Same(p.name, name))));
        }

        private static bool Is(ResidentPreference p, string person, string kind, string name)
        {
            return p != null && p.kind == kind && Same(p.person, person) && Same(p.name, name);
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a ?? string.Empty, b ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }
    }
}
