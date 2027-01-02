Features and changes, big and small, that have been proposed but not thoroughly scoped out for implementation.

When an item here gets specced, move it into `specs/` (Future-* subfolder) and delete it from this list; when it ships, the spec's as-implemented notes are the record — this page should only ever hold still-open ideas.

* Some way to resurface chips, poker, other games from the underlying dicebot functionality (currently, Chateau Work has overwritten the dicebot work). Save this for after original dice bot developer pushes their most recent dicebot changes to Git, for ease of merging. (Partial: dice games can now be wagered in Chateau currencies via `!joingame {game} {amount} {currency}`.)
* Author more !random events (see `wiki-docs/specs/Random-Events.md`). The live pool still benefits from variety in response types, winner rules and reward types, so the ambient events don't feel repetitive. Authoring UI: `scripts/random-event-builder`.
* A wide set of per-resident toggles for what fits their character (body parts, fluids, kinds of interaction), so suggestions such as `!discover dare` go by the resident's own word instead of their species' defaults (see [Discovery](specs/Discovery.md)).
