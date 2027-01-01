using FChatDicebot.BotCommands;
using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors;
using FChatDicebot.InteractionProcessors.StatusEffectContributors;
using FChatDicebot.Model;
using FChatDicebot.Tests.Builders;
using FChatDicebot.Tests.Fixtures;
using MongoDB.Bson;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;
using Xunit.Abstractions;

namespace FChatDicebot.Tests.Integration
{
    /// <summary>
    /// The pledge commands and the consent path together: making, matching, settling, releasing and
    /// reminding, plus the whole composed message when everything lands on one interaction.
    /// </summary>
    [Collection("Database")]
    public class PledgeReworkTests : IDisposable
    {
        private readonly TestDatabaseFixture _fixture;
        private readonly IChateauDatabase _database;
        private readonly BotCommandController _controller;
        private readonly ITestOutputHelper _output;

        public PledgeReworkTests(TestDatabaseFixture fixture, ITestOutputHelper output)
        {
            _output = output;
            _fixture = fixture;
            _fixture.Reset();
            _database = _fixture.Database;
            _controller = new BotCommandController(null);
            Effects(fire: false);

            foreach (string name in new[] { "Alice", "Bob", "Carol" })
            {
                new ProfileBuilder().WithUserName(name).WithDisplayName(name).WithCurrency("gold", 500).BuildAndSave(_database);
            }
            Seed("substance", "cake", "pie", "milk");
            Seed("bodypart", "neck");
            Seed("bond", "marriage", "disciple");
            Seed("currency", "gold", "silver");
        }

        public void Dispose()
        {
            StatusEffectRegistry.Clear();
            PostInteractionEffectRegistry.Clear();
            _fixture.Reset();
        }

        // ---- Making ----

        [Theory]
        [InlineData("[user]Bob[/user] feed cake", "Alice has pledged to feed Bob (cake) when the time is right.")]
        [InlineData("[user]Bob[/user] feed", "Alice has pledged to feed Bob when the time is right.")]
        [InlineData("cake feed [user]Bob[/user]", "Alice has pledged to feed Bob (cake) when the time is right.")]
        [InlineData("[user]Bob[/user] feed milk", "Alice has pledged to feed Bob (milk) when the time is right.")]
        [InlineData("[user]Bob[/user] milk feed", "Alice has pledged to feed Bob (milk) when the time is right.")]
        [InlineData("[user]Bob[/user] milk", "Alice has pledged to milk Bob when the time is right.")]
        [InlineData("gold 100 pay [user]Bob[/user]", "Alice has pledged to pay Bob (100 gold) when the time is right.")]
        [InlineData("[user]Bob[/user] pay 100 gold", "Alice has pledged to pay Bob (100 gold) when the time is right.")]
        [InlineData("[user]Bob[/user] pay gold", "Alice has pledged to pay Bob (gold) when the time is right.")]
        [InlineData("[user]Bob[/user] pay", "Alice has pledged to pay Bob when the time is right.")]
        [InlineData("[user]Bob[/user] climax", "Alice has pledged to make Bob climax when the time is right.")]
        [InlineData("[user]Bob[/user] letdrink", "Alice has pledged to let Bob drink from them when the time is right.")]
        public void Pledge_Announces(string input, string expected)
        {
            var reply = Pledge("Alice", input);

            Assert.Null(reply.PrivateMessage);
            Assert.StartsWith(expected, reply.ChannelMessage);
            Assert.Contains("Made A Promise", reply.ChannelMessage);
            Assert.Equal(1, Count("Alice", "pledgesactive"));
        }

        [Theory]
        [InlineData("[user]Alice[/user] feed", "A pledge is a promise to someone else!")]
        [InlineData("[user]Bob[/user] feed caek", "Use \"!category substance\"")]
        [InlineData("[user]Bob[/user] rename \"Bobby Two\"", "That detail can't be pledged ahead of time.")]
        [InlineData("[user]Bob[/user] corrupt 5", "That detail can't be pledged ahead of time.")]
        [InlineData("[user]Bob[/user] breed random", "That detail can't be pledged ahead of time.")]
        [InlineData("[user]Bob[/user] pay 100", "Name a currency to go with that amount")]
        [InlineData("[user]Bob[/user] pay 0 gold", "has to be for more than nothing!")]
        [InlineData("[user]Bob[/user] pay -5 gold", "has to be for more than nothing!")]
        [InlineData("[user]Bob[/user] pay 3 bottles", "That detail can't be pledged ahead of time.")]
        [InlineData("[user]Bob[/user] pay 5 glod", "Use \"!category currency\"")]
        [InlineData("[user]Bob[/user] paymentreceive", "doesn't exist")]
        [InlineData("[user]Bob[/user] kiss", "Casual interactions aren't significant enough")]
        [InlineData("[user]Bob[/user] cuddel", "doesn't exist")]
        [InlineData("[user]Bob[/user]", "Please specify which interaction type")]
        public void Pledge_Refuses(string input, string expected)
        {
            var reply = Pledge("Alice", input);

            Assert.Null(reply.ChannelMessage);
            Assert.Contains(expected, reply.PrivateMessage);
            Assert.Empty(_database.GetAllPledges());
        }

        [Theory]
        [InlineData("feed cake", "feed pie", "You already have an outstanding pledge to feed Bob (cake).")]
        [InlineData("feed cake", "feed", "You already have an outstanding pledge to feed Bob (cake).")]
        [InlineData("feed", "feed cake", "You already have an outstanding pledge to feed Bob.")]
        [InlineData("pay 5 gold", "pay silver", "You already have an outstanding pledge to pay Bob (5 gold).")]
        public void Pledge_OverlapIsBlocked(string first, string second, string expected)
        {
            Pledge("Alice", "[user]Bob[/user] " + first);

            Assert.StartsWith(expected, Pledge("Alice", "[user]Bob[/user] " + second).PrivateMessage);
            Assert.Single(_database.GetAllPledges());
        }

        [Fact]
        public void Pledge_DifferentPersonKindOrDirection_IsNotAnOverlap()
        {
            Assert.NotNull(Pledge("Alice", "[user]Bob[/user] feed").ChannelMessage);
            Assert.NotNull(Pledge("Alice", "[user]Carol[/user] feed").ChannelMessage);
            Assert.NotNull(Pledge("Alice", "[user]Bob[/user] mark neck").ChannelMessage);
            Assert.NotNull(Pledge("Alice", "[user]Bob[/user] drinkfrom").ChannelMessage);
            Assert.NotNull(Pledge("Alice", "[user]Bob[/user] letdrink").ChannelMessage);
            Assert.NotNull(Pledge("Bob", "[user]Alice[/user] feed").ChannelMessage);
        }

        [Theory]
        [InlineData("pledge", "bob feed cake", "cake")]
        [InlineData("fulfill", "bob mark neck", "neck")]
        [InlineData("pledge", "bob pay 100 gold", "gold")]
        [InlineData("releasepledge", "bob pay", "pay")]
        public void BareNames_DoNotMistakeSpecificsForResidents(string command, string input, string specific)
        {
            var method = typeof(BotCommandController).GetMethod("GetNonNameArgumentTerms",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            string[] raw = input.Split(' ');
            var arguments = (IEnumerable<string>)method.Invoke(_controller, new object[] { _controller.FindCommandByName(command), raw });

            var resolution = RecipientResolver.Resolve(raw, arguments, new[] { new ProfileName { userName = "Bob", displayName = "Bob" } });

            Assert.Contains(specific, arguments);
            Assert.False(resolution.IsAmbiguous);
            Assert.Equal("Bob", resolution.ResolvedName);
            Assert.Contains("[user]Bob[/user]", resolution.Terms);
        }

        // ---- Fulfilling ----

        [Theory]
        [InlineData("cake", "[user]Bob[/user] feed", "feed", "[user]Bob[/user] cake")]
        [InlineData("cake", "[user]Bob[/user] feed cake", "feed", "[user]Bob[/user] cake")]
        [InlineData(null, "[user]Bob[/user] feed pie", "feed", "[user]Bob[/user] pie")]
        [InlineData(null, "[user]Bob[/user] feed", "feed", "[user]Bob[/user]")]
        public void Fulfill_HandsOffToTheRealCommand(string pledged, string typed, string command, string terms)
        {
            Given("Alice", "Bob", "feed", pledged, daysAgo: 1);

            var plan = PledgeActions.PlanFulfillment(_database, _controller, "Alice", typed.Split(' '));

            Assert.Null(plan.Error);
            Assert.Equal(command, plan.CommandName);
            Assert.Equal(terms, string.Join(" ", plan.RawTerms));
            Assert.NotNull(_controller.FindCommandByName(plan.CommandName));
        }

        [Fact]
        public void Fulfill_WrongDetail_IsRefused()
        {
            Given("Alice", "Bob", "feed", "cake", daysAgo: 1);

            var plan = PledgeActions.PlanFulfillment(_database, _controller, "Alice", "[user]Bob[/user] feed pie".Split(' '));

            Assert.Equal("Your pledge to feed Bob was for cake, so that's what it will take to fulfill it!", plan.Error);
        }

        [Fact]
        public void Fulfill_Payment_PaysWhatIsStillOwed()
        {
            var pledge = Given("Alice", "Bob", "pay", "gold", daysAgo: 1, amount: 100);
            pledge.amountPaid = 40;
            _database.UpdatePledge(pledge);

            var plan = PledgeActions.PlanFulfillment(_database, _controller, "Alice", "[user]Bob[/user] pay".Split(' '));

            Assert.Equal("pay", plan.CommandName);
            Assert.Equal("[user]Bob[/user] 60 gold", string.Join(" ", plan.RawTerms));
        }

        [Theory]
        [InlineData("cake", "cake", true)]
        [InlineData("cake", "pie", false)]
        [InlineData(null, "pie", true)]
        public void DoingTheThing_KeepsAMatchingPledge(string pledged, string fed, bool kept)
        {
            Given("Alice", "Bob", "feed", pledged, daysAgo: 3);

            string message = Consent("feed", "Alice", "Bob", fed);

            Assert.Equal(kept, message.Contains("\n\nThis has fulfilled the pledge Alice made 3 days ago!"));
            Assert.Equal(kept ? 0 : 1, Count("Alice", "pledgesactive"));
            Assert.Equal(kept ? 1 : 0, Count("Alice", "pledgesfulfilled"));
        }

        [Fact]
        public void SameDay_ClearsWithoutHonor()
        {
            Given("Alice", "Bob", "feed", null, daysAgo: 0);

            string message = Consent("feed", "Alice", "Bob", "cake");

            Assert.Contains("\n\nThis fulfills your pledge, technically, but no honor is recognized for same day fulfillment.", message);
            Assert.Equal(0, Count("Alice", "pledgesactive"));
            Assert.Equal(0, Count("Alice", "pledgesfulfilled"));
        }

        [Theory]
        [InlineData(23, 59, true)]
        [InlineData(0, 1, false)]
        public void HonorFollowsTheChateauDay(int hour, int minute, bool honored)
        {
            var day = new DateTime(2026, 3, 10, 0, 0, 0, DateTimeKind.Utc);
            var pledge = Given("Alice", "Bob", "feed", null, daysAgo: 0);
            pledge.pledgeTime = day.AddHours(hour).AddMinutes(minute);
            _database.UpdatePledge(pledge);
            DateTime now = honored ? day.AddDays(1).AddMinutes(1) : day.AddHours(23).AddMinutes(59);

            PledgeSupport.SettleFor(_database, Act("feed", "Alice", "Bob", "cake"), now);

            Assert.Equal(honored, _database.GetPledge(pledge.Id).pledgeHonored);
        }

        [Fact]
        public void FailedConsent_LeavesThePledge()
        {
            Given("Alice", "Bob", "pay", null, daysAgo: 1);

            Assert.Equal(string.Empty, Consent("paymentGive", "Alice", "Bob", "gold", 9999));

            Assert.Equal(1, _database.GetAllPledges().Count(p => p.IsActive));
        }

        [Theory]
        // pledge type, act, who starts it, whether it keeps Alice's pledge to Bob
        [InlineData("climaxfor", "climax", "Bob", true)]
        [InlineData("climaxfor", "climaxfor", "Bob", false)]
        [InlineData("climaxfor", "climax", "Alice", false)]
        [InlineData("drinkfrom", "letdrink", "Bob", true)]
        [InlineData("letdrink", "drinkfrom", "Bob", true)]
        [InlineData("letdrink", "drinkfrom", "Alice", false)]
        [InlineData("panties", "givepanties", "Bob", true)]
        [InlineData("givesocks", "socks", "Bob", true)]
        [InlineData("corrupt", "purify", "Alice", false)]
        [InlineData("corrupt", "purify", "Bob", false)]
        [InlineData("feed", "feed", "Bob", false)]
        public void PairedCommands_MatchByWhoDoesWhat(string pledged, string act, string starter, bool keeps)
        {
            var pledge = Given("Alice", "Bob", pledged, null, daysAgo: 1);
            string other = starter == "Alice" ? "Bob" : "Alice";

            Assert.Equal(keeps, PledgeSupport.Keeps(new PledgeAct(act, starter, other, "milk"), pledge));
        }

        [Theory]
        [InlineData("marriage", true)]
        [InlineData("disciple", false)]
        public void Bonds_CountFromEitherSideOnlyWhenTheyReadTheSame(string bond, bool keeps)
        {
            var pledge = Given("Alice", "Bob", "bond", null, daysAgo: 1);

            Assert.True(PledgeSupport.Keeps(new PledgeAct("bond", "Alice", "Bob", bond), pledge));
            Assert.Equal(keeps, PledgeSupport.Keeps(new PledgeAct("bond", "Bob", "Alice", bond), pledge));
        }

        [Fact]
        public void OneInteraction_SettlesOnePledgeForEachPerson()
        {
            Given("Alice", "Bob", "bond", "marriage", daysAgo: 2);
            Given("Bob", "Alice", "bond", null, daysAgo: 5);

            string message = Consent("bond", "Alice", "Bob", "marriage");

            Assert.Contains("\n\nThis has fulfilled the pledge Alice made 2 days ago!\nThis has fulfilled the pledge Bob made 5 days ago!", message);
            AssertBalancedTags(message);
        }

        [Fact]
        public void OlderOverlaps_SettleOldestFirst()
        {
            Given("Alice", "Bob", "feed", null, daysAgo: 2);
            var oldest = Given("Alice", "Bob", "feed", null, daysAgo: 9);

            Consent("feed", "Alice", "Bob", "cake");

            Assert.Equal(PledgeSupport.Fulfilled, _database.GetPledge(oldest.Id).status);
            Assert.Equal(1, Count("Alice", "pledgesactive"));
        }

        // ---- Payments ----

        [Fact]
        public void PartialPayments_ReduceWhatIsOwedThenFulfill()
        {
            Given("Alice", "Bob", "pay", "gold", daysAgo: 1, amount: 100);

            string first = Consent("paymentGive", "Alice", "Bob", "gold", 40);
            Assert.Contains("\n\nAlice only needs to pay Bob 60 more gold to fulfill their pledge!", first);
            Assert.Equal(1, Count("Alice", "pledgesactive"));

            // Bob billing for part of it counts too.
            string second = Consent("paymentReceive", "Bob", "Alice", "gold", -50);
            Assert.Contains("Alice only needs to pay Bob 10 more gold", second);

            string third = Consent("paymentGive", "Alice", "Bob", "gold", 25);
            Assert.Contains("This has fulfilled the pledge Alice made 1 day ago!", third);
            Assert.Equal(1, Count("Alice", "pledgesfulfilled"));
            Assert.Equal(0, Count("Alice", "pledgesactive"));
        }

        [Theory]
        [InlineData("gold", 100, "gold", 100, true)]
        [InlineData("gold", 100, "silver", 100, false)]
        [InlineData("gold", null, "gold", 1, true)]
        [InlineData("gold", null, "silver", 1, false)]
        [InlineData(null, null, "silver", 1, true)]
        [InlineData(null, null, "panties", 1, true)]
        [InlineData("gold", null, "panties", 1, false)]
        public void Payments_MatchOnCurrency(string pledged, int? amount, string paid, int paidAmount, bool settled)
        {
            var pledge = Given("Alice", "Bob", "pay", pledged, daysAgo: 1, amount: amount);
            var act = Act("paymentGive", "Alice", "Bob", paid, paidAmount);

            PledgeSupport.SettleFor(_database, act, DateTime.UtcNow);

            Assert.Equal(settled, !_database.GetPledge(pledge.Id).IsActive);
        }

        [Fact]
        public void PaymentFinishedOnALaterDay_CountsTowardHonorEvenIfPartWasPaidTheSameDay()
        {
            var pledge = Given("Alice", "Bob", "pay", "gold", daysAgo: 0, amount: 10);

            PledgeSupport.SettleFor(_database, Act("paymentGive", "Alice", "Bob", "gold", 9), DateTime.UtcNow);
            PledgeSupport.SettleFor(_database, Act("paymentGive", "Alice", "Bob", "gold", 1), DateTime.UtcNow.AddDays(1));

            Assert.True(_database.GetPledge(pledge.Id).pledgeHonored);
        }

        // ---- Consent prompts ----

        [Fact]
        public void ConsentPrompt_NotesThePledge_OnlyWhenItWouldBeKept()
        {
            Given("Alice", "Bob", "feed", "cake", daysAgo: 3);
            Given("Alice", "Bob", "pay", "gold", daysAgo: 2, amount: 100);
            Given("Alice", "Bob", "climaxfor", null, daysAgo: 4);
            var alice = _database.GetProfile("Alice");
            var bob = _database.GetProfile("Bob");
            var feed = InteractionProcessorRegistry.GetProcessor("feed");
            var climax = (InteractionProcessors.Involved.ClimaxforProcessor)InteractionProcessorRegistry.GetProcessor("climax");

            Assert.EndsWith("\n\n[sub]This is fulfilling a pledge made 3 days ago.[/sub]", feed.GetConsentWarning(alice, bob, "cake"));
            Assert.DoesNotContain("pledge", feed.GetConsentWarning(alice, bob, "pie"));
            Assert.DoesNotContain("pledge", feed.GetConsentWarning(bob, alice, "cake"));
            Assert.EndsWith("made 2 days ago.[/sub]", InteractionProcessorRegistry.GetProcessor("paymentGive").GetConsentWarning(alice, bob, "100 gold"));
            Assert.EndsWith("made 2 days ago.[/sub]", InteractionProcessorRegistry.GetProcessor("paymentReceive").GetConsentWarning(bob, alice, "100 gold"));
            Assert.EndsWith("made 4 days ago.[/sub]", climax.GetConsentWarning(bob, alice, "climax|0", "climax"));
            Assert.DoesNotContain("pledge", climax.GetConsentWarning(alice, bob, "climax|0", "climax"));
        }

        // ---- Releasing and abandoning ----

        [Fact]
        public void Release_ByThePromisedPerson_TouchesOnlyTheOutstandingCount()
        {
            Given("Alice", "Bob", "feed", "cake", daysAgo: 1);

            var reply = PledgeActions.Release(_database, _controller, "Bob", "[user]Alice[/user] feed".Split(' '));

            Assert.Equal("Bob has released Alice from their pledge to feed Bob (cake). No hard feelings, and no mark against their honor!", reply.ChannelMessage);
            Assert.Equal(PledgeSupport.Released, _database.GetAllPledges().Single().status);
            Assert.Equal(0, Count("Alice", "pledgesactive"));
            Assert.Equal(0, Count("Alice", "pledgesfulfilled"));
            Assert.Equal(0, Count("Alice", "pledgesabandoned"));
        }

        [Theory]
        [InlineData("Alice", "[user]Bob[/user] feed", "Bob doesn't have an active pledge to feed you. Use !pledges to see what you've been promised.")]
        [InlineData("Carol", "[user]Alice[/user] feed", "Alice doesn't have an active pledge to feed you. Use !pledges to see what you've been promised.")]
        [InlineData("Bob", "[user]Alice[/user]", "Please specify which pledged interaction you want to release them from. Usage: !releasepledge [noparse][user]NameInUserTag[/user][/noparse] interactiontype")]
        public void Release_AnyoneElse_IsRefused(string who, string input, string expected)
        {
            Given("Alice", "Bob", "feed", "cake", daysAgo: 1);

            Assert.Equal(expected, PledgeActions.Release(_database, _controller, who, input.Split(' ')).PrivateMessage);
            Assert.True(_database.GetAllPledges().Single().IsActive);
        }

        [Fact]
        public void Abandon_WarnsThenRecords()
        {
            Given("Alice", "Bob", "feed", "cake", daysAgo: 1);
            string[] input = "[user]Bob[/user] feed".Split(' ');

            Assert.StartsWith("Abandoning an active pledge", PledgeActions.Abandon(_database, _controller, "Alice", input).PrivateMessage);
            Assert.Equal(1, Count("Alice", "pledgesactive"));

            Assert.StartsWith("Alice has abandoned their pledge to feed Bob (cake).", PledgeActions.Abandon(_database, _controller, "Alice", input).PrivateMessage);
            Assert.Equal(0, Count("Alice", "pledgesactive"));
            Assert.Equal(1, Count("Alice", "pledgesabandoned"));
        }

        // ---- Reminders ----

        [Theory]
        [InlineData("cuddle", "Carol", 0.04, true)]
        [InlineData("cuddle", "Carol", 0.06, false)]
        [InlineData("feed", "Carol", 0.19, true)]
        [InlineData("cuddle", "Bob", 0.19, true)]
        [InlineData("cuddle", "Bob", 0.21, false)]
        public void Reminder_Chances(string act, string with, double roll, bool fires)
        {
            Given("Alice", "Bob", "feed", "cake", daysAgo: 1);

            var lines = Remind(new RollRandom(roll, 0), "Alice", with, act);

            Assert.Equal(fires ? 1 : 0, lines.Count);
        }

        [Theory]
        [InlineData(0, "Alice remembers they made a pledge to feed Bob (cake).")]
        [InlineData(1, "Alice still has that pledge to feed Bob (cake).")]
        [InlineData(2, "Alice did not forget they also pledged to feed Bob (cake).")]
        [InlineData(3, "That reminds Alice, they still have a pledge to feed Bob (cake).")]
        public void Reminder_Lines(int pick, string expected)
        {
            Given("Alice", "Bob", "feed", "cake", daysAgo: 1);
            var pledge = _database.GetAllPledges().Single();

            Assert.Equal(expected, PledgeText.Reminders(pledge, "Alice", "Bob", relevant: true)[pick]);
            Assert.Equal(2, PledgeText.Reminders(pledge, "Alice", "Bob", relevant: false).Length);
        }

        [Fact]
        public void Reminder_NotOnTheDayItWasMade_NotForThePledgee_NotForTheOneBeingKept()
        {
            Given("Alice", "Bob", "feed", null, daysAgo: 0);
            Assert.Empty(Remind(new RollRandom(0, 0), "Alice", "Bob", "cuddle"));

            Given("Alice", "Bob", "mark", "neck", daysAgo: 2);
            Assert.Empty(Remind(new RollRandom(0, 0), "Bob", "Carol", "cuddle"));
            Assert.Empty(Remind(new RollRandom(0, 0), "Alice", "Bob", "mark", "neck"));
        }

        [Fact]
        public void Reminder_OnePerPerson_RelevantPledgeFirst()
        {
            Given("Alice", "Carol", "mark", "neck", daysAgo: 8);
            Given("Alice", "Bob", "feed", "cake", daysAgo: 2);
            Given("Bob", "Alice", "feed", "pie", daysAgo: 2);

            var lines = Remind(new RollRandom(0, 0), "Alice", "Bob", "cuddle");

            Assert.Equal(new[]
            {
                "Alice remembers they made a pledge to feed Bob (cake).",
                "Bob remembers they made a pledge to feed Alice (pie).",
            }, lines);
        }

        // ---- Readouts ----

        [Fact]
        public void DossierAndStatistics_CountPledgesOnRecord()
        {
            Given("Alice", "Bob", "feed", null, daysAgo: 1);
            Consent("feed", "Alice", "Bob", "cake");
            Given("Alice", "Bob", "feed", null, daysAgo: 0);
            Given("Alice", "Bob", "mark", null, daysAgo: 0);

            string dossier = Dossier("Alice");
            Assert.Contains("[b]2[/b] outstanding   [b]1[/b] kept   [b]0[/b] abandoned", dossier);
            Assert.DoesNotContain("outstanding", Dossier("Bob"));

            string statistics = Statistics(_database.GetAllPledges());
            Assert.Contains("[u]Made:[/u] [b]3[/b]   [u]Kept:[/u] [b]1[/b]   [u]Abandoned:[/u] [b]0[/b]   [u]Outstanding:[/u] [b]2[/b]", statistics);
            Assert.DoesNotContain("Pledges", Statistics(new List<Pledge>()));
        }

        // ---- Everything at once ----

        [Fact]
        public void EverythingAtOnce_ReadsInOrder()
        {
            var alice = _database.GetProfile("Alice");
            alice.characteristics["eicon_feed"] = "[eicon]cakeslice[/eicon]";
            AddVice(alice, "liquor");
            _database.SetProfile("Alice", alice);
            var bob = _database.GetProfile("Bob");
            AddVice(bob, "musk");
            ScentLayer.SaveAll(bob, new List<ScentLayer>
            {
                new ScentLayer { Scent = "lavender", Layers = 1, RemainingMentions = 3, AppliedBy = "Carol", LastAppliedAt = DateTime.UtcNow },
            });
            _database.SetProfile("Bob", bob);

            // Fed once already today, so this one also draws the clerks' note about repeats.
            Consent("feed", "Alice", "Bob", "pie");
            Given("Alice", "Bob", "feed", "cake", daysAgo: 3);
            Given("Alice", "Bob", "mark", "neck", daysAgo: 2);
            Given("Bob", "Alice", "pay", "gold", daysAgo: 2, amount: 100);
            Effects(fire: true);

            string message = Consent("feed", "Alice", "Bob", "cake");
            _output.WriteLine(message);

            Assert.Equal(
                "Alice has fed Bob some cake! Was it yummy? I bet it was."
                + " A lavender scent lingers faintly on Bob."
                + " Bob has a sudden craving for musk."
                + " Alice has a sudden craving for liquor."
                + " Alice remembers they made a pledge to mark Bob (neck)."
                + " Bob remembers they made a pledge to pay Alice (100 gold)."
                + " [eicon]cakeslice[/eicon]"
                + "\n\n[sub]Looks like that didn't make it into either dossier though... The clerks were probably still busy processing their last feeds.[/sub]"
                + "\n\nThis has fulfilled the pledge Alice made 3 days ago!"
                + "\n\n[b][color=purple]═══ Title Time! ═══[/color][/b]\nAlice has earned 2 new titles:"
                + "\n[b]·Made A Promise·[/b]\n[b]·Kept A Promise·[/b]"
                + "\n[sub]View all your titles with !titles[/sub]"
                + "\n\n[b][color=purple]═══ Title Time! ═══[/color][/b]\nBob has earned the title [b]·Made A Promise·[/b]!"
                + "\n[sub]View all your titles with !titles[/sub]",
                message.Replace("\r\n", "\n").TrimEnd('\n'));
            AssertBalancedTags(message);
            AssertCleanSpacing(message);
        }

        [Fact]
        public void OtherPledgeCommands_TakeTheirWordsInAnyOrder()
        {
            Pledge("Alice", "[user]Bob[/user] feed cake");

            FulfillPlan plan = PledgeActions.PlanFulfillment(_database, _controller, "Alice", "cake [user]Bob[/user] feed".Split(' '));
            Assert.Null(plan.Error);
            Assert.Equal("feed", plan.CommandName);
            Assert.Equal(new[] { "cake", "[user]Bob[/user]" }, plan.RawTerms);

            Assert.NotNull(PledgeActions.Release(_database, _controller, "Bob", "cake feed [user]Alice[/user]".Split(' ')).ChannelMessage);
        }

        // ---- Helpers ----

        private PledgeReply Pledge(string who, string input)
        {
            return PledgeActions.Make(_database, _controller, who, input.Split(' '));
        }

        private Pledge Given(string pledger, string pledgee, string type, string identifier, int daysAgo, int? amount = null)
        {
            _database.AddPledge(new Pledge
            {
                Id = ObjectId.GenerateNewId(),
                pledger = pledger,
                pledgee = pledgee,
                interactionType = type,
                identifier = identifier,
                amount = amount,
                investmentLevel = "involved",
                pledgeTime = DateTime.UtcNow.AddDays(-daysAgo).AddSeconds(-1),
            });
            PledgeSupport.SyncOutstandingCount(_database, pledger);
            return _database.GetPledgesByPledger(pledger).OrderByDescending(p => p.Id).First();
        }

        private static Interaction Act(string type, string initiator, string recipient, string identifier, int amount = 0)
        {
            return new Interaction
            {
                initiator = initiator,
                recipient = recipient,
                type = type,
                identifier = identifier,
                investmentLevel = "involved",
                interactionTime = DateTime.UtcNow,
                extraParameters = new BsonArray { amount },
            };
        }

        private string Consent(string type, string initiator, string recipient, string identifier, int amount = 0)
        {
            var pending = new PendingCommand
            {
                Id = ObjectId.GenerateNewId(),
                pendingInteraction = Act(type, initiator, recipient, identifier, amount),
                awaitingConsentFrom = recipient,
            };
            _database.AddPendingCommand(pending);
            return ChateauConsent.ResolveOneToOneSeat(pending).ChannelMessage;
        }

        private List<string> Remind(Random rng, string initiator, string recipient, string type, string identifier = "")
        {
            return new PledgeReminderEffect(rng).OnInteractionCompleted(
                _database.GetProfile(initiator), _database.GetProfile(recipient), type, "casual", identifier, _database);
        }

        private int Count(string who, string label)
        {
            int value;
            return _database.GetProfile(who).counts.TryGetValue(label, out value) ? value : 0;
        }

        private string Dossier(string who)
        {
            var method = typeof(ChateauDossier).GetMethod("BuildFullDossier",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            return (string)method.Invoke(new ChateauDossier(_database), new object[] { _database.GetProfile(who), who });
        }

        private static string Statistics(List<Pledge> pledges)
        {
            var none = new List<Interaction>();
            return ChateauStatistics.BuildStatistics(new List<Profile>(), new List<MonsterStats>(),
                none, none, none, none, none, none, none, none, pledges);
        }

        private static void AddVice(Profile profile, string vice)
        {
            ViceInstance.SaveAll(profile, new List<ViceInstance> { new ViceInstance { Vice = vice, AddictionLevel = 1, DosedBy = "Carol" } });
        }

        private void Seed(string category, params string[] types)
        {
            foreach (string type in types)
            {
                _fixture.SeedIdentifier(new Identifier { type = type, categories = new[] { category } });
            }
        }

        /// <summary>
        /// Swap in effects that always or never fire, so messages don't depend on luck. Dispose
        /// clears them, and the registries refill themselves with the real ones on next use.
        /// </summary>
        private void Effects(bool fire)
        {
            var rng = new RollRandom(fire ? 0 : 0.999, 0);
            StatusEffectRegistry.Clear();
            StatusEffectRegistry.RegisterContributor(new OdorizeStatusContributor(_database));
            StatusEffectRegistry.RegisterContributor(new DoseStatusContributor(_database, rng));
            MarkInitialized(typeof(StatusEffectRegistry));
            PostInteractionEffectRegistry.Clear();
            PostInteractionEffectRegistry.RegisterEffect(new PledgeReminderEffect(rng));
            MarkInitialized(typeof(PostInteractionEffectRegistry));
        }

        // Without this the registry would add the randomly firing built-ins on first read.
        private static void MarkInitialized(Type registry)
        {
            registry.GetField("_initialized", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                .SetValue(null, true);
        }

        private static void AssertBalancedTags(string message)
        {
            var open = new Stack<string>();
            foreach (Match tag in Regex.Matches(message, @"\[(/?)([a-z]+)(=[^\]]*)?\]"))
            {
                if (tag.Groups[1].Value == "") open.Push(tag.Groups[2].Value);
                else Assert.Equal(open.Pop(), tag.Groups[2].Value);
            }
            Assert.Empty(open);
        }

        private static void AssertCleanSpacing(string message)
        {
            Assert.DoesNotContain("  ", message);
            Assert.DoesNotContain("\n\n\n", message);
            Assert.DoesNotContain(" \n", message);
        }

        /// <summary>Rolls the same number every time.</summary>
        private class RollRandom : Random
        {
            private readonly double _roll;
            private readonly int _pick;
            public RollRandom(double roll, int pick) { _roll = roll; _pick = pick; }
            public override double NextDouble() { return _roll; }
            public override int Next(int maxValue) { return Math.Min(_pick, maxValue - 1); }
        }
    }
}
