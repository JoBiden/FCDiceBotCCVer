using FChatDicebot.Model;
using System;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// The one statuette of themself a resident can carry and give away. Nothing is stored while they
    /// carry it. Giving it starts a timer that ends at the new year, so everyone starts with one, no
    /// one can carry two, and the yearly refill needs no job to run.
    /// </summary>
    public static class StatuetteCarry
    {
        /// <summary>Timer on the giver, running while they have none to give.</summary>
        public const string TimerKey = "statuette_given";

        /// <summary>
        /// How a duty or event reward names another statuette to carry. It isn't a
        /// <see cref="ChateauCollectible"/>, because nothing joins the resident's collection.
        /// </summary>
        public const string RewardKey = "statuette";

        public static bool IsCarrying(Profile profile, DateTime now)
        {
            return profile?.timers == null
                || !profile.timers.TryGetValue(TimerKey, out CoolDown given)
                || now >= given.timerEnd;
        }

        /// <summary>The timer that starts when a resident gives theirs away.</summary>
        public static CoolDown Given(DateTime now)
        {
            return new CoolDown
            {
                timerStart = now,
                timerEnd = new DateTime(now.Year + 1, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            };
        }

        /// <summary>Hands the resident another one, in memory. The caller saves the profile.</summary>
        public static void Refill(Profile profile)
        {
            profile.timers?.Remove(TimerKey);
        }

        public static bool IsReward(string collectibleKey)
        {
            return string.Equals((collectibleKey ?? "").Trim(), RewardKey, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Whether any choice of this duty pays a statuette.</summary>
        public static bool IsPaidBy(Duty duty)
        {
            return (duty?.dutyResults?.Values ?? Enumerable.Empty<DutyResult>())
                .Any(r => r?.rewardList != null && r.rewardList.Values.Any(w => w != null && IsReward(w.collectible)));
        }

        /// <summary>The line that ends a resident's own <c>!collection</c>.</summary>
        public static string CollectionLine(Profile profile, DateTime now)
        {
            return IsCarrying(profile, now)
                ? "You're still carrying the statuette of yourself. Know someone who should have it? Use !givestatuette."
                : "You've heard that if you !work or !volunteer as an artist, you might get another statuette of yourself, and there's always the New Year to look forward to!";
        }
    }
}
