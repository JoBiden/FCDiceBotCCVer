# `!breed` + `!birth`

Breed the recipient with new monster life, then have them give birth at a time of their choosing. A resident can carry any number of pregnancies at once.

**Status:** Implemented.
**Investment level:** Commitment for `!breed`; `!birth` is a self-action with a time gate, not a consent interaction.
**Reversal:** `!birth`. There is no cancellation command.
**Depends on:** nothing. The shelved [NPC-System](Future-Interactions/Infrastructure/NPC-System.md) was meant to turn offspring into named characters; births are recorded without it.

## `!breed`

```
!breed [user]Bob[/user] {monster}
!breed [user]Bob[/user] random
!breed [user]Bob[/user] mixed
```

- `monster` must be an identifier in the `monster` category, or one of the two mystery keywords below (valid while at least one monster is registered to roll from).
- The number of pregnancies is uncapped, and repeats of one species are fine. The consent prompt tells the recipient how many they are already carrying.
- **Lock:** one `!breed` per direction per 24 hours, stored on the breeder only as `breed_give_<recipient>`. Being bred by Alice doesn't stop you breeding Alice back. It is checked by the command, by `ValidateInteraction`, and again when consent lands.
- Broken parts never block `!breed`; they only add flavor. See [Break-and-Rest](Break-and-Rest.md).

### Gestation and brood size

`BreedProcessor.ResolveGestationAndBroodRange` is authoritative. A monster identifier's own `gestationDays`, `broodSizeMin` and `broodSizeMax` win; otherwise the first matching category in `BreedProcessor.CategoryDefaults` applies; otherwise one day and one child. Gestation is capped at 7 days. A species that always has one child has a 1% chance of twins.

`!identifier` / `!whatis` shows the gestation and brood range for any monster, using the same resolver without rolling anything.

### Mystery keywords (added 2026-07, feedback 6a51d2fa)

- **`random`** — one species is rolled for the whole brood, uniformly over the `monster` category. Gestation and brood size follow that species. `Pregnancy.MonsterType` holds the real species and `MysteryKind` is `"random"`.
- **`mixed`** — a host species is rolled for gestation and brood size only, then each child rolls its own species. `MonsterType` and `MysteryKind` are both `"mixed"`, and `Pregnancy.Children` holds a species and category snapshot per child.

The roll happens at breed time, but everything shown before the birth masks it (`???`), so the birth announcement is the reveal. In the global `MonsterStats`, `random` counts under the rolled species as usual, while `mixed` counts one pregnancy per distinct species or category in the litter and one offspring per child at birth. Neither keyword gets a counter of its own.

## `!birth`

```
!birth            → in a channel: give birth to your ready pregnancy
!birth {index}    → give birth to one of several ready pregnancies
!birth all        → give birth to everything that is ready
!birth            → in a private message: list your pregnancies and how long each has left
```

Only the carrier can give birth, and only once `ReadyAt` has passed. With exactly one ready pregnancy, bare `!birth` uses it. With several, the numbered list is sent privately and the channel is told to pick. Numbers count only the ready ones, ordered by `ConceivedAt`.

Each birth:

- removes the pregnancy and adds a line to the carrier's `lists["offspring"]`, stamped with `[record: {ObjectId}]`;
- writes the `BirthRecord` that stamp points at, which is what new readers should use (see [Discovery](Discovery.md));
- raises the carrier's `birth` count by one per pregnancy, and the global `MonsterStats` offspring counters;
- posts the announcement in the channel, with the carrier's own `!seteicon birth` icon if set.

## Persistence

`Profile.pregnancies` is a list of `Pregnancy`. That class, `BroodChild`, and the identifier overrides are all in `Model/ChateauDB.cs`, which is the schema documentation. `Pregnancy.Categories` is a snapshot of the species' categories at breed time, so later catalog edits don't change an existing pregnancy's statistics.

## Differences from the original spec

- No NPC is created, and there is no `name=` or `description=` syntax.
- No status-effect contributor: a pregnancy isn't mentioned in other interactions. Private `!birth` is the status readout, in place of the proposed `!pregnancies` command.
- The lock is per direction and sits on the breeder only. The original was a mirrored pair lock.
- Broken parts add flavor and never block.

## Files

- `FChatDicebot/InteractionProcessors/Commitment/BreedProcessor.cs`
- `FChatDicebot/BotCommands/ChateauBreed.cs`, `ChateauBirth.cs`
- `FChatDicebot/Model/ChateauDB.cs`
- `FChatDicebot.Tests/Unit/Breedprocessortests.cs`, `Chateaubirthtests.cs`
