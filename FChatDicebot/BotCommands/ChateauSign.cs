using FChatDicebot.BotCommands.Base;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;
using System;

namespace FChatDicebot.BotCommands
{
    /// <summary>
    /// <c>!sign</c>: consent to an <c>!autograph</c> request and write a line on it. See
    /// <see cref="AutographProcessor"/>.
    /// </summary>
    public class ChateauSign : ChatBotCommand
    {
        public ChateauSign()
        {
            Name = AutographProcessor.SignVerb;
            KeepsakeCommandSupport.Describe(this, Name, AutographProcessor.Verb);
            Usage += " \"Optional line\"";
            RelatedCommands = new string[] { AutographProcessor.Verb, AutographProcessor.GiveVerb, "consent", "collection" };
            ShortDescription = "Answer an autograph request with a line of your own.";
            LongDescription = "Sign an autograph for a resident who asked you with !autograph, adding a line in quotes of up to " + AutographProcessor.MaxLineLength + " characters. Signing counts as your !consent. Leave the line out to give just your signature.";
            CooldownDuration = null;
            CooldownAppliesTo = null;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            string signer = address.character;
            if (MonDB.getProfile(signer) == null)
            {
                bot.SendPrivateMessage(ChateauInteractionHandler.notFoundText(signer), signer);
                return;
            }

            if (!AutographCommandSupport.TryReadLine(rawTerms, out string line, out string error))
            {
                bot.SendPrivateMessage(error, signer);
                return;
            }

            string asker = commandController.GetUserNameFromCommandTerms(rawTerms);
            PendingCommand request = AutographCommandSupport.FindRequest(MonDB.getPending(signer), asker, DateTime.UtcNow);
            if (request == null)
            {
                Profile askerProfile = asker == null ? null : MonDB.getProfile(asker);
                bot.SendPrivateMessage(askerProfile == null
                    ? ChateauInteractionHandler.notFoundText(asker)
                    : (askerProfile.displayName ?? asker) + " isn't waiting on an autograph from you. Use !"
                        + AutographProcessor.GiveVerb + " to offer them one instead.", signer);
                return;
            }

            request.pendingInteraction.identifier = KeepsakeProcessor.ComposeIdentifier(AutographProcessor.Verb, 0, line);
            string result = ChateauConsent.ProcessOneToOneSeat(bot, request);
            if (!string.IsNullOrEmpty(result)) bot.SendMessageInChannel(result, address.channel);
        }
    }
}
