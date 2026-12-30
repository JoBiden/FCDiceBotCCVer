using FChatDicebot.Database;
using FChatDicebot.Model;
using System;
using System.Collections.Generic;
using System.Linq;

namespace FChatDicebot.InteractionProcessors
{
    /// <summary>
    /// Base class for interaction processors that provides common functionality.
    /// Refactored to support dependency injection for testability.
    /// Inherit from this to reduce boilerplate code.
    /// </summary>
    public abstract class InteractionProcessorBase : IInteractionProcessor
    {
        protected readonly IChateauDatabase Database;
        protected string _lastRateLimitMessage = string.Empty;
        // Optional out-of-band note a processor wants the consent handler to send privately
        // to the initiator (e.g. corrupt/purify's "this didn't land because your queued
        // pending raced against the daily quota" notice). Drained after ProcessInteraction
        // by ChateauConsent via GetAndClearInitiatorPrivateMessage.
        protected string _lastInitiatorPrivateMessage = string.Empty;

        public enum VerbTense
        {
            Past,
            Present,
            Future,
            Infinitive
        }

        /// <summary>
        /// Returns a verb in the specified tense for the interaction.
        /// </summary>
        public virtual string GetInteractionVerb(VerbTense tense)
        {
            // Strip "Processor" from class name
            string className = this.GetType().Name;
            string verb = className.Replace("Processor", "").ToLower();

            switch (tense)
            {
                case VerbTense.Past:
                    if (!verb.EndsWith("e"))
                    {
                        return verb + "ed";
                    }
                    return verb + "d";
                case VerbTense.Present:
                    return verb + "s";
                case VerbTense.Future:
                    return "will " + verb;
                default:
                    return verb;
            }
        }

        /// <summary>
        /// Returns a verb in the specified tense for the interaction, handling pluralization.
        /// </summary>
        public string GetInteractionVerb(VerbTense tense, bool isPlural)
        {
            // Default implementation calls the abstract method for singular
            // Derived classes can override this if they need custom plural handling
            string verb = GetInteractionVerb(tense);

            if (isPlural && tense == VerbTense.Present)
            {
                // Remove the 's' for plural present tense
                // "feeds" -> "feed", "dresses" -> "dress"
                if (verb.EndsWith("s") && !verb.EndsWith("ss"))
                {
                    return verb.Substring(0, verb.Length - 1);
                }
            }

            return verb;
        }

        /// <summary>
        /// How a promise to do this reads after "pledged to": the infinitive plus the other
        /// party's name. <paramref name="typedVerb"/> separates the verbs of a shared processor.
        /// <paramref name="toPledger"/> is true when the sentence addresses the person who made
        /// the promise, for phrases that refer back to them.
        /// </summary>
        public virtual string GetPromisePhrase(string typedVerb, string otherName, bool toPledger)
        {
            return GetInteractionVerb(VerbTense.Infinitive) + " " + otherName;
        }

        /// <summary>
        /// Constructor for dependency injection.
        /// </summary>
        protected InteractionProcessorBase(IChateauDatabase database)
        {
            Database = database ?? throw new ArgumentNullException(nameof(database));
        }

        /// <summary>
        /// Legacy constructor for backward compatibility.
        /// Uses MonDB static methods via adapter.
        /// </summary>
        protected InteractionProcessorBase()
        {
            // Use the static database adapter for backward compatibility
            Database = MonDB.GetDatabase();
        }

        public abstract string InteractionType { get; }
        public abstract string InvestmentLevel { get; }

        /// <summary>
        /// Which party this interaction is about. Default: the initiator, always — right for
        /// every processor backing a single verb. A processor registered under two type keys
        /// that swap the roles between them (climaxfor/climax, drinkfrom/forcedrink) returns
        /// <see cref="RoleSpec.Invertible"/> instead, and the eicon and status-effect redirects
        /// follow it without further overrides. See <see cref="RoleSpec"/>.
        /// </summary>
        public virtual RoleSpec Roles => RoleSpec.Fixed();

        /// <summary>
        /// Recovers which of an invertible processor's two verbs was typed, at call sites that
        /// aren't handed it directly. Returning null means "can't tell from here" and leaves
        /// the caller on its non-directional default — never a guess.
        ///
        /// The two shipped pairs recover it differently and deliberately: climax encodes the
        /// verb in the interaction identifier, while source-drink can't (its identifier must
        /// stay a bare substance for <c>DoseStatusContributor</c> to match against) and reads a
        /// per-call stash instead. That difference is why this is a hook rather than something
        /// the base class works out for itself.
        /// </summary>
        protected virtual string ResolveTypedVerb(string identifier) => null;

        /// <summary>
        /// Structured rate-limit description, or null when the interaction carries no warned
        /// cooldown. Warned processors override this to return their static spec; the help
        /// layer reads it so the cooldown strings can't drift from the consent warning.
        /// </summary>
        public virtual CooldownSpec CooldownRule => null;

        public string GetAndClearRateLimitMessage()
        {
            string msg = _lastRateLimitMessage;
            _lastRateLimitMessage = string.Empty;
            return msg;
        }

        /// <summary>
        /// Drain any pending out-of-band private note the processor wants sent to the
        /// initiator (used by corrupt/purify when a queued pending interaction lands
        /// after the daily quota has been spent — no channel message, but the initiator
        /// gets a privately-routed heads-up). Returns empty string when nothing's pending.
        /// </summary>
        public string GetAndClearInitiatorPrivateMessage()
        {
            string msg = _lastInitiatorPrivateMessage;
            _lastInitiatorPrivateMessage = string.Empty;
            return msg;
        }

        /// <summary>
        /// Process the interaction. Override this to implement interaction-specific logic.
        /// </summary>
        public abstract string ProcessInteraction(PendingCommand command);

        /// <summary>
        /// Get the completion message. Override this to customize the message.
        ///
        /// This returns the processor's own message body. Callers in the consent pipeline
        /// should use <see cref="GetCompletionMessageWithStatusEffects"/> instead, which
        /// wraps this with the registered status-effect contributors so every interaction
        /// surfaces e.g. corruption auras and scent layers uniformly. Tests that want to
        /// pin a processor's bare wording (without contributor fragments) can keep calling
        /// this directly.
        /// </summary>
        public abstract string GetCompletionMessage(Profile initiatorProfile, Profile recipientProfile, string identifier);

        /// <summary>
        /// Channel-bound entry point used by <see cref="BotCommands.ChateauConsent"/> when a
        /// consented interaction lands: composes the processor's own
        /// <see cref="GetCompletionMessage"/> output and then appends any active
        /// status-effect completion fragments for the relevant subject profile.
        ///
        /// Default subject is the recipient (most interactions act on them, so their auras
        /// / scents / etc. are the natural ones to surface). Processors where the relevant
        /// party is someone else — e.g. <see cref="Involved.ClimaxforProcessor"/>, whose
        /// climaxer can be either side depending on the typed verb — override
        /// <see cref="GetStatusEffectSubject"/> to redirect.
        ///
        /// When the base message is empty (e.g. milk's TOCTOU clamp-to-zero path
        /// suppresses channel output), status fragments are skipped — appending them would
        /// leave a stray leading space and surface fragments that no longer have a host
        /// sentence to attach to.
        /// </summary>
        public string GetCompletionMessageWithStatusEffects(
            Profile initiatorProfile, Profile recipientProfile, string identifier, string interactionVerb = null)
        {
            string baseMessage = GetCompletionMessage(initiatorProfile, recipientProfile, identifier);
            if (string.IsNullOrEmpty(baseMessage)) return baseMessage;

            Profile subject = GetStatusEffectSubject(initiatorProfile, recipientProfile, identifier);
            var effects = AggregateCompletionStatusEffects(
                initiatorProfile, recipientProfile, subject, identifier);
            var postEffectFragments = RunPostInteractionEffects(
                initiatorProfile, recipientProfile, interactionVerb ?? InteractionType, identifier);

            string withStatusFragments = AppendStatusFragments(baseMessage, effects.CompletionAppendix);
            string withPostEffects = AppendStatusFragments(withStatusFragments, postEffectFragments);

            // Custom per-interaction eicon (!seteicon), keyed to the verb actually typed so
            // shared-processor pairs keep distinct icons. Appended last, as a trailing flourish.
            return withPostEffects + BuildOneToOneEiconSuffix(interactionVerb, initiatorProfile, recipientProfile, identifier);
        }

        // ====================================================================
        // Custom interaction eicons (!seteicon). The initiator's chosen eicon
        // (and, for symmetric interactions, the recipient's) is appended to the
        // completion message. See InteractionEiconSupport.
        // ====================================================================

        /// <summary>
        /// Whether both parties' custom interaction eicons surface on the completion message.
        /// Directional interactions (the default) show only the initiator's; symmetric,
        /// co-equal interactions (cuddle, kiss, handhold, bond) override this to true so each
        /// participant's eicon shows.
        /// </summary>
        public virtual bool EiconAppliesToBothParties => false;

        /// <summary>
        /// Which side of the act this interaction's eicon belongs to. The default,
        /// <see cref="InteractionEiconOwner.Actor"/>, decorates whoever performs it; the
        /// collection-style interactions declare <see cref="InteractionEiconOwner.Counterpart"/>
        /// so the icon on a minted item is the icon of whoever it came from. Declaring it
        /// beats overriding <see cref="GetEiconSubject"/>: the direction stays one word next to
        /// the processor's other role wiring, and it can't drift from <see cref="Roles"/>.
        /// </summary>
        public virtual InteractionEiconOwner EiconOwner => InteractionEiconOwner.Actor;

        /// <summary>
        /// The party whose custom interaction eicon leads the 1:1 completion suffix. Resolved
        /// through <see cref="Roles"/> and <see cref="EiconOwner"/> together, so the ordinary
        /// <see cref="RoleSpec.Fixed"/> case yields the initiator, a two-verb processor yields
        /// whichever side the typed verb makes the actor (e.g. climax, where the climaxer is
        /// the recipient on <c>!climax</c>), and a <see cref="InteractionEiconOwner.Counterpart"/>
        /// processor yields the other one of those — all with no override needed. Mirrors
        /// <see cref="GetStatusEffectSubject"/>, which redirects status fragments the same way.
        /// </summary>
        protected virtual Profile GetEiconSubject(string interactionVerb, Profile initiatorProfile, Profile recipientProfile)
        {
            return EiconOwner == InteractionEiconOwner.Counterpart
                ? Roles.ResolveCounterpartProfile(interactionVerb, initiatorProfile, recipientProfile)
                : Roles.ResolveActorProfile(interactionVerb, initiatorProfile, recipientProfile);
        }

        /// <summary>
        /// Declares that this interaction involves a specific bodypart, so the part-owner's
        /// personal <c>!seteicon {bodypart}</c> icon joins the completion flourish after the
        /// interaction eicons. Null — the default — means no bodypart eicon for this
        /// interaction. See <see cref="BodypartEiconRule"/>.
        /// </summary>
        public virtual BodypartEiconRule BodypartEiconRule => null;

        /// <summary>
        /// 1:1 custom-eicon flourish: the acting party's eicon for the typed verb (see
        /// <see cref="GetEiconSubject"/>), plus the other party's when
        /// <see cref="EiconAppliesToBothParties"/> and they're a different person, and then
        /// the part-owner's bodypart eicon when this interaction declares a
        /// <see cref="BodypartEiconRule"/>. Empty when nobody involved has anything set.
        ///
        /// Self-rendered verbs (mark) suppress only the <i>interaction</i> eicon — the mark
        /// eicon is woven into the processor's own sentence, but the marked part's icon is a
        /// separate decoration and still appends.
        /// </summary>
        private string BuildOneToOneEiconSuffix(string interactionVerb, Profile initiatorProfile, Profile recipientProfile, string identifier)
        {
            string verb = string.IsNullOrEmpty(interactionVerb) ? InteractionType : interactionVerb;

            var eicons = new List<string>();
            if (!InteractionEiconSupport.IsSelfRendered(verb))
            {
                Profile primary = GetEiconSubject(verb, initiatorProfile, recipientProfile);
                AddInteractionEicon(eicons, primary, verb);
                if (EiconAppliesToBothParties && !IsSameProfile(initiatorProfile, recipientProfile))
                {
                    Profile other = IsSameProfile(primary, initiatorProfile) ? recipientProfile : initiatorProfile;
                    AddInteractionEicon(eicons, other, verb);
                }
            }

            AddBodypartEicons(eicons, identifier, initiatorProfile, new[] { recipientProfile });
            return JoinEiconSuffix(eicons);
        }

        /// <summary>
        /// Group custom-eicon flourish over the consenting recipients in consent order.
        /// Default: the initiator's eicon (plus every consenter's for symmetric interactions),
        /// then any bodypart eicons this interaction declares. Lapsit overrides for its
        /// per-position rule.
        /// </summary>
        public virtual string GetGroupEiconSuffix(string interactionVerb, Profile initiatorProfile, IReadOnlyList<Profile> consentersInOrder, string identifier)
        {
            string verb = string.IsNullOrEmpty(interactionVerb) ? InteractionType : interactionVerb;

            var eicons = new List<string>();
            if (!InteractionEiconSupport.IsSelfRendered(verb))
            {
                AddInteractionEicon(eicons, initiatorProfile, verb);
                if (EiconAppliesToBothParties && consentersInOrder != null)
                {
                    foreach (var consenter in consentersInOrder)
                    {
                        AddInteractionEicon(eicons, consenter, verb);
                    }
                }
            }

            AddBodypartEicons(eicons, identifier, initiatorProfile, consentersInOrder);
            return JoinEiconSuffix(eicons);
        }

        /// <summary>
        /// Append the bodypart eicons this interaction's <see cref="BodypartEiconRule"/> calls
        /// for: the initiator's, each recipient's (in consent order), or both — initiator
        /// first, and collapsed to one icon when the same resident sits on both sides.
        ///
        /// Like the interaction eicons, this deliberately does NOT de-duplicate across
        /// recipients: three spanked residents who all picked the same booty icon get three
        /// icons. Nothing is appended when the rule is absent, the part can't be resolved, or
        /// nobody involved has an eicon set for it.
        /// </summary>
        protected void AddBodypartEicons(List<string> into, string identifier, Profile initiatorProfile, IReadOnlyList<Profile> recipientsInOrder)
        {
            var rule = BodypartEiconRule;
            if (rule == null || rule.Source == BodypartEiconSource.None) return;

            string part = rule.ResolvePart(identifier);
            if (string.IsNullOrEmpty(part)) return;

            bool wantsInitiator = rule.Owner == BodypartEiconOwner.Initiator || rule.Owner == BodypartEiconOwner.Both;
            bool wantsRecipients = rule.Owner == BodypartEiconOwner.Recipient || rule.Owner == BodypartEiconOwner.Both;

            if (wantsInitiator) AddBodypartEicon(into, initiatorProfile, part);
            if (!wantsRecipients || recipientsInOrder == null) return;

            foreach (var recipient in recipientsInOrder)
            {
                // On a self-interaction with a Both rule the initiator already contributed;
                // one body, one icon.
                if (wantsInitiator && IsSameProfile(initiatorProfile, recipient)) continue;
                AddBodypartEicon(into, recipient, part);
            }
        }

        /// <summary>Append a resident's stored eicon for <paramref name="part"/>, if they have one.</summary>
        protected static void AddBodypartEicon(List<string> into, Profile profile, string part)
        {
            string eicon = InteractionEiconSupport.GetBodypartEicon(profile, part);
            if (!string.IsNullOrEmpty(eicon)) into.Add(eicon);
        }

        /// <summary>
        /// Append a participant's stored eicon for <paramref name="verb"/> to the running list,
        /// if they have one. Deliberately does NOT de-duplicate: if several participants picked
        /// the same eicon, it shows once per participant (e.g. three lipstick marks on a kiss).
        /// </summary>
        protected static void AddInteractionEicon(List<string> into, Profile profile, string verb)
        {
            string eicon = InteractionEiconSupport.GetInteractionEicon(profile, verb);
            if (!string.IsNullOrEmpty(eicon)) into.Add(eicon);
        }

        /// <summary>Join collected eicons into a leading-space-prefixed suffix (empty if none).</summary>
        protected static string JoinEiconSuffix(List<string> eicons)
        {
            if (eicons == null || eicons.Count == 0) return string.Empty;
            return " " + string.Join(" ", eicons);
        }

        private static bool IsSameProfile(Profile a, Profile b)
        {
            if (a == null || b == null) return false;
            return ReferenceEquals(a, b) || string.Equals(a.userName, b.userName, StringComparison.Ordinal);
        }

        /// <summary>
        /// Walk <see cref="PostInteractionEffectRegistry"/> after the parent interaction has
        /// been processed, letting each effect inspect both profiles, mutate them, and emit
        /// completion-time fragments. A misbehaving effect must not break the parent
        /// interaction — exceptions are swallowed, same contract as
        /// <see cref="GetActiveStatusEffects"/>.
        /// </summary>
        private List<string> RunPostInteractionEffects(
            Profile initiatorProfile, Profile recipientProfile, string typedVerb, string parentIdentifier)
        {
            var fragments = new List<string>();
            string safeIdentifier = parentIdentifier ?? string.Empty;
            foreach (var effect in PostInteractionEffectRegistry.GetAllEffects())
            {
                List<string> produced;
                try
                {
                    produced = effect.OnInteractionCompleted(
                        initiatorProfile, recipientProfile,
                        typedVerb, InvestmentLevel, safeIdentifier, Database);
                }
                catch (Exception)
                {
                    continue;
                }
                if (produced != null) fragments.AddRange(produced);
            }
            return fragments;
        }

        /// <summary>
        /// Completion-time aggregator that routes each registered contributor to either the
        /// interaction's primary <paramref name="subject"/> (for contributors with
        /// <see cref="IStatusEffectContributor.SymmetricInvocation"/> == false — corruption,
        /// break) or to both initiator and recipient (for symmetric contributors — dose
        /// cravings). Self-target collapses to a single invocation per contributor so
        /// symmetric contributors don't double-emit when the same profile sits on both sides.
        /// </summary>
        private StatusEffectFragments AggregateCompletionStatusEffects(
            Profile initiatorProfile, Profile recipientProfile, Profile subject, string parentIdentifier)
        {
            var merged = new StatusEffectFragments();
            bool isSelfTarget = initiatorProfile != null
                && recipientProfile != null
                && (ReferenceEquals(initiatorProfile, recipientProfile)
                    || string.Equals(initiatorProfile.userName, recipientProfile.userName, StringComparison.Ordinal));

            foreach (var contributor in StatusEffectRegistry.GetAllContributors())
            {
                if (contributor.SymmetricInvocation)
                {
                    // Symmetric contributors (dose) attend to BOTH parties' state.
                    InvokeContributor(contributor, recipientProfile, StatusEffectCallSite.Completion,
                        parentIdentifier, isInitiator: false, into: merged);
                    if (!isSelfTarget)
                    {
                        InvokeContributor(contributor, initiatorProfile, StatusEffectCallSite.Completion,
                            parentIdentifier, isInitiator: true, into: merged);
                    }
                }
                else
                {
                    // Subject-only contributors (corruption, break) attach to one party.
                    if (subject == null) continue;
                    bool subjectIsInitiator = ReferenceEquals(subject, initiatorProfile);
                    InvokeContributor(contributor, subject, StatusEffectCallSite.Completion,
                        parentIdentifier, isInitiator: subjectIsInitiator, into: merged);
                }
            }
            return merged;
        }

        /// <summary>
        /// Single contributor call, with the same exception-swallowing contract as
        /// <see cref="GetActiveStatusEffects"/> — a misbehaving contributor must not break
        /// the parent interaction.
        /// </summary>
        /// <summary>
        /// The type key contributors see for this call. Defaults to <see cref="InteractionType"/>,
        /// which is right for every processor backing a single verb.
        ///
        /// A processor registered under two type keys overrides this when a contributor's rule
        /// depends on <b>which</b> verb was typed rather than which act it was. The case that
        /// forced it: <see cref="Involved.SourceDrinkProcessor"/> reports one type everywhere
        /// else, but who actually swallowed flips between <c>!drinkfrom</c> and
        /// <c>!forcedrink</c>, and <see cref="StatusEffectContributors.DoseStatusContributor"/>
        /// has only <c>isInitiator</c> to tell the two parties apart.
        /// </summary>
        protected virtual string ContributorInteractionType => InteractionType;

        private void InvokeContributor(
            IStatusEffectContributor contributor,
            Profile profile,
            StatusEffectCallSite callSite,
            string parentIdentifier,
            bool isInitiator,
            StatusEffectFragments into)
        {
            if (profile == null) return;
            StatusEffectFragments contributed;
            try
            {
                contributed = contributor.Contribute(profile, callSite, ContributorInteractionType, parentIdentifier ?? string.Empty, isInitiator);
            }
            catch (Exception)
            {
                return;
            }
            into.MergeWith(contributed);
        }

        /// <summary>
        /// Returns the profile whose status effects should be surfaced on the completion
        /// message. Default: the recipient — most interactions act on them, so their auras /
        /// scents / etc. are the natural ones to surface.
        ///
        /// A processor with an invertible <see cref="Roles"/> spec instead surfaces the
        /// <b>actor's</b> effects (the climaxer, the drinker), resolved from whatever
        /// <see cref="ResolveTypedVerb"/> can recover. When the verb can't be recovered — a
        /// consent-time call, or a completion with no stashed outcome — this falls back to the
        /// recipient rather than guessing a direction.
        /// </summary>
        protected virtual Profile GetStatusEffectSubject(
            Profile initiatorProfile, Profile recipientProfile, string identifier)
        {
            if (!Roles.IsInvertible || initiatorProfile == null || recipientProfile == null)
            {
                return recipientProfile;
            }
            string typedVerb = ResolveTypedVerb(identifier);
            if (string.IsNullOrEmpty(typedVerb)) return recipientProfile;
            return Roles.ResolveActorProfile(typedVerb, initiatorProfile, recipientProfile);
        }

        /// <summary>
        /// Basic validation - checks that profiles exist and honors any recipient- or
        /// initiator-blocking status effects (e.g. a !break on the relevant body part).
        /// Override to add interaction-specific validation; overrides that still want
        /// status-effect gating should call <see cref="GetActiveStatusEffects"/> themselves.
        ///
        /// Recipient blockers are checked first (preserves prior behavior); initiator
        /// blockers second, since they only matter for interactions where the initiator's
        /// anatomy is in play (climax, bully). Contributors that only ever block the
        /// recipient remain unaffected.
        /// </summary>
        public virtual ValidationResult ValidateInteraction(string initiator, string recipient, string identifier)
        {
            Profile initiatorProfile = Database.GetProfile(initiator);
            Profile recipientProfile = Database.GetProfile(recipient);

            if (initiatorProfile == null)
            {
                return ValidationResult.Failure(ChateauInteractionHandler.notFoundText(initiator));
            }

            if (recipientProfile == null)
            {
                return ValidationResult.Failure(ChateauInteractionHandler.notFoundText(recipient));
            }

            var recipientEffects = GetActiveStatusEffects(recipientProfile, StatusEffectCallSite.Consent, identifier, isInitiator: false);
            var recipientBlocker = recipientEffects.Blockers.FirstOrDefault(b => b.BlocksRecipient);
            if (recipientBlocker != null)
            {
                return ValidationResult.Failure(recipientBlocker.Reason);
            }

            var initiatorEffects = GetActiveStatusEffects(initiatorProfile, StatusEffectCallSite.Consent, identifier, isInitiator: true);
            var initiatorBlocker = initiatorEffects.Blockers.FirstOrDefault(b => b.BlocksInitiator);
            if (initiatorBlocker != null)
            {
                return ValidationResult.Failure(initiatorBlocker.Reason);
            }

            return ValidationResult.Success();
        }

        /// <summary>
        /// Channel-bound entry point for a 1:1 consent prompt: the processor's own
        /// <see cref="BuildConsentWarning"/> with <see cref="ConsentWarningText.DeclineHint"/>
        /// appended. Deliberately not virtual — every consent prompt must close by naming
        /// <c>!no</c>, so processors override the builder and the reminder is added here once.
        /// </summary>
        public string GetConsentWarning(Profile initiatorProfile, Profile recipientProfile, string identifier)
        {
            return ConsentWarningText.WithDeclineHint(
                BuildConsentWarning(initiatorProfile, recipientProfile, identifier))
                + PledgeConsentNote(initiatorProfile, recipientProfile, ConsentVerb(identifier), identifier);
        }

        /// <summary>The type key a consent prompt is for, when a shared processor can tell.</summary>
        protected virtual string ConsentVerb(string identifier) => InteractionType;

        /// <summary>
        /// Small print for a prompt whose interaction was pledged earlier. Added here, after
        /// everything else, so it appears whether the resident typed <c>!fulfill</c> or the
        /// interaction's own command. Casual interactions can't be pledged and skip the lookup.
        /// </summary>
        public string PledgeConsentNote(Profile initiatorProfile, Profile recipientProfile, string typedVerb, string identifier)
        {
            if (InvestmentLevel == "casual") return string.Empty;
            return PledgeSupport.ConsentNote(Database, initiatorProfile, recipientProfile, typedVerb, identifier);
        }

        /// <summary>
        /// Default consent warning body. Appends any active status-effect consent fragments for
        /// the recipient, prefixing each with a single space (contributors should not include
        /// their own leading whitespace). Override to provide interaction-specific warnings;
        /// overrides that still want status-effect text should call
        /// <see cref="GetActiveStatusEffects"/> with <see cref="StatusEffectCallSite.Consent"/>
        /// and use <see cref="AppendStatusFragments"/> to apply the same spacing convention.
        /// Do not write the <c>(or !no)</c> reminder here — <see cref="GetConsentWarning"/>
        /// adds it for every interaction. Builders that append status-effect fragments should
        /// use <see cref="ComposeConsentWarning"/> so the reminder still lands directly after
        /// the question rather than trailing the fragments.
        /// </summary>
        protected virtual string BuildConsentWarning(Profile initiatorProfile, Profile recipientProfile, string identifier)
        {
            string baseWarning = $"{initiatorProfile.displayName} wants to {InteractionType} with {recipientProfile.displayName}. Do you !consent?";
            var effects = GetActiveStatusEffects(recipientProfile, StatusEffectCallSite.Consent, identifier, isInitiator: false);
            return ComposeConsentWarning(baseWarning, effects.ConsentWarnings);
        }

        /// <summary>
        /// Finish a consent-warning body that carries status-effect fragments: the decline
        /// reminder goes in first, directly after the prompt's own question, and the fragments
        /// trail it. Without this the reminder would end up after the fragments, separating it
        /// from the question it belongs to.
        /// </summary>
        protected static string ComposeConsentWarning(string baseWarning, IEnumerable<string> fragments)
        {
            return AppendStatusFragments(ConsentWarningText.WithDeclineHint(baseWarning), fragments);
        }

        /// <summary>
        /// Concatenate a base message with status-effect fragments, separating each non-empty
        /// fragment with a single leading space. Use this in overridden
        /// <see cref="GetConsentWarning"/> / <see cref="GetCompletionMessage"/> implementations
        /// so spacing stays consistent across processors.
        /// </summary>
        protected static string AppendStatusFragments(string baseMessage, IEnumerable<string> fragments)
        {
            if (fragments == null) return baseMessage ?? string.Empty;
            string result = baseMessage ?? string.Empty;
            foreach (var fragment in fragments)
            {
                if (string.IsNullOrEmpty(fragment)) continue;
                result += " " + fragment;
            }
            return result;
        }

        /// <summary>
        /// Walks <see cref="StatusEffectRegistry"/> and aggregates each contributor's fragments
        /// for the given profile. Returns an empty fragments instance if no contributors are
        /// registered. Processors call this from <see cref="GetConsentWarning"/>,
        /// <see cref="GetCompletionMessage"/>, and <see cref="ValidateInteraction"/> to opt
        /// into status-effect surfacing.
        ///
        /// Contributors own their own state mutations (e.g. odorize decrementing its use
        /// counter); the helper itself is a pure aggregator.
        /// </summary>
        /// <param name="profile">Initiator or recipient profile to inspect.</param>
        /// <param name="callSite">Which lifecycle phase is asking.</param>
        /// <param name="parentIdentifier">The parent interaction's identifier (e.g. the
        /// substance for <c>!feed</c>, the scent for <c>!odorize</c>). Forwarded to
        /// contributors so they can decide whether the parent satisfies one of their
        /// state entries (dose vice cravings, for example).</param>
        /// <param name="isInitiator">True if <paramref name="profile"/> is the initiator of
        /// the parent interaction. Defaults to false (recipient) to match the most common
        /// call shape.</param>
        protected StatusEffectFragments GetActiveStatusEffects(
            Profile profile,
            StatusEffectCallSite callSite,
            string parentIdentifier = null,
            bool isInitiator = false)
        {
            return GetActiveStatusEffects(profile, callSite, InteractionType, parentIdentifier, isInitiator);
        }

        /// <summary>
        /// Overload that surfaces contributors against an explicit
        /// <paramref name="interactionType"/> rather than the processor's own
        /// <see cref="InteractionType"/> property. Needed by
        /// <see cref="Involved.ClimaxforProcessor"/>: one processor instance backs both
        /// <c>!climax</c> and <c>!climaxfor</c>, and the two verbs flip which party is the
        /// climaxer — so a side-keyed blocker (the <c>chastity</c> curse) must be evaluated
        /// against the verb the user actually typed, not the single registered type. A null
        /// or empty override falls back to <see cref="InteractionType"/>.
        /// </summary>
        protected StatusEffectFragments GetActiveStatusEffects(
            Profile profile,
            StatusEffectCallSite callSite,
            string interactionType,
            string parentIdentifier,
            bool isInitiator)
        {
            var merged = new StatusEffectFragments();
            if (profile == null) return merged;

            string safeIdentifier = parentIdentifier ?? string.Empty;
            string effectiveType = string.IsNullOrEmpty(interactionType) ? InteractionType : interactionType;
            foreach (var contributor in StatusEffectRegistry.GetAllContributors())
            {
                StatusEffectFragments contributed;
                try
                {
                    contributed = contributor.Contribute(profile, callSite, effectiveType, safeIdentifier, isInitiator);
                }
                catch (Exception)
                {
                    // A misbehaving contributor must not break the parent interaction.
                    continue;
                }
                merged.MergeWith(contributed);
            }
            return merged;
        }

        /// <summary>
        /// Helper method to get a random descriptor from a list
        /// </summary>
        // Shared RNG for descriptor draws. A per-call `new Random()` is time-seeded, so
        // draws landing in the same clock tick (back-to-back messages, or a test loop)
        // always picked the same line. Locked because the group-timeout sweep in BotMain
        // can render a completion message from its own thread.
        private static readonly Random DescriptorRng = new Random();

        protected string GetRandomDescriptor(List<string> descriptors)
        {
            lock (DescriptorRng)
            {
                return descriptors[DescriptorRng.Next(descriptors.Count)];
            }
        }

        /// <summary>
        /// Helper method to increment counts for both participants
        /// </summary>
        protected void IncrementBothCounts(string initiator, string recipient, string countLabel)
        {
            Database.IncrementCount(initiator, countLabel);
            Database.IncrementCount(recipient, countLabel);
        }

        /// <summary>
        /// Helper method to increment counts for both participants with rate limiting.
        /// Returns a rate limit message if either participant was rate limited.
        /// </summary>
        protected string IncrementBothCountsWithRateLimit(string initiator, string recipient, string countLabel, TimeSpan rateLimit)
        {
            bool initiatorCounted = Database.IncrementCountWithRateLimit(initiator, countLabel, rateLimit);
            bool recipientCounted = Database.IncrementCountWithRateLimit(recipient, countLabel, rateLimit);

            return GetRateLimitMessage(initiator, recipient, initiatorCounted, recipientCounted);
        }

        /// <summary>
        /// Helper method to increment different counts for initiator and recipient with rate limiting.
        /// Returns a rate limit message if either participant was rate limited.
        /// </summary>
        protected string IncrementDifferentCountsWithRateLimit(string initiator, string recipient,
            string initiatorLabel, string recipientLabel, TimeSpan rateLimit)
        {
            bool initiatorCounted = Database.IncrementCountWithRateLimit(initiator, initiatorLabel, rateLimit);
            bool recipientCounted = Database.IncrementCountWithRateLimit(recipient, recipientLabel, rateLimit);

            return GetRateLimitMessage(initiator, recipient, initiatorCounted, recipientCounted);
        }

        /// <summary>
        /// Generate the rate limit message based on who was rate limited
        /// </summary>
        private string GetRateLimitMessage(string initiator, string recipient, bool initiatorCounted, bool recipientCounted)
        {
            Profile initiatorProfile = Database.GetProfile(initiator);
            Profile recipientProfile = Database.GetProfile(recipient);

            if (!initiatorCounted && !recipientCounted)
            {
                // Both rate limited
                return $"\n\n[sub]Looks like that didn't make it into either dossier though... The clerks were probably still busy processing their last {TextFormat.PluralizeNoun(InteractionType)}.[/sub]";
            }
            else if (!initiatorCounted)
            {
                // Only initiator rate limited
                return $"\n\n[sub]Looks like that didn't make it into {initiatorProfile.displayName}'s dossier though... The clerks were probably still busy processing their last {InteractionType}.[/sub]";
            }
            else if (!recipientCounted)
            {
                // Only recipient rate limited
                return $"\n\n[sub]Looks like that didn't make it into {recipientProfile.displayName}'s dossier though... The clerks were probably still busy processing their last {InteractionType}.[/sub]";
            }

            // Both counted successfully
            return string.Empty;
        }

        /// <summary>
        /// Helper method to increment different counts for initiator and recipient
        /// </summary>
        protected void IncrementDifferentCounts(string initiator, string recipient, string initiatorLabel, string recipientLabel)
        {
            Database.IncrementCount(initiator, initiatorLabel);
            Database.IncrementCount(recipient, recipientLabel);
        }

        // ====================================================================
        // Group interaction support (B4). Only casual processors opt in by
        // overriding GroupSpec; everything below is a no-op for the rest.
        // ====================================================================

        /// <summary>
        /// Declares how this interaction credits counts when resolved as a multi-person
        /// "moment". Null means the interaction is not group-capable (non-casuals), in which
        /// case multi-target commands fall back to independent 1:1 fan-out.
        /// </summary>
        public virtual GroupSpec GroupSpec => null;

        /// <summary>True when this interaction supports the hybrid group flow.</summary>
        public bool SupportsGroup => GroupSpec != null;

        /// <summary>Rate-limit window applied to group count increments (all casuals: 30m).</summary>
        protected virtual TimeSpan GroupRateLimit => TimeSpan.FromMinutes(30);

        /// <summary>
        /// Apply the group count math for a resolved moment over the consenting recipients,
        /// in consent order. Default handles symmetric and directional models; lapsit
        /// overrides for its per-position rule. Returns a "[sub]…clerks were busy…[/sub]"
        /// note naming any participant whose increment was rate-limited (or empty).
        ///
        /// The database is threaded in by the resolver rather than using the processor's own
        /// bound <see cref="Database"/>: registry instances bind to the live MonDB, so passing
        /// the caller's database keeps counting on the same store as the rest of resolution
        /// (and lets the resolver be unit-tested against the test database).
        /// </summary>
        public virtual string ApplyGroupCounts(IChateauDatabase database, string initiator, IReadOnlyList<string> consentersInOrder, string identifier)
        {
            var spec = GroupSpec;
            if (spec == null) return string.Empty;

            int recipientCount = consentersInOrder.Count; // R
            int participantCount = recipientCount + 1;     // M = R + 1
            var limited = new List<string>();

            if (spec.Kind == GroupCountKind.Symmetric)
            {
                // +1 per other participant → +(M-1) each.
                ApplyGroupIncrement(database, initiator, spec.SymmetricKey, participantCount - 1, limited);
                foreach (var c in consentersInOrder)
                    ApplyGroupIncrement(database, c, spec.SymmetricKey, participantCount - 1, limited);
            }
            else if (spec.Kind == GroupCountKind.Directional)
            {
                ApplyGroupIncrement(database, initiator, spec.GiveKey, recipientCount, limited);
                foreach (var c in consentersInOrder)
                    ApplyGroupIncrement(database, c, spec.TakeKey, 1, limited);
            }
            // Lapsit handles its own counts in an override.

            return BuildGroupRateLimitNote(limited);
        }

        /// <summary>
        /// Grant group-achievement titles for a resolved moment and return, per participant,
        /// the titles that were newly added. Default model:
        ///   - Symmetric (kiss / cuddle / handhold): every participant earns the interaction's
        ///     size titles — participating is enough.
        ///   - Directional one-way (spank / bully / lick / boobhat): only the initiator earns
        ///     them — they're the one doing it.
        /// Lapsit overrides this for its per-position rule; non-group interactions grant
        /// nothing. Size is M = recipients + 1 (the initiator), counting everyone.
        ///
        /// Mirrors <see cref="ApplyGroupCounts"/>: the database is threaded in by the resolver
        /// so granting hits the same store the rest of resolution uses (and stays unit-testable).
        /// </summary>
        public virtual List<GroupTitleGrant> GrantGroupTitles(IChateauDatabase database, string initiator, IReadOnlyList<string> consentersInOrder, string identifier)
        {
            var grants = new List<GroupTitleGrant>();
            var spec = GroupSpec;
            if (spec == null) return grants;

            int participantCount = consentersInOrder.Count + 1; // M
            var sizeTitles = ChateauSystemTitles.GetGroupSizeTitles(InteractionType, participantCount);
            if (sizeTitles.Count == 0) return grants;

            if (spec.Kind == GroupCountKind.Symmetric)
            {
                AddTitleGrant(database, initiator, sizeTitles, grants);
                foreach (var consenter in consentersInOrder)
                    AddTitleGrant(database, consenter, sizeTitles, grants);
            }
            else if (spec.Kind == GroupCountKind.Directional)
            {
                // One-way interaction: only the initiator is credited with the moment's size.
                AddTitleGrant(database, initiator, sizeTitles, grants);
            }
            // Lapsit (per-position) is handled in an override.

            return grants;
        }

        /// <summary>
        /// Grant the given achievement title texts to a user through the supplied database,
        /// skipping any already held, and append a <see cref="GroupTitleGrant"/> to
        /// <paramref name="grants"/> only when at least one title was actually new. Shared by
        /// the base group-title path and the lapsit per-position override.
        /// </summary>
        protected void AddTitleGrant(IChateauDatabase database, string userName, IReadOnlyList<string> titleTexts, List<GroupTitleGrant> grants)
        {
            if (titleTexts == null || titleTexts.Count == 0) return;
            Profile profile = database.GetProfile(userName);
            if (profile == null) return;
            if (profile.titles == null) profile.titles = new List<Title>();

            var newlyGranted = new List<string>();
            foreach (var titleText in titleTexts)
            {
                bool alreadyHas = profile.titles.Any(t =>
                    t.IsSystemTitle && t.titleText.Equals(titleText, StringComparison.OrdinalIgnoreCase));
                if (alreadyHas) continue;

                profile.titles.Add(new Title
                {
                    titleText = titleText,
                    givenBy = "Chateau",
                    grantedTime = DateTime.UtcNow,
                });
                newlyGranted.Add(titleText);
            }

            if (newlyGranted.Count == 0) return;
            database.SetProfile(userName, profile);
            grants.Add(new GroupTitleGrant
            {
                UserName = userName,
                DisplayName = profile.displayName,
                NewTitles = newlyGranted,
            });
        }

        /// <summary>
        /// Apply a single rate-limited +N increment for a group participant against the given
        /// database. A non-positive amount (e.g. the lap at position 0 has +0 lapsitgive) is a
        /// silent no-op — no timer is armed and no rate-limit note is produced. Participants
        /// whose increment is suppressed by their cooldown are collected (by display name).
        /// </summary>
        protected void ApplyGroupIncrement(IChateauDatabase database, string user, string countKey, int amount, List<string> limitedDisplayNames)
        {
            if (amount <= 0) return;
            bool applied = database.ChangeCountByWithRateLimit(user, countKey, amount, GroupRateLimit);
            if (!applied)
            {
                string displayName = database.GetDisplayName(user) ?? user;
                if (!limitedDisplayNames.Contains(displayName))
                    limitedDisplayNames.Add(displayName);
            }
        }

        /// <summary>
        /// Build the rate-limit sub-note for a resolved group, naming whichever participants'
        /// dossiers were too busy to record. Empty when nobody was limited.
        /// </summary>
        protected string BuildGroupRateLimitNote(List<string> limitedDisplayNames)
        {
            if (limitedDisplayNames == null || limitedDisplayNames.Count == 0) return string.Empty;
            string names = JoinNamesSerial(limitedDisplayNames);
            string dossierWord = limitedDisplayNames.Count > 1 ? "dossiers" : "dossier";
            string interactionWord = limitedDisplayNames.Count > 1 ? TextFormat.PluralizeNoun(InteractionType) : InteractionType;
            return $"\n\n[sub]Looks like that didn't make it into {names}'s {dossierWord} though... The clerks were probably still busy processing their last {interactionWord}.[/sub]";
        }

        /// <summary>
        /// Combined completion message for a resolved group moment, over the consenting
        /// recipients in consent order. A single consenter degenerates to the 1:1 message.
        /// Casual processors override this for their own flavor; the fallback just lists
        /// everyone. (Casual interactions carry no status-effect contributors, so unlike the
        /// 1:1 path this is not wrapped with status fragments.)
        /// </summary>
        public virtual string GetGroupCompletionMessage(Profile initiatorProfile, IReadOnlyList<Profile> consentersInOrder, string identifier)
        {
            if (consentersInOrder.Count == 1)
                return GetCompletionMessage(initiatorProfile, consentersInOrder[0], identifier);

            var names = new List<string> { initiatorProfile.displayName };
            names.AddRange(consentersInOrder.Select(p => p.displayName));
            return $"{JoinNamesSerial(names)} share a {InteractionType} moment together.";
        }

        /// <summary>
        /// Directional group sentence helper: "Initiator {verbPresent} A, B, and C. {descriptor}".
        /// </summary>
        protected string BuildDirectionalGroupMessage(string initiatorDisplayName, IReadOnlyList<Profile> consenters, string verbPresent, string descriptor)
        {
            string names = JoinNamesSerial(consenters.Select(p => p.displayName).ToList());
            string message = $"{initiatorDisplayName} {verbPresent} {names}.";
            if (!string.IsNullOrEmpty(descriptor)) message += " " + descriptor;
            return message;
        }

        /// <summary>
        /// Symmetric group sentence helper: "A, B, and C {predicate}. {descriptor}" with the
        /// initiator listed first.
        /// </summary>
        protected string BuildSymmetricGroupMessage(Profile initiatorProfile, IReadOnlyList<Profile> consenters, string predicate, string descriptor)
        {
            var names = new List<string> { initiatorProfile.displayName };
            names.AddRange(consenters.Select(p => p.displayName));
            string message = $"{JoinNamesSerial(names)} {predicate}.";
            if (!string.IsNullOrEmpty(descriptor)) message += " " + descriptor;
            return message;
        }

        /// <summary>
        /// Channel-bound entry point for a group consent announcement: the processor's own
        /// <see cref="BuildGroupConsentWarning"/> with
        /// <see cref="ConsentWarningText.DeclineHint"/> appended. Not virtual, for the same
        /// reason as <see cref="GetConsentWarning"/>.
        /// </summary>
        public string GetGroupConsentWarning(Profile initiatorProfile, IReadOnlyList<Profile> recipients, string identifier)
        {
            return ConsentWarningText.WithDeclineHint(
                BuildGroupConsentWarning(initiatorProfile, recipients, identifier));
        }

        /// <summary>
        /// Group consent announcement body shown when a multi-target casual command is invoked.
        /// Default reads "{initiator} wants to {verb} A, B, and C. Do you each !consent?".
        /// Processors with awkward infinitives (lapsit) override.
        /// </summary>
        protected virtual string BuildGroupConsentWarning(Profile initiatorProfile, IReadOnlyList<Profile> recipients, string identifier)
        {
            string names = JoinNamesSerial(recipients.Select(p => p.displayName).ToList());
            string verb = GetInteractionVerb(VerbTense.Infinitive);
            return $"{initiatorProfile.displayName} wants to {verb} {names}. Do you each !consent?";
        }

        /// <summary>
        /// Serial-comma name join: "A" / "A and B" / "A, B, and C".
        /// </summary>
        public static string JoinNamesSerial(IReadOnlyList<string> names)
        {
            if (names == null || names.Count == 0) return string.Empty;
            if (names.Count == 1) return names[0];
            if (names.Count == 2) return names[0] + " and " + names[1];
            return string.Join(", ", names.Take(names.Count - 1)) + ", and " + names[names.Count - 1];
        }
    }
}