using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!portrait</c>: ask another resident to pose for a portrait to keep. See <see cref="PortraitProcessor"/>.</summary>
    public class ChateauPortrait : ChatBotCommand
    {
        public ChateauPortrait()
        {
            Name = PortraitProcessor.Verb;
            KeepsakeCommandSupport.Describe(this, Name, PortraitProcessor.GiveVerb);
            ShortDescription = "Ask another resident to pose for a portrait.";
            LongDescription = "Ask another resident to pose for a portrait that you keep. If they !consent, Chroma inks them as they are that day, and it joins your collection with its own SIN (Storied Item Number). Their species and outfit in the portrait never change. Portraits are keepsakes that you can collect or hand on to someone else with !pay. You can collect one of each resident per week. Use !giveportrait to offer one of yourself instead.";
            CooldownDuration = "7 days";
            CooldownAppliesTo = "each resident you collect a portrait of";
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            KeepsakeCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
