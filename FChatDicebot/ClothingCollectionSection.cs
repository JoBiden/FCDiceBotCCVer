using FChatDicebot.Database;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// One kind of clothing in <c>!collection</c> and <c>!pay</c>: a row per resident it came from,
    /// since whose it was is all an article has to say.
    /// </summary>
    public class ClothingCollectionSection : CollectionSection
    {
        private readonly ClothingKind _kind;

        public ClothingCollectionSection(ClothingKind kind)
        {
            _kind = kind;
        }

        public override Type ItemType => _kind.ItemType;
        public override string Header => Utils.Capitalize(_kind.Plural);
        public override string FilterToken => _kind.PayWords[0];
        public override string[] Keywords => _kind.PayWords;

        public override string EmptyText =>
            "No " + _kind.Plural + " in your collection yet. Ask a willing resident for "
            + (_kind.IsPair ? "a pair" : "one") + " with !" + _kind.Verb + ".";

        public override string TransferNoun => _kind.Plural;
        public override string TransferGiveFlavor => _kind.GiveFlavor;
        public override string TransferTakeFlavor => _kind.TakeFlavor;
        public override string TransferGoneReason => "passed along to someone else";

        protected override string HoldingNoun(int count) => _kind.CountNoun(count);

        /// <summary>Whose they were is the whole of what a recipient needs to know.</summary>
        public override string DescribeParcel(IChateauDatabase database, List<Collectible> items)
        {
            var articles = items == null ? new List<Collectible>() : items.Where(Holds).ToList();
            if (articles.Count == 0) return string.Empty;

            var pieces = new List<string>();
            var subjectEicons = CollectionInventory.NewEiconCache();
            foreach (var group in CollectionInventory.GroupBySubject(articles))
            {
                string eicon = CollectionInventory.SubjectEicon(database, group.SubjectName, _kind.Verb, subjectEicons);
                pieces.Add(CountWord(group.Count) + " originally from "
                    + CollectionInventory.SourceText(database, group.First)
                    + (string.IsNullOrEmpty(eicon) ? "" : " " + eicon));
            }

            return "[b]" + articles.Count + " " + _kind.CountNoun(articles.Count) + "[/b]: " + JoinWithAnd(pieces);
        }
    }
}
