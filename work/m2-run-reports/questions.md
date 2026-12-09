# Questions for the owner

Nothing is parked: no choice this plan had to make clears the bar in the workflow doc, *Stop for the owner*.
Everything under *Agents decide* is assigned to the task that needs it, as that task's first acceptance
criterion (a decision record in progress.md).

## A1 (planning, 2026-12-09): Three steps wait for other work to land, so they come last

**Question:** Should the steps that need work still being built elsewhere be planned now and left waiting, or
left out of the plan until that work lands?
**Options:** Plan them now and mark them waiting - the plan shows the whole goal, and a step unblocks the
moment its lane lands, with nothing to re-plan. Leave them out - a shorter plan, but the goal's own
*Done when* items would have no step behind them, and `plan.json` is a contract an implementing agent may only
append to, so they would come back as appended tasks with no planning behind them.
**Chosen:** Planned now. T8 (entity selectors), T9 (sweeps, the worker-thread setting and a zone's thread) and
T10 (the shipped scenario, the two bench scenarios and the NativeAOT check) carry `blocked_by` with the lane
they wait on, exactly as *Approach* step 0 words it. The seven other tasks run meanwhile.
**To change it later:** Clearing a `blocked_by` line is a one-line edit by the session that finds the lane
landed; dropping a task would need the owner, since its acceptance criteria trace to a *Done when* item.

## A2 (T1, 2026-12-09): A test world is described by a short text file you can read and edit

**Question:** In what form does a test world describe itself, and what happens to a file that is not one?
**Options:** A short text file in the common data format the engine already writes, read without any new
outside code and refused whole whenever anything in it is wrong. A friendlier format to type by hand, which
would need an outside package and so your decision. Reading each field by hand, which gives the clearest
refusals but means writing a reader per file kind, and later work adds four more kinds.
**Chosen:** the first. A file says which version of the format it is in before anything else is read, so a
file written for a later engine is refused for that and not for a field it added. Anything else wrong with it
- a missing part, a part spelled wrong, a number outside what it may be - stops the run before the world is
built, and the message names the file and the part.
**To change it later:** the format and the words in it are read in one place, and every test that refuses a
file names the words it expects, so another shape of file would be that one reader and those tests. The
shipped file and the mod's own file would be rewritten.

## A3 (T1, 2026-12-09): A test world runs only with the exact versions of the parts it names

**Question:** Should a file that names a part at another version than the program has run anyway?
**Options:** Refuse it, naming both versions. Run it as long as the newer version is not older than the one
named, as a package manager would.
**Chosen:** refuse it. The same rule covers recorded runs and games played together later, so a run named by
one file means the same thing on every machine and in every later session. Nothing guesses what a changed
part did to the result.
**To change it later:** one comparison in the catalog and the two tests that hold it, plus whatever rule
replaced it would have to hold for recorded runs and shared sessions too.
