using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!giveportrait</c>: offer another resident a portrait of yourself. See <see cref="PortraitProcessor"/>.</summary>
    public class ChateauGiveportrait : ChatBotCommand
    {
        public ChateauGiveportrait()
        {
            Name = PortraitProcessor.GiveVerb;
            KeepsakeCommandSupport.Describe(this, Name, PortraitProcessor.Verb);
            ShortDescription = "Offer another resident a portrait of yourself.";
            LongDescription = "Offer a portrait of yourself to another resident. If they !consent, Chroma inks you as you are that day, and it joins their collection with its own SIN (Storied Item Number). Your species and outfit in the portrait never change. Portraits are keepsakes that they can collect or hand on to someone else with !pay. Each resident can collect one of you per week. Use !portrait to ask someone for one of theirs instead.";
            CooldownDuration = "7 days";
            CooldownAppliesTo = "each resident who collects a portrait of you";
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            KeepsakeCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
