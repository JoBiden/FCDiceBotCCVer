using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!shoes</c>: ask another resident for one of theirs to keep. See <see cref="ClothingProcessor"/>.</summary>
    public class ChateauShoes : ChatBotCommand
    {
        public ChateauShoes()
        {
            Name = "shoes";
            ClothingCommandSupport.DescribeAsking(this, ClothingKind.Shoes);
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            ClothingCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
