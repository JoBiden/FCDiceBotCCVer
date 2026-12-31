using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!givehat</c>: offer another resident an article of your own: they must <c>!consent</c> to keeping it. See <see cref="ClothingProcessor"/>.</summary>
    public class ChateauGivehat : ChatBotCommand
    {
        public ChateauGivehat()
        {
            Name = "givehat";
            ClothingCommandSupport.DescribeOffering(this, ClothingKind.Hat);
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            ClothingCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
