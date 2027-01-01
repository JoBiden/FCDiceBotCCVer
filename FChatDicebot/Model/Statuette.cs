using MongoDB.Bson.Serialization.Attributes;

namespace FChatDicebot.Model
{
    /// <summary>
    /// A little stone figure of a resident, given by them. It stays with whoever they gave it to. Its
    /// number is stored but never shown. For the one a resident still carries, see <see cref="StatuetteCarry"/>.
    /// </summary>
    public class Statuette : Likeness
    {
        [BsonIgnore]
        public override string TypeLabel => "statuette";

        [BsonIgnore]
        public override string EiconVerbKey => "statuette";

        [BsonIgnore]
        public override bool IsTransferable => false;

        /// <summary>A statuette of this resident as they are now, without its number, name or date.</summary>
        public static Statuette Of(Profile sitter)
        {
            var statuette = new Statuette();
            statuette.Capture(sitter);
            return statuette;
        }
    }
}
