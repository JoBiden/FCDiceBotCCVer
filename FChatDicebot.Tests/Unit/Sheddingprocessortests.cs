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
    /// What sheddings add to the shared <see cref="KeepsakeProcessor"/> flow, which
    /// <see cref="ClothingProcessorTests"/> covers: the species pieces and the daily limit.
    /// </summary>
    [Collection("Database")]
    public class SheddingProcessorTests : IDisposable
    {
        private readonly TestDatabaseFixture _fixture;
        private readonly IChateauDatabase _database;
        private readonly SheddingProcessor _processor;

        public SheddingProcessorTests(TestDatabaseFixture fixture)
        {
            _fixture = fixture;
            _fixture.Reset();
            _database = _fixture.Database;
            _processor = new SheddingProcessor(_database);
            foreach (string name in new[] { "Alice", "Bob", "Carol" })
            {
                new ProfileBuilder().WithUserName(name).WithDisplayName(name).BuildAndSave(_database);
            }
            Become("Bob", "lizard");
        }

        public void Dispose()
        {
            _fixture.Reset();
        }

        private void Become(string name, string species)
        {
            Profile profile = _database.GetProfile(name);
            profile.characteristics["monster"] = species;
            _database.SetProfile(name, profile);
        }

        private PendingCommand Pending(string initiator, string recipient, string verb)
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
                    identifier = KeepsakeProcessor.ComposeIdentifier(verb, 0),
                    investmentLevel = "involved",
                }
            };
            _database.AddPendingCommand(pending);
            return pending;
        }

        private Shedding OnlyShedding(string holder)
        {
            return Assert.IsType<Shedding>(Assert.Single(_database.GetProfile(holder).collectibles));
        }

        private string Refusal(string initiator, string recipient, string verb)
        {
            return _processor.ValidateInteraction(initiator, recipient, null, verb).ErrorMessage;
        }

        [Fact]
        public void BothVerbs_ResolveToThisProcessor()
        {
            Assert.IsType<SheddingProcessor>(InteractionProcessorRegistry.GetProcessor("shedding"));
            Assert.IsType<SheddingProcessor>(InteractionProcessorRegistry.GetProcessor("giveshedding"));
        }

        [Fact]
        public void Asking_GivesWhatTheOtherResidentSheds()
        {
            string message = ChateauConsent.ResolveOneToOneSeat(Pending("Alice", "Bob", "shedding")).ChannelMessage;

            Shedding shedding = OnlyShedding("Alice");
            Assert.Equal("Bob", shedding.subjectName);
            Assert.Equal("scale", shedding.piece);
            Assert.Equal("lizard", shedding.species);
            Assert.StartsWith("Bob sheds a scale, and Alice tucks it away for safekeeping. The Chateau recognizes it as Storied Item Number "
                + shedding.serial + ", magically labeling it [b]SIN " + shedding.serial + "[/b].", message);
        }

        [Fact]
        public void Offering_GivesWhatTheOffererSheds_AndItNeverChanges()
        {
            _processor.ProcessInteraction(Pending("Bob", "Alice", "giveshedding"));
            Become("Bob", "shark");

            Assert.Equal("scale", OnlyShedding("Alice").piece);
            Assert.Equal("lizard", OnlyShedding("Alice").species);
            Assert.Empty(_database.GetProfile("Bob").collectibles);
        }

        [Fact]
        public void TheLimit_IsOneFromEachPersonADay_ForWhoeverKeepsIt()
        {
            _processor.ProcessInteraction(Pending("Alice", "Bob", "shedding"));

            Assert.StartsWith("Bob has already shed something for you today! Give them time to grow it back, you can ask for another in ",
                Refusal("Alice", "Bob", "shedding"));
            Assert.StartsWith("Alice already has something you shed today! You can offer another in ",
                Refusal("Bob", "Alice", "giveshedding"));

            Assert.Null(Refusal("Alice", "Carol", "shedding"));
            Assert.Null(Refusal("Carol", "Bob", "shedding"));
            Assert.Null(Refusal("Bob", "Alice", "shedding"));
        }

        [Theory]
        [InlineData("shedding", "Alice would love a little something Bob has shed for their collection! Do you !consent to parting with a scale? (or !no)")]
        [InlineData("giveshedding", "Alice has shed a lock of hair, and wants Bob to have it! Do you !consent to keeping it? (or !no)")]
        public void ConsentPrompts(string verb, string expected)
        {
            Assert.Equal(expected, _processor.GetConsentWarning(_database.GetProfile("Alice"), _database.GetProfile("Bob"),
                KeepsakeProcessor.ComposeIdentifier(verb, 0)));
        }

        [Theory]
        [InlineData("shedding", "collect a shedding from Bob")]
        [InlineData("giveshedding", "give Bob a shedding")]
        public void PromisePhrases(string verb, string expected)
        {
            Assert.Equal(expected, _processor.GetPromisePhrase(verb, "Bob", false));
        }

        [Theory]
        [InlineData("lizard", "scale", "beast", "carapace")]
        [InlineData("harpy", "feather", "beast", "bird", "feathered", "flight")]
        [InlineData("dragon", "scale", "beast", "carapace", "dragon", "horned")]
        [InlineData("lamia", "scale", "beast", "carapace", "mount", "snake")]
        [InlineData("crab", "bit of shell", "aquatic", "carapace")]
        [InlineData("unicorn", "strand of hair", "beast", "holy", "horned", "horse")]
        [InlineData("fox", "tuft of fur", "beast", "fox")]
        [InlineData("oni", "horn", "giant", "horned")]
        [InlineData("golem", "loose fragment", "carapace", "construct")]
        [InlineData("Armor", "sliver of steel", "carapace", "construct")]
        [InlineData("deer", "antler", "beast", "horned", "horse")]
        [InlineData("worm", "bead of slime", "insect", "worm")]
        [InlineData("essenceelemental", "splash of lust essence", "elemental", "slime")]
        [InlineData("elf", "lock of hair")]
        [InlineData("something new", "lock of hair", null)]
        [InlineData(null, "lock of hair", null)]
        public void Pieces_FollowTheSpecies(string species, string piece, params string[] categories)
        {
            Assert.Equal(piece, SheddingPiece.ForSpecies(species, categories).Key);
        }

        [Fact]
        public void AManesHair_SaysWhoseManeItIs()
        {
            SheddingPiece mane = SheddingPiece.ByKey("strand of hair");

            Assert.Equal("a strand of hair from a unicorn's mane", mane.OfSpecies("unicorn"));
            Assert.Equal("a strand of hair from their mane", mane.OneOf("their"));
            Assert.Equal("2 strands of hair from Bob's mane", mane.From(2, "Bob"));
            Assert.Equal("a strand of hair from a mane", mane.Noun);
        }

        [Fact]
        public void Listing_SplitsByGiverPieceAndSource()
        {
            Profile alice = _database.GetProfile("Alice");
            alice.collectibles = new List<Collectible>
            {
                new Shedding { serial = 43, subjectName = "Bob", piece = "scale", species = "dragon" },
                new Shedding { serial = 44, subjectName = "Bob", piece = "scale", species = "dragon" },
                new Shedding { serial = 45, subjectName = "Carol", piece = "lock of hair" },
                new Shedding { serial = 46, subjectName = "Chateau Contract", piece = "feather", job = "adventurer" },
                new Hat { serial = 47, subjectName = "Chateau Contract", job = "adventurer" },
                new Hat { serial = 48, subjectName = "Chateau Contract" },
            };
            _database.SetProfile("Alice", alice);
            alice = _database.GetProfile("Alice");

            string text = ChateauCollection.BuildCollectionText(_database, alice, null);

            Assert.Contains("Bob", text);
            Assert.Contains(", a scale from a dragon", text);
            Assert.Contains(", a lock of hair", text);
            Assert.Contains("Chateau Adventurer", text);
            Assert.Contains(", a feather", text);
            Assert.Equal("[b]4 sheddings[/b]: 2 scales from Bob, a lock of hair from Carol, and a feather from a Chateau Adventurer",
                new SheddingCollectionSection().DescribeParcel(_database, alice.collectibles));
            Assert.Equal("[b]2 hats[/b]: one originally from a Chateau Adventurer and one originally from Chateau Contract",
                new ClothingCollectionSection(ClothingKind.Hat).DescribeParcel(_database, alice.collectibles));
        }
    }
}
