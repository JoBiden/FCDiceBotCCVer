using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!hat</c>: ask another resident for one of theirs to keep. See <see cref="ClothingProcessor"/>.</summary>
    public class ChateauHat : ChatBotCommand
    {
        public ChateauHat()
        {
            Name = "hat";
            ClothingCommandSupport.DescribeAsking(this, ClothingKind.Hat);
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            ClothingCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
