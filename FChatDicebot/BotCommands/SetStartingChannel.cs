using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.Model;
using FChatDicebot.SavedData;

namespace FChatDicebot.BotCommands
{
    public class SetStartingChannel : ChatBotCommand
    {
        public SetStartingChannel()
        {
            Name = "setstartingchannel";
            Category = "Admin";
            ShortDescription = "Add or remove this channel from the ones the bot joins on startup";
            Usage = "!setstartingchannel";
            RequireBotAdmin = false;
            RequireChannelAdmin = true;
            RequireChannel = true;
            LockCategory = CommandLockCategory.SavedChannels;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            ChannelSettings existing = bot.GetChannelSettings(address);

            string sendMessage = "[b]Added[/b] " + address.GetChannelKey() + " to list of startup channels.";

            if (existing.StartupChannel)
            {
                sendMessage = "[b]Removed[/b] " + address.GetChannelKey() + " from list of startup channels.";
            }
            existing.StartupChannel = !existing.StartupChannel;

            commandController.SaveChannelSettingsToDisk();

            bot.SendMessageInChannel(sendMessage, address);
        }
    }
}