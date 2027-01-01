using FChatDicebot.BotCommands.Support;
using FChatDicebot.Model;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    /// <summary>Collectibles handed out by the Chateau, through duties and random events.</summary>
    public class ChateauCollectibleTests
    {
        private int _lastSerial = 90;
        private int ClaimSerial() { return ++_lastSerial; }

        private static List<Profile> Cast()
        {
            return new List<Profile>
            {
                new Profile
                {
                    userName = "Rona NPC", displayName = "Rona", isNpc = true,
                    characteristics = { { "monster", "drider" }, { "attire", "a silk gown" } },
                    tissueSubstances = new List<string> { "saliva", "goo" },
                },
                new Profile { userName = "Gort NPC", displayName = "Gort", isNpc = true },
            };
        }

        private static Profile Resident(params Collectible[] held)
        {
            return new Profile { userName = "Alice", displayName = "Alice", collectibles = held.ToList() };
        }

        private static DutyResult Choice(params Reward[] rewards)
        {
            return new DutyResult
            {
                choiceName = "Choice",
                rewardList = rewards.ToDictionary(r => r.collectible ?? r.currency),
            };
        }

        private static Reward Item(string key, int weight = 1)
        {
            return new Reward { collectible = key, weight = weight, min = 1, max = 1 };
        }

        private static Reward Coin(string currency, int weight = 1, int amount = 5)
        {
            return new Reward { currency = currency, weight = weight, min = amount, max = amount };
        }

        [Fact]
        public void EveryKind_HasAKeyAndANoun()
        {
            Assert.Equal(new[] { "panties", "bra", "socks", "shoes", "hat", "portrait", "autograph", "shedding", "tissue" }
                .Concat(SheddingPiece.All.Select(p => p.Key)), ChateauCollectible.All.Select(c => c.Key));
            Assert.Equal(
                new[] { "a pair of panties", "a bra", "a pair of socks", "a pair of shoes", "a hat", "a portrait of Rona", "an autograph from Rona", "a strand of silk from Rona", "a used tissue from Rona" }
                    .Concat(SheddingPiece.All.Select(p => p.Noun)),
                ChateauCollectible.All.Select(c => ChateauCollectible.Find(
                    c.Key, c.AlwaysOfAnNpc ? "Rona NPC" : null, null, Resident(), Cast, new Random(1)).Noun));
        }

        [Fact]
        public void Duty_GivesOneItem_OwnedByTheChateau()
        {
            Profile alice = Resident();

            var payout = DutyRewardSupport.Grant(alice, Choice(Item("hat")), "adventurer", new Random(1), ClaimSerial, Cast);

            Hat hat = Assert.IsType<Hat>(Assert.Single(alice.collectibles));
            Assert.Equal(91, hat.serial);
            Assert.Equal("Chateau Contract", hat.subjectName);
            Assert.Equal("adventurer", hat.job);
            Assert.Null(hat.pastHolders);
            Assert.Equal(
                "You received [b]a hat[/b] for your collection! The Chateau recognizes it as Storied Item Number 91, magically labeling it [b]SIN 91[/b].\n",
                payout.Message);
        }

        [Fact]
        public void Duty_Collectible_LeavesNothingForAnEmployer()
        {
            var payout = DutyRewardSupport.Grant(Resident(), Choice(Item("hat")), "adventurer", new Random(1), ClaimSerial, Cast);

            Assert.Equal(0, payout.Amount);
            Assert.Null(payout.Currency);
        }

        [Fact]
        public void Duty_ItemAlreadyHeld_AlwaysPaysTheOtherReward()
        {
            for (int seed = 0; seed < 50; seed++)
            {
                Profile alice = Resident(new Hat { serial = 3, subjectName = "Chateau Contract", job = "adventurer" });
                DutyRewardSupport.Grant(alice, Choice(Item("hat", 99), Coin("gems")), "adventurer", new Random(seed), ClaimSerial, Cast);

                Assert.Single(alice.collectibles);
                Assert.Equal(5, alice.currencies["gems"]);
            }
            Assert.Equal(90, _lastSerial);
        }

        public static TheoryData<Collectible> NotTheSameThingFromTheSamePlace() => new TheoryData<Collectible>
        {
            new Shedding { serial = 3, piece = "feather", subjectName = "Bob" },
            new Shedding { serial = 3, piece = "feather", subjectName = "Rona NPC" },
            new Shedding { serial = 3, piece = "feather", subjectName = "Chateau Contract" },
            new Shedding { serial = 3, piece = "feather", subjectName = "Chateau Contract", job = "gardener" },
            new Shedding { serial = 3, piece = "scale", subjectName = "Chateau Contract", job = "adventurer" },
            new Hat { serial = 3, subjectName = "Chateau Contract", job = "adventurer" },
        };

        [Theory]
        [MemberData(nameof(NotTheSameThingFromTheSamePlace))]
        public void Duty_IsOnlyBlockedByTheSameThingFromTheSameJob(Collectible held)
        {
            Profile alice = Resident(held);

            for (int i = 0; i < 2; i++)
            {
                DutyRewardSupport.Grant(alice, Choice(Item("feather")), "adventurer", new Random(1), ClaimSerial, Cast);
            }

            Assert.Equal(2, alice.collectibles.Count);
        }

        [Fact]
        public void GivingItAway_LetsTheJobHandOutAnother()
        {
            Profile alice = Resident();
            DutyRewardSupport.Grant(alice, Choice(Item("hat")), "adventurer", new Random(1), ClaimSerial, Cast);
            alice.collectibles.Clear();
            DutyRewardSupport.Grant(alice, Choice(Item("hat")), "adventurer", new Random(1), ClaimSerial, Cast);

            Assert.Equal(92, Assert.Single(alice.collectibles).serial);
        }

        [Fact]
        public void Shedding_FromAnNpc_IsWhateverTheirSpeciesSheds()
        {
            Profile alice = Resident();

            var payout = DutyRewardSupport.Grant(alice, Choice(From("shedding", "Rona NPC")), "adventurer", new Random(1), ClaimSerial, Cast);

            var shedding = Assert.IsType<Shedding>(Assert.Single(alice.collectibles));
            Assert.Equal("strand of silk", shedding.piece);
            Assert.Equal("drider", shedding.species);
            Assert.Null(shedding.job);
            Assert.Equal(
                "You received [b]a strand of silk from Rona[/b] for your collection! The Chateau recognizes it as Storied Item Number 91, magically labeling it [b]SIN 91[/b].\n",
                payout.Message);
        }

        [Fact]
        public void Duty_PovertyCurse_TakesTheItem_WithoutUsingANumber()
        {
            Profile alice = Resident();
            CurseInstance.SaveAll(alice, new List<CurseInstance> { new CurseInstance { Curse = "poverty" } });

            var payout = DutyRewardSupport.Grant(alice, Choice(Item("socks")), "adventurer", new Random(1), ClaimSerial, Cast);

            Assert.Empty(alice.collectibles);
            Assert.Equal(90, _lastSerial);
            Assert.Equal(
                "You would have received [b]a pair of socks[/b], but your poverty curse makes it vanish in a poof of smoke before you can claim it.\n",
                payout.Message);
        }

        [Fact]
        public void Duty_Currency_PaysAndReportsAsBefore()
        {
            Profile alice = Resident();
            alice.currencies["gems"] = 2;

            var payout = DutyRewardSupport.Grant(alice, Choice(Coin("gems")), "adventurer", new Random(1), ClaimSerial, Cast);

            Assert.Equal("You received [b]5 gems[/b]!\n", payout.Message);
            Assert.Equal(7, alice.currencies["gems"]);
            Assert.Equal("gems", payout.Currency);
            Assert.Equal(5, payout.Amount);
        }

        [Fact]
        public void Duty_PovertyCurse_StillReportsTheCurrencyForTheEmployer()
        {
            Profile alice = Resident();
            CurseInstance.SaveAll(alice, new List<CurseInstance> { new CurseInstance { Curse = "poverty" } });

            var payout = DutyRewardSupport.Grant(alice, Choice(Coin("gems")), "adventurer", new Random(1), ClaimSerial, Cast);

            Assert.False(alice.currencies.ContainsKey("gems"));
            Assert.Equal(5, payout.Amount);
        }

        [Fact]
        public void Duty_NoRewards_OrAnUnknownItem_PaysNothing()
        {
            Assert.Equal("", DutyRewardSupport.Grant(Resident(), Choice(), "adventurer", new Random(1), ClaimSerial, Cast).Message);
            Assert.Equal("", DutyRewardSupport.Grant(Resident(), Choice(Item("cape")), "adventurer", new Random(1), ClaimSerial, Cast).Message);
        }

        [Fact]
        public void Roll_FollowsTheWeights()
        {
            var rng = new Random(7);
            Reward[] rewards = { Coin("gems", 1), Coin("rings", 1), Coin("eggs", 2) };

            var counts = Enumerable.Range(0, 8000)
                .GroupBy(_ => DutyRewardSupport.Roll(Resident(), rewards, "adventurer", rng, Cast).currency)
                .ToDictionary(g => g.Key, g => g.Count());

            Assert.InRange(counts["gems"], 1800, 2200);
            Assert.InRange(counts["rings"], 1800, 2200);
            Assert.InRange(counts["eggs"], 3750, 4250);
        }

        [Fact]
        public void Event_GivesAnItemOnce()
        {
            Profile alice = Resident();
            var reward = new EventReward { type = "collectible", key = "hat" };

            Assert.Equal("[b]a hat (SIN 91)[/b]",
                RandomEventEngine.ApplyEventReward(alice, reward, new Random(1), null, ClaimSerial, Cast));
            Assert.Equal("", RandomEventEngine.ApplyEventReward(alice, reward, new Random(1), null, ClaimSerial, Cast));

            Assert.Equal("Chateau Contract", Assert.Single(alice.collectibles).subjectName);
            Assert.Equal(91, _lastSerial);
        }

        [Fact]
        public void Event_EachWinnerIsCheckedSeparately_AndHoldersKeepTheOtherReward()
        {
            var profiles = new Dictionary<string, Profile>
            {
                { "Alice", new Profile { userName = "Alice" } },
                { "Bob", new Profile { userName = "Bob", collectibles = new List<Collectible> { new Hat { serial = 3, subjectName = "Chateau Contract" } } } },
            };
            var engine = new RandomEventEngine(
                name => profiles[name], (name, p) => profiles[name] = p,
                (name, key, amount) => profiles[name].currencies[key] = amount,
                category => new string[0], new Random(1), null, ClaimSerial, Cast);
            var ev = new RandomEvent
            {
                label = "test", weight = 1, announceText = "Hats!",
                responseType = RandomEventEngine.ResponseTypeNone, responseWindowSeconds = 60,
                winnerRule = RandomEventEngine.WinnerRuleAllInWindow,
                outcomes = new List<EventOutcome>
                {
                    new EventOutcome
                    {
                        weight = 1, resultText = "Hats rain down.",
                        rewards = new List<EventReward>
                        {
                            new EventReward { type = "collectible", key = "hat" },
                            new EventReward { type = "currency", key = "gems", min = 2, max = 2 },
                        }
                    }
                }
            };
            var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            engine.ForceOpen("ch", ev, start);
            engine.HandleRandom("ch", "Alice", "", start);
            engine.HandleRandom("ch", "Bob", "", start);

            string text = engine.Tick("ch", start.AddSeconds(61), () => new List<RandomEvent>())[0];

            Assert.Contains("[user]Alice[/user] receives [b]a hat (SIN 91)[/b] and [b]2 gems[/b]!", text);
            Assert.Contains("[user]Bob[/user] receives [b]2 gems[/b]!", text);
            Assert.Single(profiles["Alice"].collectibles);
            Assert.Single(profiles["Bob"].collectibles);
        }

        [Fact]
        public void Reward_ReadsBothShapes_AndCurrencyRewardsAreStoredAsBefore()
        {
            var item = BsonSerializer.Deserialize<Reward>(
                new BsonDocument { { "collectible", "hat" }, { "weight", 10 }, { "min", 1 }, { "max", 1 } });

            Assert.Equal("hat", item.collectible);
            Assert.Null(item.currency);
            Assert.False(Coin("gems").ToBsonDocument().Contains("collectible"));
        }

        // -------------------------------------------------------------------
        // NPCs
        // -------------------------------------------------------------------

        private static Reward From(string key, string npc)
        {
            return new Reward { collectible = key, npc = npc, weight = 1, min = 1, max = 1 };
        }

        [Fact]
        public void Portrait_OfANamedNpc_CopiesTheirLook()
        {
            Profile alice = Resident();

            var payout = DutyRewardSupport.Grant(alice, Choice(From("portrait", "Rona NPC")), "adventurer", new Random(1), ClaimSerial, Cast);

            var portrait = Assert.IsType<Portrait>(Assert.Single(alice.collectibles));
            Assert.Equal("Rona NPC", portrait.subjectName);
            Assert.Equal("a drider in a silk gown", portrait.Description);
            Assert.Equal(
                "You received [b]a portrait of Rona[/b] for your collection! The Chateau recognizes it as Storied Item Number 91, magically labeling it [b]SIN 91[/b].\n",
                payout.Message);
        }

        [Fact]
        public void Autograph_FromAnNpc_CarriesOneOfTheirLines()
        {
            var lines = new HashSet<string>();
            for (int seed = 0; seed < 30; seed++)
            {
                Profile alice = Resident();
                var payout = DutyRewardSupport.Grant(alice, Choice(From("autograph", "Rona NPC")), "adventurer", new Random(seed), () => 91,
                    () => Cast().Select(n => { n.autographLines = new List<string> { "First", "Second" }; return n; }).ToList());

                lines.Add(Assert.IsType<Autograph>(Assert.Single(alice.collectibles)).line);
                Assert.Equal(
                    "You received [b]an autograph from Rona[/b] for your collection! The Chateau recognizes it as Storied Item Number 91, magically labeling it [b]SIN 91[/b].\n",
                    payout.Message);
            }
            Assert.Equal(new[] { "First", "Second" }, lines.OrderBy(l => l));
        }

        [Fact]
        public void AnNpcsLine_CanCarryTheDate()
        {
            var rona = new Profile { autographLines = new List<string> { "[color=blue]{date}, just as I foresaw[/color]" } };

            Assert.Equal("[color=blue]December 31, 2026, just as I foresaw[/color]",
                Autograph.FromNpc(rona, new Random(1), new DateTime(2026, 12, 31)).line);
            Assert.Null(Autograph.FromNpc(new Profile(), new Random(1), DateTime.UtcNow).line);
        }

        [Fact]
        public void Portraits_LeftOpen_CollectTheWholeCastThenStop()
        {
            Profile alice = Resident(new Portrait { serial = 3, subjectName = "Bob" });

            for (int i = 0; i < 5; i++)
            {
                DutyRewardSupport.Grant(alice, Choice(Item("portrait")), "adventurer", new Random(i), ClaimSerial, Cast);
            }

            Assert.Equal(new[] { "Bob", "Gort NPC", "Rona NPC" }, alice.collectibles.Select(c => c.subjectName).OrderBy(n => n));
        }

        [Fact]
        public void Tissues_HoldOneOfTheNpcsSubstances_AndSkipAnNpcWithNone()
        {
            var substances = new HashSet<string>();
            for (int seed = 0; seed < 30; seed++)
            {
                Profile alice = Resident(new UsedTissue { serial = 3, subjectName = "Bob", substance = "goo" });
                for (int i = 0; i < 3; i++)
                {
                    DutyRewardSupport.Grant(alice, Choice(Item("tissue")), "adventurer", new Random(seed), ClaimSerial, Cast);
                }

                // Gort has no substances, and Rona only gives one, so three tries hand out one tissue.
                Assert.Equal(2, alice.collectibles.Count);
                Assert.Equal("Rona NPC", alice.collectibles[1].subjectName);
                substances.Add(((UsedTissue)alice.collectibles[1]).substance);
            }
            Assert.Equal(new[] { "goo", "saliva" }, substances.OrderBy(s => s));
        }

        [Fact]
        public void Clothing_FromAnNpc_IsOnlyBlockedByOneOfTheirs()
        {
            Profile alice = Resident(new Hat { serial = 3, subjectName = "Bob" });
            var reward = new EventReward { type = "collectible", key = "hat", npc = "Rona NPC" };

            Assert.Equal("[b]a hat from Rona (SIN 91)[/b]",
                RandomEventEngine.ApplyEventReward(alice, reward, new Random(1), null, ClaimSerial, Cast));
            Assert.Equal("", RandomEventEngine.ApplyEventReward(alice, reward, new Random(1), null, ClaimSerial, Cast));
        }

        [Fact]
        public void AnUnknownNpc_PaysTheOtherReward()
        {
            Profile alice = Resident();

            DutyRewardSupport.Grant(alice, Choice(From("portrait", "Nobody NPC"), Coin("gems")), "adventurer", new Random(1), ClaimSerial, Cast);

            Assert.Empty(alice.collectibles);
            Assert.Equal(5, alice.currencies["gems"]);
        }
    }
}
