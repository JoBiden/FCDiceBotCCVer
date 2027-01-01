using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!tissue</c>: ask another resident for a tissue they've used. See <see cref="TissueProcessor"/>.</summary>
    public class ChateauTissue : ChatBotCommand
    {
        public ChateauTissue()
        {
            Name = TissueProcessor.Verb;
            TissueCommandSupport.Describe(this, Name, TissueProcessor.GiveVerb);
            ShortDescription = "Ask another resident for a tissue they've used.";
            LongDescription = "Ask another resident for a used tissue to keep. If they !consent, it joins your collection with its own SIN (Storied Item Number) and their name on it. Name a substance to say what it was used for. If you don't name one, it's cum. Used tissues are keepsakes that you can collect or hand on to someone else with !pay. You can collect one from each resident per Chateau day. Use !givetissue to offer one of yours instead.";
            CooldownDuration = "1 day";
            CooldownAppliesTo = "each resident you collect a used tissue from";
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            TissueCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
