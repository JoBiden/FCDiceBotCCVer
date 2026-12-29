using System.Collections.Generic;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>Something in a room, found by walking into the room: monster plus location.</summary>
    public class EncounterDiscovery : IDiscovery
    {
        public string Key { get { return "encounter"; } }
        // Deliberately not aliased to "monster": that is a real identifier category, and
        // "!discover monster" should roll one monster rather than quietly compose a scene.
        public string[] Aliases { get { return new string[] { "creature" }; } }
        public string Label { get { return "Encounter"; } }
        public string MadeFrom { get { return "monster, location"; } }

        private static readonly string[] Formats =
        {
            "Entering {location}, you spot {a} {monster}.",
            "You only came to {location} for some quiet, but {a} {monster} had the same idea.",
            "Muffled humming leads you to {a} {monster} {at}.",
            "{a} {monster} looks up as you wander by {location}."
        };

        public string Discover(DiscoveryContext context)
        {
            string problem;
            Dictionary<string, string> rolls = DiscoverySupport.RollEach(context, new[] { "monster", "location" }, null, out problem);
            if (rolls == null) return problem;

            return DiscoveryFormat.FillOne(Formats, context.Rng, new Dictionary<string, string>
            {
                { "monster", rolls["monster"] },
                { "at", rolls["location"] },
                { "location", DiscoverySupport.PlaceName(rolls["location"]) }
            });
        }
    }
}
