# Discovery (`!discover`)

**Status:** Implemented.

It composes a result out of the Chateau's own database and narrates it as something the resident *found*. The framing is deliberate — the species, jobs, rooms, objects and scents all already exist in the `Identifiers` collection, and `!discover offspring` reports a real birth out of the ledger. Nothing is invented and nothing is persisted.

It replaced the legacy `!rolltable` and its saved tables, which were removed once `toy`, `restraint`, `dare` and `tease` had taken over the entries worth keeping. `saved_tables.txt` is no longer read.

## Command surface

`!discover` / `!generate`, `RequireChannel = false` (works in a channel or a direct message), category `Information`, no cooldown.

- `!discover` — lists the composites and what each is made from.
- `!discover {subject}` — a registered composite, or any identifier category.
- `!discover {subject} {subcategory or identifier}` — settles one of the rolls in advance.

Resolution order in `ChateauDiscover.Execute` is registry first, then category, then a "we keep no records under that" explanation. Composites therefore win a name clash, which is why `EncounterDiscovery` is deliberately **not** aliased to `monster`: `!discover monster` should roll one monster.

## The two halves

### Composites (`DiscoveryRegistry`)

One `IDiscovery` implementation per composite, registered explicitly in `DiscoveryRegistry.Initialize()` — same shape as `InteractionProcessorRegistry`, and for the same reason. Adding one is a class plus one line.

| Key | Aliases | Composed from |
|-----|---------|---------------|
| `npc` | `resident`, `person` | monster + job + attire |
| `encounter` | `creature` | monster + location |
| `scene` | `room` | location + object + scent |
| `offspring` | `child`, `birth` | the `BirthRecords` ledger |
| `toy`, `restraint` | none | a hand-written list each, in `ItemDiscovery` |
| `dare` | none | interaction + identifier + partner |
| `tease` | none | touch + bodypart |

**Settling a roll in advance.** `DiscoverySupport.RollEach` applies the extra words to exactly one roll: the first category holding an identifier of that name, or failing that the first with a subcategory of that name. So `!discover npc maid` fixes the job and `!discover encounter topfloor` the location. Names beat subcategories because several words are both (`dragon`, `slime`). Matching ignores spaces and also reads `displayText`, so "queen slime" finds `queenslime`. `offspring` matches a species or a breed-time category instead.

Each owns a list of whole-sentence formats and fills one at random, placing its tokens wherever that sentence wants them. `DiscoveryFormat` does the filling and holds the only shared rules:

- `{a}` becomes the article for the token after it: "a", "an", "some" for a mass noun ("some trash", "some sentient lava"), or nothing for a role that takes none ("working as livestock"). A noun directly followed by `{job}` only modifies the job, so it always takes an ordinary article: "a sentient armor maid".
- `{location}` is the bare place ("the lounge") and `{at}` is the stored phrase ("in the lounge", "out in the forest").
- A token that opens a sentence is capitalized.

`scene` leaves the `building` object out of its random draw, since nobody leaves a building behind in the kitchen; naming it still works.

### The generic category roll

`ChateauDiscover.DiscoverInCategory` has no per-category code: it picks an identifier carrying the named category, renders it, and appends the identifier's own `description` and `eicon`. Its wording varies the same way, except that only categories listed in `ChateauDiscover.NounCategories` use the formats that treat the category as a noun; "Looking for an aquatic?" is not a sentence, so anything unlisted falls back to "Filed under". Every category in the `Identifiers` collection is therefore discoverable, and one added later works with no deploy — the same property `Identifier.displayText` already has.

### Dares

`DareDiscovery.All` lists every interaction a dare can suggest, with its tier, its wording and the category it rolls from. `DareAgreementTests` holds the tiers and categories to the processors and commands.

- **Partner.** A registered resident who spoke in the same channel within `RecentSpeakers.Window`, never the asker. `RecentSpeakers` is in memory only and starts empty after a restart. With nobody fitting, or in a direct message, an NPC: those dares give no command, since an NPC can't answer `!consent`.
- **Tiers.** With none named, only the dares marked `Light` are rolled. `mark` is a commitment in practice as well as in name, so it takes `!discover dare commitment`. Golden is never suggested, as a command or a substance. `!pay` is left out too, since it needs an amount.
- **Fluids.** `milk`, `drinkfrom` and `letdrink` roll from `SpeciesBody.Fluids`, which goes by their own `!preferences`, then `fluids` on the species' identifier, and takes anyone with neither for human (saliva and sweat). Someone whose species has nothing to draw is passed over. NPCs use `Profile.tissueSubstances`. `feed` rolls from the substances that are food.
- **Bodyparts.** `mark` and `break` go by the other resident's body, `consume` by the asker's: a human one plus the species' `extraParts`, minus its `missingParts`. Their own `!preferences` come before both. Breasts and genitals are only assumed when one of those or their F-List gender says so (`CharacterGenders`). A part the asker names is used whatever we assume. `scripts/seed-species-bodies.js` holds the starting values.
- **Preferences.** An interaction that either of them answered with `no` or `warn` is left out, and `no dare` keeps a resident out of others' dares. See [Resident-Preferences](Resident-Preferences.md#how-a-dare-decides).
- **The name to type** is the display name, or the login name in its `[user]` tag when the bare name is shared or holds a word the command would take for something else.

`tease` only uses touches with no command of their own, so it never repeats a dare; a test holds that.

A subject word that is also an identifier gives way to its category: `!discover object toy` is the object.

## Rendering rules

`DiscoverySupport.Render` dispatches each category to the `Utils.*ToText` helper that owns it (`AttireToText`, `JobToText`, `ObjectToText`, `SubstanceToText`, `BodypartToText`, `TrainingToText`), plus `ScentText.ScentPhrase` and `ViceText.ViceName`, falling back to `displayText` and then the bare type. A subcategory such as `topfloor` borrows the wording of the category its entries belong to (`RenderCategory`). Monsters whose key runs two words together get their readable name from `displayText`, seeded by `scripts/seed-identifier-displaytext.js`; until that runs they print as the key. No discovery interpolates a raw identifier (Style-Guide §6).

Two rendering hazards are handled centrally, because a random roll must never hand a resident a broken sentence:

- **Name-relative locations.** `theirroom` / `myroom` / `theircave` … render as "in {recipient}'s room", and a discovery has no recipient. `Render` feeds `LocationToText` two sentinel names and `IsUnusable` rejects any output still containing them.
- **Unmapped identifiers.** A `Utils.*ToText` with no entry for an identifier returns the deliberate admin-nudge placeholder ("…needs to update Utils.X…, go tell her to fix it!"). That is right for an interaction naming a broken identifier on purpose and wrong for a random roll, so `IsUnusable` rejects it too.

`PickRendered` walks the candidate pool in shuffled order and returns the first usable rendering, rather than re-rolling — with only a few usable entries left, re-rolling can miss them. If none are usable the discovery returns an explanation instead of composing.

## Offspring: the statistics-weighted one

`OffspringDiscovery` reads `BirthRecords` and names both parents. Two details are load-bearing:

- **Weighted by brood size.** `PickWeightedByBroodSize` gives a brood of five five chances, so the roll is for a *child* rather than for a *pregnancy* and every offspring ever born is equally likely.
- **Mixed broods report a real child.** A mixed brood's `species` is the literal `"mixed"`; `ChildSpecies` picks from `childSpecies`, preferring one matching an active filter so `!discover offspring harpy` cannot report a slime.

Self-sired broods read "both carried and sired by X"; rare twins read "one of a rare pair of twins".

## Persistence: the `BirthRecord`

`!birth` previously recorded a birth only as a human-readable line on the carrier's `lists["offspring"]`. It now also writes a structured `BirthRecord` (`Model/ChateauDB.cs`) into a new `BirthRecords` collection, and stamps the log line with `[record: {ObjectId}]`.

The log line stays because `ChateauStatisticsSupport.TryParseOffspringEntry` and `SiredByMonsterType` still parse it for `!birthrates` and `!dossier`. The pointer is appended **after** the `(parent: …)` marker so both keep working unchanged; `ChateauBirthTests.ExecuteBirth_StampedLineStillParsesForTheStatisticsReadouts` holds that guarantee.

Structuring the record also fixes a latent defect in those readouts: a mixed brood's logged type parses out as the literal string `"mixed (lamia, harpy)"` and is counted as a species. Moving those two readouts onto the record is the obvious follow-up and was left out of this change.

### Backfill

`scripts/backfill-birth-records.js` reconstructs records for births that predate the change, from their log lines, and stamps the lines. `DRY_RUN = true` by default; idempotent (an already-stamped line is skipped); unparseable lines are reported and left alone. Backfilled records carry `backfilled: true` and lack the category snapshot and mystery/twin flags, because the line never held them — so a backfilled birth answers a species filter but not a category one.

**Deploy order:** the backfill is optional and non-blocking. Unlike the collectibles migration, nothing fails to load without it; the ledger simply starts at the deploy date until it runs.

## Files

| File | Role |
|------|------|
| `FChatDicebot/BotCommands/ChateauDiscover.cs` | The command: dispatch, generic category roll, no-arg listing |
| `FChatDicebot/BotCommands/Discovery/IDiscovery.cs` | Interface + `DiscoveryContext` (lazy identifiers/records; list-backed constructor for tests) |
| `FChatDicebot/BotCommands/Discovery/DiscoveryRegistry.cs` | Explicit registration, key + alias resolution |
| `FChatDicebot/BotCommands/Discovery/DiscoverySupport.cs` | Category filtering, shuffled picking, per-category rendering, the unusable-rendering guard |
| `FChatDicebot/BotCommands/Discovery/DiscoveryFormat.cs` | Filling a sentence format: articles and capitals |
| `FChatDicebot/BotCommands/Discovery/NpcDiscovery.cs` etc. | One file per composite (`Npc`, `Encounter`, `Scene`, `Offspring`, `Item`, `Dare`, `Tease`) |
| `FChatDicebot/BotCommands/Discovery/SpeciesBody.cs` | What someone's body can be assumed to make and have |
| `scripts/seed-species-bodies.js` | Sets `fluids`, `extraParts` and `missingParts` on the monster identifiers |
| `scripts/seed-fleshless-species.js` | Adds breasts and genitals to `missingParts` for armor, beholder, chomp, skeleton and sword |
| `FChatDicebot/RecentSpeakers.cs` | Who spoke in each channel lately |
| `FChatDicebot/CharacterGenders.cs` | F-List gender of everyone online |
| `FChatDicebot/Model/ChateauDB.cs` | `BirthRecord` |
| `FChatDicebot/Database/Ichateaudatabase.cs`, `Chateaudatabase.cs`, `MonDB.cs` | `AddBirthRecord` / `GetAllBirthRecords` |
| `FChatDicebot/BotCommands/ChateauBirth.cs` | `BuildBirthRecord`, `RecordPointer`, the write in `ExecuteBirth` |
| `scripts/backfill-birth-records.js` | Historical reconstruction |
| `FChatDicebot.Tests/Unit/Discoverytests.cs` | Registry, filtering, rendering guards, every composite, offspring weighting, dispatch |
| `FChatDicebot.Tests/Unit/Discoverdaretests.cs` | Items, dares, teases, recent speakers |
| `FChatDicebot.Tests/Unit/Chateaubirthtests.cs` | Record written, line stamped, statistics parsers still fed, mixed broods |

## Deliberately not built

- **`guest` (monster + job + vice).** Built, then cut before release: species, job and vice did not add up to a description of a visitor.
- **Weighting the invented composites by `MonsterStats`.** The data is there (`monster:` / `category:` keys with pregnancy and offspring counts) and would make `!discover npc` favour species the Chateau actually breeds. Left out because uniform selection is what makes the composites feel like a bestiary rather than a leaderboard; `offspring` is where real frequencies belong.
- **Moving `!birthrates` / `!dossier` onto `BirthRecords`.** See above.
- **A resident-authored discovery.** The composites are code, matching the owner's preference for strong typing over data-driven config. `Duties` and `RandomEvents` are the counter-examples where authoring volume justified a builder UI; a handful of templates does not.
