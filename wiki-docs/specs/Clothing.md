# Clothing

**Status:** Implemented.

Residents can ask for, or offer, an article of clothing: panties, a bra, socks, shoes or a hat. It
joins the new holder's collection with its own number and the name of whoever it came from.

Depends on [Collectibles](Infrastructure/Collectibles.md) for storage, listing and transfer, and
[Invertible-Role-Interactions](Infrastructure/Invertible-Role-Interactions.md) for the verb pairs.

## Commands

Each article has an asking verb and an offering verb, listed by `ClothingKind.All`. Asking makes
the one who typed it the holder; offering makes the other resident the holder. The resident who
didn't type the command consents either way.

## Rules

- **One of each article a day, per giver.** The limit follows from getting dressed: a resident has
  one of each to part with per Chateau day, whether asked or offering, and whoever receives it.
  `ClothingKind.GivenTimerKey` is stamped on the giver and ends with the day.
- **Collecting has no limit.**
- The limit is checked when the command is typed, when consent is given, and again as the item is
  made, since two requests can wait on the same giver at once. Only one of them goes through.
- Passing on someone else's article with `!pay` doesn't count as giving away your own.
- The `!seteicon` icon shown is the giver's, and both verbs of a pair share one slot.

## Payment words

`!pay` looks for a collection word before a currency, so an article's words must not also name a
currency. `scripts/convert-hats-rewards.js` retires the old `hats` currency.

## From the Chateau

Duties and random events can hand out an article too, one at a time and only to a resident who
holds none of that kind. Its original owner is `ChateauCollectible.OwnerName`. A reward can name an
[NPC](NPC-Cast.md) instead, and then only a resident who holds that kind from that NPC is
passed over. It doesn't count as
anyone giving theirs away, a poverty curse takes it from a duty's pay, and an employer gets no cut.

## Outfit titles

Giving away a set within one Chateau day earns its title, whoever received each piece. The sets are
`ChateauSystemTitles.OutfitTitles`. Each is granted as soon as its own set is complete, so giving
away everything earns them all. The check reads the giver's daily timers, so nothing extra is
stored.

## Adding an article

1. An entry in `ClothingKind`, including its place in `All`.
2. A `Clothing` subclass in `Model/Clothing.cs`, added to `[BsonKnownTypes]` on `Collectible`.
3. Two command classes. The command loader only takes direct subclasses of `ChatBotCommand`, so
   these can't share a base class; `ClothingCommandSupport` holds their help text.
4. A `ClothingCollectionSection` line in `CollectionSections`.
5. Its two verbs in `InteractionEiconSupport`.

The "Hat and All" title asks for every kind, so a new article makes it harder to earn.

## Files

| File | What |
|---|---|
| `ClothingKind.cs` | each article's verbs, wording, payment words and daily limit |
| `Model/Clothing.cs` | the stored classes |
| `InteractionProcessors/Involved/KeepsakeProcessor.cs`, `KeepsakeCommandSupport.cs` | validation, the exchange and command wiring, shared with portraits and autographs |
| `InteractionProcessors/Involved/ClothingProcessor.cs` | the daily limit, prompts and completion text |
| `InteractionProcessors/Involved/ClothingCommandSupport.cs` | shared help text |
| `ChateauCollectible.cs` | the kinds the Chateau can hand out, and who can be given one |
| `BotCommands/Support/DutyRewardSupport.cs` | the reward roll for `!work` and `!volunteer` |
| `ClothingCollectionSection.cs` | the `!collection` and `!pay` display |
| `BotCommands/ChateauSystemTitles.cs` | the outfit titles |
| `FChatDicebot.Tests/Unit/Clothingprocessortests.cs`, `Chateaucollectibletests.cs` | tests |
