using FChatDicebot;
using FChatDicebot.BotCommands;
using System.Linq;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    public class ItemRequestTests
    {
        [Theory]
        [InlineData("[user]Bob[/user] panties 43", "43", false)]
        [InlineData("[user]Bob[/user] bottles 12 13", "12,13", false)]
        [InlineData("bottles 12, 13 [user]Bob[/user]", "12,13", false)]
        [InlineData("bottles SIN 12 13 12", "12,13", false)]
        [InlineData("SIN 12 bottles", "12", false)]
        [InlineData("#12 bottle", "12", false)]
        [InlineData("bottles", "", false)]
        [InlineData("bottles -12", "12", true)]
        [InlineData("12 bottles [user]Bob[/user]", "12", false)]
        [InlineData("12 [user]Bob[/user] bottles 13", "12,13", false)]
        [InlineData("-43 panties", "43", true)]
        public void Pay_ReadsNumbersAsSins(string typed, string serials, bool bill)
        {
            ItemRequest request = ItemRequest.ForParticularItems(typed.Split(' '));

            Assert.Null(request.Error);
            Assert.Equal(serials, string.Join(",", request.Serials));
            Assert.Equal(bill, request.IsBill);
            Assert.Equal(System.Math.Max(1, request.Serials.Count), request.Amount);
        }

        [Theory]
        [InlineData("0 hats")]
        [InlineData("hats 0")]
        public void Pay_RefusesZero(string typed)
        {
            Assert.Equal(ItemRequest.NothingText, ItemRequest.ForParticularItems(typed.Split(' ')).Error);
        }

        [Theory]
        [InlineData("[user]Bob[/user] 12 bottles milk", 12, false)]
        [InlineData("bottles 12", 12, false)]
        [InlineData("-2 panties", 2, true)]
        public void Bulk_ReadsAnAmount(string typed, int amount, bool bill)
        {
            ItemRequest request = ItemRequest.ForAnAmount(typed.Split(' '));

            Assert.Null(request.Error);
            Assert.Empty(request.Serials);
            Assert.Equal(amount, request.Amount);
            Assert.Equal(bill, request.IsBill);
        }

        [Theory]
        [InlineData("5 gems", "Name a kind of item to hand over, such as bottles or panties. For currency, use !pay with any amount you like.")]
        [InlineData("bottles", "How many? Name an amount, as in '3 bottles'.")]
        [InlineData("bottles SIN 12", "To hand over items by their SIN, use !pay. !payinbulk only takes an amount.")]
        [InlineData("0 bottles", ItemRequest.NothingText)]
        public void Bulk_Refusals(string typed, string error)
        {
            Assert.Equal(error, ItemRequest.ForAnAmount(typed.Split(' ')).Error);
        }

        [Fact]
        public void BareNames_StillResolve()
        {
            var names = new[] { new ProfileName { userName = "Bob Smith", displayName = "Bob Smith" } };
            var bulk = new ChateauPayinbulk();

            Assert.True(bulk.ResolvesRecipient());
            string[] typed = bulk.PrepareTerms("bob smith 3 panties".Split(' '));
            Assert.Equal("Bob Smith", RecipientResolver.Resolve(typed, bulk.ArgumentKeywords, names).ResolvedName);
            typed = new ChateauPay().PrepareTerms("bob smith bottles -12 13".Split(' '));
            Assert.Equal("Bob Smith", RecipientResolver.Resolve(typed, bulk.ArgumentKeywords, names).ResolvedName);
        }
    }
}
