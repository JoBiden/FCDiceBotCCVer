using System;
using System.Collections.Generic;
using System.Linq;
using FChatDicebot.BotCommands.Discovery;
using FChatDicebot.Model;

namespace FChatDicebot.Preferences
{
    /// <summary>Everything <c>!preferences</c> and its answers say to residents.</summary>
    public static class PreferenceText
    {
        private const string Noted = "Noted! ";
        private const string WhileActive = ", as long as you've spoken in the channel in the last 30 minutes.";

        public const string OneAnswer =
            "Give us one answer at a time: yes, no, warn, or ask, and then what it's for. For example: !preferences no tail";

        public const string OnePerson =
            "Name one resident at a time, so we know who each answer is for. For example: !preferences yes Queen Contract !lap";

        public const string ResetDone =
            "All forgotten! We'll ask you about everything, and go by your species and F-List gender.";

        public const string AskAllDone = Noted
            + "We'll ask you about every interaction from now on. Your body parts, fluids, and dares stay as they were.";

        // ---- Requests the answers settle ----

        /// <summary>Small print under a result nobody had to consent to by hand.</summary>
        public static string StandingYes(string displayName)
        {
            return displayName + " has a standing yes for this.";
        }

        public static string WarnInitiator(string displayName)
        {
            return "Just so you know, " + displayName + " doesn't usually go for this. We've asked them anyway, but you can take it back with !oops.";
        }

        // ---- What couldn't be read ----

        public static string Unknown(IEnumerable<string> words)
        {
            return "We have no records of " + Or(words.Distinct().Select(w => "'" + w + "'").ToList())
                + ", so nothing was changed. Try !category bodypart or !category substance to see what we know, and put a ! in front of interactions, like !spank.";
        }

        public static string SeveralMeanings(string word, IReadOnlyList<string> kinds, string answer)
        {
            return "We know '" + word + "' as more than one thing: " + And(kinds.Select(k => "a " + KindNoun(k)).ToList())
                + ". Add the one you mean, for example: !preferences " + answer + " " + word + " " + kinds[0];
        }

        // ---- Saved ----

        /// <summary>
        /// The reply to one saved message. <paramref name="typedName"/> is what finds the person again
        /// when typed, and <paramref name="displayName"/> is what they're called.
        /// </summary>
        public static string Saved(PreferenceRequest request, string displayName, string typedName)
        {
            string answer = request.Answer, who = displayName;
            string from = who == null ? "" : " from " + who;
            var lines = new List<string>();

            // A yes to bills gets a warning of its own below.
            List<string> asked = request.Targets.Where(IsConsent)
                .Where(t => t.Kind != PreferenceKind.Bill || answer != PreferenceAnswer.Yes).Select(Phrase).ToList();
            if (asked.Count > 0)
            {
                string what = And(asked) + from;
                switch (answer)
                {
                    case PreferenceAnswer.Yes:
                        lines.Add("We'll !consent to " + what + " for you" + WhileActive);
                        break;
                    case PreferenceAnswer.Warn:
                        lines.Add("We'll let " + (who ?? "residents") + " know that " + And(asked) + (IsSingular(request) ? " isn't" : " aren't")
                            + " usually for you, and still ask you each time.");
                        break;
                    case PreferenceAnswer.No:
                        lines.Add("We'll turn down " + what + " for you from now on.");
                        break;
                    default:
                        lines.Add("We'll ask you about " + what + " each time.");
                        break;
                }
            }

            if (request.Targets.Any(t => t.Kind == PreferenceKind.Person))
            {
                switch (answer)
                {
                    case PreferenceAnswer.Yes:
                        lines.Add("We'll !consent to casual and involved interactions" + from + " for you" + WhileActive
                            + " Anything heavier still needs your !consent, unless you name it here.");
                        break;
                    case PreferenceAnswer.Warn:
                        lines.Add("We'll let " + who + " know that their interactions aren't usually for you, and still ask you each time.");
                        break;
                    case PreferenceAnswer.No:
                        lines.Add("We'll turn down everything" + from + " for you from now on.");
                        break;
                    default:
                        lines.Add("We'll ask you about interactions" + from + " each time.");
                        break;
                }
            }

            List<string> body = request.Targets.Where(t => PreferenceKind.IsBody(t.Kind)).Select(Shown).ToList();
            if (body.Count > 0) lines.Add(SavedBody(answer, body, who, from));

            if (request.Targets.Any(t => t.Kind == PreferenceKind.Dare))
            {
                string dares = who == null ? "other residents' dares" : "dares for " + who;
                lines.Add(PreferenceAnswer.IsReluctant(answer)
                    ? "We'll keep your name out of " + dares + "."
                    : "Your name can come up in " + dares + " again.");
            }

            string reply = lines.Count == 0 ? "" : Noted + string.Join("\n", lines);
            if (request.Targets.Any(t => t.Kind == PreferenceKind.Bill) && answer == PreferenceAnswer.Yes)
            {
                reply += (reply == "" ? "" : "\n\n") + "Noted, but be careful with this one! " + (who ?? "Any resident")
                    + " can now bill you for any amount of currency and anything in your collection, and we'll hand it over without asking" + WhileActive
                    + " If that's not the thrill you're after, send: !preferences ask " + (typedName == null ? "" : typedName + " ") + "bill";
            }
            return reply;
        }

        private static string SavedBody(string answer, IList<string> body, string who, string from)
        {
            switch (answer)
            {
                case PreferenceAnswer.Yes:
                    return who == null ? "We'll remember your " + And(body) + "."
                        : "We'll go by your other answers when something" + from + " calls for your " + Or(body) + ".";
                case PreferenceAnswer.Warn:
                    return "We'll let " + (who ?? "residents") + " know that anything calling for your " + Or(body)
                        + " isn't usually for you, and still ask you each time.";
                case PreferenceAnswer.No:
                    return "We'll turn down anything" + from + " that calls for your " + Or(body) + ".";
                default:
                    return who == null ? "We'll go by your species and F-List gender again for your " + And(body) + "."
                        : "We'll go by your other answers when something" + from + " calls for your " + Or(body) + ".";
            }
        }

        // ---- The readout ----

        /// <param name="nameOf">Login name to what they're called.</param>
        public static string Readout(Profile profile, DiscoveryContext context, Func<string, string> nameOf)
        {
            List<Identifier> parts = DiscoverySupport.InCategory(context, "bodypart", false).OrderBy(i => i.type).ToList();
            IReadOnlyList<string> has = SpeciesBody.Parts(profile, context, "bodypart");
            string body = string.Join(", ", parts.Where(p => has.Contains(p.type) && !SpeciesBody.IsHuman(p.type))
                .Select(p => Utils.BodypartToText(p.type, p)).Concat(new[] { "" }));
            List<string> without = parts.Where(p => !has.Contains(p.type) && SpeciesBody.IsHuman(p.type))
                .Select(p => Utils.BodypartToText(p.type, p)).ToList();
            body += (body == "" ? "" : "and ") + "everything a human has" + (without.Count == 0 ? "" : " except " + Or(without));

            List<Identifier> fluids = DiscoverySupport.InCategory(context, "substance", false).OrderBy(i => i.type).ToList();
            IReadOnlyList<string> makes = SpeciesBody.Fluids(profile, context);
            List<string> made = fluids.Where(f => makes.Contains(f.type)).Select(f => Utils.SubstanceToText(f.type, f)).ToList();

            var sections = new List<string>
            {
                ReadoutText.Section("Body", ReadoutDomain.None) + " " + body,
                ReadoutText.Section("Fluids", ReadoutDomain.None) + " " + (made.Count == 0 ? ReadoutText.None() : string.Join(", ", made)),
            };
            // A yes to a part or fluid isn't consent, and shows above instead.
            List<ResidentPreference> answers = (profile.preferences ?? new List<ResidentPreference>())
                .Where(p => p.person != null || !PreferenceKind.IsBody(p.kind) || p.answer != PreferenceAnswer.Yes)
                .Where(p => p.person != null || p.kind != PreferenceKind.Dare || PreferenceAnswer.IsReluctant(p.answer)).ToList();
            AddAnswers(sections, "Always yes", answers, PreferenceAnswer.Yes, nameOf);
            AddAnswers(sections, "Warn first", answers, PreferenceAnswer.Warn, nameOf);
            AddAnswers(sections, "Always no", answers, PreferenceAnswer.No, nameOf);
            AddAnswers(sections, "Still ask", answers, PreferenceAnswer.Ask, nameOf);

            return ReadoutText.Title("Your Preferences") + "\n" + ReadoutText.Small("Only you can see these.") + "\n\n"
                + string.Join("\n", sections) + "\n\n"
                + ReadoutText.Footer("We ask you each time for anything not specified here. Change anything with !preferences and yes, no, warn, or ask.");
        }

        private static void AddAnswers(List<string> sections, string header, List<ResidentPreference> answers, string answer, Func<string, string> nameOf)
        {
            List<string> listed = answers.Where(p => p.answer == answer).Select(p => Listed(p, nameOf))
                .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
            if (listed.Count > 0) sections.Add(ReadoutText.Section(header, ReadoutDomain.None) + " " + string.Join(", ", listed));
        }

        private static string Listed(ResidentPreference p, Func<string, string> nameOf)
        {
            var target = new PreferenceTarget { Kind = p.kind, Name = p.name };
            string from = p.person == null ? "" : " from " + nameOf(p.person);
            switch (p.kind)
            {
                case PreferenceKind.Person:
                    return (p.answer == PreferenceAnswer.Yes ? "casual and involved interactions" : "everything") + from;
                case PreferenceKind.Tier: return p.name + from;
                case PreferenceKind.Dare: return "your name in dares" + (p.person == null ? "" : " for " + nameOf(p.person));
                case PreferenceKind.Part:
                case PreferenceKind.Fluid: return Shown(target) + (p.person == null ? "" : " for " + nameOf(p.person));
                default: return Phrase(target) + from;
            }
        }

        // ---- After !monsterize ----

        /// <summary>
        /// What to tell someone whose answers disagree with the species they just became, or null when
        /// none do.
        /// </summary>
        public static string SpeciesMismatch(Profile profile, DiscoveryContext context)
        {
            Identifier species = SpeciesBody.SpeciesOf(profile, context);
            if (species == null || profile.preferences == null) return null;

            var reader = new PreferenceReader(context.Identifiers, new ProfileName[0], name => null);
            var lines = new List<string>();
            var names = new List<string>();
            foreach (ResidentPreference p in profile.preferences.Where(p => p.person == null && PreferenceKind.IsBody(p.kind)))
            {
                bool part = p.kind == PreferenceKind.Part;
                bool? has = part ? SpeciesBody.SpeciesHas(species, p.name) : SpeciesBody.Makes(species, p.name);
                if (has == null || has == (p.answer == PreferenceAnswer.Yes)) continue;

                lines.Add("You said " + p.answer + " to " + Shown(new PreferenceTarget { Kind = p.kind, Name = p.name }) + ", but this species "
                    + (has.Value ? (part ? "has it." : "makes it.") : (part ? "doesn't have it." : "doesn't make it.")));
                names.Add(p.name);
                // A shared name needs its kind typed too.
                if (reader.KindsOf(p.name).Count > 1 && !names.Contains(p.kind)) names.Add(p.kind);
            }
            if (lines.Count == 0) return null;

            return "Enjoy your new body! A few of your preferences don't match your new species, " + DiscoverySupport.Render("monster", species) + ":\n"
                + string.Join("\n", lines)
                + "\nKeep them if they still suit you. To go by your new species instead, send: !preferences default " + string.Join(" ", names);
        }

        // ---- Shared pieces ----

        public static string NameOf(ProfileName name)
        {
            string shown = RecipientResolver.StripDisplayName(name.displayName);
            return shown.Length == 0 ? name.userName : shown;
        }

        /// <summary>Whether an answer to this is about consent, other than to a whole person.</summary>
        private static bool IsConsent(PreferenceTarget target)
        {
            return target.Kind != PreferenceKind.Person && target.Kind != PreferenceKind.Dare && !PreferenceKind.IsBody(target.Kind);
        }

        private static bool IsSingular(PreferenceRequest request)
        {
            List<PreferenceTarget> asked = request.Targets.Where(IsConsent).ToList();
            return asked.Count == 1 && asked[0].Kind != PreferenceKind.Tier && asked[0].Kind != PreferenceKind.Bill;
        }

        /// <summary>"!spank", "commitment interactions", "!curse with bimbo" or "bills".</summary>
        private static string Phrase(PreferenceTarget target)
        {
            switch (target.Kind)
            {
                case PreferenceKind.Interaction: return "!" + target.Name;
                case PreferenceKind.Tier: return target.Name + " interactions";
                case PreferenceKind.Bill: return "bills";
                default: return "!" + ConsentAsk.CommandFor(target.Kind) + " with " + target.Name;
            }
        }

        private static string Shown(PreferenceTarget target)
        {
            return target.Kind == PreferenceKind.Part ? Utils.BodypartToText(target.Name) : Utils.SubstanceToText(target.Name);
        }

        private static string KindNoun(string kind)
        {
            return kind == PreferenceKind.Part ? "body part" : kind;
        }

        private static string And(IList<string> items) { return Join(items, "and"); }
        private static string Or(IList<string> items) { return Join(items, "or"); }

        private static string Join(IList<string> items, string word)
        {
            if (items.Count < 3) return string.Join(" " + word + " ", items);
            return string.Join(", ", items.Take(items.Count - 1)) + ", " + word + " " + items.Last();
        }
    }
}
