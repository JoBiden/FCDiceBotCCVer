using MongoDB.Bson.Serialization.Attributes;
using System;

namespace FChatDicebot.Model
{
    /// <summary>A tissue a resident or an NPC used, remembering what it wiped up.</summary>
    public class UsedTissue : Collectible
    {
        /// <summary>What a tissue was used for when no one says.</summary>
        public const string DefaultSubstance = "cum";

        /// <summary>A substance identifier.</summary>
        public string substance { get; set; }

        [BsonIgnore]
        public string SubstanceText => Utils.SubstanceToText(substance);

        [BsonIgnore]
        public override string TypeLabel => "used tissue";

        [BsonIgnore]
        public override string EiconVerbKey => "tissue";

        /// <summary>
        /// A tissue from this NPC, used for one of their own substances picked at random. Null if
        /// they have none.
        /// </summary>
        public static UsedTissue FromNpc(Profile npc, Random rng)
        {
            var substances = npc?.tissueSubstances;
            return substances == null || substances.Count == 0
                ? null
                : new UsedTissue { substance = substances[rng.Next(substances.Count)] };
        }
    }
}
