using FChatDicebot.BotCommands;
using FChatDicebot.BotCommands.Discovery;
using FChatDicebot.InteractionProcessors;
using FChatDicebot.Model;
using FChatDicebot.Preferences;
using FChatDicebot.Tests.Fixtures;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace FChatDicebot.Tests.Unit
{
    /// <summary>The !discover finds made from a short list, and the dares and teases.</summary>
    public class DiscoverDareTests
    {
        private static Identifier Id(string type, params string[] categories)
        {
            return new Identifier { type = type, categories = categories };
        }

        private static List<Identifier> Identifiers()
        {
            return new List<Identifier>
            {
                Id("thigh", "bodypart"), Id("arm", "bodypart", "break"), Id("wing", "bodypart", "break"), Id("dick", "bodypart", "break"), Id("neck", "bodypart"), Id("mind", "bodypart", "break"), Id("soul", "bodypart"), Id("eye", "bodypart"),
                Id("saliva", "substance", "vice"), Id("sweat", "substance", "vice"), Id("milk", "substance", "vice"),
                Id("cum", "substance", "vice"), Id("sap", "substance", "vice"), Id("pollen", "substance", "vice"),
                Id("goo", "substance", "vice"), Id("golden", "substance", "vice"), Id("fire", "substance"),
                new Identifier { type = "dragon", categories = new[] { "monster" }, extraParts = new[] { "wing" } },
                new Identifier { type = "harpy", categories = new[] { "monster" }, extraParts = new[] { "wing" }, missingParts = new[] { "arm" } },
                new Identifier { type = "alraune", categories = new[] { "monster" }, fluids = new[] { "sap", "pollen" } },
                new Identifier { type = "sword", categories = new[] { "monster" }, missingParts = new[] { "arm", "dick" } },
                new Identifier { type = "golem", categories = new[] { "monster" }, fluids = new string[0] },
                new Identifier { type = "swimsuit", displayText = "a swimsuit", categories = new[] { "attire" } },
                Id("toy", "object"), Id("statue", "object"), Id("pet", "bond"), Id("maid", "job"), Id("dance", "training"),
                Id("tree", "plant"), Id("musk", "scent", "vice", "personal"), Id("tentacles", "parasite"), Id("bimbo", "curse"),
                new Identifier { type = "library", displayText = "in the library", categories = new[] { "location" } },
            };
        }

        private static Profile Resident(string name, string monster = null, bool isNpc = false)
        {
            var profile = new Profile { userName = name, displayName = name, isNpc = isNpc };
            if (monster != null) profile.characteristics["monster"] = monster;
            return profile;
        }

        private static DiscoveryContext Context(int seed, IEnumerable<Profile> around = null, Profile asker = null, IEnumerable<Profile> npcs = null)
        {
            List<Profile> speakers = (around ?? new[] { Resident("Bob") }).ToList();
            asker = asker ?? Resident("Alice");
            List<Profile> everyone = speakers.Concat(new[] { asker }).ToList();
            return new DiscoveryContext(Identifiers(), new Random(seed))
            {
                Asker = asker.userName,
                RecentSpeakers = everyone.Select(p => p.userName).ToList(),
                GetProfile = name => everyone.FirstOrDefault(p => p.userName == name),
                Npcs = (npcs ?? new[] { Resident("Rona", isNpc: true) }).ToList(),
                KnownNames = everyone.Select(p => new ProfileName { userName = p.userName, displayName = p.displayName }).ToList()
            };
        }

        private static List<string> Many(Func<int, DiscoveryContext> context, params string[] terms)
        {
            return Enumerable.Range(0, 300).Select(seed => ChateauDiscover.Execute(context(seed), terms)).ToList();
        }

        private static string VerbOf(string dare)
        {
            return dare.Substring(dare.IndexOf("If you dare: !") + 14).Split(' ')[0];
        }

        [Fact]
        public void Dare_NamesTheCommandThatDoesIt()
        {
            string line = ChateauDiscover.Execute(Context(1), new[] { "dare", "mark", "thigh" });

            Assert.EndsWith("[b]\"Mark Bob on the thigh.\"[/b]\nIf you dare: !mark Bob thigh", line);
        }

        [Fact]
        public void Dare_WithNoTier_StaysLight()
        {
            List<string> verbs = Many(s => Context(s), "dare").Select(VerbOf).Distinct().ToList();

            Assert.Equal(DareDiscovery.All.Where(d => d.Light).Select(d => d.Verb).OrderBy(v => v), verbs.OrderBy(v => v));
            Assert.DoesNotContain("mark", verbs);
        }

        [Theory]
        [InlineData("casual")]
        [InlineData("involved")]
        [InlineData("commitment")]
        [InlineData("consequence")]
        public void Dare_WithATier_RollsAllOfItAndNothingElse(string tier)
        {
            List<string> verbs = Many(s => Context(s), "dare", tier).Select(VerbOf).Distinct().ToList();

            Assert.Equal(DareDiscovery.All.Where(d => d.Tier == tier).Select(d => d.Verb).OrderBy(v => v), verbs.OrderBy(v => v));
        }

        [Theory]
        [InlineData("dare")]
        [InlineData("dare", "involved")]
        [InlineData("dare", "consequence")]
        [InlineData("dare", "milk")]
        [InlineData("dare", "golden")]
        public void Dare_NeverSuggestsGolden(params string[] terms)
        {
            Assert.DoesNotContain(Many(s => Context(s), terms), line => line.Contains("!golden") || line.EndsWith(" golden"));
        }

        [Fact]
        public void Dare_NeverPicksTheAskerOrAnyoneUnregistered()
        {
            Func<int, DiscoveryContext> context = seed =>
            {
                DiscoveryContext c = Context(seed);
                c.RecentSpeakers.Add("Stranger");
                return c;
            };

            Assert.All(Many(context, "dare", "kiss"), line => Assert.Contains("\"Kiss Bob.\"", line));
        }

        [Fact]
        public void Dare_WithNobodyAround_PicksAnNpcAndGivesNoCommand()
        {
            string line = ChateauDiscover.Execute(Context(1, new Profile[0]), new[] { "dare", "kiss" });

            Assert.EndsWith("[b]\"Kiss Rona.\"[/b]\nThis one is between you and Rona, no command needed.", line);
        }

        [Fact]
        public void Dare_WithNobodyAtAll_SaysSo()
        {
            Assert.StartsWith("The Chateau is too quiet for a Dare", ChateauDiscover.Execute(Context(1, new Profile[0], npcs: new Profile[0]), new[] { "dare" }));
        }

        [Theory]
        [InlineData(null, "saliva|sweat")]
        [InlineData("dragon", "saliva|sweat")]
        [InlineData("alraune", "sap|pollen")]
        public void DrawDares_StickToWhatTheSpeciesMakes(string species, string expected)
        {
            foreach (string verb in new[] { "milk", "drinkfrom" })
                Assert.All(Many(s => Context(s, new[] { Resident("Bob", species) }), "dare", verb),
                    line => Assert.Matches("(" + expected + ")$", line));

            Assert.All(Many(s => Context(s, asker: Resident("Alice", species)), "dare", "letdrink"),
                line => Assert.Matches("(" + expected + ")$", line));
        }

        [Theory]
        [InlineData(null, "arm,mind")]
        [InlineData("unheard of", "arm,mind")]
        [InlineData("dragon", "arm,mind,wing")]
        [InlineData("harpy", "mind,wing")]
        public void Break_StaysOnPartsTheyCanBeAssumedToHave(string species, string expected)
        {
            IEnumerable<string> parts = Many(s => Context(s, new[] { Resident("Bob", species) }), "dare", "break")
                .Select(line => line.Split(' ').Last()).Distinct().OrderBy(p => p);

            Assert.Equal(expected, string.Join(",", parts));
        }

        [Fact]
        public void PartDares_GoByWhoseBodyItIs()
        {
            Func<int, DiscoveryContext> context = s => Context(s, new[] { Resident("Bob") }, Resident("Alice", "dragon"));

            Assert.Contains(Many(context, "dare", "consume"), line => line.EndsWith(" wing"));
            Assert.DoesNotContain(Many(context, "dare", "mark"), line => line.EndsWith(" wing"));
        }

        [Fact]
        public void PartDares_TakeANamedPartAnyway()
        {
            Assert.EndsWith("!break Bob wing", ChateauDiscover.Execute(Context(1), new[] { "dare", "break", "wing" }));
        }

        [Fact]
        public void DrawDares_PassOverSomeoneWithNothingToDraw()
        {
            Assert.All(Many(s => Context(s, new[] { Resident("Bob", "golem"), Resident("Carol") }), "dare", "milk"),
                line => Assert.Contains("!milk Carol ", line));
        }

        [Fact]
        public void DrawDares_TakeAnNpcsOwnList()
        {
            Profile rona = Resident("Rona", isNpc: true);
            rona.tissueSubstances = new List<string> { "goo" };

            Assert.All(Many(s => Context(s, new Profile[0], npcs: new[] { rona }), "dare", "milk"),
                line => Assert.Contains("Milk some goo from Rona.", line));
        }

        [Fact]
        public void Dare_TagsTheLoginName_WhenTheShownOneIsShared()
        {
            Profile bob = Resident("Bob");
            bob.displayName = "[s]Bob[/s] Carol";

            Assert.EndsWith("!kiss Carol", ChateauDiscover.Execute(Context(1, new[] { bob }), new[] { "dare", "kiss" }));

            DiscoveryContext shared = Context(1, new[] { bob });
            shared.KnownNames.Add(new ProfileName { userName = "Carol", displayName = "Carol" });
            Assert.EndsWith("\"Kiss Carol.\"[/b]\nIf you dare: !kiss [noparse][user]Bob[/user][/noparse]", ChateauDiscover.Execute(shared, new[] { "dare", "kiss" }));
        }

        [Theory]
        [InlineData("Silver Dragon", "monsterize", true)]
        [InlineData("Silver Dragon", "kiss", false)]
        [InlineData("Unit 5", "kiss", true)]
        public void Dare_TagsANameTheCommandWouldMisread(string name, string verb, bool tagged)
        {
            string line = ChateauDiscover.Execute(Context(1, new[] { Resident(name) }), new[] { "dare", verb });

            Assert.Contains("!" + verb + " " + (tagged ? "[noparse][user]" + name + "[/user][/noparse]" : name), line);
        }

        [Fact]
        public void Dare_UnknownWord_Explains()
        {
            Assert.StartsWith("We couldn't come up with a dare matching 'nonsense'", ChateauDiscover.Execute(Context(1), new[] { "dare", "nonsense" }));
        }

        [Fact]
        public void Tease_NeverOverlapsADare()
        {
            Assert.Empty(TeaseDiscovery.Touches.Keys.Intersect(DareDiscovery.All.Select(d => d.Verb)));
            Assert.All(Many(s => Context(s), "tease"), line => Assert.Matches("someone's \\[b\\](thigh|neck|arm|wing|dick)\\[/b\\]\\.$", line));
        }

        [Fact]
        public void Tease_CanBeSettledEitherWay()
        {
            Assert.Equal("The Chateau has an idea for you: [b]nibble[/b] on someone's [b]neck[/b].",
                ChateauDiscover.Execute(Context(1), new[] { "tease", "nibble", "neck" }));
        }

        [Fact]
        public void Items_RollFromTheirList_AndCanBeNamed()
        {
            Assert.All(Many(s => Context(s), "restraint"), line => Assert.Contains(ItemDiscovery.Restraint.Items, i => line.Contains("[b]" + i + "[/b]")));
            Assert.Contains("[b]a dildo[/b]", ChateauDiscover.Execute(Context(1), new[] { "toy", "dildo" }));
            Assert.StartsWith("We looked, but there's no toy matching 'anvil'", ChateauDiscover.Execute(Context(1), new[] { "toy", "anvil" }));
        }

        [Fact]
        public void ObjectToy_StillMeansTheObject()
        {
            Assert.All(Many(s => Context(s), "object", "toy"), line => Assert.Contains("toy", line));
            Assert.DoesNotContain(Many(s => Context(s), "object", "toy"), line => line.Contains("no toy matching"));
        }

        [Fact]
        public void RecentSpeakers_ForgetAfterTheWindow_AndKeepChannelsApart()
        {
            var speakers = new RecentSpeakers();
            DateTime now = new DateTime(2027, 1, 2, 12, 0, 0, DateTimeKind.Utc);
            speakers.Record("adh-1", "Alice", now.AddMinutes(-31));
            speakers.Record("adh-1", "Bob", now.AddMinutes(-29));
            speakers.Record("adh-2", "Carol", now);

            Assert.Equal(new[] { "Bob" }, speakers.In("ADH-1", now));
            Assert.Empty(speakers.In(null, now));
        }

        // ---- What residents told !preferences ----

        /// <summary>Gives them answers written "no interaction:spank, yes Bob:part:tail".</summary>
        private static Profile Answering(Profile profile, string answers)
        {
            foreach (string entry in answers.Split(new[] { ", " }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] halves = entry.Split(' ');
                List<string> target = halves[1].Split(':').ToList();
                string person = char.IsUpper(target[0][0]) ? target[0] : null;
                if (person != null) target.RemoveAt(0);
                PreferenceRules.Set(profile, person, target[0], target.Count > 1 ? target[1] : null, halves[0]);
            }
            return profile;
        }

        private static List<string> Dares(string bob, string alice, params string[] terms)
        {
            return Many(s => Context(s, new[] { Answering(Resident("Bob"), bob) }, Answering(Resident("Alice"), alice)), terms);
        }

        [Theory]
        [InlineData("no interaction:spank", "")]
        [InlineData("warn interaction:spank", "")]
        [InlineData("no Alice:interaction:spank", "")]
        [InlineData("", "no interaction:spank")]
        [InlineData("", "warn interaction:spank")]
        [InlineData("", "no Bob:interaction:spank")]
        public void Dare_LeavesOutWhatEitherOfThemAnsweredWithNoOrWarn(string bob, string alice)
        {
            List<string> verbs = Dares(bob, alice, "dare", "casual").Select(VerbOf).Distinct().ToList();

            Assert.DoesNotContain("spank", verbs);
            Assert.Contains("kiss", verbs);
        }

        [Fact]
        public void Dare_AskerNamingIt_OverridesTheirOwnAnswerButNotTheirPartners()
        {
            Assert.All(Dares("", "no interaction:spank, no tier:casual", "dare", "spank"), line => Assert.Contains("!spank Bob", line));
            Assert.All(Dares("no interaction:spank", "", "dare", "spank"), line => Assert.Contains("between you and Rona", line));
            Assert.All(Dares("", "no Bob:interaction:spank", "dare", "spank"), line => Assert.Contains("between you and Rona", line));
            Assert.All(Dares("no part:wing", "", "dare", "break", "wing"), line => Assert.Contains("between you and Rona", line));
            Assert.All(Dares("", "no part:wing", "dare", "consume", "wing"), line => Assert.Contains("!consume Bob wing", line));
        }

        [Theory]
        [InlineData("no dare", "")]
        [InlineData("warn dare", "")]
        [InlineData("no Alice:dare", "")]
        [InlineData("yes dare, no Alice:dare", "")]
        [InlineData("no dare, yes Carol:dare", "")]
        [InlineData("no Alice:person", "")]
        [InlineData("", "no Bob:person")]
        public void Dare_NeverNamesSomeoneWhoWouldRatherNot(string bob, string alice)
        {
            Assert.All(Dares(bob, alice, "dare"), line => Assert.Contains("between you and Rona", line));
        }

        [Theory]
        [InlineData("no dare, yes Alice:dare")]
        [InlineData("no dare, ask Alice:dare")]
        [InlineData("no Carol:dare")]
        public void Dare_AnswerAboutTheAskerBeatsTheOneForEveryone(string bob)
        {
            Assert.Contains(Dares(bob, "", "dare"), line => !line.Contains("between you and Rona"));
        }

        [Fact]
        public void Dare_StillWorksForSomeoneKeptOutOfOthersDares()
        {
            Assert.All(Dares("", "no dare", "dare"), line => Assert.Contains("If you dare: !", line));
        }

        [Fact]
        public void Dare_YesNeverBringsInAHeavierTier()
        {
            Assert.DoesNotContain("monsterize", Dares("yes interaction:monsterize", "yes interaction:monsterize", "dare").Select(VerbOf));
        }

        [Fact]
        public void Dare_LeavesOutTheCursesAndScentsTheyRefuse()
        {
            Assert.Contains(Dares("", "", "dare", "consequence"), line => line.EndsWith(" bimbo"));
            Assert.DoesNotContain(Dares("no curse:bimbo", "", "dare", "consequence"), line => line.EndsWith(" bimbo"));
            Assert.DoesNotContain(Dares("", "no curse:bimbo", "dare", "consequence"), line => line.EndsWith(" bimbo"));
        }

        private static List<string> Broken(Profile bob, string gender = null)
        {
            return Many(s =>
            {
                DiscoveryContext c = Context(s, new[] { bob });
                c.GenderOf = name => name == "Bob" ? gender : null;
                return c;
            }, "dare", "break").Select(line => line.Split(' ').Last()).Distinct().OrderBy(p => p).ToList();
        }

        [Fact]
        public void Dare_PartsGoByTheirAnswer_ThenSpecies_ThenGender()
        {
            Assert.Equal(new[] { "arm", "mind" }, Broken(Resident("Bob")));
            Assert.Equal(new[] { "arm", "mind", "wing" }, Broken(Resident("Bob", "dragon")));
            Assert.Equal(new[] { "arm", "mind" }, Broken(Answering(Resident("Bob", "dragon"), "no part:wing")));
            Assert.Equal(new[] { "arm", "mind", "wing" }, Broken(Answering(Resident("Bob"), "yes part:wing")));
            Assert.Equal(new[] { "arm", "dick", "mind" }, Broken(Resident("Bob"), "Male"));
            Assert.Equal(new[] { "arm", "mind" }, Broken(Resident("Bob"), "Female"));
            Assert.Equal(new[] { "arm", "mind" }, Broken(Resident("Bob"), "Transgender"));
            Assert.Equal(new[] { "arm", "mind" }, Broken(Answering(Resident("Bob"), "no part:dick"), "Male"));
            // No fleshy body, whatever their gender.
            Assert.Equal(new[] { "mind" }, Broken(Resident("Bob", "sword"), "Male"));
        }

        [Fact]
        public void Dare_FluidsGoByTheirAnswerFirst()
        {
            List<string> milked = Dares("yes fluid:cum, no fluid:sweat", "", "dare", "milk").Where(l => l.Contains("!milk"))
                .Select(line => line.Split(' ').Last()).Distinct().OrderBy(f => f).ToList();
            Assert.Equal(new[] { "cum", "saliva" }, milked);
        }

        // ---- F-List gender ----

        [Fact]
        public void Genders_ComeFromTheLoginMessages()
        {
            var genders = new CharacterGenders();
            genders.Read("LIS", "{\"characters\":[[\"Alice\",\"Female\",\"online\",\"hi \\\"there\\\"\"],[\"Bob\",\"Cunt-boy\",\"busy\",\"\"]]}");
            genders.Read("LIS", "{\"characters\":[[\"Cleo\",\"None\",\"online\",\"\"]]}");
            genders.Read("NLN", "{\"status\":\"online\",\"gender\":\"Male-Herm\",\"identity\":\"Dee\"}");

            Assert.Equal("Female", genders.Of("alice"));
            Assert.Equal("Cunt-boy", genders.Of("Bob"));
            Assert.Equal("None", genders.Of("Cleo"));
            Assert.Equal("Male-Herm", genders.Of("Dee"));

            genders.Read("FLN", "{\"character\":\"Alice\"}");
            Assert.Null(genders.Of("Alice"));
            Assert.Null(genders.Of(null));
        }
    }

    /// <summary>The dare list names commands and tiers that live elsewhere, so they have to agree.</summary>
    [Collection("Database")]
    public class DareAgreementTests
    {
        private readonly BotCommandController _controller;

        public DareAgreementTests(TestDatabaseFixture fixture)
        {
            _controller = new BotCommandController(null);
        }

        [Fact]
        public void EveryDare_MatchesItsCommandAndProcessor()
        {
            foreach (DareDiscovery.Dare dare in DareDiscovery.All)
            {
                var command = _controller.FindCommandByName(dare.Verb);
                Assert.True(command != null, "!" + dare.Verb + " is not a command");
                Assert.True(dare.Category == command.IdentifierCategory, "!" + dare.Verb + " takes " + command.IdentifierCategory);
                Assert.Equal(dare.Tier + " interaction", command.Category, ignoreCase: true);

                string type = dare.Verb;
                Assert.Equal(dare.Tier, InteractionProcessorRegistry.GetProcessor(type).InvestmentLevel);
            }
        }
    }
}
