using MongoDB.Bson.Serialization.Attributes;

namespace FChatDicebot.Model
{
    /// <summary>A painting of a resident or an NPC.</summary>
    public class Portrait : Likeness
    {
        [BsonIgnore]
        public override string TypeLabel => "portrait";

        [BsonIgnore]
        public override string EiconVerbKey => "portrait";

        /// <summary>A portrait of this resident as they are now, without its number, name or date.</summary>
        public static Portrait Of(Profile sitter)
        {
            var portrait = new Portrait();
            portrait.Capture(sitter);
            return portrait;
        }
    }
}
