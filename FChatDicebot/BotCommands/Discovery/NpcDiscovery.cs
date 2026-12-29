using System.Collections.Generic;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>
    /// A resident of the Chateau nobody has met yet: monster, job and attire, composed into
    /// one line.
    /// </summary>
    public class NpcDiscovery : IDiscovery
    {
        public string Key { get { return "npc"; } }
        public string[] Aliases { get { return new string[] { "resident", "person" }; } }
        public string Label { get { return "NPC"; } }
        public string MadeFrom { get { return "monster, job, attire"; } }

        private static readonly string[] Formats =
        {
            "Standing out from the crowd, {a} {monster} {job}, in {attire}.",
            "{a} {monster} you hadn't noticed until now, dressed in {attire} and working as {a} {job}.",
            "{a} cute {monster}, going about their {job} duties in {attire}.",
            "You can't believe this is your first time seeing {a} {monster} {job} in {attire}.",
            "Nobody told the new {job} about the dress code, so here is {a} {monster} in {attire}.",
            "{a} {monster} in {attire} hurries past, already late for their shift as {a} {job}.",
            "You take the {monster} in {attire} for a visitor, until someone calls for the {job} and they look up.",
            "Leaning in a doorway, {a} {monster} in {attire} explains what {a} {job} does all day."
        };

        public string Discover(DiscoveryContext context)
        {
            string problem;
            Dictionary<string, string> rolls = DiscoverySupport.RollEach(context, new[] { "monster", "job", "attire" }, null, out problem);
            if (rolls == null) return problem;

            return DiscoveryFormat.FillOne(Formats, context.Rng, new Dictionary<string, string>
            {
                { "monster", rolls["monster"] },
                { "job", DiscoverySupport.JobNoun(rolls["job"]) },
                { "attire", rolls["attire"] }
            });
        }
    }
}
