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
using System.Linq;
using Xunit;

namespace FChatDicebot.Tests.Unit.InteractionProcessors
{
    /// <summary>
    /// What portraits add to the shared <see cref="KeepsakeProcessor"/> flow, which
    /// <see cref="ClothingProcessorTests"/> covers: the look, the weekly limit and NPC sitters.
    /// </summary>
    [Collection("Database")]
    public class PortraitProcessorTests : IDisposable
    {
        private readonly TestDatabaseFixture _fixture;
        private readonly IChateauDatabase _database;
        private readonly PortraitProcessor _processor;

        public PortraitProcessorTests(TestDatabaseFixture fixture)
        {
            _fixture = fixture;
            _fixture.Reset();
            _database = _fixture.Database;
            _processor = new PortraitProcessor(_database);
            foreach (string name in new[] { "Alice", "Bob", "Carol" })
            {
                new ProfileBuilder().WithUserName(name).WithDisplayName(name).BuildAndSave(_database);
            }
            Dress("Bob", "dragon", "a tuxedo");
        }

        public void Dispose()
        {
            _fixture.Reset();
        }

        private void Dress(string name, string species, string outfit)
        {
            Profile profile = _database.GetProfile(name);
            profile.characteristics.Remove("monster");
            profile.characteristics.Remove("attire");
            if (species != null) profile.characteristics["monster"] = species;
            if (outfit != null) profile.characteristics["attire"] = outfit;
            _database.SetProfile(name, profile);
        }

        private PendingCommand Pending(string initiator, string recipient, string verb)
        {
            var pending = new PendingCommand
            {
                Id = ObjectId.GenerateNewId(),
                pendingInteraction = new Interaction
                {
                    initiator = initiator,
                    recipient = recipient,
                    type = verb,
                    identifier = KeepsakeProcessor.ComposeIdentifier(verb, 0),
                    investmentLevel = "involved",
                }
            };
            _database.AddPendingCommand(pending);
            return pending;
        }

        private string Refusal(string initiator, string recipient, string verb)
        {
            return _processor.ValidateInteraction(initiator, recipient, null, verb).ErrorMessage;
        }

        [Fact]
        public void BothVerbs_ResolveToThisProcessor()
        {
            Assert.IsType<PortraitProcessor>(InteractionProcessorRegistry.GetProcessor("portrait"));
            Assert.IsType<PortraitProcessor>(InteractionProcessorRegistry.GetProcessor("giveportrait"));
        }

        [Fact]
        public void APortrait_KeepsTheLookOfTheDay()
        {
            _processor.ProcessInteraction(Pending("Alice", "Bob", "portrait"));
            Dress("Bob", "imp", "a swimsuit");

            var portrait = Assert.IsType<Portrait>(Assert.Single(_database.GetProfile("Alice").collectibles));
            Assert.Equal("Bob", portrait.subjectName);
            Assert.Equal("a dragon in a tuxedo", portrait.Description);
            Assert.True(portrait.serial > 0);
        }

        [Fact]
        public void Offering_PaintsTheOneWhoOffers()
        {
            _processor.ProcessInteraction(Pending("Bob", "Alice", "giveportrait"));

            Assert.Equal("Bob", Assert.Single(_database.GetProfile("Alice").collectibles).subjectName);
            Assert.Empty(_database.GetProfile("Bob").collectibles);
        }

        [Fact]
        public void TheLimit_IsOneOfEachPersonAWeek_ForWhoeverKeepsIt()
        {
            _processor.ProcessInteraction(Pending("Alice", "Bob", "portrait"));

            Assert.Equal("Your last portrait of Bob is barely dry! Chroma refuses to make you another, try again in 7 days.",
                Refusal("Alice", "Bob", "portrait"));
            Assert.Equal("Alice's last portrait of you is barely dry! Chroma refuses to make them another, try again in 7 days.",
                Refusal("Bob", "Alice", "giveportrait"));

            Assert.Null(Refusal("Alice", "Carol", "portrait"));
            Assert.Null(Refusal("Carol", "Bob", "portrait"));
            Assert.Null(Refusal("Bob", "Alice", "portrait"));
        }

        [Fact]
        public void TheLimit_Lifts()
        {
            _database.SetTimer("Alice", PortraitProcessor.TimerKey("Bob"), new CoolDown
            {
                timerStart = DateTime.UtcNow.AddDays(-7),
                timerEnd = DateTime.UtcNow.AddSeconds(-1),
            });

            Assert.Null(Refusal("Alice", "Bob", "portrait"));
        }

        [Fact]
        public void ASecondRequestInTheConsentGap_PaintsNothing()
        {
            var first = Pending("Alice", "Bob", "portrait");
            var second = Pending("Bob", "Alice", "giveportrait");

            _processor.ProcessInteraction(first);
            _processor.ProcessInteraction(second);

            Assert.Single(_database.GetProfile("Alice").collectibles);
            Assert.StartsWith("Alice's last portrait of you", _processor.GetAndClearInitiatorPrivateMessage());
        }

        [Theory]
        [InlineData(3.0, "3 days")]
        [InlineData(2.1, "3 days")]
        [InlineData(1.0, "1 day")]
        [InlineData(0.5, "12 hours")]
        public void WaitPrint_NeverUnderstates(double days, string expected)
        {
            Assert.Equal(expected, Utils.GetWaitPrint(TimeSpan.FromDays(days)));
        }

        [Theory]
        [InlineData("portrait", "Alice wants a portrait of Bob for their collection! Do you !consent to posing for Chroma, the portraitist? (or !no)")]
        [InlineData("giveportrait", "Alice wants to give Bob a portrait of themselves! Do you !consent to keeping it? (or !no)")]
        public void ConsentPrompts(string verb, string expected)
        {
            Assert.Equal(expected, _processor.GetConsentWarning(_database.GetProfile("Alice"), _database.GetProfile("Bob"),
                KeepsakeProcessor.ComposeIdentifier(verb, 0)));
        }

        [Theory]
        [InlineData("dragon", "a tuxedo", "capturing the dragon in a tuxedo perfectly")]
        [InlineData("dragon", null, "capturing the dragon perfectly")]
        [InlineData(null, "a tuxedo", "capturing them in a tuxedo perfectly")]
        [InlineData(null, null, "capturing them perfectly")]
        public void CompletionMessage(string species, string outfit, string captured)
        {
            Dress("Bob", species, outfit);

            Assert.Equal("Bob poses so Chroma can frame them, " + captured + " with a few skilled spurts of ink. "
                + "Chroma uses all eight tentacles to pass his work to Alice, who waits for it to dry in both senses of the word. "
                + "The Chateau recognizes it as Storied Item Number 43, magically labeling it [b]SIN 43[/b].",
                _processor.GetCompletionMessage(_database.GetProfile("Alice"), _database.GetProfile("Bob"),
                    KeepsakeProcessor.ComposeIdentifier("portrait", 43)));
        }

        [Theory]
        [InlineData("portrait", "collect a portrait of Bob")]
        [InlineData("giveportrait", "give Bob a portrait")]
        public void PromisePhrases(string verb, string expected)
        {
            Assert.Equal(expected, _processor.GetPromisePhrase(verb, "Bob", false));
        }

        [Fact]
        public void TheCast_IsEveryProfileMarkedAsAnNpc()
        {
            Assert.Empty(_database.GetNpcs());

            Profile carol = _database.GetProfile("Carol");
            carol.isNpc = true;
            _database.SetProfile("Carol", carol);

            Assert.Equal("Carol", Assert.Single(_database.GetNpcs()).userName);
        }

        [Fact]
        public void Listing_ShowsTheLook_AndAnNpcsShortName()
        {
            Profile rona = new ProfileBuilder().WithUserName("Rona NPC").WithDisplayName("Rona").BuildAndSave(_database);
            InteractionEiconSupport.SetInteractionEicon(rona, "portrait", "[eicon]rona[/eicon]");
            _database.SetProfile("Rona NPC", rona);
            Profile alice = _database.GetProfile("Alice");
            alice.collectibles = new List<Collectible>
            {
                new Portrait { serial = 43, subjectName = "Bob", species = "dragon", outfit = "a tuxedo" },
                new Portrait { serial = 91, subjectName = "Rona NPC", species = "drider", outfit = "a silk gown" },
            };

            string text = ChateauCollection.BuildCollectionText(_database, alice, null);

            Assert.Contains("Bob", text);
            Assert.Contains(", a dragon in a tuxedo", text);
            Assert.Contains("[eicon]rona[/eicon], a drider in a silk gown", text);
            Assert.DoesNotContain("Rona NPC", text);
            Assert.Equal("[b]2 portraits[/b]: one of Bob as a dragon in a tuxedo and one of Rona [eicon]rona[/eicon] as a drider in a silk gown",
                new PortraitCollectionSection().DescribeParcel(_database, alice.collectibles));
        }
    }
}
