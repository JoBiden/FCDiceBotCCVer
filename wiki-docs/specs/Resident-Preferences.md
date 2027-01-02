# Resident Preferences (`!preferences`)

**Status:** Implemented.

**Depends on:** [Discovery](Discovery.md), [Group-Interactions-And-Pending-Lifecycle](Group-Interactions-And-Pending-Lifecycle.md)

Residents get one command, `!preferences`, for two things: what fits their character, and what they always, rarely or never consent to. Each interaction gets one of four answers, `ask`, `yes`, `warn` or `no`, for everyone or for one person. `!discover dare` goes by the same answers.

## Decisions

All made by the owner on 2027-01-01.

- **A yes to a whole person stops at involved.** Commitment and consequence need naming, such as `yes Queen Contract !monsterize` or `yes Queen Contract consequence`.
- **Bills are opt-in by name only.** A bill is a negative `!pay`, which asks the other resident for currency or items. No yes to a person, a tier or `!pay` covers it. Only `yes bill` or `yes Queen Contract bill` does, and the reply warns what that allows.
- **`no wing` also declines real commands that use their wing**, such as `!break`, and `warn wing` warns. `yes wing` only means "I have wings" and never consents to anything.
- **A no also keeps that dare from the resident who set it.** Someone with `no !spank` is neither spanked nor dared to spank, but can still ask for that dare by name.
- **`default` means the same as `ask` everywhere**, and `reset` forgets every answer.

Settled earlier the same day: the four answers and combining them with a person, F-List gender as a default, answers surviving `!monsterize` with a notice, and the 30-minute activity window.

## What residents can set

| Answer | When someone asks them | In dares |
| --- | --- | --- |
| `ask` (default) | The usual consent prompt | Can come up |
| `yes` | Consents for them, if they spoke in that channel in the last 30 minutes. Otherwise it asks as usual | Can come up |
| `warn` | The initiator gets a private heads-up, and the prompt is posted as usual | Never comes up |
| `no` | Declined straight away, as if they had typed `!no` | Never comes up |

An answer can be given to any of these:

| Target | Example |
| --- | --- |
| An interaction | `!preferences yes !cuddle` |
| A tier | `!preferences warn commitment` |
| A person | `!preferences no Some Resident` |
| A person and any other target here | `!preferences yes Queen Contract !lap` |
| A body part or fluid | `!preferences no tail` |
| A scent, vice, curse or parasite | `!preferences no musk` |
| Being billed | `!preferences yes Queen Contract bill` |
| Being named in others' dares | `!preferences no dare` |

For body parts and fluids, `yes` means they have it, and `ask` goes back to their species and gender. For scents, vices, curses and parasites, the answers work as they do for an interaction: `yes` to a curse consents to being cursed with that one.

Parts and fluids are whatever the database lists as `bodypart` and `substance`, so new ones work without a code change.

## The command

- `!preferences` lists what the Chateau currently assumes, and which answers are the resident's own.
- `!preferences yes wing tail` sets several things at once.
- `!preferences no breast !spank` mixes kinds.
- `!preferences ask all` goes back to asking about every interaction. Body parts, fluids and dares stay as they were. `!preferences reset` forgets everything.

Rules:

- **Order doesn't matter.** `Queen Contract !lap yes` is the same as `yes !lap Queen Contract`. Each message takes one answer and at most one person, because more could only be told apart by order.
- **Interactions keep their `!`.** Milk is both a fluid and a command, so `no milk` is the fluid and `no !milk` is the interaction.
- **Shared names need their kind.** If a word is, say, both a fluid and a vice, the bot changes nothing and asks for the kind to be added: `no milk fluid`.
- **Each command has its own answer.** An answer is about someone typing that command at you. `!bra` asks for yours and `!givebra` offers theirs, so they are set separately.
- **People can be named the usual ways**, by bare name or `[user]` tag.
- **Unknown words change nothing.** The reply names the words it couldn't read, so a typo never half-applies.
- **Replies are always private**, even when the command is typed in a channel. Preferences don't appear in `!dossier`.

## Which answer wins

1. An answer for this person and the exact thing involved (a part, fluid, scent, vice, curse or parasite).
2. An answer for this person and this interaction, or else this tier.
3. Otherwise, the more cautious of two answers: the one for this person, and the one for the exact thing, or else the interaction, or else its tier. From most to least cautious: `no`, `warn`, `ask`, `yes`.
4. `ask`, if nothing was set.

So `yes Queen Contract` with `no !spank` still declines her `!spank`, until the resident adds `yes Queen Contract !spank`.

Because the exact thing beats its interaction, `no !dose` with a yes to one vice allows only that vice.

A `no` or `warn` on an exact thing also counts against step 2, so `yes Queen Contract !curse` doesn't let through a curse the resident said no to. Only step 1 lifts it. A `yes` to a body part or fluid is never counted here, since it isn't consent.

## How a real request changes

- **Yes** skips the prompt and posts the result straight away, with a small note that it was a standing yes. Cooldowns, curses, breaks and daily limits still apply.
- **The 30 minutes** use the list `!discover dare` already keeps of who spoke in each channel. It is empty after a bot restart, so a yes asks as usual until the resident next speaks.
- **Warn** never holds up the request. The initiator can still take it back with `!oops`.
- **No** posts the same line as a typed `!no`, so nothing in it says the answer was automatic. It works whether or not the resident is around.
- **Groups** apply each person's answer to their own seat. A yes fills the seat, a no drops it, and the rest carry on.
- **Self-targeting** commands and game wagers don't change.

## After `!monsterize`

Answers stay as they are. If any body part or fluid answer disagrees with the new species, the resident gets a private message listing each one and the exact command to follow the new species instead. Nobody gets a message when nothing disagrees.

## How a dare decides

For each body part or fluid, the first of these with an answer wins:

1. The resident's own `yes`, `warn` or `no`.
2. Their species' `fluids`, `extraParts` and `missingParts`.
3. Their F-List gender, for breasts and genitals only.
4. Today's fallback: a human body, saliva and sweat, with no breasts or genitals assumed.

Other rules:

- A `warn` or `no` from either resident takes the interaction out of that dare, including answers they set about each other.
- A partner's `warn` or `no` beats a part or interaction named by the asker. `!discover dare wing` otherwise ignores fit for named parts.
- An asker who names a part or interaction overrides their own answer, since they just asked for it.
- `no dare` keeps a resident's name out of everyone's dares. An answer about one resident's dares beats it, so `no dare` with `yes Queen Contract dare` leaves only hers. It covers being named only: dares they ask for themselves don't change.
- When nobody present fits, the dare falls back to an NPC, as it does now. It never says that someone's preferences were the reason.
- A `yes` never brings a heavier tier into a dare that didn't ask for one.
- NPCs keep the fluid lists written for them.
- `!discover tease` names nobody, so it doesn't change.

## Gender as a default

F-Chat sends the gender of every online character when the bot connects (`LIS`) and when someone logs in (`NLN`). Reading them costs no extra requests.

| F-List gender | Assumed |
| --- | --- |
| Female | breast, pussy |
| Male | dick, ball |
| Herm | breast, dick, ball, pussy |
| Male-Herm | dick, ball, pussy |
| Shemale | breast, dick, ball |
| Cunt-boy | pussy |
| Transgender, None, anything else | nothing |

- Gender is kept in memory only and never saved. Anyone who can be dared has just spoken, so they are online and known.
- Gender adds parts, never fluids. Milk or cum needs a species default or the resident's `yes`.
- Species without a fleshy body (sword, beholder, chomp, armor, skeleton) ignore gender. Their `missingParts` include breasts and genitals.
- The gender spellings are F-List's own, matched without regard to case. One that isn't in the table assumes nothing. [Published client code](https://beta.pkg.go.dev/github.com/kusubooru/eribo/flist) confirms the message shape and four of the names: Female, Male, Herm and Cunt-boy.

## What else F-List exposes

The bot could fetch a whole profile, but this spec leaves that out. F-List's [`character-data.php`](https://wiki.f-list.net/Json_endpoints) returns the description, profile fields, kinks, custom kinks and images for one named character per request.

- It needs an account ticket, which lasts 30 minutes. The bot only fetches one when it connects.
- Profile fields arrive as ids that a second endpoint translates, and the species field is free text that would have to be matched to our monsters.
- The page states no request limit, so that would need checking with F-List first.
- Reading someone's kinks without being asked may feel intrusive.

Queued for its own spec: a resident-requested import, which would read the resident's own profile once, when they ask, and suggest answers for them to confirm.

## Bot text

**`!preferences` on its own** (a succubus listed as Female)

> **Your Preferences**
>
> Only you can see these.
>
> Body: breast, horn, pussy, wing, and everything a human has
>
> Fluids: Lust Essence, saliva, sweat
>
> Always yes: !cuddle, !lap from Queen Contract
>
> Warn first: commitment
>
> Always no: !spank, tail
>
> We ask you each time for anything not specified here. Change anything with !preferences and yes, no, warn, or ask.

**Saved, for interactions, tiers and people**

| Answer | Reply |
| --- | --- |
| `yes` | Noted! We'll !consent to !lap from Queen Contract for you, as long as you've spoken in the channel in the last 30 minutes. |
| `yes` to a whole person | Noted! We'll !consent to casual and involved interactions from Queen Contract for you, as long as you've spoken in the channel in the last 30 minutes. Anything heavier still needs your !consent, unless you name it here. |
| `warn` | Noted! We'll let residents know that !spank isn't usually for you, and still ask you each time. |
| `no` | Noted! We'll turn down !spank for you from now on. |
| `ask` | Noted! We'll ask you about !spank each time. |
| `ask all` | Noted! We'll ask you about every interaction from now on. Your body parts, fluids, and dares stay as they were. |
| `reset` | All forgotten! We'll ask you about everything, and go by your species and F-List gender. |
| yes to bills from one person | Noted, but be careful with this one! Queen Contract can now bill you for any amount of currency and anything in your collection, and we'll hand it over without asking, as long as you've spoken in the channel in the last 30 minutes. If that's not the thrill you're after, send: !preferences ask Queen Contract bill |
| yes to bills from anyone | Noted, but be careful with this one! Any resident can now bill you for any amount of currency and anything in your collection, and we'll hand it over without asking, as long as you've spoken in the channel in the last 30 minutes. If that's not the thrill you're after, send: !preferences ask bill |

A reply about one resident names them: "We'll let Queen Contract know that !spank isn't usually for you", "We'll turn down everything from Queen Contract for you from now on." `default` gets the same replies as `ask`. A scent, vice, curse or parasite uses these replies too, named with its command: "We'll turn down !curse with baldness for you from now on."

**Saved, for body parts and fluids**

| Answer | Reply |
| --- | --- |
| `yes` | Noted! We'll remember your wing and tail. |
| `warn` | Noted! We'll let residents know that anything calling for your tail isn't usually for you, and still ask you each time. |
| `no` | Noted! We'll turn down anything that calls for your tail. |
| `ask` or `default` | Noted! We'll go by your species and F-List gender again for your tail. |

**Saved, for dares**

> Noted! We'll keep your name out of other residents' dares.

> Noted! Your name can come up in other residents' dares again.

> Noted! We'll keep your name out of dares for Queen Contract.

> Noted! Your name can come up in dares for Queen Contract again.

**Added in small print under a result that used a standing yes**

> Alice has a standing yes for this.

**Heads-up to the initiator, for `warn`**

> Just so you know, Alice doesn't usually go for this. We've asked them anyway, but you can take it back with !oops.

**Declined by a standing `no`** (the existing `!no` line, unchanged)

> Looks like Alice isn't in the mood. Remember, it's not true consent if you can't say 'no'!

**After `!monsterize`, when something disagrees**

> Enjoy your new body! A few of your preferences don't match your new species, dragon:
>
> You said no to tail, but this species has it.
>
> You said yes to goo, but this species doesn't make it.
>
> Keep them if they still suit you. To go by your new species instead, send: !preferences default tail goo

**Not understood**

> We have no records of 'wnig', so nothing was changed. Try !category bodypart or !category substance to see what we know, and put a ! in front of interactions, like !spank.

**A word with more than one meaning**

> We know 'milk' as more than one thing: a fluid and a vice. Add the one you mean, for example: !preferences no milk fluid

**No answer given, or more than one**

> Give us one answer at a time: yes, no, warn, or ask, and then what it's for. For example: !preferences no tail

**`!help` short description**

> Choose what suits your character, and what you always or never consent to

**Two residents in one message**

> Name one resident at a time, so we know who each answer is for. For example: !preferences yes Queen Contract !lap

**`yes` or `ask` to a part for one resident**, which lifts a `no` for everyone

> Noted! We'll go by your other answers when something from Queen Contract calls for your tail.

The readout also has a "Still ask" line, for an `ask` that stands against something broader, such as `ask !mark` with `warn commitment`. Species with less than a human body read "everything a human has except arm or hand".

## How it's built

- **Storage.** `Profile.preferences`, an optional list with one entry per answer: person (optional), kind, name, answer. People are stored by login name, so `!rename` doesn't break them, and `!namechange` updates them. No migration. An `ask` is stored only where something broader would answer instead.
- **One doorway for requests.** Every command that needs another resident's consent goes through `ConsentRequests.Post` (`PostGroup` for a group), which applies the answers and otherwise saves the request and posts its prompt. A command must not save a `PendingCommand` itself.
- **Standing yes.** The saved request goes to `ChateauConsent.ProcessOneToOneSeat`, so validation, pledges, titles and eicons work as they do for a typed `!consent`. One that couldn't go ahead, because of a cooldown or a broken part, is asked as usual.
- **Which parts count.** `ConsentAsk` lists the commands that name something of the recipient's: `!mark`, `!golden` and `!break` (parts), `!milk` and `!drinkfrom` (fluids), `!odorize`, `!dose`, `!curse` and `!infest`. In `!feed`, `!letdrink` and `!consume` it belongs to whoever typed the command, so the recipient's answers don't apply. Nor do they to parts a command only implies, such as hands in `!handhold`.
- **Fit.** `SpeciesBody` is the one place that decides what a resident has.
- **Gender.** `CharacterGenders` reads `LIS`, `NLN` and `FLN`, and is locked the way `RecentSpeakers` is.
- **Species without a fleshy body** get their extra `missingParts` from `scripts/seed-fleshless-species.js`.

## Differences from the original spec

- Naming the command settles a shared name, and narrows the answer to that one thing: `yes !dose milk` is about that vice, not about every `!dose`.
- A `no` or `warn` to a part never softens a stricter answer to its interaction: `no !mark` with `warn tail` still declines.
- An asker who names a tier (`!discover dare commitment`) overrides their own answer to that tier, as with a named part or interaction.
- "from", "with" and "and" are ignored, so the phrases in the readout can be typed back.

## Files

| File | Role |
|------|------|
| `FChatDicebot/BotCommands/ChateauPreferences.cs` | The command |
| `FChatDicebot/Preferences/PreferenceRequest.cs` | `PreferenceReader`: what was typed, in any order |
| `FChatDicebot/Preferences/PreferenceRules.cs` | Which answer wins, and saving one |
| `FChatDicebot/Preferences/PreferenceText.cs` | Everything it says |
| `FChatDicebot/BotCommands/Support/ConsentRequests.cs` | The doorway every consent request goes through |
| `FChatDicebot/BotCommands/Support/CasualGroupCommandSupport.cs` | Groups: drops refusals before anyone is asked |
| `FChatDicebot/BotCommands/ChateauConsent.cs` | Sends the notice after `!monsterize` |
| `FChatDicebot/BotCommands/Discovery/SpeciesBody.cs`, `DareDiscovery.cs` | What a resident has, and dares |
| `FChatDicebot/CharacterGenders.cs`, `BotMain.cs` | F-List gender |
| `FChatDicebot/Model/ChateauDB.cs` | `ResidentPreference` |
| `scripts/seed-fleshless-species.js` | No breasts or genitals for armor, beholder, chomp, skeleton and sword |
| `FChatDicebot.Tests/Unit/Preferencerulestests.cs` | Every step of "Which answer wins", and bills |
| `FChatDicebot.Tests/Unit/Preferencereadertests.cs` | Word order, shared names, names, keyword clashes |
| `FChatDicebot.Tests/Unit/Consentrequesttests.cs` | Real commands: the 30-minute edge, groups, bills, `!monsterize` |
| `FChatDicebot.Tests/Unit/Chateaupreferencestests.cs` | Every reply, word for word |
| `FChatDicebot.Tests/Unit/Discoverdaretests.cs` | Dares and gender |

## Not included

- Importing answers from an F-List profile, which is listed in [Feature-Requests](../Feature-Requests.md).
- Changes to what species shed, or to used tissues.
- Answers for particular species, jobs, outfits and other things a command can name. They could be added the same way later.
- Seeing anyone else's preferences.
