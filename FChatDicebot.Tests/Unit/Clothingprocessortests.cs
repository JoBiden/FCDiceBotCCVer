using FChatDicebot;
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
    /// The processor behind every asking and offering clothing verb. Panties carry the checks that
    /// don't vary by article; the rest run over every <see cref="ClothingKind"/>.
    /// </summary>
    [Collection("Database")]
    public class ClothingProcessorTests : IDisposable
    {
        private readonly TestDatabaseFixture _fixture;
        private readonly IChateauDatabase _database;
        private readonly ClothingProcessor _processor;

        public ClothingProcessorTests(TestDatabaseFixture fixture)
        {
            _fixture = fixture;
            _fixture.Reset();
            _database = _fixture.Database;
            _processor = new ClothingProcessor(ClothingKind.Panties, _database);

            new ProfileBuilder().WithUserName("Alice").WithDisplayName("Alice").BuildAndSave(_database);
            new ProfileBuilder().WithUserName("Bob").WithDisplayName("Bob").BuildAndSave(_database);
        }

        public void Dispose()
        {
            _fixture.Reset();
        }

        private PendingCommand Pending(string initiator, string recipient, string typedVerb)
        {
            var pending = new PendingCommand
            {
                Id = ObjectId.GenerateNewId(),
                pendingInteraction = new Interaction
                {
                    initiator = initiator,
                    recipient = recipient,
                    type = typedVerb,
                    identifier = ClothingProcessor.ComposeIdentifier(typedVerb, 0),
                    investmentLevel = "involved",
                }
            };
            _database.AddPendingCommand(pending);
            return pending;
        }

        private static List<Panties> PantiesOf(Profile profile)
        {
            return CollectionInventory.OfType<Panties>(profile);
        }

        // -------------------------------------------------------------------
        // Identity and roles
        // -------------------------------------------------------------------

        [Fact]
        public void InteractionType_IsPantiesForBothVerbs()
        {
            Assert.Equal("panties", _processor.InteractionType);
            Assert.Equal("involved", _processor.InvestmentLevel);
        }

        [Fact]
        public void Roles_AreInvertible_AcrossBothVerbs()
        {
            Assert.True(_processor.Roles.IsInvertible);
            Assert.Equal(
                new[] { "panties", "givepanties" },
                _processor.Roles.Verbs.ToArray());
        }

        [Fact]
        public void ResolveHolder_FollowsTheTypedVerb()
        {
            // !panties = "may I have yours", so the asker holds.
            Assert.Equal("Alice", _processor.Roles.ResolveActor(
                "panties", "Alice", "Bob"));
            // !givepanties = "please take mine", so the recipient holds.
            Assert.Equal("Bob", _processor.Roles.ResolveActor(
                "givepanties", "Alice", "Bob"));
        }

        [Fact]
        public void ResolveSubject_IsTheMirrorOfResolveHolder()
        {
            Assert.Equal("Bob", _processor.Roles.ResolveCounterpart(
                "panties", "Alice", "Bob"));
            Assert.Equal("Alice", _processor.Roles.ResolveCounterpart(
                "givepanties", "Alice", "Bob"));
        }

        // -------------------------------------------------------------------
        // Acquisition — both directions
        // -------------------------------------------------------------------

        [Fact]
        public void Panties_MintsIntoTheInitiatorsCollection_WithTheRecipientAsSubject()
        {
            _processor.ProcessInteraction(Pending("Alice", "Bob", "panties"));

            var held = Assert.Single(PantiesOf(_database.GetProfile("Alice")));
            Assert.Equal("Bob", held.subjectName);
            Assert.True(held.serial > 0);

            Assert.Empty(PantiesOf(_database.GetProfile("Bob")));
        }

        [Fact]
        public void Givepanties_MintsIntoTheRecipientsCollection_WithTheInitiatorAsSubject()
        {
            _processor.ProcessInteraction(Pending("Alice", "Bob", "givepanties"));

            var held = Assert.Single(PantiesOf(_database.GetProfile("Bob")));
            Assert.Equal("Alice", held.subjectName);
            Assert.True(held.serial > 0);

            Assert.Empty(PantiesOf(_database.GetProfile("Alice")));
        }

        [Fact]
        public void Counts_FollowTheRoles_NotWhoTyped()
        {
            // The collector takes "give", the one parted from takes "take" — matching
            // milkgive/milktake, where "give" marks the party who performed the act.
            _processor.ProcessInteraction(Pending("Alice", "Bob", "panties"));

            Assert.Equal(1, _database.GetProfile("Alice").counts["pantiesgive"]);
            Assert.Equal(1, _database.GetProfile("Bob").counts["pantiestake"]);
        }

        [Fact]
        public void Counts_Invert_WithTheGiveVerb()
        {
            _processor.ProcessInteraction(Pending("Alice", "Bob", "givepanties"));

            Assert.Equal(1, _database.GetProfile("Bob").counts["pantiesgive"]);
            Assert.Equal(1, _database.GetProfile("Alice").counts["pantiestake"]);
        }

        // -------------------------------------------------------------------
        // What comes free from Collectible
        // -------------------------------------------------------------------

        [Fact]
        public void Panties_AreTransferable()
        {
            var pair = new Panties { serial = 1, subjectName = "Bob", acquiredAt = DateTime.UtcNow };

            Assert.True(pair.IsTransferable);
            Assert.Equal("pair of panties", pair.TypeLabel);
        }

        [Fact]
        public void SerialSpace_IsSharedWithBottles()
        {
            // The property the whole shared-counter decision exists for: serial #1 is the oldest
            // *item* in the Chateau, so a bottle and a pair of panties can never both be "#1".
            Profile alice = _database.GetProfile("Alice");
            alice.collectibles.Add(new MilkBottle
            {
                serial = _database.ClaimCollectibleSerials(1),
                subjectName = "Bob",
                acquiredAt = DateTime.UtcNow,
                substance = "milk",
                quantity = 1,
            });
            _database.SetCollectibles("Alice", alice.collectibles);

            _processor.ProcessInteraction(Pending("Alice", "Bob", "panties"));

            var serials = _database.GetProfile("Alice").collectibles.Select(c => c.serial).ToList();
            Assert.Equal(2, serials.Count);
            Assert.Equal(serials.Count, serials.Distinct().Count());
        }

        [Fact]
        public void BottleLookupBySerial_IgnoresPanties()
        {
            // Serials are shared, so !drink #N and !pay ... bottle #N must not resolve a pair of
            // panties. "You don't have bottle #N" is the right answer.
            _processor.ProcessInteraction(Pending("Alice", "Bob", "panties"));
            Profile alice = _database.GetProfile("Alice");
            int serial = PantiesOf(alice).Single().serial;

            Assert.NotNull(CollectionInventory.FindBySerial(alice, serial));
            Assert.Null(BottleInventory.FindBySerial(alice, serial));
            Assert.True(BottleInventory.IsCollectionEmpty(alice));
        }

        [Fact]
        public void SubjectName_IsFrozen_AndResolvedThroughDisplayName()
        {
            _processor.ProcessInteraction(Pending("Alice", "Bob", "panties"));

            // Bob renames. The stored subjectName does not follow, exactly as a bottle's donor
            // doesn't — display has to resolve it.
            Profile bob = _database.GetProfile("Bob");
            bob.displayName = "Roberta";
            _database.SetProfile("Bob", bob);

            var held = Assert.Single(PantiesOf(_database.GetProfile("Alice")));
            Assert.Equal("Bob", held.subjectName);
            Assert.Equal("Roberta", _database.GetDisplayName(held.subjectName));
        }

        [Fact]
        public void StoredPanties_CarryTheirOwnDiscriminator()
        {
            _processor.ProcessInteraction(Pending("Alice", "Bob", "panties"));

            var reloaded = Assert.Single(_database.GetProfile("Alice").collectibles);
            Assert.IsType<Panties>(reloaded);
        }

        // -------------------------------------------------------------------
        // Every article
        // -------------------------------------------------------------------

        public static IEnumerable<object[]> Verbs()
        {
            return ClothingKind.All.SelectMany(k => new[] { new object[] { k.Verb }, new object[] { k.GiveVerb } });
        }

        private static ClothingProcessor Registered(string verb)
        {
            return Assert.IsType<ClothingProcessor>(InteractionProcessorRegistry.GetProcessor(verb));
        }

        [Theory]
        [MemberData(nameof(Verbs))]
        public void EveryVerb_PutsTheRightArticleInTheRightCollection(string verb)
        {
            ClothingKind kind = ClothingKind.ByVerb(verb);
            bool offering = verb == kind.GiveVerb;
            string holder = offering ? "Bob" : "Alice";
            string giver = offering ? "Alice" : "Bob";

            Registered(verb).ProcessInteraction(Pending("Alice", "Bob", verb));

            var item = Assert.Single(_database.GetProfile(holder).collectibles);
            Assert.IsType(kind.ItemType, item);
            Assert.Equal(giver, item.subjectName);
            Assert.Empty(_database.GetProfile(giver).collectibles);
            Assert.Equal(1, _database.GetProfile(holder).counts[kind.Verb + "give"]);
            Assert.Equal(1, _database.GetProfile(giver).counts[kind.Verb + "take"]);
        }

        [Fact]
        public void EveryClothingClass_HasAKind()
        {
            var classes = typeof(Clothing).Assembly.GetTypes()
                .Where(t => !t.IsAbstract && typeof(Clothing).IsAssignableFrom(t));

            Assert.Equal(
                classes.OrderBy(t => t.Name).ToList(),
                ClothingKind.All.Select(k => k.ItemType).OrderBy(t => t.Name).ToList());
            Assert.All(ClothingKind.All, k => Assert.Same(k, k.Create().Kind));
        }

        // -------------------------------------------------------------------
        // The giver's daily limit
        // -------------------------------------------------------------------

        private ValidationResult Validate(string initiator, string recipient, string verb)
        {
            return Registered(verb).ValidateInteraction(initiator, recipient, null, verb);
        }

        private void AddCarol()
        {
            new ProfileBuilder().WithUserName("Carol").WithDisplayName("Carol").BuildAndSave(_database);
        }

        [Fact]
        public void AGiver_HasOneOfEachToGive_WhoeverReceivesIt()
        {
            AddCarol();
            Registered("socks").ProcessInteraction(Pending("Alice", "Bob", "socks"));

            Assert.False(Validate("Alice", "Bob", "socks").IsValid);
            Assert.False(Validate("Carol", "Bob", "socks").IsValid);
            Assert.False(Validate("Bob", "Carol", "givesocks").IsValid);
            // A different article is still on.
            Assert.True(Validate("Alice", "Bob", "shoes").IsValid);
        }

        [Fact]
        public void Collecting_HasNoLimit()
        {
            AddCarol();
            Registered("hat").ProcessInteraction(Pending("Alice", "Bob", "hat"));

            Assert.True(Validate("Alice", "Carol", "hat").IsValid);
            // Holding someone's hat doesn't use up your own.
            Assert.True(Validate("Bob", "Alice", "hat").IsValid);
        }

        [Fact]
        public void TheLimit_LiftsWithTheNextDay()
        {
            _database.SetTimer("Bob", ClothingKind.Bra.GivenTimerKey, new CoolDown
            {
                timerStart = DateTime.UtcNow.AddDays(-1),
                timerEnd = DateTime.UtcNow.AddSeconds(-1),
            });

            Assert.True(Validate("Alice", "Bob", "bra").IsValid);
        }

        [Fact]
        public void TheLimit_IsWordedToWhoeverReadsIt()
        {
            Registered("socks").ProcessInteraction(Pending("Alice", "Bob", "socks"));

            // Typed: Alice asks Bob, then Bob offers.
            Assert.StartsWith("Bob has already given away their socks for today! They can part with another pair in ",
                Validate("Alice", "Bob", "socks").ErrorMessage);
            Assert.StartsWith("You've already given away your socks for today! You can part with another pair in ",
                Validate("Bob", "Alice", "givesocks").ErrorMessage);

            // At consent the reader is the recipient: Bob when asked, Alice when offered.
            Assert.StartsWith("You've already", Registered("socks").ValidateInteraction(
                "Alice", "Bob", ClothingProcessor.ComposeIdentifier("socks", 0)).ErrorMessage);
            Assert.StartsWith("Bob has already", Registered("socks").ValidateInteraction(
                "Bob", "Alice", ClothingProcessor.ComposeIdentifier("givesocks", 0)).ErrorMessage);
        }

        [Fact]
        public void ConsentToAnOffer_ChecksTheOfferer_NotTheConsenter()
        {
            AddCarol();
            Registered("socks").ProcessInteraction(Pending("Carol", "Bob", "socks"));

            // Bob's socks are gone, but it's Alice who is giving here.
            Assert.True(Registered("socks").ValidateInteraction(
                "Alice", "Bob", ClothingProcessor.ComposeIdentifier("givesocks", 0)).IsValid);
        }

        [Fact]
        public void GivenTodayMessage_ReadsForPairsAndSingles()
        {
            var wait = new TimeSpan(5, 12, 30);

            Assert.Equal(
                "Bob has already given away their socks for today! They can part with another pair in 5 hours, 12 minutes.",
                Registered("socks").GivenTodayMessage("Bob", wait));
            Assert.Equal(
                "You've already given away your hat for today! You can part with another in 5 hours, 12 minutes.",
                Registered("hat").GivenTodayMessage(null, wait));
        }

        [Theory]
        [InlineData(5, 12, "5 hours, 12 minutes")]
        [InlineData(1, 1, "1 hour, 1 minute")]
        [InlineData(3, 0, "3 hours")]
        [InlineData(0, 8, "8 minutes")]
        [InlineData(0, 0, "less than a minute")]
        public void HoursMinutesPrint_LeavesOutZeroes(int hours, int minutes, string expected)
        {
            Assert.Equal(expected, Utils.GetHoursMinutesPrint(new TimeSpan(hours, minutes, 20)));
        }

        [Fact]
        public void ASecondRequestInTheConsentGap_ChangesNothing_AndTellsTheInitiatorPrivately()
        {
            AddCarol();
            var first = Pending("Alice", "Bob", "panties");
            var second = Pending("Carol", "Bob", "panties");

            _processor.ProcessInteraction(first);
            _processor.ProcessInteraction(second);

            Assert.Single(PantiesOf(_database.GetProfile("Alice")));
            Assert.Empty(PantiesOf(_database.GetProfile("Carol")));
            Assert.StartsWith("Bob has already given away their panties", _processor.GetAndClearInitiatorPrivateMessage());
            Assert.Equal(string.Empty, _processor.GetCompletionMessage(
                _database.GetProfile("Carol"), _database.GetProfile("Bob"), second.pendingInteraction.identifier));
        }

        // -------------------------------------------------------------------
        // Outfit titles
        // -------------------------------------------------------------------

        private string GiveAway(params string[] verbs)
        {
            foreach (string verb in verbs)
            {
                Registered(verb).ProcessInteraction(Pending("Bob", "Alice", "give" + verb));
            }
            return ChateauSystemTitles.CheckAndGrantTitles("Bob");
        }

        [Theory]
        [InlineData("socks,shoes", "Barefoot")]
        [InlineData("socks,panties,bra", "Half Naked")]
        [InlineData("hat,shoes", "Head Over Heels")]
        [InlineData("panties,bra,hat", "")]
        [InlineData("socks,hat", "")]
        public void AnOutfit_EarnsItsOwnTitle(string given, string expected)
        {
            GiveAway(given.Split(','));

            var titles = _database.GetProfile("Bob").titles.Select(t => t.titleText).ToList();
            Assert.Equal(expected == "" ? new string[0] : new[] { expected }, titles);
        }

        [Fact]
        public void EverythingInOneDay_EarnsAllFour_AndOnlyOnce()
        {
            string earned = GiveAway("panties", "bra", "socks", "shoes", "hat");

            foreach (string title in new[] { "Barefoot", "Half Naked", "Head Over Heels", "Hat and All" })
            {
                Assert.Contains(title, earned);
            }
            Assert.Equal(string.Empty, ChateauSystemTitles.CheckAndGrantTitles("Bob"));
            // Receiving it all earns nothing.
            Assert.Equal(string.Empty, ChateauSystemTitles.CheckAndGrantTitles("Alice"));
        }

        [Fact]
        public void YesterdaysClothing_DoesNotCompleteAnOutfit()
        {
            _database.SetTimer("Bob", ClothingKind.Socks.GivenTimerKey, new CoolDown
            {
                timerStart = DateTime.UtcNow.AddDays(-1),
                timerEnd = DateTime.UtcNow.AddSeconds(-1),
            });

            Assert.Equal(string.Empty, GiveAway("shoes"));
        }

        // -------------------------------------------------------------------
        // Messages
        // -------------------------------------------------------------------

        private string Prompt(string verb)
        {
            return Registered(verb).GetConsentWarning(
                _database.GetProfile("Alice"), _database.GetProfile("Bob"), ClothingProcessor.ComposeIdentifier(verb, 0));
        }

        [Theory]
        [InlineData("socks", "Alice wants to take the socks off Bob for their collection! Do you !consent to parting with them? (or !no)")]
        [InlineData("givepanties", "Alice wants to give Bob the panties they have on them! Do you !consent to keeping them? (or !no)")]
        [InlineData("bra", "Alice wants to take the bra off Bob for their collection! Do you !consent to parting with it? (or !no)")]
        [InlineData("givehat", "Alice wants to give Bob the hat they have on them! Do you !consent to keeping it? (or !no)")]
        public void ConsentPrompts(string verb, string expected)
        {
            Assert.Equal(expected, Prompt(verb));
        }

        [Theory]
        [InlineData("shoes", "Alice thoroughly appreciates the shoes from Bob. The Chateau recognizes them as Storied Item Number 43, magically labeling them [b]SIN 43[/b].")]
        [InlineData("givebra", "Bob thoroughly appreciates the bra from Alice. The Chateau recognizes it as Storied Item Number 43, magically labeling it [b]SIN 43[/b].")]
        public void CompletionMessages(string verb, string expected)
        {
            Assert.Equal(expected, Registered(verb).GetCompletionMessage(
                _database.GetProfile("Alice"), _database.GetProfile("Bob"), ClothingProcessor.ComposeIdentifier(verb, 43)));
        }

        [Theory]
        [InlineData("socks", "Your own socks are already yours! Name another resident to ask, or use !givesocks to offer a pair to someone else.")]
        [InlineData("hat", "Your own hat is already yours! Name another resident to ask, or use !givehat to offer one to someone else.")]
        public void SelfTarget_IsRefused(string verb, string expected)
        {
            var validation = Validate("Alice", "Alice", verb);

            Assert.False(validation.IsValid);
            Assert.Equal(expected, validation.ErrorMessage);
        }

        [Theory]
        [InlineData("socks", "collect socks from Bob")]
        [InlineData("givesocks", "give Bob a pair of socks")]
        [InlineData("bra", "collect a bra from Bob")]
        [InlineData("givehat", "give Bob a hat")]
        public void PromisePhrases(string verb, string expected)
        {
            Assert.Equal(expected, Registered(verb).GetPromisePhrase(verb, "Bob", false));
        }
    }
}
