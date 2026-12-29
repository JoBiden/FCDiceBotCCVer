/*
 * Give substance, attire and location identifiers the wording that used to be hardcoded in
 * Utils.SubstanceToText / AttireToText / LocationToText, and give monsters whose key runs two
 * words together a name !discover can print.
 *
 * The bot reads this from Identifier.displayText. An identifier without one renders as its
 * plain name, so names that already read well ("milk", "water") are left out on purpose.
 * Location text is a template: {initiator} and {recipient} become display names.
 *
 * Run with mongosh. DRY_RUN reports what would change; set it to false to write:
 *   mongosh "mongodb://localhost:27017" scripts/seed-identifier-displaytext.js
 *   mongosh "mongodb://localhost:27017" --eval "var DRY_RUN=false" scripts/seed-identifier-displaytext.js
 *
 * Run it BEFORE deploying a build without the hardcoded lists. Safe to re-run, and it never
 * replaces a displayText that is already set.
 */

const DB_NAME = "ChateauDb";
const dryRun = typeof DRY_RUN === "undefined" ? true : DRY_RUN;

const TEXT = {
    substance: {
        fire: "literal fire",
        earth: "elemental earth",
        golden: "golden fluid",
        goo: "slimy goo",
        lustessence: "[color=purple]Lust Essence[/color]",
        pre: "precum",
        drug: "sort of drug",
        energy: "pure energy",
        sweet: "sweets",
        veggie: "veggies",
    },
    attire: {
        bottomless: "a bottomless outfit",
        oriental: "oriental garb",
        regal: "regal attire",
        nude: "their birthday suit",
        wedding: "wedding attire",
        stripper: "stripper clothes",
        piercings: "piercings and only piercings",
        gyaru: "gyaru garb",
        bondage: "some form of bondage",
        idol: "an idol costume",
        bunnygirl: "a bunnygirl leotard",
        shibari: "complicated shibari ropes",
        maidoutfit: "a maid outfit",
        swimsuit: "a swimsuit",
        slutty: "something super slutty",
        punk: "something punk",
        office: "office attire",
        casual: "casual clothes",
        bimbo: "bimbo stuff",
        armored: "protective armor",
        practical: "something practical",
        traditional: "something traditional",
        bitchsuit: "piddlefours",
        socks: "just their socks",
        lingerie: "sexy lingerie",
        cosplay: "a custom cosplay",
        formal: "formalwear",
        topless: "a topless outfit",
        workout: "workout clothes",
        ruined: "some ruined fabric",
        western: "western attire",
        latex: "a latex outfit",
    },
    location: {
        theirroom: "in {recipient}'s room",
        myroom: "in {initiator}'s room",
        theiroffice: "in {recipient}'s office",
        myoffice: "in {initiator}'s office",
        theircave: "in {recipient}'s cavernous abode",
        mycave: "in {initiator}'s cavernous abode",
        theirworkshop: "in {recipient}'s workshop",
        myworkshop: "in {initiator}'s workshop",
        magiclibrary: "in the magic library",
        queenstudy: "in the Queen's study",
        cuddlepuddle: "in the cuddlepuddle",
        rootgarden: "in the root garden",
        storage: "in the storage room",
        treasury: "in the treasury",
        loom: "by the grand loom",
        cellar: "in the cellar",
        throne: "in the throneroom",
        chapel: "in the chapel",
        aquarium: "in the aquarium",
        lounge: "in the lounge",
        giftshop: "in the giftshop",
        kitchen: "in the kitchen",
        entrance: "in the entrancehall",
        library: "in the library",
        stables: "in the stables",
        forest: "out in the forest",
        beastpens: "out in the beastpens",
        garden: "out in the garden",
        fields: "out in the fields",
        hotsprings: "in the hotsprings",
        restroom: "in one of the restrooms",
        arena: "out in the arena",
        lab: "in the labs",
        milkingstalls: "in the milking stalls",
        queenroom: "in the Queen's room",
    },
    monster: {
        airelemental: "air elemental",
        earthelemental: "earth elemental",
        fireelemental: "fire elemental",
        waterelemental: "water elemental",
        essenceelemental: "essence elemental",
        darkangel: "dark angel",
        darkvalkyrie: "dark valkyrie",
        queenslime: "queen slime",
        slimecarrier: "slime carrier",
        coinmimic: "coin mimic",
        mindflayer: "mind flayer",
        livinglava: "sentient lava",
        armor: "sentient armor",
        sword: "sentient sword",
    },
};

const identifiers = db.getSiblingDB(DB_NAME).getCollection("Identifiers");
let written = 0, alreadySet = 0, missing = [];

for (const [category, entries] of Object.entries(TEXT)) {
    for (const [type, displayText] of Object.entries(entries)) {
        const doc = identifiers.findOne({ type: type, categories: category });
        if (!doc) { missing.push(category + "/" + type); continue; }
        if (doc.displayText) { alreadySet++; continue; }
        if (!dryRun) {
            identifiers.updateOne({ _id: doc._id }, { $set: { displayText: displayText } });
        }
        written++;
    }
}

print((dryRun ? "[dry run] would set " : "set ") + written + ", already set " + alreadySet
    + ", no such identifier: " + (missing.length ? missing.join(", ") : "none"));
