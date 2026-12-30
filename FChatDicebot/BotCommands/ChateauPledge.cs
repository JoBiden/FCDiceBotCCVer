using FChatDicebot.BotCommands.Base;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    public class ChateauPledge : ChatBotCommand
    {
        public ChateauPledge()
        {
            Name = "pledge";
            Aliases = new string[] { };
            Category = "Interaction";
            ShortDescription = "Pledge to perform an interaction in the future";
            LongDescription = "Make a pledge that you will do something with another resident on a later day. Pledges are only for things you intend to do at a later date, so fulfilling one on the same Chateau day you made it will not attest to your honor. You can name the specifics when making a pledge, or leave them off and decide when the time comes. The other party doesn't need to consent to the pledge itself, but does need to !consent when you fulfill it. For a payment, the specifics are an amount and a currency. You can only have one outstanding pledge of each kind to the same resident. The ratio of pledges still outstanding, pledges fulfilled, and pledges abandoned will affect how honorably you are presented when making a new pledge.";
            Usage = "!pledge [noparse][user]NameInUserTag[/user][/noparse] {interactiontype} {specifics, optional}";
            RelatedCommands = new string[] { "pledges", "fulfill", "releasepledge", "abandonpledge" };
            CooldownDuration = null;
            CooldownAppliesTo = null;
            IdentifierCategory = null; //replace with list of interactions once we have a way to output that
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
            PledgeActions.Make(MonDB.GetDatabase(), commandController, address.character, rawTerms)
                .Send(bot, address.character, address.channel);
        }
    }
}
