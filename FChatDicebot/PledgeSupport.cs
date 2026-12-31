using FChatDicebot.Database;
using FChatDicebot.InteractionProcessors;
using FChatDicebot.InteractionProcessors.Commitment;
using FChatDicebot.InteractionProcessors.Involved;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// The facts about one interaction that decide whether it keeps a pledge: what was done, by
    /// whom, to whom, and with what specifics.
    /// </summary>
    public class PledgeAct
    {
        public string Type { get; private set; }
        public string Initiator { get; private set; }
        public string Recipient { get; private set; }

        /// <summary>The specifics on the interaction's identifier, without anything packed beside them.</summary>
        public string Detail { get; private set; }

        /// <summary>Size of a currency payment, always positive. Zero for everything else.</summary>
        public int Amount { get; private set; }

        public PledgeAct(string type, string initiator, string recipient, string identifier, int amount = 0)
        {
            Type = type ?? string.Empty;
            Initiator = initiator;
            Recipient = recipient;
            // A keepsake's identifier opens with the typed verb, and its specifics come last.
            Detail = PledgeSupport.GetProcessor(Type) is KeepsakeProcessor
                ? KeepsakeProcessor.ParseLineFromIdentifier(identifier)
                : IdentifierPayload.ExtractHead(identifier);
            Amount = Math.Abs(amount);
        }

        public static PledgeAct FromInteraction(Interaction interaction)
        {
            int amount = 0;
            if (PledgeSupport.IsPaymentInteraction(interaction.type)
                && interaction.extraParameters != null
                && interaction.extraParameters.Count > 0
                && interaction.extraParameters[0].IsNumeric)
            {
                amount = interaction.extraParameters[0].ToInt32();
            }
            return new PledgeAct(interaction.type, interaction.initiator, interaction.recipient, interaction.identifier, amount);
        }

        public bool IsSelfTargeted => string.Equals(Initiator, Recipient, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Pledge lookup, matching and settlement. A pledge is settled by the act it promised, however
    /// that act was started, so nothing here depends on <c>!fulfill</c> having been typed.
    /// </summary>
    public static class PledgeSupport
    {
        public const string Active = "active";
        public const string Fulfilled = "fulfilled";
        public const string Released = "released";
        public const string Abandoned = "abandoned";

        /// <summary>
        /// How a payment pledge is stored. Payments run as two separately registered interactions,
        /// giving and billing, and neither is called "pay".
        /// </summary>
        public const string PayType = "pay";
        private const string PaymentGive = "paymentgive";
        private const string PaymentReceive = "paymentreceive";

        // ---- Types ----

        /// <summary>Lowercased pledge type, with the giving side of a payment folded into "pay".</summary>
        public static string CanonicalType(string type)
        {
            string lower = (type ?? string.Empty).ToLowerInvariant();
            return lower == PaymentGive ? PayType : lower;
        }

        public static bool IsPayment(string pledgeType)
        {
            return CanonicalType(pledgeType) == PayType;
        }

        public static bool IsPaymentInteraction(string interactionType)
        {
            string lower = (interactionType ?? string.Empty).ToLowerInvariant();
            return lower == PaymentGive || lower == PaymentReceive;
        }

        /// <summary>The processor behind a pledge type, or null when there is no such interaction.</summary>
        public static IInteractionProcessor GetProcessor(string pledgeType)
        {
            if (string.IsNullOrEmpty(pledgeType)) return null;
            return InteractionProcessorRegistry.GetProcessor(IsPayment(pledgeType) ? PaymentGive : pledgeType);
        }

        // ---- Lookup ----

        /// <summary>Active pledges of one kind from one resident to another, oldest first.</summary>
        public static List<Pledge> ActivePledges(IChateauDatabase database, string pledger, string pledgee, string pledgeType)
        {
            string canonical = CanonicalType(pledgeType);
            return ActivePledgesBetween(database, pledger, pledgee)
                .Where(p => CanonicalType(p.interactionType) == canonical)
                .ToList();
        }

        private static IEnumerable<Pledge> ActivePledgesBetween(IChateauDatabase database, string pledger, string pledgee)
        {
            return database.GetPledgesByPledger(pledger)
                .Where(p => p.IsActive && string.Equals(p.pledgee, pledgee, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.pledgeTime);
        }

        // ---- Matching ----

        /// <summary>The oldest pledge by <paramref name="pledger"/> that this act keeps, or null.</summary>
        public static Pledge FindMatch(IChateauDatabase database, string pledger, PledgeAct act)
        {
            if (act.IsSelfTargeted || string.IsNullOrEmpty(pledger)) return null;
            string other = string.Equals(pledger, act.Initiator, StringComparison.OrdinalIgnoreCase)
                ? act.Recipient
                : act.Initiator;
            return ActivePledgesBetween(database, pledger, other).FirstOrDefault(p => Keeps(act, p));
        }

        /// <summary>
        /// Whether the act is the one promised: the same thing happening to the same people. Who
        /// typed the command doesn't matter, only who ended up on which side of it.
        /// </summary>
        public static bool Keeps(PledgeAct act, Pledge pledge)
        {
            return SameRoles(act, pledge) && SameDetail(act, pledge);
        }

        private static bool SameRoles(PledgeAct act, Pledge pledge)
        {
            bool pledgerStarted = Same(act.Initiator, pledge.pledger) && Same(act.Recipient, pledge.pledgee);
            bool pledgeeStarted = Same(act.Initiator, pledge.pledgee) && Same(act.Recipient, pledge.pledger);
            if (!pledgerStarted && !pledgeeStarted) return false;

            if (IsPayment(pledge.interactionType))
            {
                return pledgerStarted ? Same(act.Type, PaymentGive) : Same(act.Type, PaymentReceive);
            }

            if (Same(act.Type, pledge.interactionType))
            {
                return pledgerStarted || (Same(act.Type, "bond") && IsSymmetricBond(act.Detail));
            }

            // Two verbs on one processor that swap who does what: the act counts when both
            // people land on the side the pledge put them on.
            var pledged = GetProcessor(pledge.interactionType) as InteractionProcessorBase;
            if (pledged == null || !pledged.Roles.IsInvertible) return false;
            if (!ReferenceEquals(pledged, InteractionProcessorRegistry.GetProcessor(act.Type))) return false;
            return Same(
                pledged.Roles.ResolveActor(act.Type, act.Initiator, act.Recipient),
                pledged.Roles.ResolveActor(pledge.interactionType, pledge.pledger, pledge.pledgee));
        }

        private static bool SameDetail(PledgeAct act, Pledge pledge)
        {
            return string.IsNullOrEmpty(pledge.identifier) || Same(act.Detail, pledge.identifier);
        }

        private static bool IsSymmetricBond(string bond)
        {
            return !string.IsNullOrEmpty(bond) && Utils.BondToText(bond, true) == Utils.BondToText(bond, false);
        }

        private static bool Same(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        // ---- Settlement ----

        /// <summary>
        /// Settle what a completed interaction keeps, at most one pledge for each person in it.
        /// Returns the text to add to the completion message, or empty when nothing was promised.
        /// </summary>
        public static string SettleFor(IChateauDatabase database, Interaction interaction, DateTime utcNow)
        {
            var act = PledgeAct.FromInteraction(interaction);
            if (act.IsSelfTargeted) return string.Empty;

            var lines = new List<string>();
            foreach (string pledger in new[] { act.Initiator, act.Recipient })
            {
                Pledge pledge = FindMatch(database, pledger, act);
                if (pledge != null) lines.Add(Settle(database, pledge, act, utcNow));
            }
            return lines.Count == 0 ? string.Empty : "\n\n" + string.Join("\n", lines);
        }

        private static string Settle(IChateauDatabase database, Pledge pledge, PledgeAct act, DateTime utcNow)
        {
            string pledgerName = NameOf(database, pledge.pledger);

            if (pledge.amount.HasValue)
            {
                // Clamped, so paying more than was promised can't push the total past it.
                pledge.amountPaid += Math.Min(act.Amount, pledge.AmountOwed);
                if (pledge.AmountOwed > 0)
                {
                    database.UpdatePledge(pledge);
                    return PledgeText.PartlyPaid(pledgerName, NameOf(database, pledge.pledgee), pledge.AmountOwed, pledge.identifier);
                }
            }

            pledge.fulfilledTime = utcNow;
            // Compared by Chateau day rather than by hours, so a promise made late in the evening
            // can be kept the next morning.
            pledge.pledgeHonored = utcNow.Date > pledge.pledgeTime.Date;
            Close(database, pledge, Fulfilled);

            if (!pledge.pledgeHonored) return PledgeText.SameDayFulfillment;

            database.IncrementCount(pledge.pledger, "pledgesfulfilled");
            return PledgeText.Fulfilled(pledgerName, pledge.pledgeTime, utcNow);
        }

        /// <summary>End a pledge and bring its maker's outstanding count back in line.</summary>
        public static void Close(IChateauDatabase database, Pledge pledge, string status)
        {
            pledge.status = status;
            database.UpdatePledge(pledge);
            SyncOutstandingCount(database, pledge.pledger);
        }

        /// <summary>
        /// Set <c>pledgesactive</c> to the number of active pledges on record. Recounting instead of
        /// nudging also repairs counts that drifted before fulfillment lowered them.
        /// </summary>
        public static void SyncOutstandingCount(IChateauDatabase database, string pledger)
        {
            Profile profile = database.GetProfile(pledger);
            if (profile == null) return;

            int recorded = 0;
            if (profile.counts != null) profile.counts.TryGetValue("pledgesactive", out recorded);
            int actual = database.GetPledgesByPledger(pledger).Count(p => p.IsActive);
            if (actual != recorded) database.ChangeCount(pledger, "pledgesactive", actual - recorded);
        }

        /// <summary>
        /// The note a consent prompt carries when saying yes would go toward a pledge, whichever
        /// command started it. Empty otherwise.
        /// </summary>
        public static string ConsentNote(IChateauDatabase database, Profile initiator, Profile recipient, string type, string identifier)
        {
            if (database == null || initiator == null || recipient == null) return string.Empty;

            string detail = IsPaymentInteraction(type) ? PaymentPromptCurrency(identifier) : identifier;
            var act = new PledgeAct(type, initiator.userName, recipient.userName, detail);
            Pledge oldest = new[] { FindMatch(database, act.Initiator, act), FindMatch(database, act.Recipient, act) }
                .Where(p => p != null)
                .OrderBy(p => p.pledgeTime)
                .FirstOrDefault();
            return oldest == null ? string.Empty : PledgeText.ConsentNote(oldest.pledgeTime, DateTime.UtcNow);
        }

        /// <summary>
        /// Payment prompts are handed "100 gold" or a described parcel instead of a bare identifier.
        /// A parcel has no currency, so only a fully open pledge matches it.
        /// </summary>
        private static string PaymentPromptCurrency(string described)
        {
            if (string.IsNullOrEmpty(described) || CollectiblePayment.DescribesCollectibles(described)) return null;
            return described.Split(' ').Last();
        }

        private static string NameOf(IChateauDatabase database, string userName)
        {
            string displayName = database.GetDisplayName(userName);
            return string.IsNullOrEmpty(displayName) ? userName : displayName;
        }
    }
}
