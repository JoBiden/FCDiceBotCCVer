using System;
using System.Collections.Generic;
using System.Linq;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>
    /// What a dare can assume of someone's body, going by their species' identifier:
    /// <see cref="Identifier.fluids"/>, <see cref="Identifier.extraParts"/> and
    /// <see cref="Identifier.missingParts"/>. No species, or one that says nothing, is taken for
    /// human. Only for suggestions: the commands themselves accept any substance or bodypart.
    /// </summary>
    public static class SpeciesBody
    {
        private static readonly string[] None = new string[0];
        private static readonly string[] HumanFluids = { "saliva", "sweat" };

        // Not human, or not something residents have told us about themselves.
        private static readonly string[] NeverAssumed = { "horn", "tail", "wing", "breast", "dick", "ball", "pussy" };

        /// <summary>An NPC has their own list, which the owner wrote.</summary>
        public static IReadOnlyList<string> Fluids(Profile profile, DiscoveryContext context)
        {
            if (profile != null && profile.isNpc && profile.tissueSubstances != null && profile.tissueSubstances.Any())
                return profile.tissueSubstances.ToList();
            return Species(profile, context)?.fluids ?? HumanFluids;
        }

        /// <summary>The parts from <paramref name="category"/> that they can be assumed to have.</summary>
        public static IReadOnlyList<string> Parts(Profile profile, DiscoveryContext context, string category)
        {
            Identifier species = Species(profile, context);
            string[] extra = species?.extraParts ?? None;
            string[] missing = species?.missingParts ?? None;
            return DiscoverySupport.InCategory(context, category, false).Select(i => i.type)
                .Where(part => !Has(missing, part) && (Has(extra, part) || !Has(NeverAssumed, part)))
                .ToList();
        }

        private static bool Has(string[] list, string part)
        {
            return list.Contains(part, StringComparer.OrdinalIgnoreCase);
        }

        private static Identifier Species(Profile profile, DiscoveryContext context)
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
