using FChatDicebot.InteractionProcessors;
using FChatDicebot.Model;
using FChatDicebot.Preferences;
using MongoDB.Bson;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot.BotCommands.Support
{
    /// <summary>
    /// The one way a command asks another resident for consent. Applies what that resident told
    /// <c>!preferences</c>, and otherwise saves the pending request and posts its prompt.
    /// </summary>
    public static class ConsentRequests
    {
        /// <summary>What one request is going to do, once the other resident's answers are applied.</summary>
        internal class Verdict
        {
            /// <summary>One of <see cref="PreferenceAnswer"/>'s values.</summary>
            public string Answer;
            public string DisplayName;
        }

        public static void Post(BotMain bot, PendingCommand pending, string prompt, string channel)
        {
            Verdict verdict = Judge(pending, bot.RecentSpeakers.In(channel, DateTime.UtcNow));
            if (verdict.Answer == PreferenceAnswer.No)
            {
                bot.SendMessageInChannel(Refusal(verdict.DisplayName), channel);
                return;
            }

            Save(pending);
            if (verdict.Answer == PreferenceAnswer.Yes)
            {
                string result = ChateauConsent.ProcessOneToOneSeat(bot, pending);
                if (!string.IsNullOrEmpty(result))
                    bot.SendMessageInChannel(ChateauConsent.SpoilerIfLong(result) + StandingYes(new[] { verdict.DisplayName }), channel);
                return;
            }

            if (verdict.Answer == PreferenceAnswer.Warn) Warn(bot, pending, verdict);
            bot.SendMessageInChannel(prompt, channel);
        }

        /// <summary>
        /// Drops everyone whose answer is no, and says so, so that a group is only asked of the rest.
        /// </summary>
        public static List<Profile> WithoutRefusals(BotMain bot, List<Profile> recipients, string channel, Func<Profile, Interaction> interactionFor)
        {
            List<Profile> refusing = recipients.Where(r => Answer(r, interactionFor(r)) == PreferenceAnswer.No).ToList();
            if (refusing.Count > 0)
                bot.SendMessageInChannel(string.Join("\n", refusing.Select(r => Refusal(r.displayName))), channel);
            return recipients.Except(refusing).ToList();
        }

        /// <summary>Posts one shared request. Anyone with a standing yes has already taken their seat.</summary>
        public static void PostGroup(BotMain bot, List<PendingCommand> seats, string announcement, string channel)
        {
            List<string> speakers = bot.RecentSpeakers.In(channel, DateTime.UtcNow);
            var verdicts = seats.Select(seat => new { seat, verdict = Judge(seat, speakers) }).ToList();

            seats.ForEach(Save);
            foreach (var warned in verdicts.Where(v => v.verdict.Answer == PreferenceAnswer.Warn))
                Warn(bot, warned.seat, warned.verdict);

            var taken = verdicts.Where(v => v.verdict.Answer == PreferenceAnswer.Yes).ToList();
            foreach (var standing in taken)
                GroupInteractionResolver.MarkSeatConsented(MonDB.GetDatabase(), standing.seat);

            string message = taken.Count < seats.Count ? announcement
                : GroupResolutionSupport.ResolveAndFormat(bot, MonDB.GetDatabase(), seats[0].groupId);
            if (string.IsNullOrEmpty(message)) return;
            bot.SendMessageInChannel(message + StandingYes(taken.Select(t => t.verdict.DisplayName)), channel);
        }

        /// <summary>
        /// The answer this request meets. A yes counts only from someone who spoke here lately, and only
        /// while the interaction could go ahead; otherwise they're asked as usual.
        /// </summary>
        internal static Verdict Judge(PendingCommand pending, IEnumerable<string> recentSpeakers)
        {
            Profile recipient = MonDB.getProfile(pending.awaitingConsentFrom);
            Interaction interaction = pending.pendingInteraction;
            string answer = Answer(recipient, interaction);
            if (answer == PreferenceAnswer.Yes)
            {
                IInteractionProcessor processor = InteractionProcessorRegistry.GetProcessor(interaction.type);
                bool around = recentSpeakers.Contains(pending.awaitingConsentFrom, StringComparer.OrdinalIgnoreCase);
                if (!around || processor == null
                    || !processor.ValidateInteraction(interaction.initiator, interaction.recipient, interaction.identifier).IsValid)
                    answer = PreferenceAnswer.Ask;
            }
            return new Verdict { Answer = answer, DisplayName = recipient?.displayName ?? pending.awaitingConsentFrom };
        }

        private static string Answer(Profile recipient, Interaction interaction)
        {
            // Preferences are about other residents. What someone does to themselves is asked as usual.
            if (recipient == null || string.Equals(interaction.initiator, interaction.recipient, StringComparison.OrdinalIgnoreCase))
                return PreferenceAnswer.Ask;
            return PreferenceRules.Decide(recipient.preferences, ConsentAsk.From(interaction));
        }

        private static void Save(PendingCommand pending)
        {
            // The database gives the stored copy an id but not this one, and a standing yes acts on this one.
            if (pending.Id == ObjectId.Empty) pending.Id = ObjectId.GenerateNewId();
            MonDB.addPendingCommand(pending);
        }

        private static void Warn(BotMain bot, PendingCommand pending, Verdict verdict)
        {
            bot.SendPrivateMessage(PreferenceText.WarnInitiator(verdict.DisplayName), pending.pendingInteraction.initiator);
        }

        private static string Refusal(string displayName)
        {
            return ChateauNo.RefuseAnnouncement.Replace("{recipient}", displayName);
        }

        private static string StandingYes(IEnumerable<string> displayNames)
        {
            string notes = string.Join(" ", displayNames.Select(PreferenceText.StandingYes));
            return notes == "" ? "" : "\n" + ReadoutText.Small(notes);
        }
    }
}
