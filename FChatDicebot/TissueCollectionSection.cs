using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>Used tissues in <c>!collection</c> and <c>!pay</c>: a row per giver and substance.</summary>
    public class TissueCollectionSection : CollectionSection
    {
        private static readonly string[] Words = { "tissues", "tissue" };

        public override Type ItemType => typeof(UsedTissue);
        public override string Header => "Used Tissues";
        public override string FilterToken => Words[0];
        public override string[] Keywords => Words;

        public override string EmptyText =>
            "No used tissues in your collection yet. Ask a willing resident for one with !" + TissueProcessor.Verb + ".";

        public override string TransferNoun => "used tissues";
        public override string TransferGiveFlavor => "Handle with care, or at least with gloves!";
        public override string TransferTakeFlavor => "You do know the Chateau provides clean ones, right?";
        public override string TransferGoneReason => "passed along to someone else";

        protected override string HoldingNoun(int count) => count == 1 ? "used tissue" : "used tissues";

        protected override string Detail(Collectible item) => ((UsedTissue)item).SubstanceText;

        protected override string SubstanceOf(Collectible item) => ((UsedTissue)item).substance;

        public override string DescribeParcel(IChateauDatabase database, List<Collectible> items)
        {
            var tissues = items == null ? new List<UsedTissue>() : items.OfType<UsedTissue>().ToList();
            if (tissues.Count == 0) return string.Empty;

            var eicons = CollectionInventory.NewEiconCache();
            var pieces = tissues
                .GroupBy(t => new { Subject = t.subjectName ?? "", Substance = t.substance ?? "" })
                .Select(g => CountWord(g.Count()) + " with "
                    + CollectionInventory.SubjectTextWithEicon(database, g.First().subjectName, TissueProcessor.Verb, eicons)
                    + " " + g.First().SubstanceText)
                .ToList();

            return "[b]" + tissues.Count + " " + HoldingNoun(tissues.Count) + "[/b]: " + JoinWithAnd(pieces);
        }
    }
}
