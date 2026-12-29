# `!break` + `!rest`

Break a part of the recipient so it can't be used for several days. `!rest` heals a day faster at the cost of a day's work.

**Status:** Implemented.
**Investment level:** Consequence
**Reversal:** `!rest`; breaks also heal by one level per day on their own.
**Depends on:** [Status-Effect-Hook](Infrastructure/Status-Effect-Hook.md)

## Breakable parts

A part is breakable when its entry in the `Identifiers` collection carries the category `"break"`. The tag means "will block something if broken", so the tagged set is curated to parts that drive a mechanic. `!category break` lists the live set. Tagging a new part needs no code change unless it should also block something, in which case the tables in `BreakStatusContributor` or `SubstanceBodyparts` grow.

## `!break`

```
!break [user]Bob[/user] {part} {days?}
```

`days` defaults to 3 and is clamped to 1..30 (`BreakProcessor.DefaultDays` / `MinDays` / `MaxDays`). When the clamp changes the number, the consent prompt says so in a `[sub]` note.

Rejected when:

- the recipient isn't registered, or `part` isn't a break-tagged identifier;
- the recipient already has that part broken for as long or longer (`Severity >= requested days`). The initiator is told privately. If a longer break lands while the request is waiting, `ApplyBreak` keeps the longer of the two at consent time;
- the initiator's cooldown for that part and recipient is still running: 7 days, stored on the initiator as `break_{part}_{recipient}`.

The requested number of days travels in `Interaction.extraParameters`; `Interaction.identifier` holds the part.

On consent, a `BreakInstance` (`Model/BreakInstance.cs`) is written to the recipient's `lists["breaks"]`. `Severity` is the number of days left.

## Daily healing

Lazy, on read: `BreakInstance.LoadAllWithTick` lowers each `Severity` by the number of day boundaries since `LastTickedAt` and drops anything that reaches 0. There is no scheduled job.

## `!rest`

```
!rest           → heal every active break by one extra level
!rest {part}    → heal one named break by one extra level
```

A self-command with no consent flow (`ChateauRest.ExecuteRest`). It needs at least one active break, and is refused if you have already worked or rested today. Using it sets `rest_used` and the ordinary `work` timer until the next day boundary, so the cost is that day's `!work`.

## Effect on other interactions

`BreakStatusContributor` covers the fixed tables; `SubstanceBodyparts` and `TrainProcessor.RequiredPartsForTraining` cover the interactions whose required part depends on what was typed. Blocks come from `ValidateInteraction`, which always runs when the target consents: nothing happens, the request is cleared, and the person who consented gets the reason privately, in the shape "{name}'s {parts} is/are too broken for {verb}." In a group, only the blocked seat is dropped. Commands that also validate up front (`!milk`, `!climax`, `!drinkfrom` and a few others) refuse before the prompt is posted and tell the initiator privately.

**Blocked by a fixed part list**

| Interaction | Whose break | Parts |
|---|---|---|
| `!kiss`, `!feed` | recipient | mouth, tongue |
| `!cuddle` | recipient | body, torso, arm |
| `!handhold` | recipient | hand |
| `!spank` | recipient | ass, body, torso |
| `!bully` | initiator | body, torso |
| `!climax` | initiator | dick, ball, pussy, ass |
| `!climaxfor` | recipient | dick, ball, pussy, ass |

**Blocked by what was typed**

- `!golden {part}` — the named part, on the recipient.
- `!milk`, `!drinkfrom`, `!forcedrink` — the source's part that produces the substance: milk needs breast; saliva needs mouth and tongue; golden, pre and cum need dick, ball and pussy. Any broken member blocks. Other substances aren't gated.
- `!train {training}` — the parts that training uses, on **either** party. Obedience has none.

`!mark` takes a bodypart but is not gated.

**Flavor only**

- `!breed` is never blocked. If the recipient has a broken pussy, ass, dick or ball, the completion message adds "...who knows how, with {name}'s {parts} in the state it's/they're in."
- Anything else that goes ahead adds "...{name}'s {parts} is/are still sore from earlier.", listing every active break on the recipient whether or not it is relevant. It appears on completion only.
- A broken nose silences scents: `OdorizeStatusContributor` contributes nothing for that resident, and their scent layers don't tick down.

**No effect at all** — `BreakStatusContributor.UntouchedInteractions` is the list: break itself, and the transformations and paperwork where a sore part has no bearing (consume, petrify, plant, corrupt, purify, bond, objectify, entitle, employ, monsterize, rename, dressup).

## Known gaps

- **The climax rows look reversed.** `!climax` makes the *recipient* climax and `!climaxfor` the *initiator* (`ClimaxforProcessor.ClimaxRoles`), so with another resident the table above stops the helper instead of the resident whose part is broken. The `chastity` curse has it the right way round. `Breakstatuscontributortests` pins the current behavior, so a fix changes both.

## Differences from the original spec

- Block reasons are private. The original design posted them in the channel.
- `!rest` reuses the ordinary `work` timer in place of separate `work_used_today` / `work_blocked` keys.
- `!breed` flavor and the "still sore" line cover the recipient only, not both parties.
- `!mark` was left ungated, and `!drinkfrom` / `!forcedrink` joined the substance rule when they shipped.

## Files

- `FChatDicebot/Model/BreakInstance.cs`
- `FChatDicebot/InteractionProcessors/Consequence/BreakProcessor.cs`
- `FChatDicebot/InteractionProcessors/StatusEffectContributors/BreakStatusContributor.cs`
- `FChatDicebot/InteractionProcessors/SubstanceBodyparts.cs`
- `FChatDicebot/BotCommands/ChateauBreak.cs`, `ChateauRest.cs`
- `FChatDicebot.Tests/Unit/Breakprocessortests.cs`, `Breakautohealtests.cs`, `Breakstatuscontributortests.cs`, `Chateauresttests.cs`
