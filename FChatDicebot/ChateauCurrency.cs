namespace FChatDicebot
{
    /// <summary>
    /// Constants for milking, drinking and collections: the milk roll, the corruption-value
    /// thresholds used to tag a bottle at milking time, and what drinking one does. The Chateau
    /// always provides the empties needed to <c>!milk</c>. Currencies themselves live in
    /// <see cref="Model.Profile.currencies"/>.
    /// </summary>
    public static class ChateauCurrency
    {
        // -----------------------------------------------------------------------
        // !milk roll
        // -----------------------------------------------------------------------

        /// <summary>Inclusive lower bound for the milk bottle quantity roll.</summary>
        public const int MilkRollMin = 1;

        /// <summary>Inclusive upper bound for the milk bottle quantity roll.</summary>
        public const int MilkRollMax = 3;

        // -----------------------------------------------------------------------
        // !drink
        // -----------------------------------------------------------------------

        /// <summary>
        /// Corruption moved onto the drinker per tagged bottle: a "corrupt" bottle shifts them
        /// this far toward corruption, a "purified" one this far toward purity. Untagged
        /// bottles move nothing.
        /// </summary>
        public const int DrinkCorruptionShiftPerBottle = 1;

        /// <summary>
        /// How much corruption a resident can absorb by drinking in one Chateau day. Tracked
        /// under its own <c>drinkshift_</c> key so it never draws from the per-pair
        /// <c>!corrupt</c> quota. This is the load-bearing balance lever: bottles can be pooled
        /// through <c>!pay</c>, so supply scarcity alone would not bound the drift.
        /// </summary>
        public const int DrinkCorruptionDailyLimit = 3;

        /// <summary>
        /// Chance that drinking a substance deepens an addiction the drinker already carries.
        /// Intensify-only — a first bottle can never hook a clean resident.
        /// </summary>
        public const double DrinkAddictionChance = 0.10;

        /// <summary>
        /// Corruption moved onto the drinker by one drink straight from the source
        /// (<c>!drinkfrom</c> / <c>!forcedrink</c>) — double a bottle's, because nothing sat in
        /// glass first. Doubling rather than some other multiplier keeps the arithmetic legible
        /// to residents: a source drink is exactly two bottles' worth of
        /// <see cref="DrinkCorruptionDailyLimit"/>.
        ///
        /// The tag itself still comes from the source's live corruption at the usual
        /// <see cref="CorruptionTagThreshold"/>, so a neutral resident is no more potent at the
        /// tap than in a bottle — fresher is a bigger push, not a wider net.
        /// </summary>
        public const int SourceDrinkCorruptionShift = 2;

        /// <summary>
        /// Chance that a source drink deepens an addiction the drinker already carries — double
        /// <see cref="DrinkAddictionChance"/>. Intensify-only on both paths: no drink of any
        /// strength can hook a clean resident.
        /// </summary>
        public const double SourceDrinkAddictionChance = 0.20;

        /// <summary>
        /// Serial numbers listed per group in <c>!collection</c> before the "and N more" tail.
        /// Applies to every collectible type, not just bottles — the serial space is shared, so
        /// the display cap is too.
        /// </summary>
        public const int SerialDisplayCap = 8;

        // -----------------------------------------------------------------------
        // Corruption tag thresholds (applied at milking time)
        // -----------------------------------------------------------------------

        /// <summary>
        /// Recipient corruption value at or beyond which the milked bottles get
        /// a corruption tag. <c>corruption &lt;= -Threshold</c> ⇒ <c>"corrupt"</c>;
        /// <c>corruption &gt;= +Threshold</c> ⇒ <c>"purified"</c>; otherwise no tag.
        /// </summary>
        public const int CorruptionTagThreshold = 10;

        public const string CorruptTag = "corrupt";
        public const string PurifiedTag = "purified";

        /// <summary>
        /// Map a recipient's corruption value to the corruption tag a fresh
        /// milking should carry: <c>"corrupt"</c>, <c>"purified"</c>, or null in
        /// the neutral band.
        /// </summary>
        public static string GetCorruptionTagForValue(int corruption)
        {
            if (corruption <= -CorruptionTagThreshold) return CorruptTag;
            if (corruption >= CorruptionTagThreshold) return PurifiedTag;
            return null;
        }
    }
}
