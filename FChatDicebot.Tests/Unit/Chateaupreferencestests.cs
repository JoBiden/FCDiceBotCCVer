using FChatDicebot.BotCommands;
using FChatDicebot.BotCommands.Discovery;
using FChatDicebot.Database;
using FChatDicebot.Model;
using FChatDicebot.Preferences;
using FChatDicebot.Tests.Fixtures;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    /// <summary>What !preferences says back. The wording is the owner's, so it's checked word for word.</summary>
    [Collection("Database")]
    public class ChateauPreferencesTests
    {
        private const string While = ", as long as you've spoken in the channel in the last 30 minutes.";

        private static readonly BotCommandController Commands = new BotCommandController(null);
        private readonly IChateauDatabase _database;

        public ChateauPreferencesTests(TestDatabaseFixture fixture)
        {
            fixture.Reset();
            _database = fixture.Database;
            _database.RegisterUserChateau("Alice");
            _database.RegisterUserChateau("Queen Contract");
            _database.RegisterUserChateau("Bill Smith");
        }

        private static Identifier Id(string type, params string[] categories) { return new Identifier { type = type, categories = categories }; }

        private static readonly List<Identifier> Identifiers = new List<Identifier>
        {
            Id("arm", "bodypart"), Id("tail", "bodypart"), Id("wing", "bodypart"), Id("horn", "bodypart"), Id("breast", "bodypart"), Id("pussy", "bodypart"), Id("dick", "bodypart"),
            Id("saliva", "substance"), Id("sweat", "substance"), Id("milk", "substance", "vice"), Id("goo", "substance"), Id("sap", "substance"),
            new Identifier { type = "lustessence", displayText = "Lust Essence", categories = new[] { "substance" } },
            Id("bimbo", "curse"), Id("musk", "scent"),
            new Identifier { type = "succubus", categories = new[] { "monster" }, fluids = new[] { "lustessence", "saliva", "sweat" }, extraParts = new[] { "horn", "wing", "tail" } },
            new Identifier { type = "sword", categories = new[] { "monster" }, fluids = new string[0], missingParts = new[] { "arm", "breast", "pussy" } },
        };

        private string Type(string typed = "")
        {
            var context = new DiscoveryContext(Identifiers, null)
            {
                KnownNames = _database.GetProfileNames(),
                GenderOf = name => name == "Alice" ? "Female" : null
            };
            return ChateauPreferences.Execute(context, Commands, "Alice", typed.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        [Theory]
        [InlineData("yes !lap Queen Contract", "Noted! We'll !consent to !lap from Queen Contract for you" + While)]
        [InlineData("yes Queen Contract", "Noted! We'll !consent to casual and involved interactions from Queen Contract for you" + While + " Anything heavier still needs your !consent, unless you name it here.")]
        [InlineData("warn !spank", "Noted! We'll let residents know that !spank isn't usually for you, and still ask you each time.")]
        [InlineData("warn commitment", "Noted! We'll let residents know that commitment interactions aren't usually for you, and still ask you each time.")]
        [InlineData("warn !spank Queen Contract", "Noted! We'll let Queen Contract know that !spank isn't usually for you, and still ask you each time.")]
        [InlineData("no !spank", "Noted! We'll turn down !spank for you from now on.")]
        [InlineData("no !spank !kiss !lick", "Noted! We'll turn down !spank, !kiss, and !lick for you from now on.")]
        [InlineData("no Queen Contract", "Noted! We'll turn down everything from Queen Contract for you from now on.")]
        [InlineData("no bimbo", "Noted! We'll turn down !curse with bimbo for you from now on.")]
        [InlineData("no bill", "Noted! We'll turn down bills for you from now on.")]
        [InlineData("ask !spank", "Noted! We'll ask you about !spank each time.")]
        [InlineData("default !spank", "Noted! We'll ask you about !spank each time.")]
        [InlineData("ask all", "Noted! We'll ask you about every interaction from now on. Your body parts, fluids, and dares stay as they were.")]
        [InlineData("reset", "All forgotten! We'll ask you about everything, and go by your species and F-List gender.")]
        [InlineData("yes wing tail", "Noted! We'll remember your wing and tail.")]
        [InlineData("warn tail", "Noted! We'll let residents know that anything calling for your tail isn't usually for you, and still ask you each time.")]
        [InlineData("no tail", "Noted! We'll turn down anything that calls for your tail.")]
        [InlineData("no tail wing", "Noted! We'll turn down anything that calls for your tail or wing.")]
        [InlineData("no tail Queen Contract", "Noted! We'll turn down anything from Queen Contract that calls for your tail.")]
        [InlineData("yes tail Queen Contract", "Noted! We'll go by your other answers when something from Queen Contract calls for your tail.")]
        [InlineData("no Queen Contract dare", "Noted! We'll keep your name out of dares for Queen Contract.")]
        [InlineData("yes dare Queen Contract", "Noted! Your name can come up in dares for Queen Contract again.")]
        [InlineData("default tail", "Noted! We'll go by your species and F-List gender again for your tail.")]
        [InlineData("no dare", "Noted! We'll keep your name out of other residents' dares.")]
        [InlineData("ask dare", "Noted! Your name can come up in other residents' dares again.")]
        [InlineData("no tail !spank", "Noted! We'll turn down !spank for you from now on.\nWe'll turn down anything that calls for your tail.")]
        [InlineData("yes Queen Contract bill", "Noted, but be careful with this one! Queen Contract can now bill you for any amount of currency and anything in your collection, and we'll hand it over without asking" + While + " If that's not the thrill you're after, send: !preferences ask Queen Contract bill")]
        [InlineData("yes bill", "Noted, but be careful with this one! Any resident can now bill you for any amount of currency and anything in your collection, and we'll hand it over without asking" + While + " If that's not the thrill you're after, send: !preferences ask bill")]
        [InlineData("no wnig", "We have no records of 'wnig', so nothing was changed. Try !category bodypart or !category substance to see what we know, and put a ! in front of interactions, like !spank.")]
        [InlineData("no milk", "We know 'milk' as more than one thing: a fluid and a vice. Add the one you mean, for example: !preferences no milk fluid")]
        [InlineData("tail", "Give us one answer at a time: yes, no, warn, or ask, and then what it's for. For example: !preferences no tail")]
        public void Replies(string typed, string expected)
        {
            Assert.Equal(expected, Type(typed));
        }

        [Fact]
        public void BillWarning_GivesACommandThatUndoesIt()
        {
            foreach (string name in new[] { "Queen Contract", "[user]Bill Smith[/user]" })
            {
                string reply = Type("yes " + name + " bill");
                Assert.Single(_database.GetProfile("Alice").preferences);

                string command = reply.Substring(reply.IndexOf("send: !preferences ") + "send: !preferences ".Length);
                Type(command.Replace("[noparse]", "").Replace("[/noparse]", ""));
                Assert.Null(_database.GetProfile("Alice").preferences);
            }
        }

        [Fact]
        public void Unreadable_ChangesNothing()
        {
            Type("no tail");
            Type("yes wing wnig");
            Type("yes wing milk");

            Assert.Equal("tail", Assert.Single(_database.GetProfile("Alice").preferences).name);
        }

        private static string Plain(string text)
        {
            return System.Text.RegularExpressions.Regex.Replace(text, @"\[/?(b|u|sub)\]", "");
        }

        [Fact]
        public void Readout_IsTheApprovedOne()
        {
            Profile alice = _database.GetProfile("Alice");
            alice.characteristics["monster"] = "succubus";
            _database.SetProfile("Alice", alice);
            foreach (string typed in new[] { "yes !cuddle", "yes !lap Queen Contract", "warn commitment", "no tail !spank" }) Type(typed);

            Assert.Equal("Your Preferences\nOnly you can see these.\n\n"
                + "Body: breast, horn, pussy, wing, and everything a human has\n"
                + "Fluids: Lust Essence, saliva, sweat\n"
                + "Always yes: !cuddle, !lap from Queen Contract\n"
                + "Warn first: commitment\n"
                + "Always no: !spank, tail\n\n"
                + "We ask you each time for anything not specified here. Change anything with !preferences and yes, no, warn, or ask.", Plain(Type()));
        }

        [Fact]
        public void Readout_OfTheRarerAnswers()
        {
            Profile alice = _database.GetProfile("Alice");
            alice.characteristics["monster"] = "sword";
            _database.SetProfile("Alice", alice);
            foreach (string typed in new[] { "no casual", "ask !kiss", "yes Queen Contract bill", "no dare", "yes Queen Contract dare", "no bimbo", "warn [user]Bill Smith[/user]", "yes musk Queen Contract" }) Type(typed);

            string readout = Plain(Type());
            Assert.Contains("\nBody: everything a human has except arm\nFluids: None\n", readout);
            Assert.Contains("\nAlways yes: !odorize with musk from Queen Contract, bills from Queen Contract, your name in dares for Queen Contract\n", readout);
            Assert.Contains("\nWarn first: everything from Bill Smith\n", readout);
            Assert.Contains("\nAlways no: !curse with bimbo, casual, your name in dares\n", readout);
            Assert.Contains("\nStill ask: !kiss\n", readout);
        }
    }
}
