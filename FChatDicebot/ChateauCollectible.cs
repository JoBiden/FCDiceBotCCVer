using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// A kind of collectible the Chateau itself can hand out, as a duty or random event reward. Each
    /// is named by a key in the authored data. A reward can also name the NPC it comes from; a
    /// portrait that doesn't is of a random one, and anything else comes from the Chateau.
    /// </summary>
    public sealed class ChateauCollectible
    {
        /// <summary>The original owner of an item that came from no one in particular.</summary>
        public const string OwnerName = "Chateau Contract";

        /// <summary>Every kind that can be handed out. The builder pages under scripts/ mirror the keys.</summary>
        public static readonly IReadOnlyList<ChateauCollectible> All =
            ClothingKind.All.Select(ForClothing).Concat(new[] { ForPortrait() }).ToList();

        private readonly string _noun;
        private readonly string _npcJoin;
        private readonly Func<Profile, Collectible> _create;

        private ChateauCollectible(string key, string noun, string npcJoin, bool alwaysOfAnNpc,
            Type itemType, Func<Profile, Collectible> create)
        {
            Key = key;
            _noun = noun;
            _npcJoin = npcJoin;
            AlwaysOfAnNpc = alwaysOfAnNpc;
            ItemType = itemType;
            _create = create;
        }

        /// <summary>How rewards name this kind. Stored in authored data, so it can't be renamed once used.</summary>
        public string Key { get; }

        /// <summary>Whether every one is about an NPC, so leaving the NPC out means a random one.</summary>
        public bool AlwaysOfAnNpc { get; }

        public Type ItemType { get; }

        private static ChateauCollectible ForClothing(ClothingKind kind)
        {
            return new ChateauCollectible(kind.Verb, "a " + kind.CountNoun(1), " from ", false,
                kind.ItemType, npc => kind.Create());
        }

        private static ChateauCollectible ForPortrait()
        {
            return new ChateauCollectible("portrait", "a portrait", " of ", true,
                typeof(Portrait), Portrait.Of);
        }

        /// <summary>The kind a reward names, or null if there is no such kind.</summary>
        public static ChateauCollectible ByKey(string key)
        {
            string wanted = (key ?? "").Trim();
            return All.FirstOrDefault(c => string.Equals(c.Key, wanted, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// What a reward would hand this resident, or null if nothing. An item from an NPC goes to
        /// anyone without one of that kind from that NPC; an item from the Chateau only to someone
        /// with none of the kind at all.
        /// </summary>
        /// <param name="npcUserName">The NPC the reward names, or null.</param>
        /// <param name="cast">Every NPC. Read only when the reward needs one.</param>
        public static Drop Find(string key, string npcUserName, Profile profile, Func<List<Profile>> cast, Random rng)
        {
            ChateauCollectible kind = ByKey(key);
            if (kind == null || profile == null) return null;

            List<Collectible> held = (profile.collectibles ?? new List<Collectible>())
                .Where(c => kind.ItemType.IsInstanceOfType(c)).ToList();
            bool named = !string.IsNullOrWhiteSpace(npcUserName);
            if (!named && !kind.AlwaysOfAnNpc) return held.Count == 0 ? new Drop(kind, null) : null;

            List<Profile> open = (cast?.Invoke() ?? new List<Profile>())
                .Where(n => !named || string.Equals(n.userName, npcUserName.Trim(), StringComparison.OrdinalIgnoreCase))
                .Where(n => !held.Any(c => CollectionInventory.MatchesSubject(c, n.userName)))
                .ToList();
            return open.Count == 0 ? null : new Drop(kind, open[rng.Next(open.Count)]);
        }

        /// <summary>One item ready to hand over.</summary>
        public sealed class Drop
        {
            private readonly ChateauCollectible _kind;
            private readonly Profile _npc;

            internal Drop(ChateauCollectible kind, Profile npc)
            {
                _kind = kind;
                _npc = npc;
            }

            /// <summary>"a hat", "a hat from Rona", "a portrait of Rona".</summary>
            public string Noun => _kind._noun + (_npc == null ? "" : _kind._npcJoin + _npc.displayName);

            /// <summary>Adds it to the profile in memory. The caller saves it.</summary>
            public Collectible AddTo(Profile profile, int serial)
            {
                Collectible item = _kind._create(_npc);
                item.serial = serial;
                item.subjectName = _npc?.userName ?? OwnerName;
                item.acquiredAt = DateTime.UtcNow;

                if (profile.collectibles == null) profile.collectibles = new List<Collectible>();
                profile.collectibles.Add(item);
                return item;
            }
        }
    }
}
