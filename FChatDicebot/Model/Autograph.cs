using MongoDB.Bson.Serialization.Attributes;
using System;
using System.Globalization;

namespace FChatDicebot.Model
{
    /// <summary>A resident's or an NPC's signature, with whatever line they wrote beside it.</summary>
    public class Autograph : Collectible
    {
        /// <summary>Stands for the day the autograph was given, in an NPC's lines.</summary>
        public const string DateToken = "{date}";

        /// <summary>What they wrote, or null for just a signature. Can contain bbcode.</summary>
        [BsonIgnoreIfNull]
        public string line { get; set; }

        /// <summary>The line in quotes, or null for just a signature.</summary>
        [BsonIgnore]
        public string QuotedLine => Quote(line);

        [BsonIgnore]
        public override string TypeLabel => "autograph";

        [BsonIgnore]
        public override string EiconVerbKey => "autograph";

        public static string Quote(string line)
        {
            return string.IsNullOrEmpty(line) ? null : "\"" + line + "\"";
        }

        /// <summary>
        /// An autograph from this NPC with one of their own lines, picked at random. Just a
        /// signature if they have none.
        /// </summary>
        public static Autograph FromNpc(Profile npc, Random rng, DateTime now)
        {
            var lines = npc?.autographLines;
            if (lines == null || lines.Count == 0) return new Autograph();
            return new Autograph
            {
                line = lines[rng.Next(lines.Count)]
                    .Replace(DateToken, now.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture)),
            };
        }
    }
}
