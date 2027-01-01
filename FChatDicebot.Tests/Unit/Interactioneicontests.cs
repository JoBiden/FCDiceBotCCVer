using FChatDicebot.BotCommands;
using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors;
using FChatDicebot.InteractionProcessors.Casual;
using FChatDicebot.InteractionProcessors.Commitment;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;
using FChatDicebot.Tests.Builders;
using FChatDicebot.Tests.Fixtures;
using System;
using System.Collections.Generic;
using Xunit;

namespace FChatDicebot.Tests.Unit.InteractionProcessors
{
    /// <summary>
    /// Tests for the global custom-eicon feature (!seteicon): storage/mapping in
    /// InteractionEiconSupport, the directional-vs-symmetric completion suffix, the lapsit
    /// per-position rule, and the birth special-case.
    /// </summary>
    [Collection("Database")]
    public class InteractionEiconTests : IDisposable
    {
        private readonly TestDatabaseFixture _fixture;
        private readonly IChateauDatabase _database;

        public InteractionEiconTests(TestDatabaseFixture fixture)
        {
            _fixture = fixture;
            _fixture.Reset();
            _database = _fixture.Database;
        }

        // ---- InteractionEiconSupport storage / mapping ----

        [Fact]
        public void SetInteractionEicon_ThenGet_Roundtrips()
        {
            var p = new ProfileBuilder().Build();
            InteractionEiconSupport.SetInteractionEicon(p, "kiss", "[eicon]lips[/eicon]");
            Assert.Equal("[eicon]lips[/eicon]", InteractionEiconSupport.GetInteractionEicon(p, "kiss"));
        }

        [Fact]
        public void SetInteractionEicon_Mark_UsesLegacyCharacteristicSlot()
        {
            var p = new ProfileBuilder().Build();
            InteractionEiconSupport.SetInteractionEicon(p, InteractionEiconSupport.MarkVerbKey, "[eicon]qcmark[/eicon]");

            // Mark keeps its historical slot so the dossier + existing marks keep working.
            Assert.Equal("[eicon]qcmark[/eicon]", p.characteristics["mark"]);
            Assert.False(p.characteristics.ContainsKey("eicon_mark"));
        }

        [Fact]
        public void ClearInteractionEicon_RemovesIt()
        {
            var p = new ProfileBuilder().Build();
            InteractionEiconSupport.SetInteractionEicon(p, "spank", "[eicon]hand[/eicon]");
            InteractionEiconSupport.ClearInteractionEicon(p, "spank");
            Assert.Equal(string.Empty, InteractionEiconSupport.GetInteractionEicon(p, "spank"));
        }

        // Aliases aren't in this map at all — they fold onto the command's name a layer up,
        // in ChateauSeteicon.TryResolveTypedToken, which is where those cases are tested.
        [Theory]
        [InlineData("purify", new[] { "purify" })]
        [InlineData("sit", new[] { "sit" })]
        [InlineData("pet", new[] { "pet" })]
        [InlineData("pay", new[] { "paymentGive", "paymentReceive" })]
        [InlineData("panties", new[] { "panties" })]
        [InlineData("givepanties", new[] { "panties" })]
        [InlineData("givesocks", new[] { "socks" })]
        [InlineData("givehat", new[] { "hat" })]
        [InlineData("giveportrait", new[] { "portrait" })]
        [InlineData("giveautograph", new[] { "autograph" })]
        [InlineData("giveshedding", new[] { "shedding" })]
        [InlineData("givetissue", new[] { "tissue" })]
        [InlineData("givestatuette", new[] { "statuette" })]
        public void TryResolveTokenToVerbKeys_MapsTokens(string token, string[] expected)
        {
            Assert.True(InteractionEiconSupport.TryResolveTokenToVerbKeys(token, out var keys));
            Assert.Equal(expected, keys);
        }

        [Theory]
        [InlineData("rest")]
        [InlineData("roll")]
        [InlineData("")]
        [InlineData("notacommand")]
        public void TryResolveTokenToVerbKeys_RejectsUnsupported(string token)
        {
            Assert.False(InteractionEiconSupport.TryResolveTokenToVerbKeys(token, out _));
        }

        [Fact]
        public void IsSelfRendered_OnlyMark()
        {
            Assert.True(InteractionEiconSupport.IsSelfRendered("mark"));
            Assert.False(InteractionEiconSupport.IsSelfRendered("kiss"));
        }

        // ---- climax / climaxfor share one stored slot ----

        [Fact]
        public void ClimaxAndClimaxfor_ShareOneStoredSlot()
        {
            var p = new ProfileBuilder().Build();

            // Set under one verb, read back under both — they resolve to the same slot.
            InteractionEiconSupport.SetInteractionEicon(p, "climaxfor", "[eicon]spray[/eicon]");
            Assert.Equal("[eicon]spray[/eicon]", InteractionEiconSupport.GetInteractionEicon(p, "climax"));
            Assert.Equal("[eicon]spray[/eicon]", InteractionEiconSupport.GetInteractionEicon(p, "climaxfor"));

            // Overwriting from the other direction updates the same shared icon.
            InteractionEiconSupport.SetInteractionEicon(p, "climax", "[eicon]drip[/eicon]");
            Assert.Equal("[eicon]drip[/eicon]", InteractionEiconSupport.GetInteractionEicon(p, "climaxfor"));

            // Clearing from either direction clears the shared icon.
            InteractionEiconSupport.ClearInteractionEicon(p, "climaxfor");
            Assert.Equal(string.Empty, InteractionEiconSupport.GetInteractionEicon(p, "climax"));
        }

        [Fact]
        public void TryResolveTokenToVerbKeys_ClimaxforFoldsToClimax()
        {
            Assert.True(InteractionEiconSupport.TryResolveTokenToVerbKeys("climaxfor", out var keys));
            Assert.Equal(new[] { "climax" }, keys);
        }

        // ---- panties / givepanties share one stored slot ----

        [Fact]
        public void PantiesAndGivepanties_ShareOneStoredSlot()
        {
            var p = new ProfileBuilder().Build();

            // One pair, one icon: whichever direction the resident set it from, both verbs
            // read the same slot (whose icon it is, is a separate question — see EiconOwner).
            InteractionEiconSupport.SetInteractionEicon(p, "givepanties", "[eicon]lace[/eicon]");
            Assert.Equal("[eicon]lace[/eicon]", InteractionEiconSupport.GetInteractionEicon(p, "panties"));
            Assert.Equal("[eicon]lace[/eicon]", InteractionEiconSupport.GetInteractionEicon(p, "givepanties"));

            InteractionEiconSupport.ClearInteractionEicon(p, "panties");
            Assert.Equal(string.Empty, InteractionEiconSupport.GetInteractionEicon(p, "givepanties"));
        }

        // The completion suffix reads the eicon off the raw verb on Interaction.type, so a
        // !givepanties completion has to land on the slot !seteicon panties writes.
        [Fact]
        public void GivepantiesCompletionRead_FindsTheIconSetOnPanties()
        {
            var p = new ProfileBuilder().WithCharacteristic("eicon_panties", "[eicon]lace[/eicon]").Build();
            Assert.Equal("[eicon]lace[/eicon]",
                InteractionEiconSupport.GetInteractionEicon(p, "givepanties"));
        }

        // ---- Directionality of the completion suffix ----

        [Fact]
        public void GroupEiconSuffix_Directional_InitiatorOnly()
        {
            var initiator = new ProfileBuilder().WithCharacteristic("eicon_spank", "[eicon]ihand[/eicon]").Build();
            var recipient = new ProfileBuilder().WithCharacteristic("eicon_spank", "[eicon]rbutt[/eicon]").Build();
            var processor = new SpankProcessor(_database);

            string suffix = processor.GetGroupEiconSuffix("spank", initiator, new List<Profile> { recipient }, "");

            Assert.Contains("[eicon]ihand[/eicon]", suffix);
            Assert.DoesNotContain("[eicon]rbutt[/eicon]", suffix);
        }

        // ---- collection-style interactions: the icon belongs to the source ----

        [Fact]
        public void CollectionStyleInteractions_DeclareTheirEiconOnTheSource()
        {
            // The rule for anything that mints a Collectible: the item carries the source's
            // name for life, so it carries their icon too. A new collectible interaction
            // declares this the same way.
            Assert.Equal(InteractionEiconOwner.Counterpart, new MilkProcessor(_database).EiconOwner);
            Assert.Equal(InteractionEiconOwner.Counterpart, new ClothingProcessor(ClothingKind.Panties, _database).EiconOwner);

            // Everything else keeps decorating whoever performs it.
            Assert.Equal(InteractionEiconOwner.Actor, new SpankProcessor(_database).EiconOwner);
        }

        [Fact]
        public void CompletionSuffix_Panties_ShowsTheSourcesEicon_BothDirections()
        {
            var alice = new ProfileBuilder().WithUserName("Alice").WithDisplayName("Alice")
                .WithCharacteristic("eicon_panties", "[eicon]alace[/eicon]").Build();
            var bob = new ProfileBuilder().WithUserName("Bob").WithDisplayName("Bob")
                .WithCharacteristic("eicon_panties", "[eicon]bsilk[/eicon]").Build();
            var processor = new ClothingProcessor(ClothingKind.Panties, _database);

            // !panties — Alice asks, so Alice holds; the pair is Bob's and so is the icon.
            string asked = processor.GetCompletionMessageWithStatusEffects(alice, bob,
                ClothingProcessor.ComposeIdentifier("panties", 7),
                "panties");
            Assert.Contains("[eicon]bsilk[/eicon]", asked);
            Assert.DoesNotContain("[eicon]alace[/eicon]", asked);

            // !givepanties — Alice offers, so Bob holds; the pair is Alice's, and the icon
            // follows the pair rather than the pocket it ends up in.
            string given = processor.GetCompletionMessageWithStatusEffects(alice, bob,
                ClothingProcessor.ComposeIdentifier("givepanties", 8),
                "givepanties");
            Assert.Contains("[eicon]alace[/eicon]", given);
            Assert.DoesNotContain("[eicon]bsilk[/eicon]", given);
        }

        [Fact]
        public void CompletionSuffix_Milk_ShowsTheMilkedResidentsEicon_NotTheMilkers()
        {
            var alice = new ProfileBuilder().WithUserName("Alice").WithDisplayName("Alice")
                .WithCharacteristic("eicon_milk", "[eicon]amilker[/eicon]").Build();
            var bob = new ProfileBuilder().WithUserName("Bob").WithDisplayName("Bob")
                .WithCharacteristic("eicon_milk", "[eicon]bmilk[/eicon]").Build();
            var processor = new MilkProcessor(_database);

            // Alice milks Bob: the bottles are Bob's milk, stamped with his name, so his icon
            // is the one that shows on them.
            string message = processor.GetCompletionMessageWithStatusEffects(alice, bob, "cum|2", "milk");

            Assert.Contains("[eicon]bmilk[/eicon]", message);
            Assert.DoesNotContain("[eicon]amilker[/eicon]", message);
        }

        [Fact]
        public void CompletionSuffix_Pet_ShowsRecipientEicon_TheOneBeingPetted()
        {
            // Unlike the other directional casuals, !pet surfaces the recipient's eicon (their
            // "being petted" icon), not the initiator's.
            var initiator = new ProfileBuilder().WithCharacteristic("eicon_pet", "[eicon]ihand[/eicon]").Build();
            var recipient = new ProfileBuilder().WithCharacteristic("eicon_pet", "[eicon]beingpet[/eicon]").Build();
            var processor = new PetProcessor(_database);

            string message = processor.GetCompletionMessageWithStatusEffects(initiator, recipient, "", "pet");

            Assert.Contains("[eicon]beingpet[/eicon]", message);
            Assert.DoesNotContain("[eicon]ihand[/eicon]", message);
        }

        [Fact]
        public void GroupEiconSuffix_Pet_RecipientsOnly()
        {
            var initiator = new ProfileBuilder().WithCharacteristic("eicon_pet", "[eicon]ihand[/eicon]").Build();
            var c1 = new ProfileBuilder().WithCharacteristic("eicon_pet", "[eicon]pet1[/eicon]").Build();
            var c2 = new ProfileBuilder().WithCharacteristic("eicon_pet", "[eicon]pet2[/eicon]").Build();
            var processor = new PetProcessor(_database);

            string suffix = processor.GetGroupEiconSuffix("pet", initiator, new List<Profile> { c1, c2 }, "");

            // Each petted recipient's icon shows; the initiator's does not.
            Assert.Equal(" [eicon]pet1[/eicon] [eicon]pet2[/eicon]", suffix);
        }

        [Fact]
        public void GroupEiconSuffix_Symmetric_AllParticipants_NoDedup()
        {
            var initiator = new ProfileBuilder().WithCharacteristic("eicon_kiss", "[eicon]lips[/eicon]").Build();
            var c1 = new ProfileBuilder().WithCharacteristic("eicon_kiss", "[eicon]heart[/eicon]").Build();
            var c2 = new ProfileBuilder().WithCharacteristic("eicon_kiss", "[eicon]lips[/eicon]").Build(); // same icon as initiator
            var processor = new KissProcessor(_database);

            string suffix = processor.GetGroupEiconSuffix("kiss", initiator, new List<Profile> { c1, c2 }, "");

            // No de-dup: the duplicate "lips" shows once per participant that set it.
            Assert.Equal(" [eicon]lips[/eicon] [eicon]heart[/eicon] [eicon]lips[/eicon]", suffix);
        }

        [Fact]
        public void GroupEiconSuffix_Mark_IsSelfRendered_ReturnsEmpty()
        {
            var initiator = new ProfileBuilder().Build();
            InteractionEiconSupport.SetInteractionEicon(initiator, "mark", "[eicon]qcmark[/eicon]");
            var recipient = new ProfileBuilder().Build();
            var processor = new MarkProcessor(_database);

            // Mark renders its own reveal inline; the generic suffix must not double it.
            Assert.Equal(string.Empty, processor.GetGroupEiconSuffix("mark", initiator, new List<Profile> { recipient }, ""));
        }

        // ---- Lapsit per-position rule (bottom shows lap, riders show sit) ----

        [Fact]
        public void LapsitGroupEiconSuffix_Lap_BottomShowsLap_RidersShowSit()
        {
            // !lap: the initiator is the bottom, consenters stack above in order.
            var initiator = new ProfileBuilder()
                .WithCharacteristic("eicon_lap", "[eicon]LAP[/eicon]")
                .WithCharacteristic("eicon_sit", "[eicon]ISIT[/eicon]")
                .Build();
            var c1 = new ProfileBuilder().WithCharacteristic("eicon_sit", "[eicon]C1SIT[/eicon]").Build();
            var c2 = new ProfileBuilder().WithCharacteristic("eicon_sit", "[eicon]C2SIT[/eicon]").Build();
            var processor = new LapsitProcessor(_database);

            string suffix = processor.GetGroupEiconSuffix("lap", initiator, new List<Profile> { c1, c2 }, "");

            // Totem pole: one figure per line, topmost sitter (c2) first, bottom lap (initiator)
            // last. Bottom uses their lap eicon; riders use their sit eicon.
            Assert.Equal("\n[eicon]C2SIT[/eicon]\n[eicon]C1SIT[/eicon]\n[eicon]LAP[/eicon]", suffix);
        }

        [Fact]
        public void LapsitGroupEiconSuffix_Sit_FirstConsenterIsBottom()
        {
            // !sit: the first consenter claims the bottom, the initiator sits at position 1.
            var initiator = new ProfileBuilder().WithCharacteristic("eicon_sit", "[eicon]ISIT[/eicon]").Build();
            var c1 = new ProfileBuilder().WithCharacteristic("eicon_lap", "[eicon]C1LAP[/eicon]").Build();
            var c2 = new ProfileBuilder().WithCharacteristic("eicon_sit", "[eicon]C2SIT[/eicon]").Build();
            var processor = new LapsitProcessor(_database);

            string suffix = processor.GetGroupEiconSuffix("sit", initiator, new List<Profile> { c1, c2 }, "");

            // Totem pole top -> bottom: topmost sitter c2, then initiator, then bottom lap c1
            // (their lap eicon). One figure per line.
            Assert.Equal("\n[eicon]C2SIT[/eicon]\n[eicon]ISIT[/eicon]\n[eicon]C1LAP[/eicon]", suffix);
        }

        [Fact]
        public void LapsitGroupEiconSuffix_UnsetSlot_FallsBackToCharacterIcon()
        {
            // A participant with no eicon for their role still holds a slot in the pole via
            // their character icon, so an unset middle rider can't collapse the stack.
            var initiator = new ProfileBuilder()
                .WithUserName("BottomChar")
                .WithCharacteristic("eicon_lap", "[eicon]LAP[/eicon]")
                .Build();
            var c1 = new ProfileBuilder().WithUserName("MiddleChar").Build(); // no sit eicon set
            var c2 = new ProfileBuilder().WithUserName("TopChar")
                .WithCharacteristic("eicon_sit", "[eicon]C2SIT[/eicon]").Build();
            var processor = new LapsitProcessor(_database);

            string suffix = processor.GetGroupEiconSuffix("lap", initiator, new List<Profile> { c1, c2 }, "");

            // Top -> bottom: c2's sit eicon, MiddleChar's fallback character icon, initiator's lap eicon.
            Assert.Equal("\n[eicon]C2SIT[/eicon]\n[icon]MiddleChar[/icon]\n[eicon]LAP[/eicon]", suffix);
        }

        // ---- 1:1 completion path actually appends the eicon (symmetric shows both) ----

        [Fact]
        public void CompletionWithStatusEffects_Symmetric_AppendsBothEicons()
        {
            var initiator = new ProfileBuilder()
                .WithUserName("Alice").WithDisplayName("Alice")
                .WithCharacteristic("eicon_kiss", "[eicon]aa[/eicon]")
                .BuildAndSave(_database);
            var recipient = new ProfileBuilder()
                .WithUserName("Bob").WithDisplayName("Bob")
                .WithCharacteristic("eicon_kiss", "[eicon]bb[/eicon]")
                .BuildAndSave(_database);
            var processor = new KissProcessor(_database);

            string message = processor.GetCompletionMessageWithStatusEffects(initiator, recipient, "", "kiss");

            Assert.Contains("[eicon]aa[/eicon]", message);
            Assert.Contains("[eicon]bb[/eicon]", message);
        }

        // ---- Climax: the climaxer's eicon shows, whichever direction was typed ----

        [Fact]
        public void Climaxfor_ShowsInitiatorEicon_TheClimaxer()
        {
            // !climaxfor: the initiator is the one climaxing, so their icon shows.
            var initiator = new ProfileBuilder()
                .WithUserName("Alice").WithDisplayName("Alice")
                .WithCharacteristic("eicon_climax", "[eicon]alicecum[/eicon]")
                .BuildAndSave(_database);
            var recipient = new ProfileBuilder()
                .WithUserName("Bob").WithDisplayName("Bob")
                .WithCharacteristic("eicon_climax", "[eicon]bobcum[/eicon]")
                .BuildAndSave(_database);

            string message = new ClimaxforProcessor(_database).GetCompletionMessageWithStatusEffects(
                initiator, recipient, ClimaxforProcessor.ComposeIdentifier("climaxfor", 1), "climaxfor");

            Assert.Contains("[eicon]alicecum[/eicon]", message);
            Assert.DoesNotContain("[eicon]bobcum[/eicon]", message);
        }

        [Fact]
        public void Climax_ShowsRecipientEicon_TheClimaxer()
        {
            // !climax: the recipient is the one made to climax, so THEIR icon shows —
            // not the initiator's, even though the initiator typed the command.
            var initiator = new ProfileBuilder()
                .WithUserName("Alice").WithDisplayName("Alice")
                .WithCharacteristic("eicon_climax", "[eicon]alicecum[/eicon]")
                .BuildAndSave(_database);
            var recipient = new ProfileBuilder()
                .WithUserName("Bob").WithDisplayName("Bob")
                .WithCharacteristic("eicon_climax", "[eicon]bobcum[/eicon]")
                .BuildAndSave(_database);

            string message = new ClimaxforProcessor(_database).GetCompletionMessageWithStatusEffects(
                initiator, recipient, ClimaxforProcessor.ComposeIdentifier("climax", 1), "climax");

            Assert.Contains("[eicon]bobcum[/eicon]", message);
            Assert.DoesNotContain("[eicon]alicecum[/eicon]", message);
        }

        // ---- Birth special-case ----

        [Fact]
        public void Birth_AppendsCarrierBirthEicon()
        {
            var carrier = new ProfileBuilder()
                .WithUserName("Carrier")
                .WithDisplayName("Carrier")
                .WithCharacteristic("eicon_birth", "[eicon]stork[/eicon]")
                .BuildAndSave(_database);

            carrier.pregnancies = new List<Pregnancy>
            {
                new Pregnancy
                {
                    Initiator = "Sire",
                    MonsterType = "slime",
                    ConceivedAt = DateTime.UtcNow.AddDays(-2),
                    ReadyAt = DateTime.UtcNow.AddDays(-1),
                    BroodSize = 1,
                    Categories = new List<string>(),
                }
            };
            _database.SetProfile("Carrier", carrier);

            var result = ChateauBirth.ExecuteBirth(_database, "Carrier", new string[] { });

            Assert.Contains("[eicon]stork[/eicon]", result.ChannelMessage);
        }

        public void Dispose()
        {
        }
    }
}
