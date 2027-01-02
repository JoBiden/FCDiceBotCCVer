using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Commitment;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary>
    /// <c>!givestatuette</c>: give away the statuette of yourself. There is deliberately no command to
    /// ask for one. See <see cref="StatuetteProcessor"/>.
    /// </summary>
    public class ChateauGivestatuette : ChatBotCommand
    {
        public ChateauGivestatuette()
        {
            Name = StatuetteProcessor.GiveVerb;
            KeepsakeCommandSupport.Describe(this, Name, "work");
            Category = "Commitment Interaction";
            RelatedCommands = new string[] { "consent", "collection", "work", "volunteer" };
            ShortDescription = "Give another resident the statuette of yourself that you carry.";
            LongDescription = "Offer another resident the statuette of yourself that you carry. If they !consent, it joins their collection with its own SIN (Storied Item Number) and your name on it. You may only carry one at a time, and once you give it to someone, it is unthinkable, impossible, to pass along, so these are usually reserved for someone special. To get another, !work or !volunteer as an artist and you'll sometimes come away with one. Everyone who has given theirs away also gets a new one on January 1.";
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            KeepsakeCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
