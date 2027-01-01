using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot.BotCommands.Support
{
    /// <summary>Chooses the duty a resident is offered, for both <c>!work</c> and <c>!volunteer</c>.</summary>
    public static class DutyPicker
    {
        /// <param name="job">The job being done, which the duty is offered under.</param>
        /// <param name="forJob">Every duty written for that job.</param>
        /// <param name="generic">The <c>default</c> duties, read only when the job has none to offer.</param>
        public static Duty Pick(string job, List<Duty> forJob, Func<List<Duty>> generic, Profile profile, Random rng, DateTime now)
        {
            Duty duty = Roll(forJob, profile, rng, now) ?? Roll(generic(), profile, rng, now);
            if (duty == null) throw new InvalidOperationException("No duty to offer for job '" + job + "', and no default one either.");
            duty.job = job;
            return duty;
        }

        /// <summary>
        /// Rare duties get their chance first, one after another. If none comes up, any of the others
        /// is as likely as the next. Null when there are no others.
        /// </summary>
        private static Duty Roll(List<Duty> duties, Profile profile, Random rng, DateTime now)
        {
            List<Duty> open = duties.Where(d => CanBeOffered(d, profile, now)).ToList();
            Duty rare = open.Where(IsRare).FirstOrDefault(d => rng.Next(d.oneIn) == 0);
            if (rare != null) return rare;

            List<Duty> common = open.Where(d => !IsRare(d)).ToList();
            return common.Count == 0 ? null : common[rng.Next(common.Count)];
        }

        private static bool IsRare(Duty duty) => duty.oneIn > 1;

        /// <summary>A duty that pays a statuette waits for a resident who has none to give.</summary>
        private static bool CanBeOffered(Duty duty, Profile profile, DateTime now)
        {
            return !StatuetteCarry.IsPaidBy(duty) || !StatuetteCarry.IsCarrying(profile, now);
        }
    }
}
