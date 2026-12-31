using FChatDicebot;
using FChatDicebot.BotCommands;
using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;
using FChatDicebot.Tests.Builders;
using FChatDicebot.Tests.Fixtures;
using MongoDB.Bson;
using System;
using System.Collections.Generic;
using Xunit;

namespace FChatDicebot.Tests.Unit.InteractionProcessors
{
    /// <summary>
    /// What autographs add to the shared <see cref="KeepsakeProcessor"/> flow, which
    /// <see cref="ClothingProcessorTests"/> covers: the line, <c>!sign</c> and the daily limit.
    /// </summary>
    [Collection("Database")]
    public class AutographProcessorTests : IDisposable
    {
        private const string Line = "Stay wicked, darling";

        private readonly TestDatabaseFixture _fixture;
        private readonly IChateauDatabase _database;
        private readonly AutographProcessor _processor;

        public AutographProcessorTests(TestDatabaseFixture fixture)
        {
            _fixture = fixture;
            _fixture.Reset();
            _database = _fixture.Database;
            _processor = new AutographProcessor(_database);
            foreach (string name in new[] { "Alice", "Bob", "Carol" })
            {
                new ProfileBuilder().WithUserName(name).WithDisplayName(name).BuildAndSave(_database);
            }
        }

        public void Dispose()
        {
            _fixture.Reset();
        }

        private PendingCommand Pending(string initiator, string recipient, string verb, string line = null)
        {
            var pending = new PendingCommand
            {
                Id = ObjectId.GenerateNewId(),
                awaitingConsentFrom = recipient,
                startTime = DateTime.UtcNow,
                pendingInteraction = new Interaction
                {
                    initiator = initiator,
                    recipient = recipient,
                    type = verb,
                    identifier = KeepsakeProcessor.ComposeIdentifier(verb, 0, line),
                    investmentLevel = "involved",
                }
            };
            _database.AddPendingCommand(pending);
            return pending;
        }

        private Autograph OnlyAutograph(string holder)
        {
            return Assert.IsType<Autograph>(Assert.Single(_database.GetProfile(holder).collectibles));
        }

        private string Refusal(string initiator, string recipient, string verb)
        {
            return _processor.ValidateInteraction(initiator, recipient, null, verb).ErrorMessage;
        }

        [Fact]
        public void BothVerbs_ResolveToThisProcessor()
        {
            Assert.IsType<AutographProcessor>(InteractionProcessorRegistry.GetProcessor("autograph"));
            Assert.IsType<AutographProcessor>(InteractionProcessorRegistry.GetProcessor("giveautograph"));
        }

        [Fact]
        public void Consenting_GivesJustASignature()
        {
            string message = ChateauConsent.ResolveOneToOneSeat(Pending("Alice", "Bob", "autograph")).ChannelMessage;

            Autograph autograph = OnlyAutograph("Alice");
            Assert.Equal("Bob", autograph.subjectName);
            Assert.Null(autograph.line);
            Assert.StartsWith("Bob signs their name with a flourish and hands it to Alice, label [b]#" + autograph.serial + "[/b] included.", message);
        }

        [Fact]
        public void Signing_KeepsTheLine_SeparatorAndAll()
        {
            var request = Pending("Alice", "Bob", "autograph");
            request.pendingInteraction.identifier = KeepsakeProcessor.ComposeIdentifier("autograph", 0, "a|b|7");

            string message = ChateauConsent.ResolveOneToOneSeat(request).ChannelMessage;

            Autograph autograph = OnlyAutograph("Alice");
            Assert.Equal("a|b|7", autograph.line);
            Assert.StartsWith("Bob signs \"a|b|7\" with a flourish and hands it to Alice, label [b]#" + autograph.serial + "[/b] included.", message);
        }

        [Fact]
        public void Offering_GivesTheOffererSignature()
        {
            _processor.ProcessInteraction(Pending("Bob", "Alice", "giveautograph", Line));

            Assert.Equal("Bob", OnlyAutograph("Alice").subjectName);
            Assert.Equal(Line, OnlyAutograph("Alice").line);
            Assert.Empty(_database.GetProfile("Bob").collectibles);
        }

        [Fact]
        public void TheLimit_IsOneFromEachPersonADay_ForWhoeverKeepsIt()
        {
            _processor.ProcessInteraction(Pending("Alice", "Bob", "autograph"));

            Assert.StartsWith("Bob has already signed for you today! Give their hand a rest, you can ask for another in ",
                Refusal("Alice", "Bob", "autograph"));
            Assert.StartsWith("Alice already has your autograph from today! You can offer another in ",
                Refusal("Bob", "Alice", "giveautograph"));

            Assert.Null(Refusal("Alice", "Carol", "autograph"));
            Assert.Null(Refusal("Carol", "Bob", "autograph"));
            Assert.Null(Refusal("Bob", "Alice", "autograph"));
            Assert.Equal(DateTime.UtcNow.Date.AddDays(1),
                _database.GetProfile("Alice").timers[AutographProcessor.TimerKey("Bob")].timerEnd.ToUniversalTime());
        }

        [Theory]
        [InlineData("autograph", null, "Alice wants an autograph from Bob for their collection! Do you !consent to signing your name, or would you like to !sign Alice \"and include custom text\"? (or !no)")]
        [InlineData("giveautograph", Line, "Alice wants to give Bob their autograph, signed \"Stay wicked, darling\"! Do you !consent to keeping it? (or !no)")]
        [InlineData("giveautograph", null, "Alice wants to give Bob their autograph! Do you !consent to keeping it? (or !no)")]
        public void ConsentPrompts(string verb, string line, string expected)
        {
            Assert.Equal(expected, _processor.GetConsentWarning(_database.GetProfile("Alice"), _database.GetProfile("Bob"),
                KeepsakeProcessor.ComposeIdentifier(verb, 0, line)));
        }

        [Theory]
        [InlineData("[user]Alice[/user]", null)]
        [InlineData("[user]Alice Smith[/user] \"Stay wicked, darling\"", Line)]
        [InlineData("[user]Alice[/user] \u201cStay wicked, darling\u201d", Line)]
        [InlineData("\"Stay wicked, darling\" [user]Alice[/user]", Line)]
        [InlineData("[user]Alice[/user] \"[b]Hi[/b]\nthere\"", "[b]Hi[/b] there")]
        [InlineData("[user]Alice[/user] \"\"", null)]
        public void TryReadLine_ReadsTheQuotedText(string typed, string expected)
        {
            Assert.True(AutographCommandSupport.TryReadLine(typed.Split(' '), out string line, out _));
            Assert.Equal(expected, line);
        }

        [Theory]
        [InlineData("[user]Alice[/user] Stay wicked")]
        [InlineData("[user]Alice[/user] \"Stay wicked")]
        [InlineData("[user]Alice[/user] \"")]
        public void TryReadLine_RefusesTextOutsideQuotes(string typed)
        {
            Assert.False(AutographCommandSupport.TryReadLine(typed.Split(' '), out _, out string error));
            Assert.Equal("Put your line in quotes, like \"Stay wicked, darling\".", error);
        }

        [Fact]
        public void TryReadLine_StopsAtTheLimit()
        {
            Assert.True(AutographCommandSupport.TryReadLine(new[] { "\"" + new string('a', 100) + "\"" }, out _, out _));
            Assert.False(AutographCommandSupport.TryReadLine(new[] { "\"" + new string('a', 112) + "\"" }, out _, out string error));
            Assert.Equal("That line is 112 characters long, and there's only room for 100. Try something shorter!", error);
        }

        [Fact]
        public void FindRequest_AnswersOnlyALiveAutographRequest()
        {
            DateTime now = DateTime.UtcNow;
            var alice = Pending("Alice", "Bob", "autograph");
            var stale = Pending("Carol", "Bob", "autograph");
            stale.startTime = now.AddHours(-1);
            var awaiting = new List<PendingCommand> { Pending("Carol", "Bob", "socks"), Pending("Carol", "Bob", "giveautograph"), stale, alice };

            Assert.Same(alice, AutographCommandSupport.FindRequest(awaiting, "alice", now));
            Assert.Same(alice, AutographCommandSupport.FindRequest(awaiting, null, now));
            Assert.Null(AutographCommandSupport.FindRequest(awaiting, "Carol", now));

            awaiting.Add(Pending("Carol", "Bob", "autograph"));
            Assert.Null(AutographCommandSupport.FindRequest(awaiting, null, now));
        }

        [Theory]
        [InlineData("autograph", "collect an autograph from Bob")]
        [InlineData("giveautograph", "give Bob an autograph")]
        public void PromisePhrases(string verb, string expected)
        {
            Assert.Equal(expected, _processor.GetPromisePhrase(verb, "Bob", false));
        }

        [Fact]
        public void Listing_ShowsTheLine_AndMatchingOnesShareARow()
        {
            Profile alice = _database.GetProfile("Alice");
            alice.collectibles = new List<Collectible>
            {
                new Autograph { serial = 43, subjectName = "Bob", line = Line },
                new Autograph { serial = 44, subjectName = "Bob", line = Line },
                new Autograph { serial = 45, subjectName = "Carol" },
            };
            _database.SetProfile("Alice", alice);

            string text = ChateauCollection.BuildCollectionText(_database, _database.GetProfile("Alice"), null);

            Assert.Contains(", \"Stay wicked, darling\"", text);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(text, "wicked"));
            Assert.Equal("[b]3 autographs[/b]: two from Bob, \"Stay wicked, darling\", and one from Carol",
                new AutographCollectionSection().DescribeParcel(_database, alice.collectibles));
        }
    }
}
