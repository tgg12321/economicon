# Questions for the owner

No question is parked: every task can be worked.

## A1 (plan, 2026-12-10): The watching-cost measurement stays exactly as the last goal shipped it

**Question:** goal.md's *Decisions already made* splits the diagnostics scenario into case (a), the last goal
shipped it on a world of its own, and case (b), it left it waiting for `core-load` or shipped none. Which
holds?

**Options:** (a) `m1-jobs` shipped three scenarios that advance eight full-size `core-load` worlds on one
shared eight-thread pool - no diagnostics, zone capture off, zone capture on - report the cost added to the
whole process's tick, hold it to the owner's answer to its Q1 (a fifth of the median tick, built as
`AddedCostLimit`), and have baselines for the owner's PC in `benchmarks/baselines.jsonl`. (b) would mean
building the scenario here, measuring it and parking its budget number.

**Chosen:** (a). The shipped scenario is already the epic's row, already on `core-load`, already budgeted by
the owner's own answer and already baselined, so nothing is built here, no budget is measured and no number is
parked. Case (a)'s follow-up - "moving it onto `core-load` is a follow-up" - is moot, because that is the
world it runs.

**To change it later:** nothing to redo. Changing that scenario's world or budget is the owner's call
(goal.md, *Owner decides*), not a change any task here makes.

## A2 (plan, 2026-12-10): The smaller size the build servers run is named in the build server's own settings

**Question:** How does the smaller entity count reach the equality tests on a hosted runner?

**Options:** keep what the sweep does today, reading the generic flag every build server sets and choosing a
count in the test; or set a named variable in the workflow file, as goal.md's *Decisions already made* asks,
with the full size used wherever it is unset.

**Chosen:** the named variable, set in the workflow file (T3). The count then sits in one visible place, the
owner's own file, rather than in a constant inside a test; a developer machine can never silently run a
smaller world because something set the generic flag; and the gate script, which is a process file and runs
from `main`, stays out of it.

**To change it later:** one line in the workflow file and the one place the tests read the variable.

## A3 (plan, 2026-12-10): The full-size speed measurement comes second, before the proofs built on it

**Question:** In what order are the tasks worked, given that the pieces are already on `main` and only the
proofs are missing?

**Options:** build the proofs (threads, worlds, allocation, visibility, machines) first and measure speed at
the end; or move the load into the checked tier, then measure it at full size, then build the proofs, as
goal.md's *Approach* asks.

**Chosen:** goal.md's order. A budget miss or a slow piece in a merged child is the risk that could cost the
most if it surfaced last (goal.md, *Risks*), and the per-system times the measurement prints say which piece
costs it.

**To change it later:** nothing is built on the order itself; only `plan.json`'s task order would change.

## A4 (T8, 2026-12-10): The mod's measurement is handed to the engine, as its others already are

**Question:** The goal asks the mod's module to register "a table store, an entity component, a bench
scenario, and a system". A module can register the store, the component and the system; there is no call on
the builder a module could register a measurement with. How does the mod's measurement reach the engine?

**Options:** declare it in the mod's own pack beside the module and hand it to the measuring verb in
process, which is how the mod's three existing measurements and the engine's own suite both reach it; or add
a new registry to the module builder so a module could register one, which would be a new engine mechanism
with a single caller, reaching across from the simulation into the measuring code.

**Chosen:** the first. The goal's own text says the proof is a run "with TestMod's scenarios handed in
beside the engine's", so handing it in is the shipped path rather than a shortcut, and the mod's module
still registers everything the world holds.

**To change it later:** nothing the mod does would be redone; a registry, if one ever earns its place, would
be a new engine call the mod's module calls in place of the one line that hands its measurement over.
