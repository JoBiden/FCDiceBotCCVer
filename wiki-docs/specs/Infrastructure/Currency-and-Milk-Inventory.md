# Milk Inventory + Bottle Currency

Infrastructure for [`!milk`](../Milk.md): a per-profile milk inventory and the corruption-tag thresholds. It also introduced `!sell`, its price table and a side bottle-currency, all since removed.

**Status:** Implemented; selling removed 2026-12-30. Denomination conversion between copper/silver/gold was explicitly deferred — see [Deferred](#deferred) below.

> **As shipped since [Collectibles](Collectibles.md):** the store described below is now
> `Profile.collectibles`, a polymorphic `List<Collectible>`, and `MilkBottle` is one subclass of it.
> `sourceName` / `milkedAt` are `subjectName` / `acquiredAt` on the base class, `SetMilkInventory` is
> `SetCollectibles`, and `ClaimBottleSerials` is `ClaimCollectibleSerials` (the stored counter `_id`
> is still `bottleSerial`, deliberately). Behavior is unchanged; the field names below are historical.

> **Note:** This document is named `Currency-and-Milk-Inventory.md` for historical reasons (it was originally a broader currency-overhaul spec). The scope that landed is the milk inventory, plus the selling system noted below. The denomination-conversion ambitions of the original spec are intentionally unshipped.

## Profile additions

```csharp
public List<MilkBottle> milkInventory { get; set; } = new List<MilkBottle>();
```

`MilkBottle` (one entry per milking session — not aggregated):

```csharp
public class MilkBottle
{
    public string substance;        // identifier from substance/vice catalog
    public string sourceName;       // recipient's userName at milking time
    public DateTime milkedAt;       // for newest-first ordering
    public int quantity;            // bottles produced in one milking (>=1)
    public string corruptionTag;    // "corrupt", "purified", or null
}
```

Different milking sessions of the same `(substance, sourceName)` stay as separate entries so each retains its own `milkedAt` and `corruptionTag`.

> **Superseded 2026-07-29 by [Bottle-Consumption-And-Transfer](../Bottle-Consumption-And-Transfer.md).** This document originally stated that bottles cannot be transferred between residents. They can now, through `!pay`. That later feature also adds a permanent `serial` and an `emptiedAt` to `MilkBottle`, splits aggregated `quantity > 1` entries into one entry per physical bottle, and adds `!bottles` and `!drink`. Read this document for the original inventory and pricing model; read that one for the current shape.

There is **no `emptyBottles` field** on `Profile`. The original spec proposed one as a precondition for `!milk`; that gate was dropped before merge. The Chateau always provides the empty bottles needed to milk.

## Currency model

The existing `currencies` dict on `Profile` (a `Dictionary<string, int>`) stays exactly as it was — separate per-denomination buckets for copper, silver, gold, tokens, etc. The original spec called for unified copper-only storage with display-time denomination decomposition; that path was abandoned during implementation. Copper, silver, and gold remain independent currencies that **do not auto-convert**.

## Selling, removed

`!sell` shipped with this document: a tiered copper price per bottle, corruption multipliers, and one `bottle` currency per bottle sold. The owner removed it on 2026-12-30 because putting a price on bottles cheapened them and complicated the collection readout. The command, the prices and the currency constants are gone from the code. Balances already in `currencies["bottle"]` were left alone; nothing grants or spends them.

## Corruption tags

`ChateauCurrency.GetCorruptionTagForValue` turns a resident's corruption into the tag a bottle carries (`"corrupt"`, `"purified"` or null), using `CorruptionTagThreshold`. `!milk` applies it when the bottle is made.

## Tests

- [`Chateaucurrencytests.cs`](../../../FChatDicebot.Tests/Unit/Chateaucurrencytests.cs): threshold bands for tag assignment.

## Deferred

The original spec proposed several adjacent features that were explicitly deferred during implementation. They remain candidates for separate future work:

- **Unified copper-only storage.** Internal storage was to be a single `int64` per profile with silver/gold as display denominations only. Per user direction (2026-05-18), currencies do not translate in the back end — copper/silver/gold remain independent.
- **Denomination shorthand parsing in `!pay`.** Originally `!pay [user]X[/user] 1g 50s` would parse to a single copper amount. `!pay` retains its existing single-currency-name syntax.
- **Currency display decomposition.** Showing `12345 copper` as `"1g 23s 45c"`. Players see currencies as separate dict entries via `!bank` exactly as before.
- **A `!convert`-style command.** Manual exchange between denominations was acknowledged as a future, separate command.
- **In-game empty-bottle purchase fallback.** The original spec mentioned a "5 silver per empty bottle" fallback at the Chateau supplies. Moot now that empties aren't a precondition.

## Files

- [`FChatDicebot/Model/MilkBottle.cs`](../../../FChatDicebot/Model/MilkBottle.cs) *(new)*
- [`FChatDicebot/Model/ChateauDB.cs`](../../../FChatDicebot/Model/ChateauDB.cs) *(added `milkInventory` to `Profile`)*
- [`FChatDicebot/ChateauCurrency.cs`](../../../FChatDicebot/ChateauCurrency.cs) *(new — thresholds, constants)*
- [`FChatDicebot.Tests/Unit/Chateaucurrencytests.cs`](../../../FChatDicebot.Tests/Unit/Chateaucurrencytests.cs) *(new)*
