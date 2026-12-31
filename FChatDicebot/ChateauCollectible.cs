using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// A kind of collectible the Chateau itself can hand out, as a duty or random event reward. Each
    /// is named by a key in the authored data. A reward can also name the NPC it comes from. Left out,
    /// a kind that is <see cref="AlwaysOfAnNpc"/> is a random NPC's, and anything else comes from the Chateau.
    /// </summary>
    public sealed class ChateauCollectible
    {
        /// <summary>The original owner of an item that came from no one in particular.</summary>
        public const string OwnerName = "Chateau Contract";

        /// <summary>Every kind that can be handed out. The builder pages under scripts/ mirror the keys.</summary>
        public static readonly IReadOnlyList<ChateauCollectible> All =
            ClothingKind.All.Select(ForClothing).Concat(new[] { ForPortrait(), ForAutograph(), ForNpcShedding(), ForTissue() })
                .Concat(SheddingPiece.All.Select(ForPiece)).ToList();

        private readonly Func<Profile, string> _noun;
        private readonly string _labeled;
        private readonly Func<Profile, Random, Collectible> _create;

        /// <param name="noun">What it is, given the NPC it comes from or null.</param>
        /// <param name="create">A new one, or null when the NPC has none to give.</param>
        private ChateauCollectible(string key, bool alwaysOfAnNpc, Func<Profile, string> noun,
            Func<Profile, Random, Collectible> create, string labeled = "automagically labeled")
        {
            Key = key;
            _noun = noun;
            AlwaysOfAnNpc = alwaysOfAnNpc;
            _create = create;
            _labeled = labeled;
        }

        /// <summary>How rewards name this kind. Stored in authored data, so it can't be renamed once used.</summary>
        public string Key { get; }

        /// <summary>Whether every one is about an NPC, so leaving the NPC out means a random one.</summary>
        public bool AlwaysOfAnNpc { get; }

        private static ChateauCollectible ForClothing(ClothingKind kind)
        {
            return new ChateauCollectible(kind.Verb, false,
                npc => "a " + kind.CountNoun(1) + (npc == null ? "" : " from " + npc.displayName),
                (npc, rng) => kind.Create());
        }

        private static ChateauCollectible ForPortrait()
        {
            return new ChateauCollectible("portrait", true,
                npc => "a portrait of " + npc.displayName, (npc, rng) => Portrait.Of(npc));
        }

        private static ChateauCollectible ForAutograph()
        {
            // Someone is writing on it anyway, so the label is no magic.
            return new ChateauCollectible("autograph", true,
                npc => "an autograph from " + npc.displayName,
                (npc, rng) => Autograph.FromNpc(npc, rng, DateTime.UtcNow), "labeled");
        }

        /// <summary>Whatever the NPC's own species sheds.</summary>
        private static ChateauCollectible ForNpcShedding()
        {
            return new ChateauCollectible("shedding", true,
                npc => SheddingPiece.For(npc).From(1, npc.displayName), (npc, rng) => Shedding.Of(npc));
        }

        /// <summary>Used on one of the NPC's own substances. An NPC without any has none to give.</summary>
        private static ChateauCollectible ForTissue()
        {
            return new ChateauCollectible("tissue", true,
                npc => "a used tissue from " + npc.displayName, (npc, rng) => UsedTissue.FromNpc(npc, rng));
        }

        /// <summary>One particular piece, whoever it comes from.</summary>
        private static ChateauCollectible ForPiece(SheddingPiece piece)
        {
            return new ChateauCollectible(piece.Key, false,
                npc => npc == null ? piece.Noun : piece.From(1, npc.displayName),
                (npc, rng) => new Shedding { piece = piece.Key });
        }

        /// <summary>The kind a reward names, or null if there is no such kind.</summary>
        public static ChateauCollectible ByKey(string key)
        {
            string wanted = (key ?? "").Trim();
            return All.FirstOrDefault(c => string.Equals(c.Key, wanted, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// What a reward would hand this resident, or null if nothing. They can hold one of each
        /// thing from each source: an NPC, the Chateau through a particular job, or the Chateau
        /// through random events. What they hold from anyone else doesn't matter.
        /// </summary>
        /// <param name="npcUserName">The NPC the reward names, or null.</param>
        /// <param name="job">The job of the duty paying it, or null for a random event.</param>
        /// <param name="cast">Every NPC. Read only when the reward needs one.</param>
        public static Drop Find(string key, string npcUserName, string job, Profile profile, Func<List<Profile>> cast, Random rng)
        {
            ChateauCollectible kind = ByKey(key);
            if (kind == null || profile == null) return null;

            bool Has(Drop drop) => (profile.collectibles ?? new List<Collectible>()).Any(drop.IsLike);

            bool named = !string.IsNullOrWhiteSpace(npcUserName);
            if (!named && !kind.AlwaysOfAnNpc)
            {
                var drop = new Drop(kind, null, job, rng);
                return Has(drop) ? null : drop;
            }

            List<Drop> open = (cast?.Invoke() ?? new List<Profile>())
                .Where(n => !named || string.Equals(n.userName, npcUserName.Trim(), StringComparison.OrdinalIgnoreCase))
                .Select(n => new Drop(kind, n, null, rng))
                .Where(d => d.Exists && !Has(d))
                .ToList();
            return open.Count == 0 ? null : open[rng.Next(open.Count)];
        }

        /// <summary>One item ready to hand over.</summary>
        public sealed class Drop
        {
            private readonly ChateauCollectible _kind;
            private readonly Profile _npc;
            private readonly Collectible _item;

            internal Drop(ChateauCollectible kind, Profile npc, string job, Random rng)
            {
                _kind = kind;
                _npc = npc;
                _item = kind._create(npc, rng);
                if (_item == null) return;
                _item.subjectName = npc?.userName ?? OwnerName;
                _item.job = job;
            }

            /// <summary>False when the NPC has nothing of this kind to give.</summary>
            internal bool Exists => _item != null;

            /// <summary>Whether an item is the same thing from the same source.</summary>
            internal bool IsLike(Collectible other)
            {
                return other != null && other.GetType() == _item.GetType()
                    && (other as Shedding)?.piece == (_item as Shedding)?.piece
                    && string.Equals(CollectionInventory.SourceKey(other), CollectionInventory.SourceKey(_item),
                        StringComparison.OrdinalIgnoreCase);
            }

            /// <summary>"a hat", "a hat from Rona", "a portrait of Rona".</summary>
            public string Noun => _kind._noun(_npc);

            /// <summary>How it came by its number: "automagically labeled", or "labeled".</summary>
            public string Labeled => _kind._labeled;

            /// <summary>Adds it to the profile in memory. The caller saves it.</summary>
            public Collectible AddTo(Profile profile, int serial)
            {
                _item.serial = serial;
                _item.acquiredAt = DateTime.UtcNow;

                if (profile.collectibles == null) profile.collectibles = new List<Collectible>();
                profile.collectibles.Add(_item);
                return _item;
            }
        }
    }
}
