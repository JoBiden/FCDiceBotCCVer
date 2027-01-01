using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors;
using FChatDicebot.InteractionProcessors.Commitment;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>What a pledge command wants said, and to whom. At most one of the two is set.</summary>
    public class PledgeReply
    {
        public string ChannelMessage { get; private set; }
        public string PrivateMessage { get; private set; }

        public static PledgeReply Channel(string message) { return new PledgeReply { ChannelMessage = message }; }
        public static PledgeReply Private(string message) { return new PledgeReply { PrivateMessage = message }; }

        public void Send(BotMain bot, string characterName, string channel)
        {
            if (!string.IsNullOrEmpty(ChannelMessage)) bot.SendMessageInChannel(ChannelMessage, channel);
            if (!string.IsNullOrEmpty(PrivateMessage)) bot.SendPrivateMessage(PrivateMessage, characterName);
        }
    }

    /// <summary>
    /// What <c>!fulfill</c> decided: either a refusal, or the real command to run and the terms to
    /// run it with.
    /// </summary>
    public class FulfillPlan
    {
        public string Error { get; set; }
        public string CommandName { get; set; }
        public string[] RawTerms { get; set; }
    }

    /// <summary>
    /// The decisions behind the pledge commands, kept apart from the command classes so they can
    /// be exercised without a live bot.
    /// </summary>
    public static class PledgeActions
    {
        private const string TypeUsage = "[noparse][user]NameInUserTag[/user][/noparse] interactiontype";

        // ---- !pledge ----

        public static PledgeReply Make(IChateauDatabase database, BotCommandController controller, string pledger, string[] rawTerms)
        {
            string pledgee = controller.GetUserNameFromCommandTerms(rawTerms);
            Profile pledgerProfile = database.GetProfile(pledger);
            Profile pledgeeProfile = database.GetProfile(pledgee);
            if (pledgerProfile == null) return PledgeReply.Private(ChateauInteractionHandler.notRegisteredText());
            if (pledgeeProfile == null) return PledgeReply.Private(ChateauInteractionHandler.notFoundText(pledgee));
            if (string.Equals(pledger, pledgee, StringComparison.OrdinalIgnoreCase)) return PledgeReply.Private(PledgeText.SelfPledge);

            string typed = ReadType(database, controller, rawTerms);
            if (string.IsNullOrEmpty(typed))
            {
                return PledgeReply.Private("Please specify which interaction type you want to pledge. Usage: !pledge " + TypeUsage);
            }

            string type = PledgeSupport.CanonicalType(typed);
            IInteractionProcessor processor = PledgeSupport.GetProcessor(type);
            // Billing is the one interaction that promises nothing, so there's nothing to pledge.
            if (processor == null || PledgeSupport.IsPaymentInteraction(type))
            {
                return PledgeReply.Private(ChateauInteractionHandler.interactionTypeNotFoundText(typed));
            }
            if (string.Equals(processor.InvestmentLevel, "casual", StringComparison.OrdinalIgnoreCase))
            {
                return PledgeReply.Private(PledgeText.CasualPledge);
            }

            Pledge existing = PledgeSupport.ActivePledges(database, pledger, pledgee, type).FirstOrDefault();
            if (existing != null) return PledgeReply.Private(PledgeText.Overlap(existing, pledgeeProfile.displayName));

            string identifier = null;
            int? amount = null;
            var details = DetailTerms(rawTerms, typed);
            string error = PledgeSupport.IsPayment(type)
                ? ReadPaymentDetail(database, details, out identifier, out amount)
                : ReadDetail(database, CategoryFor(controller, type), type, details, out identifier);
            if (error != null) return PledgeReply.Private(error);

            var pledge = new Pledge
            {
                pledger = pledger,
                pledgee = pledgee,
                interactionType = type,
                identifier = identifier,
                amount = amount,
                investmentLevel = processor.InvestmentLevel,
                pledgeTime = DateTime.UtcNow,
                status = PledgeSupport.Active
            };
            database.AddPledge(pledge);
            PledgeSupport.SyncOutstandingCount(database, pledger);

            // Re-read so the reputation remark describes the record including this pledge.
            string message = PledgeText.Made(pledge, pledgerProfile.displayName, pledgeeProfile.displayName)
                + ReputationRemark(database.GetProfile(pledger));

            // Titles are granted here, on the action that earned them. The consent path's sweep
            // would otherwise announce them on top of some later, unrelated interaction.
            return PledgeReply.Channel(message + ChateauSystemTitles.CheckAndGrantTitles(pledger));
        }

        private static string ReadDetail(IChateauDatabase database, string category, string type, List<string> details, out string identifier)
        {
            identifier = null;
            if (details.Count == 0) return null;
            // Nothing to pick from a list: the detail is free text or an amount.
            if (string.IsNullOrEmpty(category)) return PledgeText.DetailNotPledgeable;

            var known = new HashSet<string>(
                database.GetIdentifiersByCategory(category).Where(i => i != null && !string.IsNullOrEmpty(i.type)).Select(i => i.type),
                StringComparer.OrdinalIgnoreCase);
            string match = details.FirstOrDefault(known.Contains);

            if (details.Any(IsNumber) || (match == null && details.Any(d => type == "breed" && BreedProcessor.IsMysteryKeyword(d))))
            {
                return PledgeText.DetailNotPledgeable;
            }
            if (match == null || (NeedsDrinkable(type) && SubstanceBodyparts.ResolveDrinkable(database, match) == null))
            {
                return PledgeText.DetailNotFound(category);
            }
            identifier = match.ToLowerInvariant();
            return null;
        }

        private static string ReadPaymentDetail(IChateauDatabase database, List<string> details, out string currency, out int? amount)
        {
            currency = null;
            amount = null;
            if (details.Count == 0) return null;
            if (CollectionSections.ByKeywordIn(details) != null) return PledgeText.DetailNotPledgeable;

            int parsed;
            foreach (string term in details)
            {
                if (int.TryParse(term, out parsed))
                {
                    amount = parsed;
                    break;
                }
            }
            if (amount.HasValue && amount.Value <= 0) return PledgeText.AmountNotPositive;

            var known = new HashSet<string>(
                database.GetIdentifiersByCategory("currency").Where(i => i != null && !string.IsNullOrEmpty(i.type)).Select(i => i.type),
                StringComparer.OrdinalIgnoreCase);
            string match = details.FirstOrDefault(known.Contains);
            if (match != null)
            {
                currency = match.ToLowerInvariant();
                return null;
            }
            return details.All(IsNumber) ? PledgeText.AmountWithoutCurrency : PledgeText.DetailNotFound("currency");
        }

        // Milking and source drinks accept only some substances, so a pledge naming any other
        // could never be kept.
        private static bool NeedsDrinkable(string type)
        {
            return type == "milk" || type == "drinkfrom" || type == "letdrink";
        }

        // ---- !fulfill ----

        /// <summary>
        /// Turn <c>!fulfill Bob feed</c> into the <c>!feed</c> the pledge describes. The real command
        /// then does its own checks and prompt, and consent settles the pledge.
        /// </summary>
        public static FulfillPlan PlanFulfillment(IChateauDatabase database, BotCommandController controller, string pledger, string[] rawTerms)
        {
            Pledge pledge;
            string typed;
            string pledgeeName;
            string error = FindOwnPledge(database, controller, pledger, rawTerms,
                "Please specify which pledged interaction you want to fulfill. Usage: !fulfill " + TypeUsage,
                out pledge, out typed, out pledgeeName);
            if (error != null) return new FulfillPlan { Error = error };

            string commandName = PledgeSupport.CanonicalType(pledge.interactionType);
            var details = DetailTerms(rawTerms, typed);
            var words = details.Where(d => !IsNumber(d)).ToList();
            bool named = words.Any(w => string.Equals(w, pledge.identifier, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrEmpty(pledge.identifier) && words.Count > 0 && !named)
            {
                return new FulfillPlan { Error = PledgeText.WrongDetail(pledge, pledgeeName) };
            }

            var terms = rawTerms.ToList();
            terms.RemoveAt(TypeIndex(rawTerms, typed));
            if (pledge.amount.HasValue && !details.Any(IsNumber)) terms.Add(pledge.AmountOwed.ToString());
            if (!string.IsNullOrEmpty(pledge.identifier) && !named) terms.Add(pledge.identifier);
            return new FulfillPlan { CommandName = commandName, RawTerms = terms.ToArray() };
        }

        // ---- !abandonpledge ----

        public static PledgeReply Abandon(IChateauDatabase database, BotCommandController controller, string pledger, string[] rawTerms)
        {
            Pledge pledge;
            string typed;
            string pledgeeName;
            string error = FindOwnPledge(database, controller, pledger, rawTerms,
                "Please specify which pledged interaction you intend to abandon. Usage: !abandonpledge " + TypeUsage,
                out pledge, out typed, out pledgeeName);
            if (error != null) return PledgeReply.Private(error);

            if (!pledge.abandonWarned)
            {
                // Warn only. The pledge stays active, so a pledger who reconsiders still sees it in
                // !pledges and can still fulfill it.
                pledge.abandonWarned = true;
                database.UpdatePledge(pledge);
                return PledgeReply.Private("Abandoning an active pledge is not to be taken lightly. [b]Your dossier will carry a permanent record of how many pledges you have abandoned, and those you make pledges to will be informed of your likelihood to carry through a pledge.[/b] If you would still like to proceed with abandoning your pledge, try to do so once more. You will only be warned once per pledge.");
            }

            PledgeSupport.Close(database, pledge, PledgeSupport.Abandoned);
            database.IncrementCount(pledger, "pledgesabandoned");

            string message = database.GetProfile(pledger).displayName + " has abandoned their pledge to "
                + PledgeText.PromiseWithDetail(pledge, pledgeeName)
                + ". The act of turning one's back on this promise has been permanently recorded on their dossier. Future pledges will carry with them an indication of this trend of oathbreaking...";
            return PledgeReply.Private(message + ChateauSystemTitles.CheckAndGrantTitles(pledger));
        }

        // ---- !releasepledge ----

        public static PledgeReply Release(IChateauDatabase database, BotCommandController controller, string pledgee, string[] rawTerms)
        {
            string pledger = controller.GetUserNameFromCommandTerms(rawTerms);
            Profile pledgeeProfile = database.GetProfile(pledgee);
            Profile pledgerProfile = database.GetProfile(pledger);
            if (pledgeeProfile == null) return PledgeReply.Private(ChateauInteractionHandler.notRegisteredText());
            if (pledgerProfile == null) return PledgeReply.Private(ChateauInteractionHandler.notFoundText(pledger));

            string typed = ReadType(database, controller, rawTerms);
            if (string.IsNullOrEmpty(typed))
            {
                return PledgeReply.Private("Please specify which pledged interaction you want to release them from. Usage: !releasepledge " + TypeUsage);
            }

            Pledge pledge = PledgeSupport.ActivePledges(database, pledger, pledgee, typed).FirstOrDefault();
            if (pledge == null)
            {
                return PledgeReply.Private(PledgeSupport.GetProcessor(typed) == null
                    ? ChateauInteractionHandler.interactionTypeNotFoundText(typed)
                    : PledgeText.NothingToRelease(typed, pledgerProfile.displayName));
            }

            PledgeSupport.Close(database, pledge, PledgeSupport.Released);
            return PledgeReply.Channel(PledgeText.Released(pledge, pledgerProfile.displayName, pledgeeProfile.displayName));
        }

        // ---- Shared ----

        /// <summary>
        /// The interaction being named, wherever it sits among the other details. Milk and golden are
        /// substances as well as interactions, and pet is a bond as well, so when two words could be the
        /// interaction it is the one that takes the other as its detail: "milk feed" and "feed milk" both
        /// name a feeding. When no word is an interaction this is the first one, for the reply to quote.
        /// </summary>
        private static string ReadType(IChateauDatabase database, BotCommandController controller, string[] rawTerms)
        {
            List<string> candidates = UntaggedIndexes(rawTerms)
                .Select(i => rawTerms[i].Trim().ToLowerInvariant())
                .Where(t => PledgeSupport.GetProcessor(t) != null)
                .Distinct().ToList();
            if (candidates.Count == 0) return controller.GetInteractionTypeFromCommandTerms(rawTerms);
            if (candidates.Count == 1) return candidates[0];

            return candidates.FirstOrDefault(c =>
            {
                string category = CategoryFor(controller, c);
                if (string.IsNullOrEmpty(category)) return false;
                var details = new HashSet<string>(
                    database.GetIdentifiersByCategory(category).Where(i => i != null && i.type != null).Select(i => i.type),
                    StringComparer.OrdinalIgnoreCase);
                return candidates.All(other => other == c || details.Contains(other));
            }) ?? candidates[0];
        }

        /// <summary>The oldest active pledge the resident is naming, or the reason there isn't one.</summary>
        private static string FindOwnPledge(
            IChateauDatabase database, BotCommandController controller, string pledger, string[] rawTerms, string missingTypeText,
            out Pledge pledge, out string typed, out string pledgeeName)
        {
            pledge = null;
            pledgeeName = null;
            typed = ReadType(database, controller, rawTerms);
            string pledgee = controller.GetUserNameFromCommandTerms(rawTerms);

            if (database.GetProfile(pledger) == null) return ChateauInteractionHandler.notRegisteredText();
            Profile pledgeeProfile = database.GetProfile(pledgee);
            if (pledgeeProfile == null) return ChateauInteractionHandler.notFoundText(pledgee);
            if (string.IsNullOrEmpty(typed)) return missingTypeText;

            pledgeeName = pledgeeProfile.displayName;
            pledge = PledgeSupport.ActivePledges(database, pledger, pledgee, typed).FirstOrDefault();
            return pledge == null
                ? ChateauInteractionHandler.noMatchingPledgeText(PledgeSupport.GetProcessor(typed), typed, pledgeeName)
                : null;
        }

        /// <summary>
        /// The identifier category the interaction's own command reads its specifics from, or null
        /// when it takes none from a list.
        /// </summary>
        public static string CategoryFor(BotCommandController controller, string pledgeType)
        {
            return controller.FindCommandByName(PledgeSupport.CanonicalType(pledgeType))?.IdentifierCategory;
        }

        private static bool IsNumber(string term)
        {
            int ignored;
            return int.TryParse(term, out ignored);
        }

        /// <summary>Everything typed besides the name and the interaction type.</summary>
        private static List<string> DetailTerms(string[] rawTerms, string typed)
        {
            int typeIndex = TypeIndex(rawTerms, typed);
            return UntaggedIndexes(rawTerms)
                .Where(i => i != typeIndex)
                .Select(i => rawTerms[i].Trim())
                .ToList();
        }

        private static int TypeIndex(string[] rawTerms, string typed)
        {
            return UntaggedIndexes(rawTerms).First(i => string.Equals(rawTerms[i], typed, StringComparison.OrdinalIgnoreCase));
        }

        private static IEnumerable<int> UntaggedIndexes(string[] rawTerms)
        {
            bool inTag = false;
            for (int i = 0; i < rawTerms.Length; i++)
            {
                string term = rawTerms[i];
                if (string.IsNullOrWhiteSpace(term)) continue;
                if (term.StartsWith("[user]") || term.StartsWith("[eicon]")) inTag = true;
                if (!inTag) yield return i;
                if (term.EndsWith("[/user]") || term.EndsWith("[/eicon]")) inTag = false;
            }
        }

        /// <summary>
        /// What the Chateau says about how well the pledger keeps their word. The bands fall
        /// through in order, so read them top to bottom.
        /// </summary>
        private static string ReputationRemark(Profile pledgerProfile)
        {
            int activePledges = (pledgerProfile.counts.ContainsKey("pledgesactive")) ? pledgerProfile.counts["pledgesactive"] : 1;
            int abandonedPledges = (pledgerProfile.counts.ContainsKey("pledgesabandoned")) ? pledgerProfile.counts["pledgesabandoned"] : 0;
            int fulfilledPledges = (pledgerProfile.counts.ContainsKey("pledgesfulfilled")) ? pledgerProfile.counts["pledgesfulfilled"] : 0;
            float abandonmentToFulfilledRatio = (fulfilledPledges == 0) ? abandonedPledges : (float)abandonedPledges / fulfilledPledges;
            float activeToFulfilledRatio = (fulfilledPledges == 0) ? activePledges : (float)activePledges / fulfilledPledges;
            string message = string.Empty;

            // history of abandoning pledges
            if (abandonmentToFulfilledRatio >= 1.0f)
            {
                message += $" Be warned that {pledgerProfile.displayName} has abandoned at least as many pledges as they have fulfilled... they don't value their word, it would seem. Maybe you can help restore their honor by holding them to their word this time, if you're willing to help them redeem themselves.";
            }
            else if (abandonmentToFulfilledRatio >= 0.5f)
            {
                message += $" Word to the wise, {pledgerProfile.displayName} has abandoned at least half as many pledges as they have fulfilled... there are worse offenders, to be sure, but their word is far from ironclad. You might have to remind them about their commitment.";
            }
            else if (abandonmentToFulfilledRatio >= 0.25f)
            {
                message += $" Hmmm... {pledgerProfile.displayName} has abandoned about a fourth as many pledges as they have fulfilled... at least they were honest and told our clerks they wouldn't be able to follow through. They clearly take their word seriously. Do you?";
            }
            else if (abandonmentToFulfilledRatio > 0.0f)
            {
                message += $" {pledgerProfile.displayName} has a history of abandoning pledges, but they can usually be trusted to follow through, so their word holds some weight.";
            }
            // abandonment ratio is 0 if we reach this point
            // large ratio of active pledges, but no abandoned pledges
            else if (activePledges >= 5 && fulfilledPledges == 0)
            {
                message += $" According to our records, {pledgerProfile.displayName} has made a large number of pledges, but hasn't fulfilled a single one to date... maybe they're too chicken to formally abandon them?";
            }
            else if (activeToFulfilledRatio >= 3.0f)
            {
                message += $" According to our records, {pledgerProfile.displayName} doesn't have a great follow through rate... They've yet to break a promise though, so maybe they're just over committed?";
            }
            else if (activeToFulfilledRatio >= 1.0f && activePledges > 2)
            {
                message += $" According to our records, {pledgerProfile.displayName} still has quite a few pledges to honor. They always follow through eventually, but you might have to wait in line...";
            }
            else if (activeToFulfilledRatio >= 0.5f && activePledges > 2)
            {
                message += $" According to our records, {pledgerProfile.displayName} has a pretty full plate. Don't overextend yourself!";
            }
            //no notable quantity of active pledges if we reach this point
            else if (fulfilledPledges > 0)
            {
                message += $" {pledgerProfile.displayName} always follows through on their word, so look forward to it!";
            }
            return message;
        }
    }
}
