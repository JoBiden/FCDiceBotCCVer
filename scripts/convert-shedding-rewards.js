// Turns the "feathers", "scales" and "horns" currencies into sheddings: each duty reward that paid
// one hands out a single shedding at the same odds, and the currency identifiers are deleted. Safe
// to run twice.
//
//   mongosh ChateauDb scripts/convert-shedding-rewards.js                          (reports only)
//   mongosh ChateauDb --eval "var APPLY=true" scripts/convert-shedding-rewards.js  (writes)
//
// Run it at deploy, with the old bot stopped. Refuses to run if anyone holds one of the currencies,
// or if a random event pays them.

const apply = typeof APPLY !== "undefined" && APPLY === true;
const PIECES = { feathers: "feather", scales: "scale", horns: "horn" };
const CURRENCIES = Object.keys(PIECES);

// Choices whose scene suits another piece better.
const BY_CHOICE = {
    "placeholder-gardener / Flower Beds": "petal",
    "placeholder-seedbed / Voracious Brood": "bit of shell",
    "EssenceDistillation / Quality Enhancement": "bead of slime",
};

CURRENCIES.forEach(currency => {
    const holders = db.RegisteredProfiles.countDocuments({ ["currencies." + currency]: { $exists: true, $ne: 0 } });
    if (holders > 0) throw new Error(holders + " resident(s) hold " + currency + ". Nothing was changed.");
    const events = db.RandomEvents.countDocuments({ "outcomes.rewards": { $elemMatch: { type: "currency", key: currency } } });
    if (events > 0) throw new Error(events + " random event(s) pay " + currency + ". Nothing was changed.");
});

// Works out every change before writing any, so a refusal leaves everything as it was.
function convert(where, label, results) {
    let changed = 0;
    Object.values(results || {}).forEach(result => {
        const choice = label + " / " + result.choiceName;
        const rewards = Object.entries(result.rewardList || {});
        if (!rewards.some(([, r]) => CURRENCIES.includes(r.currency))) return;
        if (!rewards.some(([, r]) => r.currency && !CURRENCIES.includes(r.currency))) {
            throw new Error(where + " " + choice + " would pay nothing but sheddings. Nothing was changed.");
        }
        const kept = {};
        rewards.forEach(([key, r]) => {
            if (!CURRENCIES.includes(r.currency)) { kept[key] = r; return; }
            const piece = BY_CHOICE[choice] || PIECES[r.currency];
            if (kept[piece]) throw new Error(where + " " + choice + " would pay " + piece + " twice. Nothing was changed.");
            kept[piece] = { collectible: piece, weight: r.weight, min: 1, max: 1 };
        });
        result.rewardList = kept;
        changed++;
        print(where + " " + choice + ": " + Object.keys(kept).join(", "));
    });
    return changed;
}

const updates = [];
[["Duties", "label"], ["PendingDuties", "dutyLabel"]].forEach(([name, label]) => db[name].find().forEach(doc => {
    if (convert(name, doc[label], doc.dutyResults) > 0) updates.push([name, doc]);
}));

const currencies = { type: { $in: CURRENCIES }, categories: ["currency"] };
const identifiers = db.Identifiers.countDocuments(currencies);
if (apply) {
    updates.forEach(([name, doc]) => db[name].updateOne({ _id: doc._id }, { $set: { dutyResults: doc.dutyResults } }));
    db.Identifiers.deleteMany(currencies);
}
print((apply ? "Updated " : "Would update ") + updates.length + " document(s) and "
    + (apply ? "deleted " : "delete ") + identifiers + " currency identifier(s).");
