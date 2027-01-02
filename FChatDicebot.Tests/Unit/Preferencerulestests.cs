using FChatDicebot.Model;
using FChatDicebot.Preferences;
using FChatDicebot.Tests.Fixtures;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    /// <summary>Which answer wins, going by the steps in the Resident-Preferences spec.</summary>
    [Collection("Database")]
    public class PreferenceRulesTests
    {
        // Only so that the interaction registry is built against the test database.
        public PreferenceRulesTests(TestDatabaseFixture fixture) { }

        /// <summary>Reads "no Queen:interaction:spank, yes :tier:casual" into answers.</summary>
        private static List<ResidentPreference> Answers(string text)
        {
            return text.Split(new[] { ", " }, System.StringSplitOptions.RemoveEmptyEntries).Select(entry =>
            {
                string[] halves = entry.Split(' ');
                string[] target = halves[1].Split(':');
                return new ResidentPreference
                {
                    answer = halves[0],
                    person = target[0] == "" ? null : target[0],
                    kind = target[1],
                    name = target.Length < 3 ? null : target[2],
                };
            }).ToList();
        }

        private static string Decide(string answers, string type, string identifier = null)
        {
            return PreferenceRules.Decide(Answers(answers), ConsentAsk.Of("Queen", type, identifier));
        }

        [Theory]
        // Nothing set
        [InlineData("", "spank", null, "ask")]
        [InlineData("no :interaction:kiss", "spank", null, "ask")]
        [InlineData("no Someone:person", "spank", null, "ask")]
        // Step 1: this person and the exact thing
        [InlineData("yes Queen:curse:bimbo, no Queen:interaction:curse, no :curse:bimbo", "curse", "bimbo", "yes")]
        [InlineData("no Queen:curse:bimbo, yes Queen:interaction:curse", "curse", "bimbo", "no")]
        [InlineData("no Queen:part:tail, yes Queen:interaction:mark", "mark", "tail", "no")]
        // Step 2: this person and the interaction, or else the tier
        [InlineData("yes Queen:interaction:spank, no :interaction:spank", "spank", null, "yes")]
        [InlineData("yes Queen:tier:casual, no :interaction:spank", "spank", null, "yes")]
        [InlineData("no Queen:interaction:spank, yes Queen:tier:casual", "spank", null, "no")]
        [InlineData("yes Queen:interaction:monsterize", "monsterize", "dragon", "yes")]
        [InlineData("yes Queen:tier:consequence", "monsterize", "dragon", "yes")]
        // ...which a no to the exact thing still counts against
        [InlineData("yes Queen:interaction:curse, no :curse:bimbo", "curse", "bimbo", "no")]
        [InlineData("yes Queen:interaction:curse, warn :curse:bimbo", "curse", "bimbo", "warn")]
        [InlineData("yes Queen:interaction:curse, no :curse:bimbo", "curse", "mooing", "yes")]
        [InlineData("yes Queen:interaction:mark, no :part:tail", "mark", "tail", "no")]
        // Step 3: the more cautious of the person and the act
        [InlineData("yes Queen:person, no :interaction:spank", "spank", null, "no")]
        [InlineData("no Queen:person, yes :interaction:spank", "spank", null, "no")]
        [InlineData("warn Queen:person, yes :tier:casual", "spank", null, "warn")]
        [InlineData("yes :tier:casual, ask Queen:person", "spank", null, "ask")]
        [InlineData("yes :tier:casual, no :interaction:spank", "spank", null, "no")]
        [InlineData("no :tier:casual, yes :interaction:spank", "spank", null, "yes")]
        [InlineData("warn :tier:commitment, ask :interaction:mark", "mark", "tail", "ask")]
        // The exact thing beats its interaction
        [InlineData("no :interaction:dose, yes :vice:milk", "dose", "milk", "yes")]
        [InlineData("no :interaction:dose, yes :vice:milk", "dose", "cum", "no")]
        // A yes to a person stops at involved
        [InlineData("yes Queen:person", "spank", null, "yes")]
        [InlineData("yes Queen:person", "milk", "milk", "yes")]
        [InlineData("yes Queen:person", "mark", "tail", "ask")]
        [InlineData("yes Queen:person", "monsterize", "dragon", "ask")]
        [InlineData("no Queen:person", "monsterize", "dragon", "no")]
        // A yes to a part or fluid is never consent, and a warning about one never softens a no
        [InlineData("yes :part:tail", "mark", "tail", "ask")]
        [InlineData("yes Queen:part:tail", "mark", "tail", "ask")]
        [InlineData("no :interaction:mark, yes :part:tail", "mark", "tail", "no")]
        [InlineData("no :interaction:mark, warn :part:tail", "mark", "tail", "no")]
        [InlineData("no :part:tail, yes Queen:part:tail", "mark", "tail", "ask")]
        [InlineData("no :part:tail, yes Queen:part:tail, yes Queen:interaction:mark", "mark", "tail", "yes")]
        // Only what is the resident's own counts
        [InlineData("no :fluid:milk", "milk", "milk", "no")]
        [InlineData("no :fluid:milk", "drinkfrom", "milk", "no")]
        [InlineData("no :fluid:milk", "letdrink", "milk", "ask")]
        [InlineData("no :fluid:milk", "feed", "milk", "ask")]
        [InlineData("no :part:mouth", "consume", "mouth", "ask")]
        [InlineData("no :part:wing", "break", "wing", "no")]
        // Each typed command is its own, whatever processor backs it
        [InlineData("no :interaction:bra", "givebra", "givebra|0", "ask")]
        [InlineData("no :interaction:sit", "lap", null, "ask")]
        public void TheRightAnswerWins(string answers, string type, string identifier, string expected)
        {
            Assert.Equal(expected, Decide(answers, type, identifier));
        }

        [Theory]
        [InlineData("yes Queen:person", "ask")]
        [InlineData("yes Queen:tier:involved", "ask")]
        [InlineData("yes Queen:interaction:pay", "ask")]
        [InlineData("yes :interaction:pay, yes :tier:involved", "ask")]
        [InlineData("yes :bill", "yes")]
        [InlineData("yes Queen:bill", "yes")]
        [InlineData("yes Someone:bill", "ask")]
        [InlineData("yes Queen:bill, no Queen:person", "yes")]
        [InlineData("yes :bill, no Queen:person", "no")]
        [InlineData("no Queen:person", "no")]
        [InlineData("warn :interaction:pay", "warn")]
        [InlineData("no :interaction:pay, yes Queen:person", "no")]
        public void Bills_AreOnlyCoveredByName(string answers, string expected)
        {
            Assert.Equal(expected, Decide(answers, "paymentReceive", "gold"));
        }

        [Fact]
        public void AGift_IsNotABill()
        {
            Assert.Equal("yes", Decide("yes Queen:interaction:pay, no :bill", "paymentGive", "gold"));
            Assert.Equal("yes", Decide("yes Queen:person", "paymentGive", "gold"));
        }

        private static string Saved(Profile profile)
        {
            return string.Join(", ", (profile.preferences ?? new List<ResidentPreference>())
                .Select(p => p.answer + " " + p.person + ":" + p.kind + (p.name == null ? "" : ":" + p.name)));
        }

        [Theory]
        [InlineData("no :interaction:spank", null, "interaction", "spank", "ask", "")]
        [InlineData("no :tier:casual", null, "interaction", "spank", "ask", "no :tier:casual, ask :interaction:spank")]
        [InlineData("no :interaction:spank", "Queen", "interaction", "spank", "ask", "no :interaction:spank, ask Queen:interaction:spank")]
        [InlineData("yes :tier:casual", "Queen", "person", null, "ask", "yes :tier:casual, ask Queen:person")]
        [InlineData("no :interaction:spank", "Queen", "person", null, "ask", "no :interaction:spank")]
        [InlineData("no Someone:person", "Queen", "interaction", "spank", "ask", "no Someone:person")]
        [InlineData("no :part:tail", "Queen", "part", "tail", "ask", "no :part:tail, ask Queen:part:tail")]
        [InlineData("no :part:tail", null, "part", "tail", "ask", "")]
        [InlineData("yes :interaction:pay", null, "bill", null, "ask", "yes :interaction:pay")]
        [InlineData("no :dare", null, "dare", null, "ask", "")]
        [InlineData("no :interaction:spank", null, "interaction", "spank", "yes", "yes :interaction:spank")]
        public void Ask_IsOnlyWrittenDownWhereSomethingBroaderWouldAnswer(string before, string person, string kind, string name, string answer, string after)
        {
            var profile = new Profile { preferences = Answers(before) };

            PreferenceRules.Set(profile, person, kind, name, answer);

            Assert.Equal(after, Saved(profile));
        }

        [Fact]
        public void AskAll_KeepsBodyPartsFluidsAndDares()
        {
            var profile = new Profile { preferences = Answers("no :interaction:spank, yes Queen:person, yes :bill, no :vice:milk, no :part:tail, yes :fluid:milk, no :dare") };

            PreferenceRules.AskAll(profile);

            Assert.Equal("no :part:tail, yes :fluid:milk, no :dare", Saved(profile));
        }

        [Fact]
        public void Answers_FollowSomeoneToANewLoginName()
        {
            var profile = new Profile { preferences = Answers("no Queen:person, no Bob:person, no :interaction:spank") };

            Assert.True(PreferenceRules.Repoint(profile, "Queen", "Empress"));
            Assert.Equal("no Empress:person, no Bob:person, no :interaction:spank", Saved(profile));
            Assert.False(PreferenceRules.Repoint(profile, "Queen", "Empress"));
        }
    }
}
