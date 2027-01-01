using MongoDB.Bson.Serialization.Attributes;

namespace FChatDicebot.Model
{
    /// <summary>
    /// A picture of someone, remembering how they looked when it was made. Both parts are stored as
    /// display text, so it never changes afterwards.
    /// </summary>
    public abstract class Likeness : Collectible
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

        /// <summary>Records how this resident looks now.</summary>
        protected void Capture(Profile sitter)
        {
            string monster = null, attire = null;
            sitter?.characteristics?.TryGetValue("monster", out monster);
            sitter?.characteristics?.TryGetValue("attire", out attire);
            species = string.IsNullOrEmpty(monster) ? null : Utils.MonsterToText(monster);
            outfit = string.IsNullOrEmpty(attire) ? null : Utils.AttireToText(attire);
        }
    }
}
