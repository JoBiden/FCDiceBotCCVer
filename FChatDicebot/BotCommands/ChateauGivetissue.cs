using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!givetissue</c>: offer another resident a tissue you've used. See <see cref="TissueProcessor"/>.</summary>
    public class ChateauGivetissue : ChatBotCommand
    {
        public ChateauGivetissue()
        {
            Name = TissueProcessor.GiveVerb;
            TissueCommandSupport.Describe(this, Name, TissueProcessor.Verb);
            ShortDescription = "Offer another resident a tissue you've used.";
            LongDescription = "Offer a used tissue to another resident. If they !consent, it joins their collection with its own SIN (Storied Item Number) and your name on it. Name a substance to say what you used it for. If you don't name one, it's cum. Used tissues are keepsakes that they can collect or hand on to someone else with !pay. Each resident can collect one from you per Chateau day. Use !tissue to ask someone for one of theirs instead.";
            CooldownDuration = "1 day";
            CooldownAppliesTo = "each resident who collects a used tissue from you";
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            TissueCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
