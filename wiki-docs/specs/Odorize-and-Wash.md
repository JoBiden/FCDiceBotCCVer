# `!odorize` + `!wash`

Saturate the recipient with a scent that gets noticed in later interactions and fades by being mentioned, not by time. `!wash` removes one layer of one scent per day.

**Status:** Implemented.
**Investment level:** Consequence
**Reversal:** `!wash` (one layer per day; the slow pace is the cost).
**Depends on:** [Status-Effect-Hook](Infrastructure/Status-Effect-Hook.md)

## `!odorize`

```
!odorize [user]Bob[/user] {scent}
```

`scent` must be an identifier in the `scent` category. The same scent can be applied again: it adds a layer, up to `MaxLayers` (5), and resets the mentions to `Layers * MentionsPerLayer` (3 each). Different scents sit side by side.

Cooldown: 7 days on the initiator per scent and recipient, stored as `odorize_{scent}_{recipient}`. It is per initiator, so different residents can stack the same scent on one person.

Layers are stored as `ScentLayer` (`Model/ScentLayer.cs`) in the recipient's `lists["scents"]`. `AppliedBy` holds the most recent applier's display name.

## How scents show up

`OdorizeStatusContributor` adds a line per scent to other interactions that involve the scented resident. The wording depends on the layer count and lives in `ScentText.ScentPhrase`, from "lingers faintly on" at one layer to filling the room at five.

- **Consent prompts** that include status lines (break, curse, dose, infest) show it without using up a mention.
- **Completion messages** show it and then spend one mention. When the remaining mentions drop to what the next layer down is worth, the scent loses a layer; at zero it is gone.
- Every scent on the resident is shown and spent independently, so a heavily scented resident in many interactions sheds them quickly.
- Only the interaction's subject is read (`SymmetricInvocation => false`): normally the recipient, or whoever the interaction is about for verb pairs using `RoleSpec`.
- `!odorize` itself shows no existing scents.
- A resident with a broken nose shows no scent lines, and nothing is spent. See [Break-and-Rest](Break-and-Rest.md).

## `!wash`

```
!wash {scent}    → remove one layer of that scent
!wash            → remove one layer of the scent with the most layers
```

A self-command with no consent flow (`ChateauWash.ExecuteWash`), usable once per day (`wash_used`, until the next day boundary). Remaining mentions are capped to what the new layer count is worth, so washing never makes a nearly faded scent last longer. The reply says how many layers remain.

## Differences from the original spec

- One subject per interaction contributes, not both parties.
- Consent prompts don't spend mentions.
- Descriptor wording moved into `ScentText` and was rewritten.
- `!wash` caps the remaining mentions where the original design reset them.

## Files

- `FChatDicebot/Model/ScentLayer.cs`
- `FChatDicebot/InteractionProcessors/Consequence/OdorizeProcessor.cs`
- `FChatDicebot/InteractionProcessors/StatusEffectContributors/OdorizeStatusContributor.cs`
- `FChatDicebot/BotCommands/ChateauOdorize.cs`, `ChateauWash.cs`
- `FChatDicebot/Model/ScentText.cs` — shared scent wording
- `FChatDicebot.Tests/Unit/Odorizeprocessortests.cs`, `Odorizestatuscontributortests.cs`, `Chateauwashtests.cs`, `Scenttexttests.cs`
