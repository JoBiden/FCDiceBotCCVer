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
    /// What used tissues add to the shared <see cref="KeepsakeProcessor"/> flow, which
    /// <see cref="ClothingProcessorTests"/> covers: the substance, broken parts and the daily limit.
    /// </summary>
    [Collection("Database")]
    public class TissueProcessorTests : IDisposable
    {
        private readonly TestDatabaseFixture _fixture;
        private readonly IChateauDatabase _database;
        private readonly TissueProcessor _processor;

        public TissueProcessorTests(TestDatabaseFixture fixture)
        {
            _fixture = fixture;
            _fixture.Reset();
            _database = _fixture.Database;
            _processor = new TissueProcessor(_database);
            foreach (string name in new[] { "Alice", "Bob", "Carol" })
            {
                new ProfileBuilder().WithUserName(name).WithDisplayName(name).BuildAndSave(_database);
            }
        }

        public void Dispose()
        {
            _fixture.Reset();
        }

        private PendingCommand Pending(string initiator, string recipient, string verb, string substance)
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
                    identifier = KeepsakeProcessor.ComposeIdentifier(verb, 0, substance),
                    investmentLevel = "involved",
                }
            };
            _database.AddPendingCommand(pending);
            return pending;
        }

        private UsedTissue OnlyTissue(string holder)
        {
            return Assert.IsType<UsedTissue>(Assert.Single(_database.GetProfile(holder).collectibles));
        }

        private string Refusal(string initiator, string recipient, string verb, string substance = "sweat")
        {
            return _processor.ValidateInteraction(initiator, recipient,
                KeepsakeProcessor.ComposeIdentifier(verb, 0, substance), verb).ErrorMessage;
        }

        private void Break(string name, string part)
        {
            Profile profile = _database.GetProfile(name);
            DateTime now = DateTime.UtcNow;
            BreakInstance.SaveAll(profile, new List<BreakInstance>
            {
                new BreakInstance { Part = part, Severity = 5, BrokenBy = "Carol", BrokenAt = now, LastTickedAt = now }
            });
            _database.SetProfile(name, profile);
        }

        [Fact]
        public void BothVerbs_ResolveToThisProcessor()
        {
            Assert.IsType<TissueProcessor>(InteractionProcessorRegistry.GetProcessor("tissue"));
            Assert.IsType<TissueProcessor>(InteractionProcessorRegistry.GetProcessor("givetissue"));
        }

        [Fact]
        public void Asking_KeepsTheOtherResidentsTissue()
        {
            string message = ChateauConsent.ResolveOneToOneSeat(Pending("Alice", "Bob", "tissue", "sweat")).ChannelMessage;

            UsedTissue tissue = OnlyTissue("Alice");
            Assert.Equal("Bob", tissue.subjectName);
            Assert.Equal("sweat", tissue.substance);
            Assert.StartsWith("Bob wipes up their sweat, and Alice takes their time to appreciate it before putting it away "
                + "for safekeeping. The Chateau recognizes it as Storied Item Number " + tissue.serial + ", magically labeling it [b]SIN " + tissue.serial + "[/b].", message);
        }

        [Fact]
        public void Offering_GivesTheOfferersTissue()
        {
            _processor.ProcessInteraction(Pending("Alice", "Bob", "givetissue", "milk"));

            Assert.Equal("Alice", OnlyTissue("Bob").subjectName);
            Assert.Equal("milk", OnlyTissue("Bob").substance);
            Assert.Empty(_database.GetProfile("Alice").collectibles);
        }

        [Fact]
        public void TheLimit_IsOneFromEachPersonADay_WhateverTheSubstance()
        {
            _processor.ProcessInteraction(Pending("Alice", "Bob", "tissue", "sweat"));

            Assert.StartsWith("Bob has already used a tissue for you today! Give them time to make another mess, you can ask again in ",
                Refusal("Alice", "Bob", "tissue", "cum"));
            Assert.StartsWith("Alice already has a tissue from you today! You can offer another in ",
                Refusal("Bob", "Alice", "givetissue"));

            Assert.Null(Refusal("Alice", "Carol", "tissue"));
            Assert.Null(Refusal("Carol", "Bob", "tissue"));
            Assert.Null(Refusal("Bob", "Alice", "tissue"));
        }

        [Theory]
        [InlineData("breast", "milk", "Bob's breast is too broken to make a mess of a tissue.")]
        [InlineData("dick", "cum", "Bob's dick is too broken to make a mess of a tissue.")]
        [InlineData("dick", "sweat", null)]
        [InlineData("mouth", "saliva", null)]
        public void ABrokenPart_BlocksWhatItMakes_ExceptSaliva(string part, string substance, string expected)
        {
            Break("Bob", part);

            Assert.Equal(expected, Refusal("Alice", "Bob", "tissue", substance));
            Assert.Equal(expected, Refusal("Bob", "Alice", "givetissue", substance));
            Assert.Null(Refusal("Bob", "Alice", "tissue", substance));
            Assert.Equal(expected, _processor.ValidateInteraction("Alice", "Bob",
                KeepsakeProcessor.ComposeIdentifier("tissue", 0, substance)).ErrorMessage);
        }

        [Theory]
        [InlineData("tissue", "sweat", "Alice wants a tissue used to clean up Bob sweat for their collection! Do you !consent to giving it a good wipe? (or !no)")]
        [InlineData("givetissue", "sweat", "Alice has a used tissue still damp with their sweat for Bob! Do you !consent to keeping it? (or !no)")]
        [InlineData("givetissue", "pollen", "Alice has a used tissue covered in their pollen for Bob! Do you !consent to keeping it? (or !no)")]
        public void ConsentPrompts(string verb, string substance, string expected)
        {
            Assert.Equal(expected, _processor.GetConsentWarning(_database.GetProfile("Alice"), _database.GetProfile("Bob"),
                KeepsakeProcessor.ComposeIdentifier(verb, 0, substance)));
        }

        [Theory]
        [InlineData("[user]Bob[/user]", "cum")]
        [InlineData("[user]Bob[/user] SWEAT", "sweat")]
        [InlineData("pollen [user]Bob[/user]", "pollen")]
        [InlineData("[user]Sweet Milk[/user]", "cum")]
        [InlineData("[user]Sweet Milk[/user] sweat", "sweat")]
        [InlineData("[user]Bob[/user] gravel", null)]
        public void Substance_IsReadBesideTheName(string typed, string expected)
        {
            bool read = TissueCommandSupport.TryReadSubstance(
                typed.Split(' '), new[] { "cum", "milk", "pollen", "sweat" }, out string substance);

            Assert.Equal(expected, substance);
            Assert.Equal(expected != null, read);
        }

        [Theory]
        [InlineData("sweat", "sweat", true)]
        [InlineData("sweat", "milk", false)]
        [InlineData(null, "milk", true)]
        public void APledge_CanNameTheSubstance(string pledged, string used, bool kept)
        {
            _database.AddPledge(new Pledge
            {
                pledger = "Alice", pledgee = "Bob", interactionType = "givetissue", identifier = pledged,
                investmentLevel = "involved", pledgeTime = DateTime.UtcNow, status = PledgeSupport.Active,
            });

            var act = PledgeAct.FromInteraction(Pending("Alice", "Bob", "givetissue", used).pendingInteraction);

            Assert.Equal(kept, PledgeSupport.FindMatch(_database, "Alice", act) != null);
        }

        [Theory]
        [InlineData("tissue", null, "collect a used tissue from Bob")]
        [InlineData("givetissue", "sweat", "give Bob a used tissue (sweat)")]
        public void PromisePhrases(string verb, string substance, string expected)
        {
            Assert.Equal(expected, PledgeText.PromiseWithDetail(new Pledge { interactionType = verb, identifier = substance }, "Bob"));
        }

        [Fact]
        public void Listing_SplitsByGiverAndSubstance_AndFiltersBySubstance()
        {
            Profile alice = _database.GetProfile("Alice");
            alice.collectibles = new List<Collectible>
            {
                new UsedTissue { serial = 43, subjectName = "Bob", substance = "sweat" },
                new UsedTissue { serial = 44, subjectName = "Bob", substance = "sweat" },
                new UsedTissue { serial = 45, subjectName = "Carol", substance = "saliva" },
            };
            _database.SetProfile("Alice", alice);
            alice = _database.GetProfile("Alice");

            string text = ChateauCollection.BuildCollectionText(_database, alice, null);
            Assert.Contains("Used Tissues", text);
            Assert.Contains(", sweat", text);
            Assert.Contains("SIN 45", text);
            Assert.DoesNotContain("SIN 45", ChateauCollection.BuildCollectionText(_database, alice, new CollectionFilter { Substance = "sweat" }));
            Assert.Equal("[b]3 used tissues[/b]: two with Bob sweat and one with Carol saliva",
                new TissueCollectionSection().DescribeParcel(_database, alice.collectibles));
        }
    }
}
