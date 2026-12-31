using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!panties</c>: ask another resident for one of theirs to keep. See <see cref="ClothingProcessor"/>.</summary>
    public class ChateauPanties : ChatBotCommand
    {
        public ChateauPanties()
        {
            Name = "panties";
            ClothingCommandSupport.DescribeAsking(this, ClothingKind.Panties);
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            ClothingCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
