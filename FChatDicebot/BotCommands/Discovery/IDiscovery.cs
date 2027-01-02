using System;
using System.Collections.Generic;
using FChatDicebot.Database;
using FChatDicebot.Model;

namespace FChatDicebot.BotCommands.Discovery
{
    /// <summary>
    /// One thing <c>!discover</c> can turn up. A discovery composes existing Chateau data into
    /// a single line of flavor: it invents nothing and persists nothing, which is the whole
    /// conceit of the command — the Chateau already contains all of this, and the resident is
    /// only the first to notice.
    ///
    /// Implementations are registered in <see cref="DiscoveryRegistry"/>. A subject that names
    /// no registered discovery falls through to the generic identifier-category roll in
    /// <see cref="ChateauDiscover"/>, so the 58 categories already in the Identifiers
    /// collection are all discoverable without a class each.
    /// </summary>
    public interface IDiscovery
    {
        /// <summary>The subject word residents type: <c>!discover npc</c>.</summary>
        string Key { get; }

        /// <summary>Other subjects routing here. May be empty, never null.</summary>
        string[] Aliases { get; }

        /// <summary>The subject's name in the bare <c>!discover</c> listing.</summary>
        string Label { get; }

        /// <summary>What it is composed from, for the same listing: "monster, job, attire".</summary>
        string MadeFrom { get; }

        /// <summary>
        /// Compose the discovery, or return a plain explanation of why it couldn't be made
        /// (an empty category, a filter matching nothing). Never returns null or empty.
        /// </summary>
        string Discover(DiscoveryContext context);
    }

    /// <summary>
    /// Everything a discovery is allowed to read. Identifiers load once per command and are
    /// then filtered in memory rather than re-queried per category — a composite discovery
    /// draws from three categories, and the whole collection is a few hundred documents.
    ///
    /// Constructing one from a plain identifier list (rather than a database) is what lets
    /// every template be unit-tested without Mongo.
    /// </summary>
    public class DiscoveryContext
    {
        private List<Identifier> _identifiers;
        private List<BirthRecord> _birthRecords;

        private readonly IChateauDatabase _database;

        public DiscoveryContext(IChateauDatabase database, Random rng, string filter = null)
        {
            _database = database;
            Rng = rng ?? new Random();
            Filter = filter;
        }

        public DiscoveryContext(List<Identifier> identifiers, Random rng, string filter = null)
        {
            _identifiers = identifiers ?? new List<Identifier>();
            Rng = rng ?? new Random();
            Filter = filter;
        }

        public Random Rng { get; private set; }

        /// <summary>
        /// Optional narrowing words, already lowercased. They name either an identifier to use
        /// outright (<c>!discover npc harpy</c>) or a subcategory to roll within
        /// (<c>!discover npc aquatic</c>). Null when the resident gave none.
        /// </summary>
        public string Filter { get; set; }

        public List<Identifier> Identifiers
        {
            get { return _identifiers ?? (_identifiers = _database.GetAllIdentifiers() ?? new List<Identifier>()); }
        }

        public List<BirthRecord> BirthRecords
        {
            get { return _birthRecords ?? (_birthRecords = (_database != null ? _database.GetAllBirthRecords() : null) ?? new List<BirthRecord>()); }
            set { _birthRecords = value; }
        }

        /// <summary>The login name of whoever is asking, or null.</summary>
        public string Asker { get; set; }

        /// <summary>Login names of everyone who spoke lately where this was asked. Empty in a direct message.</summary>
        public List<string> RecentSpeakers { get; set; } = new List<string>();

        /// <summary>Login name to F-List gender, null for someone who isn't online.</summary>
        public Func<string, string> GenderOf { get; set; } = name => null;

        /// <summary>Login name to profile, null for someone unregistered. Set explicitly in tests.</summary>
        public Func<string, Profile> GetProfile
        {
            get { return _getProfile ?? (name => _database == null || string.IsNullOrEmpty(name) ? null : _database.GetProfile(name)); }
            set { _getProfile = value; }
        }
        private Func<string, Profile> _getProfile;

        /// <summary>The Chateau's own characters. Set explicitly in tests.</summary>
        public List<Profile> Npcs
        {
            get { return _npcs ?? (_npcs = (_database != null ? _database.GetNpcs() : null) ?? new List<Profile>()); }
            set { _npcs = value; }
        }
        private List<Profile> _npcs;

        /// <summary>Every registered resident's names. Set explicitly in tests.</summary>
        public List<ProfileName> KnownNames
        {
            get { return _knownNames ?? (_knownNames = (_database != null ? _database.GetProfileNames() : null) ?? new List<ProfileName>()); }
            set { _knownNames = value; }
        }
        private List<ProfileName> _knownNames;

        /// <summary>
        /// Login name to display name, falling back to the login name. Set explicitly in tests;
        /// backed by the database otherwise.
        /// </summary>
        public Func<string, string> ResolveDisplayName
        {
            get
            {
                return _resolveDisplayName ?? (_resolveDisplayName = userName =>
                {
                    if (string.IsNullOrEmpty(userName)) return userName;
                    if (_database == null) return userName;
                    string display = _database.GetDisplayName(userName);
                    return string.IsNullOrEmpty(display) ? userName : display;
                });
            }
            set { _resolveDisplayName = value; }
        }
        private Func<string, string> _resolveDisplayName;
    }
}
