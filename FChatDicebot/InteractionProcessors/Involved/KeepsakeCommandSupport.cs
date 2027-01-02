using FChatDicebot.BotCommands.Support;
using FChatDicebot.BotCommands;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.Model;
using System;

namespace FChatDicebot.InteractionProcessors.Involved
{
    /// <summary>
    /// Wiring shared by the asking and offering commands of every <see cref="KeepsakeProcessor"/>.
    /// They parse identically (a single <c>[user]</c> tag) and differ only in the verb typed, which
    /// decides which side ends up holding the item.
    ///
    /// Lives outside <c>FChatDicebot.BotCommands</c> so the reflection-based loader in
    /// <see cref="BotCommandController"/> doesn't try to <c>Activator.CreateInstance</c> it as a
    /// chat command. Mirrors the <see cref="SourceDrinkCommandSupport"/> pattern.
    ///
    /// There is no self-target path: both verbs require a target and the processor refuses a
    /// self-target outright.
    /// </summary>
    public static class KeepsakeCommandSupport
    {
        /// <summary>
        /// The metadata every such command shares. Each verb is still its own command class because
        /// the command loader only takes direct subclasses of <see cref="ChatBotCommand"/>.
        /// </summary>
        public static void Describe(ChatBotCommand command, string verb, string otherVerb)
        {
            command.Aliases = new string[] { };
            command.Category = "Involved Interaction";
            command.Usage = "!" + verb + " [noparse][user]NameInUserTag[/user][/noparse]";
            command.RelatedCommands = new string[] { otherVerb, "consent", "collection", "pay" };
            command.IdentifierCategory = null;
            command.RequireBotAdmin = false;
            command.RequireChannelAdmin = false;
            command.RequireChannel = true;
            command.LockCategory = CommandLockCategory.NONE;
        }

        public static void Run(
            BotMain bot,
            BotCommandController commandController,
            string[] rawTerms,
            MessageAddress address,
            string typedVerb,
            string line = null)
        {
            string characterName = address.character;
            string channel = address.channel;

            Profile initiatorProfile = MonDB.getProfile(characterName);
            if (initiatorProfile == null)
            {
                bot.SendPrivateMessage(ChateauInteractionHandler.notFoundText(characterName), characterName);
                return;
            }

            string recipient = commandController.GetUserNameFromCommandTerms(rawTerms);
            if (recipient == null || MonDB.getProfile(recipient) == null)
            {
                bot.SendPrivateMessage(ChateauInteractionHandler.notFoundText(recipient), characterName);
                return;
            }

            var processor = (KeepsakeProcessor)InteractionProcessorRegistry.GetProcessor(typedVerb);

            // The typed verb rides here so ProcessInteraction can pick the right holder.
            string identifier = KeepsakeProcessor.ComposeIdentifier(typedVerb, 0, line);

            // Delegate validation to the processor: profile existence, self-target, status-effect
            // blockers, and the item's own limit (which side holds depends on the typed verb).
            var validation = processor.ValidateInteraction(characterName, recipient, identifier, typedVerb);
            if (!validation.IsValid)
            {
                bot.SendPrivateMessage(validation.ErrorMessage, characterName);
                return;
            }

            Profile recipientProfile = MonDB.getProfile(recipient);

            var interaction = new Interaction
            {
                initiator = characterName,
                recipient = recipient,
                type = typedVerb,
                identifier = identifier,
                investmentLevel = processor.InvestmentLevel,
                interactionTime = DateTime.UtcNow,
            };

            var pending = new PendingCommand
            {
                pendingInteraction = interaction,
                awaitingConsentFrom = recipient,
            };
            string consentMessage = processor.GetConsentWarning(
                initiatorProfile, recipientProfile, interaction.identifier);
            ConsentRequests.Post(bot, pending, consentMessage, channel);
        }
    }
}
