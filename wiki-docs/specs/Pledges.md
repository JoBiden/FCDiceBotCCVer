# Pledges

**Status:** Implemented.

A pledge is a promise to do something with another resident on a later day. Making one takes no consent. Keeping one runs the ordinary consent flow for whatever was promised. The Chateau keeps score of how reliably a resident keeps their word, and says so publicly every time they make a new pledge.

Commands and usage live in [Command-Reference](../Command-Reference.md#pledges); `!help` is authoritative over both. This page covers the machinery behind them.

## Lifecycle

`Pledge.status` moves once, from `active` to one of three endings. `Pledge.IsActive` is `status == "active"`, and every lookup keys off it.

| Ending | Set by | Outstanding | Other counts |
|--------|--------|-------------|--------------|
| `fulfilled` | The promised interaction completing, on a later Chateau day | −1 | `pledgesfulfilled` +1 |
| `fulfilled` | The same, on the day the pledge was made | −1 | none |
| `released` | `!releasepledge`, by the promised person | −1 | none |
| `abandoned` | `!abandonpledge`, second invocation | −1 | `pledgesabandoned` +1 |

Pledges never expire. An interaction that is declined, or that fails its checks at consent time, leaves the pledge as it was.

## Making a pledge

`PledgeActions.Make` holds the rules:

- Casual interactions can't be pledged, and neither can anything with yourself.
- A resident can have one outstanding pledge of each kind to the same person, whatever the specifics. Paired commands (`!drinkfrom` / `!forcedrink`) are different promises. Records older than this rule may overlap; those settle oldest first.
- Specifics are optional, and accepted where the interaction's own command picks from an identifier category (`ChatBotCommand.IdentifierCategory`). Free text, day counts, amounts and the `!breed` mystery keywords can't be promised ahead. Source drinks and milking accept only drinkable substances.
- Payments are pledged as `pay`, with an optional currency and an optional amount. Nothing is reserved or checked against the pledger's balance. Collectibles can't be named. Billing (`paymentReceive`) can't be pledged.

## Keeping a pledge

Pledges are settled by the act, not by the command that started it. After `ChateauConsent.ResolveOneToOneSeat` has a non-empty completion message, it calls `PledgeSupport.SettleFor`, which settles at most one pledge for each of the two people. No pledge id travels with the interaction.

`PledgeSupport.Keeps` is authoritative for what counts:

- **Same act, same roles.** Either person may start it, provided both end up on the side the pledge put them on. Verbs sharing a processor are compared through `RoleSpec.ResolveActor`. A bill the pledger accepts counts as them paying. A bond counts from either side only when it reads the same from both.
- **Same specifics**, when the pledge named any. An open pledge is kept by any specifics. Collectibles handed over settle only a fully open payment pledge.

`!fulfill` performs no interaction. `PledgeActions.PlanFulfillment` finds the pledge and rewrites the resident's terms, then `ChateauFulfill` runs the interaction's real command with them, so its validation and prompt are the ordinary ones.

The "fulfilling a pledge" small print is appended by `InteractionProcessorBase.PledgeConsentNote`, so it shows on both routes. A processor that overloads `GetConsentWarning` with a typed verb, or a command that composes its own prompt (`!break`), has to call it.

### Honor

A pledge is honored when `fulfilledTime` falls on a later UTC calendar date than `pledgeTime`, not after a full 24 hours: "I'll do it tomorrow morning" is a legitimate promise. Residents are told "Chateau day".

### Partial payments

`Pledge.amount` is what was promised and `Pledge.amountPaid` what has been handed over; `AmountOwed` is the difference. A smaller payment in the pledged currency lowers what is owed, and the pledge is fulfilled when nothing is left. The day of the final payment decides honor.

## Honor accounting

`pledgesactive`, `pledgesfulfilled` and `pledgesabandoned` are `Profile.counts` keys because they feed title ladders (`ChateauSystemTitles.cs`). `pledgesactive` is recounted from the records on every change (`PledgeSupport.SyncOutstandingCount`), which also repairs profiles whose count drifted while fulfillment did not lower it.

`PledgeActions.ReputationRemark` picks the remark on a new pledge. Its bands are ordered and fall through, so read it top to bottom.

`!pledge` and `!abandonpledge` call `ChateauSystemTitles.CheckAndGrantTitles` themselves. The count sweep otherwise runs only on the consent path, where a title from pledging would be announced on top of some later, unrelated interaction.

### The abandon confirmation

`!abandonpledge` warns first and completes on the second invocation. The warning is recorded on `Pledge.abandonWarned`, deliberately **not** as a status, so a pledge mid-confirmation is an ordinary active pledge that can still be seen and kept.

## Reminders

`PledgeReminderEffect` is an `IPostInteractionEffect`, so it runs on one-to-one interactions of every tier. Each party rolls at most once, for their own pledges, starting the Chateau day after one was made. The chances are the constants on the class: higher when the interaction is of the pledged kind or with the promised person. The pledge being kept by the interaction is never the one brought up.

## Readouts

- `!pledges` lists active pledges both ways, with specifics.
- `!dossier` has a one-line count of outstanding, kept and abandoned, hidden for residents who never pledged.
- `!statistics` has lifetime totals across the Chateau, hidden until someone has pledged.

Both counts come from the `Pledges` collection, where "kept" means honored.

## Message order

One consent can produce: the interaction text, status effects, reminders and custom eicon on one line, then the rate-limit note, the fulfillment line and any titles, each after a blank line. `PledgeReworkTests.EverythingAtOnce_ReadsInOrder` pins the whole composition.

## Files

| Piece | File |
|-------|------|
| Matching, settling, counts | `PledgeSupport.cs` |
| Command decisions | `PledgeActions.cs` |
| Resident-facing text | `PledgeText.cs`, plus `GetPromisePhrase` on each processor whose verb and name need more than "feed Bob" |
| Commands | `BotCommands/ChateauPledge.cs`, `ChateauPledges.cs`, `ChateauFulfill.cs`, `ChateauAbandonPledge.cs`, `ChateauReleasePledge.cs` |
| Reminders | `InteractionProcessors/StatusEffectContributors/PledgeReminderEffect.cs` |
| Model | `Model/ChateauDB.cs` (`Pledge`) |
| Tests | `FChatDicebot.Tests/Integration/Pledgereworktests.cs`, `Pledgeflowtests.cs`, `Unit/Pledgedatabasetests.cs`, `Unit/Pledgecommandtexttests.cs` |
