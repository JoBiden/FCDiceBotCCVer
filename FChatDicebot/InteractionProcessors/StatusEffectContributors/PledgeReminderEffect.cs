using FChatDicebot.Database;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot.InteractionProcessors.StatusEffectContributors
{
    /// <summary>
    /// Now and then, reminds whoever made a pledge that it's still outstanding. Each party rolls
    /// once per interaction, for the pledge likeliest to come to mind. Pure flavor: nothing about
    /// the pledge changes. A post-interaction effect rather than a status contributor because
    /// the chance depends on who the other party is.
    /// </summary>
    public class PledgeReminderEffect : IPostInteractionEffect
    {
        /// <summary>Chance when the interaction has nothing to do with the pledge.</summary>
        public const double BaseChance = 0.05;

        /// <summary>Chance when it's the same kind of interaction, or with the promised person.</summary>
        public const double RelevantChance = 0.20;

        private readonly Random _rng;

        public PledgeReminderEffect() : this(new Random()) { }

        /// <summary>Test seam: caller supplies a deterministic Random.</summary>
        public PledgeReminderEffect(Random rng)
        {
            _rng = rng ?? new Random();
        }

        public List<string> OnInteractionCompleted(
            Profile initiator, Profile recipient, string interactionType, string investmentLevel,
            string parentIdentifier, IChateauDatabase database)
        {
            var fragments = new List<string>();
            if (initiator == null || recipient == null || database == null) return fragments;

            var act = new PledgeAct(interactionType, initiator.userName, recipient.userName, parentIdentifier);
            if (act.IsSelfTargeted) return fragments;

            AddReminder(fragments, initiator, recipient, act, database);
            AddReminder(fragments, recipient, initiator, act, database);
            return fragments;
        }

        private void AddReminder(List<string> fragments, Profile pledger, Profile other, PledgeAct act, IChateauDatabase database)
        {
            // This act is about to settle its own pledge, so don't nag about that one.
            Pledge settling = PledgeSupport.FindMatch(database, pledger.userName, act);
            DateTime today = DateTime.UtcNow.Date;
            var candidates = database.GetPledgesByPledger(pledger.userName)
                .Where(p => p.IsActive && p.pledgeTime.Date < today && (settling == null || p.Id != settling.Id))
                .ToList();
            if (candidates.Count == 0) return;

            var relevant = candidates.Where(p => IsRelevant(p, other, act)).ToList();
            bool isRelevant = relevant.Count > 0;
            if (_rng.NextDouble() >= (isRelevant ? RelevantChance : BaseChance)) return;

            Pledge pledge = Pick(isRelevant ? relevant : candidates);
            string pledgeeName = database.GetDisplayName(pledge.pledgee);
            fragments.Add(Pick(PledgeText.Reminders(
                pledge,
                string.IsNullOrEmpty(pledger.displayName) ? pledger.userName : pledger.displayName,
                string.IsNullOrEmpty(pledgeeName) ? pledge.pledgee : pledgeeName,
                isRelevant)));
        }

        private static bool IsRelevant(Pledge pledge, Profile other, PledgeAct act)
        {
            if (string.Equals(pledge.pledgee, other.userName, StringComparison.OrdinalIgnoreCase)) return true;
            // Giving and billing are both payments as far as jogging a memory goes.
            return PledgeSupport.IsPaymentInteraction(act.Type)
                ? PledgeSupport.IsPayment(pledge.interactionType)
                : PledgeSupport.CanonicalType(pledge.interactionType) == PledgeSupport.CanonicalType(act.Type);
        }

        private T Pick<T>(IList<T> options)
        {
            return options[_rng.Next(options.Count)];
        }
    }
}
