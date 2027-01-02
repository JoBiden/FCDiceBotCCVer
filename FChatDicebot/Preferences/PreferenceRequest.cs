using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FChatDicebot.Model;

namespace FChatDicebot.Preferences
{
    /// <summary>One thing an answer is for. <see cref="Name"/> is null for bills, dares and whole people.</summary>
    public class PreferenceTarget
    {
        public string Kind;
        public string Name;
    }

    /// <summary>What a <c>!preferences</c> message asks for, or the reason it couldn't be read.</summary>
    public class PreferenceRequest
    {
        /// <summary>Set when nothing may change, and holds the whole reply.</summary>
        public string Error;
        public string Answer;
        /// <summary>The login name of the one resident this is about, or null for everyone.</summary>
        public string Person;
        public List<PreferenceTarget> Targets = new List<PreferenceTarget>();
        /// <summary>"ask all" or "default all".</summary>
        public bool AskAll;
        public bool Reset;
    }

    /// <summary>
    /// Reads the words after <c>!preferences</c>, in any order. Free of the bot and the database.
    /// </summary>
    public class PreferenceReader
    {
        private static readonly Dictionary<string, string> Answers = new Dictionary<string, string>
        {
            { "ask", PreferenceAnswer.Ask }, { "default", PreferenceAnswer.Ask }, { "yes", PreferenceAnswer.Yes },
            { "warn", PreferenceAnswer.Warn }, { "no", PreferenceAnswer.No },
        };

        /// <summary>The words that say which kind of thing a shared name means.</summary>
        private static readonly Dictionary<string, string> KindWords = new Dictionary<string, string>
        {
            { "part", PreferenceKind.Part }, { "bodypart", PreferenceKind.Part },
            { "fluid", PreferenceKind.Fluid }, { "substance", PreferenceKind.Fluid },
            { "scent", PreferenceKind.Scent }, { "vice", PreferenceKind.Vice },
            { "curse", PreferenceKind.Curse }, { "parasite", PreferenceKind.Parasite },
        };

        private static readonly Dictionary<string, string> KindByCategory =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "bodypart", PreferenceKind.Part }, { "break", PreferenceKind.Part }, { "substance", PreferenceKind.Fluid },
                { "scent", PreferenceKind.Scent }, { "vice", PreferenceKind.Vice },
                { "curse", PreferenceKind.Curse }, { "parasite", PreferenceKind.Parasite },
            };

        private const string All = "all";
        private const string Reset = "reset";
        private static readonly string[] Bills = { "bill", "bills" };
        private static readonly string[] Dares = { "dare", "dares" };

        // Our own replies say "!lap from Queen Contract", so these can be typed back at us.
        private static readonly string[] Fillers = { "from", "with", "and" };

        /// <summary>Every word with a meaning of its own, which no identifier may share.</summary>
        public static IEnumerable<string> Keywords
        {
            get { return Answers.Keys.Concat(KindWords.Keys).Concat(Bills).Concat(Dares).Concat(PreferenceRules.Tiers).Concat(Fillers).Concat(new[] { All, Reset }); }
        }

        private static readonly Regex UserTag = new Regex(@"\[user\](.*?)\[/user\]", RegexOptions.IgnoreCase);

        /// <summary>The longest name made of several words, like "lower back", that identifiers run together.</summary>
        private const int MaximumWords = 3;

        private readonly Dictionary<string, List<string>> _kindsByName = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ProfileName> _names;
        private readonly Func<string, string> _findInteraction;

        /// <param name="findInteraction">A command's name or alias to the interaction it files answers
        /// under, or null when it isn't one.</param>
        public PreferenceReader(IEnumerable<Identifier> identifiers, IEnumerable<ProfileName> names, Func<string, string> findInteraction)
        {
            foreach (Identifier identifier in identifiers.Where(i => i?.type != null && i.categories != null))
            {
                List<string> kinds = identifier.categories.Where(KindByCategory.ContainsKey).Select(c => KindByCategory[c]).ToList();
                if (kinds.Count == 0) continue;
                List<string> known;
                if (!_kindsByName.TryGetValue(identifier.type, out known)) _kindsByName[identifier.type] = known = new List<string>();
                known.AddRange(kinds.Except(known));
            }
            _names = names.Where(n => !string.IsNullOrWhiteSpace(n?.userName)).ToList();
            _findInteraction = findInteraction;
        }

        /// <summary>The kinds of thing known by this name.</summary>
        public IReadOnlyList<string> KindsOf(string name)
        {
            List<string> kinds;
            return _kindsByName.TryGetValue(name, out kinds) ? kinds : new List<string>();
        }

        public PreferenceRequest Read(string[] rawTerms)
        {
            var request = new PreferenceRequest();
            var people = new List<string>();
            string text = UserTag.Replace(string.Join(" ", rawTerms ?? new string[0]).Replace("[noparse]", "").Replace("[/noparse]", ""), tag =>
            {
                people.Add(tag.Groups[1].Value.Trim());
                return " ";
            });
            List<string> words = text.Split(new[] { ' ', ',', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).ToList();

            foreach (string tagged in people)
            {
                if (!_names.Any(n => Same(n.userName, tagged)))
                {
                    request.Error = ChateauInteractionHandler.notFoundText(tagged);
                    return request;
                }
            }

            TakeWholeNames(words, people);
            JoinNames(words);
            if (!TakeBareName(words, people, request)) return request;

            List<string> unknown = words.Where(w => !IsKnown(w)).ToList();
            List<string> kinds = words.Where(w => KindWords.ContainsKey(Lower(w))).Select(w => KindWords[Lower(w)]).ToList();
            List<string> things = words.Where(w => !IsKeyword(w) && KindsOf(w).Count > 0).ToList();
            // A kind with nothing to sort out means nothing, as when "no curse" was meant as "no !curse".
            if (things.Count == 0) unknown.AddRange(words.Where(w => KindWords.ContainsKey(Lower(w))));
            if (unknown.Count > 0)
            {
                request.Error = PreferenceText.Unknown(unknown);
                return request;
            }

            people = people.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (people.Count > 1)
            {
                request.Error = PreferenceText.OnePerson;
                return request;
            }
            request.Person = people.Select(p => _names.First(n => Same(n.userName, p)).userName).FirstOrDefault();

            List<string> lower = words.Select(Lower).ToList();
            List<string> answers = lower.Where(Answers.ContainsKey).Select(w => Answers[w]).Distinct().ToList();
            request.Answer = answers.FirstOrDefault();

            bool all = lower.Contains(All);
            request.Reset = lower.Contains(Reset);
            if (request.Reset || all)
            {
                bool alone = people.Count == 0 && lower.All(w => w == (request.Reset ? Reset : All) || (!request.Reset && Answers.ContainsKey(w)));
                request.AskAll = all && alone && answers.Count == 1 && request.Answer == PreferenceAnswer.Ask;
                if (!alone || (all && !request.AskAll)) request.Error = PreferenceText.OneAnswer;
                return request;
            }

            foreach (string word in lower.Where(PreferenceRules.Tiers.Contains)) Add(request, PreferenceKind.Tier, word);
            if (lower.Any(Bills.Contains)) Add(request, PreferenceKind.Bill, null);
            if (lower.Any(Dares.Contains)) Add(request, PreferenceKind.Dare, null);
            // "yes !dose milk" is about that vice, not about every !dose.
            List<string> interactions = lower.Where(w => w.StartsWith("!")).Select(w => _findInteraction(w.Substring(1))).ToList();
            kinds.AddRange(interactions.Select(ConsentAsk.KindGivenBy).Where(k => k != null));
            foreach (string interaction in interactions)
            {
                string given = ConsentAsk.KindGivenBy(interaction);
                if (given == null || !things.Any(t => KindsOf(t).Contains(given))) Add(request, PreferenceKind.Interaction, interaction);
            }
            foreach (string word in things)
            {
                IReadOnlyList<string> meanings = KindsOf(word);
                List<string> meant = meanings.Count == 1 ? meanings.ToList() : meanings.Intersect(kinds).ToList();
                if (meant.Count == 0)
                {
                    request.Error = PreferenceText.SeveralMeanings(word, meanings, answers.Count == 1 ? request.Answer : PreferenceAnswer.No);
                    return request;
                }
                string name = _kindsByName.Keys.First(k => Same(k, word)).ToLowerInvariant();
                foreach (string kind in meant) Add(request, kind, name);
            }
            if (request.Targets.Count == 0 && request.Person != null) Add(request, PreferenceKind.Person, null);

            if (answers.Count != 1 || request.Targets.Count == 0) request.Error = PreferenceText.OneAnswer;
            else if (request.Person != null && request.Targets.Any(t => t.Kind == PreferenceKind.Dare)) request.Error = PreferenceText.DaresAreForEveryone;
            return request;
        }

        private static void Add(PreferenceRequest request, string kind, string name)
        {
            if (!request.Targets.Any(t => t.Kind == kind && t.Name == name))
                request.Targets.Add(new PreferenceTarget { Kind = kind, Name = name });
        }

        /// <summary>
        /// Takes out names typed in full, before any word in them is read as something else ("Alice
        /// Tail"). A name made only of our own words ("No Tail") needs its tag.
        /// </summary>
        private void TakeWholeNames(List<string> words, List<string> people)
        {
            for (int length = words.Count; length > 0; length--)
            {
                for (int start = 0; start + length <= words.Count; start++)
                {
                    List<string> span = words.GetRange(start, length);
                    if (span.Any(w => w.StartsWith("!")) || span.All(IsKnown)) continue;
                    string typed = string.Join(" ", span);
                    List<string> matches = _names.Where(n => Same(n.userName, typed)).Select(n => n.userName).ToList();
                    if (matches.Count == 0)
                        matches = _names.Where(n => Same(RecipientResolver.StripDisplayName(n.displayName), typed)).Select(n => n.userName).ToList();
                    if (matches.Count != 1) continue;
                    people.Add(matches[0]);
                    words.RemoveRange(start, length);
                    start--;
                }
            }
        }

        /// <summary>Puts "lust essence" back together as the identifier "lustessence".</summary>
        private void JoinNames(List<string> words)
        {
            for (int length = MaximumWords; length > 1; length--)
            {
                for (int start = 0; start + length <= words.Count; start++)
                {
                    List<string> span = words.GetRange(start, length);
                    string joined = string.Concat(span);
                    if (span.All(IsKnown) || KindsOf(joined).Count == 0) continue;
                    words.RemoveRange(start, length);
                    words.Insert(start, joined);
                }
            }
        }

        /// <summary>
        /// Takes out a name typed in part, the way every other command reads one. False when it could
        /// be several residents.
        /// </summary>
        private bool TakeBareName(List<string> words, List<string> people, PreferenceRequest request)
        {
            if (people.Count > 0) return true;
            string[] terms = words.ToArray();
            RecipientResolution found = RecipientResolver.Resolve(terms, words.Where(w => IsKnown(w) || w.StartsWith("!")), _names);
            if (found.IsAmbiguous)
            {
                request.Error = ChateauInteractionHandler.ambiguousNameText(found.TypedText, found.Candidates
                    .Select(c => _names.First(n => n.userName == c)).Select(PreferenceText.NameOf).ToList());
                return false;
            }
            if (found.ResolvedName == null) return true;

            string rest = UserTag.Replace(string.Join(" ", found.Terms), " ");
            people.AddRange(found.ResolvedNames);
            words.Clear();
            words.AddRange(rest.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
            return true;
        }

        private static bool IsKeyword(string word)
        {
            return Keywords.Contains(Lower(word));
        }

        private bool IsKnown(string word)
        {
            if (word.StartsWith("!")) return _findInteraction(Lower(word.Substring(1))) != null;
            return IsKeyword(word) || KindsOf(word).Count > 0;
        }

        private static string Lower(string word)
        {
            return word.ToLowerInvariant();
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
