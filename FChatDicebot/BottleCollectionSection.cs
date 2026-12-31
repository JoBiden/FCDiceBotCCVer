using FChatDicebot.Database;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// Full bottles, one row per substance, donor and corruption tag. The order is the one
    /// <see cref="BottleInventory.SelectFull"/> serves to <c>!drink</c>, so the top row is what an
    /// unfiltered <c>!drink</c> opens next.
    /// </summary>
    public class BottleCollectionSection : CollectionSection
    {
        public override Type ItemType => typeof(MilkBottle);
        public override string Header => "Bottles";
        public override string FilterToken => "bottles";

        /// <summary>Residents type the singular as often as the plural.</summary>
        public override string[] Keywords => new[] { "bottles", "bottle" };

        public override string TransferNoun => "bottles";
        public override string TransferGiveFlavor => "Is that a vintage?";
        public override string TransferGoneReason => "enjoyed or passed along";

        /// <summary>
        /// Shared with <c>!drink</c> so the two commands describe an untouched bottle collection
        /// the same way.
        /// </summary>
        public const string NoBottlesText =
            "No bottles to speak of yet. Go !milk a willing resident to start your collection!";

        public override string EmptyText => NoBottlesText;

        public override bool Holds(Collectible item)
        {
            return item is MilkBottle bottle && !bottle.IsEmpty;
        }

        /// <summary>
        /// Any bottle, full or empty. An empty is still a bottle to whoever names its number, and
        /// the consent prompt says it has been emptied.
        /// </summary>
        public override bool AcceptsNamed(Collectible item)
        {
            return item is MilkBottle;
        }

        protected override string HoldingNoun(int count) => count == 1 ? "bottle" : "bottles";

        protected override string SubstanceOf(Collectible item) => ((MilkBottle)item).substance;

        protected override string Lead(Collectible item)
        {
            return ReadoutText.CapitalizePastTags(Utils.SubstanceToText(((MilkBottle)item).substance));
        }

        protected override string Detail(Collectible item)
        {
            switch (((MilkBottle)item).corruptionTag)
            {
                case ChateauCurrency.CorruptTag: return "[b]corrupt[/b]";
                case ChateauCurrency.PurifiedTag: return "[b]pure[/b]";
                default: return null;
            }
        }

        protected override string DossierBreakdown(List<Collectible> items)
        {
            return string.Join(", ", BottleInventory.CountsBySubstance(items.Cast<MilkBottle>())
                .Select(kv => kv.Value + " " + ReadoutText.CapitalizePastTags(Utils.SubstanceToText(kv.Key))));
        }

        /// <summary>
        /// Names the substance, the donor, and any corruption tag, because a recipient deserves
        /// to know they're being handed corrupt goods before they agree to take them.
        /// </summary>
        public override string DescribeParcel(IChateauDatabase database, List<Collectible> items)
        {
            var bottles = items == null ? new List<MilkBottle>() : items.OfType<MilkBottle>().ToList();
            if (bottles.Count == 0) return string.Empty;

            var pieces = new List<string>();
            var donorEicons = CollectionInventory.NewEiconCache();
            foreach (var group in BottleInventory.Group(bottles))
            {
                string piece = CountWord(group.Count) + " of the "
                    + Utils.SubstanceToText(group.Substance)
                    + " from " + CollectionInventory.SubjectTextWithEicon(
                        database, group.SourceName, MilkBottle.EiconVerb, donorEicons);

                if (group.CorruptionTag == ChateauCurrency.CorruptTag) piece += " ([b]corrupt[/b])";
                else if (group.CorruptionTag == ChateauCurrency.PurifiedTag) piece += " ([b]pure[/b])";

                pieces.Add(piece);
            }

            string bottleWord = bottles.Count == 1 ? "bottle" : "bottles";
            string described = "[b]" + bottles.Count + " " + bottleWord + "[/b]: " + JoinWithAnd(pieces);

            // Whether the contents are still in there is the single most important thing the
            // recipient needs to know before agreeing, so it goes on the whole parcel rather than
            // per line. Mixed parcels say so instead of implying either.
            int emptyCount = bottles.Count(b => b.IsEmpty);
            if (emptyCount == bottles.Count)
            {
                described += " [sub](already emptied)[/sub]";
            }
            else if (emptyCount > 0)
            {
                described += " [sub](" + emptyCount + " of them already emptied)[/sub]";
            }
            return described;
        }
    }

    /// <summary>
    /// Bottles that have been drunk, listed most recently emptied first. The same stored type as a
    /// full bottle, so everything but the wording and which half it holds is inherited.
    /// </summary>
    public class EmptyBottleCollectionSection : BottleCollectionSection
    {
        public override string Header => "Empties";
        public override string FilterToken => "empties";
        public override string[] Keywords => new[] { "empties", "empty" };

        public override string TransferNoun => "empties";
        public override string TransferGoneReason => "passed along to someone else";

        public override string EmptyText =>
            "No empties yet. Go !drink one of your bottles and the empty will stay in your collection.";

        public override bool Holds(Collectible item)
        {
            return item is MilkBottle bottle && bottle.IsEmpty;
        }

        public override bool AcceptsNamed(Collectible item)
        {
            return Holds(item);
        }

        protected override string HoldingNoun(int count) => count == 1 ? "empty" : "empties";

        protected override DateTime ListedAt(Collectible item)
        {
            return ((MilkBottle)item).emptiedAt ?? item.acquiredAt;
        }

        protected override string DossierBreakdown(List<Collectible> items) => null;
    }
}
