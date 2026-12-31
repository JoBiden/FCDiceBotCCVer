using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot.BotCommands.Support
{
    /// <summary>
    /// Rolls and grants the one reward a finished duty pays, for both <c>!work</c> and
    /// <c>!volunteer</c>. Changes the profile in memory only; the command saves it.
    /// </summary>
    public static class DutyRewardSupport
    {
        /// <summary>What a duty paid out.</summary>
        public class Payout
        {
            /// <summary>The line to show, or "" when the choice has no reward.</summary>
            public string Message = "";

            /// <summary>
            /// The currency rolled, null for a collectible. Set even when a poverty curse took it,
            /// because an employer's cut doesn't depend on the worker's curse.
            /// </summary>
            public string Currency;
            public int Amount;
        }

        public static Payout Grant(Profile profile, DutyResult result, Random rng, Func<int> claimSerial)
        {
            var payout = new Payout();
            Reward reward = Roll(profile, result?.rewardList?.Values, rng);
            if (reward == null) return payout;

            bool hasPovertyCurse = CurseInstance.LoadAll(profile)
                .Any(c => string.Equals(c.Curse, "poverty", StringComparison.OrdinalIgnoreCase));

            if (!string.IsNullOrEmpty(reward.collectible))
            {
                ChateauCollectible kind = ChateauCollectible.ByKey(reward.collectible);
                payout.Message = hasPovertyCurse
                    ? LostToPoverty(kind.Noun)
                    : "You received [b]" + kind.Noun + "[/b] for your collection, automagically labeled [b]#"
                        + kind.AddTo(profile, claimSerial()).serial + "[/b] for the record books!\n";
                return payout;
            }

            payout.Currency = reward.currency;
            payout.Amount = rng.Next(reward.min, reward.max + 1);
            string what = payout.Amount + " " + reward.currency;
            if (hasPovertyCurse)
            {
                payout.Message = LostToPoverty(what);
                return payout;
            }

            payout.Message = "You received [b]" + what + "[/b]!\n";
            profile.currencies.TryGetValue(reward.currency, out int held);
            profile.currencies[reward.currency] = held + payout.Amount;
            return payout;
        }

        /// <summary>
        /// Picks one reward by weight. Collectibles this resident can't be given are left out, so
        /// the remaining rewards share the roll. Null when nothing is left to pay.
        /// </summary>
        public static Reward Roll(Profile profile, IEnumerable<Reward> rewards, Random rng)
        {
            List<Reward> open = (rewards ?? Enumerable.Empty<Reward>())
                .Where(r => r != null && r.weight > 0 && CanPay(profile, r))
                .ToList();

            int pick = rng.Next(0, open.Sum(r => r.weight));
            foreach (Reward reward in open)
            {
                pick -= reward.weight;
                if (pick < 0) return reward;
            }
            return null;
        }

        private static bool CanPay(Profile profile, Reward reward)
        {
            if (string.IsNullOrEmpty(reward.collectible)) return !string.IsNullOrEmpty(reward.currency);
            ChateauCollectible kind = ChateauCollectible.ByKey(reward.collectible);
            return kind != null && kind.CanGoTo(profile);
        }

        private static string LostToPoverty(string what)
        {
            return "You would have received [b]" + what
                + "[/b], but your poverty curse makes it vanish in a poof of smoke before you can claim it.\n";
        }
    }
}
