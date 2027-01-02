using System;
using System.Collections.Generic;
using System.Linq;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.BotCommands.Discovery;
using FChatDicebot.Model;
using FChatDicebot.Preferences;
using FChatDicebot.SavedData;

namespace FChatDicebot.BotCommands
{
    /// <summary>
    /// <c>!preferences</c>: what suits a resident's character, and what they always, rarely or never
    /// consent to. <see cref="PreferenceReader"/> reads it, <see cref="PreferenceRules"/> applies it.
    /// </summary>
    public class ChateauPreferences : ChatBotCommand
    {
        public ChateauPreferences()
        {
            Name = "preferences";
            Aliases = new string[] { "prefs" };
            Category = "Personalization";
            ShortDescription = "Choose what suits your character, and what you always or never consent to";
            LongDescription = "Tell the Chateau how to answer for you. Every interaction gets one of four answers:\n"
                + "yes: we'll !consent for you, as long as you've spoken in the channel in the last 30 minutes.\n"
                + "warn: we'll let the other resident know it isn't usually for you, and still ask you.\n"
                + "no: we'll decline for you.\n"
                + "ask: we'll ask you each time, as we do for anything you haven't answered. default means the same.\n\n"
                + "An answer can be for an interaction (with its !), a tier (casual, involved, commitment, or consequence), a resident, a body part or fluid, a scent, vice, curse, or parasite, being billed with !pay (bill), or being named in other residents' dares (dare). Add a resident's name to make it only about them. A yes to a resident covers casual and involved interactions, and a yes to a body part only means that your character has it.\n\n"
                + "!discover dare leaves out anything you answered with warn or no. Words can go in any order, and only you see the replies.";
            Usage = "!preferences\nor\n!preferences {yes, no, warn, or ask} {what it's for}\nor\n!preferences {yes, no, warn, or ask} {name} {what it's for}\nor\n!preferences ask all   (to be asked about every interaction again)\nor\n!preferences reset   (to forget every answer)";
            RelatedCommands = new string[] { "consent", "no", "discover", "category" };
            CooldownDuration = null;
            CooldownAppliesTo = null;
            IdentifierCategory = null;
            RequireBotAdmin = false;
            RequireChannelAdmin = false;
            RequireChannel = false;
            LockCategory = CommandLockCategory.NONE;
            // Names are read along with everything else, so that one unknown word can't half-apply.
            AcceptsRecipient = false;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            var context = new DiscoveryContext(MonDB.GetDatabase(), null)
            {
                KnownNames = ProfileNameCache.GetNames(),
                GenderOf = bot.Genders.Of
            };
            bot.SendPrivateMessage(Execute(context, commandController, address.character, rawTerms), address.character);
        }

        /// <summary>Everything the command does except sending the reply.</summary>
        internal static string Execute(DiscoveryContext context, BotCommandController commandController, string characterName, string[] rawTerms)
        {
            Profile profile = MonDB.getProfile(characterName);
            if (rawTerms == null || rawTerms.All(string.IsNullOrWhiteSpace))
                return PreferenceText.Readout(profile, context, userName => NameOf(context, userName));

            var reader = new PreferenceReader(context.Identifiers, context.KnownNames, name => FindInteraction(commandController, name));
            PreferenceRequest request = reader.Read(rawTerms);
            if (request.Error != null) return request.Error;

            if (request.Reset) profile.preferences = null;
            else if (request.AskAll) PreferenceRules.AskAll(profile);
            else foreach (PreferenceTarget target in request.Targets)
                PreferenceRules.Set(profile, request.Person, target.Kind, target.Name, request.Answer);
            MonDB.setProfile(characterName, profile);

            if (request.Reset) return PreferenceText.ResetDone;
            if (request.AskAll) return PreferenceText.AskAllDone;
            return PreferenceText.Saved(request, request.Person == null ? null : NameOf(context, request.Person), TypedName(reader, context, request.Person));
        }

        private static string FindInteraction(BotCommandController commandController, string typed)
        {
            ChatBotCommand found = commandController.FindCommandByName(typed);
            string name = found == null ? typed : found.Name;
            if (name == "payinbulk") name = ConsentAsk.Pay;
            return ConsentAsk.IsInteraction(name) ? name : null;
        }

        private static string NameOf(DiscoveryContext context, string userName)
        {
            ProfileName known = context.KnownNames.FirstOrDefault(n => string.Equals(n.userName, userName, StringComparison.OrdinalIgnoreCase));
            return known == null ? userName : PreferenceText.NameOf(known);
        }

        /// <summary>Their name as we'd show it if typing that finds them, and otherwise their tag.</summary>
        private static string TypedName(PreferenceReader reader, DiscoveryContext context, string userName)
        {
            if (userName == null) return null;
            string shown = NameOf(context, userName);
            PreferenceRequest typed = reader.Read(("ask " + shown + " bill").Split(' '));
            return typed.Error == null && typed.Person == userName && typed.Targets.Count == 1
                ? shown : "[noparse][user]" + userName + "[/user][/noparse]";
        }
    }
}
