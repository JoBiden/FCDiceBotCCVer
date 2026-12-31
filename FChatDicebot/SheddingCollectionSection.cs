using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>Sheddings in <c>!collection</c> and <c>!pay</c>: a row per giver, piece and species.</summary>
    public class SheddingCollectionSection : CollectionSection
    {
        private static readonly string[] Words = { "sheddings", "shedding" };

        public override Type ItemType => typeof(Shedding);
        public override string Header => "Sheddings";
        public override string FilterToken => Words[0];
        public override string[] Keywords => Words;

        public override string EmptyText =>
            "No sheddings in your collection yet. Ask a willing resident for one with !" + SheddingProcessor.Verb + ".";

        public override string TransferNoun => "sheddings";
        public override string TransferGiveFlavor => "Much like the original owner, they don't need it anymore.";
        public override string TransferTakeFlavor => "Might be useful!";
        public override string TransferGoneReason => "passed along to someone else";

        protected override string HoldingNoun(int count) => count == 1 ? "shedding" : "sheddings";

        protected override string Detail(Collectible item)
        {
            var shedding = (Shedding)item;
            return shedding.Piece.OfSpecies(shedding.species);
        }

        public override string DescribeParcel(IChateauDatabase database, List<Collectible> items)
        {
            var sheddings = items == null ? new List<Shedding>() : items.OfType<Shedding>().ToList();
            if (sheddings.Count == 0) return string.Empty;

            var eicons = CollectionInventory.NewEiconCache();
            var pieces = sheddings
                .GroupBy(s => new { Source = CollectionInventory.SourceKey(s), s.Piece })
                .Select(g =>
                {
                    string eicon = CollectionInventory.SubjectEicon(database, g.First().subjectName, SheddingProcessor.Verb, eicons);
                    return g.Key.Piece.From(g.Count(), CollectionInventory.SourceText(database, g.First()))
                        + (string.IsNullOrEmpty(eicon) ? "" : " " + eicon);
                })
                .ToList();

            return "[b]" + sheddings.Count + " " + HoldingNoun(sheddings.Count) + "[/b]: " + JoinWithAnd(pieces);
        }
    }
}
