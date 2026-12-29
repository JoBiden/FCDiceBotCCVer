using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>
    /// Fills a whole-sentence format such as "Entering {location}, you spot {a} {monster}."
    /// Each discovery owns a list of these and places its tokens wherever the sentence wants
    /// them, so the only shared rules are the ones no format should have to think about:
    ///
    /// - <c>{a}</c> becomes the article for the token after it: "a", "an", "some" for a mass
    ///   noun, or nothing for a role that takes none ("working as livestock"). One lowercase
    ///   word may sit between them ("{a} cute {monster}").
    /// - A noun directly followed by <c>{job}</c> only modifies the job, so it takes an
    ///   ordinary article: "some sentient armor", but "a sentient armor maid".
    /// - A token that opens a sentence is capitalized.
    /// </summary>
    public static class DiscoveryFormat
    {
        private static readonly string[] MassNouns =
        {
            "trash", "clothing", "tableware", "furniture", "armor", "sentient armor", "sentient lava"
        };

        private static readonly string[] NoArticle = { "livestock", "arm candy", "attire" };

        private static readonly Regex Token = new Regex(@"(?<a>\{a\} (?<adjective>[a-z]+ )?)?\{(?<key>\w+)\}");

        /// <summary>Pick one format at random and fill it.</summary>
        public static string FillOne(IList<string> formats, Random rng, Dictionary<string, string> values)
        {
            return Fill(formats[(rng ?? new Random()).Next(formats.Count)], values);
        }

        public static string Fill(string format, Dictionary<string, string> values)
        {
            return Token.Replace(format, match =>
            {
                string value = values[match.Groups["key"].Value];
                if (match.Groups["a"].Success)
                {
                    bool modifiesJob = format.Substring(match.Index + match.Length).StartsWith(" {job}", StringComparison.Ordinal);
                    string adjective = match.Groups["adjective"].Value;
                    value = Article(value, adjective + value, modifiesJob) + adjective + value;
                }

                bool opensSentence = match.Index == 0
                    || format.Substring(0, match.Index).EndsWith(". ", StringComparison.Ordinal);
                return opensSentence ? Utils.Capitalize(value) : value;
            });
        }

        private static string Article(string noun, string phrase, bool modifiesJob)
        {
            if (!modifiesJob)
            {
                if (NoArticle.Contains(noun, StringComparer.OrdinalIgnoreCase)) return string.Empty;
                if (MassNouns.Contains(noun, StringComparer.OrdinalIgnoreCase)) return "some ";
            }
            return Utils.AnOrA(phrase) + " ";
        }
    }
}
