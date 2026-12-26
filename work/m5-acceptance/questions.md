# Questions for the owner

## A1 (T3, 2026-12-26): Owner review: The nightly checks stay red until you run the record-taking job once

**Question:** The nightly job judges every drawn scene against a record taken on the hosted machines
themselves. Adding the eight interface scenes to that inventory adds eight rows with no record yet, and a row
with no record counts as one failure. How should this goal land them?

**Options:**

- Add the scenes and leave their records to the owner's one dispatch of the nightly workflow's
  `record-presentation-baselines` input, which measures the whole inventory as many times as a record takes and
  hands back `benchmarks/runner-baselines.jsonl` as an artifact to commit. This is exactly what
  `work/m4-frame-bench/summary.md` did for the eight rows already there ("The nightly checks stay red until you
  run the record-taking job once and keep its file"). An agent cannot run it: a workflow dispatch is outside the
  `gh` set agents may use.
- Hold the interface scenes out of the nightly inventory until the records exist. That leaves this goal's
  *Done when* item on nightly rows unmet and nothing to record against, since the records are taken by the very
  job the rows would be in.
- Let a row with no record pass. That would mean loosening the nightly judgement, which is the owner's to
  decide and which this goal's *Scope* rules out.

**Chosen:** The first. The scenes go into the inventory with the nightly policy on them, the scheduled nightly
stays red on the missing records until the owner runs the recording dispatch once and commits the file it hands
back, and summary.md says so under *Before you merge* with the command. The check workflow, the full gate and
the goal's own CI are unaffected: the nightly is a scheduled workflow of its own.

**To change it later:** Removing a scene name from the inventory and its committed record lines; the records
themselves are history and are never written over.
