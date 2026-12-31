using MongoDB.Bson.Serialization.Attributes;

namespace FChatDicebot.Model
{
    /// <summary>
    /// One pair of panties in a resident's collection, kept for life under its
    /// <see cref="Collectible.serial"/> and remembering whose they were.
    ///
    /// The first non-bottle <see cref="Collectible"/>, and deliberately a thin one: it adds no
    /// fields of its own. Everything that makes it a real item — the number, the frozen subject
    /// name, the acquisition time, the listing, the transfer, the privacy rule — comes from the
    /// base class. That is the whole argument for having promoted bottles into a framework.
    ///
    /// Panties change hands between residents or not at all.
    /// </summary>
    public class Panties : Collectible
    {
        /// <inheritdoc/>
        [BsonIgnore]
        public override string TypeLabel => "pair of panties";

        /// <summary>The <c>!seteicon panties</c> slot, which both panties verbs fold onto.</summary>
        public const string EiconVerb = "panties";

        /// <inheritdoc/>
        [BsonIgnore]
        public override string EiconVerbKey => EiconVerb;

    }
}
