using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// A collectible the Chateau itself can hand out, as a duty or random event reward. Each one is
    /// named by a key in the authored data, and only goes to a resident who holds none of its kind.
    /// </summary>
    public sealed class ChateauCollectible
    {
        /// <summary>Stored as the item's original owner, where a resident's userName would be.</summary>
        public const string OwnerName = "Chateau Contract";

        /// <summary>Every kind that can be handed out. The builder pages under scripts/ mirror the keys.</summary>
        public static readonly IReadOnlyList<ChateauCollectible> All =
            ClothingKind.All.Select(ForClothing).ToList();

        private readonly Func<Collectible> _create;

        private ChateauCollectible(string key, string noun, Type itemType, Func<Collectible> create)
        {
            Key = key;
            Noun = noun;
            ItemType = itemType;
            _create = create;
        }

        /// <summary>How rewards name this kind. Stored in authored data, so it can't be renamed once used.</summary>
        public string Key { get; }

        /// <summary>One of them, with its article: "a hat", "a pair of socks".</summary>
        public string Noun { get; }

        public Type ItemType { get; }

        private static ChateauCollectible ForClothing(ClothingKind kind)
        {
            return new ChateauCollectible(kind.Verb, "a " + kind.CountNoun(1), kind.ItemType, kind.Create);
        }

        /// <summary>The kind a reward names, or null if there is no such kind.</summary>
        public static ChateauCollectible ByKey(string key)
        {
            string wanted = (key ?? "").Trim();
            return All.FirstOrDefault(c => string.Equals(c.Key, wanted, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Whether the Chateau would give this resident one, which it won't while they hold one.</summary>
        public bool CanGoTo(Profile profile)
        {
            return profile != null
                && (profile.collectibles == null || !profile.collectibles.Any(c => ItemType.IsInstanceOfType(c)));
        }

        /// <summary>Adds one to the profile in memory. The caller saves it.</summary>
        public Collectible AddTo(Profile profile, int serial)
        {
            Collectible item = _create();
            item.serial = serial;
            item.subjectName = OwnerName;
            item.acquiredAt = DateTime.UtcNow;

            if (profile.collectibles == null) profile.collectibles = new List<Collectible>();
            profile.collectibles.Add(item);
            return item;
        }
    }
}
