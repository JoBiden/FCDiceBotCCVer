using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!bra</c>: ask another resident for one of theirs to keep. See <see cref="ClothingProcessor"/>.</summary>
    public class ChateauBra : ChatBotCommand
    {
        public ChateauBra()
        {
            Name = "bra";
            ClothingCommandSupport.DescribeAsking(this, ClothingKind.Bra);
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            ClothingCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
