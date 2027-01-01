using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    /// <summary><c>!autograph</c>: ask another resident for their autograph. See <see cref="AutographProcessor"/>.</summary>
    public class ChateauAutograph : ChatBotCommand
    {
        public ChateauAutograph()
        {
            Name = AutographProcessor.Verb;
            KeepsakeCommandSupport.Describe(this, Name, AutographProcessor.GiveVerb);
            RelatedCommands = new string[] { AutographProcessor.GiveVerb, AutographProcessor.SignVerb, "consent", "collection", "pay" };
            ShortDescription = "Ask another resident for their autograph.";
            LongDescription = "Ask another resident for an autograph that you keep. They can !consent to give just their signature, or answer with !sign and a line of their own in quotes. It joins your collection with its own SIN (Storied Item Number), and what they wrote never changes. Autographs are keepsakes that you can collect or hand on to someone else with !pay. You can collect one from each resident per Chateau day. Use !giveautograph to offer yours instead.";
            CooldownDuration = "1 day";
            CooldownAppliesTo = "each resident you collect an autograph from";
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            KeepsakeCommandSupport.Run(bot, commandController, rawTerms, address, Name);
        }
    }
}
