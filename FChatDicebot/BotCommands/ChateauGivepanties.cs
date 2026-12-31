using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!givepanties</c>: offer another resident an article of your own: they must <c>!consent</c> to keeping it. See <see cref="ClothingProcessor"/>.</summary>
    public class ChateauGivepanties : ChatBotCommand
    {
        public ChateauGivepanties()
        {
            Name = "givepanties";
            ClothingCommandSupport.DescribeOffering(this, ClothingKind.Panties);
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            KeepsakeCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
