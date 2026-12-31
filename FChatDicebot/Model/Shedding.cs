using MongoDB.Bson.Serialization.Attributes;

namespace FChatDicebot.Model
{
    /// <summary>
    /// Something a resident or an NPC shed, such as a feather or a scale. What it is and what they
    /// were are fixed when it is made, so it never changes afterwards.
    /// </summary>
    public class Shedding : Collectible
    {
        /// <summary>A <see cref="SheddingPiece.Key"/>.</summary>
        public string piece { get; set; }

        /// <summary>"dragon", or null for one from no one in particular or from someone with no species.</summary>
        [BsonIgnoreIfNull]
        public string species { get; set; }

        [BsonIgnore]
        public SheddingPiece Piece => SheddingPiece.ByKey(piece) ?? SheddingPiece.Default;

        [BsonIgnore]
        public override string TypeLabel => "shedding";

        [BsonIgnore]
        public override string EiconVerbKey => "shedding";

        /// <summary>What this resident sheds as they are now, without its number, name or date.</summary>
        public static Shedding Of(Profile giver)
        {
            string monster = null;
            giver?.characteristics?.TryGetValue("monster", out monster);
            return new Shedding
            {
                piece = SheddingPiece.For(giver).Key,
                species = string.IsNullOrEmpty(monster) ? null : Utils.MonsterToText(monster),
            };
        }
    }
}
