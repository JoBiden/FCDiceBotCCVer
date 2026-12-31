// Retires the "hats" currency, now that hats are a collectible.
//
//   mongosh ChateauDb scripts/remove-hats-currency.js                          (reports only)
//   mongosh ChateauDb --eval "var APPLY=true" scripts/remove-hats-currency.js  (writes)
//
// Refuses to run if anyone holds hats. Safe to run twice. Swaps the reward in the duties that
// paid it, then deletes the currency identifier.

const apply = typeof APPLY !== "undefined" && APPLY === true;

// Duty label -> the currency paid instead, keeping the weight and amounts. null drops the reward.
const REPLACEMENTS = { "RecoverArtifact": "trophies", "placeholder-stylist": null };

const holders = db.RegisteredProfiles.countDocuments({ "currencies.hats": { $exists: true, $ne: 0 } });
if (holders > 0) throw new Error(holders + " resident(s) hold hats. Nothing was changed.");

const duties = db.Duties.find().toArray().filter(d =>
    Object.values(d.dutyResults || {}).some(r => Object.values(r.rewardList || {}).some(v => v.currency === "hats")));
const unknown = duties.filter(d => !(d.label in REPLACEMENTS)).map(d => d.label);
if (unknown.length > 0) throw new Error("No replacement chosen for: " + unknown.join(", ") + ". Nothing was changed.");

for (const to of Object.values(REPLACEMENTS).filter(Boolean)) {
    if (!db.Identifiers.findOne({ type: to, categories: "currency" })) throw new Error("Not a currency: " + to);
}

duties.forEach(duty => {
    const to = REPLACEMENTS[duty.label];
    Object.values(duty.dutyResults).forEach(result => {
        const kept = {};
        Object.entries(result.rewardList || {}).forEach(([key, reward]) => {
            if (reward.currency !== "hats") { kept[key] = reward; return; }
            if (!to) return;
            if (Object.values(result.rewardList).some(v => v.currency === to)) {
                throw new Error(duty.label + " / " + result.choiceName + " already pays " + to);
            }
            kept[to] = Object.assign({}, reward, { currency: to });
        });
        result.rewardList = kept;
        print(duty.label + " / " + result.choiceName + ": " + Object.keys(kept).join(", "));
    });
    if (apply) db.Duties.updateOne({ _id: duty._id }, { $set: { dutyResults: duty.dutyResults } });
});

const identifiers = db.Identifiers.countDocuments({ type: "hats", categories: ["currency"] });
if (apply) db.Identifiers.deleteMany({ type: "hats", categories: ["currency"] });
print((apply ? "Updated " : "Would update ") + duties.length + " duties and "
    + (apply ? "deleted " : "delete ") + identifiers + " currency identifier(s).");
