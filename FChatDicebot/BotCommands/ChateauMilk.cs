using FChatDicebot.BotCommands.Support;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;
using System;

namespace FChatDicebot.BotCommands
{
    /// <summary>
    /// Milk a specific substance out of another resident. Produces 1–3 tagged bottles
    /// (rolled at consent) in the initiator's milk inventory. One milking per direction
    /// per day, regardless of substance — milking someone doesn't stop them milking you
    /// back today. The Chateau provides the empties; no inventory precondition.
    ///
    /// Milking yourself is refused by the processor's validation, like every other failure.
    /// </summary>
    public class ChateauMilk : ChatBotCommand
    {
        public ChateauMilk()
        {
            Name = "milk";
            Aliases = new string[] { };
            Category = "Involved Interaction";
            ShortDescription = "Milk a substance from another resident.";
            LongDescription = "Milk a specified substance from another resident, gaining 1 to 3 bottles. The bottles might be pure or corrupted based on who was milked. You can only milk a specified resident once per day.";
            Usage = "!milk [noparse][user]NameInUserTag[/user][/noparse] {substance}";
            RelatedCommands = new string[] { "collection", "drink", "drinkfrom", "feed", "golden", "consent", "dossier" };
            CooldownDuration = "1 day, per-direction";
            CooldownAppliesTo = "initiator (per recipient)";
            IdentifierCategory = "substance";
            RequireBotAdmin = false;
            RequireChannelAdmin = false;
            RequireChannel = true;
            LockCategory = CommandLockCategory.NONE;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            string characterName = address.character;
            string channel = address.channel;
            string identifierType = "substance";
            string recipient = commandController.GetUserNameFromCommandTerms(rawTerms);
            string substance = commandController.GetIdentifierFromCommandTerms(rawTerms, identifierType);

            Profile initiatorProfile = MonDB.getProfile(characterName);

            if (recipient == null || MonDB.getProfile(recipient) == null)
            {
                bot.SendPrivateMessage(ChateauInteractionHandler.notFoundText(recipient), characterName);
                return;
            }

            Profile recipientProfile = MonDB.getProfile(recipient);

            // Delegate validation to the processor so the command-time check uses the
            // exact same rules as the consent-time recheck (substance category, pair
            // lock not active, status-effect blockers). Any failure surfaces the
            // processor's own reason text.
            var processor = (MilkProcessor)InteractionProcessors.InteractionProcessorRegistry.GetProcessor("milk");
            var validation = processor.ValidateInteraction(characterName, recipient, substance);
            if (!validation.IsValid)
            {
                bot.SendPrivateMessage(validation.ErrorMessage, characterName);
                return;
            }

            Interaction milkInteraction = new Interaction
            {
                initiator = characterName,
                recipient = recipient,
                identifier = substance,
                type = "milk",
                investmentLevel = "involved",
                interactionTime = DateTime.UtcNow,
            };

            PendingCommand pendingMilk = new PendingCommand
            {
                pendingInteraction = milkInteraction,
                awaitingConsentFrom = recipient,
            };

            string consentMessage = processor.GetConsentWarning(initiatorProfile, recipientProfile, substance);
            ConsentRequests.Post(bot, pendingMilk, consentMessage, channel);
        }
    }
}
