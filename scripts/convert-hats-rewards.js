// Turns the "hats" currency into the hat collectible: duties that paid it hand out one hat at the
// same odds, and the currency identifier is deleted. Safe to run twice.
//
//   mongosh ChateauDb scripts/convert-hats-rewards.js                          (reports only)
//   mongosh ChateauDb --eval "var APPLY=true" scripts/convert-hats-rewards.js  (writes)
//
// Run it at deploy, with the old bot stopped: a build without collectible rewards can't read a
// duty that has one. Refuses to run if anyone holds hats, or if a random event pays them.

const apply = typeof APPLY !== "undefined" && APPLY === true;

const holders = db.RegisteredProfiles.countDocuments({ "currencies.hats": { $exists: true, $ne: 0 } });
if (holders > 0) throw new Error(holders + " resident(s) hold hats. Nothing was changed.");
const events = db.RandomEvents.countDocuments({ "outcomes.rewards": { $elemMatch: { type: "currency", key: "hats" } } });
if (events > 0) throw new Error(events + " random event(s) pay hats. Nothing was changed.");

// Works out every change before writing any, so a refusal leaves everything as it was.
function convert(where, results) {
    let changed = 0;
    Object.values(results || {}).forEach(result => {
        const rewards = Object.entries(result.rewardList || {});
        if (!rewards.some(([, r]) => r.currency === "hats")) return;
        if (!rewards.some(([, r]) => r.currency && r.currency !== "hats")) {
            throw new Error(where + " / " + result.choiceName + " pays nothing but hats. Nothing was changed.");
        }
        const kept = {};
        rewards.forEach(([key, r]) => {
            if (r.currency === "hats") kept.hat = { collectible: "hat", weight: r.weight, min: 1, max: 1 };
            else kept[key] = r;
        });
        result.rewardList = kept;
        changed++;
        print(where + " / " + result.choiceName + ": " + Object.keys(kept).join(", "));
    });
    return changed;
}

const updates = [];
["Duties", "PendingDuties"].forEach(name => db[name].find().forEach(doc => {
    if (convert(name + " " + (doc.label || doc.dutyLabel), doc.dutyResults) > 0) updates.push([name, doc]);
}));

if (apply) {
    updates.forEach(([name, doc]) => db[name].updateOne({ _id: doc._id }, { $set: { dutyResults: doc.dutyResults } }));
}
const identifiers = db.Identifiers.countDocuments({ type: "hats", categories: ["currency"] });
if (apply) db.Identifiers.deleteMany({ type: "hats", categories: ["currency"] });
print((apply ? "Updated " : "Would update ") + updates.length + " document(s) and "
    + (apply ? "deleted " : "delete ") + identifiers + " currency identifier(s).");
