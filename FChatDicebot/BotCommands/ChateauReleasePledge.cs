using FChatDicebot.BotCommands.Base;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    public class ChateauReleasePledge : ChatBotCommand
    {

        public ChateauReleasePledge()
        {
            Name = "releasepledge";
            Aliases = new string[] { };
            Category = "General";
            ShortDescription = "Release someone from a pledge they made to you";
            LongDescription = "Release another resident from a pledge they made to you. It won't count against their honor, nor as a promise kept. They don't need to consent.";
            Usage = "!releasepledge [noparse][user]NameInUserTag[/user][/noparse] {interactiontype}";
            RelatedCommands = new string[] { "pledge", "pledges", "fulfill", "abandonpledge" };
            CooldownDuration = null;
            CooldownAppliesTo = null;
            IdentifierCategory = null; //replace with list of interaction types once implemented
            RequireBotAdmin = false;
            RequireChannelAdmin = false;
            RequireChannel = true;
            LockCategory = CommandLockCategory.NONE;
            // Takes an interaction type as its second argument; flagged so bare-name
            // resolution treats "cuddle" as that argument rather than an unknown resident.
            TakesInteractionType = true;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            PledgeActions.Release(MonDB.GetDatabase(), commandController, address.character, rawTerms)
                .Send(bot, address.character, address.channel);
        }
    }
}
