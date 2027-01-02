# Chateau Specs

Design + as-implemented documentation for the Chateau Contract interaction system.

- **Shipped features** are documented in this folder. Each spec carries a `**Status:** Implemented.` line near the top and a "Files" section listing the implementation artifacts. Where the implementation diverged from the original design, the spec describes the as-shipped behavior with a "Differences from the original spec" section.
- **Upcoming features** live one level down in [`Future-Interactions/`](Future-Interactions/) and [`Future-Social/`](Future-Social/), and follow the pre-implementation template (Assumptions, dependencies, file scaffolding lists). A spec moves up into this folder and is updated to as-implemented form when it ships — status line, a `Files` section, and a "Differences from the original spec" section where the build diverged. A shipped spec left sitting in a `Future-*` folder is a bug; the August 2026 sweep found five.

## Implemented features

### Infrastructure

| Spec | Adds | Used by |
|------|------|---------|
| [Status-Effect-Hook](Infrastructure/Status-Effect-Hook.md) | `IStatusEffectContributor` + registry + base-class helpers | Odorize, Corrupt, Break, Dose, Infest, Curse |
| [Invertible-Role-Interactions](Infrastructure/Invertible-Role-Interactions.md) | `RoleSpec` + `InteractionProcessorBase.Roles` / `ResolveTypedVerb`; one processor, two verbs that swap who the interaction is about | Climax/Climaxfor, Drink-From-Source, future verb pairs |
| [Collectibles](Infrastructure/Collectibles.md) | `Collectible` base + `Profile.collectibles` polymorphic storage, shared serial space, `CollectionInventory`, the migration + startup guard; `Panties` as the first non-bottle type; the cross-type `!collection` listing and `CollectiblePayment` transfer, both driven by per-type `CollectionSection`s | Milk, Bottle-Consumption-And-Transfer, Clothing, future item types |
| [Currency-and-Milk-Inventory](Infrastructure/Currency-and-Milk-Inventory.md) | `MilkBottle` model, the per-resident bottle store (now `Profile.collectibles` — see Collectibles), corruption-tag thresholds. Its `!sell` command and bottle side-currency have been removed | Milk, Bottle-Consumption-And-Transfer |
| [Bottle-Consumption-And-Transfer](Bottle-Consumption-And-Transfer.md) | Bottle serial numbers + `BottleInventory` selection, persistent empties, `!bottles` (now `!collection` — see Collectibles), `!drink`, bottle transfer through `!pay`, `SelfCommandStatusEffects` | Milk |

### Reporting

| Spec | Adds |
|------|------|
| [Statistics-and-Dossier](Statistics-and-Dossier.md) | `!statistics` + 6 drill-down commands (`!populations`, `!flora`, `!birthrates`, `!parasites`, `!payroll`, `!economics`), expanded `!dossier` blocks, `JobToPlural` helper, purge-interaction logging |
| [Discovery](Discovery.md) | `!discover`: composite finds strung together from identifier categories (`npc`, `encounter`, `scene`), suggestions (`toy`, `restraint`, `dare`, `tease`), plus a generic roll over any category, and `!discover offspring` reading real births. Adds `IDiscovery` + `DiscoveryRegistry` and the `BirthRecords` collection |

### Involved

| Spec | Reversal | Depends on |
|------|----------|------------|
| [Milk](Milk.md) | none (drunk via `!drink`, passed on via `!pay`) | Currency-and-Milk-Inventory, Status-Effect-Hook |
| [Clothing](Clothing.md) | none (passed on via `!pay`) | Collectibles, Invertible-Role-Interactions |
| [Portraits](Portraits.md) | none (passed on via `!pay`) | Collectibles, Clothing (`KeepsakeProcessor`), Invertible-Role-Interactions |
| [Autographs](Autographs.md) | none (passed on via `!pay`) | Collectibles, Clothing (`KeepsakeProcessor`), Invertible-Role-Interactions, NPC-Cast |
| [Sheddings](Sheddings.md) | none (passed on via `!pay`) | Collectibles, Clothing (`KeepsakeProcessor`), Invertible-Role-Interactions, NPC-Cast |
| [Used-Tissues](Used-Tissues.md) | none (passed on via `!pay`) | Collectibles, Clothing (`KeepsakeProcessor`), Invertible-Role-Interactions, Break-and-Rest, NPC-Cast |
| [Statuettes](Statuettes.md) | none (can't be passed on) | Collectibles, Portraits (`Likeness`), Clothing (`KeepsakeProcessor`) |
| [Drink-From-Source](Drink-From-Source.md) | none (consumption, not a state change) | Bottle-Consumption-And-Transfer (`!drink` effect helpers), Milk (the draw lock), Dose-and-Detox, Status-Effect-Hook |

### Commitment

| Spec | Reversal | Depends on |
|------|----------|------------|
| [Breed-and-Birth](Breed-and-Birth.md) | `!birth` (paired, time-gated) | — (writes the `BirthRecord` read by [Discovery](Discovery.md)) |
| [Corrupt-and-Purify](Corrupt-and-Purify.md) | `!purify` (single shared processor) | Status-Effect-Hook |
| [Train](Train.md) | none | — |

### Consequence

| Spec | Reversal | Depends on |
|------|----------|------------|
| [Odorize-and-Wash](Odorize-and-Wash.md) | `!wash` (one layer/day) | Status-Effect-Hook |
| [Break-and-Rest](Break-and-Rest.md) | `!rest` (skip a day's !work to heal one day faster) | Status-Effect-Hook |
| [Dose-and-Detox](Dose-and-Detox.md) | `!detox` (at a `PurgeCostType` cost) | Status-Effect-Hook (extended), `!climaxfor` (auto-dose hook) |
| [Infest-and-Purge](Infest-and-Purge.md) | `!purge` (free during 24h spread-grace, otherwise at a `PurgeCostType` cost) | Status-Effect-Hook, Dose-and-Detox (`PurgeCostType` infra). Adds new `IPostInteractionEffect` hook. |
| [Curse-and-Cleanse](Curse-and-Cleanse.md) | `!cleanse` (at a per-curse `PurgeCostType` cost) | Status-Effect-Hook, Dose-and-Detox (`PurgeCostType` infra) |

### Social

| Spec | Adds |
|------|------|
| [Bond-Tree](Bond-Tree.md) | `!bondtree` and `!familytree`, read-only BFS walks of the bond graph rendering everyone connected to a resident within N degrees, grouped by degree and labelled with each person's role relative to whoever connected them. Shared traversal in `BondTreeSupport`; no DB change. |
| [Feedback](Feedback.md) | `!feedback` (+ `!suggestion` alias) to submit an idea or bug report into a new `Feedback` collection, plus admin-only `!feedbacklist` to read recent submissions. |
| [Pledges](Pledges.md) | `!pledge` / `!pledges` / `!fulfill` / `!abandonpledge` / `!releasepledge`, how completed interactions settle pledges, partial payments, reminders, the `Pledges` collection, and the honor accounting (`pledgesactive` / `pledgesfulfilled` / `pledgesabandoned`) behind the public reputation messaging and the pledge title ladders. |
| [Random-Events](Random-Events.md) | An ambient event system: `RandomEventEngine` fires an authored event into opted-in channels on a schedule, residents join with `!random` (optional anti-snipe argument), winners take currency, titles, training, corruption/purity or curses. Event text is authored data in the `RandomEvents` collection, not code. |
| [Winner-Count-Agreement](Winner-Count-Agreement.md) | `{singular\|plural}` alternation in an event's `resultText`, so an `allInWindow` outcome authored for a crowd still reads correctly when one person wins, plus the builder's dual-count preview. Extends Random-Events. |

### Economy

| Spec | Adds |
|------|------|
| [Employer-Earnings](Employer-Earnings.md) | A MANOR kickback paid to an employer (25% of a worker's rolled reward, bonus on top) every time an employee `!work`s, a per-employee/per-currency ledger on the employer's profile, and the read-only `!business` command to view it. |

### Interaction machinery

| Spec | Adds |
|------|------|
| [Group-Interactions-And-Pending-Lifecycle](Group-Interactions-And-Pending-Lifecycle.md) | Multi-person casual interactions (hybrid group model, `GroupInteractionResolver` + per-processor `GroupSpec`), the `!no` / `!oops` pending-lifecycle verbs and `!consent {name}`, the three casuals that first used them (lapsit lap-stack, boobhat, lick), and the group-achievement title ladders. |

### Resident-facing text

| Spec | Adds |
|------|------|
| [Consent-Warning-And-Welcome-Text](Consent-Warning-And-Welcome-Text.md) | `CooldownSpec` + `ConsentWarningText`, so consent prompts and `!help` state each interaction's real cooldown from one source, plus the corruption visibility notice. |

### Customization

| Spec | Adds |
|------|------|
| [Custom-Interaction-Eicons](Custom-Interaction-Eicons.md) | `!seteicon {interaction\|bodypart} [eicon]…[/eicon]` to pin your own eicon to any interaction (shown on its completion message) or to one of your bodyparts (shown on any interaction involving that part). Verb-keyed storage (`InteractionEiconSupport`), `EiconAppliesToBothParties` directionality, per-processor `BodypartEiconRule`, group + lap-stack rules, `!birth` special-case, and the admin-set `Identifier.eicon` surfaced in `!whatis`. Subsumes `!setmark` (now a legacy alias) and the hardcoded `qcass` easter egg. |
| [Resident-Preferences](Resident-Preferences.md) | `!preferences`: standing `ask` / `yes` / `warn` / `no` answers per interaction, tier, person, body part, fluid, scent, vice, curse or parasite. Adds `ConsentRequests`, the one doorway for consent requests, and F-List gender as a default for dares. |

## Upcoming features

Designed but unshipped:

| Spec | Status |
|------|--------|
| [Achievement-Titles](Future-Social/Achievement-Titles.md) | Planned. Title shapes beyond "one number crosses one threshold". |
| [NPC-System](Future-Interactions/Infrastructure/NPC-System.md) | **Shelved.** Covers named offspring; the authored cast shipped separately, see [NPC-Cast](NPC-Cast.md). Breed-and-Birth shipped without it and degrades gracefully. |

See [`Future-Interactions/README.md`](Future-Interactions/README.md) and [`Future-Social/README.md`](Future-Social/README.md) for the full designs, organized by tier and dependency.

## Conventions

- One `IInteractionProcessor` subclass per interaction, registered in `InteractionProcessorRegistry`, paired with a `ChatBotCommand` in `BotCommands/`.
- Profile state: simple values in `characteristics["key"]`, lists in `lists["key"]`, cooldowns in `timers["key"]` (a `CoolDown` with `timerEnd`).
- Identifier lookups go through the category-scoped `GetIdentifier(name, category)`, because names are unique only within a category; categories already populated in MongoDB include monsters, scents, vices/substances, training types.
- Investment-level cooldowns (defaults): Casual 30 min, Involved 30 min, Commitment 24 hours, Consequence 7 days.
- User-facing wording avoids "UTC day" — say "Chateau day" or just "day".
