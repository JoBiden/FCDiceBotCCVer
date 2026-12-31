# Status-Effect Hook

Shared mechanism that lets passive status effects (odorize, dose, break, infest, corrupt, curse) surface text and validation gates in *other* interactions' consent and completion phases.

**Status:** Implemented. `StatusEffectRegistry.Initialize()` holds the list of contributors (odorize, corruption, break, dose, parasite flavor, curse), and `PostInteractionEffectRegistry` holds the parasite-spread effect.

## Goal

When user A initiates `!kiss` with user B, and B is `!odorize`d with "musk" and `!dose`d with "alcohol", the resulting consent and completion messages should naturally include those status mentions without `KissProcessor` knowing anything about odorize or dose. Each status-effect-producing interaction registers its contribution; consumers opt in with one line.

## API

Three pieces, all under `FChatDicebot/InteractionProcessors/`:

- **`IStatusEffectContributor`** — implemented by each lingering effect. `Contribute(...)` is given the profile being read, the call site (`Consent` or `Completion`), the parent interaction's type and identifier, and whether that profile is the initiator. `SymmetricInvocation` says whether completion messages read both parties or only the interaction's subject.
- **`StatusEffectFragments`** — what a contributor returns: lines for the consent prompt, lines for the completion message, and `ValidationBlock`s. A block carries a player-facing `Reason`, a diagnostic `Source`, and which side it stops.
- **`GetActiveStatusEffects`** on `InteractionProcessorBase` — walks the registry for one profile and merges the results.

Contributors register in `StatusEffectRegistry.Initialize()`. Tests can use `StatusEffectRegistry.Clear()` + `RegisterContributor(...)` for isolation.

**Which `interactionType` a contributor sees.** By default it is the processor's registered `InteractionType`. A processor registered under *two* type keys can override `InteractionProcessorBase.ContributorInteractionType` to report the verb actually typed instead, for contributors whose rule turns on the direction rather than the act. `SourceDrinkProcessor` is the case that introduced it: `DoseStatusContributor` decides whose craving a drink quiets, and the drinker is the initiator on `!drinkfrom` but the recipient on `!forcedrink` — with only `isInitiator` to go on, one shared type cannot tell them apart. The default keeps every single-verb processor's behavior unchanged; `ClimaxforProcessor` deliberately does **not** override it, so contributors still see `climaxfor` for both climax verbs.

`GetActiveStatusEffects` is a pure aggregator: it walks the registry, calls each contributor, and merges what each one returns. Contributors that throw are skipped silently so one misbehaving contributor cannot break the parent interaction.

**Contributors own their own state mutations.** Fade-by-mention semantics (e.g. odorize decrementing a use counter every time it contributes a non-empty fragment) live inside the contributor's `Contribute()` method — see [Odorize-and-Wash.md](../Odorize-and-Wash.md). The helper does not introspect contributor state.

## How processors consume it

- **Completion: automatic.** `ChateauConsent` calls `GetCompletionMessageWithStatusEffects`, which takes the processor's plain `GetCompletionMessage`, adds the status lines, and then runs the post-interaction effects. Processors return only their own sentence. Symmetric contributors (dose, parasite flavor) read both parties; the rest read the subject, which is the recipient unless the processor's `RoleSpec` or a `GetStatusEffectSubject` override says otherwise.
- **Validation: on by default, both sides.** The base `ValidateInteraction` checks blockers on the recipient, then on the initiator. Overrides should start from `base.ValidateInteraction(...)`. It runs again when the target consents, so an effect picked up while a request was waiting still counts.
- **Consent prompt: opt-in.** Only the base `BuildConsentWarning` adds status lines by itself. An override that wants them calls `GetActiveStatusEffects` at the `Consent` call site and finishes with `ComposeConsentWarning`, which keeps the "(or !no)" reminder next to the question. Override `BuildConsentWarning`, never `GetConsentWarning`.
- **System commands skip the hook.** `!work`, `!bank`, `!dossier`, `!titles` and the like are not processors. A consentless command that needs the lines (`!drink`) uses `SelfCommandStatusEffects`.

## Persistence

No new collections. Status-effect state lives on the `Profile` of whichever interaction set it (e.g. `lists["scents"]` for odorize, `characteristics["corruption"]` for corrupt/purify). Each contributor reads from there.

## Out-of-band private notifications to the initiator

A separate channel for the case where a processor needs to message the initiator privately after a consent fires (e.g. corrupt/purify's TOCTOU "your queued interaction landed but daily quota was already spent" notice):

```csharp
// On InteractionProcessorBase
protected string _lastInitiatorPrivateMessage = string.Empty;
public string GetAndClearInitiatorPrivateMessage();   // also on IInteractionProcessor
```

`ChateauConsent` drains this after every `ProcessInteraction` and routes any non-empty result to a private message. Processors that don't need it leave the field empty; the channel adds no overhead.

## Tests

`StatusEffectHookTests.cs` covers, using inline `FakeContributor` / `FakeBreakContributor` / `FakeOdorizeContributor` doubles plus a `TestProcessor` that exposes the protected helper:

- **Aggregation:** empty registry → empty fragments; null profile → empty; contributor receives `interactionType` and `isInitiator`; multiple contributors merge in registration order; a throwing contributor is skipped without breaking the helper.
- **Call site routing:** the contributor sees the correct `StatusEffectCallSite` value.
- **Odorize-style fade:** a contributor that decrements a counter on each invocation does so on every call, stops emitting fragments at 0, and never goes negative.
- **Break-style blockers:** a recipient blocker for a matching `interactionType` shows up in `Blockers` with `BlocksRecipient = true`; same blocker for an unrelated `interactionType` does not.
- **Default `GetConsentWarning` integration:** appends fragments with a single space separator each, skips empty fragments, never produces double-space artifacts.
- **Default `ValidateInteraction` integration:** a recipient-blocking contributor fails validation with the contributor's `Reason`; no contributors → validation succeeds.

The original spec also listed "system command path returns empty" as a test — that case isn't testable here because system commands don't subclass `InteractionProcessorBase` and therefore cannot reach the helper; the responsibility is structural.

## Assumptions

- **Spacing convention: contributors emit fragments without leading whitespace.** The base class's `AppendStatusFragments` inserts exactly one space between the host message and each fragment, and between consecutive fragments. **Override:** if a contributor needs a different separator (e.g. newline), it has to build the full text in the host message before calling, since `AppendStatusFragments` is space-only.
- **Contributors own their own state mutations.** Fade-by-mention decrement (odorize's use counter) lives inside the contributor, not the helper. The helper is purely an aggregator.
- **Order of fragments is registration order.** Not configurable per spec. **Override:** if specific stacking order matters, add a `Priority` int on `IStatusEffectContributor` and sort in `GetAllContributors`.
- **Contributor exceptions are swallowed.** A `Contribute()` that throws is skipped and the remaining contributors still run. **Override:** if a contributor's failure should be visible (e.g. for debugging), wire logging into `GetActiveStatusEffects`.

## Files

- `FChatDicebot/InteractionProcessors/StatusEffectFragments.cs`
- `FChatDicebot/InteractionProcessors/IStatusEffectContributor.cs`
- `FChatDicebot/InteractionProcessors/StatusEffectRegistry.cs`
- `FChatDicebot/InteractionProcessors/PostInteractionEffectRegistry.cs`
- `FChatDicebot/InteractionProcessors/SelfCommandStatusEffects.cs`
- `FChatDicebot/InteractionProcessors/InteractionProcessorBase.cs`
- `FChatDicebot.Tests/Unit/StatusEffectHookTests.cs`
