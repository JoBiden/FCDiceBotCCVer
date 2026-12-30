using FChatDicebot.BotCommands.Base;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    public class ChateauAbandonPledge : ChatBotCommand
    {

        public ChateauAbandonPledge()
        {
            Name = "abandonpledge";
            Aliases = new string[] { };
            Category = "General";
            ShortDescription = "Abandon an active pledge";
            LongDescription = "Abandon an active pledge if it cannot or will not be fulfilled. Abandoning even one pledge will forever change how honor is described to others when making future pledges, but can sometimes be preferred to having too many outstanding pledges. The resident you made the pledge to can also use !releasepledge to let you off without a mark against your honor.";
            Usage = "!abandonpledge [noparse][user]NameInUserTag[/user][/noparse] {interactiontype}";
            RelatedCommands = new string[] { "pledge", "pledges", "fulfill", "releasepledge" };
            CooldownDuration = null;
            CooldownAppliesTo = null;
            IdentifierCategory = null; //replace with list of interaction types once implemented
            RequireBotAdmin = false;
            RequireChannelAdmin = false;
            RequireChannel = false;
            LockCategory = CommandLockCategory.NONE;
            // Takes an interaction type as its second argument; flagged so bare-name
            // resolution treats "cuddle" as that argument rather than an unknown resident.
            TakesInteractionType = true;
        }

        public override void Run(BotMain bot, BotCommandController commandController, string[] rawTerms, string[] terms, MessageAddress address, UserGeneratedCommand command)
        {
            PledgeActions.Abandon(MonDB.GetDatabase(), commandController, address.character, rawTerms)
                .Send(bot, address.character, address.channel);
        }
    }
}
