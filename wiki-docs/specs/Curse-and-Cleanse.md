# `!curse` + `!cleanse`

Apply a consequential curse to the recipient. Curses either block something or colour how it reads, and are lifted with `!cleanse` at a cost.

**Status:** Implemented (2026-05-26).
**Investment level:** Consequence
**Reversal:** `!cleanse` (with a cost set per curse).
**Depends on:** [Status-Effect-Hook](Infrastructure/Status-Effect-Hook.md), [Dose-and-Detox](Dose-and-Detox.md) (reuses the `PurgeCostType` / `PurgeCostApplier` infra).

## Curse catalog

A curse is an identifier in the `Identifiers` collection with the category `curse`, plus a row in the static `CurseProcessor.CatalogMap`, which owns its bucket, what it blocks, its flavor line, and its cleanse cost. `CatalogMap` is authoritative; this table is a summary.

**Disablers** block something outright.

| Curse | Blocks | Whose side | Cleanse cost |
|---|---|---|---|
| `meekness` | `!bully` | the initiator | a missed day of work |
| `chastity` | climaxing, solo or with help. They can still help a partner climax | whoever would climax | a missed day of work |
| `cooties` | `!kiss`, `!cuddle`, `!handhold` | either | a missed day of work |
| `costume` | `!dressup`. Also puts an undressed target into a random outfit when cast | either | a missed day of work |
| `poverty` | nothing directly; `!work` and `!volunteer` pay no currency | — | a missed day of work |
| `laziness` | `!train` | the recipient | a lost training point |
| `hunger` | `!feed` | the recipient | a random broken bodypart |
| `greed` | paying out with `!pay` | the initiator | a lost training point |
| `antisocial` | `!bond` | either | a missed day of work |

**Modifiers** add a line to completion messages and change nothing else: `mooing`, `tsundere`, `blushing` (missed work); `horny`, `vibrating` (random break); `bimbo` (lost training point).

## `!curse`

```
!curse [user]Bob[/user] {curse}
```

- The curse is looked up inside the `curse` category (`GetIdentifier(name, "curse")`), never by name alone. See the note on name collisions below.
- A resident can carry several different curses, but not the same one twice.
- Cooldown: 7 days on the initiator per curse and recipient, stored as `curse_{curse}_{recipient}`.
- The consent prompt states what the curse does and what `!cleanse` will cost, so nobody agrees blind.

On consent a `CurseInstance` (`Model/CurseInstance.cs`) is added to the recipient's `lists["curses"]`.

## Effect on other interactions

`CurseStatusContributor` runs on every consent-driven interaction except `!curse` itself:

- A disabler returns a `ValidationBlock` for its listed interactions, on the side given in the catalog (`BlockSide`: `Initiator`, `Recipient`, or `Both`). The refusal reads "{name} is cursed with **{curse}** and can't !{interaction} right now." and is delivered the same way as a broken-part block; see [Break-and-Rest](Break-and-Rest.md#effect-on-other-interactions).
- A modifier appends its line to completion messages. Several modifiers stack.
- `poverty` is read directly by `ChateauWork` and `ChateauVolunteer`, since system commands don't go through the hook.

## `!cleanse`

```
!cleanse {curse}
!cleanse            → only when you carry exactly one curse
```

A self-command with no consent flow (`ChateauCleanse.ExecuteCleanse`). With several curses and none named, it lists them privately and asks which. The curse is removed first, then its cost is applied through `PurgeCostApplier`. A cleanse never costs another curse.

## Curse names are unique only within the category

The catalog has both an attire `bimbo` and a curse `bimbo`. Identifier lookup used to go by name alone, so every `!curse … bimbo` found the attire and failed at consent. The category-scoped lookup fixed it: a curse may share its name with an identifier in another category, but two identifiers in the same category must not share a name. `Identifiercategorylookuptests.cs` covers this.

## Differences from the original spec

- **No `Curses` collection.** Curses are ordinary identifiers plus the static `CatalogMap`, the same arrangement as `InfestProcessor.CostMap`.
- **No restrictor bucket.** It depended on job tags the duty catalog never grew. `poverty` replaced it.
- **`BlockSide` was added**, so a curse can block one side of an interaction only.
- **The shipped curses differ** from the original starter list.
- **Bare `!cleanse` asks** when there are several curses. The original design removed the oldest.
- **`!curse` ignores existing curses on its target**, so being cursed never prevents a new curse.

## Files

- [`FChatDicebot/Model/CurseInstance.cs`](../../FChatDicebot/Model/CurseInstance.cs)
- [`FChatDicebot/InteractionProcessors/Consequence/CurseProcessor.cs`](../../FChatDicebot/InteractionProcessors/Consequence/CurseProcessor.cs) — owns `CatalogMap`
- [`FChatDicebot/InteractionProcessors/StatusEffectContributors/CurseStatusContributor.cs`](../../FChatDicebot/InteractionProcessors/StatusEffectContributors/CurseStatusContributor.cs)
- [`FChatDicebot/BotCommands/ChateauCurse.cs`](../../FChatDicebot/BotCommands/ChateauCurse.cs), [`ChateauCleanse.cs`](../../FChatDicebot/BotCommands/ChateauCleanse.cs)
- [`FChatDicebot/BotCommands/ChateauWork.cs`](../../FChatDicebot/BotCommands/ChateauWork.cs), [`ChateauVolunteer.cs`](../../FChatDicebot/BotCommands/ChateauVolunteer.cs) — `poverty`
- `FChatDicebot.Tests/Unit/`: [`Curseprocessortests.cs`](../../FChatDicebot.Tests/Unit/Curseprocessortests.cs), [`Cursestatuscontributortests.cs`](../../FChatDicebot.Tests/Unit/Cursestatuscontributortests.cs), [`Chateaucleansetests.cs`](../../FChatDicebot.Tests/Unit/Chateaucleansetests.cs), [`Identifiercategorylookuptests.cs`](../../FChatDicebot.Tests/Unit/Identifiercategorylookuptests.cs)
