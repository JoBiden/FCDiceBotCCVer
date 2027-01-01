using FChatDicebot.BotCommands.Base;
using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors;
using FChatDicebot.InteractionProcessors.Consequence;
using FChatDicebot.InteractionProcessors.StatusEffectContributors;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot.BotCommands
{
    /// <summary>
    /// <c>!binge</c>: drink several of your newest full bottles at once. Each bottle does what it does
    /// for <see cref="ChateauDrink"/>, except for addiction: every substance gets one roll, likelier the
    /// more bottles of it there were, and it can form an addiction as well as deepen one.
    /// </summary>
    public class ChateauBinge : ChatBotCommand
    {
        public const int MinBottles = 2;
        public const int MaxBottles = 10;

        public ChateauBinge()
        {
            Name = "binge";
            Category = "General";
            ShortDescription = "Drink several of the bottles you're holding in one go.";
            LongDescription = "Drink several of your newest bottles in one go. Each bottle of the same substance makes it likelier that you'll deepen an addiction to it, or form a new one.";
            Usage = "!binge {amount}\nor\n!binge {amount} {substance}";
            RelatedCommands = new string[] { "drink", "collection", "milk", "dose", "detox" };
            IdentifierCategory = "substance";
            RequireChannel = true;
            LockCategory = CommandLockCategory.NONE;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            string substance = commandController.GetIdentifierFromCommandTerms(rawTerms, "substance");
            BingeResult result = Execute(MonDB.GetDatabase(), address.character, rawTerms, substance, new Random());

            if (result.PrivateMessage != null) bot.SendPrivateMessage(result.PrivateMessage, address.character);
            if (result.ChannelMessage != null) bot.SendMessageInChannel(result.ChannelMessage, address.channel);
        }

        /// <summary>Exactly one of the two messages is set.</summary>
        public class BingeResult
        {
            public string ChannelMessage { get; set; }
            public string PrivateMessage { get; set; }
        }

        public static BingeResult Execute(
            IChateauDatabase database, string characterName, string[] rawTerms, string substance, Random rng)
        {
            if (StoriedItem.ParseNumbers(StoriedItem.NormalizeTerms(rawTerms)).Count > 0)
            {
                return Refused("!binge only takes an amount. To drink a particular bottle by its SIN, use !drink.");
            }
            int amount = rawTerms.Select(t => int.TryParse(t, out int n) ? n : 0).FirstOrDefault(n => n != 0);
            if (amount < MinBottles)
            {
                return Refused("One bottle is just a drink! Name an amount from 2 to 10, or use !drink.");
            }
            if (amount > MaxBottles)
            {
                return Refused("Even the Chateau has its limits. Name an amount from 2 to 10.");
            }

            Profile profile = database.GetProfile(characterName);
            if (profile == null) return Refused(ChateauInteractionHandler.notRegisteredText());

            List<MilkBottle> full = BottleInventory.SelectFull(profile, substance, null);
            if (full.Count == 0) return Refused(ChateauDrink.NothingToDrinkText(profile, substance));
            if (full.Count < amount)
            {
                return Refused("You only have " + full.Count + " full " + (full.Count == 1 ? "bottle" : "bottles")
                    + (string.IsNullOrEmpty(substance) ? "" : " of " + Text(database, substance))
                    + " to binge on. Use !collection to see what you're holding.");
            }

            List<MilkBottle> drunk = full.Take(amount).ToList();
            foreach (MilkBottle bottle in drunk) bottle.emptiedAt = DateTime.UtcNow;

            string drinker = string.IsNullOrEmpty(profile.displayName) ? profile.userName : profile.displayName;
            var substances = drunk.GroupBy(b => b.substance, StringComparer.OrdinalIgnoreCase).ToList();

            var parts = new List<string>
            {
                drinker + " uncorks [b]" + amount + " bottles[/b] and drinks them down one after another: "
                    + Contents(database, drunk) + ".",
                Flourish(substances.Count == 1 ? Text(database, substances[0].Key) : null, rng),
                DrinkCorruption(profile, drinker, drunk),
            };
            // Before the addiction rolls, so it speaks to what they already craved.
            parts.AddRange(SelfCommandStatusEffects.GetCompletionFragments(profile, DoseStatusContributor.DrinkType,
                string.Join(DoseStatusContributor.SubstanceSeparator.ToString(), substances.Select(s => s.Key))).CompletionAppendix);
            parts.AddRange(RollAddictions(database, profile, drinker, substances, rng));

            database.SetProfile(characterName, profile);
            return new BingeResult { ChannelMessage = string.Join(" ", parts.Where(p => !string.IsNullOrEmpty(p))) };
        }

        private static BingeResult Refused(string text) => new BingeResult { PrivateMessage = text };

        private static string Text(IChateauDatabase database, string substance) =>
            Utils.SubstanceToText(substance, SubstanceBodyparts.ResolveDrinkable(database, substance));

        /// <summary>
        /// "two of the milk and one of the cum from Bob, and one of the pre from Carol". By donor rather
        /// than by bottle, and "one each of the", so ten different bottles don't repeat themselves ten times.
        /// </summary>
        private static string Contents(IChateauDatabase database, List<MilkBottle> drunk)
        {
            var eicons = CollectionInventory.NewEiconCache();
            var donors = new List<string>();
            foreach (var donor in BottleInventory.Group(drunk).GroupBy(g => g.SourceName))
            {
                bool oneEach = donor.Count() > 1 && donor.All(g => g.Count == 1);
                var kinds = donor.Select(g => (oneEach ? "" : CollectionSection.CountWord(g.Count) + " of the ")
                    + Text(database, g.Substance)
                    + (g.CorruptionTag == ChateauCurrency.CorruptTag ? " ([b]corrupt[/b])"
                        : g.CorruptionTag == ChateauCurrency.PurifiedTag ? " ([b]pure[/b])" : "")).ToList();
                donors.Add((oneEach ? "one each of the " : "") + CollectionSection.JoinWithAnd(kinds) + " from "
                    + CollectionInventory.SubjectTextWithEicon(database, donor.Key, MilkBottle.EiconVerb, eicons));
            }
            return donors.Count == 1 ? donors[0]
                : string.Join(", ", donors.Take(donors.Count - 1)) + ", and " + donors[donors.Count - 1];
        }

        private static string Flourish(string onlySubstance, Random rng)
        {
            var flourishes = new List<string>
            {
                "Unbottled, unsealed, and thoroughly enjoyed.",
                "Not a drop wasted!",
                "The empties go in the collection.",
                "Rumors say green clad adventurers will pay a lot for an empty bottle...",
            };
            if (onlySubstance != null) flourishes.Add("Got " + onlySubstance + "?");
            return flourishes[rng.Next(flourishes.Count)];
        }

        /// <summary>Applies each bottle's tag in turn, sharing <c>!drink</c>'s daily limit, and says the total once.</summary>
        private static string DrinkCorruption(Profile profile, string drinker, List<MilkBottle> drunk)
        {
            int corruption = 0, purity = 0;
            bool anySpent = false;
            foreach (MilkBottle bottle in drunk)
            {
                var outcome = ChateauDrink.ApplyDrinkCorruption(
                    profile, bottle.corruptionTag, ChateauCurrency.DrinkCorruptionShiftPerBottle);
                if (outcome.Applied < 0) corruption -= outcome.Applied;
                else purity += outcome.Applied;
                anySpent |= outcome.BudgetSpent;
            }

            var parts = new List<string>();
            if (drunk.Any(b => ChateauDrink.ShiftForTag(b.corruptionTag) < 0)) parts.Add("How delightfully dark and rich~");
            if (drunk.Any(b => ChateauDrink.ShiftForTag(b.corruptionTag) > 0)) parts.Add("So light and invigorating!");

            var gains = new List<string>();
            if (corruption > 0) gains.Add(corruption + " corruption");
            if (purity > 0) gains.Add(purity + " purity");
            if (gains.Count > 0) parts.Add(drinker + " gains " + CollectionSection.JoinWithAnd(gains) + ".");
            if (anySpent)
            {
                parts.Add((gains.Count > 0 ? "The rest had no effect though..." : "No effect though...")
                    + " maybe tomorrow they'll be able to metabolize a bit more.");
            }
            return string.Join(" ", parts);
        }

        /// <summary>
        /// One roll per substance, at <c>!drink</c>'s chance for every bottle of it, for one level at most.
        /// However many land, there is at most one line for the deepened and one for the new.
        /// </summary>
        private static IEnumerable<string> RollAddictions(IChateauDatabase database, Profile profile, string drinker,
            List<IGrouping<string, MilkBottle>> substances, Random rng)
        {
            var deepened = new List<KeyValuePair<string, int>>();
            var formed = new List<string>();
            foreach (var substance in substances)
            {
                if (rng.NextDouble() >= substance.Count() * ChateauCurrency.DrinkAddictionChance) continue;

                Identifier vice = database.GetIdentifier(substance.Key, DoseProcessor.ViceCategory);
                string name = ViceText.ViceName(vice, substance.Key, profile.userName);
                if (DoseProcessor.IntensifyExistingVices(profile, new[] { substance.Key }).Count > 0)
                {
                    deepened.Add(new KeyValuePair<string, int>(name, DoseProcessor.ReadAddictionLevel(profile, substance.Key)));
                }
                else if (vice != null)
                {
                    DoseProcessor.ApplyDose(profile, substance.Key, profile.userName);
                    formed.Add(name);
                }
            }

            string max = "/" + DoseProcessor.MaxAddictionLevel;
            if (deepened.Count == 1)
            {
                yield return "...and " + drinker + " finds themself wanting more " + deepened[0].Key
                    + " already. [sub](addiction " + deepened[0].Value + max + ")[/sub]";
            }
            else if (deepened.Count > 1)
            {
                yield return "...and " + drinker + " finds themself wanting more already: "
                    + CollectionSection.JoinWithAnd(deepened.Select(d => d.Key + " [sub](" + d.Value + max + ")[/sub]").ToList()) + ".";
            }

            if (formed.Count > 0)
            {
                string level = "[sub](addiction 1" + max + (formed.Count > 1 ? " each" : "") + ")[/sub]";
                yield return (deepened.Count > 0 ? "Somewhere along the way, " + drinker + " also" : "...and somewhere along the way, " + drinker)
                    + " picked up a taste for " + CollectionSection.JoinWithAnd(formed) + " that won't be put down. " + level;
            }
        }
    }
}
