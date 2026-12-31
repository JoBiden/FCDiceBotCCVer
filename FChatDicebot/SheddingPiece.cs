using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// One kind of thing a body sheds, and which species shed it. A species listed by name in an
    /// entry sheds that. Any other goes by its identifier's categories, the first match in
    /// <see cref="ByCategory"/>, so a new species needs no code unless its categories suit it badly.
    /// </summary>
    public sealed class SheddingPiece
    {
        private static readonly SheddingPiece Feather = new SheddingPiece("feather", "feathers");
        private static readonly SheddingPiece Slime = new SheddingPiece("bead of slime", "beads of slime",
            "slug", "frog", "worm", "bookworm", "wonderworm");
        private static readonly SheddingPiece Petal = new SheddingPiece("petal", "petals");
        private static readonly SheddingPiece Scale = new SheddingPiece("scale", "scales",
            "lizard", "salamander", "mermaid");
        private static readonly SheddingPiece Fragment = new SheddingPiece("loose fragment", "loose fragments");
        private static readonly SheddingPiece Shell = new SheddingPiece("bit of shell", "bits of shell",
            "scorpion", "centipede");
        private static readonly SheddingPiece Mane = new SheddingPiece("strand of hair", "strands of hair") { _place = "mane" };
        private static readonly SheddingPiece Fur = new SheddingPiece("tuft of fur", "tufts of fur", "selkie");
        private static readonly SheddingPiece Horn = new SheddingPiece("horn", "horns");

        /// <summary>For someone with no species, or one that nothing else fits.</summary>
        public static readonly SheddingPiece Default = new SheddingPiece("lock of hair", "locks of hair");

        /// <summary>Every piece. The builder pages under scripts/ mirror the keys.</summary>
        public static readonly IReadOnlyList<SheddingPiece> All = new[]
        {
            Feather, Slime, Petal, Scale, Fragment, Shell, Mane, Fur, Horn, Default,
            new SheddingPiece("antler", "antlers", "deer"),
            new SheddingPiece("bristle", "bristles", "pig"),
            new SheddingPiece("tuft of wool", "tufts of wool", "sheep", "barometz"),
            new SheddingPiece("tuft of fuzz", "tufts of fuzz", "bee"),
            new SheddingPiece("strand of silk", "strands of silk", "arachne", "drider"),
            new SheddingPiece("pinch of wing dust", "pinches of wing dust", "moth", "butterfly", "fairy", "mosquito"),
            new SheddingPiece("splash of lust essence", "splashes of lust essence", "lilim", "essenceelemental"),
            new SheddingPiece("shed sucker", "shed suckers", "kraken", "scylla", "mindflayer"),
            new SheddingPiece("tooth", "teeth", "shark"),
            new SheddingPiece("eyelash", "eyelashes", "beholder"),
            new SheddingPiece("leaf", "leaves", "dryad"),
            new SheddingPiece("pinch of spores", "pinches of spores", "mushroom"),
            new SheddingPiece("chip of bone", "chips of bone", "skeleton"),
            new SheddingPiece("splinter", "splinters", "mimic", "coinmimic"),
            new SheddingPiece("sliver of steel", "slivers of steel", "sword", "armor", "chomp"),
            new SheddingPiece("pebble", "pebbles", "gargoyle", "earthelemental"),
            new SheddingPiece("cooled ember", "cooled embers", "fireelemental", "livinglava"),
            new SheddingPiece("droplet that won't dry", "droplets that won't dry", "waterelemental"),
            new SheddingPiece("wisp of breeze", "wisps of breeze", "airelemental"),
            new SheddingPiece("wisp of ectoplasm", "wisps of ectoplasm", "ghost"),
        };

        /// <summary>The first category a species has decides its piece.</summary>
        private static readonly KeyValuePair<string, SheddingPiece>[] ByCategory =
        {
            new KeyValuePair<string, SheddingPiece>("feathered", Feather),
            new KeyValuePair<string, SheddingPiece>("slime", Slime),
            new KeyValuePair<string, SheddingPiece>("alraune", Petal),
            new KeyValuePair<string, SheddingPiece>("dragon", Scale),
            new KeyValuePair<string, SheddingPiece>("snake", Scale),
            new KeyValuePair<string, SheddingPiece>("construct", Fragment),
            new KeyValuePair<string, SheddingPiece>("carapace", Shell),
            new KeyValuePair<string, SheddingPiece>("horse", Mane),
            new KeyValuePair<string, SheddingPiece>("beast", Fur),
            new KeyValuePair<string, SheddingPiece>("horned", Horn),
        };

        private static readonly Dictionary<string, SheddingPiece> BySpecies = All
            .SelectMany(p => p._species, (piece, species) => new { piece, species })
            .ToDictionary(x => x.species, x => x.piece, StringComparer.OrdinalIgnoreCase);

        private readonly string _plural;
        private readonly string[] _species;

        /// <summary>Where on the body it grows, when the piece makes no sense without it.</summary>
        private string _place;

        private SheddingPiece(string key, string plural, params string[] species)
        {
            Key = key;
            _plural = plural;
            _species = species;
        }

        /// <summary>
        /// What it is, without an article. Stored on every <see cref="Shedding"/> and in authored
        /// rewards, so it can't be renamed once used.
        /// </summary>
        public string Key { get; }

        private string One => Utils.AnOrA(Key) + " " + Key;

        /// <summary>"a scale", "a strand of hair from a mane".</summary>
        public string Noun => One + (_place == null ? "" : " from a " + _place);

        /// <summary>One of someone's own: "a scale", "a strand of hair from their mane".</summary>
        public string OneOf(string whose)
        {
            return One + (_place == null ? "" : " from " + whose + " " + _place);
        }

        /// <summary>"a scale from a dragon", "a strand of hair from a unicorn's mane".</summary>
        public string OfSpecies(string species)
        {
            return string.IsNullOrEmpty(species) ? Noun : From(1, Utils.AnOrA(species) + " " + species);
        }

        /// <summary>"a scale from Bob", "2 scales from Bob", "a strand of hair from Bob's mane".</summary>
        public string From(int count, string who)
        {
            return (count == 1 ? One : count + " " + _plural) + " from " + who + (_place == null ? "" : "'s " + _place);
        }

        public static SheddingPiece ByKey(string key)
        {
            return All.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>What this resident sheds as they are now.</summary>
        public static SheddingPiece For(Profile giver)
        {
            string monster = null;
            giver?.characteristics?.TryGetValue("monster", out monster);
            return ForSpecies(monster, MonDB.tryGetIdentifier(monster, "monster")?.categories);
        }

        public static SheddingPiece ForSpecies(string species, string[] categories)
        {
            if (!string.IsNullOrEmpty(species) && BySpecies.TryGetValue(species, out SheddingPiece piece)) return piece;
            return ByCategory
                .Where(rule => categories != null && categories.Contains(rule.Key, StringComparer.OrdinalIgnoreCase))
                .Select(rule => rule.Value)
                .FirstOrDefault() ?? Default;
        }
    }
}
