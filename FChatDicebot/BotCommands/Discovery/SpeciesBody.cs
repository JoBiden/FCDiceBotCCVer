using System;
using System.Collections.Generic;
using System.Linq;
using FChatDicebot.Model;
using FChatDicebot.Preferences;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>
    /// What someone's body has and makes. The first of these with an answer wins: what they told
    /// <c>!preferences</c>, their species' identifier (<see cref="Identifier.fluids"/>,
    /// <see cref="Identifier.extraParts"/> and <see cref="Identifier.missingParts"/>), their F-List
    /// gender, and then a human body with nothing assumed that residents haven't told us. Only for
    /// suggestions: the commands themselves accept any substance or bodypart.
    /// </summary>
    public static class SpeciesBody
    {
        private static readonly string[] None = new string[0];
        private static readonly string[] HumanFluids = { "saliva", "sweat" };

        // Only the species can say: no human has them.
        private static readonly string[] NotHuman = { "horn", "tail", "wing" };

        // Species rarely say, and a species alone is no reason to assume them.
        private static readonly string[] Personal = { "breast", "dick", "ball", "pussy" };

        // F-List's spellings. Transgender and None say nothing about a body.
        private static readonly Dictionary<string, string[]> PartsByGender =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "Female", new[] { "breast", "pussy" } },
                { "Male", new[] { "dick", "ball" } },
                { "Herm", new[] { "breast", "dick", "ball", "pussy" } },
                { "Male-Herm", new[] { "dick", "ball", "pussy" } },
                { "Shemale", new[] { "breast", "dick", "ball" } },
                { "Cunt-boy", new[] { "pussy" } },
            };

        /// <summary>An NPC has their own list, which the owner wrote.</summary>
        public static IReadOnlyList<string> Fluids(Profile profile, DiscoveryContext context)
        {
            if (profile != null && profile.isNpc && profile.tissueSubstances != null && profile.tissueSubstances.Any())
                return profile.tissueSubstances.ToList();
            return DiscoverySupport.InCategory(context, "substance", false).Select(i => i.type)
                .Where(fluid => Answered(profile, PreferenceKind.Fluid, fluid) ?? Makes(SpeciesOf(profile, context), fluid))
                .ToList();
        }

        /// <summary>The parts from <paramref name="category"/> that they can be assumed to have.</summary>
        public static IReadOnlyList<string> Parts(Profile profile, DiscoveryContext context, string category)
        {
            Identifier species = SpeciesOf(profile, context);
            string[] byGender;
            if (profile == null || !PartsByGender.TryGetValue(context.GenderOf(profile.userName) ?? "", out byGender)) byGender = None;
            return DiscoverySupport.InCategory(context, category, false).Select(i => i.type)
                .Where(part => Answered(profile, PreferenceKind.Part, part) ?? SpeciesHas(species, part) ?? Has(byGender, part))
                .ToList();
        }

        /// <summary>Whether this part is one that every human is assumed to have.</summary>
        public static bool IsHuman(string part)
        {
            return !Has(NotHuman, part) && !Has(Personal, part);
        }

        /// <summary>Whether a species has this part, or null where the species alone can't say.</summary>
        public static bool? SpeciesHas(Identifier species, string part)
        {
            if (Has(species?.missingParts ?? None, part)) return false;
            if (Has(species?.extraParts ?? None, part)) return true;
            if (Has(Personal, part)) return null;
            return !Has(NotHuman, part);
        }

        public static bool Makes(Identifier species, string fluid)
        {
            return Has(species?.fluids ?? HumanFluids, fluid);
        }

        /// <summary>What they told us themselves, or null. A warning counts as not having it.</summary>
        private static bool? Answered(Profile profile, string kind, string name)
        {
            string answer = PreferenceRules.Find(profile?.preferences, null, kind, name);
            return answer == null ? (bool?)null : answer == PreferenceAnswer.Yes;
        }

        private static bool Has(string[] list, string part)
        {
            return list.Contains(part, StringComparer.OrdinalIgnoreCase);
        }

        public static Identifier SpeciesOf(Profile profile, DiscoveryContext context)
        {
            string species = null;
            profile?.characteristics?.TryGetValue("monster", out species);
            if (string.IsNullOrEmpty(species)) return null;
            return context.Identifiers.FirstOrDefault(i => i?.categories != null
                && string.Equals(i.type, species, StringComparison.OrdinalIgnoreCase)
                && i.categories.Contains("monster", StringComparer.OrdinalIgnoreCase));
        }
    }
}
