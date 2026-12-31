# NPC Cast

**Status:** Implemented.

The Chateau's own characters. Duties and random events can hand out portraits of them, and
autographs, sheddings, used tissues and clothing from them.

Each is a registered profile marked `Profile.isNpc`, added by `scripts/register-npcs.js`, with a real
F-List profile created by the owner so no resident can ever take the name. Their species, outfit,
eicons and display name work like anyone else's, so nothing that names or shows a resident treats
them differently. `ChateauCollectible.Find` decides who can get what from whom.

Their autograph lines are in `Profile.autographLines`, written in the script with the color the NPC
speaks in. `Autograph.DateToken` in a line becomes the day it was given. Running the script again
leaves lines that are already there alone, so later changes are made in the database. The substances
on their used tissues are in `Profile.tissueSubstances`, handled the same way. Rona's goo is web fluid.

## Voices

The owner's notes on how each one behaves and speaks, for anything written for them.

| NPC | Text color | Voice |
|---|---|---|
| Rona | blue (not cyan) | Speaks like a Greek oracle, knowing, of the weave of fate and how interwoven our lives are: predictable, but always fascinating. "You're going to look ravishing in this dress for your date next week... ah, but you don't know who's asking yet, it will be ready when you do." |
| Gort | orange | Sesquipedalian, pontificating and elucidating for his enraptured audience. |
| Felix | cyan | Rat speak, "yes yes", very blunt, but also like stage magic. "You drink potion, poof, alakabig!" |
| Jasper (Jazz) | brown | A western gal who talks mighty fine. Sweet as a peach, but sometimes a bit gullible. |
| Jezzabelle | black | Will get it done, and will tell you straight: if you don't do it right, you'll regret it a month down the line. |
| Tinkerspark | green | A little rambly, a bit technical, not afraid to tell you the problem is the zappospurt, and exactly how many months until it needs recalibrating. |
| Chroma | none | Mute. Pantomimes with color-shifting tentacles, creating visuals rather than words, with some exception for numbers. |
