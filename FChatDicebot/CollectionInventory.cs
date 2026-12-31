using FChatDicebot.Database;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// The parts of collection handling that are genuinely the same for every
    /// <see cref="Collectible"/> type: pulling one type out of the mixed list, looking an item
    /// up by its number, and rendering a run of serials.
    ///
    /// <para>
    /// Everything that reads a <i>type's own</i> fields stays with that type —
    /// <see cref="BottleInventory"/> keeps the substance/donor filtering and grouping, because
    /// <c>substance</c> and <c>corruptionTag</c> don't exist on the base and a "general" helper
    /// that reached for them would only be pretending. The boundary is: if it compiles against
    /// <see cref="Collectible"/>, it belongs here.
    /// </para>
    ///
    /// <para>
    /// <b>Serials are shared across types.</b> <see cref="FindBySerial"/> answers "what is item
    /// #42", which may be a bottle, a pair of panties, or nothing. Callers that want a specific
    /// type ask for it (see <see cref="BottleInventory.FindBySerial"/>), and get null when #42
    /// turns out to be something else — which is the right answer for <c>!drink #42</c>.
    /// </para>
    /// </summary>
    public static class CollectionInventory
    {
        /// <summary>
        /// Every collectible of one type this resident holds, in stored order. Returns an empty
        /// list for a null profile or collection so callers can enumerate without null checks.
        /// </summary>
        public static List<T> OfType<T>(Profile profile) where T : Collectible
        {
            if (profile?.collectibles == null) return new List<T>();
            return profile.collectibles.OfType<T>().ToList();
        }

        /// <summary>
        /// True when the resident holds none of this type. Deliberately per-type: once there is
        /// more than one kind of collectible, "holds no bottles" and "holds nothing at all" are
        /// different questions, and <c>!collection</c> wants the first one.
        /// </summary>
        public static bool HasNone<T>(Profile profile) where T : Collectible
        {
            if (profile?.collectibles == null) return true;
            return !profile.collectibles.Any(c => c is T);
        }

        /// <summary>
        /// The item carrying this serial, whatever type it is, or null if the resident doesn't
        /// hold it. Serial 0 never matches — it is the "predates the backfill" sentinel, not a
        /// referenceable number.
        /// </summary>
        public static Collectible FindBySerial(Profile profile, int serial)
        {
            if (profile?.collectibles == null || serial <= 0) return null;
            return profile.collectibles.FirstOrDefault(c => c != null && c.serial == serial);
        }

        /// <summary>True when the resident holds nothing of any type.</summary>
        public static bool IsEmpty(Profile profile)
        {
            return profile?.collectibles == null || profile.collectibles.Count == 0;
        }

        /// <summary>
        /// Whether an item came from this subject. A null or empty filter means "any", which is
        /// what lets every caller pass its optional filter straight through.
        /// </summary>
        public static bool MatchesSubject(Collectible item, string subjectFilter)
        {
            if (item == null) return false;
            if (string.IsNullOrEmpty(subjectFilter)) return true;
            return string.Equals(item.subjectName, subjectFilter, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Tells one source from another: the subject, and for the Chateau's own items the job too.
        /// </summary>
        public static string SourceKey(Collectible item)
        {
            return (item.subjectName ?? "") + (string.IsNullOrEmpty(item.job) ? "" : "|" + item.job);
        }

        /// <summary>
        /// Where an item came from, for display: "Bob", or "a Chateau Adventurer" for one a duty
        /// handed out.
        /// </summary>
        public static string SourceText(IChateauDatabase database, Collectible item, bool article = true)
        {
            return string.IsNullOrEmpty(item.job)
                ? SubjectText(database, item.subjectName)
                : (article ? "a " : "") + "Chateau " + Utils.JobToText(item.job);
        }

        /// <summary>
        /// One display row's worth of items: everything sharing a source, with their serials in
        /// the order they arrived. The counterpart of <see cref="BottleInventory.BottleGroup"/>
        /// for types that have nothing to group on but whose they are.
        /// </summary>
        public class SubjectGroup
        {
            public string SubjectName;
            public Collectible First;
            public List<int> Serials = new List<int>();
            public int Count => Serials.Count;
        }

        /// <summary>
        /// Collapse an already-ordered list into one group per source, preserving the order the
        /// items arrived in (so a newest-first input yields newest-first groups).
        /// </summary>
        public static List<SubjectGroup> GroupBySubject(IEnumerable<Collectible> items)
        {
            var groups = new List<SubjectGroup>();
            var index = new Dictionary<string, SubjectGroup>(StringComparer.Ordinal);
            if (items == null) return groups;

            foreach (var item in items)
            {
                if (item == null) continue;
                string key = SourceKey(item);
                if (!index.TryGetValue(key, out var group))
                {
                    group = new SubjectGroup { SubjectName = item.subjectName, First = item };
                    index[key] = group;
                    groups.Add(group);
                }
                group.Serials.Add(item.serial);
            }
            return groups;
        }

        /// <summary>
        /// Resolve a stored <see cref="Collectible.subjectName"/> for display.
        ///
        /// <para>
        /// <c>subjectName</c> is a frozen userName and does not follow renames, so it must never
        /// reach a resident unresolved. Falls back to the stored name only if that person has
        /// vanished from the roster entirely. This is the one display helper that is genuinely
        /// shared by every type, which is why it lives here rather than on the bottle view that
        /// used to own it.
        /// </para>
        /// </summary>
        public static string SubjectText(IChateauDatabase database, string subjectName)
        {
            if (string.IsNullOrEmpty(subjectName)) return "an unknown donor";
            string displayName = database?.GetDisplayName(subjectName);
            return string.IsNullOrEmpty(displayName) ? subjectName : displayName;
        }

        /// <summary>
        /// <see cref="SubjectText"/> followed by the subject's own eicon for the interaction that
        /// produced this kind of item — their <c>!seteicon milk</c> for a bottle, their
        /// <c>!seteicon panties</c> for a pair. Falls back to the bare name when they haven't set
        /// one, so nothing gains a stray space.
        ///
        /// <para>
        /// The icon is read off the <b>subject's</b> profile, never the holder's: a collectible's
        /// icon belongs to whoever it came from (see
        /// <see cref="InteractionProcessors.InteractionEiconOwner.Counterpart"/>), which is why a
        /// listing can't resolve it from the profile it is already rendering. Pass the type's own
        /// key — <c>MilkBottle.EiconVerb</c>, <c>ClothingKind.Verb</c>.
        /// </para>
        ///
        /// <para>
        /// <paramref name="eiconCache"/> is per-render and may be null for a single-subject
        /// caller. A section passes one so a collection naming the same donor across several rows
        /// costs one profile read rather than one per row.
        /// </para>
        /// </summary>
        public static string SubjectTextWithEicon(IChateauDatabase database, string subjectName,
            string eiconVerbKey, Dictionary<string, string> eiconCache)
        {
            string subject = SubjectText(database, subjectName);
            string eicon = SubjectEicon(database, subjectName, eiconVerbKey, eiconCache);
            return string.IsNullOrEmpty(eicon) ? subject : subject + " " + eicon;
        }

        /// <summary>
        /// Just the icon, for rows that decorate a name already wrapped in its own formatting —
        /// the panties rows put the subject in a <c>ReadoutText.Label</c>, and an eicon has no
        /// business inside the underline. Empty when unset. See <see cref="SubjectTextWithEicon"/>.
        /// </summary>
        public static string SubjectEicon(IChateauDatabase database, string subjectName,
            string eiconVerbKey, Dictionary<string, string> eiconCache)
        {
            if (database == null || string.IsNullOrEmpty(subjectName) || string.IsNullOrEmpty(eiconVerbKey))
            {
                return string.Empty;
            }

            string cached;
            if (eiconCache != null && eiconCache.TryGetValue(subjectName, out cached)) return cached;

            string eicon = InteractionProcessors.InteractionEiconSupport.GetInteractionEicon(
                database.GetProfile(subjectName), eiconVerbKey);
            if (eiconCache != null) eiconCache[subjectName] = eicon;
            return eicon;
        }

        /// <summary>A per-render cache for <see cref="SubjectEicon"/>, keyed on subject userName.</summary>
        public static Dictionary<string, string> NewEiconCache()
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Render a run of serials as "#12, #40, #41", capped at
        /// <paramref name="cap"/> with an "and N more" tail so one prolific donor can't push the
        /// rest of the collection out of the message. Serial 0 (pre-backfill) renders as "#?"
        /// rather than a misleading "#0".
        /// </summary>
        public static string FormatSerials(IEnumerable<int> serials, int cap)
        {
            if (serials == null) return string.Empty;
            var all = serials.ToList();
            if (all.Count == 0) return string.Empty;

            var shown = all.Take(cap).Select(s => s > 0 ? "#" + s : "#?");
            string text = string.Join(", ", shown);
            int remaining = all.Count - cap;
            if (remaining > 0)
            {
                text += ", and " + remaining + " more";
            }
            return text;
        }
    }
}
