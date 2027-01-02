/*
 * Mark the species with no fleshy body as having no breasts or genitals, so that !discover dare
 * doesn't give them any on account of their F-List gender.
 *
 * Adds to missingParts and keeps what is already there. seed-species-bodies.js can't do this,
 * since it leaves alone any field that is already set.
 *
 * Run with mongosh. DRY_RUN reports what would change; set it to false to write:
 *   mongosh "mongodb://localhost:27017" scripts/seed-fleshless-species.js
 *   mongosh "mongodb://localhost:27017" --eval "var DRY_RUN=false" scripts/seed-fleshless-species.js
 *
 * Safe to re-run, and safe before or after the deploy.
 */

const DB_NAME = "ChateauDb";
const dryRun = typeof DRY_RUN === "undefined" ? true : DRY_RUN;

const SPECIES = ["armor", "beholder", "chomp", "skeleton", "sword"];
const PARTS = ["breast", "dick", "ball", "pussy"];

const identifiers = db.getSiblingDB(DB_NAME).getCollection("Identifiers");

for (const type of SPECIES) {
    const doc = identifiers.findOne({ type: type, categories: "monster" });
    if (!doc) { print(type + ": no such monster"); continue; }

    const adding = PARTS.filter(p => !(doc.missingParts || []).includes(p));
    if (adding.length === 0) { print(type + ": already done"); continue; }

    if (!dryRun) identifiers.updateOne({ _id: doc._id }, { $addToSet: { missingParts: { $each: adding } } });
    print((dryRun ? "[dry run] " : "") + type + ": adding " + adding.join(", "));
}
