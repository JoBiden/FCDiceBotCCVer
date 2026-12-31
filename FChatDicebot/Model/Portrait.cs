using MongoDB.Bson.Serialization.Attributes;

namespace FChatDicebot.Model
{
    /// <summary>
    /// A painting of a resident or an NPC, remembering how they looked when it was made. Both parts
    /// are stored as display text, so a portrait never changes afterwards.
    /// </summary>
    public class Portrait : Collectible
    {
        /// <summary>"dragon", or null if they had no species.</summary>
        [BsonIgnoreIfNull]
        public string species { get; set; }

        /// <summary>"a tuxedo", or null if they had no outfit.</summary>
        [BsonIgnoreIfNull]
        public string outfit { get; set; }

        /// <summary>"a dragon in a tuxedo", with whichever part is missing left out. Null when both are.</summary>
        [BsonIgnore]
        public string Description
        {
            get
            {
                string who = string.IsNullOrEmpty(species) ? "" : Utils.AnOrA(species) + " " + species;
                string wearing = string.IsNullOrEmpty(outfit) ? "" : "in " + outfit;
                string both = (who + " " + wearing).Trim();
                return both.Length == 0 ? null : both;
            }
        }

        [BsonIgnore]
        public override string TypeLabel => "portrait";

        [BsonIgnore]
        public override string EiconVerbKey => "portrait";

        /// <summary>A portrait of this resident as they are now, without its number, name or date.</summary>
        public static Portrait Of(Profile sitter)
        {
            string monster = null, attire = null;
            sitter?.characteristics?.TryGetValue("monster", out monster);
            sitter?.characteristics?.TryGetValue("attire", out attire);
            return new Portrait
            {
                species = string.IsNullOrEmpty(monster) ? null : Utils.MonsterToText(monster),
                outfit = string.IsNullOrEmpty(attire) ? null : Utils.AttireToText(attire),
            };
        }
    }
}
