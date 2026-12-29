using System;
using System.Collections.Generic;
using System.Linq;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>
    /// The one discovery that invents nothing at all: it reads a real birth out of the
    /// Chateau's own <see cref="BirthRecord"/> history and names the parents.
    ///
    /// Selection is weighted by brood size, which is what makes this a roll for one *child*
    /// rather than one *pregnancy*: a brood of five contributes five chances, so every
    /// offspring ever born is equally likely to be the one you turn up.
    /// </summary>
    public class OffspringDiscovery : IDiscovery
    {
        public string Key { get { return "offspring"; } }
        public string[] Aliases { get { return new string[] { "child", "birth" }; } }
        public string Label { get { return "Offspring"; } }
        public string MadeFrom { get { return "species, date, parent, parent (from an actual !birth)"; } }

        private static readonly string[] Formats =
        {
            "On {date}, the nursery gained {a} {species}, {parents}. They were {brood}.",
            "A cradle in the nursery still wears its label: {a} {species}, {brood}, {parents}, {date}."
        };

        public string Discover(DiscoveryContext context)
        {
            List<BirthRecord> candidates = Eligible(context.BirthRecords, context.Filter);
            if (candidates.Count == 0)
            {
                if (!string.IsNullOrEmpty(context.Filter))
                {
                    return "Our records show no offspring matching '" + context.Filter + "'. "
                        + "See !birthrates for what the Chateau has actually borne.";
                }
                return "No births on record yet. Get out there, !breed and !birth in the name of the Chateau!";
            }

            BirthRecord record = PickWeightedByBroodSize(candidates, context.Rng);
            string species = ChildSpecies(record, context.Filter, context.Rng);
            if (string.IsNullOrEmpty(species)) species = "something the clerk could not spell";

            string carrier = context.ResolveDisplayName(record.carrier);
            string sire = context.ResolveDisplayName(record.sire);

            string parents = string.Equals(record.carrier, record.sire, StringComparison.OrdinalIgnoreCase)
                ? "both carried and sired by " + carrier
                : "carried by " + carrier + " and sired by " + sire;

            return DiscoveryFormat.FillOne(Formats, context.Rng, new Dictionary<string, string>
            {
                { "species", SpeciesName(context, species) },
                { "brood", BroodPhrase(record) },
                { "parents", parents },
                { "date", record.bornAt.ToString("MMMM d, yyyy") }
            });
        }

        /// <summary>
        /// Records this discovery may draw from. A filter matches the brood's species, any one
        /// child of a mixed brood, or the breed-time category snapshot, so "!discover offspring
        /// snake" works the same way "!category snake" does.
        /// </summary>
        public static List<BirthRecord> Eligible(List<BirthRecord> records, string filter)
        {
            if (records == null) return new List<BirthRecord>();
            IEnumerable<BirthRecord> usable = records.Where(r => r != null && r.broodSize > 0);

            if (!string.IsNullOrEmpty(filter))
            {
                usable = usable.Where(r =>
                    DiscoverySupport.SameName(r.species, filter)
                    || (r.childSpecies != null && r.childSpecies.Any(c => DiscoverySupport.SameName(c, filter)))
                    || (r.categories != null && r.categories.Any(c => DiscoverySupport.SameName(c, filter))));
            }

            return usable.ToList();
        }

        /// <summary>
        /// One record, weighted by how many children it produced. See the class summary for
        /// why: this rolls for a child, not for a pregnancy.
        /// </summary>
        public static BirthRecord PickWeightedByBroodSize(List<BirthRecord> records, Random rng)
        {
            if (records == null || records.Count == 0) return null;
            if (records.Count == 1) return records[0];

            int total = records.Sum(r => Math.Max(1, r.broodSize));
            int roll = (rng ?? new Random()).Next(total);
            foreach (BirthRecord record in records)
            {
                roll -= Math.Max(1, record.broodSize);
                if (roll < 0) return record;
            }
            return records[records.Count - 1];
        }

        /// <summary>
        /// Which child of the brood was turned up. A single-species brood has only the one
        /// answer; a mixed brood picks among its children, preferring one that matches the
        /// filter so "!discover offspring harpy" cannot report a slime from a mixed litter.
        /// </summary>
        public static string ChildSpecies(BirthRecord record, string filter, Random rng)
        {
            if (record == null) return null;
            if (!record.IsMixedBrood) return record.species;

            List<string> children = record.childSpecies
                .Where(c => !string.IsNullOrEmpty(c))
                .ToList();
            if (children.Count == 0) return record.species;

            if (!string.IsNullOrEmpty(filter))
            {
                List<string> matching = children
                    .Where(c => DiscoverySupport.SameName(c, filter))
                    .ToList();
                if (matching.Count > 0) return DiscoverySupport.PickOne(matching, rng);
            }

            return DiscoverySupport.PickOne(children, rng);
        }

        /// <summary>
        /// What the child was born among. Always a noun phrase, so a format can say "They were
        /// {brood}" without checking the brood size first.
        /// </summary>
        public static string BroodPhrase(BirthRecord record)
        {
            if (record == null || record.broodSize <= 1) return "an only child";
            if (record.isRareTwins) return "one of a rare pair of twins";
            string mixed = record.IsMixedBrood ? "mixed " : string.Empty;
            return "one of a " + mixed + "brood of " + record.broodSize;
        }

        // A record stores the species key; the name residents read is the identifier's.
        private static string SpeciesName(DiscoveryContext context, string species)
        {
            Identifier identifier = DiscoverySupport.InCategory(context, "monster", false)
                .FirstOrDefault(i => string.Equals(i.type, species, StringComparison.OrdinalIgnoreCase));
            return identifier == null ? species : DiscoverySupport.Render("monster", identifier);
        }
    }
}
