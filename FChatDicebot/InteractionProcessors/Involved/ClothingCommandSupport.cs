using FChatDicebot.BotCommands.Base;

namespace FChatDicebot.InteractionProcessors.Involved
{
    /// <summary>
    /// Shared help text for every <see cref="ClothingKind"/>'s asking and offering commands. See
    /// <see cref="KeepsakeCommandSupport"/> for the wiring.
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
                + (kind.IsPair ? "the pair" : "it") + " joins your collection with its own SIN (Storied Item Number) and their name on it. "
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
                + (kind.IsPair ? "the pair" : "it") + " joins their collection with its own SIN (Storied Item Number) and your name on it. "
                + Utils.Capitalize(kind.Plural) + " are keepsakes that they can collect or hand on to someone else with !pay. "
                + "You have one" + (kind.IsPair ? " pair" : "") + " to give away per Chateau day, whoever receives it. "
                + "Use !" + kind.Verb + " to ask someone for " + (kind.IsPair ? "a pair" : "one") + " of theirs instead.";
        }

        private static void DescribeShared(ChatBotCommand command, string verb, string otherVerb)
        {
            KeepsakeCommandSupport.Describe(command, verb, otherVerb);
            command.CooldownDuration = "1 day";
            command.CooldownAppliesTo = "the resident giving the item away";
        }
    }
}
