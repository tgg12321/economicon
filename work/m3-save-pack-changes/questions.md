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
  does nothing at all when every name still has the number it was saved with, or when the save names no
  content (every save written before this work). Measured at 0.8 ns a reference, the walk is cheap, but the
  copy of a store's bytes it walks is not free and can trigger a collection (progress.md, T2's decision
  record).
- *Always walk* — one path to test and no branch to get wrong, at the cost of copying and walking every
  reference-holding store on every load, including the common one where a player opens a save of the game
  they are running.
**Chosen:** Only when something moved. A save whose content is this run's is left exactly as it was, which
also keeps the saves and worlds that name no content loading byte-for-byte as before.
**To change it later:** Delete the two early returns in `ContentRemap.NeededFor`. Nothing outside it
depends on the skip; the refusals and the rewrite are the same either way.
**Corrected (T9, 2026-12-19):** A world built over no content at all was a third case of the skip, and it was
wrong. It is not a load that needs no work: it is every pack of the save gone at once, and skipping the walk
let the saved numbers be restored into a world that never issued them, with no refusal and no missing list.
That case now takes the walk like any other move, so the load is refused with everything that is missing.

## A5 (T3, 2026-12-19): A refused load hands the game the list instead of only an error
**Question:** Should a load that needs content that is gone return the missing list or throw it?
**Options:**
- *Return it* — the read call gives back the packs and the names that are missing, with how many places in
  the save need each, or nothing at all when the save is fine. A game can show the player the list and offer
  to fetch the packs. The engine already reports expected bad input this way when it reads content files
  (progress.md, T3's decision record), and the goal asks for a list the game can read.
- *Throw it* — fewer places change, and a game that does nothing special still stops safely, but any game
  that wants to name the missing packs has to catch the failure to get at them, and the normal path and the
  refused path stop looking alike.
**Chosen:** Return it. The world is untouched either way, and a later restore of the same save is refused, so
nothing can half-load. The short convenience call that loads in one step still fails with the same sentence.
**To change it later:** two public calls change their result type back and the tests that read them change
with it. Nothing of this is written into a save, so no file format depends on the choice.

## A6 (T3, 2026-12-19): A mod counts as missing only when none of its content is there
**Question:** When the save names a pack this run has not, is the pack missing or only its content?
**Options:**
- *Missing only when nothing of it is there* — a pack is named as missing when not one thing the save kept
  under it exists here. A pack that is still installed and merely dropped or renamed one thing has that one
  thing listed, and the pack is not named.
- *Missing whenever anything under it is* — simpler to work out, but it would tell a player to go and install
  a mod he already has, when the real fix is a newer version of it or a save from before it changed.
**Chosen:** Missing only when nothing of it is there. What the player is told to do then matches what is
actually wrong.
**To change it later:** one helper decides this and the tests name both cases; the list's shape does not
change either way.

## A7 (T4, 2026-12-19): A waiting order the engine cannot read is refused when the game starts
**Question:** What happens to a command whose payload the reference walk cannot read: is it refused when the
command type is registered, skipped at load, or remapped as best it can be?
**Options:**
- *Refused at registration* — the walk reads the fields of the input itself, in the order they are declared,
  and adds up what each is in the byte format. Two shapes stop it: a field holding a struct of its own, and a
  reference sitting behind a field whose size the format does not fix (an enum, a string, a span). Either
  makes the registration throw, naming the field, so a game or a mod that writes such a payload fails the
  moment it starts rather than at a load months later.
- *Skipped at load* — the command replays with the saving run's numbering and acts on whatever content now
  holds that number: silently wrong state, which is the one outcome the goal exists to prevent.
- *Walked a field deeper* — following a field's own type would ask the build games ship as to keep members of
  a type nothing in the code names, which it cannot promise, so the deeper walk would work in testing and
  come back empty in a shipped game.
**Chosen:** refused at registration. The walk also assumes a payload is written in the order its fields are
declared, which is what the byte format itself guarantees; a payload written by hand in another order *and*
carrying a content reference would have its reference mis-located, and nothing in the engine or the sample
packs is such a payload. If one is ever wanted, it has to say where its references are, which is the
registration call it already makes.
**To change it later:** the offsets never reach a save, so the walk can be replaced without breaking a save
written under it. Letting a payload be a shape the walk refuses is the expensive direction: every save
written before that still has to load.

## A8 (T4, 2026-12-19): Owner review: The waiting orders of a save are fixed up in the save's own copy
**Question:** How does the part that reads saves hand the commands for ticks that have not come to the part
that knows where a payload's content references are?
**Options:**
- *A small contract the save's session answers* — the world asks how many commands there are, reads each one,
  and hands back a payload put on this run's numbering. It is the same shape the world already uses to read a
  snapshot's state, which has one real answerer and one stand-in for tests, and it keeps the refusal in one
  piece: every command is walked, and only a load that nothing is missing from is written back.
- *Add the commands to the existing state contract* — no new name, but a save's session state is not world
  state, and every test stand-in for world state would have to answer for commands it has none of.
- *The reader drives it command by command* — the world would expose one call per command, which splits the
  refusal into a rewrite call and a verdict call and lets a caller write back a payload of a load that was
  refused.
**Chosen:** the small contract. The copy a load hands a game is the save's own, never a running game's, so
the commands are fixed up where they lie; nothing is written back until the load is known to be good.
**To change it later:** it is one interface with three members, on the public surface but unshipped, and no
part of the save format. Moving it into the state contract later costs the stand-ins a few lines.

## A9 (T7, 2026-12-19): You can tell the engine to save the world a run ends with
**Question:** The owner's check needs a save of a world made with a given pack list, and nothing in the CLI
wrote one: `econ run --snapshot` keeps a snapshot for `econ inspect`, which is not a save. How does a run
write a save?
**Options:**
- A `--save <file>` option on `econ run` (chosen): the other half of `--load` (A2), written after the last
  tick from the world, its modules, its store versions and the content fingerprint, so the pair demonstrates
  the whole round trip from one command line.
- Save from a scenario field or a separate verb: a field ties the save to one scenario (the same cost A2
  weighed), and a verb would need a world of its own to save, which only a run has.
**Chosen:** The option. A run already holds everything a save records, and the owner's check 2 and 3 are one
command line each with it.
**To change it later:** Nothing depends on the option's name but the help text and these tests; the writing
itself is `SaveWriter.Write` over what the run already exposes.
