using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// The F-List gender of everyone online, as F-Chat announces it: <c>LIS</c> after connecting,
    /// <c>NLN</c> when someone logs in and <c>FLN</c> when they leave. Kept in memory only, and
    /// never saved. Commands run off the receive thread, hence the lock.
    /// </summary>
    public class CharacterGenders
    {
        private readonly object _lock = new object();
        private readonly Dictionary<string, string> _genders = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The gender as F-List spells it, or null for anyone we haven't seen online.</summary>
        public string Of(string character)
        {
            lock (_lock)
            {
                string gender;
                return !string.IsNullOrEmpty(character) && _genders.TryGetValue(character, out gender) ? gender : null;
            }
        }

        /// <summary>Takes in one LIS, NLN or FLN message, and ignores any other.</summary>
        public void Read(string messageType, string json)
        {
            JObject message = JObject.Parse(json);
            lock (_lock)
            {
                switch (messageType)
                {
                    // Sent in batches: [["Name", "Gender", "status", "status message"], ...]
                    case "LIS":
                        foreach (JToken character in message["characters"] ?? new JArray())
                            Record((string)character[0], (string)character[1]);
                        break;
                    case "NLN":
                        Record((string)message["identity"], (string)message["gender"]);
                        break;
                    case "FLN":
                        string gone = (string)message["character"];
                        if (!string.IsNullOrEmpty(gone)) _genders.Remove(gone);
                        break;
                }
            }
        }

        private void Record(string character, string gender)
        {
            if (!string.IsNullOrEmpty(character) && !string.IsNullOrEmpty(gender)) _genders[character] = gender;
        }
    }
}
