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
    public class UpdateSetting : ChatBotCommand
    {
        public UpdateSetting()
        {
            Name = "updatesetting";
            Category = "Admin";
            ShortDescription = "Change one of this channel's bot settings";
            LongDescription = "Use !viewsettings to see every setting and its current value.\n\nMost settings take true or false. Cooldowns and limits take a number, and names and messages take text.";
            Usage = "!updatesetting {setting} {value}";
            RelatedCommands = new string[] { "viewsettings" };
            RequireBotAdmin = false;
            RequireChannelAdmin = true;
            RequireChannel = true;
            LockCategory = CommandLockCategory.SavedChannels;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            SettingType changed = SettingType.NONE;

            ChannelSettings thisChannel = bot.GetChannelSettings(address);

            bool setValue = false;
            int setNumber = 0;
            char setChar = '!';
            string resultString = "";
            string setString = "";

            if (terms != null && terms.Length >= 1)
            {
                string[] remainingStrings = rawTerms;

                if (terms.Contains("useeicons"))
                    changed = SettingType.UseEicons;
                if (terms.Contains("greetnewusers"))
                    changed = SettingType.GreetNewUsers;
                if (terms.Contains("allowtablerolls"))
                    changed = SettingType.AllowTableRolls;
                if (terms.Contains("allowcustomtablerolls"))
                    changed = SettingType.AllowCustomTableRolls;
                if (terms.Contains("allowtableinfo"))
                    changed = SettingType.AllowTableInfo;
                if (terms.Contains("allowchips"))
                    changed = SettingType.AllowChips;
                if (terms.Contains("allowslots"))
                    changed = SettingType.AllowSlots;
                if (terms.Contains("allowgames"))
                    changed = SettingType.AllowGames;
                if (terms.Contains("allowsettingchanneldescription"))
                    changed = SettingType.AllowSettingChannelDescription;
                if (terms.Contains("allownsfw"))
                    changed = SettingType.AllowNsfw;
                if (terms.Contains("allowrpg"))
                    changed = SettingType.AllowRPG;
                if (terms.Contains("allowchesseicons"))
                    changed = SettingType.AllowChessEicons;
                if (terms.Contains("allowchess"))
                    changed = SettingType.AllowChess;
                if (terms.Contains("startupchannel"))
                    changed = SettingType.StartupChannel;
                if (terms.Contains("removeslotscooldown"))
                    changed = SettingType.RemoveSlotsCooldown;
                if (terms.Contains("removeluckforecastcooldown"))
                    changed = SettingType.RemoveLuckForecastCooldown;
                if (terms.Contains("defaultslotstype"))
                    changed = SettingType.DefaultSlotsType;
                if (terms.Contains("slotsmultiplierlimit"))
                    changed = SettingType.SlotsMultiplierLimit;
                if (terms.Contains("commandprefix"))
                    changed = SettingType.CommandPrefix;
                if (terms.Contains("allowrandomevents"))
                    changed = SettingType.AllowRandomEvents;
                if (terms.Contains("usefourcolortradingcards"))
                    changed = SettingType.UseFourColorTradingCards;
                if (terms.Contains("usetaroticons"))
                    changed = SettingType.UseTarotIcons;
                if (terms.Contains("sortcards"))
                    changed = SettingType.SortCards;
                if (terms.Contains("slotscooldownseconds"))
                    changed = SettingType.SlotsCooldownSeconds;
                if (terms.Contains("showspoilerslots"))
                    changed = SettingType.ShowSpoilerSlots;
                if (terms.Contains("showcommasinnumbers"))
                    changed = SettingType.ShowCommasInNumbers;
                if (terms.Contains("currencyname"))
                {
                    changed = SettingType.CurrencyName;
                    remainingStrings = Utils.GetRemainingTermsAfterRemovingOneTerm(rawTerms, "currencyname");
                }
                if (terms.Contains("currencynameplural"))
                    changed = SettingType.CurrencyNamePlural;
                if (terms.Contains("greetingmessage"))
                    changed = SettingType.GreetingMessage;
                if (terms.Contains("greetusersonlyonceever"))
                    changed = SettingType.GreetUsersOnlyOnceEver;
                if (terms.Contains("singleplayergamecooldownseconds"))
                    changed = SettingType.SinglePlayerGameCooldownSeconds;
                if (terms.Contains("luckforecastcooldownseconds"))
                    changed = SettingType.LuckForecastCooldownSeconds;
                if (terms.Contains("dungeondelvecooldownseconds"))
                    changed = SettingType.DungeonDelveCooldownSeconds;
                if (terms.Contains("useplayingcardemotes"))
                    changed = SettingType.UsePlayingCardEmotes;

                if (terms.Contains("spoileralloutputs"))
                    changed = SettingType.SpoilerAllOutputs;

                remainingStrings = Utils.GetRemainingTermsAfterRemovingOneTerm(remainingStrings, "currencynameplural");
                remainingStrings = Utils.GetRemainingTermsAfterRemovingOneTerm(remainingStrings, "greetingmessage");

                setString = string.Join(" ", remainingStrings);
                setString = Utils.SanitizeInput(setString);
                setString = Utils.LimitStringToNCharacters(setString, BotMain.MaximumSettingStringCharacters);

                if (terms.Contains("on") || terms.Contains("yes") || terms.Contains("true"))
                    setValue = true;
                else if (terms.Contains("off") || terms.Contains("no") || terms.Contains("false"))
                    setValue = false;
                else if(terms.Length > 1)
                {
                    int numberFound = Utils.GetNumberFromInputs(terms);
                    setNumber = numberFound;
                    if (numberFound < 0)
                        numberFound = 0;

                    var lastTerm = terms[terms.Length - 1];
                    if(lastTerm.Length == 1)
                        setChar = lastTerm.ToCharArray()[0];
                }
            }


            switch (changed)
            {
                case SettingType.NONE:
                    break;
                case SettingType.UseEicons:
                    thisChannel.UseEicons = setValue;
                    break;
                case SettingType.GreetNewUsers:
                    thisChannel.GreetNewUsers = setValue;
                    break;
                case SettingType.AllowTableRolls:
                    thisChannel.AllowTableRolls = setValue;
                    break;
                case SettingType.AllowCustomTableRolls:
                    thisChannel.AllowCustomTableRolls = setValue;
                    break;
                case SettingType.AllowTableInfo:
                    thisChannel.AllowTableInfo = setValue;
                    break;
                case SettingType.AllowChips:
                    thisChannel.AllowChips = setValue;
                    break;
                case SettingType.AllowSlots:
                    thisChannel.AllowSlots = setValue;
                    break;
                case SettingType.AllowGames:
                    thisChannel.AllowGames = setValue;
                    break;
                case SettingType.AllowSettingChannelDescription:
                    thisChannel.AllowSettingChannelDescription = setValue;
                    break;
                case SettingType.AllowChess:
                    thisChannel.AllowChess = setValue;
                    break;
                case SettingType.AllowChessEicons:
                    thisChannel.AllowChessEicons = setValue;
                    break;
                case SettingType.AllowNsfw:
                    thisChannel.AllowNsfw = setValue;
                    break;
                case SettingType.AllowRPG:
                    thisChannel.AllowRPG = setValue;
                    break;
                case SettingType.StartupChannel:
                    thisChannel.StartupChannel = setValue;
                    break;
                case SettingType.RemoveSlotsCooldown:
                    thisChannel.RemoveSlotsCooldown = setValue;
                    break;
                case SettingType.RemoveLuckForecastCooldown:
                    thisChannel.RemoveLuckForecastCooldown = setValue;
                    break;
                case SettingType.DefaultSlotsType:
                    {
                        SlotsType slotTypeFound = SlotsType.Default;
                        resultString = "(Default)";
                        if(terms.Contains("bondage"))
                        {
                            slotTypeFound = SlotsType.Bondage;
                            resultString = "(Bondage Slots)";
                        }
                        else if(terms.Contains("fruit") || terms.Contains("fruits"))
                        {
                            slotTypeFound = SlotsType.Fruit;
                            resultString = "(Fruit Slots)";
                        }
                        else if(terms.Contains("melty"))
                        {
                            slotTypeFound = SlotsType.Melty;
                            resultString = "(Melty Slots)";
                        }

                        thisChannel.DefaultSlotsType = slotTypeFound;
                    }
                    break;
                case SettingType.SlotsMultiplierLimit:
                    thisChannel.SlotsMultiplierLimit = setNumber;
                    break;
                case SettingType.CommandPrefix:
                    thisChannel.CommandPrefix = setChar;
                    break;
                case SettingType.AllowRandomEvents:
                    thisChannel.AllowRandomEvents = setValue;
                    break;
                case SettingType.UseFourColorTradingCards:
                    if(thisChannel.CardPrintSetting == null)
                    {
                        thisChannel.CardPrintSetting = new PrintSetting() { FourColorPlayingCards = setValue };
                    }
                    else
                        thisChannel.CardPrintSetting.FourColorPlayingCards = setValue;
                    break;
                case SettingType.UseTarotIcons:
                    if (thisChannel.CardPrintSetting == null)
                    {
                        thisChannel.CardPrintSetting = new PrintSetting() { TarotIcons = setValue };
                    }
                    else
                        thisChannel.CardPrintSetting.TarotIcons = setValue;
                    break;
                case SettingType.SortCards:
                    if (thisChannel.CardPrintSetting == null)
                    {
                        thisChannel.CardPrintSetting = new PrintSetting() { SortCards = setValue };
                    }
                    else
                        thisChannel.CardPrintSetting.SortCards = setValue;
                    break;
                case SettingType.UsePlayingCardEmotes:
                    if (thisChannel.CardPrintSetting == null)
                    {
                        thisChannel.CardPrintSetting = new PrintSetting() { UsePlayingCardEmotes = setValue };
                    }
                    else
                        thisChannel.CardPrintSetting.UsePlayingCardEmotes = setValue;
                    break;
                case SettingType.SlotsCooldownSeconds:
                    thisChannel.SlotsCooldownSeconds = setNumber;
                    break;
                case SettingType.ShowSpoilerSlots:
                    thisChannel.ShowSpoilerSlots = setValue;
                    break;
                case SettingType.ShowCommasInNumbers:
                    thisChannel.ShowCommasInNumbers = setValue;
                    break;
                case SettingType.CurrencyName:
                    thisChannel.CurrencyName = setString.ToLower().Replace(" ", "");
                    thisChannel.CurrencyNamePlural = setString.ToLower().Replace(" ", "") + "s";
                    break;
                case SettingType.CurrencyNamePlural:
                    thisChannel.CurrencyNamePlural = setString.ToLower().Replace(" ", "");
                    break;
                case SettingType.GreetingMessage:
                    thisChannel.GreetingMessage = setString;
                    break;
                case SettingType.GreetUsersOnlyOnceEver:
                    thisChannel.GreetUsersOnlyOnceEver = setValue;
                    break;
                case SettingType.SinglePlayerGameCooldownSeconds:
                    thisChannel.SinglePlayerGameCooldownSeconds = setNumber;
                    break;
                case SettingType.LuckForecastCooldownSeconds:
                    thisChannel.LuckForecastCooldownSeconds = setNumber;
                    break;
                case SettingType.DungeonDelveCooldownSeconds:
                    thisChannel.DungeonDelveCooldownSeconds = setNumber;
                    break;
                case SettingType.SpoilerAllOutputs:
                    thisChannel.SpoilerAllOutputs = setValue;
                    break;

            }

            if (changed == SettingType.NONE)
            {
                string output = "Failed: Setting not found. Be sure to specify which setting to change, followed by 'true' or 'false'. Settings use the same name displayed in the !viewsettings command.";

                bot.SendMessageInChannel(output, address);
            }
            else
            {
                commandController.SaveChannelSettingsToDisk();

                string output = "(Channel setting updated) " + TextFormat.GetCharacterUserTags(address.character) + " set " + changed + " to ";
                if (!string.IsNullOrEmpty(resultString))
                    output += resultString;
                else if (changed == SettingType.CurrencyName)
                {
                    output += setString + " (also set CurrencyNamePlural to '" + setString + "s')";
                }
                else if (changed == SettingType.CurrencyNamePlural || changed == SettingType.GreetingMessage)
                {
                    output += setString;
                }
                else if (changed == SettingType.CommandPrefix)
                    output += setChar.ToString();
                else if (changed == SettingType.SlotsMultiplierLimit || changed == SettingType.SlotsCooldownSeconds
                    || changed == SettingType.LuckForecastCooldownSeconds || changed == SettingType.SinglePlayerGameCooldownSeconds
                    || changed == SettingType.DungeonDelveCooldownSeconds)
                    output += setNumber.ToString();
                else
                    output += setValue.ToString();

                if (changed == SettingType.AllowChessEicons)
                    output += "(Note: This setting requires contact with the bot admin to work and display the chess eicons in your channel)";

                bot.SendMessageInChannel(output, address);
            }
        }
    }

    public enum SettingType
    {
        NONE,
        UseEicons,
        GreetNewUsers,
        AllowTableRolls,
        AllowCustomTableRolls,
        AllowTableInfo,
        AllowChips,
        AllowSlots,
        AllowGames,
        AllowSettingChannelDescription,
        AllowNsfw,
        AllowRPG,
        StartupChannel,
        RemoveSlotsCooldown,
        RemoveLuckForecastCooldown,
        DefaultSlotsType,
        CommandPrefix,
        AllowChessEicons,
        AllowChess,
        SlotsMultiplierLimit,
        AllowRandomEvents,
        UseFourColorTradingCards,
        UseTarotIcons,
        SortCards,
        SlotsCooldownSeconds,
        ShowSpoilerSlots,
        ShowCommasInNumbers,
        CurrencyName,
        CurrencyNamePlural,
        GreetingMessage,
        GreetUsersOnlyOnceEver,
        SinglePlayerGameCooldownSeconds,
        LuckForecastCooldownSeconds,
        UsePlayingCardEmotes,
        SpoilerAllOutputs,
        DungeonDelveCooldownSeconds
    }
}
        ////todo: apply settings to code
        //public bool UseEicons;
        //public bool UseVcAccountForChips;
        //OnlyOpBotCommands,
        //OnlyOpDeckControls,
        //OnlyOpTableCommands,
