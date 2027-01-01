using FChatDicebot.Database;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;

namespace FChatDicebot
{
    /// <summary>
    /// Statuettes in <c>!collection</c>: how many someone holds is theirs
    /// to tell, so nothing public counts them, and they never move through <c>!pay</c>.
    /// </summary>
    public class StatuetteCollectionSection : CollectionSection
    {
        private static readonly string[] Words = { "statuettes", "statuette" };

        public override Type ItemType => typeof(Statuette);
        public override string Header => "Statuettes";
        public override string FilterToken => Words[0];
        public override string[] Keywords => Words;

        public override string EmptyText =>
            "No statuettes in your collection yet. It would be rude to ask directly for one, if someone wants you to have it, they will offer themself.";

        protected override bool CountIsPrivate => true;

        protected override string HoldingNoun(int count) => count == 1 ? "statuette" : "statuettes";

        protected override string Detail(Collectible item) => ((Statuette)item).Description;

        public override string PayerRefusal =>
            "Just thinking of giving away a statuette someone chose to entrust you with has the stone feeling heavy in your hand, and you set it back down. Find something else to pay with!";
        public override string BillerRefusal =>
            "Statuettes only change hands once, when they're given from the one depicted to its intended recipient. Find something else to ask for!";

        public override string TransferNoun => "statuettes";
        public override string TransferGiveFlavor => null;
        public override string TransferGoneReason => null;
        public override string DescribeParcel(IChateauDatabase database, List<Collectible> items) => string.Empty;
    }
}
