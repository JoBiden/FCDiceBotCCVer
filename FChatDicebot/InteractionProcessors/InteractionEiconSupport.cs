using FChatDicebot.Model;
using System;
using System.Collections.Generic;

namespace FChatDicebot.InteractionProcessors
{
    /// <summary>
    /// Single source of truth for the per-interaction custom eicon feature (<c>!seteicon</c>).
    /// Residents pin one of their own eicons to an interaction — the way Chateau Contract has
    /// its own little easter-egg icons — and it surfaces on that interaction's completion
    /// message.
    ///
    /// Eicons are stored on <see cref="Profile.characteristics"/>, keyed by the interaction
    /// <b>verb</b> that gets stamped on <see cref="Interaction.type"/> at completion time. That
    /// keeps the storage key and the completion-time lookup in agreement, and lets most
    /// shared-processor pairs (corrupt/purify, lap/sit) carry distinct icons even though one
    /// processor backs both verbs. The exceptions are the directional pairs —
    /// <c>climax</c>/<c>climaxfor</c>, <c>drinkfrom</c>/<c>letdrink</c> and each
    /// <see cref="ClothingKind"/>'s, such as <c>panties</c>/<c>givepanties</c>: each is one act typed from opposite ends, so both
    /// verbs deliberately share a single stored slot (see <see cref="StorageKey"/>) — a
    /// resident sets the icon once and it renders whichever direction they use.
    ///
    /// The <c>mark</c> eicon predates this system: it lives in <c>characteristics["mark"]</c>,
    /// is surfaced in the dossier and by <c>MarkProcessor</c>'s own reveal, and is therefore
    /// excluded from the generic completion suffix (see <see cref="IsSelfRendered"/>) so it is
    /// never double-appended. <c>!seteicon mark</c> and the legacy <c>!setmark</c> both write
    /// that same slot.
    ///
    /// <c>!seteicon</c> also accepts <b>bodypart</b> identifiers (<c>!seteicon ass …</c>): those
    /// live in a separate <see cref="BodypartKeyPrefix"/> namespace on the same characteristics
    /// dictionary and are appended by interactions that involve that part (see
    /// <c>InteractionProcessorBase.BodypartEiconRule</c>). Whether a token *is* a bodypart is a
    /// database question, so that validation stays in the command layer — this class holds no
    /// DB dependency and remains a pure, unit-testable store.
    /// </summary>
    public static class InteractionEiconSupport
    {
        /// <summary>Longest eicon token we accept, mirroring the legacy <c>!setmark</c> guard.</summary>
        public const int MaxEiconLength = 47;

        /// <summary>
        /// Characteristics-key namespace for personal bodypart eicons (<c>!seteicon ass …</c>).
        /// Cannot collide with the <c>"eicon_" + verb</c> interaction keys because no interaction
        /// verb starts with <c>part_</c>.
        /// </summary>
        public const string BodypartKeyPrefix = "eicon_part_";

        /// <summary>The verb whose eicon is stored/rendered specially (see class summary).</summary>
        public const string MarkVerbKey = "mark";

        /// <summary>
        /// The two directional climax verbs. They fold onto <see cref="ClimaxVerbKey"/> for
        /// storage so <c>!seteicon climax</c> and <c>!seteicon climaxfor</c> share one icon.
        /// </summary>
        public const string ClimaxVerbKey = "climax";
        public const string ClimaxforVerbKey = "climaxfor";

        /// <summary>
        /// The two directional source-drink verbs. Same arrangement as climax: they fold onto
        /// <see cref="DrinkFromVerbKey"/> for storage so <c>!seteicon drinkfrom</c> and
        /// <c>!seteicon letdrink</c> share one icon.
        /// </summary>
        public const string DrinkFromVerbKey = "drinkfrom";
        public const string LetDrinkVerbKey = "letdrink";

        // Interaction command *name* -> the verb key(s) its eicon reads/writes, and the gate
        // for which commands !seteicon accepts at all. Aliases are deliberately absent: the
        // command layer folds !hug onto !cuddle through the Aliases array before it gets here
        // (see ChateauSeteicon.TryResolveTypedToken), so adding an alias needs no entry below.
        //
        // Names mostly map to the identically named verb; the exceptions are the directional
        // pairs, which fold onto one slot, and !pay, which is one command over two processors.
        // Every value here is a verb that appears on Interaction.type at completion time, so
        // this map and the completion suffix stay in lockstep (the folded direction's
        // completion read folds back the same way via StorageKey normalization).
        private static readonly Dictionary<string, string[]> TokenToVerbKeys =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            // Casual
            { "boobhat", new[] { "boobhat" } },
            { "bully", new[] { "bully" } },
            { "cuddle", new[] { "cuddle" } },
            { "handhold", new[] { "handhold" } },
            { "kiss", new[] { "kiss" } },
            { "lap", new[] { "lap" } },
            { "sit", new[] { "sit" } },
            { "lick", new[] { "lick" } },
            { "pet", new[] { "pet" } },
            { "spank", new[] { "spank" } },
            // Involved
            { "climax", new[] { "climax" } },
            { "climaxfor", new[] { "climax" } },
            // The two source-drink verbs are the same act typed from opposite directions, so
            // like climax/climaxfor they fold onto one stored slot: set it once, and it renders
            // whichever direction you use.
            { "drinkfrom", new[] { "drinkfrom" } },
            { "letdrink", new[] { "drinkfrom" } },
            { "dressup", new[] { "dressup" } },
            { "feed", new[] { "feed" } },
            { "golden", new[] { "golden" } },
            { "milk", new[] { "milk" } },
            // Asking for and offering an article of clothing are one act, typed from either end.
            { "panties", new[] { "panties" } },
            { "givepanties", new[] { "panties" } },
            { "bra", new[] { "bra" } },
            { "givebra", new[] { "bra" } },
            { "socks", new[] { "socks" } },
            { "givesocks", new[] { "socks" } },
            { "shoes", new[] { "shoes" } },
            { "giveshoes", new[] { "shoes" } },
            { "hat", new[] { "hat" } },
            { "givehat", new[] { "hat" } },
            { "portrait", new[] { "portrait" } },
            { "giveportrait", new[] { "portrait" } },
            { "autograph", new[] { "autograph" } },
            { "giveautograph", new[] { "autograph" } },
            { "shedding", new[] { "shedding" } },
            { "giveshedding", new[] { "shedding" } },
            { "tissue", new[] { "tissue" } },
            { "givetissue", new[] { "tissue" } },
            { "statuette", new[] { "statuette" } },
            { "givestatuette", new[] { "statuette" } },
            { "pay", new[] { "paymentGive", "paymentReceive" } },
            // Commitment
            { "birth", new[] { "birth" } },
            { "bond", new[] { "bond" } },
            { "breed", new[] { "breed" } },
            { "consume", new[] { "consume" } },
            { "corrupt", new[] { "corrupt" } },
            { "purify", new[] { "purify" } },
            { "employ", new[] { "employ" } },
            { "entitle", new[] { "entitle" } },
            { "mark", new[] { "mark" } },
            { "objectify", new[] { "objectify" } },
            { "petrify", new[] { "petrify" } },
            { "plant", new[] { "plant" } },
            { "train", new[] { "train" } },
            // Consequence
            { "break", new[] { "break" } },
            { "curse", new[] { "curse" } },
            { "dose", new[] { "dose" } },
            { "infest", new[] { "infest" } },
            { "monsterize", new[] { "monsterize" } },
            { "odorize", new[] { "odorize" } },
            { "rename", new[] { "rename" } },
        };

        /// <summary>
        /// The tokens to list back in display order, one per stored slot: the map's keys minus
        /// the folded half of each directional pair, so climaxfor/letdrink/givepanties don't
        /// each print a duplicate row for an icon their partner verb already showed.
        /// </summary>
        public static readonly string[] CanonicalTokensInOrder = new[]
        {
            "boobhat", "bully", "cuddle", "handhold", "kiss", "lap", "sit", "lick", "pet", "spank",
            "climax", "dressup", "drinkfrom", "feed", "golden", "milk",
            "panties", "bra", "socks", "shoes", "hat", "portrait", "autograph", "shedding", "tissue",
            "statuette", "pay",
            "birth", "bond", "breed", "consume", "corrupt", "purify", "employ", "entitle",
            "mark", "objectify", "petrify", "plant", "train",
            "break", "curse", "dose", "infest", "monsterize", "odorize", "rename",
        };

        /// <summary>
        /// Resolve an interaction command <b>name</b> to the verb key(s) its eicon is stored
        /// under. Returns false for anything outside the supported interaction set (system /
        /// recovery / dice commands) — and for aliases, which the command layer folds onto
        /// their command's name before calling this (see
        /// <c>ChateauSeteicon.TryResolveTypedToken</c>, the entry point residents' input takes).
        /// </summary>
        public static bool TryResolveTokenToVerbKeys(string token, out string[] verbKeys)
        {
            if (!string.IsNullOrEmpty(token) && TokenToVerbKeys.TryGetValue(token.Trim(), out var keys))
            {
                verbKeys = keys;
                return true;
            }
            verbKeys = null;
            return false;
        }

        /// <summary>
        /// True when this verb renders its own eicon and so must be skipped by the generic
        /// completion suffix. Only <c>mark</c> qualifies (its reveal is woven into
        /// <c>MarkProcessor</c>'s completion sentence and shown in the dossier).
        /// </summary>
        public static bool IsSelfRendered(string verbKey)
        {
            return string.Equals(verbKey, MarkVerbKey, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Get a resident's stored eicon for the given verb, or empty string if unset.</summary>
        public static string GetInteractionEicon(Profile profile, string verbKey)
        {
            if (profile?.characteristics == null || string.IsNullOrEmpty(verbKey)) return string.Empty;
            return profile.characteristics.TryGetValue(StorageKey(verbKey), out var eicon) ? eicon : string.Empty;
        }

        /// <summary>Store a resident's eicon for the given verb (does not persist — caller saves).</summary>
        public static void SetInteractionEicon(Profile profile, string verbKey, string eicon)
        {
            if (profile == null || string.IsNullOrEmpty(verbKey)) return;
            if (profile.characteristics == null) profile.characteristics = new Dictionary<string, string>();
            profile.characteristics[StorageKey(verbKey)] = eicon;
        }

        /// <summary>Remove a resident's eicon for the given verb (does not persist — caller saves).</summary>
        public static void ClearInteractionEicon(Profile profile, string verbKey)
        {
            if (profile?.characteristics == null || string.IsNullOrEmpty(verbKey)) return;
            profile.characteristics.Remove(StorageKey(verbKey));
        }

        /// <summary>
        /// Get a resident's stored eicon for one of their bodyparts, or empty string if unset.
        /// One slot per part: the same ass eicon shows whether they're spanked, marked, or
        /// hosed down — there is no per-interaction-per-part matrix.
        /// </summary>
        public static string GetBodypartEicon(Profile profile, string bodypart)
        {
            if (profile?.characteristics == null || string.IsNullOrEmpty(bodypart)) return string.Empty;
            return profile.characteristics.TryGetValue(BodypartStorageKey(bodypart), out var eicon) ? eicon : string.Empty;
        }

        /// <summary>Store a resident's eicon for a bodypart (does not persist — caller saves).</summary>
        public static void SetBodypartEicon(Profile profile, string bodypart, string eicon)
        {
            if (profile == null || string.IsNullOrEmpty(bodypart)) return;
            if (profile.characteristics == null) profile.characteristics = new Dictionary<string, string>();
            profile.characteristics[BodypartStorageKey(bodypart)] = eicon;
        }

        /// <summary>Remove a resident's eicon for a bodypart (does not persist — caller saves).</summary>
        public static void ClearBodypartEicon(Profile profile, string bodypart)
        {
            if (profile?.characteristics == null || string.IsNullOrEmpty(bodypart)) return;
            profile.characteristics.Remove(BodypartStorageKey(bodypart));
        }

        /// <summary>
        /// Every bodypart the resident has an eicon set for, as (bodypart, eicon) pairs in
        /// alphabetical part order. Reads the characteristics keys by prefix, so listing what
        /// someone has set never needs a DB scan of the bodypart category.
        /// </summary>
        public static List<KeyValuePair<string, string>> GetAllBodypartEicons(Profile profile)
        {
            var result = new List<KeyValuePair<string, string>>();
            if (profile?.characteristics == null) return result;

            foreach (var entry in profile.characteristics)
            {
                if (entry.Key == null || !entry.Key.StartsWith(BodypartKeyPrefix, StringComparison.Ordinal)) continue;
                if (string.IsNullOrEmpty(entry.Value)) continue;
                result.Add(new KeyValuePair<string, string>(entry.Key.Substring(BodypartKeyPrefix.Length), entry.Value));
            }
            result.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.Ordinal));
            return result;
        }

        // Bodypart identifier types are stored lowercase in the Identifiers collection, so the
        // key is normalized the same way whether the part arrives typed by a resident or read
        // off an interaction's identifier.
        private static string BodypartStorageKey(string bodypart)
        {
            return BodypartKeyPrefix + bodypart.Trim().ToLowerInvariant();
        }

        // Mark keeps its historical characteristics["mark"] slot so the dossier + existing marks
        // keep working unchanged; every other verb namespaces under "eicon_". climaxfor folds to
        // climax first so both directions resolve to the same slot on every set/read/clear —
        // this normalization is the single seam that keeps the two verbs sharing one icon,
        // whether the verb arrives typed by the user or read raw off Interaction.type.
        private static string StorageKey(string verbKey)
        {
            string normalized = NormalizeVerbKey(verbKey);
            return string.Equals(normalized, MarkVerbKey, StringComparison.OrdinalIgnoreCase)
                ? MarkVerbKey
                : "eicon_" + normalized;
        }

        private static string NormalizeVerbKey(string verbKey)
        {
            // Every directional pair folds onto one stored slot. This has to happen here as well
            // as in TokenToVerbKeys: the completion suffix looks the eicon up by the verb on
            // Interaction.type — the raw typed verb — so without the fold a !letdrink would
            // read eicon_letdrink, a slot !seteicon never writes to.
            if (string.Equals(verbKey, ClimaxforVerbKey, StringComparison.OrdinalIgnoreCase))
            {
                return ClimaxVerbKey;
            }
            if (string.Equals(verbKey, LetDrinkVerbKey, StringComparison.OrdinalIgnoreCase))
            {
                return DrinkFromVerbKey;
            }
            if (string.Equals(verbKey, Involved.PortraitProcessor.GiveVerb, StringComparison.OrdinalIgnoreCase))
            {
                return Involved.PortraitProcessor.Verb;
            }
            if (string.Equals(verbKey, Involved.AutographProcessor.GiveVerb, StringComparison.OrdinalIgnoreCase))
            {
                return Involved.AutographProcessor.Verb;
            }
            if (string.Equals(verbKey, Involved.SheddingProcessor.GiveVerb, StringComparison.OrdinalIgnoreCase))
            {
                return Involved.SheddingProcessor.Verb;
            }
            if (string.Equals(verbKey, Involved.TissueProcessor.GiveVerb, StringComparison.OrdinalIgnoreCase))
            {
                return Involved.TissueProcessor.Verb;
            }
            return ClothingKind.ByVerb(verbKey)?.Verb ?? verbKey;
        }
    }
}
