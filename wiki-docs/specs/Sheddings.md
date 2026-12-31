# Sheddings

**Status:** Implemented.

Residents can ask for, or offer, something they shed: a feather, a scale, a tuft of fur. It joins the
new holder's collection with its own number.

Depends on [Collectibles](Infrastructure/Collectibles.md) for storage, listing and transfer, and
[Invertible-Role-Interactions](Infrastructure/Invertible-Role-Interactions.md) for the verb pair. The
exchange itself is `KeepsakeProcessor`, shared with [Clothing](Clothing.md),
[Portraits](Portraits.md) and [Autographs](Autographs.md).

## Rules

- `!shedding` makes the one who typed it the holder; `!giveshedding` makes the other resident the
  holder. The resident who didn't type the command consents either way.
- **One from each person per Chateau day, per holder.** `SheddingProcessor.TimerKey` is stamped on
  the holder, so shedding has no limit.
- **The giver's species decides the piece**, as it is when consent is given. Nobody chooses.
- The piece and the species are stored on the item and never change afterwards. The same piece from
  the same person and species shares a row in `!collection`.
- The `!seteicon` icon shown is the giver's, and both verbs share one slot.

## Which piece

`SheddingPiece` holds every piece. A species named in a piece's entry sheds that. Any other goes by
its identifier's categories, the first match in `SheddingPiece.ByCategory`, and a lock of hair if
nothing matches or there is no species. A new species therefore needs no code unless its categories
give it something odd.

A piece's `Key` is stored on items and in authored rewards, so it can't be renamed once used.

## From the Chateau

A duty or random event reward can be a shedding in two ways:

- `shedding` is whatever the [NPC](NPC-Cast.md) named in `npc` sheds, or a random NPC if it is left
  out.
- A piece's key (`feather`) is that piece, from Chateau Contract.

Who can be given one is the same for every collectible, see
[Collectibles](Infrastructure/Collectibles.md#from-the-chateau).

`scripts/convert-shedding-rewards.js` retires the `feathers`, `scales` and `horns` currencies in
favor of sheddings.

## Files

| File | What |
|---|---|
| `SheddingPiece.cs` | every piece, its wording, and which species shed it |
| `Model/Shedding.cs` | the stored class |
| `InteractionProcessors/Involved/SheddingProcessor.cs` | the daily limit, prompts and completion text |
| `SheddingCollectionSection.cs` | the `!collection` and `!pay` display |
| `ChateauCollectible.cs` | what the Chateau can hand out, and to whom |
| `FChatDicebot.Tests/Unit/Sheddingprocessortests.cs`, `Chateaucollectibletests.cs` | tests |
