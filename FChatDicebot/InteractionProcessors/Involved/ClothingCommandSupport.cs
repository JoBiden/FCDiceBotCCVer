using FChatDicebot.BotCommands;
using FChatDicebot.BotCommands.Base;
using FChatDicebot.Model;
using System;

namespace FChatDicebot.InteractionProcessors.Involved
{
    /// <summary>
    /// Shared help text and wiring for every <see cref="ClothingKind"/>'s asking and offering
    /// commands. They parse identically (a single <c>[user]</c> tag) and differ only in the verb
    /// typed, which decides which side ends up holding the item.
    ///
    /// Lives outside <c>FChatDicebot.BotCommands</c> so the reflection-based loader in
    /// <see cref="BotCommandController"/> doesn't try to <c>Activator.CreateInstance</c> it as a
    /// chat command. Mirrors the <see cref="SourceDrinkCommandSupport"/> pattern.
    ///
    /// There is no self-target path: unlike a climax, a resident keeping their own clothes isn't
    /// an act, so both verbs require a target and the processor refuses a self-target outright.
    /// </summary>
    public static class ClothingCommandSupport
    {
        /// <summary>
        /// Fill in an asking command. Each verb is still its own command class because the command
        /// loader only takes direct subclasses of <see cref="ChatBotCommand"/>.
        /// </summary>
        public static void DescribeAsking(ChatBotCommand command, ClothingKind kind)
        {
            DescribeShared(command, kind.Verb, kind.GiveVerb);
            command.ShortDescription = "Ask another resident for " + kind.OneOf("their") + ".";
            command.LongDescription = "Ask another resident for " + kind.OneOf("their") + " to keep. If they !consent, "
                + (kind.IsPair ? "the pair" : "it") + " joins your collection with its own number and their name on it. "
                + Utils.Capitalize(kind.Plural) + " are keepsakes that you can collect or hand on to someone else with !pay. "
                + "Each resident has one" + (kind.IsPair ? " pair" : "") + " to give away per Chateau day, but you can "
                + "collect from as many residents as you like. Use !" + kind.GiveVerb + " to offer "
                + (kind.IsPair ? "a pair" : "one") + " of your own instead.";
        }

        /// <summary>Fill in an offering command. See <see cref="DescribeAsking"/>.</summary>
        public static void DescribeOffering(ChatBotCommand command, ClothingKind kind)
        {
            DescribeShared(command, kind.GiveVerb, kind.Verb);
            command.ShortDescription = "Offer another resident " + kind.OneOf("your own") + ".";
            command.LongDescription = "Offer " + kind.OneOf("your own") + " to another resident. If they !consent, "
                + (kind.IsPair ? "the pair" : "it") + " joins their collection with its own number and your name on it. "
                + Utils.Capitalize(kind.Plural) + " are keepsakes that they can collect or hand on to someone else with !pay. "
                + "You have one" + (kind.IsPair ? " pair" : "") + " to give away per Chateau day, whoever receives it. "
                + "Use !" + kind.Verb + " to ask someone for " + (kind.IsPair ? "a pair" : "one") + " of theirs instead.";
        }

        private static void DescribeShared(ChatBotCommand command, string verb, string otherVerb)
        {
            command.Aliases = new string[] { };
            command.Category = "Involved Interaction";
            command.Usage = "!" + verb + " [noparse][user]NameInUserTag[/user][/noparse]";
            command.RelatedCommands = new string[] { otherVerb, "consent", "collection", "pay" };
            command.CooldownDuration = "1 day";
            command.CooldownAppliesTo = "the resident giving the item away";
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
            string typedVerb)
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

            var processor = (ClothingProcessor)InteractionProcessorRegistry.GetProcessor(typedVerb);

            // Delegate validation to the processor: profile existence, self-target, status-effect
            // blockers, and the giver's daily limit (which side gives depends on the typed verb).
            var validation = processor.ValidateInteraction(characterName, recipient, null, typedVerb);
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
                // The typed verb rides here so ProcessInteraction can pick the right holder.
                type = typedVerb,
                identifier = ClothingProcessor.ComposeIdentifier(typedVerb, 0),
                investmentLevel = "involved",
                interactionTime = DateTime.UtcNow,
            };

            var pending = new PendingCommand
            {
                pendingInteraction = interaction,
                awaitingConsentFrom = recipient,
            };
            MonDB.addPendingCommand(pending);

            string consentMessage = processor.GetConsentWarning(
                initiatorProfile, recipientProfile, interaction.identifier);
            bot.SendMessageInChannel(consentMessage, channel);
        }
    }
}
