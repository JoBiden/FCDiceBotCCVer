using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// Who has spoken in each channel lately. Kept in memory only, so it starts empty after a restart.
    /// Commands run off the receive thread, hence the lock.
    /// </summary>
    public class RecentSpeakers
    {
        public static readonly TimeSpan Window = TimeSpan.FromMinutes(30);

        private readonly object _lock = new object();
        private readonly Dictionary<string, Dictionary<string, DateTime>> _byChannel =
            new Dictionary<string, Dictionary<string, DateTime>>(StringComparer.OrdinalIgnoreCase);

        public void Record(string channel, string character, DateTime utcNow)
        {
            if (string.IsNullOrEmpty(channel) || string.IsNullOrEmpty(character)) return;
            lock (_lock)
            {
                Dictionary<string, DateTime> speakers;
                if (!_byChannel.TryGetValue(channel, out speakers))
                    _byChannel[channel] = speakers = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

                foreach (string gone in speakers.Where(s => utcNow - s.Value > Window).Select(s => s.Key).ToList())
                    speakers.Remove(gone);
                speakers[character] = utcNow;
            }
        }

        /// <summary>Everyone who spoke in this channel within <see cref="Window"/>.</summary>
        public List<string> In(string channel, DateTime utcNow)
        {
            lock (_lock)
            {
                Dictionary<string, DateTime> speakers;
                if (string.IsNullOrEmpty(channel) || !_byChannel.TryGetValue(channel, out speakers)) return new List<string>();
                return speakers.Where(s => utcNow - s.Value <= Window).Select(s => s.Key).ToList();
            }
        }
    }
}
