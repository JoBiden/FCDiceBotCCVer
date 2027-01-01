using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>
    /// Shared picking and rendering for every <see cref="IDiscovery"/>. Two concerns live here
    /// that no individual template should have to remember:
    ///
    /// 1. Rendering by category. Each identifier category already has a <c>Utils.*ToText</c>
    ///    helper that knows how it should read; <see cref="Render"/> dispatches to it so a
    ///    discovery never interpolates a raw identifier (Style-Guide section 6).
    /// 2. Unusable renderings. Some identifiers cannot be rendered standalone: the
    ///    name-relative locations ("in {recipient}'s room") have no recipient here, and a few
    ///    identifiers have no mapping at all and render as the admin-nudge placeholder. Both
    ///    are silently skipped rather than shown, so a roll of the dice cannot hand a resident
    ///    a bug report.
    /// </summary>
    public static class DiscoverySupport
    {
        /// <summary>
        /// The distinctive fragment of the "go tell her to fix it" placeholder every
        /// <c>Utils.*ToText</c> falls back to for an identifier it has no mapping for. That
        /// message is the right thing to show when an interaction names a broken identifier
        /// on purpose; it is the wrong thing to show someone who asked for a random one.
        /// </summary>
        public const string PlaceholderMarker = "needs to update Utils.";

        // Stand-ins fed to LocationToText so a name-relative location can be recognized and
        // skipped. They only ever exist inside this check and never reach a resident.
        private const string InitiatorSentinel = "~~initiator~~";
        private const string RecipientSentinel = "~~recipient~~";

        /// <summary>
        /// Every identifier in a category. With the filter applied, the one it names if there
        /// is one, and otherwise those also carrying it as a subcategory. A name wins because
        /// several words are both ("dragon", "slime"), and someone who typed a species wants it.
        /// </summary>
        public static List<Identifier> InCategory(DiscoveryContext context, string category, bool applyFilter)
        {
            if (context == null || string.IsNullOrEmpty(category)) return new List<Identifier>();

            List<Identifier> candidates = context.Identifiers
                .Where(i => i != null && i.categories != null
                    && i.categories.Any(c => string.Equals(c, category, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            if (!applyFilter || string.IsNullOrEmpty(context.Filter)) return candidates;

            List<Identifier> named = candidates.Where(i => IsNamed(i, context.Filter)).ToList();
            return named.Count > 0
                ? named
                : candidates.Where(i => i.categories.Any(c => SameName(c, context.Filter))).ToList();
        }

        /// <summary>
        /// Case- and space-insensitive, so "queen slime" finds <c>queenslime</c>: residents
        /// type the name they were shown.
        /// </summary>
        public static bool SameName(string a, string b)
        {
            return string.Equals((a ?? string.Empty).Replace(" ", string.Empty),
                (b ?? string.Empty).Replace(" ", string.Empty), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Whether a category has an entry of this name.</summary>
        public static bool HoldsNamed(DiscoveryContext context, string category, string name)
        {
            return InCategory(context, category, false).Any(i => IsNamed(i, name));
        }

        private static bool IsNamed(Identifier identifier, string name)
        {
            return SameName(identifier.type, name)
                || (!string.IsNullOrEmpty(identifier.displayText) && SameName(identifier.displayText, name));
        }

        /// <summary>
        /// Roll and render one identifier per category for a composite. The filter settles
        /// exactly one of the rolls: the first whose category holds an identifier of that name,
        /// or failing that the first with a subcategory of that name. Returns null and an
        /// explanation when something could not be rolled.
        /// </summary>
        /// <param name="neverAtRandom">An identifier to leave out unless it was asked for by name.</param>
        public static Dictionary<string, string> RollEach(DiscoveryContext context, string[] categories,
            string neverAtRandom, out string problem)
        {
            problem = null;
            string settled = null;
            if (!string.IsNullOrEmpty(context.Filter))
            {
                settled = categories.FirstOrDefault(c => InCategory(context, c, false).Any(i => IsNamed(i, context.Filter)))
                    ?? categories.FirstOrDefault(c => InCategory(context, c, true).Count > 0);
                if (settled == null)
                {
                    problem = NothingFound(AnyOf(categories.Select(Plural).ToList()), context.Filter);
                    return null;
                }
            }

            string except = !string.IsNullOrEmpty(context.Filter) && SameName(context.Filter, neverAtRandom)
                ? null : neverAtRandom;
            var rolls = new Dictionary<string, string>();
            foreach (string category in categories)
            {
                Identifier picked;
                string rendered = PickRendered(context, category, category == settled, out picked, except);
                if (rendered == null)
                {
                    problem = NothingFound(Plural(category), category == settled ? context.Filter : null);
                    return null;
                }
                rolls[category] = rendered;
            }
            return rolls;
        }

        private static string Plural(string category)
        {
            string plural;
            return ChateauDiscover.NounCategories.TryGetValue(category, out plural) ? plural : category;
        }

        private static string AnyOf(List<string> names)
        {
            if (names.Count < 3) return string.Join(" or ", names);
            return string.Join(", ", names.Take(names.Count - 1)) + ", or " + names.Last();
        }

        /// <summary>
        /// Pick one identifier from a category and render it, skipping any whose rendering
        /// comes back unusable. Returns null when the category is empty, the filter matched
        /// nothing, or every candidate rendered unusably; the caller turns that into an
        /// explanation rather than a broken sentence.
        /// </summary>
        public static string PickRendered(DiscoveryContext context, string category, bool applyFilter, out Identifier picked, string exceptType = null)
        {
            picked = null;
            List<Identifier> candidates = InCategory(context, category, applyFilter);
            if (candidates.Count == 0) return null;

            // Walk the pool in random order rather than re-rolling: with only a handful of
            // usable entries left, re-rolling can spin for a long time or miss them entirely.
            foreach (Identifier candidate in Shuffled(candidates, context.Rng))
            {
                if (exceptType != null && string.Equals(candidate.type, exceptType, StringComparison.OrdinalIgnoreCase)) continue;
                string rendered = Render(category, candidate);
                if (string.IsNullOrEmpty(rendered) || IsUnusable(rendered)) continue;
                picked = candidate;
                return rendered;
            }
            return null;
        }

        /// <summary>
        /// Render an identifier the way its category should read. Falls back to the
        /// identifier's own <c>displayText</c>, then its bare type, which is what monsters
        /// and plants have always done since their type already reads as a noun.
        /// </summary>
        public static string Render(string category, Identifier identifier)
        {
            if (identifier == null || string.IsNullOrEmpty(identifier.type)) return null;
            string type = identifier.type;

            switch (RenderCategory(category, identifier))
            {
                case "attire": return Utils.AttireToText(type, identifier);
                case "job": return Utils.JobToText(type, identifier);
                case "object": return Utils.ObjectToText(type, identifier);
                case "substance": return Utils.SubstanceToText(type, identifier);
                case "bodypart": return Utils.BodypartToText(type, identifier);
                case "training": return Utils.TrainingToText(type, identifier);
                case "scent": return ScentText.ScentPhrase(identifier, type, null);
                case "vice": return ViceText.ViceName(identifier, type, null);
                case "location":
                    return Utils.LocationToText(type, InitiatorSentinel, RecipientSentinel, identifier);
                default:
                    return string.IsNullOrEmpty(identifier.displayText) ? type : identifier.displayText;
            }
        }

        /// <summary>
        /// Which category's wording an identifier should be rendered with. Usually the one
        /// asked for, but a subcategory has no wording of its own: "topfloor" holds locations,
        /// whose stored text is a template only the location renderer knows how to fill.
        /// </summary>
        public static string RenderCategory(string category, Identifier identifier)
        {
            string asked = (category ?? string.Empty).ToLowerInvariant();
            if (CategoriesWithWording.Contains(asked) || identifier?.categories == null) return asked;
            return CategoriesWithWording.FirstOrDefault(c =>
                identifier.categories.Contains(c, StringComparer.OrdinalIgnoreCase)) ?? asked;
        }

        private static readonly string[] CategoriesWithWording =
        {
            "location", "attire", "job", "object", "scent", "vice", "substance", "bodypart", "training"
        };

        /// <summary>
        /// Whether a rendering cannot stand on its own in a discovery: the admin-nudge
        /// placeholder, or a location phrase that still wants a resident's name.
        /// </summary>
        public static bool IsUnusable(string rendered)
        {
            if (string.IsNullOrEmpty(rendered)) return true;
            if (rendered.IndexOf(PlaceholderMarker, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return rendered.Contains(InitiatorSentinel) || rendered.Contains(RecipientSentinel);
        }

        /// <summary>
        /// The bare place inside a rendered location phrase: "in the lounge" gives "the
        /// lounge", "out in the forest" gives "the forest". Locations are stored with their
        /// own preposition, so a format that supplies one needs this form instead.
        /// </summary>
        public static string PlaceName(string locationPhrase)
        {
            return LeadingPreposition.Replace(locationPhrase ?? string.Empty, string.Empty);
        }

        private static readonly Regex LeadingPreposition =
            new Regex(@"^(out )?(in|by|at|on|under|near) ", RegexOptions.IgnoreCase);

        /// <summary>
        /// A rendered job as it reads mid-sentence. JobToText title-cases for standalone
        /// display, and words arm candy as a counted "piece of", which cannot follow a species.
        /// </summary>
        public static string JobNoun(string renderedJob)
        {
            string job = (renderedJob ?? string.Empty).ToLowerInvariant();
            return job == "piece of arm candy" ? "arm candy" : job;
        }

        /// <summary>A copy of the list in random order. Fisher-Yates.</summary>
        public static List<T> Shuffled<T>(List<T> source, Random rng)
        {
            List<T> copy = new List<T>(source ?? new List<T>());
            if (rng == null) return copy;
            for (int i = copy.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                T swap = copy[i];
                copy[i] = copy[j];
                copy[j] = swap;
            }
            return copy;
        }

        /// <summary>One random element, or default(T) for an empty list.</summary>
        public static T PickOne<T>(List<T> source, Random rng)
        {
            if (source == null || source.Count == 0) return default(T);
            return source[(rng ?? new Random()).Next(source.Count)];
        }

        /// <summary>
        /// The "nothing matched" explanation, in the Chateau's own voice. Used wherever a
        /// filter is too narrow or a category has yet to be populated.
        /// </summary>
        public static string NothingFound(string what, string filter)
        {
            if (!string.IsNullOrEmpty(filter))
            {
                return "We looked, but our records hold no " + what + " matching '" + filter
                    + "'. Try !category to see what we do keep.";
            }
            return "We looked, but our records hold no " + what + " at all. "
                + "Try !category to see what we do keep.";
        }
    }
}
