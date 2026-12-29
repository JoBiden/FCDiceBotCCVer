using System.Collections.Generic;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>
    /// A room somebody has just left: location, an object they left in it, and what the air
    /// still smells of.
    /// </summary>
    public class SceneDiscovery : IDiscovery
    {
        public string Key { get { return "scene"; } }
        public string[] Aliases { get { return new string[] { "room" }; } }
        public string Label { get { return "Scene"; } }
        public string MadeFrom { get { return "location, object, scent"; } }

        private static readonly string[] Formats =
        {
            "There's nobody {at}, just {a} {object} and {scent}.",
            "{scent} leads you to {location}, where {a} {object} sits waiting.",
            "You find {a} {object} {at}. Whoever left it behind left {scent}, too.",
            "Whatever happened {at}, it involved {a} {object} and left {scent} hanging in the air."
        };

        // Nobody leaves a building behind in the kitchen, unless a resident asks for one.
        private const string NeverAtRandom = "building";

        public string Discover(DiscoveryContext context)
        {
            string problem;
            Dictionary<string, string> rolls = DiscoverySupport.RollEach(context, new[] { "location", "object", "scent" }, NeverAtRandom, out problem);
            if (rolls == null) return problem;

            return DiscoveryFormat.FillOne(Formats, context.Rng, new Dictionary<string, string>
            {
                { "at", rolls["location"] },
                { "location", DiscoverySupport.PlaceName(rolls["location"]) },
                { "object", rolls["object"] },
                { "scent", rolls["scent"] }
            });
        }
    }
}
