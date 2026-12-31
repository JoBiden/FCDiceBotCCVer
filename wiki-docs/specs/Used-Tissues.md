# Used Tissues

**Status:** Implemented.

Residents can ask for, or offer, a used tissue. It joins the new holder's collection with its own
number and always remembers what it was used for.

Depends on [Collectibles](Infrastructure/Collectibles.md) for storage, listing and transfer, and
[Invertible-Role-Interactions](Infrastructure/Invertible-Role-Interactions.md) for the verb pair. The
exchange itself is `KeepsakeProcessor`, shared with [Clothing](Clothing.md),
[Portraits](Portraits.md), [Autographs](Autographs.md) and [Sheddings](Sheddings.md).

## Rules

- `!tissue` makes the one who typed it the holder; `!givetissue` makes the other resident the holder.
  The resident who didn't type the command consents either way.
- **Whoever types the command names the substance**: any identifier in the `substance` category, so a
  new one needs no code. Nothing named means `UsedTissue.DefaultSubstance`. A word that isn't a
  substance is refused, because falling back to the default would ask for the wrong thing.
- **One from each person per Chateau day, per holder**, whatever it was used for.
  `TissueProcessor.TimerKey` is stamped on the holder, so using tissues has no limit.
- **A broken part blocks what it makes**, by the same map as `!milk` (`SubstanceBodyparts`), except
  for saliva: a broken mouth makes more of it, not less.
- A tissue is only a keepsake. It isn't a climax or a milking, can't be drunk, and feeds no vice.
- The `!seteicon` icon shown is that of whoever used it, and both verbs share one slot.
- A pledge can name the substance. It travels as the last part of the interaction's identifier, which
  `PledgeAct` reads for every keepsake.
- Prompts say "still damp with" for the substances in `TissueProcessor.Wet` and "covered in" for the
  rest.

## From the Chateau

A duty or random event reward `tissue` comes from the [NPC](NPC-Cast.md) named in `npc`, or a random
one if it is left out, used on one of their `Profile.tissueSubstances`. An NPC without any gives none.
For who can be given one, see [Collectibles](Infrastructure/Collectibles.md#from-the-chateau).

## Files

| File | What |
|---|---|
| `Model/UsedTissue.cs` | the stored class |
| `InteractionProcessors/Involved/TissueProcessor.cs` | the daily limit, broken parts, prompts and completion text |
| `InteractionProcessors/Involved/TissueCommandSupport.cs` | reading the substance |
| `TissueCollectionSection.cs` | the `!collection` and `!pay` display |
| `ChateauCollectible.cs` | what the Chateau can hand out, and to whom |
| `FChatDicebot.Tests/Unit/Tissueprocessortests.cs`, `Chateaucollectibletests.cs` | tests |
