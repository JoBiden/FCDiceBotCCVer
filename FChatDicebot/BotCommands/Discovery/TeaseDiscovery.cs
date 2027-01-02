using System;
using System.Collections.Generic;
using System.Linq;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>
    /// A touch and somewhere to put it. Anything with a command of its own, such as a kiss or a lick,
    /// belongs to <see cref="DareDiscovery"/> and stays out of here.
    /// </summary>
    public class TeaseDiscovery : IDiscovery
    {
        public string Key { get { return "tease"; } }
        public string[] Aliases { get { return new string[0]; } }
        public string Label { get { return "Tease"; } }
        public string MadeFrom { get { return "touch, bodypart"; } }

        /// <summary>Each touch, and the word it needs before whoever is touched.</summary>
        public static readonly IReadOnlyDictionary<string, string> Touches = new Dictionary<string, string>
        {
            { "nibble", " on" }, { "suck", " on" }, { "tickle", "" }, { "caress", "" }, { "grind", " against" }, { "squeeze", "" }
        };

        // Nothing to touch, or nothing anyone wants nibbled. Asking for one by name still works.
        private static readonly string[] NeverAtRandom = { "mind", "soul", "eye" };

        public string Discover(DiscoveryContext context)
        {
            List<string> words = (context.Filter ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
            string touch = words.FirstOrDefault(w => Touches.ContainsKey(w));
            if (touch == null)
                touch = DiscoverySupport.PickOne(Touches.Keys.ToList(), context.Rng);
            else
                words.RemoveAll(w => w == touch || w == Touches[touch].Trim());
            context.Filter = words.Count == 0 ? null : string.Join(" ", words);

            Identifier picked;
            bool named = context.Filter != null && DiscoverySupport.HoldsNamed(context, "bodypart", context.Filter);
            string bodypart = DiscoverySupport.PickRendered(context, "bodypart", true, out picked, named ? new string[0] : NeverAtRandom);
            if (bodypart == null) return DiscoverySupport.NothingFound("bodyparts", context.Filter);

            return "The Chateau has an idea for you: [b]" + touch + "[/b]" + Touches[touch] + " someone's [b]" + bodypart + "[/b].";
        }
    }
}
