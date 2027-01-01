using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!giveautograph</c>: offer another resident your autograph. See <see cref="AutographProcessor"/>.</summary>
    public class ChateauGiveautograph : ChatBotCommand
    {
        public ChateauGiveautograph()
        {
            Name = AutographProcessor.GiveVerb;
            KeepsakeCommandSupport.Describe(this, Name, AutographProcessor.Verb);
            Usage += " \"Optional line\"";
            ShortDescription = "Offer another resident your autograph.";
            LongDescription = "Offer your autograph to another resident, with a line in quotes of up to " + AutographProcessor.MaxLineLength + " characters if you like. If they !consent, it joins their collection with its own SIN (Storied Item Number), and what you wrote never changes. Autographs are keepsakes that they can collect or hand on to someone else with !pay. Each resident can collect one from you per Chateau day. Use !autograph to ask someone for theirs instead.";
            CooldownDuration = "1 day";
            CooldownAppliesTo = "each resident who collects an autograph from you";
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            if (!AutographCommandSupport.TryReadLine(rawTerms, out string line, out string error))
            {
                bot.SendPrivateMessage(error, address.character);
                return;
            }

            KeepsakeCommandSupport.Run(bot, commandController, rawTerms, address, Name, line);
        }
    }
}
