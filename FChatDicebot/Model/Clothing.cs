using MongoDB.Bson.Serialization.Attributes;

namespace FChatDicebot.Model
{
    /// <summary>
    /// An article of clothing in a resident's collection, remembering whose it was. Adds no fields:
    /// the number, the frozen subject name, the listing, the transfer and the privacy rule all come
    /// from <see cref="Collectible"/>, and the wording from <see cref="ClothingKind"/>.
    ///
    /// Each article is its own class because the class name is what the database stores.
    /// </summary>
    public abstract class Clothing : Collectible
    {
        [BsonIgnore]
        public abstract ClothingKind Kind { get; }

        /// <inheritdoc/>
        [BsonIgnore]
        public override string TypeLabel => Kind.CountNoun(1);

        /// <summary>The asking verb's <c>!seteicon</c> slot, which the offering verb folds onto.</summary>
        [BsonIgnore]
        public override string EiconVerbKey => Kind.Verb;
    }

    public class Panties : Clothing
    {
        [BsonIgnore]
        public override ClothingKind Kind => ClothingKind.Panties;
    }

    public class Bra : Clothing
    {
        [BsonIgnore]
        public override ClothingKind Kind => ClothingKind.Bra;
    }

    public class Socks : Clothing
    {
        [BsonIgnore]
        public override ClothingKind Kind => ClothingKind.Socks;
    }

    public class Shoes : Clothing
    {
        [BsonIgnore]
        public override ClothingKind Kind => ClothingKind.Shoes;
    }

    public class Hat : Clothing
    {
        [BsonIgnore]
        public override ClothingKind Kind => ClothingKind.Hat;
    }
}
