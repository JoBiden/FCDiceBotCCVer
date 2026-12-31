using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!socks</c>: ask another resident for one of theirs to keep. See <see cref="ClothingProcessor"/>.</summary>
    public class ChateauSocks : ChatBotCommand
    {
        public ChateauSocks()
        {
            Name = "socks";
            ClothingCommandSupport.DescribeAsking(this, ClothingKind.Socks);
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            KeepsakeCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
