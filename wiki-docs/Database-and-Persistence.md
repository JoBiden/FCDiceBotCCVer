# Database and Persistence

FCDiceBot uses a dual-storage system combining MongoDB for Chateau data and JSON files for the legacy dicebot state.

Schemas below are illustrative; the model classes in `FChatDicebot/Model/ChateauDB.cs` are authoritative. When you add or change a field, update the matching section here.

## Storage Architecture

```
┌─────────────────────────────────────────────────────────┐
│                    FCDiceBot Data                        │
└───────────────┬─────────────────────┬───────────────────┘
                │                     │
                ▼                     ▼
    ┌─────────────────────┐  ┌──────────────────────┐
    │  MongoDB (Chateau)   │  │  JSON Files (Legacy) │
    │  ChateauDb           │  │  C:\BotData\DiceBot\ │
    └─────────────────────┘  └──────────────────────┘
                │                     │
                ▼                     ▼
      Profiles, interactions,   Account + channel settings,
      pendings, duties,         chip piles,
      identifiers, pledges,     decks, slots,
      feedback, events, ...     coupons, VC orders
```

## MongoDB Storage

### Connection

`BotMain.Run()` calls `MonDB.Initialize("mongodb://localhost:27017", "ChateauDb")` at startup, before anything touches the database. Tests point the same adapter at `ChateauDb_Test` instead (see `FChatDicebot.Tests/TestConfiguration.cs`).

**Implementation:** `FChatDicebot/Database/Chateaudatabase.cs` behind the `IChateauDatabase` interface (`Ichateaudatabase.cs`).

### Collections

The full set, as of mid-2026 (grep `GetCollection<` in `Chateaudatabase.cs` for the current list):

| Collection | Purpose |
|------------|---------|
| `RegisteredProfiles` | One document per resident: counts, characteristics, lists, timers, currencies, titles, pregnancies, collectibles, trainings, job experience, employee earnings |
| `Interactions` | Historical record of every completed interaction |
| `PendingCommands` | Consent workflow — interactions awaiting consent (including group seats) |
| `Duties` | Authored `!work` / `!volunteer` scenarios |
| `PendingDuties` | A started work/volunteer session awaiting the player's `!w N` / `!v N` choice |
| `Identifiers` | The vocabulary interactions draw on (bodyparts, substances, monsters, scents, vices, …) |
| `Pledges` | `!pledge` / `!fulfill` promised-interaction records |
| `Feedback` | `!feedback` submissions (read via admin `!feedbacklist`; the triage pipeline in `scripts/feedback-triage` writes its ledger through `ft.ps1`, never directly) |
| `RandomEvents` | Authored ambient channel events for `!random` / the scheduler (authored via `scripts/random-event-builder`) |
| `ModMessages` | Moderator announcements shown by `!modmessage` |
| `MonsterStats` | Per-monster breeding statistics (pregnancy/offspring counts) |
| `BirthRecords` | One append-only document per completed `!birth`: carrier, sire, species, brood size, date. Read by `!discover offspring` |
| `Counters` | Atomic counters — currently the shared collectible-serial counter (`ClaimCollectibleSerials`). Its stored `_id` is still `bottleSerial`, deliberately: see `ChateauDatabase.CollectibleSerialCounterId` |
| `Commands` | Command metadata documents (aliases/params); legacy, not the source of `!help` (that's the command classes) |
| `SlotsJackpots` | Persistent slots jackpot state |

#### RegisteredProfiles

The `Profile` class is large and grows with features — read `Model/ChateauDB.cs` for the current shape. Core structure:

```json
{
  "userName": "Alice",              // F-Chat handle (may be "[s]old[/s] new" after rename)
  "displayName": "Alice the Great", // what every user-facing string shows
  "counts": { "kiss": 42, "milkgive": 3, "milktake": 1 },
  "characteristics": { "species": "human", "job": "maid", "employer": "Carol" },
  "lists": { "bonds": ["..."], "scents": ["..."] },
  "timers": { "ratelimit_kiss": { "timerStart": "...", "timerEnd": "..." } },
  "currencies": { "copper": 500 },
  "escrow": { },
  "jobExperience": { "maid": 150 },
  "titles": [ { "titleText": "First Kiss", "givenBy": "Chateau", "grantedTime": "..." } ],
  "displayedTitleSlots": [0, 1, -1, -1, -1, -1, -1, -1, -1],
  "pregnancies": [ ],
  "dailyMagnitudes": { },
  "collectibles": [ ],       // polymorphic; every element carries a `_t` discriminator
  "trainings": { },
  "dailyClimaxCounts": { },
  "employeeEarnings": { },
  "preferences": [ { "person": "Bob", "kind": "interaction", "name": "lap", "answer": "yes" } ]  // absent until !preferences is used
}
```

Conventions:
- Simple values go in `characteristics["key"]`, lists in `lists["key"]`, cooldowns in `timers["key"]` (a `CoolDown` with UTC `timerStart`/`timerEnd`).
- Rate-limit timers are keyed `ratelimit_{countLabel}`; per-direction cooldowns use keys like `milk_give_<recipient>`.
- New optional fields use `[BsonIgnoreIfNull]` / defaults so legacy documents need no migration.
- `collectibles` is the exception: it is a `List<Collectible>`, an abstract type, so every element needs a `_t` discriminator and a document without one **will not load**. It replaced the earlier `milkInventory` field. See [Collectibles](#collectibles) below.

#### Collectibles

`Profile.collectibles` holds individually-identified items — the user-keyed counterpart to the fungible `currencies` dict. `Model/Collectible.cs` is the base (serial, `subjectName`, `acquiredAt`, `pastHolders`, `IsTransferable`); `Model/MilkBottle.cs` is the bottle and `Model/Clothing.cs` holds one class per article of clothing; `Model/Likeness.cs` adds the sitter's species and outfit as display text, for `Model/Portrait.cs` and `Model/Statuette.cs`, `Model/Autograph.cs` the line that was written, `Model/Shedding.cs` the piece and the giver's species, and `Model/UsedTissue.cs` the substance. `subjectName` is `ChateauCollectible.OwnerName` for an item from the Chateau itself, and `job` is then the job of the duty that paid it, absent for one from a random event. Each element's stored `_t` is its class name, so a shipped class can't be renamed. Serials are drawn from one counter shared by every type, so serial #1 is the oldest *item* in the Chateau rather than the oldest bottle. `pastHolders` is absent until an item first changes hands through `!pay`; `CollectiblePayment.TryTransfer` then appends the resident parting with it, oldest first, and nothing displays it.

Reading: `CollectionInventory` holds the type-agnostic selection (`OfType<T>`, `FindBySerial`, subject filtering and grouping), `StoriedItem` how a serial is shown and typed; `BottleInventory` holds what only bottles have (substance, corruption tag, the full/empty split). Display splits the same way — `CollectionSections` lists one `CollectionSection` per kind (full and empty bottles are one stored type shown as two), and `!collection` prints the sections that had something to report.

Two things about this field are unlike the rest of `Profile`, and both are load-bearing:

- **The migration is mandatory, not optional.** `scripts/backfill-collectibles.js` renames `milkInventory` → `collectibles`, stamps `_t` on each element, and renames the per-element `sourceName` → `subjectName` and `milkedAt` → `acquiredAt`. `scripts/rollback-collectibles.js` is the tested inverse, and refuses to run once any non-bottle collectible exists (`milkInventory` cannot hold one, so rolling back would delete it).
- **A skipped migration fails silently, which is why there is a startup guard.** An unmigrated profile does not throw — the driver ignores the field it no longer recognizes, so the resident loads with an empty collection and the next write makes that permanent. `CollectiblesMigrationCheck.AssertMigrated` runs immediately after `MonDB.Initialize` in `BotMain` and refuses to start if any profile still carries `milkInventory`.

#### Interactions

One document per completed interaction:

```json
{
  "initiator": "Alice",
  "recipient": "Bob",
  "type": "kiss",
  "identifier": "",
  "investmentLevel": "casual",
  "extraParameters": [],
  "interactionTime": "2026-06-22T12:34:56Z"
}
```

Queried by initiator / recipient / type for dossiers, statistics, and title checks.

#### PendingCommands

The consent workflow. Key fields (see `PendingCommand` in `Model/ChateauDB.cs` — the group-seat comments there are worth reading):

```json
{
  "pendingInteraction": { "initiator": "Alice", "recipient": "Bob", "type": "kiss", ... },
  "awaitingConsentFrom": "Bob",
  "startTime": "2026-06-22T12:30:00Z",
  "groupId": null,          // shared id across every seat of one group invocation
  "sourceChannel": null,    // group seats only: where to post the resolved moment
  "consentState": "Pending",
  "consentedOrder": 0       // 1,2,3... once consented; drives lapsit stack order
}
```

**Expiration:** 10 minutes (`GroupInteractionResolver.PendingMinutesKeep`). Expired pendings are swept when the recipient next interacts with the consent flow, and a periodic sweep in `BotMain` resolves timed-out *group* moments so they post without anyone typing another command.

#### Duties

**Purpose:** Job system - the authored duty scenarios `!work` and `!volunteer` roll from

Each document is one scenario for one job. When a player works, one of their job's
duties is picked at random; if a job has none to offer, the `"default"` job's duties are
used as a fallback. A duty with `oneIn` above 1 is rare: it comes up one time in that many, before
the others share the rest (`BotCommands/Support/DutyPicker.cs`). Model classes: `Duty`, `DutyResult`, `Reward`, `Conditional` in
`FChatDicebot/Model/ChateauDB.cs`.

**Document Structure:**

```json
{
  "_id": ObjectId("..."),
  "label": "PolishTheSilverware",
  "categories": ["mercantile"],
  "job": "maid",
  "startText": "The head maid hands you a list of chores...",
  "dutyResults": {
    "Dust the shelves": {
      "choiceName": "Dust the shelves",
      "resultText": "You dust until you can see your reflection.",
      "conditional": { "type": "none", "value": 0 },
      "rewardList": {
        "copper": { "currency": "copper", "weight": 9, "min": 5, "max": 20 },
        "silver": { "currency": "silver", "weight": 1, "min": 1, "max": 3 }
      }
    },
    "Fly to the chandelier": {
      "choiceName": "Fly to the chandelier",
      "resultText": "Only the winged can dust up here.",
      "conditional": { "type": "monflight", "value": 0 },
      "rewardList": { }
    }
  }
}
```

`dutyResults` is a keyed subdocument (`Dictionary<string, DutyResult>` in code); its
field order is the order choices are numbered in (`!w 1`, `!w 2`, ...). On completion
ONE reward is rolled from `rewardList`, weighted by `weight`, for an amount between
`min` and `max` inclusive; an empty `rewardList` is pure flavor. A reward can name a
`collectible` instead of a `currency` (a `ChateauCollectible` key): one item, left out of
the roll for a resident who already holds that kind, so such a choice also needs a
currency. The key `statuette` is the exception: it lets the resident give away another
[statuette](specs/Statuettes.md), and its duty is only offered to one who has none. `BotCommands/Support/DutyRewardSupport.cs` does the roll.

**Conditionals:** `conditional.type` is a three-letter kind prefix plus a lookup key,
parsed by `BotCommands/Support/DutyConditionalSupport.cs`:

| Type | Choice is shown when |
| --- | --- |
| `none` | Always |
| `job` + job, e.g. `jobadventurer` | That job's experience >= `value` |
| `trn` + training, e.g. `trndeepthroat` | Player has the training |
| `cur` + currency, e.g. `curgold` | Currency balance >= `value` |
| `mon` + category, e.g. `monflight` | Player's species identifier carries that category |

Every duty must keep at least one `none` choice - a player who fails every
conditional would otherwise get a duty with zero choices and lose the work day.

**Queried by:** `label` (exact), `job` (exact, lowercase), `categories` (contains).
No indexes are created; the collection is small.

**Authoring:** duties are seeded externally, not by the bot. Use the Work Duty
Builder (`scripts/work-duty-builder`, `run.ps1`, http://localhost:8788) - it edits
this collection live with validation and a preview of the resulting PMs.

#### PendingDuties

**Purpose:** A started work/volunteer session awaiting the player's choice

Created when `!work` or `!volunteer` presents a duty's choices; deleted when the
player answers with `!w N` / `!v N` (rewards granted, job experience +1, daily
timer set), or cleaned up on their next invocation if it's from a previous
Chateau day. Model class: `PendingDuty` in `FChatDicebot/Model/ChateauDB.cs`.

**Document Structure:**

```json
{
  "_id": ObjectId("..."),
  "dutyResults": [
    { "choiceName": "...", "resultText": "...", "conditional": {...}, "rewardList": {...} }
  ],
  "dutyLabel": "PolishTheSilverware",
  "job": "maid",
  "awaitingInputFrom": "Alice",
  "startTime": ISODate("2025-11-22T08:00:00Z")
}
```

Unlike `Duties`, `dutyResults` here is an ARRAY: only the choices the player
qualified for, in the order they were numbered - the player's `!w N` indexes
straight into it.

**Queried by:** `awaitingInputFrom` (exact). No indexes are created.

#### Identifiers

**Purpose:** The vocabulary interactions draw on — one document per identifier, each tagged with the categories it belongs to.

**Document Structure:**

```json
{
  "_id": ObjectId("..."),
  "type": "lowerback",
  "description": "The small of the back, just above the hips.",
  "categories": ["bodypart", "break"],
  "displayText": "lower back",
  "eicon": "[eicon]stockback[/eicon]"
}
```

| Field | Notes |
|---|---|
| `type` | The token residents type. Lowercase, and unique **within a category** — not globally. The catalog carries an attire `bimbo` and a curse `bimbo`. |
| `description` | Prose shown by `!whatis`. |
| `categories` | Every category this identifier belongs to. One identifier can be in several. |
| `displayText` | Optional flavor-text override consumed by the `Utils.*ToText` helpers. Unset = render the raw `type` (locations: "in the {type}"). It is the only home for substance, attire and location wording; location text may use `{initiator}` and `{recipient}`. `scripts/seed-identifier-displaytext.js` restores the original wording. |
| `eicon` | Optional bot-wide decorative icon, full `[eicon]…[/eicon]` bbcode. Shown by `!whatis`; set with the admin-only `!setidentifiereicon`. |
| `gestationDays`, `broodSizeMin`, `broodSizeMax` | Monster-only `!breed` overrides. Zero/absent = fall back to the category defaults. |
| `fluids`, `extraParts`, `missingParts` | Monster-only: what the species' body makes, has beyond a human one, and lacks. Absent = human. Only steers suggestions (`SpeciesBody`); seeded by `scripts/seed-species-bodies.js` and `scripts/seed-fleshless-species.js`. |

`displayText`, `eicon`, the brood fields and the body fields are omitted from documents that don't set them, so adding either needs no migration.

**Categories** include `bodypart`, `break`, `substance`, `attire`, `species`/`monster`, `object`, `plant`, `scent`, `vice`, `parasite`, `curse`, `training`, `location`, `job`, `bond` — `!category {name}` lists a category live, which is more reliable than any list written here.

Identifiers are curated directly in Mongo — `SetIdentifierEicon` is the one in-chat write path, for the cosmetic `eicon` field only.

**Looking one up.** Because names are only unique within a category, `IChateauDatabase` offers two lookups and the choice between them matters:

- `GetIdentifier(type, category)` — use this whenever the caller knows what kind of identifier it wants ("the curse named `bimbo`"). It filters on both fields, returns null when no identifier of that name carries that category, and so replaces the older "fetch by name, then check `categories.Contains(...)`" idiom. That idiom was a live bug: the name-only fetch returned whichever document Mongo found first, so `!curse … bimbo` quoted the attire description in its consent prompt and then failed its own category gate at `!consent`.
- `GetIdentifier(type)` — name only, and genuinely ambiguous when a name collides. Reserved for callers with no category in mind: `!whatis`, the eicon setters, and the `Utils.*ToText` display fallbacks (via `MonDB.tryGetIdentifier`).

`SubstanceBodyparts.ResolveDrinkable` wraps the scoped lookup for the one rule that spans two categories — `!milk` and `!drinkfrom` both accept `substance` or `vice` — so the two verbs can't drift apart on what counts as drinkable.

#### Other collections

`Pledges` (`Pledge`), `Feedback` (`FeedbackEntry`), `RandomEvents` (`RandomEvent`), `ModMessages`, `MonsterStats`, `BirthRecords` (`BirthRecord`), and `SlotsJackpots` are small and single-purpose; their model classes in `Model/ChateauDB.cs` are the schema documentation. `Counters` holds atomic counters claimed with `FindOneAndUpdate` + `$inc` (currently just collectible serials).

### BirthRecords and the offspring log line

A completed `!birth` is written twice, on purpose:

- a `BirthRecord` document (structured: carrier, sire, species or per-child `childSpecies`, brood size, `bornAt`, the breed-time `categories` snapshot, mystery/twin flags);
- the long-standing human-readable line appended to the carrier's `lists["offspring"]`, now with the record's id stamped on the end as `[record: {ObjectId}]`.

The line survives because two readouts still parse it: `ChateauStatisticsSupport.TryParseOffspringEntry` and `SiredByMonsterType` back the sired/birthed split in `!birthrates` and `!dossier`. Both scan forwards for their own markers, so the appended pointer does not disturb them — `ChateauBirthTests.ExecuteBirth_StampedLineStillParsesForTheStatisticsReadouts` is what holds that guarantee.

**New readers should take the record, not the line.** Parsing a display string is fragile in the obvious way, and it loses real information: a mixed brood's logged type comes back as the literal `"mixed (lamia, harpy)"` rather than as species. `ChateauBirth.BuildBirthRecord` and `ChateauBirth.RecordPointer` are authoritative for both shapes.

Births that predate this change were reconstructed from their log lines by `scripts/backfill-birth-records.js`; those records carry `backfilled: true` and have no category snapshot or mystery/twin flags, because the line never held them.

## File-Based Storage

### Location

```
C:\BotData\DiceBot\
```

JSON files loaded by `BotMain` at startup for the legacy dicebot: `account_settings.txt` (see [Installation-and-Setup](Installation-and-Setup.md) for the fields), `channel_settings.txt` (per-channel prefix + feature toggles), plus saved chip piles, decks, slots settings, coupons, and VelvetCuff chip-order state. The classes in `FChatDicebot/SavedData/` are the authoritative shapes.

### Backup

On startup the bot copies the data files to `C:\BotData\DiceBot\ImmediateBackup` (`BotMain.BackupFolder`) before modifying anything. Only one generation is kept — anything more robust (versioned backups, `mongodump` scheduling) is an operator concern outside the bot.

## Data Access Layer

### MonDB Static Adapter

**Location:** `FChatDicebot/MonDB.cs`

`MonDB.Initialize(connectionString, databaseName)` constructs the singleton `ChateauDatabase`; `MonDB.GetDatabase()` returns it — and **throws** if `Initialize` hasn't run yet. That guard is deliberate: it used to silently default to the production database, which is exactly the accident it now prevents. Never work around it; initialize explicitly (tests do this through `TestDatabaseFixture`).

The rest of `MonDB` is thin lowercase delegation (`getProfile`, `setProfile(userName, profile)`, `incrementCount`, `changeCurrency`, `addPendingCommand`, `getPending`, `removePendingInteraction`, `getIdentifier`, …) kept for the many legacy call sites. `tryGetIdentifier` is the one special case: a non-throwing lookup so the `Utils.*ToText` display helpers can consult `Identifier.displayText` without requiring a live database. `getIdentifier` has both the name-only and the category-scoped shape, mirroring `IChateauDatabase` — see the Identifiers section above for which to use.

New code — processors especially — should take an `IChateauDatabase` (constructor injection) and use it directly; that's what makes it testable against `ChateauDb_Test`.

### IChateauDatabase

**Location:** `FChatDicebot/Database/Ichateaudatabase.cs`

The full interface: profile CRUD, counts/currencies with rate-limited variants, interactions, pending commands (including group queries), duties, identifiers, pledges, feedback, random events, mod messages, monster stats, collectible serials. Read the interface for the current surface — it grows with every feature and any list here would rot.

## Practical Notes

- `RegisteredProfiles` is looked up by `userName` constantly; interaction-history queries scan by initiator/recipient/type. Collections are small enough that explicit indexes haven't been needed.
- Fetch a profile once, mutate, then `setProfile` once — don't round-trip per field.
- `changeCurrency` is the atomic currency path (added for wager settlement); prefer it over read-modify-write for money.
- Schema changes should be additive with `[BsonIgnoreIfNull]`/defaults so old documents keep deserializing. For historic backfills, one-off `mongosh` scripts live in `scripts/` (e.g. the employer-earnings backfill).

## See Also

- [Installation and Setup](Installation-and-Setup) - MongoDB setup
- [Architecture](Architecture) - Data access layer details
- [Interaction System](Interaction-System) - How interactions use the database
- [Development Guide](Development-Guide) - Working with the database
