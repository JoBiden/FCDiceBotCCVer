# Command Reference

Reference of all FCDiceBot commands, organized by category.

**The bot itself is the authoritative reference:** `!help {command}` shows a command's usage, cooldown, and related commands, generated from the command class itself, so it can't drift. The no-arg `!help` *listing* is generated too — `ChateauHelp.SectionFor` places each command from its `Category`, so every command is listed as soon as it exists. Legacy dicebot commands with no `Category` print under "Older Dice Bot commands", and op and admin commands follow in their own blocks. Only superseded commands (`HideFromHelpListing`) are left out. This page is the browsable index; when a command here disagrees with `!help`, trust `!help` and fix this page.

**Note:** Default command prefix is `!` but can be configured per-channel.

## Legend

- `{required}` - Required parameter
- `[optional]` - Optional parameter
- `[user]Name[/user]` - User reference (F-List BBCode)
- **Admin** - Requires bot admin privileges
- **Op** - Requires channel op privileges

## Naming someone

Anywhere a command below shows a `[user]Name[/user]` slot, you can also just type the name:
`!cuddle bob smith` works the same as `!cuddle [user]Bob Smith[/user]`. Capitalisation doesn't
matter, a renamed resident's current name works as well as their F-Chat handle, and an
unambiguous first name is enough (`!cuddle queen` finds Queen Contract). Group casuals take
several bare names in a row — `!cuddle bob smith jane doe` — though everyone after the first
has to be named in full.

A `[user]` tag is still the unambiguous way to say who you mean, and it always wins over
name-guessing. Type the start of a name and press Tab to have F-Chat complete it into one.

---

# Chateau Contract Commands

## Getting Started

| Command | Usage | What it does |
|---------|-------|--------------|
| `!joinchateau` | `!joinchateau` | Register your character with the Chateau system |
| `!help` (`!commands`) | `!help` or `!help {command}` | Command list / detailed help |
| `!identifier` (`!whatis`) | `!identifier {identifier}` | Information about an identifier (a bodypart, substance, monster, …) |
| `!category` (`!list`, `!identifiers`) | `!category {category}` or `!category` | List all identifiers in a category |
| `!botinfo` / `!uptime` | | Bot version / time online |
| `!modmessage` | `!modmessage [category]` | View moderator announcements |
| `!feedback` (`!suggestion`) | `!feedback <your idea or bug>` / `!feedback [bug\|idea\|other] <text>` | Send the staff an idea or a bug report |

## Consent Lifecycle

Every interaction is a request until the target answers. All three verbs accept `all`, a number from your pending list, or a name.

| Command | Usage | What it does |
|---------|-------|--------------|
| `!consent` (`!c`, `!accept`) | `!consent` / `!consent all` / `!consent {number}` / `!consent {name}` | Accept a pending interaction. With several pending, you're PM'd a numbered list |
| `!no` (`!refuse`, `!decline`) | `!no` / `!no all` / `!no {number}` / `!no {name}` | Decline a pending interaction. In a group, the shared moment still resolves with whoever else consented |
| `!oops` (`!o`, `!withdraw`, `!cancel`) | `!oops` / `!oops all` / `!oops {number}` / `!oops {name}` | Withdraw an interaction **you** started (calls off a whole group) |

Pending requests expire after 10 minutes.

## Casual Interactions

All casual interactions are group-capable (name several residents) and share a 30-minute recording cooldown — hitting it doesn't block the fun, it just doesn't make the dossier.

| Command | Usage | What it does |
|---------|-------|--------------|
| `!kiss` | `!kiss [user]Name[/user]` | Give another resident (or residents) a kiss |
| `!cuddle` (`!hug`) | `!cuddle [user]Name[/user]` | Cuddle with another resident (or residents) |
| `!handhold` | `!handhold [user]Name[/user]` | Hold hands |
| `!spank` | `!spank [user]Name[/user]` | Spank another resident (or residents) |
| `!bully` | `!bully [user]Name[/user]` | Bully another resident (or residents) |
| `!pet` | `!pet [user]Name[/user]` | Pet another resident (or residents) |
| `!lick` | `!lick [user]Name[/user]` | Give another resident (or residents) a lick |
| `!boobhat` | `!boobhat [user]Name[/user]` | Put your chest on another resident's head |
| `!sit` | `!sit [user]Name[/user]` | Take a seat on another resident's lap (starts a lap *stack* — others can race to consent) |
| `!lap` | `!lap [user]Name[/user]` | Pull another resident onto your lap |

## Involved Interactions

| Command | Usage | What it does |
|---------|-------|--------------|
| `!feed` | `!feed [user]Name[/user] {substance}` | Feed another resident |
| `!dressup` (`!dress`) | `!dressup [user]Name[/user] {attire}` | Dress another resident, or yourself, in specific attire |
| `!golden` | `!golden [user]Name[/user] {bodypart}` | Give another resident a golden shower |
| `!milk` | `!milk [user]Name[/user] {substance}` | Milk a substance from another resident, never yourself (produces bottles, each with its own SIN; per-recipient daily cooldown) |
| `!drinkfrom` | `!drinkfrom [user]Name[/user] {substance}` | Drink a substance straight from another resident — stronger than a bottled drink, but produces no bottle. Shares `!milk`'s per-source daily cooldown |
| `!letdrink` | `!letdrink [user]Name[/user] {substance}` | Offer a drink straight from yourself; the other resident consents and is the one who drinks |
| `!climax` (`!cum`) | `!climax [user]Name[/user]` | Bring another resident, or yourself, to orgasm |
| `!panties` | `!panties [user]Name[/user]` | Ask another resident for a pair of their panties. Joins your collection with its own SIN and their name |
| `!givepanties` | `!givepanties [user]Name[/user]` | Offer a pair of your own panties; the other resident consents and is the one who keeps them |
| `!bra`, `!socks`, `!shoes`, `!hat` | `!socks [user]Name[/user]` | The same as `!panties`, for each other article of clothing |
| `!givebra`, `!givesocks`, `!giveshoes`, `!givehat` | `!givesocks [user]Name[/user]` | The same as `!givepanties`, for each other article of clothing |
| `!portrait` | `!portrait [user]Name[/user]` | Ask another resident to pose for a portrait you keep, painted as they are that day |
| `!giveportrait` | `!giveportrait [user]Name[/user]` | Offer a portrait of yourself; the other resident consents and is the one who keeps it |
| `!autograph` | `!autograph [user]Name[/user]` | Ask another resident for an autograph you keep |
| `!giveautograph` | `!giveautograph [user]Name[/user] "Optional line"` | Offer your autograph; the other resident consents and is the one who keeps it |
| `!sign` | `!sign [user]Name[/user] "Optional line"` | Consent to an `!autograph` request, writing a line on it |
| `!shedding` | `!shedding [user]Name[/user]` | Ask another resident for something they've shed, which depends on their species |
| `!giveshedding` | `!giveshedding [user]Name[/user]` | Offer something you've shed; the other resident consents and is the one who keeps it |
| `!tissue` | `!tissue [user]Name[/user] {substance}` | Ask another resident for a tissue they've used |
| `!givetissue` | `!givetissue [user]Name[/user] {substance}` | Offer a tissue you've used; the other resident consents and is the one who keeps it |
| `!climaxfor` (`!cumfor`) | `!climaxfor [user]Name[/user]` | Bring yourself to orgasm, solo or for another resident |
| `!pay` | see below | Transfer currency, or particular items from your collection |
| `!payinbulk` | see below | Hand over an amount of one kind of item, newest first |

### Clothing

Each resident has one of each article to give away per Chateau day, whether asked for it or offering it and whoever receives it. There is no limit on collecting. Giving away certain combinations in one day earns a title. See [Clothing](specs/Clothing.md).

### Portraits

A portrait keeps the species and outfit its sitter had when it was painted. You can collect one of each resident every seven days, whichever command was used. See [Portraits](specs/Portraits.md).

### Autographs

An autograph is a signature, with a quoted line if the signer wants one. `!consent` to a request gives just the signature. You can collect one from each resident per Chateau day, whichever command was used. See [Autographs](specs/Autographs.md).

### Used tissues

Whoever types the command names what the tissue was used for, any identifier in the `substance` category, or cum if they don't. Milk, cum, pre and golden need the part that makes them unbroken. You can collect one from each resident per Chateau day, whichever command was used. See [Used-Tissues](specs/Used-Tissues.md).

### Sheddings

What someone sheds follows their species when they give it, and never changes afterwards. You can collect one from each resident per Chateau day, whichever command was used. See [Sheddings](specs/Sheddings.md).

### !pay and !payinbulk

`!pay` transfers currency, or passes along particular items from your collection. `!payinbulk` hands over an amount of one kind of item without picking them out. A negative amount bills the other resident instead.

**Usage:** `!pay [user]Name[/user] {amount} {currency}` or `!pay [user]Name[/user] bottles 12 13` or `!pay [user]Name[/user] panties 43`, and `!payinbulk [user]Name[/user] {amount} {kind}` or `!payinbulk [user]Name[/user] {amount} bottles {substance}`

Naming the kind of item (`bottles`, `empties`, `panties`, `bras`, `socks`, `shoes`, `hats`) is what tells `!pay` this isn't a currency. One kind per payment: naming items of two different kinds is refused, with a message pointing at the right word.

Items are named by their SIN (Storied Item Number, see [Collections](#the-collection)). `12 13`, `SIN 12 13`, `SIN12` and `#12` all work, before or after the kind. Every number in `!pay` with a kind of item is a SIN and the one in `!payinbulk` is an amount, so word order never matters; `ItemRequest` is authoritative. `!pay` with a kind and no number hands over the newest one, and a minus sign on a SIN asks for that item instead. Items keep their SIN and the resident they came from when they change hands — a bottle keeps its corrupt/pure tag too. In `!payinbulk`, `3 bottles` always means full ones and `3 empties` means empty ones; a bottle named by SIN in `!pay` can be either under the word `bottles`.

```
!pay [user]Bob[/user] bottles 142 143
→ Alice is going to pass Bob 2 bottles: two of the milk from Carol (corrupt)! Do you !consent to receiving them? (or !no)

!pay [user]Bob[/user] panties 43
→ Alice is going to pass Bob 1 pair of panties: one originally from Carol! Do you !consent to receiving them? (or !no)
```

The consent prompt is built by the kind of item, not by `!pay` — `CollectionSection.DescribeParcel` is authoritative for what a recipient is told before agreeing.

## Commitment Interactions

Lasting relationships, transformations, and state. Cooldowns are typically daily; the consent prompt and `!help` state each one exactly.

| Command | Usage | What it does |
|---------|-------|--------------|
| `!mark` | `!mark [user]Name[/user] {bodypart}` | Place your mark upon another resident's body |
| `!entitle` | `!entitle [user]Name[/user] "{title}"` | Grant a custom title |
| `!bond` | `!bond [user]Name[/user] {bondtype}` | Declare your bond with another resident |
| `!employ` (`!hire`) | `!employ [user]Name[/user] {job}` | Employ someone (or yourself) to do jobs for the Chateau; enables `!work` |
| `!train` | `!train [user]Name[/user] {training}` | Train with another resident in a skill |
| `!breed` | `!breed [user]Name[/user] {monster}` (or `random`, or `mixed`) | Breed another resident with new monster life |
| `!birth` | `!birth` / `!birth {index}` / `!birth all` | Birth a pregnancy that has finished gestating |
| `!corrupt` | `!corrupt [user]Name[/user] {amount}` | Push another resident toward corruption (daily magnitude quota) |
| `!purify` | `!purify [user]Name[/user] {amount}` | Push another resident toward purity (same quota) |
| `!petrify` | `!petrify [user]Name[/user] {location}` | Turn another resident into a statue (browse with `!statues`) |
| `!plant` | `!plant [user]Name[/user] {plant}` | Transform another resident into a plant |
| `!objectify` | `!objectify [user]Name[/user] {object}` | Transform someone into an object |
| `!consume` | `!consume [user]Name[/user] {bodypart}` | Consume/devour another resident |
| `!givestatuette` | `!givestatuette [user]Name[/user]` | Give another resident the one statuette of yourself that you carry |

### Statuettes

Each resident carries one statuette of themself, and has no way to ask for anyone else's. Once given it can't be passed on, and it shows up only in its holder's own `!collection`. An offer holds the statuette until it's answered, lapses, or is taken back with `!oops`, so it can't be offered to two residents at once. A rare artist duty hands out another, and everyone who gave theirs away has one again on January 1. See [Statuettes](specs/Statuettes.md).

## Consequence Interactions

Heavier, longer cooldowns (typically weekly, often per-axis: one `!dose` per vice per recipient per week). Several leave status effects that echo into other interactions.

| Command | Usage | What it does |
|---------|-------|--------------|
| `!rename` | `!rename [user]Name[/user] "{newname}"` | Change another resident's official name on the records |
| `!monsterize` | `!monsterize [user]Name[/user] {monster}` | Transform someone into a monster |
| `!odorize` | `!odorize [user]Name[/user] {scent}` | Saturate another resident with a lingering scent |
| `!break` | `!break [user]Name[/user] {bodypart} {days?}` | Break a bodypart for several days |
| `!dose` | `!dose [user]Name[/user] {vice}` | Hook another resident on an addictive vice |
| `!infest` | `!infest [user]Name[/user] {parasite}` | Infest someone with new parasitic life |
| `!curse` | `!curse [user]Name[/user] {curse}` | Place a curse — a disabler or a modifier |

## Recovery Commands

Self-targeted reversals, each with its own cost or time gate.

| Command | Usage | What it does |
|---------|-------|--------------|
| `!purge` | `!purge {parasite}` | Purge a parasite, at a cost (free if caught within the spread grace) |
| `!cleanse` | `!cleanse {curse}` | Cleanse a curse, at a cost |
| `!rest` | `!rest {bodypart}` | Skip today's `!work` to heal broken bodyparts one day faster |
| `!detox` | `!detox {vice}` | Break an addiction, at a cost |
| `!wash` | `!wash {scent}` | Wash off one scent layer (one per day) |

(`!purify` and `!birth` above complete the reversal set for corruption and pregnancies.)

## Pledges

| Command | Usage | What it does |
|---------|-------|--------------|
| `!pledge` | `!pledge [user]Name[/user] {interactiontype} {specifics, optional}` | Promise to perform an interaction in the future |
| `!fulfill` | `!fulfill [user]Name[/user] {interactiontype} {specifics, if left open}` | Perform a promised interaction |
| `!pledges` | `!pledges` or `!pledges [user]Name[/user]` | View active pledges |
| `!abandonpledge` | `!abandonpledge [user]Name[/user] {interactiontype}` | Abandon an active pledge |
| `!releasepledge` | `!releasepledge [user]Name[/user] {interactiontype}` | Release someone from a pledge they made to you |

## Economy & Jobs

| Command | Usage | What it does |
|---------|-------|--------------|
| `!work` (`!w`) | `!work`, then `!w {choice number}` | Perform your job duties for currency (daily; PM'd a choice of chores) |
| `!volunteer` (`!v`) | `!volunteer {job}`, then `!v {choice number}` | Try a job you're not employed in (separate daily timer) |
| `!bank` (`!balance`, `!money`) | `!bank` or `!bank [user]Name[/user]` | See accumulated currencies, plus a count of each kind of collectible held |
| `!business` | `!business` | See what your employees have earned you (25% MANOR kickback from their `!work`) |

### The Collection

A collection holds every individually-numbered thing a resident owns. In the setting, the Chateau recognizes each as having a story and labels it with a **Storied Item Number**, or SIN. Bottles come from `!milk`; clothing comes from its asking and offering commands (`!panties` / `!givepanties` and so on), portraits from `!portrait` / `!giveportrait`, autographs from `!autograph` / `!giveautograph`, sheddings from `!shedding` / `!giveshedding`, used tissues from `!tissue` / `!givetissue`, and statuettes only from a resident who uses `!givestatuette`. `!work`, `!volunteer` and random events can hand some out too. Every item carries a permanent SIN and the resident it came from, and bottles additionally carry a corrupt/pure tag if the donor was far enough one way or the other. Numbers are drawn from one shared counter across all types, so SIN 1 is the oldest thing anyone holds rather than the oldest bottle.

| Command | Usage | What it does |
|---------|-------|--------------|
| `!collection` (`!bottles`) | `!collection` / `!collection {kind}` / `!collection {substance}` / `!collection {substance} [user]Name[/user]` | Look over everything you're holding, one section per kind of item (private reply) |
| `!drink` | `!drink` / `!drink {substance}` / `!drink SIN {number}` / `!drink {number}` | Drink one bottle (channel-only). Drinking moves the bottle to your empties, number and all. Corrupt/pure bottles shift you (up to 3/day); an addicting substance quiets the craving |
| `!binge` | `!binge {amount}` / `!binge {amount} {substance}` | Drink 2 to 10 of your newest full bottles at once (channel-only). Corruption works as in `!drink` and shares its daily limit. Each substance gets one addiction roll, 10% for every bottle of it, which deepens the addiction by one level or forms it |

`{kind}` is `bottles` (full ones), `empties`, `portraits`, `autographs`, `sheddings`, `tissues`, `statuettes` or an article of clothing (`panties`, `bras`, `socks`, `shoes`, `hats`), and narrows the readout to that section. Only bottles, empties and used tissues have a `{substance}`, so it narrows to those by consequence. A `[user]` tag narrows every section to the items that came from that resident.

`!drinkfrom` / `!letdrink` (Involved Interactions, above) skip the bottle entirely: stronger effects, drawn from the same daily corruption budget as `!drink`, but nothing lands in the collection and there is no SIN to keep.

Nothing in a collection can be sold to the Chateau. Items leave only by being passed to another resident with `!pay`, and each one records who held it before (`Collectible.pastHolders`, not shown anywhere).

Every section shares one row layout, built by `CollectionSection`; the subclasses listed in `CollectionSections` supply only what their kind has to say, and a `Collectible` subclass with no section fails a test rather than shipping invisible.

## Profile, Titles & Personalization

| Command | Usage | What it does |
|---------|-------|--------------|
| `!dossier` (`!profile`, `!bio`) | `!dossier` or `!dossier [user]Name[/user]` | A resident's public record: interactions, holdings, titles, lasting effects |
| `!titles` | `!titles` or `!titles [user]Name[/user]` | View all earned and granted titles |
| `!settitle` | `!settitle {slot} "{title}"` | Display a title in one of 9 dossier slots (or clear a slot) |
| `!seteicon` | see below | Pin your own eicon to an interaction or bodypart |
| `!setmark` | `!setmark [eicon]YourMark[/eicon]` | Legacy alias for `!seteicon mark` |
| `!preferences` (`!prefs`) | see below | Choose what suits your character, and what you always or never consent to |
| `!random` | `!random` / `!random <keyword/answer>` | Join the ambient random event happening in this channel |

### !preferences

Give the Chateau a standing answer. On its own, `!preferences` lists yours. Replies are always private, and it works in a channel or a direct message.

**Usage:** `!preferences {yes, no, warn, or ask} {what it's for}`, in any order. Add a resident's name to make it only about them.

| Answer | When someone asks you | In `!discover dare` |
|---|---|---|
| `ask` (or `default`) | You're asked, as now | Can come up |
| `yes` | The Chateau consents for you, if you've spoken in that channel in the last 30 minutes | Can come up |
| `warn` | You're asked, and they're told it isn't usually for you | Never comes up |
| `no` | Declined for you | Never comes up |

An answer can be for:

- an interaction, with its `!`: `!preferences yes !cuddle`
- a tier: `!preferences warn commitment`
- a resident: `!preferences yes Queen Contract`. A yes covers casual and involved interactions only
- a resident and anything else here: `!preferences yes Queen Contract !lap`
- a body part or fluid: `!preferences no tail` also declines commands that use yours. `yes wing` only means you have wings
- a scent, vice, curse or parasite: `!preferences no musk scent`. Add the kind when a word is more than one thing
- being billed with `!pay`: `!preferences yes Queen Contract bill`. Nothing broader covers bills
- being named in others' dares: `!preferences no dare`, or `!preferences no Queen Contract dare` for the dares of one resident

`!preferences ask all` goes back to being asked about every interaction, and `!preferences reset` forgets everything. Which answer wins when several apply is in [Resident-Preferences](specs/Resident-Preferences.md#which-answer-wins).

### !seteicon

Pin one of your own eicons to an interaction, or to one of your bodyparts.

**Usage:** `!seteicon {interaction} [eicon]YourEicon[/eicon]` or `!seteicon {bodypart} [eicon]YourEicon[/eicon]`
The name and the eicon can come in either order. Leave the eicon off to clear it (`!seteicon ass`), or send `!seteicon` alone to list everything you've set.

**Interaction eicons** show on that interaction's completion message. Mutual interactions (`!kiss`, `!cuddle`, `!handhold`, `!bond`) and group interactions show every participant's; `!climax`/`!climaxfor` show the one climaxing; `!drinkfrom`/`!letdrink` show the one drinking; `!pet` shows the one being petted; everything else shows the initiator's. The collection interactions (`!milk`, the clothing, portrait, autograph, shedding, tissue and statuette commands) are the other way round: the icon belongs to whoever the item came *from*, so yours says what your own milk or panties look like once someone else is holding them. Those icons follow the item everywhere it's named: every row of `!collection`, the `!drink` line, and the parcel description in a `!pay` — always beside the resident it came from. Each directional pair shares one stored icon — set it once with either name.

**Bodypart eicons** show whenever an interaction involves that part of your body. Any identifier in the `bodypart` category works — `!category bodypart` lists them.

| Interaction | Part | Whose eicon shows |
|---|---|---|
| `!mark`, `!golden`, `!break` | the typed part | the recipient's |
| `!consume` | the typed part | the initiator's |
| `!spank` | ass | the recipient's |
| `!feed` | mouth | the recipient's |
| `!milk` | breast | the recipient's |
| `!lick` | tongue | the initiator's |
| `!boobhat` | breast | the initiator's |
| `!handhold` | hand | both |

Bodypart eicons come after the interaction eicons on the message. A part you haven't set an eicon for simply shows nothing.

## Information Readouts

Chateau-wide reports, all read-only:

| Command | What it shows |
|---------|---------------|
| `!statistics` (`!stats`) | Chateau-wide statistics across every interaction |
| `!populations` | Current monsterized population by species |
| `!birthrates` | Every monster ever born, by species |
| `!flora` | Every plant ever cultivated |
| `!parasites` | Every parasite ever spread, current and lifetime |
| `!statues` | All currently petrified characters (`!statues {location}`) |
| `!payroll` | Current workforce and lifetime duties completed |
| `!economics` | Full per-currency wealth across all residents |
| `!bondtree` | Everyone connected to a resident by bonds, N degrees out |
| `!familytree` | A resident's family bonds, N degrees out |

### !discover

`!discover {subject}` rolls something out of the Chateau's own data and narrates it as a find. `!generate` does the same thing, and both work in a channel or a direct message. Nothing is invented or persisted: the species, jobs, rooms, objects and scents all come from the Identifiers collection, and `!discover offspring` reads a real birth out of the `BirthRecords` ledger.

| Subject | What it turns up |
|---------|------------------|
| `npc` (`!discover resident`, `!discover person`) | A species, a job, and what they are wearing |
| `encounter` (`!discover creature`) | Something waiting in one of the Chateau's rooms |
| `scene` (`!discover room`) | A room somebody has only just left: an object and a lingering scent |
| `offspring` (`!discover child`, `!discover birth`) | A real child born in the Chateau, naming both parents |
| `toy`, `restraint` | One item from a short hand-written list |
| `dare` | An interaction, the identifier it needs, and a resident who spoke in the channel lately, with the command to type. In a direct message, or with nobody around, an NPC and no command |
| `tease` | A touch with no command of its own, and a bodypart |

A dare is a light one unless a tier is named: `!discover dare casual`, `involved`, `commitment` or `consequence`. An interaction or an identifier narrows it too (`!discover dare mark neck`).

Any identifier category also works on its own (`!discover monster`, `!discover attire`, `!discover curse`), turning up a single entry with its description. Categories come from the database, so one added there is discoverable with no code change; `!category` lists them.

Any other word, before or after the subject, settles one of its rolls in advance, by identifier (`!discover npc harpy`, `!discover npc maid`) or by subcategory (`!discover encounter aquatic`, `!discover scene topfloor`). A word that is both, such as `dragon`, means the identifier. `!discover` with no subject lists what can be discovered.

## Chateau Admin Commands

| Command | Usage | What it does |
|---------|-------|--------------|
| `!namechange` (Admin) | `!namechange [user]OldUsername[/user] ...` | Update the database when a user changes their F-List username |
| `!setidentifiereicon` (Admin) | `!setidentifiereicon {identifier} [eicon]TheEicon[/eicon]` | Set the Chateau's bot-wide eicon for an identifier (shown in `!whatis`); leave the eicon off to clear |
| `!feedbacklist` (Admin) | `!feedbacklist [count]` | View recent `!feedback` submissions |

---

# Legacy Dicebot Commands

The dicebot half predates the Chateau help system; the commands below with usage strings carry full `!help` metadata, the rest respond to `!gamehelp` and their own error messages. All are stable and rarely change.

## Dice

| Command | Usage | What it does |
|---------|-------|--------------|
| `!roll` | `!roll {dice notation}` | Roll dice using standard notation (`3d6+5`, `5d10co7`, …). Limits: 200 dice, 400 total rolls, 10,000,000 sides |
| `!fitd` | `!fitd {number of dice}` | Forged in the Dark style dice pool |
| `!coinflip` | `!coinflip` | Flip a coin |
| `!tipdie` | `!tipdie {from}>{to}` | Adjust one die from the last roll |
| `!showlastroll` | `!showlastroll` | Show the last dice roll made |
| `!fen` | `!fen {FEN string}` | Display a chess board from FEN notation |

Related (no help metadata): `!luckforecast`, and the admin-only `!unlockdice`, which is left out of `!help`.

## Games

| Command | Usage | What it does |
|---------|-------|--------------|
| `!joingame` | `!joingame {game name}` or `!joingame {game name} {amount} {currency}` | Join or start a dice game (optionally wagering a Chateau currency) |
| `!startgame` | `!startgame {game name}` | Start the session once enough players joined |
| `!gamecommand` (`!gc`, `!g`) | `!gc {game name} {command}` | Send a game-specific command to the active session |
| `!gamestatus` | `!gamestatus {game name}` | Status of an active session |
| `!leavegame` | `!leavegame {game name}` | Leave a session you've joined |
| `!cancelgame` | `!cancelgame {game name}` | Cancel the active session |
| `!showgames` | `!showgames` | List every game type available |
| `!rock` / `!paper` / `!scissors` / `!lizard` / `!spock` | | Plays in an active Rock-Paper-Scissors game |

**Games available:** AlphaRoyale, Blackjack, BottleSpin, Chess, DungeonDelve, HighRoll, KingsGame, LiarsDice, Poker, PokerGame, PrizeRoll, RockPaperScissors, Roulette, SlamRoll (see `!showgames` / `!gamehelp`).

Related: `!addtogame`, `!removefromgame`, `!gamesessions`, `!gamehelp` / `!helpgame`, `!endhand`.

## Cards & Decks

Draw/play flow: `!drawcard`, `!showhand`, `!playcard`, `!discardcard`, `!hidecard`, `!movecard`, `!revealcard`, `!playfromdiscard`, `!takefromdiscard`, `!takefromplay`, `!discardfromplay`.
Deck management: `!shuffledeck`, `!shufflediscardintodeck`, `!resetdeck`, `!deckinfo`, `!decklist` (admin), `!deckjson`, `!showdecks`, `!showcardpiles`, `!cardinfo`.
Custom decks: `!savecustomdeck`, `!savecustomdecksimple`, `!mydecks`, `!deletecustomdeck`.

Deck types include playing cards, tarot, uno, and saved custom decks.

## Casino

The chip commands (piles, betting, codes, VelvetCuff purchases) were removed. Games are wagered in Chateau currencies through `!joingame`. Poker, Blackjack and DungeonDelve still run on the old chip code internally, so they can only be played without stakes.

Slots: `!slots`, `!slotsinfo` (cooldown and max multiplier are per-channel settings).

## Bot Administration

| Command | Usage | What it does |
|---------|-------|--------------|
| `!timeout` (op) | `!timeout [user]Name[/user] {seconds}` | Stop a resident from using the bot for a number of seconds; 0 lifts it |
| `!updatesetting` (op) | `!updatesetting {setting} {value}` | Change one of this channel's bot settings |
| `!viewsettings` (op) | `!viewsettings` | View this channel's bot settings, always by direct message. Sent as a direct message, it shows the Chateau's |
| `!setstartingchannel` (op) | `!setstartingchannel` | Add or remove this channel from the ones the bot joins on startup |
| `!leavethischannel` (op) | `!leavethischannel` | Have the bot leave this channel |
| `!joinchannel` (Admin) | `!joinchannel {channel id}` | Have the bot join a channel |
| `!setstatus` (Admin) | `!setstatus {message}` | Change the bot's F-Chat status message |

`!help` shows the op commands only to ops of the Chateau channel and to bot admins.

---

## Command Aliases

Many commands answer to a second name. Either name does exactly the same thing; the documentation is written under the full command.

| Full Command | Aliases |
|-------------|---------|
| `!bank` | `!balance`, `!money` |
| `!category` | `!list`, `!identifiers` |
| `!collection` | `!bottles` |
| `!climax` | `!cum` |
| `!climaxfor` | `!cumfor` |
| `!consent` | `!c`, `!accept` |
| `!cuddle` | `!hug` |
| `!discover` | `!generate` |
| `!dossier` | `!profile`, `!bio` |
| `!dressup` | `!dress` |
| `!employ` | `!hire` |
| `!feedback` | `!suggestion` |
| `!gamecommand` | `!gc`, `!g` |
| `!help` | `!commands` |
| `!identifier` | `!whatis` |
| `!no` | `!refuse`, `!decline` |
| `!oops` | `!o`, `!withdraw`, `!cancel` |
| `!preferences` | `!prefs` |
| `!statistics` | `!stats` |
| `!volunteer` | `!v` |
| `!work` | `!w` |

`!help` prints this same list from the commands themselves, so it's always current there.

## Tips

### Case Sensitivity

Commands are **case-insensitive** (`!KISS`, `!Kiss`, `!kiss` all work). Bare-name targeting is case-insensitive too.

### Cooldowns

If an interaction tells you the clerks were "still busy processing", you've hit a recording cooldown. Each interaction states its own cooldown in its consent prompt and in `!help {command}` — casuals recover in minutes, commitment acts in a day, consequences in a week. Slots and `!work` have their own timers.

### Permissions

Some commands require special permissions:

- **Bot Admin:** Defined in account_settings.txt (`AdminCharacters`)
- **Channel Op:** F-List channel operators
- **Registered:** Chateau commands need `!joinchateau`

## See Also

- [Interaction System](Interaction-System) - Detailed interaction mechanics
- [Dice and Games](Dice-and-Games) - Game rules and dice systems
- [Installation and Setup](Installation-and-Setup) - Channel configuration
