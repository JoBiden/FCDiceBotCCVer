/*
 * Give monster identifiers the fluids and body parts that !discover dare goes by, so it doesn't
 * suggest breaking a wing nobody has.
 *
 *   fluids        any substance the species can be milked for, liquid or not. Absent = saliva and sweat. [] = nothing.
 *   extraParts    parts it has that a human doesn't, or that are never assumed of anyone
 *                 (horn, tail, wing, breast, dick, ball, pussy).
 *   missingParts  parts a human has that it doesn't.
 *
 * A monster with none of the three is treated as human-bodied. All of it only steers
 * suggestions: the commands accept any substance and any part.
 *
 * Run with mongosh. DRY_RUN reports what would change; set it to false to write:
 *   mongosh "mongodb://localhost:27017" scripts/seed-species-bodies.js
 *   mongosh "mongodb://localhost:27017" --eval "var DRY_RUN=false" scripts/seed-species-bodies.js
 *
 * Run it AFTER the old build has stopped: builds without these fields can't read an identifier
 * that has them. Safe to re-run, and it never replaces a field that is already set.
 */

const DB_NAME = "ChateauDb";
const dryRun = typeof DRY_RUN === "undefined" ? true : DRY_RUN;

const FLUIDS = [
    [["milk", "saliva", "sweat"], "holstaur cow"],
    [["lustessence", "saliva", "sweat"], "succubus lilim"],
    [["lustessence"], "essenceelemental"],
    [["water"], "waterelemental"],
    [["goo"], "slime queenslime shoggoth slimecarrier"],
    [["sap", "pollen"], "alraune barometz liliraune mandragora"],
    [["sap"], "dryad mushroom"],
    [["air"], "airelemental"],
    [["earth"], "earthelemental golem"],
    [["fire"], "fireelemental"],
    [["fire", "earth"], "livinglava"],
    [["energy"], "automaton"],
    [["energy", "saliva", "sweat"], "raiju thunderbird"],
    [[], "armor doll sword ghost skeleton gargoyle chomp"],
];

const EXTRA = {
    breast: "holstaur cow",
    horn: "archimp barometz bicorn cow cyclops deer devil dragon goat holstaur imp jabberwock lilim minotaur oni satyr sheep succubus unicorn",
    wing: "angel cupid darkangel darkvalkyrie valkyrie houri archimp demon devil imp lilim succubus vampire bat bee butterfly moth mosquito fairy "
        + "chimera dragon gargoyle gryphon jabberwock manticore harpy jubjub owl phoenix roc siren thunderbird",
    tail: "anubis archimp basilisk bicorn bunyip cat centaur cheshire chimera cow deer devil dog dorse dragon fox goat gryphon "
        + "hellhound holstaur horse imp jabberwock kitsune lamia lilim lizard manticore mermaid minotaur mouse nightmare pig "
        + "primate rabbit raiju salamander satyr scorpion selkie shark sheep sphinx squirrel succubus tanuki tiger turtle "
        + "unicorn werewolf wolf",
};

const MISSING = [
    [["arm", "armpit", "hand"], "harpy jubjub owl phoenix roc siren thunderbird"],
    [["leg", "foot"], "lamia bunyip mermaid selkie kraken scylla ghost"],
    [["arm", "armpit", "hand", "leg", "foot", "joint"], "worm bookworm wonderworm slug snail"],
    [["arm", "armpit", "hand", "leg", "foot", "joint", "neck", "torso", "midriff", "back", "lowerback", "decolletage", "ass"], "beholder chomp"],
    [["arm", "armpit", "hand", "leg", "foot", "joint", "neck", "torso", "midriff", "back", "lowerback", "decolletage", "ass",
        "face", "nose", "ear", "eye", "mouth", "tongue"], "sword"],
    [["nose", "ear", "mouth", "tongue"], "armor"],
    [["armpit", "ass", "decolletage", "ear", "eye", "lowerback", "midriff", "nose", "tongue"], "skeleton"],
];

const wanted = {};
const of = name => (wanted[name] = wanted[name] || {});
for (const [fluids, names] of FLUIDS) for (const name of names.split(" ")) of(name).fluids = fluids;
for (const [part, names] of Object.entries(EXTRA))
    for (const name of names.split(" ")) (of(name).extraParts = of(name).extraParts || []).push(part);
for (const [parts, names] of MISSING) for (const name of names.split(" ")) of(name).missingParts = parts;

const identifiers = db.getSiblingDB(DB_NAME).getCollection("Identifiers");
const known = new Set(identifiers.find({ categories: { $in: ["bodypart", "substance"] } }).toArray().map(d => d.type));
let written = 0, alreadySet = 0;
const missing = [], unknown = new Set();

for (const name of Object.keys(wanted).sort()) {
    const doc = identifiers.findOne({ type: name, categories: "monster" });
    if (!doc) { missing.push(name); continue; }
    const set = {};
    for (const [field, value] of Object.entries(wanted[name])) {
        value.filter(v => !known.has(v)).forEach(v => unknown.add(v));
        if (doc[field] === undefined) set[field] = value; else alreadySet++;
    }
    if (Object.keys(set).length === 0) continue;
    if (!dryRun) identifiers.updateOne({ _id: doc._id }, { $set: set });
    written++;
}

print((dryRun ? "[dry run] would update " : "updated ") + written + " monsters, fields already set " + alreadySet
    + ", no such monster: " + (missing.join(", ") || "none") + ", no such part or substance: " + ([...unknown].join(", ") || "none"));
print("human-bodied: " + identifiers.find({ categories: "monster" }).toArray().map(d => d.type).filter(t => !wanted[t]).sort().join(", "));
