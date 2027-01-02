using FChatDicebot.BotCommands;
using FChatDicebot.BotCommands.Support;
using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors;
using FChatDicebot.Model;
using FChatDicebot.Preferences;
using FChatDicebot.Tests.Fixtures;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    /// <summary>
    /// Real commands typed at residents with answers on file, checked by what the bot sends and saves.
    /// </summary>
    [Collection("Database")]
    public class ConsentRequestTests
    {
        private const string Room = "ADH-room";
        private const string Declined = "Looks like Alice isn't in the mood. Remember, it's not true consent if you can't say 'no'!";
        private const string Small = "[sub]Alice has a standing yes for this.[/sub]";

        private readonly IChateauDatabase _database;
        private readonly SpyBot _bot = new SpyBot();
        private readonly BotCommandController _controller;

        public ConsentRequestTests(TestDatabaseFixture fixture)
        {
            fixture.Reset();
            _database = fixture.Database;
            _controller = new BotCommandController(_bot);
            foreach (string name in new[] { "Queen", "Alice", "Bob", "Cleo" })
                _database.RegisterUserChateau(name);
            foreach (var identifier in new[]
            {
                new Identifier { type = "tail", categories = new[] { "bodypart" } },
                new Identifier { type = "goo", categories = new[] { "substance" } },
                new Identifier { type = "milk", categories = new[] { "substance", "vice" } },
                new Identifier { type = "gold", categories = new[] { "currency" } },
                new Identifier { type = "dragon", categories = new[] { "monster" }, extraParts = new[] { "tail" } },
            }) fixture.SeedIdentifier(identifier);
        }

        private void Type(string character, string command, string terms = "")
        {
            string[] raw = terms.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            _controller.FindCommandByName(command).Run(_bot, _controller, raw, Utils.LowercaseStrings(raw),
                new MessageAddress { character = character, channel = Room }, new UserGeneratedCommand { commandName = command, characterName = character, channel = Room, rawTerms = raw });
        }

        /// <summary>
        /// Writes down what it would send. The real one saves channel settings to disk as it sends,
        /// which on the machine that runs the bot would be the live file.
        /// </summary>
        [Fact]
        public void Namechange_SavesTheProfileUnderTheNewName()
        {
            Profile alice = _database.GetProfile("Alice");
            alice.preferences = new List<ResidentPreference> { new ResidentPreference { kind = "dare", answer = "no" } };
            alice.characteristics["employer"] = "Alice";
            _database.SetProfile("Alice", alice);
            _database.AddInteraction(new Interaction { initiator = "Alice", recipient = "Alice", type = "employ" });

            Type("Queen", "namechange", "[user]Alice[/user] \"Alice Smith\"");

            Assert.Null(_database.GetProfile("Alice"));
            Profile renamed = _database.GetProfile("Alice Smith");
            Assert.Equal("Alice Smith", renamed.displayName);
            Assert.Equal("no", Assert.Single(renamed.preferences).answer);
            Assert.Equal("Alice Smith", renamed.characteristics["employer"]);
            Interaction job = Assert.Single(_database.GetInteractionsByInitiator("Alice Smith"));
            Assert.Equal("Alice Smith", job.recipient);
        }

        [Fact]
        public void Namechange_KeepsANameGivenWithRename()
        {
            Profile alice = _database.GetProfile("Alice");
            alice.displayName = "Princess";
            _database.SetProfile("Alice", alice);

            Type("Queen", "namechange", "[user]Alice[/user] \"Alice Smith\"");

            Assert.Equal("Princess", _database.GetProfile("Alice Smith").displayName);
        }

        [Theory]
        [InlineData("[user]Alice[/user] \"Bob\"", "Bob is already registered, so nothing was changed.")]
        [InlineData("[user]Alice[/user]", "Put the new username in quotes")]
        public void Namechange_RefusesAMissingOrTakenName(string typed, string expected)
        {
            Type("Queen", "namechange", typed);

            Assert.Contains(expected, Assert.Single(Sent()));
            Assert.NotNull(_database.GetProfile("Alice"));
        }

        private class SpyBot : BotMain
        {
            public readonly List<string> Messages = new List<string>();
            public override void SendMessageInChannel(string message, MessageAddress address) { Messages.Add(message); }
            public override void SendPrivateMessage(string message, MessageAddress address) { Messages.Add("to " + address.character + ": " + message); }
        }

        /// <summary>Every message sent since the last look: channel text as is, private ones after "to Name: ".</summary>
        private List<string> Sent()
        {
            List<string> sent = _bot.Messages.ToList();
            _bot.Messages.Clear();
            return sent;
        }

        /// <summary>What !consent does with the one request waiting. Typing it would look for game wagers first.</summary>
        private void Consent(string character)
        {
            PendingCommand seat = Assert.Single(_database.GetPendingCommands(character));
            if (seat.IsGroupSeat)
            {
                GroupInteractionResolver.MarkSeatConsented(_database, seat);
                _bot.SendMessageInChannel(GroupResolutionSupport.ResolveAndFormat(_bot, _database, seat.groupId), Room);
            }
            else
            {
                _bot.SendMessageInChannel(ChateauConsent.ProcessOneToOneSeat(_bot, seat), Room);
            }
        }

        private void Answers(string character, string terms)
        {
            Type(character, "preferences", terms);
            Assert.All(Sent(), reply => Assert.StartsWith("to " + character + ": Noted", reply));
        }

        private void Spoke(string character, double minutesAgo = 0)
        {
            _bot.RecentSpeakers.Record(Room, character, DateTime.UtcNow.AddMinutes(-minutesAgo));
        }

        private int Count(string character, string label)
        {
            int count;
            return _database.GetProfile(character).counts.TryGetValue(label, out count) ? count : 0;
        }

        [Fact]
        public void NoAnswer_AsksAsUsual()
        {
            Spoke("Alice");
            Type("Queen", "spank", "[user]Alice[/user]");

            Assert.Contains("!consent", Assert.Single(Sent()));
            Assert.Single(_database.GetPendingCommands("Alice"));
        }

        [Fact]
        public void Yes_HappensStraightAway_WithASmallNote()
        {
            Spoke("Alice");
            Answers("Alice", "yes !spank");

            Type("Queen", "spank", "[user]Alice[/user]");

            string result = Assert.Single(Sent());
            Assert.EndsWith("\n" + Small, result);
            Assert.DoesNotContain("!consent", result);
            Assert.Empty(_database.GetPendingCommands("Alice"));
            Assert.Equal(1, _database.GetProfile("Alice").counts.Values.Max());
        }

        [Theory]
        [InlineData(29.9, true)]
        [InlineData(30.1, false)]
        public void Yes_NeedsThemToHaveSpokenInTheLast30Minutes(double minutesAgo, bool settled)
        {
            Answers("Alice", "yes !spank");
            Spoke("Alice", minutesAgo);

            Type("Queen", "spank", "[user]Alice[/user]");

            Assert.Equal(settled, Assert.Single(Sent()).EndsWith(Small));
            Assert.Equal(settled ? 0 : 1, _database.GetPendingCommands("Alice").Count);
        }

        [Fact]
        public void Yes_ElsewhereDoesNotCount()
        {
            Answers("Alice", "yes !spank");
            _bot.RecentSpeakers.Record("ADH-other", "Alice", DateTime.UtcNow);

            Type("Queen", "spank", "[user]Alice[/user]");

            Assert.Single(_database.GetPendingCommands("Alice"));
        }

        [Fact]
        public void No_DeclinesWithTheUsualLine_AroundOrNot()
        {
            Answers("Alice", "no Queen");

            Type("Queen", "spank", "[user]Alice[/user]");

            Assert.Equal(new[] { Declined }, Sent());
            Assert.Empty(_database.GetPendingCommands("Alice"));

            Type("Bob", "spank", "[user]Alice[/user]");
            Assert.Single(_database.GetPendingCommands("Alice"));
        }

        [Fact]
        public void No_ToAPart_DeclinesCommandsOnIt()
        {
            Answers("Alice", "no tail");

            Type("Queen", "golden", "[user]Alice[/user] tail");

            Assert.Equal(new[] { Declined }, Sent());
        }

        [Fact]
        public void Warn_TellsTheInitiator_AndStillAsks()
        {
            Spoke("Alice");
            Answers("Alice", "warn casual");

            Type("Queen", "spank", "[user]Alice[/user]");

            List<string> sent = Sent();
            Assert.Equal("to Queen: Just so you know, Alice doesn't usually go for this. We've asked them anyway, but you can take it back with !oops.", sent[0]);
            Assert.Contains("!consent", sent[1]);
            Assert.Single(_database.GetPendingCommands("Alice"));
        }

        [Fact]
        public void Group_EachAnswerAppliesToItsOwnSeat()
        {
            foreach (string name in new[] { "Alice", "Bob", "Cleo" }) Spoke(name);
            Answers("Alice", "yes !cuddle");
            Answers("Bob", "no !cuddle");

            Type("Queen", "cuddle", "[user]Alice[/user] [user]Bob[/user] [user]Cleo[/user]");

            List<string> sent = Sent();
            Assert.Equal(Declined.Replace("Alice", "Bob"), sent[0]);
            Assert.EndsWith("\n" + Small, sent[1]);
            Assert.DoesNotContain("Bob", sent[1]);
            List<PendingCommand> seats = _database.GetPendingCommandsByGroupId(_database.GetPendingCommands("Cleo")[0].groupId);
            Assert.Equal(new[] { "Alice True", "Cleo False" }, seats.Select(s => s.awaitingConsentFrom + " " + s.HasConsented).OrderBy(s => s));

            Consent("Cleo");
            Assert.Contains("Alice", string.Join("\n", Sent()));
            Assert.Empty(_database.GetPendingCommands("Cleo"));
        }

        [Fact]
        public void Group_WhereEveryoneHasAStandingYes_HappensStraightAway()
        {
            foreach (string name in new[] { "Alice", "Bob" }) { Spoke(name); Answers(name, "yes Queen !cuddle"); }

            Type("Queen", "cuddle", "[user]Alice[/user] [user]Bob[/user]");

            string result = Assert.Single(Sent());
            Assert.EndsWith("[sub]Alice has a standing yes for this. Bob has a standing yes for this.[/sub]", result);
            Assert.DoesNotContain("!consent", result);
            Assert.Empty(_database.GetPendingCommands("Alice"));
        }

        [Fact]
        public void Group_WhereNobodyWantsIt_AsksNobody()
        {
            Answers("Alice", "no !cuddle");
            Answers("Bob", "no Queen");

            Type("Queen", "cuddle", "[user]Alice[/user] [user]Bob[/user]");

            Assert.Equal(new[] { Declined + "\n" + Declined.Replace("Alice", "Bob") }, Sent());
        }

        [Fact]
        public void Bills_NeedAYesOfTheirOwn()
        {
            _database.ChangeCurrency("Alice", "gold", 100);
            Spoke("Alice");
            Answers("Alice", "yes Queen involved !pay");

            Type("Queen", "pay", "[user]Alice[/user] -10 gold");
            Assert.Contains("!consent", Assert.Single(Sent()));
            Assert.Equal(100, _database.GetProfile("Alice").currencies["gold"]);
            _database.DeletePendingCommand(_database.GetPendingCommands("Alice")[0].Id);

            Answers("Alice", "yes Queen bill");
            Type("Queen", "pay", "[user]Alice[/user] -10 gold");
            Assert.EndsWith(Small, Assert.Single(Sent()));
            Assert.Equal(90, _database.GetProfile("Alice").currencies["gold"]);
        }

        [Fact]
        public void Yes_ThatCannotGoAhead_IsAskedAsUsual()
        {
            Spoke("Alice");
            Answers("Alice", "yes Queen !monsterize");
            var pending = new PendingCommand
            {
                awaitingConsentFrom = "Alice",
                pendingInteraction = new Interaction { initiator = "Queen", recipient = "Alice", type = "monsterize", identifier = "dragon" },
            };
            Assert.Equal(PreferenceAnswer.Yes, ConsentRequests.Judge(pending, new[] { "Alice" }).Answer);

            Profile alice = _database.GetProfile("Alice");
            alice.timers["monsterize"] = new CoolDown { timerEnd = DateTime.UtcNow.AddDays(1) };
            _database.SetProfile("Alice", alice);

            Assert.Equal(PreferenceAnswer.Ask, ConsentRequests.Judge(pending, new[] { "Alice" }).Answer);
        }

        [Fact]
        public void Monsterize_SaysWhichAnswersNoLongerMatch()
        {
            Answers("Alice", "no tail");
            Answers("Alice", "yes goo milk fluid");
            Type("Queen", "monsterize", "[user]Alice[/user] dragon");
            Sent();

            Consent("Alice");

            Assert.Equal("to Alice: Enjoy your new body! A few of your preferences don't match your new species, dragon:\n"
                + "You said no to tail, but this species has it.\n"
                + "You said yes to goo, but this species doesn't make it.\n"
                + "You said yes to milk, but this species doesn't make it.\n"
                + "Keep them if they still suit you. To go by your new species instead, send: !preferences default tail goo milk fluid",
                Sent().First(m => m.StartsWith("to Alice")));

            Type("Alice", "preferences", "default tail goo milk fluid");
            Assert.Null(_database.GetProfile("Alice").preferences);
        }

        [Fact]
        public void Monsterize_SaysNothingWhenNothingDisagrees()
        {
            Answers("Alice", "yes tail");
            Answers("Alice", "no !spank");
            Type("Queen", "monsterize", "[user]Alice[/user] dragon");
            Sent();

            Consent("Alice");

            Assert.DoesNotContain(Sent(), m => m.StartsWith("to Alice"));
        }
    }
}
