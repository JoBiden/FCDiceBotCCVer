using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!shedding</c>: ask another resident for something they've shed. See <see cref="SheddingProcessor"/>.</summary>
    public class ChateauShedding : ChatBotCommand
    {
        public ChateauShedding()
        {
            Name = SheddingProcessor.Verb;
            KeepsakeCommandSupport.Describe(this, Name, SheddingProcessor.GiveVerb);
            ShortDescription = "Ask another resident for something they've shed.";
            LongDescription = "Ask another resident for something they've shed, to keep. If they !consent, it joins your collection with its own SIN (Storied Item Number) and their name on it. What they shed depends on their species that day, such as a feather, a scale or a tuft of fur. Sheddings are keepsakes that you can collect or hand on to someone else with !pay. You can collect one from each resident per Chateau day. Use !giveshedding to offer one of yours instead.";
            CooldownDuration = "1 day";
            CooldownAppliesTo = "each resident you collect a shedding from";
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            KeepsakeCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
