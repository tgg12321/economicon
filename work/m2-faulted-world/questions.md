# Questions for the owner

## A1 (T8, 2026-12-15): A run that keeps a copy of a broken world writes nothing instead of crashing
**Question:** `econ run --keep-snapshot` of a scenario whose system throws now meets a world the snapshot call
refuses. Does the verb skip the snapshot, or let the refusal out?
**Options:** Skipping it keeps `econ run` exiting 3 with a complete report.json, which is what goal.md's *Done
when* item on hosts and its "nothing else changes in a verb" ask for; the failure bundle already rebuilds a
fresh world rather than snapshotting the failed one, so the run's own debugging path does not need that copy.
Letting the refusal out would turn the one verb this goal must not change into a crash with no report, and
would hide the engine error behind the refusal.
**Chosen:** The run skips the kept snapshot when its world is faulted and says so in the report, so the exit
code stays 3 and the report still names the tick, system and module. T8's second criterion.
**To change it later:** One branch in `ScenarioRun.Finish` and its test; nothing in the engine.

## A2 (T1, 2026-12-15): A broken world says so and refuses to run until it is put back from a save
**Question:** Should the refusal of a later tick be its own exception type carrying the fault, or the original
exception thrown again?
**Options:** Its own type (`WorldFaultedException`, derived from `InvalidOperationException` so hosts that
already catch one still catch it) tells a host the difference between "this tick broke" and "this world was
already broken", and carries the original as its inner exception so nothing is lost. Throwing the original
again would hide which call was refused and make a host think the work was tried.
**Chosen:** `WorldFaultedException` with the fault object on it, and a message that names the tick, the
system, its module, what it threw and the call that was refused, and says to restore from a save or snapshot.
**To change it later:** The type and its message; `World.Fault` and the recording stay as they are.

## A3 (T5, 2026-12-15): Tests that used to re-run a broken tick now put the world back first
**Question:** Eleven tests retried a failed tick by advancing again, which is now refused. Rewrite them around
a restore, or keep a way to retry without one?
**Options:** Rewriting them keeps exactly one way off a fault, which is the goal's point, and each test still
proves what it did (one command applied once, one spawn spawned once, the tick's events read once) with a
restore from a snapshot taken before the failure. Keeping a retry path would be a second, untested way to run
a faulted world, and the goal says there is none.
**Chosen:** Rewritten around `SavedWorldState.SnapshotOf` plus `Restore`, with one test renamed to say so.
**To change it later:** The eleven test bodies; no engine code depends on the choice.
