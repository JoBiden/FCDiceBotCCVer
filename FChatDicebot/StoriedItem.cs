using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// How an item's number reads and is typed. In the setting, the Chateau recognizes an item with a
    /// story and files it under a Storied Item Number, SIN for short. The number itself is
    /// <see cref="Model.Collectible.serial"/>.
    /// </summary>
    public static class StoriedItem
    {
        /// <summary>"SIN 38".</summary>
        public static string Label(int serial) => "SIN " + serial;

        /// <summary>The sentence that closes the story of how an item was come by.</summary>
        /// <param name="them">"it", or "them" for a pair.</param>
        public static string Recognized(int serial, string them = "it")
        {
            return "The Chateau recognizes " + them + " as Storied Item Number " + serial
                + ", magically labeling " + them + " [b]" + Label(serial) + "[/b].";
        }

        /// <summary>The same for a run of bottles milked at once.</summary>
        public static string RecognizedBottles(int firstSerial, int count)
        {
            if (count == 1) return Recognized(firstSerial);

            List<int> serials = Enumerable.Range(firstSerial, count).ToList();
            string numbers = count == 2
                ? serials[0] + " and " + serials[1]
                : string.Join(", ", serials.Take(count - 1)) + ", and " + serials.Last();
            return "The Chateau recognizes the bottles as Storied Items Number " + numbers
                + ", labeling them with their respective SIN.";
        }

        /// <summary>
        /// "SIN 12, 40, 41", capped at <paramref name="cap"/> with an "and N more" tail so one prolific
        /// donor can't push the rest of the collection out of the message. An item without a number
        /// (pre-backfill) shows "?" rather than a misleading 0.
        /// </summary>
        public static string List(IEnumerable<int> serials, int cap)
        {
            List<int> all = (serials ?? Enumerable.Empty<int>()).ToList();
            if (all.Count == 0) return string.Empty;

            string text = "SIN " + string.Join(", ", all.Take(cap).Select(s => s > 0 ? s.ToString() : "?"));
            return all.Count > cap ? text + ", and " + (all.Count - cap) + " more" : text;
        }

        /// <summary>
        /// Rewrites every way of typing a number ("SIN 12 13", "SIN12", "sin #12, 13 and 14") to one "#12"
        /// term each, so a number is never read as an amount or part of a name. Words inside a
        /// <c>[user]</c> tag are left alone, and so is "sin" without a number after it.
        /// </summary>
        public static string[] NormalizeTerms(string[] rawTerms)
        {
            if (rawTerms == null) return null;

            var terms = new List<string>();
            bool inTag = false;
            // Set by "SIN", and kept while numbers follow it. Holds the word until one does.
            bool listing = false;
            string heldWord = null;

            foreach (string raw in rawTerms)
            {
                string term = raw ?? "";
                bool opens = term.IndexOf("[user]", StringComparison.OrdinalIgnoreCase) >= 0;
                bool tagged = inTag || opens;
                if (tagged) inTag = term.IndexOf("[/user]", StringComparison.OrdinalIgnoreCase) < 0;

                string word = tagged ? "" : term.TrimEnd(',', ':', ';', '.');
                bool prefixed = word.StartsWith("sin", StringComparison.OrdinalIgnoreCase);
                if (prefixed && (word.Length == 3 || string.Equals(word, "sins", StringComparison.OrdinalIgnoreCase)))
                {
                    if (heldWord != null) terms.Add(heldWord);
                    heldWord = raw;
                    listing = true;
                    continue;
                }

                string digits = (prefixed ? word.Substring(3) : word).TrimStart('#');
                if ((prefixed || listing) && IsNumber(digits, out int serial))
                {
                    terms.Add("#" + serial);
                    heldWord = null;
                    listing = true;
                    continue;
                }

                // "SIN 12 and 13"
                if (listing && heldWord == null && (raw == "&" || string.Equals(raw, "and", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (heldWord != null) terms.Add(heldWord);
                heldWord = null;
                listing = false;
                terms.Add(raw);
            }

            if (heldWord != null) terms.Add(heldWord);
            return terms.ToArray();
        }

        /// <summary>Every number typed, in order and without repeats. A bare number is not one of these; see <see cref="ItemRequest"/>.</summary>
        public static List<int> ParseNumbers(string[] rawTerms)
        {
            return (NormalizeTerms(rawTerms) ?? new string[0])
                .Where(t => !string.IsNullOrEmpty(t) && t[0] == '#')
                .Select(t => IsNumber(t.Substring(1).TrimEnd(','), out int serial) ? serial : 0)
                .Where(s => s > 0)
                .Distinct()
                .ToList();
        }

        private static bool IsNumber(string digits, out int serial)
        {
            return int.TryParse(digits, System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out serial) && serial > 0;
        }
    }
}
