using FChatDicebot.Model;
using FChatDicebot.Preferences;
using FChatDicebot.Tests.Fixtures;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    /// <summary>What a !preferences message is read as, in whatever order it was typed.</summary>
    [Collection("Database")]
    public class PreferenceReaderTests
    {
        public PreferenceReaderTests(TestDatabaseFixture fixture) { }

        private static readonly BotCommandController Commands = new BotCommandController(null);

        private static readonly Identifier[] Identifiers =
        {
            Id("tail", "bodypart"), Id("wing", "bodypart", "break"), Id("lowerback", "bodypart"),
            Id("milk", "substance", "vice"), Id("goo", "substance"), Id("lustessence", "substance"), Id("musk", "scent", "vice"),
            Id("bimbo", "curse"), Id("tentacles", "parasite"), Id("dragon", "monster"),
        };

        private static readonly ProfileName[] Names =
        {
            Name("Queen Contract"), Name("Alice Tail"), Name("No Tail"), Name("Bob"), Name("Bobby"), Name("Old Name", "[s]Old Name[/s] Shiny Star"),
        };

        private static Identifier Id(string type, params string[] categories) { return new Identifier { type = type, categories = categories }; }
        private static ProfileName Name(string userName, string displayName = null) { return new ProfileName { userName = userName, displayName = displayName ?? userName }; }

        private static PreferenceRequest Read(string typed)
        {
            return new PreferenceReader(Identifiers, Names, name =>
            {
                var command = Commands.FindCommandByName(name);
                return command != null && ConsentAsk.IsInteraction(command.Name) ? command.Name : null;
            }).Read(typed.Split(' '));
        }

        private static string Summary(PreferenceRequest r)
        {
            return r.Error ?? r.Answer + " " + r.Person + " [" + string.Join(" ", r.Targets.Select(t => t.Kind + (t.Name == null ? "" : ":" + t.Name)).OrderBy(t => t, StringComparer.Ordinal)) + "]";
        }

        [Theory]
        [InlineData("yes wing tail", "yes  [part:tail part:wing]")]
        [InlineData("no tail !spank", "no  [interaction:spank part:tail]")]
        [InlineData("default tail goo", "ask  [fluid:goo part:tail]")]
        [InlineData("warn commitment", "warn  [tier:commitment]")]
        [InlineData("no Queen Contract", "no Queen Contract [person]")]
        [InlineData("yes queen contract bill", "yes Queen Contract [bill]")]
        [InlineData("no dare", "no  [dare]")]
        [InlineData("NO Wing, TAIL", "no  [part:tail part:wing]")]
        [InlineData("no lower back", "no  [part:lowerback]")]
        [InlineData("yes Lust Essence", "yes  [fluid:lustessence]")]
        [InlineData("yes !lap from Queen Contract", "yes Queen Contract [interaction:lap]")]
        // Gifts and bills are filed under !pay
        [InlineData("no !pay", "no  [interaction:pay]")]
        // Milk the command, and milk the two things
        [InlineData("no !milk", "no  [interaction:milk]")]
        [InlineData("no milk fluid", "no  [fluid:milk]")]
        [InlineData("vice no milk", "no  [vice:milk]")]
        [InlineData("no milk", "We know 'milk' as more than one thing: a fluid and a vice. Add the one you mean, for example: !preferences no milk fluid")]
        // Naming the command says which kind, and narrows the answer to that one
        [InlineData("yes !dose milk", "yes  [vice:milk]")]
        [InlineData("yes !curse with bimbo", "yes  [curse:bimbo]")]
        [InlineData("no !curse", "no  [interaction:curse]")]
        [InlineData("no !mark tail", "no  [interaction:mark part:tail]")]
        // Names with our own words in them
        [InlineData("no Alice Tail", "no Alice Tail [person]")]
        [InlineData("no Alice Tail tail", "no Alice Tail [part:tail]")]
        [InlineData("no tail", "no  [part:tail]")]
        [InlineData("no [user]No Tail[/user]", "no No Tail [person]")]
        [InlineData("no Queen", "no Queen Contract [person]")]
        [InlineData("no shiny star !kiss", "no Old Name [interaction:kiss]")]
        [InlineData("no bob", "no Bob [person]")]
        public void Reads(string typed, string expected)
        {
            Assert.Contains(expected, Summary(Read(typed)));
        }

        [Fact]
        public void OrderNeverMatters()
        {
            string[] pieces = { "yes", "Queen Contract", "!lap", "commitment" };
            var orders = from a in pieces from b in pieces from c in pieces from d in pieces
                         where new[] { a, b, c, d }.Distinct().Count() == 4 select string.Join(" ", a, b, c, d);

            Assert.All(orders, typed => Assert.Equal("yes Queen Contract [interaction:lap tier:commitment]", Summary(Read(typed))));
        }

        [Theory]
        [InlineData("no wnig tail", "'wnig'")]
        [InlineData("no wnig !spnak", "'wnig' or '!spnak'")]
        [InlineData("no dragon", "'dragon'")]
        [InlineData("no curse", "'curse'")]
        public void UnknownWords_ChangeNothing(string typed, string named)
        {
            PreferenceRequest request = Read(typed);

            Assert.StartsWith("We have no records of " + named + ", so nothing was changed.", request.Error);
        }

        [Theory]
        [InlineData("tail")]
        [InlineData("no")]
        [InlineData("yes no tail")]
        [InlineData("ask default yes tail")]
        [InlineData("no all")]
        [InlineData("ask all tail")]
        [InlineData("ask all Queen Contract")]
        [InlineData("reset tail")]
        public void OneAnswerAtATime(string typed)
        {
            Assert.Equal(PreferenceText.OneAnswer, Read(typed).Error);
        }

        [Fact]
        public void OnePersonAtATime()
        {
            Assert.Equal(PreferenceText.OnePerson, Read("yes [user]Bob[/user] [user]Bobby[/user]").Error);
            Assert.Contains("could not be found", Read("yes [user]Nobody[/user]").Error);
            Assert.Equal(PreferenceText.DaresAreForEveryone, Read("no Queen Contract dare").Error);
        }

        [Fact]
        public void AmbiguousName_ChangesNothing()
        {
            Assert.StartsWith("We know more than one resident by that name!", new PreferenceReader(Identifiers,
                new[] { Name("Roberta"), Name("Robert") }, n => null).Read(new[] { "no", "rob" }).Error);
        }

        [Theory]
        [InlineData("ask all")]
        [InlineData("default all")]
        [InlineData("all ask")]
        public void AskAll(string typed)
        {
            PreferenceRequest request = Read(typed);
            Assert.Null(request.Error);
            Assert.True(request.AskAll);
        }

        [Fact]
        public void Reset()
        {
            PreferenceRequest request = Read("reset");
            Assert.Null(request.Error);
            Assert.True(request.Reset);
        }

        /// <summary>
        /// An identifier sharing a name with one of our own words could never be set. The snapshot
        /// is the one in the repository, so this catches a clash when that is refreshed.
        /// </summary>
        [Fact]
        public void NoIdentifierSharesANameWithAKeyword()
        {
            string directory = Path.GetDirectoryName(typeof(PreferenceReaderTests).Assembly.Location);
            while (!File.Exists(Path.Combine(directory, "FChatDicebot", "Database", "IdentifiersSnapshot.json")))
                directory = Path.GetDirectoryName(directory);
            BsonArray snapshot = BsonSerializer.Deserialize<BsonArray>(File.ReadAllText(Path.Combine(directory, "FChatDicebot", "Database", "IdentifiersSnapshot.json")));
            var kinds = new[] { "bodypart", "break", "substance", "scent", "vice", "curse", "parasite" };

            IEnumerable<string> settable = snapshot.Where(i => i["categories"].IsBsonArray && i["categories"].AsBsonArray.Select(c => c.AsString).Intersect(kinds).Any())
                .Select(i => i["type"].AsString.ToLowerInvariant());

            Assert.NotEmpty(settable);
            Assert.Empty(settable.Intersect(PreferenceReader.Keywords));
        }
    }
}
