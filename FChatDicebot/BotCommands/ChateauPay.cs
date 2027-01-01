using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.BotCommands.Support;
using FChatDicebot.SavedData;
using Newtonsoft.Json;
using FChatDicebot.DiceFunctions;
using FChatDicebot.Model;
using System.ComponentModel;

namespace FChatDicebot.BotCommands
{
    public class ChateauPay : ChatBotCommand
    {
        public ChateauPay()
        {
            Name = "pay";
            Aliases = new string[] { };
            Category = "Involved Interaction";
            ShortDescription = "Transfer currency or collected items to/from another resident.";
            LongDescription = "Pay an amount of currency to another character (defaulting to 1 if no amount is specified). Pay a negative amount to instead 'bill' someone else and ask them to pay you. Currency isn't inherently valuable in the Chateau where everyone is cared for one way or another, but people still like to exchange it for goods and services. You can also pass along things from your collection by naming the kind of item: bottles, empties, panties, socks, shoes, bras, hats, portraits, autographs, sheddings, or tissues. Name the kind and the SIN (Storied Item Number) of each one you mean, or put a minus sign on the SIN to ask for it instead. To hand over an amount without picking them out, use !payinbulk. Every item with a SIN carries its story with it.";
            Usage = "!pay [noparse][user]NameInUserTag[/user][/noparse] {amount} {currency}\nor\n!pay {currency}\nor\n!pay [noparse][user]NameInUserTag[/user][/noparse] bottles 12 13\nor\n!pay [noparse][user]NameInUserTag[/user][/noparse] panties 43";
            RelatedCommands = new string[] { "payinbulk", "bank", "work", "volunteer", "collection" };
            CooldownDuration = null;
            CooldownAppliesTo = null;
            IdentifierCategory = "currency";
            // "bottles" / "panties" are argument words. Only matters for a bare-name call
            // ("!pay bob panties 43") — an explicit [user] tag short-circuits the resolver.
            ArgumentKeywords = CollectionSections.AllKeywords();
            RequireBotAdmin = false;
            RequireChannelAdmin = false;
            RequireChannel = true;
            LockCategory = CommandLockCategory.NONE;
        }

        // Only where a kind of item is named, so a currency payment to someone called Sin still works.
        public override string[] PrepareTerms(string[] rawTerms)
        {
            return CollectiblePayment.SectionFor(rawTerms) == null ? rawTerms : StoriedItem.NormalizeTerms(rawTerms);
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            string characterName = address.character;
            string channel = address.channel;
            string identifierType = "currency";
            string recipient = commandController.GetUserNameFromCommandTerms(rawTerms);
            string currency = commandController.GetIdentifierFromCommandTerms(rawTerms, identifierType);
            string[] rawInts = commandController.GetIntsFromCommandTermsAsStrings(rawTerms);
            int paymentAmount = 1; //this is the default if no int was found in the terms
            Profile recipientProfile = MonDB.getProfile(recipient);
            Profile initiatorProfile = MonDB.getProfile(characterName);
            Boolean valid = true;
            if (recipientProfile == null)
            {
                bot.SendPrivateMessage(ChateauInteractionHandler.notFoundText(recipient), characterName);
                valid = false;
            }
            else if (string.Equals(recipient, characterName, StringComparison.OrdinalIgnoreCase))
            {
                bot.SendPrivateMessage(ItemPaymentSupport.SelfPaymentText, characterName);
                valid = false;
            }
            // Collectibles are not a currency bucket, so they branch off before the
            // currency-identifier lookup that would reject the keyword. Checked after the
            // not-found/self-pay guards so those messages stay the same for both kinds of payment.
            else if (CollectiblePayment.SectionFor(rawTerms) != null)
            {
                ItemPaymentSupport.Send(bot, commandController, rawTerms, address, ItemRequest.ForParticularItems(rawTerms),
                    recipient, initiatorProfile, recipientProfile);
                return;
            }
            else if (currency == null)
            {
                bot.SendPrivateMessage(ChateauInteractionHandler.typeNotFoundText(identifierType), characterName);
                valid = false;
            }
            else //check that the payer has enough of the currency to pay
            {
                if (rawInts != null && rawInts.Length > 0)
                {
                    try
                    {
                        paymentAmount = Convert.ToInt32(rawInts[0]);
                    }
                    catch (Exception)
                    {
                        bot.SendPrivateMessage("The payment amount must be a valid whole number.", characterName);
                        valid = false;
                    }
                }
                if (paymentAmount == 0)
                {
                    bot.SendPrivateMessage("We won't waste our time with empty transfers. If you want to transfer nothing, at least specify a non zero amount of nothing!", characterName);
                    valid = false;
                }
                else if (paymentAmount > 0) //normal payment
                {
                    if (!initiatorProfile.currencies.ContainsKey(currency) || initiatorProfile.currencies[currency] < paymentAmount)
                    {
                        if (currency != "nothing")
                        {
                            bot.SendPrivateMessage("You don't have enough " + currency + " to make that payment.", characterName);
                            valid = false;
                        }
                        else if (paymentAmount > 100) //&& currency is "nothing" implied by logic
                        {
                            bot.SendPrivateMessage("You can't pay 'nothing' amounts over 100! Just think of the inflation...", characterName);
                            valid = false;
                        }
                    }
                }
                else //negative payment, requesting funds
                {
                    int billMagnitude = -paymentAmount;
                    if (!recipientProfile.currencies.ContainsKey(currency) || recipientProfile.currencies[currency] < billMagnitude)
                    {
                        if (currency != "nothing")
                        {
                            bot.SendPrivateMessage("They don't have enough " + currency + " to make that payment.", characterName);
                            valid = false;
                        }
                        else if (billMagnitude > 100) //&& currency is "nothing" implied by logic
                        {
                            bot.SendPrivateMessage("You can't ask for 'nothing' amounts over 100! Just think of the inflation...", characterName);
                            valid = false;
                        }
                    }
                }
                if (valid)
                {
                    //payment amount is guaranteed to be non zero here
                    // Delegate consent wording to the processor so it stays in one place
                    // (previously hand-rolled here and had drifted from PaymentGiveProcessor/
                    // PaymentReceiveProcessor's own GetConsentWarning). GetConsentWarning's
                    // identifier slot only carries one string, so fold the magnitude into it
                    // ("100 gold") rather than dropping the amount from the announcement.
                    var processor = InteractionProcessors.InteractionProcessorRegistry.GetProcessor(
                        paymentAmount > 0 ? "paymentGive" : "paymentReceive");
                    string amountAndCurrency = Math.Abs(paymentAmount) + " " + currency;
                    string message = processor.GetConsentWarning(initiatorProfile, recipientProfile, amountAndCurrency);

                    Interaction payInteraction = new Interaction();
                    payInteraction.initiator = characterName;
                    payInteraction.recipient = recipient;
                    payInteraction.identifier = currency;
                    payInteraction.type = paymentAmount > 0 ? "paymentGive" : "paymentReceive";
                    payInteraction.investmentLevel = "involved";
                    payInteraction.interactionTime = DateTime.UtcNow;
                    payInteraction.extraParameters = new MongoDB.Bson.BsonArray
                    {
                        paymentAmount
                    };

                    PendingCommand pendingPay = new PendingCommand();
                    pendingPay.pendingInteraction = payInteraction;
                    pendingPay.awaitingConsentFrom = recipient;

                    MonDB.addPendingCommand(pendingPay);

                    bot.SendMessageInChannel(message, channel);
                }
            }
        }
    }
}
