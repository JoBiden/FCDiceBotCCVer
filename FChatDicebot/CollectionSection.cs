using FChatDicebot.Database;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot
{
    /// <summary>
    /// What <c>!collection</c> was asked to narrow to. Every field is optional and null means
    /// "any", so an unfiltered call is an instance with nothing set.
    /// </summary>
    public class CollectionFilter
    {
        /// <summary>
        /// A <see cref="CollectionSection.FilterToken"/> the resident typed ("bottles",
        /// "panties"), or null for every type.
        /// </summary>
        public string TypeToken;

        /// <summary>
        /// Substance identifier. Only bottles and used tissues carry one, so setting this narrows
        /// the readout to them by consequence rather than by rule — a section with no substance to
        /// match on reports nothing.
        /// </summary>
        public string Substance;

        /// <summary>Whose items to show — a userName, matched against <c>subjectName</c>.</summary>
        public string Subject;

        /// <summary>
        /// True when the resident narrowed the view at all. Drives the difference between "you
        /// own nothing" and "nothing matched that", which are different problems with different
        /// remedies.
        /// </summary>
        public bool IsNarrowed =>
            !string.IsNullOrEmpty(TypeToken)
            || !string.IsNullOrEmpty(Substance)
            || !string.IsNullOrEmpty(Subject);
    }

    /// <summary>What one section has to say about a resident's holdings.</summary>
    public class CollectionSectionResult
    {
        /// <summary>
        /// This section's contribution to the opening summary line, one atomic phrase per cell
        /// ("[b]3[/b] bottles", "[b]1[/b] empty"). Kept as separate cells rather than one joined
        /// string so the readout can punctuate the whole list once — a section that pre-joined
        /// its own with "and" would leave a sentence carrying two of them.
        /// </summary>
        public List<string> Holdings = new List<string>();

        /// <summary>Rows printed under the section header, already formatted.</summary>
        public List<string> Rows = new List<string>();

        public bool Any => Rows.Count > 0;
    }

    /// <summary>
    /// How one kind of <see cref="Collectible"/> renders inside <c>!collection</c>.
    ///
    /// <para>
    /// The unit of description is a <b>section</b>, not an item, because a collection is only
    /// legible when matching items collapse into one row. Every section shares the same row, built
    /// here: what it is, who it came from, one optional detail, then its numbers. A type supplies
    /// only the parts it has (<see cref="Lead"/>, <see cref="Detail"/>) and never lays out a row
    /// of its own.
    /// </para>
    ///
    /// <para>
    /// A section usually covers a whole type. Bottles are the exception: full and empty ones are
    /// one stored type shown as two sections, which is what <see cref="Holds"/> is for.
    /// </para>
    ///
    /// <para>
    /// Adding a collectible type is a model class, an acquisition path, one section, and one line
    /// in <see cref="CollectionSections"/>. A type with no section would be held, transferable and
    /// completely invisible, so a test fails on one rather than leaving it to be noticed.
    /// </para>
    /// </summary>
    public abstract class CollectionSection
    {
        /// <summary>The concrete <see cref="Collectible"/> subclass this section renders.</summary>
        public abstract Type ItemType { get; }

        /// <summary>Section header, without punctuation — "Bottles", "Panties".</summary>
        public abstract string Header { get; }

        /// <summary>
        /// The canonical word for this type: what <c>!collection {token}</c> and
        /// <c>!pay … {token} #12</c> are documented with, and what a payment stores in
        /// <see cref="Model.Interaction.identifier"/>.
        ///
        /// <b>Do not change a shipped token.</b> It is persisted on every completed payment of
        /// this type, and the completion messages read it back — a rename would leave old
        /// interactions describing a type that no longer answers to that name.
        /// </summary>
        public abstract string FilterToken { get; }

        /// <summary>
        /// Every word that means this type, canonical first. Residents type "bottle" as often as
        /// "bottles" and shouldn't have to care; a type whose name has only one form (panties)
        /// inherits the default and declares nothing.
        ///
        /// Drives the <c>!collection</c> filter, the <c>!pay</c> keyword, and the
        /// <c>ArgumentKeywords</c> both commands declare so bare-name resolution accounts for
        /// them instead of reporting a resident it can't place.
        /// </summary>
        public virtual string[] Keywords => new[] { FilterToken };

        /// <summary>
        /// What to say when this type is the only one asked for and the resident holds none of
        /// it. Per-type because the remedy is per-type: bottles come from <c>!milk</c>, panties
        /// from asking.
        /// </summary>
        public abstract string EmptyText { get; }

        /// <summary>Whether this section is the one that lists an item.</summary>
        public virtual bool Holds(Collectible item)
        {
            return item != null && item.GetType() == ItemType;
        }

        /// <summary>
        /// Whether naming this item by number is allowed under this section's keyword in
        /// <c>!pay</c>. The same as <see cref="Holds"/> unless a type is more forgiving.
        /// </summary>
        public virtual bool AcceptsNamed(Collectible item)
        {
            return Holds(item);
        }

        // -------------------------------------------------------------------
        // Rows
        // -------------------------------------------------------------------

        /// <summary>
        /// What the item is, when the section header doesn't already say ("Milk"). Null for a
        /// type whose items differ only by whose they are.
        /// </summary>
        protected virtual string Lead(Collectible item) => null;

        /// <summary>The one optional extra a row carries ("[b]corrupt[/b]"), or null for none.</summary>
        protected virtual string Detail(Collectible item) => null;

        /// <summary>The substance an item holds, or null. A substance filter hides everything without one.</summary>
        protected virtual string SubstanceOf(Collectible item) => null;

        /// <summary>When an item joined this section, which is what newest-first is measured on.</summary>
        protected virtual DateTime ListedAt(Collectible item) => item.acquiredAt;

        /// <summary>The noun for the opening line's count ("bottles", "pair of panties").</summary>
        protected abstract string HoldingNoun(int count);

        /// <summary>This section's items matching the optional filters, newest first.</summary>
        public List<Collectible> Items(Profile profile, string substanceFilter = null, string subjectFilter = null)
        {
            if (profile?.collectibles == null) return new List<Collectible>();
            return profile.collectibles
                .Where(Holds)
                .Where(c => CollectionInventory.MatchesSubject(c, subjectFilter))
                .Where(c => string.IsNullOrEmpty(substanceFilter)
                    || string.Equals(SubstanceOf(c), substanceFilter, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(ListedAt)
                .ThenByDescending(c => c.serial)
                .ToList();
        }

        /// <summary>
        /// This section's holdings summary and rows for one resident under one filter. Returns an
        /// empty result rather than null when nothing matches, so the caller can concatenate
        /// without checking.
        /// </summary>
        public CollectionSectionResult Build(IChateauDatabase database, Profile profile, CollectionFilter filter)
        {
            var result = new CollectionSectionResult();
            if (filter == null) filter = new CollectionFilter();
            if (!MatchesTypeFilter(filter)) return result;

            List<Collectible> items = Items(profile, filter.Substance, filter.Subject);
            if (items.Count == 0) return result;

            var eicons = CollectionInventory.NewEiconCache();
            // GroupBy keeps first-seen order, so newest-first items give newest-first rows.
            foreach (var group in items.GroupBy(i => new
                { Lead = Lead(i) ?? "", Source = CollectionInventory.SourceKey(i), Detail = Detail(i) ?? "" }))
            {
                result.Rows.Add(BuildRow(database, group.First(), group.Select(i => i.serial), eicons));
            }

            result.Holdings.Add(ReadoutText.Num(items.Count) + " " + HoldingNoun(items.Count));
            return result;
        }

        private string BuildRow(IChateauDatabase database, Collectible item, IEnumerable<int> serials,
            Dictionary<string, string> eicons)
        {
            string lead = Lead(item);
            string detail = Detail(item);
            string subject = CollectionInventory.SourceText(database, item, article: false);
            // The icon belongs to the source, and sits outside the label: an eicon has no
            // business under the underline.
            string eicon = CollectionInventory.SubjectEicon(database, item.subjectName, item.EiconVerbKey, eicons);

            string row = string.IsNullOrEmpty(lead)
                ? ReadoutText.Label(subject)
                : ReadoutText.Label(lead) + " from " + subject;
            if (!string.IsNullOrEmpty(eicon)) row += " " + eicon;
            if (!string.IsNullOrEmpty(detail)) row += ", " + detail;

            return row + ReadoutText.InlineSeparator
                + StoriedItem.List(serials, ChateauCurrency.SerialDisplayCap);
        }

        // -------------------------------------------------------------------
        // Counts, for !bank and !dossier
        // -------------------------------------------------------------------

        /// <summary>Whether how many someone holds stays between them and their own <c>!collection</c>.</summary>
        protected virtual bool CountIsPrivate => false;

        /// <summary>
        /// How many of these a resident holds, or 0 for a type that keeps that private. Counts only:
        /// <c>!bank</c> and <c>!dossier</c> can be read by other residents, and whose items these are isn't their business.
        /// </summary>
        public int Count(Profile profile)
        {
            return CountIsPrivate ? 0 : Items(profile).Count;
        }

        /// <summary>
        /// This type's cell in the public dossier, or empty when the resident holds none. May say
        /// what the items are but never whose.
        /// </summary>
        public string DossierCell(Profile profile)
        {
            if (Count(profile) == 0) return string.Empty;
            List<Collectible> items = Items(profile);
            string breakdown = DossierBreakdown(items);
            return ReadoutText.Row(Header, ReadoutText.Num(items.Count)
                + (string.IsNullOrEmpty(breakdown) ? "" : " (" + breakdown + ")"));
        }

        /// <summary>What the count is made of ("2 Milk, 1 Cum"), or null when there is nothing to add.</summary>
        protected virtual string DossierBreakdown(List<Collectible> items) => null;

        /// <summary>Whether a type filter (if any) names this section.</summary>
        public bool MatchesTypeFilter(CollectionFilter filter)
        {
            if (filter == null || string.IsNullOrEmpty(filter.TypeToken)) return true;
            return Answers(filter.TypeToken);
        }

        /// <summary>Whether a typed word names this type.</summary>
        public bool Answers(string word)
        {
            if (string.IsNullOrEmpty(word) || Keywords == null) return false;
            return Keywords.Any(k => string.Equals(k, word, StringComparison.OrdinalIgnoreCase));
        }

        // -------------------------------------------------------------------
        // Transfer — how a parcel of this type moves through !pay
        // -------------------------------------------------------------------

        /// <summary>
        /// What someone holding a type that never changes hands is told when they try to pay with it.
        /// Null for a type that can be passed on.
        /// </summary>
        public virtual string PayerRefusal => null;

        /// <summary>
        /// The same for someone billing another resident. It is said whether or not the other holds
        /// any, so it gives nothing away.
        /// </summary>
        public virtual string BillerRefusal => null;

        /// <summary>
        /// The plural noun a completion message uses for a parcel of these ("bottles",
        /// "panties"). Per-type, like the flavor sentences below.
        /// </summary>
        public abstract string TransferNoun { get; }

        /// <summary>
        /// The flavor sentence closing a completion message, one per direction: giving a pair of
        /// panties away and being handed one are different moments and read differently.
        ///
        /// A type whose flavor doesn't care which way the goods went overrides only
        /// <see cref="TransferGiveFlavor"/> and inherits the other — "Is that a vintage?" is a
        /// joke about the bottle, not about who ended up with it.
        /// </summary>
        public abstract string TransferGiveFlavor { get; }

        /// <inheritdoc cref="TransferGiveFlavor"/>
        public virtual string TransferTakeFlavor => TransferGiveFlavor;

        /// <summary>
        /// How an item of this type plausibly left the payer's hands during the consent gap, as a
        /// past participle phrase ("enjoyed or passed along"). Per-type because nobody drinks a
        /// pair of panties.
        /// </summary>
        public abstract string TransferGoneReason { get; }

        /// <summary>
        /// Items eligible for an unfiltered <c>!pay … {amount} {token}</c>, newest first: whatever
        /// this section lists. Someone asking for "3 bottles" means three with something in them,
        /// and full bottles are what the Bottles section holds.
        ///
        /// Named serials do <b>not</b> come through here — see <see cref="AcceptsNamed"/>.
        /// </summary>
        public List<Collectible> TransferCandidates(Profile profile, string substanceFilter)
        {
            return Items(profile, substanceFilter).Where(i => i.IsTransferable).ToList();
        }

        /// <summary>
        /// Player-facing summary of a parcel of this type changing hands, for the consent prompt.
        /// Must open with a bolded count so <see cref="CollectiblePayment.DescribesCollectibles"/>
        /// can tell it apart from the currency path's bare "{amount} {currency}".
        ///
        /// This is where a type says what a recipient needs to know before agreeing — for bottles
        /// that's the substance, the donor, the corruption tag and whether it's already been
        /// drunk; for panties it's whose they were.
        /// </summary>
        public abstract string DescribeParcel(IChateauDatabase database, List<Collectible> items);

        // -------------------------------------------------------------------
        // Shared parcel grammar
        // -------------------------------------------------------------------

        /// <summary>Small counts read better spelled out: "two of the milk from Carol".</summary>
        public static string CountWord(int count)
        {
            switch (count)
            {
                case 1: return "one";
                case 2: return "two";
                case 3: return "three";
                default: return count.ToString();
            }
        }

        /// <summary>
        /// Sentence list for parcel pieces: "a", "a and b", "a, b, and c". Deliberately keeps the
        /// Oxford comma the shipped bottle wording already used.
        /// </summary>
        public static string JoinWithAnd(List<string> pieces)
        {
            if (pieces == null || pieces.Count == 0) return string.Empty;
            if (pieces.Count == 1) return pieces[0];
            if (pieces.Count == 2) return pieces[0] + " and " + pieces[1];
            return string.Join(", ", pieces.Take(pieces.Count - 1)) + ", and " + pieces[pieces.Count - 1];
        }
    }
}
