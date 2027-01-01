using FChatDicebot.BotCommands.Base;
using FChatDicebot.BotCommands.Support;
using FChatDicebot.Model;
using System;

namespace FChatDicebot.BotCommands
{
    /// <summary>
    /// <c>!payinbulk</c>: hand over an amount of one kind of item, newest first. <c>!pay</c> is the one
    /// for particular items. See <see cref="ItemRequest"/>.
    /// </summary>
    public class ChateauPayinbulk : ChatBotCommand
    {
        public ChateauPayinbulk()
        {
            Name = "payinbulk";
            Category = "Involved Interaction";
            ShortDescription = "Hand over an amount of one kind of collected item.";
            LongDescription = "Hand over an amount of one kind of item from your collection, without picking each one out: bottles, empties, panties, socks, shoes, bras, hats, portraits, autographs, sheddings, or tissues. Your newest go first. Name a substance to narrow down bottles, empties or tissues. Use a negative amount to instead 'bill' someone else and ask them for theirs. To choose exactly which items change hands, use !pay with their SIN (Storied Item Number).";
            Usage = "!payinbulk [noparse][user]NameInUserTag[/user][/noparse] {amount} {kind}\nor\n!payinbulk [noparse][user]NameInUserTag[/user][/noparse] {amount} bottles {substance}";
            RelatedCommands = new string[] { "pay", "collection", "consent" };
            IdentifierCategory = "substance";
            ArgumentKeywords = CollectionSections.AllKeywords();
            RequireChannel = true;
            LockCategory = CommandLockCategory.NONE;
        }

        public override string[] PrepareTerms(string[] rawTerms) => StoriedItem.NormalizeTerms(rawTerms);

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            string recipient = commandController.GetUserNameFromCommandTerms(rawTerms);
            Profile recipientProfile = MonDB.getProfile(recipient);
            if (recipientProfile == null)
            {
                bot.SendPrivateMessage(ChateauInteractionHandler.notFoundText(recipient), address.character);
                return;
            }
            if (string.Equals(recipient, address.character, StringComparison.OrdinalIgnoreCase))
            {
                bot.SendPrivateMessage(ItemPaymentSupport.SelfPaymentText, address.character);
                return;
            }

            ItemPaymentSupport.Send(bot, commandController, rawTerms, address, ItemRequest.ForAnAmount(rawTerms),
                recipient, MonDB.getProfile(address.character), recipientProfile);
        }
    }
}
