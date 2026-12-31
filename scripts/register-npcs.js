// Registers the Chateau's NPCs as residents. Each one has a real F-List profile, so its name can't
// be taken. A profile that already exists is only marked as an NPC, so anything set on it since
// survives, and this is safe to run again after adding one below.
//
//   mongosh ChateauDb scripts/register-npcs.js
//
// attire must be an attire identifier. monster is free text, worded as a portrait reads it.

const cast = [
    { userName: "Rona NPC", displayName: "Rona", monster: "drider", attire: "formal" },
    { userName: "Gort NPC", displayName: "Gort", monster: "cyclops", attire: "bottomless" },
    { userName: "Felix NPC", displayName: "Felix", monster: "rat", attire: "cosplay" },
    { userName: "Jasper NPC", displayName: "Jasper", monster: "horse girl", attire: "western" },
    { userName: "Jezzabelle NPC", displayName: "Jezzabelle", monster: "cow girl", attire: "western" },
    { userName: "Tinkerspark NPC", displayName: "Tinkerspark", monster: "gnome", attire: "practical" },
    { userName: "Chroma NPC", displayName: "Chroma", monster: "octopus", attire: "swimsuit" },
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
});
print("Registered " + added + " NPC(s). The Chateau now has " + db.RegisteredProfiles.countDocuments({ isNpc: true }) + ".");
