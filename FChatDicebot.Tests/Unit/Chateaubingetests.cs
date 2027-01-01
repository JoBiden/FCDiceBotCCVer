using FChatDicebot;
using FChatDicebot.BotCommands;
using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors;
using FChatDicebot.InteractionProcessors.Consequence;
using FChatDicebot.Model;
using FChatDicebot.Tests.Builders;
using FChatDicebot.Tests.Fixtures;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    [Collection("Database")]
    public class ChateauBingeTests
    {
        private static readonly string[] Ten = { "milk", "cum", "pre", "goo", "honeydew", "saliva", "sweat", "sap", "pollen", "lustessence" };

        private readonly TestDatabaseFixture _fixture;
        private readonly IChateauDatabase _database;

        public ChateauBingeTests(TestDatabaseFixture fixture)
        {
            _fixture = fixture;
            _fixture.Reset();
            _database = fixture.Database;
            foreach (string substance in Ten) Seed(substance, "substance", "vice");
            Seed("fire", "substance");
        }

        [Fact]
        public void DrinksTheNewest_AndKeepsTheEmpties()
        {
            Drinker(null, "milk", "milk", "cum");

            string said = Binge("2", 0.999);

            Assert.StartsWith("Alice uncorks [b]2 bottles[/b] and drinks them down one after another: one each of the cum and milk from Bob. ", said);
            var bottles = _database.GetProfile("Alice").Bottles();
            Assert.Equal(new[] { 2, 3 }, bottles.Where(b => b.IsEmpty).Select(b => b.serial).OrderBy(n => n));
            Assert.Empty(Vices());
        }

        [Fact]
        public void Contents_AreListedByDonor()
        {
            Drinker(null, "pre", "milk", "milk", "cum");
            new ProfileBuilder().WithUserName("Carol").WithDisplayName("Carol").BuildAndSave(_database);
            Profile alice = _database.GetProfile("Alice");
            alice.Bottles().Single(b => b.serial == 1).subjectName = "Carol";
            _database.SetProfile("Alice", alice);

            Assert.Contains(": one of the cum and two of the milk from Bob, and one of the pre from Carol. ", Binge("4", 0.999));
        }

        [Theory]
        [InlineData("", "One bottle is just a drink! Name an amount from 2 to 10, or use !drink.")]
        [InlineData("1", "One bottle is just a drink! Name an amount from 2 to 10, or use !drink.")]
        [InlineData("-3", "One bottle is just a drink! Name an amount from 2 to 10, or use !drink.")]
        [InlineData("11", "Even the Chateau has its limits. Name an amount from 2 to 10.")]
        [InlineData("SIN 3", "!binge only takes an amount. To drink a particular bottle by its SIN, use !drink.")]
        [InlineData("#3", "!binge only takes an amount. To drink a particular bottle by its SIN, use !drink.")]
        [InlineData("4", "You only have 3 full bottles to binge on. Use !collection to see what you're holding.")]
        [InlineData("2 cum", "You only have 1 full bottle of cum to binge on. Use !collection to see what you're holding.")]
        [InlineData("cum 2", "You only have 1 full bottle of cum to binge on. Use !collection to see what you're holding.")]
        [InlineData("2 pre", "We don't see any of that in your collection. Use !collection to check what you're actually holding.")]
        public void Refusals_OpenNothing(string typed, string expected)
        {
            Drinker(null, "milk", "milk", "cum");

            var result = Execute(typed, 0.0);

            Assert.Equal(expected, result.PrivateMessage);
            Assert.Null(result.ChannelMessage);
            Assert.DoesNotContain(_database.GetProfile("Alice").Bottles(), b => b.IsEmpty);
        }

        [Theory]
        [InlineData(3, 0.29, true)]
        [InlineData(3, 0.31, false)]
        [InlineData(10, 0.9999, true)]
        public void Chance_GrowsWithEachBottleOfTheSubstance(int bottles, double roll, bool forms)
        {
            Drinker(null, Enumerable.Repeat("milk", bottles).ToArray());

            string said = Binge(bottles.ToString(), roll);

            Assert.Equal(forms, said.EndsWith(" ...and somewhere along the way, Alice picked up a taste for milk that won't be put down. [sub](addiction 1/10)[/sub]"));
            Assert.Equal(forms ? 1 : 0, Vices().Count);
        }

        [Fact]
        public void OneLevelAtMost_ForEachSubstance()
        {
            Drinker(new Dictionary<string, int> { ["milk"] = 2 }, "milk", "milk", "milk");

            Assert.EndsWith("...and Alice finds themself wanting more milk already. [sub](addiction 3/10)[/sub]", Binge("3", 0.0));
        }

        [Fact]
        public void ASubstanceThatIsNotAVice_FormsNothing()
        {
            Drinker(null, "fire", "fire");

            Assert.DoesNotContain("taste", Binge("2", 0.0));
            Assert.Empty(Vices());
        }

        [Fact]
        public void Corruption_SharesTheDailyLimit_AndIsSaidOnce()
        {
            Drinker(null, "milk", "milk", "milk", "milk", "milk");
            Profile alice = _database.GetProfile("Alice");
            foreach (var bottle in alice.Bottles()) bottle.corruptionTag = bottle.serial == 5 ? ChateauCurrency.PurifiedTag : ChateauCurrency.CorruptTag;
            _database.SetProfile("Alice", alice);

            Assert.Contains(" How delightfully dark and rich~ So light and invigorating! Alice gains 2 corruption and 1 purity. The rest had no effect though... maybe tomorrow they'll be able to metabolize a bit more.",
                Binge("5", 0.999));
        }

        [Fact]
        public void TenAtOnce_FormsThemAll_InOneLine()
        {
            Drinker(null, Ten);

            string said = Binge("10", 0.0);

            Save("formed", said);
            Assert.Equal(10, Vices().Count);
            Assert.Single(Regex.Matches(said, "won't be put down"));
            Assert.Contains("[sub](addiction 1/10 each)[/sub]", said);
        }

        [Fact]
        public void TenAtOnce_DeepensThemAll_InOneLine()
        {
            Drinker(Ten.ToDictionary(t => t, t => 4), Ten);

            string said = Binge("10", 0.0);

            Save("deepened", said);
            Assert.All(Vices(), v => Assert.Equal(5, v.AddictionLevel));
            Assert.Single(Regex.Matches(said, "been craving"));
            Assert.Single(Regex.Matches(said, "wanting more"));
        }

        [Fact]
        public void FiveAndFive_DeepensAndForms()
        {
            Drinker(Ten.Take(5).ToDictionary(t => t, t => 9), Ten);

            string said = Binge("10", 0.0);

            Save("mixed", said);
            Assert.Contains("Somewhere along the way, Alice also picked up a taste for ", said);
            Assert.Equal(10, Vices().Count);
        }

        private static void Save(string name, string said)
        {
            string folder = Environment.GetEnvironmentVariable("BINGE_SAMPLES");
            if (!string.IsNullOrEmpty(folder)) System.IO.File.WriteAllText(System.IO.Path.Combine(folder, name + ".txt"), said);
        }

        private List<ViceInstance> Vices() => ViceInstance.LoadAll(_database.GetProfile("Alice"));

        private string Binge(string typed, double roll) => Execute(typed, roll).ChannelMessage;

        private ChateauBinge.BingeResult Execute(string typed, double roll)
        {
            string[] terms = typed.Split(' ');
            return ChateauBinge.Execute(_database, "Alice", terms, terms.FirstOrDefault(t => Ten.Contains(t)), new FixedRandom(roll));
        }

        private void Seed(string type, params string[] categories) =>
            _fixture.SeedIdentifier(new Identifier { type = type, description = type, categories = categories });

        private void Drinker(Dictionary<string, int> vices, params string[] substances)
        {
            new ProfileBuilder().WithUserName("Bob").WithDisplayName("Bob").BuildAndSave(_database);
            Profile alice = new ProfileBuilder().WithUserName("Alice").WithDisplayName("Alice").BuildAndSave(_database);
            alice.collectibles = substances.Select((s, i) => (Collectible)new MilkBottle
            {
                serial = i + 1, substance = s, subjectName = "Bob", quantity = 1, acquiredAt = new DateTime(2026, 1, 1).AddHours(i),
            }).ToList();
            if (vices != null)
            {
                ViceInstance.SaveAll(alice, vices.Select(v => new ViceInstance { Vice = v.Key, AddictionLevel = v.Value, DosedBy = "Bob" }).ToList());
            }
            _database.SetProfile("Alice", alice);
        }

        private class FixedRandom : Random
        {
            private readonly double _sample;
            public FixedRandom(double sample) { _sample = sample; }
            protected override double Sample() => _sample;
            public override double NextDouble() => _sample;
            public override int Next(int maxValue) => 0;
        }
    }
}
