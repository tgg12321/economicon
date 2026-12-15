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
