using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.SavedData;
using Newtonsoft.Json;
using FChatDicebot.DiceFunctions;
using FChatDicebot.Model;
using FChatDicebot.Preferences;
using System.ComponentModel;

namespace FChatDicebot.BotCommands
{
    public class ChateauAdminRename : ChatBotCommand
    {
        public ChateauAdminRename()
        {
            Name = "namechange";
            Aliases = new string[] { };
            Category = "Admin";
            ShortDescription = "Admin: Update database when a user changes their F-List username";
            LongDescription = "ADMIN ONLY: Update the database to reflect a user who has changed their F-List username. This updates all records to use the new username while preserving their data. Case sensitive.";
            Usage = "!namechange [user]OldUsername[/user] \"NewUsername\"";
            RelatedCommands = new string[] { "dossier" };
            CooldownDuration = null;
            CooldownAppliesTo = null;
            IdentifierCategory = null;
            RequireBotAdmin = true;
            RequireChannelAdmin = false;
            RequireChannel = false;
            LockCategory = CommandLockCategory.NONE;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            string characterName = address.character;
            string channel = address.channel;
            string targetProfile = commandController.GetUserNameFromCommandTerms(rawTerms);
            string newUserName = commandController.GetQuotedTextFromCommandTerms(rawTerms);
            Profile oldProfile = MonDB.getProfile(targetProfile);
            Boolean valid = true;
            if (oldProfile == null)
            {
                bot.SendPrivateMessage(ChateauInteractionHandler.notFoundText(targetProfile), characterName);
                valid = false;
            } 
            // Saving over a name that's missing or taken would lose a profile.
            else if (string.IsNullOrWhiteSpace(newUserName) || MonDB.getProfile(newUserName) != null)
            {
                bot.SendPrivateMessage(string.IsNullOrWhiteSpace(newUserName)
                    ? "Put the new username in quotes. Nothing was changed. For example: " + Usage
                    : newUserName + " is already registered, so nothing was changed.", characterName);
                valid = false;
            }
            if (valid)
            {
                string message = string.Empty;

                List<Interaction> initiatedInteractionList = MonDB.getInteractionsByInitiator(targetProfile);

                Profile partnerProfile = null;

                foreach (Interaction interaction in initiatedInteractionList)
                {
                    
                    interaction.initiator = newUserName;
                    MonDB.setInteraction(interaction);

                    partnerProfile = null;
                    switch (interaction.type) 
                    {
                        case "bond":
                            partnerProfile = profileListUpdate(interaction.recipient);
                            message = message + "Adjusting initiated bond with " + partnerProfile.userName + "... ";
                            break;
                        case "employ":
                            partnerProfile = MonDB.getProfile(interaction.recipient);
                            partnerProfile.characteristics["employer"] = newUserName;
                            message = message + "Adjusting initiated employ with " + partnerProfile.userName + "... ";
                            break;
                        case "mark":
                            partnerProfile = profileListUpdate(interaction.recipient);
                            message = message + "Adjusting initiated mark with " + partnerProfile.userName + "... ";
                            break;
                    }
                    if (partnerProfile != null)
                    {
                        MonDB.setProfile(partnerProfile.userName, partnerProfile);
                        message = message + "Done!\n";
                    }
                }

                // Read after the loop above is saved, so one they initiated on themselves keeps both changes.
                foreach (Interaction interaction in MonDB.getInteractionsByRecipient(targetProfile))
                {
                    interaction.recipient = newUserName;
                    MonDB.setInteraction(interaction);

                    partnerProfile = null;
                    switch (interaction.type)
                    {
                        case "bond":
                            partnerProfile = profileListUpdate(interaction.initiator);
                            message = message + "Adjusting received bond with " + partnerProfile.userName + "... ";
                            break;
                        case "mark":
                            partnerProfile = profileListUpdate(interaction.initiator);
                            message = message + "Adjusting received mark with " + partnerProfile.userName + "... ";
                            break;
                    }
                    if (partnerProfile != null)
                    {
                        MonDB.setProfile(partnerProfile.userName, partnerProfile);
                        message = message + "Done!\n";
                    }
                }

                foreach (Profile answering in MonDB.getAllProfiles().Where(p => PreferenceRules.Repoint(p, targetProfile, newUserName)))
                {
                    MonDB.setProfile(answering.userName, answering);
                }

                // Read again, since the loops above may have saved changes to this same profile.
                Profile renamed = MonDB.getProfile(targetProfile);
                // A name given with !rename isn't their F-List name, so it stays.
                if (string.IsNullOrEmpty(renamed.displayName) || renamed.displayName == targetProfile) renamed.displayName = newUserName;
                renamed.userName = newUserName;
                MonDB.setProfile(targetProfile, renamed);

                // Both names just changed, so the bare-name roster is stale.
                ProfileNameCache.Invalidate();

                message = message + targetProfile + " username has been changed to " + newUserName;
                bot.SendPrivateMessage(message, characterName);
            }

            Profile profileListUpdate(string profileName)
            {
                Profile partnerProfile = MonDB.getProfile(profileName);
                foreach (KeyValuePair<string, List<string>> list in partnerProfile.lists)
                {
                    if (list.Value.Contains(targetProfile))
                    {
                        list.Value.Remove(targetProfile);
                        list.Value.Add(newUserName);
                    }
                }

                return partnerProfile;
            }
        }
    }
}
