using FChatDicebot.Database;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// The panties half of <c>!collection</c>: one row per resident they came from, with the
    /// numbers of every pair of theirs you're holding.
    ///
    /// <para>
    /// As thin as <see cref="Panties"/> itself. There is no substance, no price and no full/empty
    /// state to render, so the only thing a pair has to say for itself is whose it was and what
    /// number it wears — both of which are base-class fields, which is why this section reads
    /// entirely through <see cref="CollectionInventory"/> and touches nothing bottle-shaped.
    /// </para>
    /// </summary>
    public class PantiesCollectionSection : CollectionSection
    {
        public override Type ItemType => typeof(Panties);
        public override string Header => "Panties";
        public override string FilterToken => "panties";

        public override string EmptyText =>
            "No panties in your collection yet. Ask a willing resident for a pair with !panties.";

        public override string TransferNoun => "panties";
        public override string TransferGiveFlavor => "What a thoughtful gift!";
        public override string TransferTakeFlavor => "Sharing is caring!";
        public override string TransferGoneReason => "passed along to someone else";

        protected override string HoldingNoun(int count) =>
            count == 1 ? "pair of panties" : "pairs of panties";

        /// <summary>
        /// Whose they were is the whole of what a recipient needs to know, so that is all this
        /// says. No substance, no tag, and no full/empty note, because a pair has none of them.
        /// </summary>
        public override string DescribeParcel(IChateauDatabase database, List<Collectible> items)
        {
            var pairs = items == null ? new List<Panties>() : items.OfType<Panties>().ToList();
            if (pairs.Count == 0) return string.Empty;

            var pieces = new List<string>();
            var subjectEicons = CollectionInventory.NewEiconCache();
            foreach (var group in CollectionInventory.GroupBySubject(pairs))
            {
                pieces.Add(CountWord(group.Count) + " originally from "
                    + CollectionInventory.SubjectTextWithEicon(
                        database, group.SubjectName, Panties.EiconVerb, subjectEicons));
            }

            string pairWord = pairs.Count == 1 ? "pair of panties" : "pairs of panties";
            return "[b]" + pairs.Count + " " + pairWord + "[/b]: " + JoinWithAnd(pieces);
        }
    }
}
