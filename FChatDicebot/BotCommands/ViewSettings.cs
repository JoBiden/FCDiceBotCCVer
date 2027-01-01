using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.DiceFunctions;
using FChatDicebot.Model;
using FChatDicebot.SavedData;

namespace FChatDicebot.BotCommands
{
    public class ViewSettings : ChatBotCommand
    {
        public ViewSettings()
        {
            Name = "viewsettings";
            Category = "Admin";
            ShortDescription = "View this channel's bot settings";
            Usage = "!viewsettings";
            RelatedCommands = new string[] { "updatesetting" };
            RequireBotAdmin = false;
            RequireChannelAdmin = true;
            RequireChannel = false;
            LockCategory = CommandLockCategory.SavedChannels;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            if (commandController.MessageCameFromChannel(address))
            {
                bot.SendPrivateMessage(BuildSettingsText(bot.GetChannelSettings(address)), address.character);
                return;
            }

            // A direct message names no channel, so it means the Chateau's. The dispatcher only
            // checks ops for commands sent in a channel, so that check happens here instead.
            ChannelSettings chateau = bot.GetChannelSettings(new MessageAddress() { channel = ChateauHelp.ChateauChannelId });
            if (!Utils.IsCharacterAdmin(bot.AccountSettings.AdminCharacters, address.character))
            {
                string[] ops = command.ops ?? chateau.GetChannelOps();
                if (ops == null)
                {
                    // Runs this command again, with its ops filled in, once the list arrives. The
                    // reply is matched by exact id, and the saved Name has the casing F-Chat uses.
                    bot.RequestChannelOpListAndQueueFurtherRequest(command, chateau.Name);
                    return;
                }
                if (!ops.Contains(address.character))
                {
                    bot.SendPrivateMessage("Failed: " + TextFormat.GetCharacterUserTags(address.character) + ", you need to be a channel/ guild op to use this command (" + Name + ").", address.character);
                    return;
                }
            }

            bot.SendPrivateMessage(BuildSettingsText(chateau), address.character);
        }

        public static string BuildSettingsText(ChannelSettings thisChannel)
        {
            PrintSetting cards = thisChannel.CardPrintSetting ?? new PrintSetting();

            return thisChannel.Name + " [b]Channel Settings[/b]: \n"
                + Row("StartupChannel", thisChannel.StartupChannel, "AllowTableInfo", thisChannel.AllowTableInfo, "AllowTableRolls", thisChannel.AllowTableRolls,
                    "AllowCustomTableRolls", thisChannel.AllowCustomTableRolls)
                + Row("AllowChips", thisChannel.AllowChips, "AllowSlots", thisChannel.AllowSlots, "DefaultSlotsType", thisChannel.DefaultSlotsType,
                    "SlotsMultiplierLimit", thisChannel.SlotsMultiplierLimit, "SlotsCooldownSeconds", thisChannel.SlotsCooldownSeconds,
                    "RemoveSlotsCooldown", thisChannel.RemoveSlotsCooldown, "ShowSpoilerSlots", thisChannel.ShowSpoilerSlots)
                + Row("AllowGames", thisChannel.AllowGames, "SinglePlayerGameCooldownSeconds", thisChannel.SinglePlayerGameCooldownSeconds,
                    "AllowRpg", thisChannel.AllowRPG, "DungeonDelveCooldownSeconds", thisChannel.DungeonDelveCooldownSeconds,
                    "AllowChess", thisChannel.AllowChess, "AllowChessEicons", thisChannel.AllowChessEicons,
                    "AllowSettingChannelDescription", thisChannel.AllowSettingChannelDescription)
                + Row("UseFourColorTradingCards", cards.FourColorPlayingCards, "SortCards", cards.SortCards, "UseTarotIcons", cards.TarotIcons,
                    "UsePlayingCardEmotes", cards.UsePlayingCardEmotes)
                + Row("AllowRandomEvents", thisChannel.AllowRandomEvents, "AllowNsfw", thisChannel.AllowNsfw, "CommandPrefix", thisChannel.CommandPrefix,
                    "UseEicons", thisChannel.UseEicons, "SpoilerAllOutputs", thisChannel.SpoilerAllOutputs)
                + Row("ShowCommasInNumbers", thisChannel.ShowCommasInNumbers, "CurrencyName", thisChannel.CurrencyName, "CurrencyNamePlural", thisChannel.CurrencyNamePlural)
                + Row("GreetNewUsers", thisChannel.GreetNewUsers, "GreetUsersOnlyOnceEver", thisChannel.GreetUsersOnlyOnceEver, "GreetingMessage", thisChannel.GreetingMessage)
                + Row("RemoveLuckForecastCooldown", thisChannel.RemoveLuckForecastCooldown, "LuckForecastCooldownSeconds", thisChannel.LuckForecastCooldownSeconds);
        }

        /// <summary>One line of "Name: value" pairs, from alternating names and values.</summary>
        private static string Row(params object[] namesAndValues)
        {
            var pairs = new List<string>();
            for (int i = 0; i < namesAndValues.Length; i += 2)
            {
                string value = Convert.ToString(namesAndValues[i + 1]);
                pairs.Add("[b]" + namesAndValues[i] + ":[/b] " + (string.IsNullOrEmpty(value) ? "(not set)" : value));
            }
            return string.Join(", ", pairs) + "\n";
        }
    }
}