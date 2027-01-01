// Adds the rare artist duty that pays another statuette to give away. Does nothing if a duty with
// its label is already there, so it is safe to run twice and never undoes an edit.
//
//   mongosh ChateauDb scripts/add-statuette-duty.js                          (reports only)
//   mongosh ChateauDb --eval "var APPLY=true" scripts/add-statuette-duty.js  (writes)
//
// Run it at deploy, with the old bot stopped: a build without Duty.oneIn can't read this duty.

const apply = typeof APPLY !== "undefined" && APPLY === true;

const choice = (choiceName, resultText, type, value) => ({
    choiceName, resultText,
    conditional: { type, value: NumberInt(value) },
    rewardList: { statuette: { collectible: "statuette", weight: NumberInt(1), min: NumberInt(1), max: NumberInt(1) } },
});

const duty = {
    label: "SculptorsModel",
    categories: ["crafting", "social"],
    job: "artist",
    startText: "The sculptors are short a model today, and one of them has noticed how nicely you hold still. There's a pedestal, a block of stone no bigger than a dwarven fist, and a whole row of chisels waiting on you. How do you pose?",
    oneIn: NumberInt(20),
    dutyResults: {},
};
[
    choice("Strike a heroic pose", "You ask yourself how your hero would pose, and let the answer fill your stance. The sculptors murmur their approval, and the tiny figure that emerges from the stone looks confident.", "none", 0),
    choice("Get comfortable", "You settle in, relax, and before long you've dozed off. You wake to find yourself captured in stone, right down to the contented expression.", "none", 0),
    choice("Carve it yourself", "You wave off the help and pick up a chisel. It takes all day, but nobody else could have gotten your expression quite so right.", "jobartist", 15),
].forEach(c => { duty.dutyResults[c.choiceName] = c; });

if (db.Duties.countDocuments({ label: duty.label }) > 0) {
    print(duty.label + " is already there. Nothing was changed.");
} else {
    if (apply) db.Duties.insertOne(duty);
    print((apply ? "Added " : "Would add ") + duty.label + ", 1 in " + duty.oneIn + " for " + duty.job + ".");
}
