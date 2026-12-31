// Brings stored records in line with !forcedrink becoming !letdrink, and softens one outfit
// description that said "forces". Safe to run twice.
//
//   mongosh ChateauDb scripts/rename-forcedrink.js                          (reports only)
//   mongosh ChateauDb --eval "var APPLY=true" scripts/rename-forcedrink.js  (writes)
//
// Run it at deploy, with the old bot stopped.

const apply = typeof APPLY !== "undefined" && APPLY === true;

function update(collection, filter, change) {
    const found = db[collection].countDocuments(filter);
    if (apply) db[collection].updateMany(filter, change);
    print((apply ? "Updated " : "Would update ") + found + " in " + collection);
}

update("Interactions", { type: "forcedrink" }, { $set: { type: "letdrink" } });
update("PendingCommands", { "pendingInteraction.type": "forcedrink" }, { $set: { "pendingInteraction.type": "letdrink" } });
update("Pledges", { interactionType: "forcedrink" }, { $set: { interactionType: "letdrink" } });

const forces = "padded leather that forces you into the pose";
const suit = db.Identifiers.findOne({ type: "bitchsuit", categories: "attire" });
if (suit && suit.description.includes(forces)) {
    update("Identifiers", { _id: suit._id },
        { $set: { description: suit.description.replace(forces, "padded leather that keeps you in the pose") } });
}
