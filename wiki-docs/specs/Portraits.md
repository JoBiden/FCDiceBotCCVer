# Portraits

**Status:** Implemented.

Residents can ask for, or offer, a portrait. Chroma, one of the Chateau's NPCs, paints the sitter as
they are at that moment, and the painting joins the new holder's collection with its own number.

Depends on [Collectibles](Infrastructure/Collectibles.md) for storage, listing and transfer, and
[Invertible-Role-Interactions](Infrastructure/Invertible-Role-Interactions.md) for the verb pair. The
exchange itself is `KeepsakeProcessor`, shared with [Clothing](Clothing.md).

## Rules

- `!portrait` makes the one who typed it the holder; `!giveportrait` makes the other resident the
  holder. The resident who didn't type the command consents either way.
- **One of each person every seven days, per holder.** `PortraitProcessor.TimerKey` is stamped on the
  holder, so posing has no limit. It is checked when the command is typed, at consent, and again as
  the portrait is made.
- Species and outfit are stored as display text and never change afterwards. Whichever one the
  sitter hasn't got is left out of the wording.
- The `!seteicon` icon shown is the sitter's, and both verbs share one slot.

## The cast

The Chateau's own characters are registered profiles marked `Profile.isNpc`, added by
`scripts/register-npcs.js`. Each has a real F-List profile, created by the owner, so no resident can
ever take the name. Their species, outfit, eicons and display name work like anyone else's, so
nothing that names or shows a resident treats them differently.

## From the Chateau

A duty or random event reward can be a portrait. It names one NPC by their profile in `npc`, or
leaves it out for a random one. It only goes to a resident without a portrait of that NPC, so the
whole cast can be collected. `ChateauCollectible.Find` decides, for clothing too.

## Files

| File | What |
|---|---|
| `Model/Portrait.cs` | the stored class |
| `InteractionProcessors/Involved/PortraitProcessor.cs` | the weekly limit, prompts and completion text |
| `InteractionProcessors/Involved/KeepsakeProcessor.cs`, `KeepsakeCommandSupport.cs` | the shared exchange and command wiring |
| `PortraitCollectionSection.cs` | the `!collection` and `!pay` display |
| `ChateauCollectible.cs` | what the Chateau can hand out, and to whom |
| `FChatDicebot.Tests/Unit/Portraitprocessortests.cs`, `Chateaucollectibletests.cs` | tests |
