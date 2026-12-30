using FChatDicebot.BotCommands.Base;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands
{
    public class ChateauFulfill : ChatBotCommand
    {
        public ChateauFulfill()
        {
            Name = "fulfill";
            Aliases = new string[] { };
            Category = "Interaction";
            ShortDescription = "Perform a promised interaction";
            LongDescription = "Initiate an interaction you pledged on an earlier day. If your pledge left the specifics open, add them at the end. Performing the pledged interaction with its own command will fulfill the pledge too. Fulfilling a pledge on the same Chateau day you made it clears it, but will not attest to your honor.";
            Usage = "!fulfill [noparse][user]NameInUserTag[/user][/noparse] {interactiontype} {specifics, if left open}";
            RelatedCommands = new string[] { "pledge", "pledges", "releasepledge", "abandonpledge" };
            CooldownDuration = null;
            CooldownAppliesTo = null;
            IdentifierCategory = null; //replace with 'interaction' once we figure out how to easily list them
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
            FulfillPlan plan = PledgeActions.PlanFulfillment(MonDB.GetDatabase(), commandController, address.character, rawTerms);
            if (plan.Error != null)
            {
                bot.SendPrivateMessage(plan.Error, address.character);
                return;
            }

            ChatBotCommand interactionCommand = commandController.FindCommandByName(plan.CommandName);
            if (interactionCommand == null)
            {
                // A pledge on record for an interaction with no command: not a resident's typo
                // (their typo can't match a stored pledge), so this one is a bug report.
                bot.SendPrivateMessage($"The interaction type '{plan.CommandName}' no longer exists. This shouldn't happen! Tell [user]Queen Contract[/user] immediately! Tell her to look at the processors!", address.character);
                return;
            }

            // Same preparation RunChatBotCommand gives a command it dispatches itself.
            string[] lowered = Utils.FixComparators(Utils.TrimStringsAndRemoveEmpty(Utils.LowercaseStrings(plan.RawTerms)));
            var handoff = new UserGeneratedCommand
            {
                characterName = command.characterName,
                channel = command.channel,
                guild = command.guild,
                commandName = plan.CommandName,
                channelOpRequested = command.channelOpRequested,
                rawTerms = plan.RawTerms,
                terms = lowered,
                ops = command.ops
            };
            interactionCommand.Run(bot, commandController, plan.RawTerms, lowered, address, handoff);
        }
    }
}
