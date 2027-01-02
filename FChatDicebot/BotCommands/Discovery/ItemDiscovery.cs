using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>One thing from a short hand-written list, wherever the resident happens to find it.</summary>
    public class ItemDiscovery : IDiscovery
    {
        public static readonly ItemDiscovery Toy = new ItemDiscovery("toy", "Toy", "something to play with",
            new[]
            {
                "You open a drawer and find [b]{item}[/b], surprisingly clean.",
                "Someone left you a gift box. Inside is [b]{item}[/b], with no note."
            },
            new[]
            {
                "a butt plug", "a string of anal beads", "a dildo", "a pair of nipple clamps", "a nipple chain",
                "a bottle of aphrodisiac", "an egg vibrator", "a set of milking cups", "a saddle vibrator",
                "a set of vibrating lingerie", "a vibrating ring"
            });

        public static readonly ItemDiscovery Restraint = new ItemDiscovery("restraint", "Restraint", "something to be tied up in",
            new[]
            {
                "One of the Chateau's mimics coughs up [b]{item}[/b] and looks very pleased about it.",
                "You find [b]{item}[/b] hanging on a hook, already adjusted to your size."
            },
            new[]
            {
                "a pair of padded cuffs", "a pair of bondage mittens", "a wooden yoke", "a pet collar",
                "a posture collar", "a locking corset", "a shibari harness", "a coil of soft rope",
                "a pair of ballet boots", "a chastity belt", "a spreader bar", "a ball gag", "a blindfold",
                "an armbinder", "a pair of thumb cuffs", "a set of heavy manacles",
                "a sturdy metal slave collar", "a pair of slave boots"
            });

        private readonly string[] _formats;

        private ItemDiscovery(string key, string label, string madeFrom, string[] formats, string[] items)
        {
            Key = key;
            Label = label;
            MadeFrom = madeFrom;
            _formats = formats;
            Items = items;
        }

        public string Key { get; }
        public string[] Aliases { get { return new string[0]; } }
        public string Label { get; }
        public string MadeFrom { get; }
        public IReadOnlyList<string> Items { get; }

        public string Discover(DiscoveryContext context)
        {
            List<string> fitting = Items
                .Where(i => string.IsNullOrEmpty(context.Filter) || i.IndexOf(context.Filter, StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();
            if (fitting.Count == 0)
                return "We looked, but there's no " + Key + " matching '" + context.Filter + "'. Try !discover " + Key + " on its own.";

            return DiscoveryFormat.FillOne(_formats, context.Rng,
                new Dictionary<string, string> { { "item", DiscoverySupport.PickOne(fitting, context.Rng) } });
        }
    }
}
