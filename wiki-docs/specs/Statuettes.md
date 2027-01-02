# Statuettes

**Status:** Implemented.

Every resident carries one little stone statuette of themself, and can give it to someone with
`!givestatuette`. It stays in that resident's collection for good.

Depends on [Collectibles](Infrastructure/Collectibles.md) for storage and listing. The exchange itself is
`KeepsakeProcessor`, shared with [Clothing](Clothing.md), [Portraits](Portraits.md),
[Autographs](Autographs.md), [Sheddings](Sheddings.md) and [Used-Tissues](Used-Tissues.md).

## Rules

- **One at a time.** Nothing is stored while a resident carries theirs. Giving it stamps
  `StatuetteCarry.TimerKey` on the giver, ending at the next January 1 (UTC), and they carry one
  whenever that timer isn't running. So everyone starts with one, no one can carry two, and the yearly
  refill needs no job to run.
- **Getting another sooner.** A duty or random event reward with the `collectible` key `statuette`
  clears the timer. A resident still carrying theirs is given nothing. A poverty curse doesn't take it
  and an employer gets no cut.
- **It's a commitment interaction**, unlike the other keepsakes, since a resident has to work to get another.
- **It can't be asked for.** There is no `!statuette`. `StatuetteProcessor` is registered under the
  giving verb only, so `!pledge` can promise one but not promise to ask for one.
- **It can't be passed on.** `Statuette.IsTransferable` is false, and `!pay` answers with the section's
  `PayerRefusal`. A bill gets `BillerRefusal` whether or not the other resident holds any, so that it
  says nothing about them.
- **Who holds them is private.** `CollectionSection.CountIsPrivate` keeps statuettes out of `!bank` and
  `!dossier`.
- **One offer at a time.** An unanswered offer holds the statuette: a second `!givestatuette` is refused
  until the first is answered, lapses, or is taken back with `!oops` (`KeepsakeProcessor.CheckOpenOffers`).
  Nothing extra is stored, since the waiting request is the hold.
- It keeps the species and outfit its giver had that day (`Likeness`, shared with portraits). The same
  two residents can exchange another later.
- A resident's own `!collection` ends by saying whether they still carry theirs, unless it was narrowed
  to something else.

## The artist duty

`scripts/add-statuette-duty.js` adds `SculptorsModel` for the `artist` job. Two things keep it rare, both in
`BotCommands/Support/DutyPicker.cs`:

- `Duty.oneIn` makes a duty come up one time in that many, before the ordinary duties share the rest.
- A duty that pays a statuette is only offered to a resident who has none to give.

No random event pays one yet. The Random Event Builder can author it.

## Files

| File | What |
|---|---|
| `Model/Statuette.cs`, `Model/Likeness.cs` | the stored class, and what it shares with portraits |
| `StatuetteCarry.cs` | whether a resident carries one, the refill, and the closing `!collection` line |
| `InteractionProcessors/Commitment/StatuetteProcessor.cs` | prompts, refusals and completion text |
| `StatuetteCollectionSection.cs` | the `!collection` display and the `!pay` refusals |
| `BotCommands/Support/DutyPicker.cs`, `DutyRewardSupport.cs` | rare duties, and the reward |
| `FChatDicebot.Tests/Unit/Statuetteprocessortests.cs` | tests |
