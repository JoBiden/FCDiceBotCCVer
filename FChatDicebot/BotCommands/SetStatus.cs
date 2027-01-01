using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.DiceFunctions;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    public class SetStatus : ChatBotCommand
    {
        public SetStatus()
        {
            Name = "setstatus";
            Category = "Admin";
            ShortDescription = "Change the bot's F-Chat status message";
            Usage = "!setstatus {message}";
            RequireBotAdmin = true;
            RequireChannelAdmin = false;
            RequireChannel = false;
            LockCategory = CommandLockCategory.NONE;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            string newStatus = Utils.GetFullStringOfInputs(rawTerms);

            bot.SetStatus(STAStatus.Online, newStatus);

            if (!commandController.MessageCameFromChannel(address))
            {
                bot.SendPrivateMessage("[b][ADMIN] Status updated.[/b]", address);
            }
            else
            {
                bot.SendMessageInChannel("[b][ADMIN] Status updated.[/b]", address);
            }
        }
    }
}
