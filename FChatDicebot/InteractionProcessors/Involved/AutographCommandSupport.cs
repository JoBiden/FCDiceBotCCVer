using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace FChatDicebot.InteractionProcessors.Involved
{
    /// <summary>
    /// What <c>!giveautograph</c> and <c>!sign</c> share. Outside <c>FChatDicebot.BotCommands</c> for
    /// the same reason as <see cref="KeepsakeCommandSupport"/>.
    /// </summary>
    public static class AutographCommandSupport
    {
        private static readonly Regex UserTag = new Regex(@"\[user\].*?\[/user\]", RegexOptions.IgnoreCase);

        /// <summary>
        /// Reads the quoted line that follows the name. True with a null <paramref name="line"/> when
        /// there is none. Text outside quotes is refused rather than dropped, since signing without
        /// it would use up the day's autograph.
        /// </summary>
        public static bool TryReadLine(string[] rawTerms, out string line, out string error)
        {
            line = null;
            error = null;

            string text = UserTag.Replace(string.Join(" ", rawTerms ?? new string[0]), " ", 1);
            text = Regex.Replace(text.Replace('\u201c', '"').Replace('\u201d', '"'), @"\s+", " ").Trim();
            if (text.Length == 0) return true;

            if (text.Length < 2 || text[0] != '"' || text[text.Length - 1] != '"')
            {
                error = "Put your line in quotes, like \"Stay wicked, darling\".";
                return false;
            }

            text = text.Substring(1, text.Length - 2).Trim();
            if (text.Length > AutographProcessor.MaxLineLength)
            {
                error = "That line is " + text.Length + " characters long, and there's only room for "
                    + AutographProcessor.MaxLineLength + ". Try something shorter!";
                return false;
            }

            if (text.Length > 0) line = text;
            return true;
        }

        /// <summary>
        /// The live <c>!autograph</c> request <c>!sign</c> answers. Without a name, the only one
        /// waiting. Null when there is no such request.
        /// </summary>
        public static PendingCommand FindRequest(IEnumerable<PendingCommand> awaiting, string asker, DateTime now)
        {
            DateTime oldest = now.AddMinutes(-GroupInteractionResolver.PendingMinutesKeep);
            List<PendingCommand> requests = awaiting
                .Where(p => p.pendingInteraction.type == AutographProcessor.Verb && p.startTime >= oldest)
                .ToList();

            if (string.IsNullOrEmpty(asker)) return requests.Count == 1 ? requests[0] : null;
            return requests.FirstOrDefault(
                p => string.Equals(p.pendingInteraction.initiator, asker, StringComparison.OrdinalIgnoreCase));
        }
    }
}
