using FChatDicebot.InteractionProcessors;
using FChatDicebot.Model;
using System;

namespace FChatDicebot
{
    /// <summary>
    /// Every resident-facing sentence the pledge system owns. The promise itself ("feed Bob") comes from
    /// the interaction's processor via <see cref="IInteractionProcessor.GetPromisePhrase"/>, and
    /// specifics always trail it in parentheses so one shape reads properly for every interaction.
    /// </summary>
    public static class PledgeText
    {
        /// <summary>"feed Bob", or "relieve yourself on Bob" when speaking to the pledger.</summary>
        public static string Promise(string pledgeType, string pledgeeName, bool toPledger = false)
        {
            var processor = PledgeSupport.GetProcessor(pledgeType);
            return processor == null
                ? pledgeType + " " + pledgeeName
                : processor.GetPromisePhrase(pledgeType, pledgeeName, toPledger);
        }

        /// <summary>"feed Bob (cake)", or just "feed Bob" for an open pledge.</summary>
        public static string PromiseWithDetail(Pledge pledge, string pledgeeName, bool toPledger = false)
        {
            string detail = Detail(pledge);
            return Promise(pledge.interactionType, pledgeeName, toPledger)
                + (string.IsNullOrEmpty(detail) ? string.Empty : " (" + detail + ")");
        }

        /// <summary>
        /// The specifics as residents read them, or empty for an open pledge. A payment shows what
        /// is still owed. Bonds and locations keep the word that was typed: their display text
        /// is written from one party's side, or as a sentence template.
        /// </summary>
        public static string Detail(Pledge pledge)
        {
            if (string.IsNullOrEmpty(pledge.identifier)) return string.Empty;

            if (PledgeSupport.IsPayment(pledge.interactionType))
            {
                return pledge.amount.HasValue
                    ? pledge.AmountOwed + " " + pledge.identifier
                    : pledge.identifier;
            }

            switch (PledgeSupport.CanonicalType(pledge.interactionType))
            {
                case "feed":
                case "milk":
                case "drinkfrom":
                case "letdrink":
                case "tissue":
                case "givetissue":
                    return Utils.SubstanceToText(pledge.identifier);
                case "mark":
                case "consume":
                case "golden":
                case "break":
                    return Utils.BodypartToText(pledge.identifier);
                case "dressup":
                    return Utils.AttireToText(pledge.identifier);
                case "employ":
                    return Utils.JobToText(pledge.identifier);
                case "objectify":
                    return Utils.ObjectToText(pledge.identifier);
                case "infest":
                    return ParasiteText.ParasiteName(pledge.identifier);
                case "dose":
                    return ViceText.ViceName(null, pledge.identifier, null);
                default:
                    return pledge.identifier;
            }
        }

        // ---- Making a pledge ----

        public const string SelfPledge =
            "A pledge is a promise to someone else! Pick another resident to give your word to.";

        public const string CasualPledge =
            "Casual interactions aren't significant enough to pledge. Only involved, commitment, and consequence interactions can be pledged.";

        public const string DetailNotPledgeable =
            "That detail can't be pledged ahead of time. Leave it off, and decide when you fulfill the pledge.";

        public const string AmountWithoutCurrency =
            "Name a currency to go with that amount, or leave both off and decide when you fulfill the pledge.";

        public const string AmountNotPositive =
            "A pledge to pay has to be for more than nothing! Pick an amount above zero, or leave it off and decide when you fulfill the pledge.";

        public static string DetailNotFound(string category)
        {
            return "We couldn't find that detail for your pledge. Use \"!category " + category
                + "\" to see what will work, or leave it off and decide when you fulfill the pledge.";
        }

        public static string Overlap(Pledge existing, string pledgeeName)
        {
            return "You already have an outstanding pledge to " + PromiseWithDetail(existing, pledgeeName, toPledger: true)
                + ". Settle that one first, and you'll be free to promise another!";
        }

        public static string Made(Pledge pledge, string pledgerName, string pledgeeName)
        {
            return pledgerName + " has pledged to " + PromiseWithDetail(pledge, pledgeeName) + " when the time is right.";
        }

        // ---- Ending a pledge ----

        public const string SameDayFulfillment =
            "This fulfills your pledge, technically, but no honor is recognized for same day fulfillment.";

        public static string Fulfilled(string pledgerName, DateTime pledgeTime, DateTime utcNow)
        {
            return "This has fulfilled the pledge " + pledgerName + " made "
                + Utils.TimeDifferenceText(pledgeTime, utcNow) + " ago!";
        }

        public static string PartlyPaid(string pledgerName, string pledgeeName, int owed, string currency)
        {
            return pledgerName + " only needs to pay " + pledgeeName + " " + owed + " more " + currency
                + " to fulfill their pledge!";
        }

        public static string ConsentNote(DateTime pledgeTime, DateTime utcNow)
        {
            return "\n\n[sub]This is fulfilling a pledge made "
                + Utils.TimeDifferenceText(pledgeTime, utcNow) + " ago.[/sub]";
        }

        public static string WrongDetail(Pledge pledge, string pledgeeName)
        {
            return "Your pledge to " + Promise(pledge.interactionType, pledgeeName, toPledger: true)
                + " was for " + Detail(pledge) + ", so that's what it will take to fulfill it!";
        }

        public static string Released(Pledge pledge, string pledgerName, string pledgeeName)
        {
            return pledgeeName + " has released " + pledgerName + " from their pledge to "
                + PromiseWithDetail(pledge, pledgeeName) + ". No hard feelings, and no mark against their honor!";
        }

        public static string NothingToRelease(string pledgeType, string pledgerName)
        {
            return pledgerName + " doesn't have an active pledge to " + Promise(pledgeType, "you")
                + ". Use !pledges to see what you've been promised.";
        }

        // ---- Reminders ----

        /// <summary>
        /// The first two lines suit any interaction. The last two only make sense when the
        /// interaction itself could have jogged the pledger's memory.
        /// </summary>
        public static string[] Reminders(Pledge pledge, string pledgerName, string pledgeeName, bool relevant)
        {
            string promise = PromiseWithDetail(pledge, pledgeeName);
            string remembers = pledgerName + " remembers they made a pledge to " + promise + ".";
            string stillHas = pledgerName + " still has that pledge to " + promise + ".";
            if (!relevant) return new[] { remembers, stillHas };

            return new[]
            {
                remembers,
                stillHas,
                pledgerName + " did not forget they also pledged to " + promise + ".",
                "That reminds " + pledgerName + ", they still have a pledge to " + promise + ".",
            };
        }
    }
}
