using System;
using System.Collections.Generic;
using System.Linq;
using FChatDicebot.Model;
using FChatDicebot.Preferences;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>
    /// An interaction to try, the identifier it needs, and someone to try it with. Only a suggestion:
    /// the command still has to be typed, and the other resident still has to <c>!consent</c>.
    /// </summary>
    public class DareDiscovery : IDiscovery
    {
        public string Key { get { return "dare"; } }
        public string[] Aliases { get { return new string[0]; } }
        public string Label { get { return "Dare"; } }
        public string MadeFrom { get { return "interaction, identifier, someone to try it with (a light one, or name a tier: casual, involved, commitment, or consequence)"; } }

        /// <summary>One interaction a dare can suggest.</summary>
        public sealed class Dare
        {
            public string Verb;
            /// <summary>Matches the processor's InvestmentLevel, which a test checks.</summary>
            public string Tier;
            /// <summary>{who} is the other resident. {identifier} is rolled from <see cref="Category"/>.</summary>
            public string Wording;
            public string Category;
            /// <summary>Whether a dare with no tier named can be this one.</summary>
            public bool Light;
            /// <summary>For a category most of which would make no sense, the identifiers that do.</summary>
            public string[] Only;
            /// <summary>Whose body the substance or bodypart belongs to, when it has to be theirs.</summary>
            public Source From;
            /// <summary>What the command needs in quotes, for the resident to replace.</summary>
            public string Quoted;
        }

        public enum Source { Anywhere, Them, You }

        private static readonly string[] Foods = { "milk", "meat", "dairy", "veggie", "grain", "sweet" };

        // Golden is left out on purpose, both the command and the substance.
        private const string NeverSuggested = "golden";

        // A mark needs skin to go on.
        private static readonly string[] NotMarked = { "mind", "soul", "eye" };

        public static readonly IReadOnlyList<Dare> All = new[]
        {
            new Dare { Tier = "casual", Light = true, Verb = "kiss", Wording = "Kiss {who}." },
            new Dare { Tier = "casual", Light = true, Verb = "cuddle", Wording = "Cuddle up with {who}." },
            new Dare { Tier = "casual", Light = true, Verb = "handhold", Wording = "Hold hands with {who}." },
            new Dare { Tier = "casual", Light = true, Verb = "spank", Wording = "Give {who} a spanking." },
            new Dare { Tier = "casual", Light = true, Verb = "bully", Wording = "Bully {who} a little." },
            new Dare { Tier = "casual", Light = true, Verb = "boobhat", Wording = "Rest your chest on top of {who}." },
            new Dare { Tier = "casual", Light = true, Verb = "lick", Wording = "Give {who} a lick." },
            new Dare { Tier = "casual", Light = true, Verb = "pet", Wording = "Pet {who}." },
            new Dare { Tier = "casual", Light = true, Verb = "lap", Wording = "Pull {who} onto your lap." },
            new Dare { Tier = "casual", Light = true, Verb = "sit", Wording = "Take a seat on {who}, right in their lap." },

            new Dare { Tier = "involved", Light = true, Verb = "climax", Wording = "Bring {who} to orgasm." },
            new Dare { Tier = "involved", Light = true, Verb = "climaxfor", Wording = "Bring yourself to orgasm for {who}." },
            new Dare { Tier = "involved", Light = true, Verb = "givepanties", Wording = "Gift {who} your panties." },
            new Dare { Tier = "involved", Light = true, Verb = "feed", Category = "substance", Only = Foods, Wording = "Feed {who} some {identifier}." },
            new Dare { Tier = "involved", Light = true, Verb = "milk", Category = "substance", From = Source.Them, Wording = "Milk some {identifier} from {who}." },
            new Dare { Tier = "involved", Light = true, Verb = "drinkfrom", Category = "substance", From = Source.Them, Wording = "Drink some {identifier} straight from {who}." },
            new Dare { Tier = "involved", Light = true, Verb = "letdrink", Category = "substance", From = Source.You, Wording = "Let {who} drink some {identifier} straight from you." },
            new Dare { Tier = "involved", Light = true, Verb = "dressup", Category = "attire", Wording = "Dress {who} in {identifier}." },
            new Dare { Tier = "involved", Verb = "givebra", Wording = "Gift {who} your bra." },
            new Dare { Tier = "involved", Verb = "givesocks", Wording = "Gift {who} your socks." },
            new Dare { Tier = "involved", Verb = "giveshoes", Wording = "Gift {who} your shoes." },
            new Dare { Tier = "involved", Verb = "givehat", Wording = "Gift {who} your hat." },
            new Dare { Tier = "involved", Verb = "portrait", Wording = "Ask {who} to pose for a portrait." },
            new Dare { Tier = "involved", Verb = "autograph", Wording = "Ask {who} for their autograph." },
            new Dare { Tier = "involved", Verb = "shedding", Wording = "Ask {who} for something they've shed." },

            new Dare { Tier = "commitment", Verb = "mark", Category = "bodypart", From = Source.Them, Wording = "Mark {who} on the {identifier}." },
            new Dare { Tier = "commitment", Verb = "bond", Category = "bond", Wording = "Declare that {who} is your {identifier}." },
            new Dare { Tier = "commitment", Verb = "employ", Category = "job", Wording = "Hire {who} as {a} {identifier}." },
            new Dare { Tier = "commitment", Verb = "train", Category = "training", Wording = "Teach {who} how to {identifier}." },
            new Dare { Tier = "commitment", Verb = "breed", Category = "monster", Wording = "Breed {who} with new {identifier} life." },
            new Dare { Tier = "commitment", Verb = "corrupt", Wording = "Corrupt {who} a little." },
            new Dare { Tier = "commitment", Verb = "purify", Wording = "Purify {who} a little." },
            new Dare { Tier = "commitment", Verb = "consume", Category = "bodypart", From = Source.You, Wording = "Devour {who} with your {identifier}." },
            new Dare { Tier = "commitment", Verb = "objectify", Category = "object", Wording = "Turn {who} into {a} {identifier}." },
            new Dare { Tier = "commitment", Verb = "plant", Category = "plant", Wording = "Turn {who} into {a} {identifier}." },
            new Dare { Tier = "commitment", Verb = "petrify", Category = "location", Wording = "Turn {who} into a statue {identifier}." },
            new Dare { Tier = "commitment", Verb = "entitle", Quoted = "Your Title Here", Wording = "Give {who} a new title." },
            new Dare { Tier = "commitment", Verb = "givestatuette", Wording = "Give {who} the statuette of yourself that you carry." },

            new Dare { Tier = "consequence", Verb = "monsterize", Category = "monster", Wording = "Turn {who} into {a} {identifier}." },
            new Dare { Tier = "consequence", Verb = "rename", Quoted = "Their New Name", Wording = "Give {who} a new name." },
            new Dare { Tier = "consequence", Verb = "odorize", Category = "scent", Wording = "Cover {who} in {identifier}." },
            new Dare { Tier = "consequence", Verb = "break", Category = "break", From = Source.Them, Wording = "Leave {who} with a broken {identifier} for a few days." },
            new Dare { Tier = "consequence", Verb = "dose", Category = "vice", Wording = "Get {who} hooked on {identifier}." },
            new Dare { Tier = "consequence", Verb = "infest", Category = "parasite", Wording = "Infest {who} with {identifier}." },
            new Dare { Tier = "consequence", Verb = "curse", Category = "curse", Wording = "Place the {identifier} curse on {who}." },
        };

        private static readonly string[] Openings =
        {
            "A folded card slides under your door. It reads: ",
            "The Chateau whispers a dare: "
        };

        public string Discover(DiscoveryContext context)
        {
            string asked = context.Filter;
            List<string> words = Words(context);
            List<Dare> pool = Narrow(context);
            List<ResidentPreference> own = OwnAnswers(context, words);

            foreach (Profile partner in Partners(context))
            {
                foreach (Dare dare in DiscoverySupport.Shuffled(pool, context.Rng))
                {
                    string type = null, rendered = null;
                    if (dare.Category == null ? !Welcome(context, dare, partner, own, null)
                        : !RollIdentifier(context, dare, partner, own, out type, out rendered)) continue;
                    return Word(context, dare, partner, type, rendered);
                }
            }

            return string.IsNullOrEmpty(asked)
                ? "The Chateau is too quiet for a Dare right now. Try again when more of the residents are active."
                : "We couldn't come up with a dare matching '" + asked + "'. Try !discover dare on its own, or name a tier: casual, involved, commitment, or consequence.";
        }

        /// <summary>
        /// The dares the extra words leave: any of them can be a tier or an interaction, and what
        /// remains names an identifier, which stays behind in the context's filter.
        /// </summary>
        private static List<Dare> Narrow(DiscoveryContext context)
        {
            List<string> words = Words(context);
            string tier = words.FirstOrDefault(w => All.Any(d => d.Tier == w));
            words.Remove(tier);
            string verb = words.FirstOrDefault(w => All.Any(d => d.Verb == w));
            words.Remove(verb);
            context.Filter = words.Count == 0 ? null : string.Join(" ", words);

            List<Dare> pool = All.Where(d => (tier == null || d.Tier == tier) && (verb == null || d.Verb == verb)).ToList();
            if (context.Filter != null)
            {
                List<Dare> naming = pool.Where(d => d.Category != null && DiscoverySupport.HoldsNamed(context, d.Category, context.Filter)).ToList();
                pool = naming.Count > 0 ? naming
                    : pool.Where(d => d.Category != null && DiscoverySupport.InCategory(context, d.Category, true).Count > 0).ToList();
            }

            if (tier != null || verb != null) return pool;
            List<Dare> light = pool.Where(d => d.Light).ToList();
            return light.Count > 0 ? light : pool;
        }

        private static List<string> Words(DiscoveryContext context)
        {
            return (context.Filter ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        }

        /// <summary>
        /// The asker's answers that count against a dare: all but the ones about what they just asked
        /// for by name. Answers about one resident stay, since nobody asks for a partner.
        /// </summary>
        private static List<ResidentPreference> OwnAnswers(DiscoveryContext context, List<string> words)
        {
            bool verbNamed = words.Any(w => All.Any(d => d.Verb == w));
            return (context.GetProfile(context.Asker)?.preferences ?? new List<ResidentPreference>())
                .Where(p => p.person != null || (!words.Any(w => DiscoverySupport.SameName(w, p.name))
                    && !DiscoverySupport.SameName(context.Filter, p.name)
                    && !(verbNamed && p.kind == PreferenceKind.Tier)))
                .ToList();
        }

        /// <summary>
        /// Whether neither of them has said no to this, or asked for a warning. The asker's answers
        /// count as if it were being done to them: someone who won't be spanked isn't dared to spank.
        /// </summary>
        private static bool Welcome(DiscoveryContext context, Dare dare, Profile partner, List<ResidentPreference> own, string identifier)
        {
            ConsentAsk theirs = ConsentAsk.Of(context.Asker, dare.Verb, identifier, dare.Tier);
            ConsentAsk yours = ConsentAsk.Of(partner.userName, dare.Verb, identifier, dare.Tier);
            // What the asker's own body has says nothing about their partner's.
            if (PreferenceKind.IsBody(yours.ThingKind)) yours.ThingKind = null;
            return !PreferenceAnswer.IsReluctant(PreferenceRules.Decide(partner.preferences, theirs))
                && !PreferenceAnswer.IsReluctant(PreferenceRules.Decide(own, yours));
        }

        /// <summary>
        /// Registered residents who spoke lately and don't mind being named, in random order, and then
        /// the NPCs.
        /// </summary>
        private static IEnumerable<Profile> Partners(DiscoveryContext context)
        {
            foreach (string name in DiscoverySupport.Shuffled(context.RecentSpeakers, context.Rng))
            {
                if (string.Equals(name, context.Asker, StringComparison.OrdinalIgnoreCase)) continue;
                Profile resident = context.GetProfile(name);
                if (resident != null && !resident.isNpc && PreferenceRules.CanBeDared(resident, context.Asker)) yield return resident;
            }
            foreach (Profile npc in DiscoverySupport.Shuffled(context.Npcs, context.Rng))
            {
                if (!string.Equals(npc.userName, context.Asker, StringComparison.OrdinalIgnoreCase)) yield return npc;
            }
        }

        private static bool RollIdentifier(DiscoveryContext context, Dare dare, Profile partner, List<ResidentPreference> own, out string type, out string rendered)
        {
            type = rendered = null;
            // Someone who names an identifier wants that one, whether or not we would have suggested it.
            bool named = context.Filter != null && DiscoverySupport.HoldsNamed(context, dare.Category, context.Filter);

            IEnumerable<string> allowed = dare.Only;
            if (dare.From == Source.Them) allowed = Body(partner, context, dare.Category);
            if (dare.From == Source.You) allowed = Body(context.GetProfile(context.Asker), context, dare.Category);

            var except = new List<string> { NeverSuggested };
            if (!named && dare.Verb == "mark") except.AddRange(NotMarked);
            if (!named && allowed != null)
                except.AddRange(DiscoverySupport.InCategory(context, dare.Category, false)
                    .Select(i => i.type).Where(t => !allowed.Contains(t, StringComparer.OrdinalIgnoreCase)));

            except.AddRange(DiscoverySupport.InCategory(context, dare.Category, true)
                .Select(i => i.type).Where(t => !Welcome(context, dare, partner, own, t)));

            Identifier picked;
            rendered = DiscoverySupport.PickRendered(context, dare.Category, true, out picked, except.ToArray());
            if (rendered == null) return false;

            type = picked.type;
            switch (dare.Category)
            {
                case "job": rendered = DiscoverySupport.JobNoun(rendered); break;
                case "bond": rendered = Utils.BondToText(type, true, picked); break;
                case "break": rendered = Utils.BodypartToText(type, picked); break;
                case "parasite": rendered = ParasiteText.ParasiteName(type); break;
                // "someone's musk": whoever does the odorizing, which is the resident being dared.
                case "scent": rendered = rendered.Replace("someone's ", "your "); break;
            }
            return true;
        }

        private static IEnumerable<string> Body(Profile owner, DiscoveryContext context, string category)
        {
            return category == "substance" ? SpeciesBody.Fluids(owner, context) : SpeciesBody.Parts(owner, context, category);
        }

        private static string Word(DiscoveryContext context, Dare dare, Profile partner, string type, string rendered)
        {
            string who = RecipientResolver.StripDisplayName(partner.displayName);
            if (who.Length == 0) who = partner.userName;

            string line = DiscoverySupport.PickOne(Openings.ToList(), context.Rng) + "[b]\""
                + DiscoveryFormat.Fill(dare.Wording, new Dictionary<string, string> { { "who", who }, { "identifier", rendered } })
                + "\"[/b]\n";

            // An NPC has nobody behind them to answer !consent.
            if (partner.isNpc) return line + "This one is between you and " + who + ", no command needed.";

            return line + "If you dare: !" + dare.Verb + " " + TypedName(context, dare, partner, who)
                + (type == null ? "" : " " + type)
                + (dare.Quoted == null ? "" : " \"" + dare.Quoted + "\"");
        }

        /// <summary>
        /// The name to type: the one on show, unless typing it would find somebody else too. A name
        /// with a word the command would read as something else ("Descending Angel" to
        /// <c>!monsterize</c>) needs its tag.
        /// </summary>
        private static string TypedName(DiscoveryContext context, Dare dare, Profile partner, string shown)
        {
            string tag = "[user]" + partner.userName + "[/user]";
            int number;
            if (shown.Split(' ').Any(w => int.TryParse(w, out number) || RecipientResolver.IsReserved(w)
                || (dare.Category != null && DiscoverySupport.InCategory(context, dare.Category, false)
                    .Any(i => string.Equals(i.type, w, StringComparison.OrdinalIgnoreCase)))))
                return "[noparse]" + tag + "[/noparse]";

            bool shared = context.KnownNames.Any(n => n != null
                && !string.Equals(n.userName, partner.userName, StringComparison.OrdinalIgnoreCase)
                && (string.Equals(n.userName, shown, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(RecipientResolver.StripDisplayName(n.displayName), shown, StringComparison.OrdinalIgnoreCase)));
            return shared ? "[noparse]" + tag + "[/noparse]" : shown;
        }
    }
}
