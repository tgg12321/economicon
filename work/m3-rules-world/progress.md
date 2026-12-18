# Progress

## 2026-12-17 - Planned 8 tasks

Planned from `work/m3-rules-world/goal.md` (approved 2026-12-17). The nine *Done when* items are the plan's
outcomes, copied verbatim. goal.md's *Approach* suggested about seven tasks; the split came out at eight
because *Conditions and effects* is one outcome over two distinct mechanisms (gating a modifier's value, and
writing through a system's declared writes) with different risks, and each is a session's work on its own.
Task 7 instead pairs the two mod proofs (the sample data mod and TestMod) that the Approach lists together,
and the gates are `finish-goal`'s, not a task.

**State of the prerequisites.** Both direct prerequisites are on `main`: `67ba0f03 docs: finish
m3-rules-compile` and `7f9118a7 docs: finish m3-world-content` are in `origin/main`, and
`src/Economicon.Content/Rules/` is present in this worktree. Approach step 0 (the blocking rule) is therefore
satisfied and no task starts blocked.

**The gap the goal closes.** Nothing binds rules to a world today. `grep -rl "RuleValue\|IRuleValues\|
CompiledRule" src/Economicon.Sim/` returns no file, and all ten callers of `ContentLoad.Of` hand it
`new RuleValueCatalogue([])` (`ContentCommand.cs:67`, `ContentFingerprintLoad.cs:85`, `ContentReadLoad.cs:102`,
`ContentTrail.cs:51`, `CoreLoadWorldsContent.cs:57`, `DefsLookupLoad.cs:143`, `InputFrameBindings.cs:62`,
`PatchedContentLoad.cs:170`, `ScenarioContent.cs:55`, `WholeContentLoad.cs:108`) - `m3-world-content`'s
assumption A6 ("a run registers no rule values"). A world also receives only `DefDatabase`
(`WorldBuilder.cs:42,80`, `World.cs:120`), never the load's `CompiledRules`. T1 and T2 close both halves.

**Where the risks sit.** *Risks and unknowns* in goal.md maps onto the tasks that must answer it, each as that
task's first acceptance criterion (the decision record):

- Filtered values against the batch layout -> T2. `CompiledRule.Evaluate` takes `firstRow`/`count` and
  `IRuleValues.Column` returns one contiguous span (`RowsPerBatch = 256`), which `TableStore.Read<T>(column)`
  satisfies for a whole column but not for a scattered set of rows; `m3-rules-compile` left this as its
  follow-ups 6 and 26, explicitly for this goal. T2's criterion allows either compaction into the batch's
  columns or a clear refusal, whichever the research supports, and demands a test for that boundary - a
  mechanism whose inputs cannot all be listed gets a boundary, not completeness.
- Rounding and modifier order -> T3, which also measures `modifier-load` early, as the Approach asks.
- Write boundaries -> T5: effects must go through `SystemStoreAccess`/`DeclaredAccess` (the scheduler's
  existing contract), never a second mutation path.
- Failure context -> T6: `DefRule`/`DefModifier`/`DefEffect` already carry `RulePosition` (pack, file, line)
  and `CompiledRule.FailureOf` decodes a packed failure without allocating; the tick and system come from
  `SystemContext`. The bounded shape follows the repo's existing `RunBrokenRules(Total, Limit, Listed)`.
- Unspecified sequencing -> T5 (modifier against effect on one value, and the order of several effects).
- Scope growth -> the plan adds no rules-layer surface without a consumer in the same task.

**Files outside src that tasks will change, each with its reason at the time:** `benchmarks/baselines.jsonl`
(T3, the first `modifier-load` baseline for the owner's PC), `src/**/PublicAPI.Unshipped.txt` (T1, T2, T7 for
the registration and binding API), a `.verified.*` golden (T6, the bounded failure report's shape), and a new
shipped scenario under `scenarios/` (T8). No task needs a process file. goal.md allows a
`.github/workflows/*.yml` change; the plan avoids needing one (see A1).

**Where the bench goes (routine choice).** `modifier-load` gets its own `EngineSuite.ModifierLoad.cs` plus
`ModifierLoad.cs`, as `rules-load` did, over adding it to `EngineSuite.cs`: that file is 377 lines against a
400-line limit (`m3-rules-compile` follow-up 12 says the same).

**Note for T3.** `rules-load`'s committed baseline came from an unusually quiet pass
(`m3-rules-compile` follow-up 20), and the owner games on this PC while agents work. A `modifier-load` median
over the 3 ms budget is a parked question for the owner (loosening a budget is his), not a plan change; the
other tasks keep moving while it waits.
