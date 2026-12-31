using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>Autographs in <c>!collection</c> and <c>!pay</c>: a row per signer and line.</summary>
    public class AutographCollectionSection : CollectionSection
    {
        private static readonly string[] Words = { "autographs", "autograph" };

        public override Type ItemType => typeof(Autograph);
        public override string Header => "Autographs";
        public override string FilterToken => Words[0];
        public override string[] Keywords => Words;

        public override string EmptyText =>
            "No autographs in your collection yet. Ask a willing resident for one with !" + AutographProcessor.Verb + ".";

        public override string TransferNoun => "autographs";
        public override string TransferGiveFlavor => "Careful, the ink might smudge!";
        public override string TransferTakeFlavor => "Who knew you were such a fan?";
        public override string TransferGoneReason => "passed along to someone else";

        protected override string HoldingNoun(int count) => count == 1 ? "autograph" : "autographs";

        protected override string Detail(Collectible item) => ((Autograph)item).QuotedLine;

        public override string DescribeParcel(IChateauDatabase database, List<Collectible> items)
        {
            var autographs = items == null ? new List<Autograph>() : items.OfType<Autograph>().ToList();
            if (autographs.Count == 0) return string.Empty;

            var eicons = CollectionInventory.NewEiconCache();
            var pieces = autographs
                .GroupBy(a => new { Subject = a.subjectName ?? "", Line = a.QuotedLine ?? "" })
                .Select(g => CountWord(g.Count()) + " from "
                    + CollectionInventory.SubjectTextWithEicon(database, g.First().subjectName, AutographProcessor.Verb, eicons)
                    + (g.Key.Line.Length == 0 ? "" : ", " + g.Key.Line))
                .ToList();

            // A line follows a comma, so two pieces need one too: "one from Bob, "Hi", and one from Rona".
            string list = pieces.Count == 2 && pieces[0].Contains(", ")
                ? pieces[0] + ", and " + pieces[1]
                : JoinWithAnd(pieces);
            return "[b]" + autographs.Count + " " + HoldingNoun(autographs.Count) + "[/b]: " + list;
        }
    }
}
