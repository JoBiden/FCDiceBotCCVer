using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>Portraits in <c>!collection</c> and <c>!pay</c>: a row per sitter and look.</summary>
    public class PortraitCollectionSection : CollectionSection
    {
        private static readonly string[] Words = { "portraits", "portrait" };

        public override Type ItemType => typeof(Portrait);
        public override string Header => "Portraits";
        public override string FilterToken => Words[0];
        public override string[] Keywords => Words;

        public override string EmptyText =>
            "No portraits in your collection yet. Ask a willing resident to pose for one with !" + PortraitProcessor.Verb + ".";

        public override string TransferNoun => "portraits";
        public override string TransferGiveFlavor => "A sight worth sharing!";
        public override string TransferTakeFlavor => "It would look lovely on the wall!";
        public override string TransferGoneReason => "passed along to someone else";

        protected override string HoldingNoun(int count) => count == 1 ? "portrait" : "portraits";

        protected override string Detail(Collectible item) => ((Portrait)item).Description;

        public override string DescribeParcel(IChateauDatabase database, List<Collectible> items)
        {
            var portraits = items == null ? new List<Portrait>() : items.OfType<Portrait>().ToList();
            if (portraits.Count == 0) return string.Empty;

            var eicons = CollectionInventory.NewEiconCache();
            var pieces = portraits
                .GroupBy(p => new { Subject = p.subjectName ?? "", Look = p.Description ?? "" })
                .Select(g => CountWord(g.Count()) + " of "
                    + CollectionInventory.SubjectTextWithEicon(database, g.First().subjectName, PortraitProcessor.Verb, eicons)
                    + (g.Key.Look.Length == 0 ? "" : (string.IsNullOrEmpty(g.First().species) ? " " : " as ") + g.Key.Look))
                .ToList();

            return "[b]" + portraits.Count + " " + HoldingNoun(portraits.Count) + "[/b]: " + JoinWithAnd(pieces);
        }
    }
}
