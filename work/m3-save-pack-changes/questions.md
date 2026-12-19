# Questions for the owner

No question is parked; nothing is waiting on you. The assumptions below were decided from the evidence
while planning and may be reversed.

## A1 (T4, 2026-12-18): Owner review: Content only a waiting order needs is listed on its own line
**Question:** The refusal must count the state references to each missing content ID, "exactly those and no
more". How is content that only a queued or session command refers to represented in the missing list?
**Options:**
- Refuse and carry two counts per missing name, state references and command references (chosen). Keeps the
  state count exactly what the goal asks for and still explains why the load was refused. The commands in
  question are real: a snapshot carries its queued commands (`ISavedWorldState.GetQueuedCommand`) and a save's
  session carries the commands for ticks that have not come (`SaveSession.GetCommand`), and goal.md requires
  both to replay with remapped IDs.
- Refuse but count only state references: a command-only miss then appears as a missing `pack:name` with a
  count of zero and no reason, which a game cannot act on.
- Load anyway and drop those commands: this is "loading anyway and dropping orphans", which goal.md puts out
  of scope.
**Chosen:** Two counts per missing name. The state count stays the exact number the goal specifies, and a
command-only miss still refuses the load with a reason a game can read.
**To change it later:** The missing list is public surface a game reads, so dropping or renaming the second
count later is a breaking change to it. Adding it now costs one field; adding it after games read the list
costs them a change.

## A2 (T7, 2026-12-18): You can point the engine at a save to load without editing a scenario
**Question:** `econ run` has no way to take a save today (`RunOptions` and `ScenarioJson` have no such field).
Does the save arrive as a command-line option or as a new scenario-file field?
**Options:**
- A `--load <save>` option on `econ run` (chosen): no existing file changes, the scenario format stays at 3,
  and any save can be run against any scenario, which is what the two proofs need.
- A new scenario field: raises `ScenarioFile.Format` to 4, touches every scenario fixture, and ties a save to
  one scenario file.
**Chosen:** The option. It is the smaller change and the format bump buys nothing this goal needs.
**To change it later:** A scenario field can still be added on top; the option keeps working beside it.

## A3 (T1, 2026-12-18): Saves made before this work still load
**Question:** `SaveFormat` v1 reserves a fingerprint block and reads the pack count with `limit: 0`, so any
count above zero is refused by this version. Does filling those slots raise `SaveFormat.Version`?
**Options:**
- Fill the reserved slots and keep version 1 (chosen): the slots were written for this, and a save with no
  packs still reads exactly as before, so no save needs converting. `SaveFormat` already states that only a
  change which breaks a reader of this version raises the version.
- Raise the version to 2: every save written before this goal would need a migration across format versions,
  which goal.md puts in M2's scope, not this one.
**Chosen:** Keep version 1 and fill the slots, with a test that a save written with no packs reads back
unchanged. T1's first acceptance criterion is the full decision record with the sources.
**To change it later:** If T1's research finds the slots cannot carry the list and version 2 is needed, old
saves would need conversion; that is a departure from this goal's scope and goes to the owner before it is
taken.

## A4 (T2, 2026-12-19): A load with the same content as the save does no extra work
**Question:** Should a load always walk its content references, or only when the content has moved?
**Options:**
- *Only when something moved* — the loader compares the names the save carries with this run's content and
  does nothing at all when every name still has the number it was saved with, when the save names no content
  (every save written before this work), or when the world was built over no content. Measured at 0.8 ns a
  reference, the walk is cheap, but the copy of a store's bytes it walks is not free and can trigger a
  collection (progress.md, T2's decision record).
- *Always walk* — one path to test and no branch to get wrong, at the cost of copying and walking every
  reference-holding store on every load, including the common one where a player opens a save of the game
  they are running.
**Chosen:** Only when something moved. A save whose content is this run's is left exactly as it was, which
also keeps the saves and worlds that name no content loading byte-for-byte as before.
**To change it later:** Delete the three early returns in `ContentRemap.NeededFor`. Nothing outside it
depends on the skip; the refusals and the rewrite are the same either way.
