using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// One article of clothing residents can part with, and everything that differs between one
    /// article and the next. The processor, the commands and the collection section are shared by
    /// every kind and read their verbs and wording from here, so a new article is an entry below,
    /// a <see cref="Clothing"/> subclass, and its two command classes.
    /// </summary>
    public sealed class ClothingKind
    {
        public static readonly ClothingKind Panties = new ClothingKind(
            "panties", "panties", "panties", isPair: true, itemType: typeof(Panties), create: () => new Panties())
        {
            GiveFlavor = "What a thoughtful gift!",
            TakeFlavor = "Sharing is caring!",
        };

        public static readonly ClothingKind Bra = new ClothingKind(
            "bra", "bra", "bras", isPair: false, itemType: typeof(Bra), create: () => new Bra())
        {
            PayWords = new[] { "bras", "bra" },
            GiveFlavor = "How uplifting!",
            TakeFlavor = "Thank you for your support!",
        };

        public static readonly ClothingKind Socks = new ClothingKind(
            "socks", "socks", "socks", isPair: true, itemType: typeof(Socks), create: () => new Socks())
        {
            GiveFlavor = "When were they last washed?",
            TakeFlavor = "Hopefully they come as a matching pair!",
        };

        public static readonly ClothingKind Shoes = new ClothingKind(
            "shoes", "shoes", "shoes", isPair: true, itemType: typeof(Shoes), create: () => new Shoes())
        {
            GiveFlavor = "Are they fresh, or well worn?",
            TakeFlavor = "Are they also available in XXXXXS, asking for a tiny friend...",
        };

        /// <summary>
        /// "hats" is a currency, so on its own it can't also mean this in <c>!pay</c>. The
        /// singular is the payment word, and "hats" works wherever a currency isn't possible.
        /// </summary>
        public static readonly ClothingKind Hat = new ClothingKind(
            "hat", "hat", "hats", isPair: false, itemType: typeof(Hat), create: () => new Hat())
        {
            PayWords = new[] { "hat" },
            GiveFlavor = "Is that enough for a whole trick, yet?",
            TakeFlavor = "You don't [i]have[/i] to shout 'give me your hat' when asking, but it is encouraged.",
        };

        /// <summary>Every kind, in the order <c>!collection</c> lists them.</summary>
        public static readonly IReadOnlyList<ClothingKind> All = new[] { Panties, Bra, Socks, Shoes, Hat };

        private readonly Func<Clothing> _create;

        private ClothingKind(string verb, string article, string plural, bool isPair, Type itemType, Func<Clothing> create)
        {
            Verb = verb;
            Article = article;
            Plural = plural;
            IsPair = isPair;
            ItemType = itemType;
            PayWords = new[] { plural };
            _create = create;
            Roles = InteractionProcessors.RoleSpec.Invertible(primaryVerb: verb, invertedVerb: "give" + verb);
        }

        /// <summary>The asking command, which is also the interaction type and the eicon slot.</summary>
        public string Verb { get; }

        /// <summary>The offering command.</summary>
        public string GiveVerb => Roles.InvertedVerb;

        /// <summary>Asking makes the asker the holder; offering makes the other resident the holder.</summary>
        public InteractionProcessors.RoleSpec Roles { get; }

        /// <summary>One item as worn: "the {socks}", "the {bra}".</summary>
        public string Article { get; }

        /// <summary>The kind as a whole: "Socks", "Bras".</summary>
        public string Plural { get; }

        /// <summary>Whether one item is "a pair of" something.</summary>
        public bool IsPair { get; }

        public Type ItemType { get; }

        /// <summary>
        /// The words <c>!pay</c> takes for this kind, the stored one first. The first is written
        /// into every completed payment, so it can't be renamed once shipped.
        /// </summary>
        public string[] PayWords { get; private set; }

        public string GiveFlavor { get; private set; }
        public string TakeFlavor { get; private set; }

        /// <summary>"them" or "it", for one item.</summary>
        public string Them => IsPair ? "them" : "it";

        /// <summary>"pair of socks", "bras".</summary>
        public string CountNoun(int count)
        {
            if (IsPair) return (count == 1 ? "pair of " : "pairs of ") + Plural;
            return count == 1 ? Article : Plural;
        }

        /// <summary>One of a resident's own: "a pair of their socks", "one of their bras".</summary>
        public string OneOf(string whose)
        {
            return (IsPair ? "a pair of " : "one of ") + whose + " " + Plural;
        }

        /// <summary>
        /// Timer stamped on the giver when they part with one, running to the end of the Chateau
        /// day. An active one means today's is gone, which both the daily limit and the outfit
        /// titles read.
        /// </summary>
        public string GivenTimerKey => "clothing_given_" + Verb;

        /// <summary>When this resident can part with another, or null if they still can today.</summary>
        public DateTime? GivenAwayUntil(Profile giver)
        {
            if (giver?.timers == null || !giver.timers.TryGetValue(GivenTimerKey, out CoolDown timer)) return null;
            return DateTime.UtcNow < timer.timerEnd ? timer.timerEnd : (DateTime?)null;
        }

        public Clothing Create()
        {
            return _create();
        }

        /// <summary>The kind a typed verb belongs to, asking or offering, or null.</summary>
        public static ClothingKind ByVerb(string verb)
        {
            return All.FirstOrDefault(k =>
                string.Equals(k.Verb, verb, StringComparison.OrdinalIgnoreCase)
                || string.Equals(k.GiveVerb, verb, StringComparison.OrdinalIgnoreCase));
        }
    }
}
