/*
 * Reconstruct BirthRecord documents from the pre-existing offspring log lines, and stamp
 * each line with a pointer to the record it produced.
 *
 * Run with mongosh from the repo root, WITH THE BOT STOPPED:
 *   mongosh "mongodb://localhost:27017" scripts/backfill-birth-records.js
 *
 * On Windows cmd.exe, single quotes are not string delimiters — quote paths with DOUBLE
 * quotes or leave an unspaced path bare, or mongosh will look for a file named with the
 * quotes included.
 *
 * (Review the DRY RUN output before setting DRY_RUN = false.)
 *
 * ── Why this exists ──────────────────────────────────────────────────────────
 *   Births used to be recorded only as a human-readable line appended to the carrier's
 *   lists.offspring:
 *
 *       "2026-05-02: kitsune brood of 2 (parent: Vex)"
 *
 *   Two readouts already reparse that display string for real numbers
 *   (ChateauStatisticsSupport.TryParseOffspringEntry, behind !birthrates and !dossier), and
 *   !discover offspring wants more out of it than parsing can safely give. Births now write
 *   a structured BirthRecord as well; this script builds records for the births that
 *   happened before that change, so the ledger is complete rather than starting from the
 *   deploy date.
 *
 * ── What a backfilled record can and cannot carry ────────────────────────────
 *   The line is all there is, so a reconstructed record has only what the line held:
 *   carrier, sire, species (or a mixed brood's composition), brood size, and a date with no
 *   time of day. It carries backfilled: true to say so. What is genuinely lost:
 *     - categories       (the breed-time category snapshot was never in the line)
 *     - mysteryKind      (a mystery pregnancy is indistinguishable post-reveal)
 *     - isRareTwins      (never written to the line)
 *   A backfilled record therefore will not answer "!discover offspring snake" by category,
 *   only by species name. That is acceptable for a handful of historical births.
 *
 * ── Safety ───────────────────────────────────────────────────────────────────
 *   - DRY_RUN = true by default: prints what it would do and writes NOTHING.
 *   - Idempotent: a log line that already carries a "[record: ...]" pointer is skipped, so
 *     a re-run is a no-op rather than a duplicate ledger.
 *   - Unparseable lines are reported and left completely alone, never guessed at.
 *   - Run with the bot stopped: a birth landing between this script's read and write would
 *     have its line reverted by the profile update below.
 */

// ── Configuration ─────────────────────────────────────────────────────────────
// Matches MonDB.Initialize in BotMain.cs. Change only if the bot is pointed elsewhere.
const DB_NAME = "ChateauDb";
const DRY_RUN = true;         // <-- set to false to actually write
// ──────────────────────────────────────────────────────────────────────────────

const targetDb = db.getSiblingDB(DB_NAME);
const PROFILES = "RegisteredProfiles";
const RECORDS = "BirthRecords";

print("");
print("=== Birth record backfill" + (DRY_RUN ? " (DRY RUN)" : "") + " ===");
print("database: " + DB_NAME);
print("");

// ── Sanity-check the target ───────────────────────────────────────────────────
// A wrong DB_NAME would otherwise look exactly like success: mongo happily reads from a
// database that doesn't exist, finds nothing, and reports "nothing to do" while the real
// data sits untouched somewhere else.
const totalProfiles = targetDb.getCollection(PROFILES).countDocuments({});
if (totalProfiles === 0) {
    print("ABORTING: database '" + DB_NAME + "' has no " + PROFILES + " documents.");
    print("That almost certainly means DB_NAME is wrong. Databases on this server:");
    db.adminCommand({ listDatabases: 1 }).databases.forEach(function (d) {
        print("  " + d.name);
    });
    quit(1);
}
print("residents on file: " + totalProfiles);

// ── Parsing ───────────────────────────────────────────────────────────────────
// Mirrors what ChateauBirth writes, and what ChateauStatisticsSupport.TryParseOffspringEntry
// reads back. Kept deliberately strict: a line that does not match this exactly is reported
// rather than guessed at.
//
//   2026-05-02: kitsune brood of 2 (parent: Vex)
//   2026-07-19: mixed (vampire, harpy, imp) brood of 3 (parent: Vex)
const LINE = /^(\d{4})-(\d{2})-(\d{2}): (.+?) brood of (\d+) \(parent: (.*)\)\s*$/;
const MIXED = /^mixed \((.+)\)$/;
const POINTER = /\[record: [0-9a-fA-F]{24}\]/;

function parseLine(raw) {
    const match = LINE.exec(raw);
    if (!match) return null;

    const speciesText = match[4].trim();
    const parsed = {
        bornAt: new Date(Date.UTC(Number(match[1]), Number(match[2]) - 1, Number(match[3]))),
        species: speciesText,
        childSpecies: null,
        broodSize: Number(match[5]),
        sire: match[6].trim()
    };

    const mixed = MIXED.exec(speciesText);
    if (mixed) {
        parsed.species = "mixed";
        parsed.childSpecies = mixed[1].split(",").map(function (s) { return s.trim(); })
            .filter(function (s) { return s.length > 0; });
    }

    return parsed;
}

// ── Plan the work ─────────────────────────────────────────────────────────────
const profiles = targetDb
    .getCollection(PROFILES)
    .find({ "lists.offspring": { $exists: true, $ne: [] } })
    .toArray();

const planned = [];      // { profile, newLines, records }
let alreadyStamped = 0;
let unparseable = 0;

profiles.forEach(function (profile) {
    const lines = (profile.lists && profile.lists.offspring) || [];
    const newLines = [];
    const records = [];
    let changed = false;

    lines.forEach(function (raw) {
        if (POINTER.test(raw)) {
            alreadyStamped++;
            newLines.push(raw);
            return;
        }

        const parsed = parseLine(raw);
        if (!parsed) {
            unparseable++;
            print("  ! could not parse, leaving alone: " + profile.userName + " :: " + raw);
            newLines.push(raw);
            return;
        }

        const record = {
            _id: new ObjectId(),
            carrier: profile.userName,
            sire: parsed.sire,
            species: parsed.species,
            broodSize: parsed.broodSize,
            bornAt: parsed.bornAt,
            backfilled: true
        };
        if (parsed.childSpecies && parsed.childSpecies.length > 0) {
            record.childSpecies = parsed.childSpecies;
        }

        records.push(record);
        newLines.push(raw + " [record: " + record._id.toString() + "]");
        changed = true;
    });

    if (changed) planned.push({ profile: profile, newLines: newLines, records: records });
});

// ── Report ────────────────────────────────────────────────────────────────────
let recordCount = 0;
planned.forEach(function (job) { recordCount += job.records.length; });

print("");
print("births to record:      " + recordCount);
print("profiles to update:    " + planned.length);
print("lines already stamped: " + alreadyStamped);
print("lines unparseable:     " + unparseable);
print("");

planned.forEach(function (job) {
    print("  " + job.profile.userName + ":");
    job.records.forEach(function (record) {
        const what = record.childSpecies
            ? "mixed (" + record.childSpecies.join(", ") + ")"
            : record.species;
        print("    " + record.bornAt.toISOString().substring(0, 10)
            + "  " + what + " x" + record.broodSize
            + "  sired by " + record.sire
            + "  -> " + record._id.toString());
    });
});

if (recordCount === 0) {
    print("");
    print("Nothing to do.");
    quit(0);
}

// ── Apply ─────────────────────────────────────────────────────────────────────
if (DRY_RUN) {
    print("");
    print("DRY RUN: nothing was written. Set DRY_RUN = false to apply.");
    quit(0);
}

let recordsWritten = 0;
let profilesUpdated = 0;

planned.forEach(function (job) {
    // Records first: a crash between the two leaves orphan records, which are harmless
    // (nothing points at them and a re-run would create fresh ones for the unstamped
    // lines). The reverse order would leave lines pointing at records that do not exist.
    targetDb.getCollection(RECORDS).insertMany(job.records);
    recordsWritten += job.records.length;

    targetDb.getCollection(PROFILES).updateOne(
        { _id: job.profile._id },
        { $set: { "lists.offspring": job.newLines } }
    );
    profilesUpdated++;
});

print("");
print("records written:   " + recordsWritten);
print("profiles updated:  " + profilesUpdated);
print("Done.");
