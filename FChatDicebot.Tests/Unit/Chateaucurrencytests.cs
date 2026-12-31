using FChatDicebot;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    /// <summary>
    /// Tests for the ChateauCurrency corruption-tag thresholds. These are
    /// pure functions — no database needed — so the class isn't part of the Database
    /// collection.
    /// </summary>
    public class ChateauCurrencyTests
    {
        // -------------------------------------------------------------------
        // GetCorruptionTagForValue (thresholds)
        // -------------------------------------------------------------------

        [Theory]
        [InlineData(-100)]
        [InlineData(-10)]
        public void GetCorruptionTagForValue_AtOrBelowNegativeThreshold_ReturnsCorrupt(int corruption)
        {
            Assert.Equal(ChateauCurrency.CorruptTag, ChateauCurrency.GetCorruptionTagForValue(corruption));
        }

        [Theory]
        [InlineData(100)]
        [InlineData(10)]
        public void GetCorruptionTagForValue_AtOrAbovePositiveThreshold_ReturnsPurified(int corruption)
        {
            Assert.Equal(ChateauCurrency.PurifiedTag, ChateauCurrency.GetCorruptionTagForValue(corruption));
        }

        [Theory]
        [InlineData(-9)]
        [InlineData(0)]
        [InlineData(9)]
        public void GetCorruptionTagForValue_InNeutralBand_ReturnsNull(int corruption)
        {
            Assert.Null(ChateauCurrency.GetCorruptionTagForValue(corruption));
        }
    }
}
