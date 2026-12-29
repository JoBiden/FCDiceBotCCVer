using FChatDicebot.BotCommands;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    public class ConsentAndCategoryTextTests
    {
        private static readonly string[] Keys = { "job", "vice", "currency", "attire", "fox", "bodypart" };

        [Theory]
        [InlineData("job", "job")]
        [InlineData("jobs", "job")]
        [InlineData("Vices", "vice")]
        [InlineData("currencies", "currency")]
        [InlineData("foxes", "fox")]
        [InlineData("nonsense", "nonsense")]
        [InlineData(null, "")]
        public void ResolveCategoryKey_AcceptsPlurals(string typed, string expected)
        {
            Assert.Equal(expected, ChateauIdentifiers.ResolveCategoryKey(typed, Keys));
        }

        [Fact]
        public void AppendResult_SeparatesResultsWithABlankLine()
        {
            Assert.Equal("first\n\nsecond", ChateauConsent.AppendResult("first", "second"));
        }

        [Theory]
        [InlineData("", "only", "only")]
        [InlineData("first", "", "first")]
        [InlineData("first", null, "first")]
        public void AppendResult_AddsNoGapAroundEmptyResults(string message, string result, string expected)
        {
            Assert.Equal(expected, ChateauConsent.AppendResult(message, result));
        }
    }
}
