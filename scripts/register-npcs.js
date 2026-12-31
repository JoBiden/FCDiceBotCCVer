// Registers the Chateau's NPCs as residents. Each one has a real F-List profile, so its name can't
// be taken. A profile that already exists is only marked as an NPC and given its autograph lines if it
// has none, so anything set on it since survives, and this is safe to run again after adding one below.
//
//   mongosh ChateauDb scripts/register-npcs.js
//
// attire must be an attire identifier. monster is free text, worded as a portrait reads it.
// autographs are the lines a duty or event picks from, in the color that NPC speaks in. {date} becomes
// the day the autograph is given. Chroma is mute, so his have no color.

const cast = [
    { userName: "Rona NPC", displayName: "Rona", monster: "drider", attire: "formal", autographs: [
        "[color=blue]{date}, just as I foresaw[/color]",
        "[color=blue]May you enjoy wearing my clothes as much as you enjoy taking them off[/color]"] },
    { userName: "Gort NPC", displayName: "Gort", monster: "cyclops", attire: "bottomless", autographs: [
        "[color=orange]Hope you don't have hippopotomonstrosesquippedaliophobia![/color]",
        "[color=orange]A fascinating cultural exchange![/color]"] },
    { userName: "Felix NPC", displayName: "Felix", monster: "rat", attire: "cosplay", autographs: [
        "[color=cyan]Yes, open says a me![/color]",
        "[color=cyan]I write name words, now you do test![/color]"] },
    { userName: "Jasper NPC", displayName: "Jasper", monster: "horse girl", attire: "western", autographs: [
        "[color=brown](AKA Jazz ♥)[/color]",
        "[color=brown]Happy to take you for a ride, sunshine![/color]"] },
    { userName: "Jezzabelle NPC", displayName: "Jezzabelle", monster: "cow girl", attire: "western", autographs: [
        "[color=black]This signature not approved for sale, pro bono exchange only[/color]",
        "[color=black]You know who else is black and white?~[/color]"] },
    { userName: "Tinkerspark NPC", displayName: "Tinkerspark", monster: "gnome", attire: "practical", autographs: [
        "[color=green]Turn it off and on again before you contact me, or work will be filed ID10T[/color]",
        "[color=green]Don't trust unicorns, kiddo.[/color]"] },
    { userName: "Chroma NPC", displayName: "Chroma", monster: "octopus", attire: "swimsuit", autographs: [
        "[eicon]rainbowheart[/eicon]",
        "~(°o°)~"] },
];

const unknown = cast.filter(npc => !db.Identifiers.findOne({ type: npc.attire, categories: "attire" }));
if (unknown.length > 0) throw new Error("No such attire: " + unknown.map(npc => npc.attire).join(", ") + ". Nothing was changed.");

let added = 0;
cast.forEach(npc => {
    added += db.RegisteredProfiles.updateOne({ userName: npc.userName }, {
        $set: { isNpc: true },
        $setOnInsert: {
            displayName: npc.displayName,
            characteristics: { monster: npc.monster, attire: npc.attire },
            counts: {}, lists: {}, timers: {}, currencies: {}, escrow: {}, jobExperience: {}, titles: [],
            displayedTitleSlots: Array(9).fill(NumberInt(-1)), pregnancies: [], dailyMagnitudes: {},
            collectibles: [], trainings: {}, dailyClimaxCounts: {}, employeeEarnings: {},
        },
    }, { upsert: true }).upsertedCount;
    db.RegisteredProfiles.updateOne({ userName: npc.userName, autographLines: { $exists: false } }, { $set: { autographLines: npc.autographs } });
});
print("Registered " + added + " NPC(s). The Chateau now has " + db.RegisteredProfiles.countDocuments({ isNpc: true }) + ".");
