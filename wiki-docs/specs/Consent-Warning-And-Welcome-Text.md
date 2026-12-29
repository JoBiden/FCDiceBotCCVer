# Consent-Warning & Welcome Text Pass

Three resident-facing text changes that shipped together, and the shared helpers they introduced:

- **B1** — the "under construction" warning was removed from the `!joinchateau` welcome.
- **B2** — the vague "can not be done frequently" boilerplate was replaced with each interaction's actual cooldown: who it binds and how often.
- **B3** — `!corrupt` / `!purify` now disclose that corruption and purity are visible in other interactions and in anything milked from the resident.

**Status:** Implemented. Shipped 2026-06-22.

This page explains the design. The wording itself is owned by the code named below, and house rules for new text are in the [Style-Guide](../Style-Guide.md).

---

## The seriousness block

Commitment and Consequence prompts carry one bold block:

```
[b]This should not be taken lightly. {frequency clause} {implication clause}[/b]
```

`ConsentWarningText.Block` composes it from the clauses a processor passes, in the order given. The prompt ends with the decline reminder ("(or !no)"), which `GetConsentWarning` adds centrally. Processors therefore override **`BuildConsentWarning`**, never `GetConsentWarning`.

### Frequency clauses

The reader is the recipient, so clauses say "you"; when the limit binds the initiator, it names them rather than saying "they". Periods read as "once per day" or "once per week". There is one helper per shape:

| Shape | Helper | Used by |
|---|---|---|
| Binds the recipient | `FrequencyRecipient` | employ, mark, objectify, plant, consume, monsterize, petrify, rename |
| Binds the initiator, per axis or per target | `FrequencyPerAxis` | break, curse, dose, infest, odorize, breed |
| Daily magnitude quota on the initiator | `FrequencyQuota` + `ConsumedClause` | corrupt, purify |

`!bond` writes its own clause, because its cooldown covers declaring any bond, for both people, not just this pair. `FrequencyBoth` exists for a true per-pair limit and nothing uses it today.

An ordinary cooldown starts only on consent, so the prompt can state the rule but has no countdown to show. The quota is the exception: `ConsumedClause` adds how much has already been used today, and is left out when that is zero.

### Implication clauses

Some interactions add a sentence about what the reader is signing up for: break, infest, curse, dose, odorize, monsterize, rename, and the visibility disclosure on corrupt and purify. Each lives in its own processor.

## `CooldownSpec`

`InteractionProcessors/CooldownSpec.cs` replaced two free-text help fields. It records the kind (cooldown or magnitude quota), who it binds, the period in days, an optional scope such as "vice", and the quota size. It is declared on the **processor**, and both the consent warning and the command's `!help` cooldown fields are generated from it, so they can't disagree. System commands without a processor (`!work`, `!rest`, `!wash`…) keep their own text.

`GetConsentWarning` on the processor is the only place a consent prompt is composed; commands call it rather than building a prompt inline.

## Corruption visibility (B3)

- Shown on the consent prompt and in the `!corrupt` / `!purify` help text, not on the completion message.
- Says only that it is visible. The threshold and bands are deliberately not mentioned.
- Speaks of whichever direction the request moves the recipient, corruption or purity. The effective verb is resolved before the prompt is built.
- Promises no mechanical consequence, because milked product and flavor are the only places it shows.

## Changes since

- `!breed` and `!milk` locks became per direction on 2026-06-28 and bind only the initiator. They were specced as binding both parties.
- The decline reminder was added later, and with it the `BuildConsentWarning` / `GetConsentWarning` split.

## Files

- `FChatDicebot/InteractionProcessors/ConsentWarningText.cs`, `CooldownSpec.cs`
- `FChatDicebot/InteractionProcessors/InteractionProcessorBase.cs` — `GetConsentWarning`, `BuildConsentWarning`
- `FChatDicebot/BotCommands/Base/ChatBotCommand.cs` — help fields generated from the spec
- `FChatDicebot/Database/Chateaudatabase.cs` — welcome text
- `FChatDicebot.Tests/Unit/ConsentWarningTextTests.cs`
