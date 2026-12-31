# Autographs

**Status:** Implemented.

Residents can ask for, or offer, an autograph: a signature, with a line of the signer's own if they
like. It joins the new holder's collection with its own number.

Depends on [Collectibles](Infrastructure/Collectibles.md) for storage, listing and transfer, and
[Invertible-Role-Interactions](Infrastructure/Invertible-Role-Interactions.md) for the verb pair. The
exchange itself is `KeepsakeProcessor`, shared with [Clothing](Clothing.md) and
[Portraits](Portraits.md).

## Rules

- `!autograph` makes the one who typed it the holder; `!giveautograph` makes the other resident the
  holder.
- Asked for one, a resident answers with `!consent` for just a signature, or `!sign` with a line.
  `!sign` is a consent, and runs the same code as `!consent` from there. Without a name it answers the
  only autograph request waiting.
- The line goes in quotes, bbcode allowed, up to `AutographProcessor.MaxLineLength` characters. Text
  outside quotes is refused, because signing without it would use up the day's autograph.
- **One from each person per Chateau day, per holder.** `AutographProcessor.TimerKey` is stamped on
  the holder, so signing has no limit.
- The asker doesn't see the line before it is signed. An offered line shows in the consent prompt.
- The line never changes afterwards. Matching lines from one person share a row in `!collection`.
- The `!seteicon` icon shown is the signer's, and both verbs share one slot.

The line travels on the interaction's identifier, after the number: see
`KeepsakeProcessor.ComposeIdentifier`.

## From the Chateau

A duty or random event reward can be an autograph from one of the [NPCs](NPC-Cast.md), or from a
random one if `npc` is left out. It carries one of that NPC's own lines, picked at random. For who
can be given one, see [Collectibles](Infrastructure/Collectibles.md#from-the-chateau).

## Files

| File | What |
|---|---|
| `Model/Autograph.cs` | the stored class, and the pick of an NPC's line |
| `InteractionProcessors/Involved/AutographProcessor.cs` | the daily limit, prompts and completion text |
| `InteractionProcessors/Involved/AutographCommandSupport.cs` | reading the line, and finding the request `!sign` answers |
| `AutographCollectionSection.cs` | the `!collection` and `!pay` display |
| `FChatDicebot.Tests/Unit/Autographprocessortests.cs`, `Chateaucollectibletests.cs` | tests |
