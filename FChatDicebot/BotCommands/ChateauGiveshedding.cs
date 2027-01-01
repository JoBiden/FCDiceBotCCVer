using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!giveshedding</c>: offer another resident something you've shed. See <see cref="SheddingProcessor"/>.</summary>
    public class ChateauGiveshedding : ChatBotCommand
    {
        public ChateauGiveshedding()
        {
            Name = SheddingProcessor.GiveVerb;
            KeepsakeCommandSupport.Describe(this, Name, SheddingProcessor.Verb);
            ShortDescription = "Offer another resident something you've shed.";
            LongDescription = "Offer something you've shed to another resident. If they !consent, it joins their collection with its own SIN (Storied Item Number) and your name on it. What you shed depends on your species that day, such as a feather, a scale or a tuft of fur. Sheddings are keepsakes that they can collect or hand on to someone else with !pay. Each resident can collect one from you per Chateau day. Use !shedding to ask someone for one of theirs instead.";
            CooldownDuration = "1 day";
            CooldownAppliesTo = "each resident who collects a shedding from you";
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            KeepsakeCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
