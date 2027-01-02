using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>
    /// Every composite discovery <c>!discover</c> can route to, keyed by subject word and by
    /// alias. Deliberately an explicit list rather than reflection, matching
    /// <see cref="InteractionProcessors.InteractionProcessorRegistry"/>: adding a discovery is
    /// a class plus one line here, and the set stays readable in one place.
    ///
    /// A subject that isn't registered is not an error. <see cref="ChateauDiscover"/> falls
    /// through to the generic identifier-category roll, which is how all 58 categories in the
    /// Identifiers collection are discoverable without a class each.
    /// </summary>
    public static class DiscoveryRegistry
    {
        private static readonly Dictionary<string, IDiscovery> _discoveries =
            new Dictionary<string, IDiscovery>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<IDiscovery> _ordered = new List<IDiscovery>();
        private static bool _initialized;

        public static void Initialize()
        {
            if (_initialized) return;

            Register(new NpcDiscovery());
            Register(new EncounterDiscovery());
            Register(new SceneDiscovery());
            Register(new OffspringDiscovery());
            Register(ItemDiscovery.Toy);
            Register(ItemDiscovery.Restraint);
            Register(new DareDiscovery());
            Register(new TeaseDiscovery());

            _initialized = true;
        }

        private static void Register(IDiscovery discovery)
        {
            if (discovery == null || string.IsNullOrEmpty(discovery.Key)) return;

            _discoveries[discovery.Key] = discovery;
            _ordered.Add(discovery);

            if (discovery.Aliases == null) return;
            foreach (string alias in discovery.Aliases)
            {
                // A key always wins over an alias, the same rule ChatBotCommand aliases follow,
                // so an alias can never shadow another discovery's own subject word.
                if (string.IsNullOrEmpty(alias) || _discoveries.ContainsKey(alias)) continue;
                _discoveries[alias] = discovery;
            }
        }

        /// <summary>The discovery answering to this subject, or null if none does.</summary>
        public static IDiscovery Resolve(string subject)
        {
            Initialize();
            if (string.IsNullOrEmpty(subject)) return null;
            IDiscovery found;
            return _discoveries.TryGetValue(subject, out found) ? found : null;
        }

        /// <summary>Registration order, for the no-argument listing.</summary>
        public static List<IDiscovery> All()
        {
            Initialize();
            return _ordered.ToList();
        }
    }
}
