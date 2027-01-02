using FChatDicebot.BotCommands;
using FChatDicebot.BotCommands.Discovery;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    /// <summary>
    /// Unit tests for the !discover system. Every test builds its DiscoveryContext from an
    /// in-memory identifier list rather than the database, which is the reason that
    /// constructor exists — the composite templates are pure functions of (identifiers, rng).
    /// </summary>
    public class DiscoveryTests
    {
        private static Identifier Id(string type, params string[] categories)
        {
            return new Identifier { type = type, categories = categories };
        }

        private static Identifier Named(string type, string displayText, params string[] categories)
        {
            return new Identifier { type = type, displayText = displayText, categories = categories };
        }

        /// <summary>
        /// A minimal but realistic identifier set: every category the shipped discoveries
        /// draw from, with entries chosen to have real ToText mappings.
        /// </summary>
        private static List<Identifier> BasicIdentifiers()
        {
            return new List<Identifier>
            {
                Id("dragon", "monster", "flight"),
                Id("lamia", "monster", "snake"),
                Id("kraken", "monster", "aquatic"),
                Named("maidoutfit", "a maid outfit", "attire"),
                Named("swimsuit", "a swimsuit", "attire"),
                Id("maid", "job"),
                Id("gambler", "job"),
                Named("cellar", "in the cellar", "location", "basement"),
                Named("library", "in the library", "location", "groundfloor"),
                Id("statue", "object"),
                Id("musk", "scent", "vice"),
                Id("cum", "substance", "vice")
            };
        }

        private static DiscoveryContext Context(int seed = 1, string filter = null)
        {
            return new DiscoveryContext(BasicIdentifiers(), new Random(seed), filter);
        }

        // --- Registry routing ---

        [Theory]
        [InlineData("npc")]
        [InlineData("resident")]
        [InlineData("encounter")]
        [InlineData("creature")]
        [InlineData("scene")]
        [InlineData("room")]
        [InlineData("offspring")]
        [InlineData("birth")]
        public void Resolve_KnownSubject_ReturnsDiscovery(string subject)
        {
            Assert.NotNull(DiscoveryRegistry.Resolve(subject));
        }

        [Fact]
        public void Resolve_IsCaseInsensitive()
        {
            Assert.NotNull(DiscoveryRegistry.Resolve("NPC"));
        }

        [Fact]
        public void Resolve_UnknownSubject_ReturnsNull()
        {
            Assert.Null(DiscoveryRegistry.Resolve("nonsense"));
        }

        [Fact]
        public void Registry_EveryDiscoveryHasKeyAndDescription()
        {
            foreach (IDiscovery discovery in DiscoveryRegistry.All())
            {
                Assert.False(string.IsNullOrWhiteSpace(discovery.Key));
                Assert.False(string.IsNullOrWhiteSpace(discovery.Label));
                Assert.False(string.IsNullOrWhiteSpace(discovery.MadeFrom));
                Assert.NotNull(discovery.Aliases);
            }
        }

        // --- Category filtering ---

        [Fact]
        public void InCategory_NoFilter_ReturnsWholeCategory()
        {
            Assert.Equal(3, DiscoverySupport.InCategory(Context(), "monster", false).Count);
        }

        [Fact]
        public void InCategory_WithFilter_NarrowsToSubcategory()
        {
            var result = DiscoverySupport.InCategory(Context(filter: "aquatic"), "monster", true);
            Assert.Single(result);
            Assert.Equal("kraken", result[0].type);
        }

        [Fact]
        public void InCategory_FilterNotApplied_IgnoresIt()
        {
            // The secondary categories of a composite must not inherit the filter: a filter of
            // "aquatic" narrows the species, and would otherwise leave no jobs at all.
            Assert.Equal(2, DiscoverySupport.InCategory(Context(filter: "aquatic"), "job", false).Count);
        }

        [Fact]
        public void InCategory_UnmatchedFilter_ReturnsEmpty()
        {
            Assert.Empty(DiscoverySupport.InCategory(Context(filter: "nothinglikethis"), "monster", true));
        }

        // --- Unusable renderings are skipped, not shown ---

        [Fact]
        public void IsUnusable_AdminPlaceholder_IsTrue()
        {
            // What JobToText returns for a job it has no wording for.
            string rendered = DiscoverySupport.Render("job", Id("notarealjob", "job"));
            Assert.Contains(DiscoverySupport.PlaceholderMarker, rendered);
            Assert.True(DiscoverySupport.IsUnusable(rendered));
        }

        [Fact]
        public void IsUnusable_OrdinaryRendering_IsFalse()
        {
            Assert.False(DiscoverySupport.IsUnusable("in the cellar"));
        }

        [Fact]
        public void Render_NameRelativeLocation_IsUnusable()
        {
            // "theirroom" renders as "in {recipient}'s room" and there is no recipient in a
            // discovery, so it must never be picked.
            string rendered = DiscoverySupport.Render("location", Named("theirroom", "in {recipient}'s room", "location"));
            Assert.True(DiscoverySupport.IsUnusable(rendered));
        }

        [Fact]
        public void PickRendered_SkipsUnusableAndFindsTheUsableOne()
        {
            var identifiers = new List<Identifier>
            {
                Named("theirroom", "in {recipient}'s room", "location"),   // name-relative, unusable
                Named("cellar", "in the cellar", "location")   // the only usable one
            };
            Identifier picked;
            string rendered = DiscoverySupport.PickRendered(
                new DiscoveryContext(identifiers, new Random(7)), "location", false, out picked);

            Assert.Equal("cellar", picked.type);
            Assert.Equal("in the cellar", rendered);
        }

        [Fact]
        public void PickRendered_AllUnusable_ReturnsNull()
        {
            var identifiers = new List<Identifier> { Named("theirroom", "in {recipient}'s room", "location") };
            Identifier picked;
            string rendered = DiscoverySupport.PickRendered(
                new DiscoveryContext(identifiers, new Random(1)), "location", false, out picked);

            Assert.Null(rendered);
            Assert.Null(picked);
        }

        // --- Composite templates ---

        [Fact]
        public void Npc_ComposesSpeciesJobAndAttire()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                string line = new NpcDiscovery().Discover(Context(seed));

                Assert.Matches("dragon|lamia|kraken", line.ToLowerInvariant());
                Assert.Matches("maid|gambler", line);
                Assert.Matches("a maid outfit|a swimsuit", line);
                Assert.DoesNotContain("{", line);
                Assert.DoesNotContain("[b]", line);
                Assert.True(char.IsUpper(line[0]), line);
                // The job reads as an ordinary noun mid-sentence, not the title-cased form.
                Assert.DoesNotContain("Maid", line);
            }
        }

        [Fact]
        public void Npc_FilterConstrainsSpeciesOnly()
        {
            // With only one aquatic species, the species is forced and the rest still fill in.
            for (int seed = 0; seed < 20; seed++)
            {
                string line = new NpcDiscovery().Discover(Context(seed, "aquatic"));
                Assert.Contains("kraken", line);
                Assert.DoesNotContain("dragon", line);
            }
        }

        [Theory]
        [InlineData("npc lamia", "lamia")]
        [InlineData("npc maid", " maid")]
        [InlineData("npc swimsuit", "a swimsuit")]
        [InlineData("npc a swimsuit", "a swimsuit")]
        [InlineData("encounter cellar", "the cellar")]
        [InlineData("encounter groundfloor", "the library")]
        [InlineData("scene statue", "a statue")]
        [InlineData("monster lamia", "lamia")]
        [InlineData("lamia npc", "lamia")]
        [InlineData("a swimsuit npc", "a swimsuit")]
        [InlineData("lamia monster", "lamia")]
        public void Execute_IdentifierOrSubcategory_SettlesTheRollItBelongsTo(string typed, string expected)
        {
            for (int seed = 0; seed < 20; seed++)
                Assert.Contains(expected, ChateauDiscover.Execute(Context(seed), typed.Split(' ')).ToLowerInvariant());
        }

        [Fact]
        public void Execute_WordThatIsBothNameAndSubcategory_MeansTheName()
        {
            var identifiers = BasicIdentifiers();
            identifiers.Add(Id("jabberwock", "monster", "dragon"));
            for (int seed = 0; seed < 20; seed++)
            {
                string line = ChateauDiscover.Execute(
                    new DiscoveryContext(identifiers, new Random(seed)), new[] { "npc", "dragon" });
                Assert.Contains("dragon", line.ToLowerInvariant());
            }
        }

        [Fact]
        public void Execute_UnmatchedWord_NamesEverythingItCouldHaveBeen()
        {
            Assert.StartsWith("We looked, but our records hold no monsters, jobs, or attire matching 'nonsense'.",
                ChateauDiscover.Execute(Context(), new[] { "npc", "nonsense" }));
        }

        [Fact]
        public void Npc_UnmatchedFilter_ExplainsInsteadOfComposing()
        {
            string line = new NpcDiscovery().Discover(Context(1, "nothinglikethis"));
            Assert.Contains("nothinglikethis", line);
            Assert.DoesNotContain("gambler", line);
            Assert.DoesNotContain("maid", line);
        }

        [Fact]
        public void Encounter_NeverDoublesTheLocationsPreposition()
        {
            for (int seed = 0; seed < 40; seed++)
            {
                string line = new EncounterDiscovery().Discover(Context(seed));
                Assert.Matches("the cellar|the library", line);
                Assert.DoesNotMatch("(Entering|to|by|in) in ", line);
            }
        }

        [Theory]
        [InlineData("in the lounge", "the lounge")]
        [InlineData("out in the forest", "the forest")]
        [InlineData("by the grand loom", "the grand loom")]
        [InlineData("in one of the restrooms", "one of the restrooms")]
        [InlineData("in the Queen's room", "the Queen's room")]
        public void PlaceName_DropsOnlyTheLeadingPreposition(string phrase, string expected)
        {
            Assert.Equal(expected, DiscoverySupport.PlaceName(phrase));
        }

        [Theory]
        [InlineData("You spot {a} {monster}.", "You spot some sentient armor.")]
        [InlineData("{a} cute {monster}.", "Some cute sentient armor.")]
        [InlineData("You spot {a} {monster} {job}.", "You spot a sentient armor livestock.")]
        [InlineData("Working as {a} {job}.", "Working as livestock.")]
        [InlineData("You find {a} {object}. {object} everywhere.", "You find an orb. Orb everywhere.")]
        public void Fill_ChoosesTheArticleAndCapitalizesSentences(string format, string expected)
        {
            var values = new Dictionary<string, string>
            {
                { "monster", "sentient armor" }, { "job", "livestock" }, { "object", "orb" }
            };
            Assert.Equal(expected, DiscoveryFormat.Fill(format, values));
        }

        [Fact]
        public void JobNoun_LowercasesAndDropsThePieceOf()
        {
            Assert.Equal("bath assistant", DiscoverySupport.JobNoun("Bath Assistant"));
            Assert.Equal("arm candy", DiscoverySupport.JobNoun("Piece of Arm Candy"));
        }

        [Fact]
        public void Scene_NeverLeavesABuildingBehind()
        {
            var identifiers = BasicIdentifiers();
            identifiers.AddRange(Enumerable.Repeat(0, 20).Select(_ => Id("building", "object")));
            for (int seed = 0; seed < 20; seed++)
            {
                string line = new SceneDiscovery().Discover(new DiscoveryContext(identifiers, new Random(seed)));
                Assert.Contains("a statue", line.ToLowerInvariant());
            }
        }

        [Fact]
        public void Scene_FilterNarrowsTheLocationNotTheSpecies()
        {
            for (int seed = 0; seed < 10; seed++)
            {
                string line = new SceneDiscovery().Discover(Context(seed, "basement"));
                Assert.Contains("the cellar", line);
            }
        }

        [Fact]
        public void EveryComposite_ProducesNoAdminPlaceholder()
        {
            // The whole point of the unusable-rendering guard: a resident rolling the dice
            // should never be handed the "go tell her to fix it" bug report.
            foreach (IDiscovery discovery in DiscoveryRegistry.All())
            {
                for (int seed = 0; seed < 25; seed++)
                {
                    var context = new DiscoveryContext(BasicIdentifiers(), new Random(seed));
                    context.BirthRecords = new List<BirthRecord> { SimpleRecord() };
                    context.ResolveDisplayName = n => n;
                    string line = discovery.Discover(context);
                    Assert.DoesNotContain(DiscoverySupport.PlaceholderMarker, line);
                    Assert.False(string.IsNullOrWhiteSpace(line));
                }
            }
        }

        // --- Offspring: real records, weighted per child ---

        private static BirthRecord SimpleRecord()
        {
            return new BirthRecord
            {
                carrier = "Alice",
                sire = "Bob",
                species = "lamia",
                broodSize = 3,
                bornAt = new DateTime(2026, 8, 14),
                categories = new List<string> { "monster", "snake" }
            };
        }

        private static DiscoveryContext OffspringContext(List<BirthRecord> records, int seed = 1, string filter = null)
        {
            var context = new DiscoveryContext(BasicIdentifiers(), new Random(seed), filter);
            context.BirthRecords = records;
            context.ResolveDisplayName = n => n == "Alice" ? "Alice Display" : n;
            return context;
        }

        [Fact]
        public void Offspring_NamesBothParentsAndTheBrood()
        {
            string line = new OffspringDiscovery().Discover(OffspringContext(new List<BirthRecord> { SimpleRecord() }));

            Assert.Contains("lamia", line);
            Assert.Contains("one of a brood of 3", line);
            Assert.Contains("carried by Alice Display and sired by Bob", line);
            Assert.Contains("August 14, 2026", line);
        }

        [Fact]
        public void Offspring_OnlyChild_SaysSo()
        {
            var record = SimpleRecord();
            record.broodSize = 1;
            string line = new OffspringDiscovery().Discover(OffspringContext(new List<BirthRecord> { record }));

            Assert.Contains("an only child", line);
            Assert.DoesNotContain("brood of", line);
        }

        [Fact]
        public void Offspring_UsesTheSpeciesDisplayName()
        {
            var record = SimpleRecord();
            record.species = "queenslime";
            var context = new DiscoveryContext(
                new List<Identifier> { Named("queenslime", "queen slime", "monster") }, new Random(1));
            context.BirthRecords = new List<BirthRecord> { record };

            Assert.Contains("queen slime", new OffspringDiscovery().Discover(context));
        }

        [Fact]
        public void Offspring_SelfSired_ReadsAsOneParent()
        {
            var record = SimpleRecord();
            record.sire = "Alice";
            string line = new OffspringDiscovery().Discover(OffspringContext(new List<BirthRecord> { record }));

            Assert.Contains("both carried and sired by Alice Display", line);
            // Not the two-parent form with the same name on both sides.
            Assert.DoesNotContain("carried by Alice Display and sired by", line);
        }

        [Fact]
        public void Offspring_NoRecords_SaysSoWithoutInventingOne()
        {
            string line = new OffspringDiscovery().Discover(OffspringContext(new List<BirthRecord>()));

            Assert.Contains("!birth", line);
            Assert.DoesNotContain("[b]", line);
        }

        [Fact]
        public void Offspring_RareTwins_NotesThem()
        {
            var record = SimpleRecord();
            record.broodSize = 2;
            record.isRareTwins = true;
            string line = new OffspringDiscovery().Discover(OffspringContext(new List<BirthRecord> { record }));

            Assert.Contains("rare pair of twins", line);
        }

        [Fact]
        public void Offspring_WeightsByBroodSizeSoEveryChildIsEquallyLikely()
        {
            // One brood of 9 against one brood of 1: the big brood should come up about nine
            // times as often, because the roll is for a child rather than for a pregnancy.
            var big = SimpleRecord();
            big.species = "hydra";
            big.broodSize = 9;
            var small = SimpleRecord();
            small.species = "imp";
            small.broodSize = 1;
            var records = new List<BirthRecord> { big, small };

            int bigHits = 0;
            var rng = new Random(42);
            for (int i = 0; i < 2000; i++)
            {
                if (OffspringDiscovery.PickWeightedByBroodSize(records, rng).species == "hydra") bigHits++;
            }

            // Expected 1800/2000; a generous band that still fails flat uniform selection (1000).
            Assert.InRange(bigHits, 1650, 1950);
        }

        [Fact]
        public void Offspring_MixedBrood_ReportsOneRealChildNotTheWordMixed()
        {
            var record = SimpleRecord();
            record.species = "mixed";
            record.childSpecies = new List<string> { "harpy", "slime", "dragon" };
            string line = new OffspringDiscovery().Discover(OffspringContext(new List<BirthRecord> { record }, 5));

            Assert.Contains("one of a mixed brood of 3", line);
            Assert.True(line.Contains("harpy") || line.Contains("slime") || line.Contains("dragon"),
                "Expected a real child species, got: " + line);
        }

        [Fact]
        public void Offspring_MixedBroodWithFilter_ReportsTheMatchingChild()
        {
            var record = SimpleRecord();
            record.species = "mixed";
            record.childSpecies = new List<string> { "harpy", "slime", "dragon" };

            for (int seed = 0; seed < 20; seed++)
            {
                Assert.Equal("harpy", OffspringDiscovery.ChildSpecies(record, "harpy", new Random(seed)));
            }
        }

        [Fact]
        public void Offspring_FilterMatchesSpeciesChildOrCategory()
        {
            var lamia = SimpleRecord();
            var mixed = SimpleRecord();
            mixed.species = "mixed";
            mixed.childSpecies = new List<string> { "harpy" };
            mixed.categories = null;
            var records = new List<BirthRecord> { lamia, mixed };

            Assert.Single(OffspringDiscovery.Eligible(records, "lamia"));   // by species
            Assert.Single(OffspringDiscovery.Eligible(records, "harpy"));   // by child species
            Assert.Single(OffspringDiscovery.Eligible(records, "snake"));   // by category snapshot
            Assert.Equal(2, OffspringDiscovery.Eligible(records, null).Count);
            Assert.Empty(OffspringDiscovery.Eligible(records, "nothinglikethis"));
        }

        [Fact]
        public void Offspring_UnmatchedFilter_PointsAtBirthrates()
        {
            string line = new OffspringDiscovery().Discover(
                OffspringContext(new List<BirthRecord> { SimpleRecord() }, 1, "nothinglikethis"));

            Assert.Contains("!birthrates", line);
        }

        [Fact]
        public void Offspring_ZeroBroodRecord_IsIneligible()
        {
            var record = SimpleRecord();
            record.broodSize = 0;
            Assert.Empty(OffspringDiscovery.Eligible(new List<BirthRecord> { record }, null));
        }

        // --- Command-level dispatch ---

        [Fact]
        public void Execute_NoSubject_ListsTheComposites()
        {
            string message = ChateauDiscover.Execute(Context(), new string[0]);

            Assert.Equal(string.Join("\n",
                "What can be discovered:",
                "NPC - monster, job, attire",
                "Encounter - monster, location",
                "Scene - location, object, scent",
                "Offspring - species, date, parent, parent (from an actual !birth)",
                "Toy - something to play with",
                "Restraint - something to be tied up in",
                "Dare - interaction, identifier, someone to try it with (a light one, or name a tier: casual, involved, commitment, or consequence)",
                "Tease - touch, bodypart",
                "{Category} - identifier",
                "Optionally, decide a subcategory or identifier for one of the rolls in advance, e.g. !discover npc harpy or !discover encounter aquatic"),
                message);
        }

        [Fact]
        public void Execute_BareCategory_RollsThatCategory()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                string message = ChateauDiscover.Execute(Context(seed), new[] { "attire" });
                Assert.Contains("attire", message);
                Assert.Matches("a maid outfit|a swimsuit", message);
                Assert.DoesNotContain("an attire", message);
            }
        }

        [Fact]
        public void Execute_LocationSubcategory_NeverPrintsTheRawTemplate()
        {
            var identifiers = new List<Identifier>
            {
                Named("theirworkshop", "in {recipient}'s workshop", "location", "topfloor"),
                Named("loom", "by the grand loom", "location", "topfloor")
            };
            for (int seed = 0; seed < 10; seed++)
            {
                Assert.Equal("Filed under topfloor, one entry catches your eye: the grand loom.",
                    ChateauDiscover.Execute(new DiscoveryContext(identifiers, new Random(seed)), new[] { "topfloor" }));
            }
        }

        [Fact]
        public void Execute_DescriptiveCategory_OnlyUsesTheWordingThatFitsIt()
        {
            // "Looking for an aquatic?" is not a sentence.
            for (int seed = 0; seed < 20; seed++)
            {
                string message = ChateauDiscover.Execute(Context(seed), new[] { "aquatic" });
                Assert.Equal("Filed under aquatic, one entry catches your eye: kraken.", message);
            }
        }

        [Fact]
        public void Execute_CategoryWithFilter_Narrows()
        {
            string message = ChateauDiscover.Execute(Context(), new[] { "monster", "aquatic" });
            Assert.Contains("kraken", message);
        }

        [Fact]
        public void Execute_BareMonster_RollsTheCategoryRatherThanComposing()
        {
            // "monster" is the most natural way to ask for one monster, so it must stay the
            // generic category roll and not be captured as an alias of a composite.
            Assert.Null(DiscoveryRegistry.Resolve("monster"));
            Assert.Contains("monster", ChateauDiscover.Execute(Context(), new[] { "monster" }));
        }

        [Fact]
        public void Execute_RegisteredSubjectResolvesBeforeCategoryLookup()
        {
            var identifiers = BasicIdentifiers();
            identifiers.Add(Id("decoy", "encounter"));
            string message = ChateauDiscover.Execute(
                new DiscoveryContext(identifiers, new Random(1)), new[] { "encounter" });
            Assert.DoesNotContain("decoy", message);
        }

        [Fact]
        public void Execute_UnknownSubject_ExplainsAndPointsBack()
        {
            string message = ChateauDiscover.Execute(Context(), new[] { "nonsense" });

            Assert.Contains("nonsense", message);
            Assert.Contains("!discover", message);
        }

        [Fact]
        public void Execute_CategoryWithNoUsableEntries_ExplainsInsteadOfThrowing()
        {
            var identifiers = new List<Identifier> { Named("theirroom", "in {recipient}'s room", "location") };
            string message = ChateauDiscover.Execute(
                new DiscoveryContext(identifiers, new Random(1)), new[] { "location" });

            Assert.Contains("no location", message);
        }

        [Fact]
        public void DiscoverInCategory_IncludesDescriptionAndEicon()
        {
            var identifiers = new List<Identifier>
            {
                new Identifier
                {
                    type = "dragon",
                    categories = new[] { "monster" },
                    description = "Large, winged, and disinclined to share.",
                    eicon = "[eicon]dragon[/eicon]"
                }
            };
            string message = ChateauDiscover.Execute(
                new DiscoveryContext(identifiers, new Random(1)), new[] { "monster" });

            Assert.Contains("Large, winged", message);
            Assert.Contains("[eicon]dragon[/eicon]", message);
        }
    }
}
