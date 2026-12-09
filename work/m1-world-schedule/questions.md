# Questions for the owner

## A1 (plan, 2026-12-09): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the speed numbers and the new
baseline on the owner's PC, `--against` the main commit this branch merged, the gate in `../tradegame-game`,
and CI green on the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine, the load the PC was under and the CI run
link in progress.md (T1, T7, T8, T10), as `m1-rng-ids`, `m1-fixed-math` and both M0 goals did (their A1 and
A2). (b) Tests that reach into the sibling repo, call GitHub or assert a real time: they fail on CI runners and
for anyone without that checkout, and the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-09): The spike keeps its notes and numbers; its throwaway code is not committed
**Question:** goal.md's *Approach* step 1 asks for a throwaway world of 200 empty systems, timed on the owner's
PC, before the public shape is fixed. What does that spike leave in the repo?
**Options:** (a) Its decision records and measurements in progress.md; the prototype is throwaway code under
git-ignored `tmp/t1/` and is not committed, as `m1-rng-ids` (its A2), `m1-fixed-math` and M0 did. (b) Commit
the prototype: code nobody asked for, kept green from then on, and replaced within two tasks by the real
`World`'s own tests.
**Chosen:** (a), for T1 and for any prototype a later task needs while choosing a method.
**To change it later:** Nothing to redo; a prototype can be rebuilt from its record.

## A3 (plan, 2026-12-09): The analyzer clean-up is one task at the end, blocked until that lane lands
**Question:** goal.md's last *Done when* item waits on `m1-determinism-analyzers` reaching `main`, which it has
not. Does the whole goal wait, or only that item?
**Options:** (a) One task (T10) carries the merge, the clean-up under the six rules and all three gates, and
starts with `blocked_by` set to "waits on `m1-determinism-analyzers` reaching main" (goal.md, *Waits on other
lanes*: a lane wait is not an owner question). The other nine tasks run meanwhile and the code is written as
the determinism rule asks, so the merge finds little. (b) Wait for that lane before planning or starting:
nothing would be built for days, and the epic put these children in parallel lanes on purpose.
**Chosen:** (a). The orchestrating session restarts the autopilot on T10 when the analyzers land.
**To change it later:** Nothing to redo; if the lane lands before T9 finishes, T10 simply unblocks early.

## A4 (plan, 2026-12-09): A tick that runs comes with the sort, so the 12-system fixture is proved at once
**Question:** goal.md asks for the sort as a task of its own and for the run order to be read through a public
member of `World`, not by instrumenting systems. The fixture therefore needs a world that runs a tick. Does the
sort task build that tick, or does a later task?
**Options:** (a) T3 builds the systems, the phases, the sort, its load errors and a tick that runs the phases
in order on the calling thread, reading the order back off `World`; T4 then adds what the world owns and hands
out (the seed, the clock, the allocator, the services, `SystemContext`) and T5 the per-tick instruments. Each
of the three leaves the repo green and useful. (b) Build the whole world first and the sort after it: the sort
task would then be the only one with no runnable proof of its own, and the 12-system fixture would wait two
tasks.
**Chosen:** (a). Every task stays a vertical slice, which the `plan-goal` skill asks for.
**To change it later:** Nothing to redo; the split is in the tasks, not in the shipped code.
