using FChatDicebot;
using FChatDicebot.BotCommands;
using System.Collections.Generic;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    public class StoriedItemTests
    {
        [Theory]
        [InlineData("bottles SIN 12 13", "bottles #12 #13")]
        [InlineData("SIN12, sin13", "#12 #13")]
        [InlineData("sins #12, 13 and 14", "#12 #13 #14")]
        [InlineData("SIN: 12 bottles", "#12 bottles")]
        [InlineData("#12 #13", "#12 #13")]
        [InlineData("3 bottles", "3 bottles")]
        [InlineData("sin bottles 3", "sin bottles 3")]
        [InlineData("single sin", "single sin")]
        [InlineData("[user]Sin 3[/user] hats SIN 4", "[user]Sin 3[/user] hats #4")]
        [InlineData("[user]Big Sin 3 Two[/user] hats", "[user]Big Sin 3 Two[/user] hats")]
        [InlineData("SIN 0", "SIN 0")]
        [InlineData("SIN -4", "SIN -4")]
        public void NormalizeTerms(string typed, string expected)
        {
            string[] once = StoriedItem.NormalizeTerms(typed.Split(' '));
            Assert.Equal(expected, string.Join(" ", once));
            Assert.Equal(once, StoriedItem.NormalizeTerms(once));
        }

        [Fact]
        public void ParseNumbers_ReadsEveryForm_Once()
        {
            Assert.Equal(new List<int> { 12, 7, 5 }, StoriedItem.ParseNumbers("bottles #12 SIN 7 12 5 and hats 3".Split(' ')));
            Assert.Empty(StoriedItem.ParseNumbers(null));
        }

        [Fact]
        public void Pay_OnlyReadsNumbers_WhenAKindOfItemIsNamed()
        {
            var pay = new ChateauPay();
            Assert.Equal(new[] { "sin", "5", "gems" }, pay.PrepareTerms(new[] { "sin", "5", "gems" }));

            var typed = pay.PrepareTerms(new[] { "bob", "smith", "hats", "SIN", "5", "6" });
            Assert.Equal(new[] { "bob", "smith", "hats", "#5", "#6" }, typed);
            var names = new[] { new ProfileName { userName = "Bob Smith", displayName = "Bob Smith" } };
            Assert.Equal("Bob Smith", RecipientResolver.Resolve(typed, pay.ArgumentKeywords, names).ResolvedName);
        }

        [Fact]
        public void Wording()
        {
            Assert.Equal("The Chateau recognizes it as Storied Item Number 38, magically labeling it [b]SIN 38[/b].",
                StoriedItem.Recognized(38));
            Assert.Equal(StoriedItem.Recognized(38), StoriedItem.RecognizedBottles(38, 1));
            Assert.Equal("The Chateau recognizes the bottles as Storied Items Number 38 and 39, labeling them with their respective SIN.",
                StoriedItem.RecognizedBottles(38, 2));
            Assert.Equal("The Chateau recognizes the bottles as Storied Items Number 38, 39, and 40, labeling them with their respective SIN.",
                StoriedItem.RecognizedBottles(38, 3));
            Assert.Equal("SIN 12, ?, and 1 more", StoriedItem.List(new[] { 12, 0, 4 }, 2));
            Assert.Equal("", StoriedItem.List(null, 2));
        }
    }
}
