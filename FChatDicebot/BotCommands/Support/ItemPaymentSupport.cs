using FChatDicebot.Model;
using System;

namespace FChatDicebot.BotCommands.Support
{
    /// <summary>Sends the offer or bill for items, for both <c>!pay</c> and <c>!payinbulk</c>.</summary>
    public static class ItemPaymentSupport
    {
        public const string SelfPaymentText =
            "You can't pay yourself. You can !volunteer and even !employ yourself or others, then !work for money.";

        /// <summary>
        /// Resolves the request down to concrete serial numbers up front and stores those on the pending
        /// command, so the consent-time recheck asks an exact question ("does the payer still hold this
        /// one?") rather than re-running a filter that could quietly select different items than the
        /// recipient agreed to.
        ///
        /// The whole parcel is one type: the stored identifier holds a single token, and the completion
        /// message names the goods from it.
        /// </summary>
        public static void Send(BotMain bot, BotCommandController commandController, string[] rawTerms, MessageAddress address,
            ItemRequest request, string recipient, Profile initiatorProfile, Profile recipientProfile)
        {
            string characterName = address.character;
            if (request.Error != null)
            {
                bot.SendPrivateMessage(request.Error, characterName);
                return;
            }

            CollectionSection section = request.Section;
            string substanceFilter = commandController.GetIdentifierFromCommandTerms(rawTerms, "substance");
            var selection = CollectiblePayment.Select(request.IsBill ? recipientProfile : initiatorProfile,
                section, request.Serials, substanceFilter, request.Amount);
            if (!selection.IsValid)
            {
                bot.SendPrivateMessage(
                    request.IsBill ? selection.ThirdPartyError(recipientProfile.displayName) : selection.PayerFacingError,
                    characterName);
                return;
            }

            string type = request.IsBill ? "paymentReceive" : "paymentGive";
            var processor = InteractionProcessors.InteractionProcessorRegistry.GetProcessor(type);
            string described = CollectiblePayment.Describe(MonDB.GetDatabase(), section, selection.Items);

            var interaction = new Interaction
            {
                initiator = characterName,
                recipient = recipient,
                // The type token, not a generic marker: the completion messages read it back, and
                // every payment completed before panties existed carries "bottles" and still resolves.
                identifier = section.FilterToken,
                type = type,
                investmentLevel = "involved",
                interactionTime = DateTime.UtcNow,
                extraParameters = new MongoDB.Bson.BsonArray { request.IsBill ? -request.Amount : request.Amount },
            };
            // The exact items promised, each carrying whether it was spent at promise time.
            // Everything after this point works from these, not from the filter that found them.
            foreach (var item in selection.Items)
            {
                interaction.extraParameters.Add(CollectiblePayment.EncodePromise(item));
            }

            MonDB.addPendingCommand(new PendingCommand { pendingInteraction = interaction, awaitingConsentFrom = recipient });
            bot.SendMessageInChannel(processor.GetConsentWarning(initiatorProfile, recipientProfile, described), address.channel);
        }
    }
}
