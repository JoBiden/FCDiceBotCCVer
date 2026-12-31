using FChatDicebot.BotCommands;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace FChatDicebot.InteractionProcessors.Involved
{
    /// <summary>
    /// What <c>!tissue</c> and <c>!givetissue</c> share. Outside <c>FChatDicebot.BotCommands</c> for
    /// the same reason as <see cref="KeepsakeCommandSupport"/>.
    /// </summary>
    public static class TissueCommandSupport
    {
        public const string UnknownSubstanceText =
            "A tissue can't soak that up! Use !category " + TissueProcessor.SubstanceCategory + " to see everything it can.";

        private static readonly Regex UserTag = new Regex(@"\[user\].*?\[/user\]", RegexOptions.IgnoreCase);

        public static void Describe(ChatBotCommand command, string verb, string otherVerb)
        {
            KeepsakeCommandSupport.Describe(command, verb, otherVerb);
            command.Usage += " {substance}";
            command.IdentifierCategory = TissueProcessor.SubstanceCategory;
        }

        public static void Run(
            BotMain bot, BotCommandController commandController, string[] rawTerms, MessageAddress address, string typedVerb)
        {
            IEnumerable<string> known = MonDB.getIdentifiers(TissueProcessor.SubstanceCategory).Select(i => i.type);
            if (!TryReadSubstance(rawTerms, known, out string substance))
            {
                bot.SendPrivateMessage(UnknownSubstanceText, address.character);
                return;
            }
            KeepsakeCommandSupport.Run(bot, commandController, rawTerms, address, typedVerb, substance);
        }

        /// <summary>
        /// The substance named beside the resident, or the default if nothing was. False when what
        /// was typed isn't one, since falling back to the default would ask for the wrong thing. The
        /// name itself is skipped: a resident can be called Milk.
        /// </summary>
        public static bool TryReadSubstance(string[] rawTerms, IEnumerable<string> known, out string substance)
        {
            string[] words = UserTag.Replace(string.Join(" ", rawTerms ?? new string[0]), " ")
                .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            substance = words.Length == 0
                ? UsedTissue.DefaultSubstance
                : known.FirstOrDefault(k => words.Contains(k, StringComparer.OrdinalIgnoreCase));
            return substance != null;
        }
    }
}
