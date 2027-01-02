using FChatDicebot;
using FChatDicebot.BotCommands;
using FChatDicebot.BotCommands.Support;
using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors;
using FChatDicebot.InteractionProcessors.Commitment;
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
    /// Statuettes: giving away the one a resident carries, and keeping it where it was given. The shared
    /// <see cref="KeepsakeProcessor"/> flow is covered by <see cref="ClothingProcessorTests"/>.
    /// </summary>
    [Collection("Database")]
    public class StatuetteProcessorTests : IDisposable
    {
        private const string Give = "givestatuette";
        private const string Carrying =
            "You're still carrying the statuette of yourself. Know someone who should have it? Use !givestatuette.";
        private const string NotCarrying =
            "You've heard that if you !work or !volunteer as an artist, you might get another statuette of yourself, and there's always the New Year to look forward to!";

        private readonly TestDatabaseFixture _fixture;
        private readonly IChateauDatabase _database;
        private readonly StatuetteProcessor _processor;

        public StatuetteProcessorTests(TestDatabaseFixture fixture)
        {
            _fixture = fixture;
            _fixture.Reset();
            _database = _fixture.Database;
            _processor = new StatuetteProcessor(_database);
            foreach (string name in new[] { "Alice", "Bob", "Carol" })
            {
                new ProfileBuilder().WithUserName(name).WithDisplayName(name).BuildAndSave(_database);
            }
        }

        public void Dispose()
        {
            _fixture.Reset();
        }

        private PendingCommand Pending(string giver, string receiver)
        {
            var pending = new PendingCommand
            {
                Id = ObjectId.GenerateNewId(),
                awaitingConsentFrom = receiver,
                startTime = DateTime.UtcNow,
                pendingInteraction = new Interaction
                {
                    initiator = giver,
                    recipient = receiver,
                    type = Give,
                    identifier = KeepsakeProcessor.ComposeIdentifier(Give, 0),
                    investmentLevel = "involved",
                }
            };
            _database.AddPendingCommand(pending);
            return pending;
        }

        private string Refusal(string giver, string receiver)
        {
            return _processor.ValidateInteraction(giver, receiver, KeepsakeProcessor.ComposeIdentifier(Give, 0), Give).ErrorMessage;
        }

        private string Collection(string name, CollectionFilter filter = null)
        {
            return ChateauCollection.BuildCollectionText(_database, _database.GetProfile(name), filter);
        }

        [Fact]
        public void Giving_MovesTheGiversLikeness_AndUsesItUp()
        {
            Profile alice = _database.GetProfile("Alice");
            alice.characteristics["monster"] = "dragon";
            _database.SetProfile("Alice", alice);

            string message = ChateauConsent.ResolveOneToOneSeat(Pending("Alice", "Bob")).ChannelMessage;

            Statuette statuette = Assert.IsType<Statuette>(Assert.Single(_database.GetProfile("Bob").collectibles));
            Assert.Equal("Alice", statuette.subjectName);
            Assert.Equal("dragon", statuette.species);
            Assert.True(statuette.serial > 0);
            Assert.Empty(_database.GetProfile("Alice").collectibles);
            Assert.False(StatuetteCarry.IsCarrying(_database.GetProfile("Alice"), DateTime.UtcNow));
            Assert.True(StatuetteCarry.IsCarrying(_database.GetProfile("Bob"), DateTime.UtcNow));
            Assert.StartsWith("Alice hands Bob a little stone statuette of themself. It's awfully heavy for something that fits in one hand... "
                + "that must be the sentiment! " + StoriedItem.Recognized(statuette.serial) + " Go !work or !volunteer as an artist, and sometimes you'll come away with another of your own to give, "
                + "or wait for the new year when it's made sure everyone has their own likeness in tiny statue form.", message);
        }

        [Fact]
        public void OnlyOneCanBeGiven_HoweverManyOffersAreWaiting()
        {
            PendingCommand first = Pending("Alice", "Bob");
            PendingCommand second = Pending("Alice", "Carol");
            ChateauConsent.ResolveOneToOneSeat(first);

            var outcome = ChateauConsent.ResolveOneToOneSeat(second);

            Assert.Equal("Alice has already given their statuette to someone else.", outcome.ConsenterNote);
            Assert.Empty(_database.GetProfile("Carol").collectibles);
            Assert.Equal("You've already given your statuette away! Go !work or !volunteer as an artist, and sometimes you'll come away with another. "
                + "Otherwise, wait for January 1. New year, new statuettes!", Refusal("Alice", "Carol"));
            Assert.Null(Refusal("Bob", "Alice"));
        }

        [Fact]
        public void AnOffer_HoldsTheStatuette_UntilItIsAnsweredOrLapses()
        {
            PendingCommand offer = Pending("Alice", "Bob");

            Assert.Equal("You're already holding your statuette out to Bob, and you only have the one! "
                + "Wait for their answer, or use !oops to take the offer back first.", Refusal("Alice", "Carol"));
            Assert.NotNull(Refusal("Alice", "Bob"));
            Assert.Null(Refusal("Carol", "Alice"));
            // The offer doesn't stand in its own way.
            Assert.True(_processor.ValidateInteraction("Alice", "Bob", offer.pendingInteraction.identifier).IsValid);

            offer.startTime = DateTime.UtcNow.AddMinutes(-GroupInteractionResolver.PendingMinutesKeep - 1);
            _database.UpdatePendingCommand(offer);
            Assert.Null(Refusal("Alice", "Carol"));

            _database.DeletePendingCommand(offer.Id);
            PendingCommand again = Pending("Alice", "Bob");
            _database.DeletePendingCommand(again.Id);
            Assert.Null(Refusal("Alice", "Carol"));
        }

        [Fact]
        public void TheNewYear_BringsAnother()
        {
            var profile = new Profile();
            Assert.True(StatuetteCarry.IsCarrying(profile, new DateTime(2027, 6, 1)));

            profile.timers[StatuetteCarry.TimerKey] = StatuetteCarry.Given(new DateTime(2027, 12, 31, 23, 59, 0, DateTimeKind.Utc));
            Assert.False(StatuetteCarry.IsCarrying(profile, new DateTime(2027, 12, 31, 23, 59, 59, DateTimeKind.Utc)));
            Assert.True(StatuetteCarry.IsCarrying(profile, new DateTime(2028, 1, 1, 0, 0, 0, DateTimeKind.Utc)));

            profile.timers[StatuetteCarry.TimerKey] = StatuetteCarry.Given(new DateTime(2028, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            Assert.False(StatuetteCarry.IsCarrying(profile, new DateTime(2028, 12, 31, 0, 0, 0, DateTimeKind.Utc)));
        }

        [Fact]
        public void ThereIsNoWayToAsk()
        {
            Assert.IsType<StatuetteProcessor>(InteractionProcessorRegistry.GetProcessor(Give));
            Assert.DoesNotContain("statuette", InteractionProcessorRegistry.GetAllInteractionTypes());
            Assert.Null(PledgeSupport.GetProcessor("statuette"));
            Assert.Equal("give Bob a statuette", PledgeText.Promise(Give, "Bob"));
        }

        [Fact]
        public void GivingAStatuette_KeepsThePledgeToGiveOne()
        {
            var pledge = new Pledge { pledger = "Alice", pledgee = "Bob", interactionType = Give, status = PledgeSupport.Active };

            Assert.True(PledgeSupport.Keeps(new PledgeAct(Give, "Alice", "Bob", "givestatuette|7"), pledge));
            Assert.False(PledgeSupport.Keeps(new PledgeAct(Give, "Bob", "Alice", "givestatuette|7"), pledge));
        }

        [Fact]
        public void ConsentPrompt_AndSelfTarget()
        {
            Assert.Equal("Alice wants Bob to have the single statuette of themself they can carry! "
                + "[b]There is no guarantee they will have another to give before the new year. "
                + "Something tells you it would be unbearable to part with it once in your possession.[/b] "
                + "Do you !consent to keeping it? (or !no)",
                _processor.GetConsentWarning(_database.GetProfile("Alice"), _database.GetProfile("Bob"), KeepsakeProcessor.ComposeIdentifier(Give, 0)));
            Assert.Equal("You're already the best likeness of you there is! Name another resident to give your statuette to.",
                Refusal("Alice", "Alice"));
        }

        [Fact]
        public void Collection_ShowsTheLikenessAndTheNumber()
        {
            Profile bob = _database.GetProfile("Bob");
            bob.collectibles = new List<Collectible>
            {
                new Statuette { serial = 41, subjectName = "Alice", species = "dragon", outfit = "a tuxedo", acquiredAt = DateTime.UtcNow },
                new Statuette { serial = 42, subjectName = "Alice", species = "dragon", outfit = "a tuxedo", acquiredAt = DateTime.UtcNow },
                new Statuette { serial = 43, subjectName = "Carol", acquiredAt = DateTime.UtcNow },
            };

            var result = new StatuetteCollectionSection().Build(_database, bob, null);

            Assert.Equal(2, result.Rows.Count);
            Assert.Contains(ReadoutText.Label("Alice") + ", a dragon in a tuxedo" + ReadoutText.InlineSeparator + "SIN 42, 41", result.Rows);
            Assert.Contains(ReadoutText.Label("Carol") + ReadoutText.InlineSeparator + "SIN 43", result.Rows);
            Assert.Equal("[b]3[/b] statuettes", Assert.Single(result.Holdings));
        }

        [Fact]
        public void Collection_EndsWithWhetherYouStillCarryYours()
        {
            var statuettes = new CollectionFilter { TypeToken = "statuettes" };
            Assert.Equal("No statuettes in your collection yet. It would be rude to ask directly for one, if someone wants you to have it, they will offer themself.\n"
                + Carrying, Collection("Alice", statuettes));

            ChateauConsent.ResolveOneToOneSeat(Pending("Alice", "Bob"));

            Assert.EndsWith("\n" + NotCarrying, Collection("Alice", statuettes));
            Assert.EndsWith("\n" + NotCarrying, Collection("Alice"));
            Assert.EndsWith("\n" + Carrying, Collection("Bob"));
            Assert.DoesNotContain("statuette", Collection("Bob", new CollectionFilter { TypeToken = "hats" }));
            Assert.DoesNotContain("still carrying", Collection("Bob", new CollectionFilter { Subject = "Alice" }));
        }

        [Fact]
        public void HowManySomeoneHolds_IsNotPublic()
        {
            ChateauConsent.ResolveOneToOneSeat(Pending("Alice", "Bob"));
            Profile bob = _database.GetProfile("Bob");

            Assert.Equal("", ChateauBank.BuildCollectionLines(bob, ownAccount: false));
            Assert.Equal("", new StatuetteCollectionSection().DossierCell(bob));
        }

        [Fact]
        public void StatuettesNeverChangeHands()
        {
            CollectionSection section = CollectionSections.ByKeyword("statuettes");
            const string never = "Statuettes only change hands once, when they're given from the one depicted to its intended recipient. Find something else to ask for!";

            var empty = CollectiblePayment.Select(_database.GetProfile("Bob"), section, new List<int>(), null, 1);
            Assert.Equal(CollectiblePayment.NotEnoughText(section), empty.PayerFacingError);
            Assert.Equal(never, empty.ThirdPartyError("Bob"));

            ChateauConsent.ResolveOneToOneSeat(Pending("Alice", "Bob"));
            Profile bob = _database.GetProfile("Bob");
            int serial = bob.collectibles[0].serial;

            var selection = CollectiblePayment.Select(bob, section, new List<int>(), null, 1);
            Assert.Equal("Just thinking of giving away a statuette someone chose to entrust you with has the stone feeling heavy in your hand, "
                + "and you set it back down. Find something else to pay with!", selection.PayerFacingError);
            Assert.Equal(never, selection.ThirdPartyError("Bob"));

            Assert.False(CollectiblePayment.Select(bob, CollectionSections.ByKeyword("hats"), new List<int> { serial }, null, 1).IsValid);
            Assert.False(CollectiblePayment.TryTransfer(_database, section, "Bob", "Carol",
                new List<KeyValuePair<int, bool>> { new KeyValuePair<int, bool>(serial, false) }, out _));
        }

        // ---- Getting another ----

        private static Profile Artist(bool carrying)
        {
            var profile = new Profile { userName = "Alice", displayName = "Alice" };
            if (!carrying) profile.timers[StatuetteCarry.TimerKey] = StatuetteCarry.Given(DateTime.UtcNow);
            return profile;
        }

        private static DutyResult StatuetteChoice()
        {
            return new DutyResult
            {
                rewardList = { { "statuette", new Reward { collectible = "statuette", weight = 1, min = 1, max = 1 } } }
            };
        }

        [Fact]
        public void Duty_HandsOverAnother_EvenToThePoor()
        {
            Profile alice = Artist(carrying: false);
            CurseInstance.SaveAll(alice, new List<CurseInstance> { new CurseInstance { Curse = "poverty" } });

            var payout = DutyRewardSupport.Grant(alice, StatuetteChoice(), "artist", new Random(1), () => throw new Exception("no number needed"), null);

            Assert.Equal("You received [b]a statuette of yourself[/b], ready to give to someone special!\n", payout.Message);
            Assert.Equal(0, payout.Amount);
            Assert.True(StatuetteCarry.IsCarrying(alice, DateTime.UtcNow));
            Assert.Empty(alice.collectibles ?? new List<Collectible>());
            Assert.Equal("", DutyRewardSupport.Grant(alice, StatuetteChoice(), "artist", new Random(1), null, null).Message);
        }

        [Fact]
        public void Event_HandsOverAnother_OnlyToThoseWithoutOne()
        {
            Profile alice = Artist(carrying: false);
            var reward = new EventReward { type = "collectible", key = "statuette" };

            Assert.Equal("[b]a statuette in their own likeness[/b] to give away",
                RandomEventEngine.ApplyEventReward(alice, reward, new Random(1)));
            Assert.Equal("", RandomEventEngine.ApplyEventReward(alice, reward, new Random(1)));
        }

        private static List<Duty> ArtistDuties()
        {
            return new List<Duty>
            {
                new Duty { label = "Portrait" },
                new Duty { label = "Pottery" },
                new Duty { label = "Model", oneIn = 20, dutyResults = { { "Pose", StatuetteChoice() } } },
            };
        }

        private static Dictionary<string, int> Offers(Profile profile, List<Duty> duties)
        {
            var rng = new Random(7);
            return Enumerable.Range(0, 20000)
                .Select(_ => DutyPicker.Pick("artist", duties, () => new List<Duty> { new Duty { label = "Generic" } }, profile, rng, DateTime.UtcNow))
                .GroupBy(d => { Assert.Equal("artist", d.job); return d.label; })
                .ToDictionary(g => g.Key, g => g.Count());
        }

        [Fact]
        public void TheArtistDuty_ComesUpOneTimeInTwenty_AndOnlyWithoutAStatuette()
        {
            Dictionary<string, int> without = Offers(Artist(carrying: false), ArtistDuties());
            Assert.InRange(without["Model"], 850, 1150);
            Assert.InRange(without["Portrait"], 9100, 9900);
            Assert.InRange(without["Pottery"], 9100, 9900);

            Assert.False(Offers(Artist(carrying: true), ArtistDuties()).ContainsKey("Model"));
        }

        [Fact]
        public void AJobWithNothingButARareDuty_FallsBackToTheGenericOnes()
        {
            Dictionary<string, int> offers = Offers(Artist(carrying: false), ArtistDuties().Skip(2).ToList());

            Assert.InRange(offers["Model"], 850, 1150);
            Assert.Equal(20000, offers["Model"] + offers["Generic"]);
        }
    }
}
