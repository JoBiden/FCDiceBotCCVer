using System;
using System.Collections.Generic;
using System.Linq;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.BotCommands.Discovery;
using FChatDicebot.Database;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary>
    /// Rolls something out of the Chateau's own data and narrates it as a find. The conceit is
    /// that nothing here is invented: every species, job, room, object and scent already exists
    /// in the Identifiers collection, and an offspring discovery is a real birth read out of
    /// the birth ledger. The resident is only the first to notice.
    ///
    /// Two ways in, resolved in this order:
    /// - a composite discovery registered in <see cref="DiscoveryRegistry"/> ("npc", "scene"),
    ///   which strings several categories into one sentence;
    /// - any identifier category at all ("!discover monster", "!discover attire"), rolled
    ///   generically. New categories added to the Identifiers collection are discoverable the
    ///   moment they exist, with no code change, the same way <c>Identifier.displayText</c>
    ///   already works.
    ///
    /// The composites also include a few short hand-written lists, adapted from the best of the
    /// old <c>!rolltable</c> tables this command replaced.
    /// </summary>
    public class ChateauDiscover : ChatBotCommand
    {
        public ChateauDiscover()
        {
            Name = "discover";
            Aliases = new string[] { "generate" };
            Category = "Information";
            ShortDescription = "Discover something waiting in the Chateau";
            LongDescription = "Randomly discover something that could be found in the Chateau. Specify what you are looking for, and optionally narrow the search to a subcategory or provide an identifier to use it in place of a random outcome. Use !discover with no argument to see the available discovery types.";
            Usage = "!discover\nor\n!discover {subject}\nor\n!discover {subject} {subcategory or identifier}";
            RelatedCommands = new string[] { "category", "identifier", "birthrates" };
            CooldownDuration = null;
            CooldownAppliesTo = null;
            IdentifierCategory = null;
            RequireBotAdmin = false;
            RequireChannelAdmin = false;
            RequireChannel = false;
            LockCategory = CommandLockCategory.NONE;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            var context = new DiscoveryContext(MonDB.GetDatabase(), new Random())
            {
                Asker = address.character,
                RecentSpeakers = commandController.MessageCameFromChannel(address)
                    ? bot.RecentSpeakers.In(address.channel, DateTime.UtcNow)
                    : new List<string>(),
                GenderOf = bot.Genders.Of
            };
            string message = Execute(context, terms);
            SendMessageToChannelOrUser(bot, commandController, address, message);
        }

        /// <summary>
        /// Pure entry point: everything the command does, with the data and the randomness handed
        /// in. <paramref name="terms"/> arrives already lowercased by the dispatcher.
        /// </summary>
        public static string Execute(DiscoveryContext context, string[] terms)
        {
            if (terms == null || terms.Length == 0)
                return BuildSubjectListing();

            int subjectIndex = SubjectIndex(context, terms);
            string subject = terms[subjectIndex];
            context.Filter = FilterWithout(terms, subjectIndex);

            IDiscovery discovery = DiscoveryRegistry.Resolve(subject);
            if (discovery != null)
                return discovery.Discover(context);

            if (CategoryExists(context, subject))
                return DiscoverInCategory(context, subject);

            return "We keep no records under '" + subject + "'. "
                + "Use !discover on its own to see what you can look for.";
        }

        /// <summary>
        /// Which word is the subject, wherever it sits: a composite if there is one, and otherwise a
        /// category. Several species are also categories ("slime"), so between two categories the
        /// subject is the one holding an entry by the other's name.
        /// </summary>
        private static int SubjectIndex(DiscoveryContext context, string[] terms)
        {
            List<int> all = Enumerable.Range(0, terms.Length).ToList();
            // "toy" is also an object and "offspring" also a bond, so "object toy" means the object.
            int composite = all.FindIndex(i => DiscoveryRegistry.Resolve(terms[i]) != null
                && !all.Any(j => j != i && DiscoveryRegistry.Resolve(terms[j]) == null
                    && CategoryExists(context, terms[j]) && DiscoverySupport.HoldsNamed(context, terms[j], terms[i])));
            if (composite >= 0) return composite;

            List<int> categories = all.Where(i => CategoryExists(context, terms[i])).ToList();
            if (categories.Count == 0) return 0;
            int holder = categories.FindIndex(i => DiscoverySupport.HoldsNamed(context, terms[i], FilterWithout(terms, i)));
            return holder >= 0 ? categories[holder] : categories[0];
        }

        private static string FilterWithout(string[] terms, int subjectIndex)
        {
            return terms.Length < 2 ? null : string.Join(" ", terms.Where((t, i) => i != subjectIndex));
        }

        private const string FiledUnder = "Filed under {category}, one entry catches your eye: {entry}.";

        private static readonly string[] CategoryFormats =
        {
            FiledUnder,
            "You put all the known {categories} in a hat, shuffle around, and pull out {entry}!",
            "Looking for {a} {category}? Try {entry}."
        };

        // The only wording that reads properly for a category that describes rather than names
        // ("aquatic", "topfloor"), so it is what any category missing below falls back to.
        private static readonly string[] AnyCategoryFormats = { FiledUnder };

        /// <summary>Categories that work as a noun in a sentence, with their plurals.</summary>
        internal static readonly Dictionary<string, string> NounCategories =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "alraune", "alraunes" }, { "angel", "angels" }, { "arachne", "arachnes" },
                { "attire", "attire" }, { "beast", "beasts" }, { "bird", "birds" },
                { "bodypart", "bodyparts" }, { "bond", "bonds" }, { "cat", "cats" },
                { "construct", "constructs" }, { "cow", "cows" }, { "currency", "currencies" },
                { "curse", "curses" }, { "dog", "dogs" }, { "dragon", "dragons" },
                { "elemental", "elementals" }, { "fox", "foxes" }, { "giant", "giants" },
                { "horse", "horses" }, { "insect", "insects" }, { "interaction", "interactions" },
                { "job", "jobs" }, { "location", "locations" }, { "mimic", "mimics" },
                { "monster", "monsters" }, { "mount", "mounts" }, { "object", "objects" },
                { "parasite", "parasites" }, { "plant", "plants" }, { "scent", "scents" },
                { "slime", "slimes" }, { "snake", "snakes" }, { "substance", "substances" },
                { "vice", "vices" }, { "worm", "worms" }
            };

        /// <summary>
        /// A single entry from one identifier category, with whatever the Chateau knows about
        /// it. This is the generic half of the command: it has no per-category code, so every
        /// category in the Identifiers collection is discoverable and a new one needs no deploy.
        /// </summary>
        public static string DiscoverInCategory(DiscoveryContext context, string category)
        {
            Identifier picked;
            string rendered = DiscoverySupport.PickRendered(context, category, true, out picked);
            if (rendered == null)
                return DiscoverySupport.NothingFound(category, context.Filter);

            string wording = DiscoverySupport.RenderCategory(category, picked);
            if (wording == "location")
                rendered = DiscoverySupport.PlaceName(rendered);
            else if (wording == "job")
                rendered = DiscoverySupport.JobNoun(rendered);

            string plural;
            bool isNoun = NounCategories.TryGetValue(category, out plural);
            string line = DiscoveryFormat.FillOne(isNoun ? CategoryFormats : AnyCategoryFormats, context.Rng,
                new Dictionary<string, string>
                {
                    { "category", category },
                    { "categories", plural },
                    { "entry", rendered }
                });

            if (picked != null && !string.IsNullOrEmpty(picked.eicon))
                line += " " + picked.eicon;

            if (picked != null && !string.IsNullOrEmpty(picked.description))
                line += "\n" + picked.description;

            return line;
        }

        /// <summary>Whether a word names a category any identifier actually carries.</summary>
        public static bool CategoryExists(DiscoveryContext context, string category)
        {
            if (context == null || string.IsNullOrEmpty(category)) return false;
            return context.Identifiers.Any(i => i != null && i.categories != null
                && i.categories.Any(c => string.Equals(c, category, StringComparison.OrdinalIgnoreCase)));
        }

        /// <summary>The no-argument readout: each composite and what goes into it.</summary>
        public static string BuildSubjectListing()
        {
            var lines = new List<string> { "What can be discovered:" };
            lines.AddRange(DiscoveryRegistry.All().Select(d => d.Label + " - " + d.MadeFrom));
            lines.Add("{Category} - identifier");
            lines.Add("Optionally, decide a subcategory or identifier for one of the rolls in advance, "
                + "e.g. !discover npc harpy or !discover encounter aquatic");
            return string.Join("\n", lines);
        }
    }
}
