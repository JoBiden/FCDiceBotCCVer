# Random Event Builder

A local web UI for authoring the B12 ambient random events that live in the bot's
`ChateauDb.RandomEvents` Mongo collection. List, create, edit, duplicate and delete
events with a live preview of exactly what the bot will post — no hand-written BSON,
no mongosh required.

The bot loads the event list lazily each time an event is about to fire, so anything
you save here is live immediately. **No bot restart needed.**

## Run it

```powershell
cd scripts\random-event-builder
.\run.ps1
```

That compiles the tiny helper server (first run only), starts it on
`http://localhost:8787/`, and opens your browser. The server binds localhost only.

The page can also be opened as a plain file (or in an embedded preview panel) — it
falls back to calling the API at `http://localhost:8787`, so it works anywhere as
long as the helper server is running. If you see "Helper server not reachable",
start `run.ps1` and reload.

Prerequisite: the FChatDicebot solution must have been built (Debug) at least once —
the helper borrows the bot's MongoDB driver DLLs and binding redirects.

Options: `-Port 9000`, `-Db OtherDb`, `-Conn mongodb://...`, `-NoBrowser`,
`-DllSource <path to FChatDicebot\bin\Debug>`.

## Desktop shortcut / standalone deploy

The built tool is fully standalone — `bin\` (exe + DLLs + config) plus `ui.html`
next to it is everything. To run it outside the repo (e.g. from a desktop or
taskbar shortcut that shouldn't break when branches/worktrees change):

```powershell
$deploy = "C:\BotData\DiceBot\tools\random-event-builder"
New-Item -ItemType Directory -Force "$deploy\bin" | Out-Null
Copy-Item bin\* "$deploy\bin" -Force
Copy-Item ui.html, README.md $deploy -Force
```

Then point a shortcut at `$deploy\bin\RandomEventBuilder.exe` with arguments
`--open` (starts the server and opens the browser; closing the console window
stops it). Because the shortcut targets an exe, it can be pinned to the taskbar
as its own app. Re-run the copy above after changing the tool in the repo.

## What the fields mean

| Field | Meaning |
| --- | --- |
| label | Unique id for the event (used by this tool to address it) |
| weight | Selection weight relative to **all** events (categories are stored but not used for selection yet) |
| announceText | Posted to the channel when the event fires. BBCode ok. Placeholders: `{keyword}`, `{challenge}`, `{window}` |
| responseType | `none` (any `!random` counts), `keyword` (must repeat a random word from the database, see `wordCategories`), `challenge` (must solve a generated sum) |
| wordCategories | `keyword` events only. The identifier categories the word is drawn from, comma-separated, such as `object, substance`. Blank uses `monster`, and so does a category with no words in it, so check the preview after typing one |
| responseWindowSeconds | How long `!random` responses are accepted (0 = engine default, 60s) |
| winnerRule | `firstValid`, `allInWindow`, `nth` (with `winnerN`), `random` |
| outcomes | Rolled by weight when the event resolves. `resultText` may use `{winners}`; rewards apply per winner. Add **conditions** to make an outcome apply only to certain winners — see below |

Reward types: `currency`, `title`, `training`, `corruption`, `purity`, `invert`,
`curse` (must be one of the engine's cataloged curses), `collectible` (one item, skipped for a winner who already holds the same thing from an event, or from the same NPC when it names one; `shedding` is whatever that NPC's species sheds, and a portrait, autograph, `shedding` or `tissue` with no NPC named is a random one's; `statuette` hands a winner another statuette of themself to give away, skipped for one still carrying theirs),
`none` (pure flavor).
Amounts are rolled between `min` and `max` per winner.

`invert` mirrors the winner's whole signed corruption value (`value → -value`) — it
takes no key and no amount, and it is always the full flip. Unlike every other reward
it is not something the winner *receives*, so it gets its own line rather than joining
the "receives" list:

```
Alice now has 27 purity, inverted from 27 corruption!
```

A winner sitting at exactly 0 has nothing to mirror and gets no line at all. The
preview uses a stand-in magnitude; the live event uses whatever the winner holds.

## Winner conditions

Each outcome can carry conditions that gate it to certain winners. Every stat
projects the winner's profile down to one integer, and a condition is an **inclusive
range** on it — `min` and `max` are each optional, and blank means unbounded on that
side (which is *not* the same as 0).

Corruption is stored **signed**: negative is corrupt, positive is pure. So:

| Intent | stat | key | min | max |
| --- | --- | --- | --- | --- |
| the corrupted | corruption | — | | -10 |
| the pure | corruption | — | 10 | |
| the untouched middle | corruption | — | -9 | 9 |
| holds 100+ rosequartz | currency | rosequartz | 100 | |
| has the Cutie title | title | Cutie | 1 | |
| holds no curses | curse | *(blank)* | | 0 |
| deeply hooked on a vice | vice | lustessence | 5 | |
| currently pregnant | pregnancy | *(blank)* | 1 | |

Stats: `corruption`, `currency`, `training`, `job`, `count`, `title`, `curse`,
`parasite`, `vice`, `pregnancy`, `collectible`. The dictionary-backed ones
(`currency` / `training` / `job` / `count`) **require** a key. The list-backed ones
take an optional key — blank counts everything they hold, a named key narrows to
that one. A named `vice` projects its addiction level (1–10) rather than 0/1.

Two things worth knowing before you author one:

- **Conditions switch the event to a per-winner outcome roll.** With no conditions
  anywhere, one outcome is rolled and shared by everyone (the original behaviour).
  Add one condition and each winner rolls their own outcome among the ones they
  qualify for, then winners are grouped by the outcome they landed on — each group
  gets its own result-text block, with `{singular|plural}` agreeing with that
  block's count.
- **Conditions filter the table; they don't replace the roll.** A winner who
  qualifies for a gated outcome can still roll an unconditional one. To branch
  deterministically, put a condition on *every* outcome so they partition the range
  (≤ -10 / -9…9 / ≥ 10). A winner who qualifies for nothing is dropped from the
  announcement — keep a catch-all or cover every state.

The stat list mirrors `EventConditionSupport.Stats` in the bot code; the reward-type
and curse lists mirror the engine likewise. If either grows, update the arrays at the
top of `server.cs`.

The curse dropdown mirrors `CurseProcessor.CatalogMap` in code (the engine silently
grants nothing for unknown curse keys) — if new curses are added there, update the
`CurseKeys` list at the top of `server.cs`. Currency/training dropdowns are read live
from the `Identifiers` collection.

## Safety notes

- **A running bot build older than `wordCategories` can't read an event that sets it**, and
  random events stop firing until that build is replaced. Update the bot before you use the field.
- **A build older than `collectible` rewards** skips them without a word, so winners get nothing.
- **Save writes to the live database.** The Export buttons (JSON / mongosh insert)
  are there if you'd rather stage an event elsewhere first.
- Deleting asks for confirmation, but there is no undo.
- The engine only fires events in channels with `AllowRandomEvents` enabled
  (`!updatesetting allowrandomevents on`).
