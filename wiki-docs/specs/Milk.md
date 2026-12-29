# `!milk`

Milk a substance out of the recipient. Produces numbered bottles in the initiator's collection, which can be kept, drunk with `!drink`, passed on with `!pay`, or sold with `!sell`.

**Status:** Implemented.
**Investment level:** Involved.
**Reversal:** none.
**Depends on:** [Collectibles](Infrastructure/Collectibles.md), [Currency-and-Milk-Inventory](Infrastructure/Currency-and-Milk-Inventory.md) (pricing and the bottle currency), [Status-Effect-Hook](Infrastructure/Status-Effect-Hook.md).

## Command syntax

```
!milk [user]Bob[/user] {substance}
```

## Validation

- The recipient must be registered.
- `substance` must be drinkable: an identifier in the `substance` or `vice` category, resolved by `SubstanceBodyparts.ResolveDrinkable`.
- **Daily lock, per direction.** The milker can draw from a given resident once per day, whatever the substance. The lock is `milk_give_<source>` on the milker only, until the next day boundary, so the milked resident can still milk them back. `SourceDrawLock` owns it and shares it with `!drinkfrom` / `!forcedrink`: any of the three spends the day for that drinker and source, and the refusal names the verb that spent it. See [Drink-From-Source](Drink-From-Source.md).
- **Broken parts.** `SubstanceBodyparts.CheckBreakBlock` refuses when the part that produces the substance is broken; see [Break-and-Rest](Break-and-Rest.md). Curses and other blockers arrive through the base-class status-effect check.
- Self-target is allowed, through the shortcut below.

The initiator needs no empty bottles. The Chateau provides them.

## Self-milk shortcut

`ChateauMilk` handles a self-target directly, with no consent flow. The Chateau buys the bottle on the spot: 1 copper and 1 `bottle` currency, and no bottle joins the collection. The daily lock still applies. `MilkProcessor` rejects self-targets, so a stray one can't produce a self-sourced bottle.

## Processor logic (`MilkProcessor`)

1. Check the lock again. If another draw landed while this request was waiting, nothing is produced and nothing is posted.
2. Roll 1 to 3 bottles (`ChateauCurrency.MilkRollMin` / `MilkRollMax`).
3. Take the corruption tag from the recipient's current corruption: `corrupt`, `purified`, or none (`ChateauCurrency.GetCorruptionTagForValue`).
4. Reserve a block of serials in one call (`ClaimCollectibleSerials`) and add one `MilkBottle` per bottle to the initiator's `collectibles`, each with its own serial, `quantity = 1`, and the recipient's `userName` as `subjectName`.
5. Stamp the lock on the initiator.
6. Write the produced quantity into the interaction's identifier as `substance|quantity`, so the completion message and the history record both carry the real number.
7. Save the interaction and both profiles, then raise `milkgive` for the initiator and `milktake` for the recipient.

The consent prompt and completion message mention a corrupt or purified recipient. The wording is in `MilkProcessor.BuildConsentWarning` and `GetCompletionMessage`.

`!milk` registers no status-effect contributor of its own.

## Differences from the original spec

- **Empty bottles are not a precondition.** The original design required one and seeded new profiles with five.
- **The bottle currency lives in the ordinary `currencies` dictionary.** `!sell` and the self-milk shortcut credit it; `!milk` never does.
- **Self-target is allowed** through the self-sale shortcut.
- **The lock is per direction.** It first shipped as a mirrored pair lock (`milk_pair_…`) and changed 2026-06-28.
- **One entry per bottle.** It first shipped as one entry per milking with a count, which can't carry a serial. See [Bottle-Consumption-And-Transfer](Bottle-Consumption-And-Transfer.md).

## Files

- [`FChatDicebot/Model/MilkBottle.cs`](../../FChatDicebot/Model/MilkBottle.cs)
- [`FChatDicebot/ChateauCurrency.cs`](../../FChatDicebot/ChateauCurrency.cs)
- [`FChatDicebot/InteractionProcessors/Involved/MilkProcessor.cs`](../../FChatDicebot/InteractionProcessors/Involved/MilkProcessor.cs)
- [`FChatDicebot/InteractionProcessors/SourceDrawLock.cs`](../../FChatDicebot/InteractionProcessors/SourceDrawLock.cs), [`SubstanceBodyparts.cs`](../../FChatDicebot/InteractionProcessors/SubstanceBodyparts.cs)
- [`FChatDicebot/BotCommands/ChateauMilk.cs`](../../FChatDicebot/BotCommands/ChateauMilk.cs), [`ChateauSell.cs`](../../FChatDicebot/BotCommands/ChateauSell.cs)
- [`FChatDicebot.Tests/Unit/Milkprocessortests.cs`](../../FChatDicebot.Tests/Unit/Milkprocessortests.cs), [`Chateaucurrencytests.cs`](../../FChatDicebot.Tests/Unit/Chateaucurrencytests.cs), [`Chateauselltests.cs`](../../FChatDicebot.Tests/Unit/Chateauselltests.cs)
