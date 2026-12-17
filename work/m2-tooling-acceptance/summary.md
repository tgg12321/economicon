# The full proof on every system

## For the owner
**What changed for you:**
- Large-world checks now run by themselves on all three systems
- Mods are proven through saving, replaying, pictures and inspection
- The trading game now checks itself against every engine change

**Before you merge:**
- One promise finishes only once you merge this: every check green on the shared copy

## Details

### What was built

Every *Done when* item and subclause of the M2 epic and its sixteen children is now accounted for in a proof
matrix in `work/m2-tooling-acceptance/progress.md`: 194 rows, each naming the test, command or artifact that
proves it, its inputs, the expected result, the actual result and the evidence file or CI run it came from.
The goal's own mechanical gate, `grep -cE '^\|.*\| unrun \|' progress.md`, reads **0**: no row is missing a
result. Every proof was rerun at full size against this build - nothing is reduced, skipped or carried over
from a child goal's older green run - and the tested commit, SDK, platform, sizes, seeds, thread counts and
artifact paths are recorded with it. `work/m2-tooling-acceptance/evidence/t1` through `t14` hold the
transcripts.

New code and tests, beyond the reruns:

- **Full-size acceptance on CI** (`.github/full-size-acceptance.ps1`, the `full-size-acceptance` job in
  `.github/workflows/ci.yml`). Three cases - `core-load`, the million-row `stores` case and
  `save-round-trip` - run in Release with the workflow's entity reduction switched off, and the script then
  reads the result files back and refuses unless each class contributed at least the number of passing tests
  its proof needs. `Quality.Tests/FullSizeAcceptanceJobTests` pins the job over the workflow text and
  `FullSizeAcceptanceVerdictTests` drives every refusal the script can give.
- **Help agrees with the binary, and every exit code is reached** (`Cli.Tests/HelpAgreesWithTheBinaryTests`,
  `EveryExitCodeTests`, `FailedRunAsAToolReadsItTests`): every verb, option and listing the help text
  advertises exists in the binary, and each documented exit code has a test that reaches it.
- **TestMod through the whole of M2** (`TestModEventReadByAnotherPackTests`, `TestModRefusedScenarioTests`,
  `RunSnapshotImageTests`, `InspectQueryTests`, `EveryScenarioRecordedAndReplayedTests`,
  `EveryScenarioAsPeersTests`): the mod's commands, events, tunables, stores, images, queries, bundles,
  refusals and peer runs all go through the public CLI entry point, and `EngineSourcesNameNoModTests` proves
  no engine file names the mod.
- **Continuation and peered-save proofs** (`PeeredSaveContinuationTests`, `FullSizeAutosaveRestoreTests`,
  `ScenarioSessionContinuationTests`): a peered save now compares the save tick's own checkpoint and every
  peer's command log, and the ten full-size autosaves the benchmark measures are really read back and
  restored, each against the hash the run recorded at that tick.
- **Two speed fixes.** `engine:content-read` is back inside its 300 ms median budget by sizing the three
  collections a content read fills from the file's own def count (`src/Economicon.Content/DefSet.Reading.cs`),
  and the publication-copy and invariant-checking allowances were re-set from fresh measurements on this PC
  under the owner's answer to Q3, with both baselines re-recorded as the median of five runs.

**How to see it working.**

- The gate: `pwsh -NoProfile -File scripts/check.ps1` (seconds) and `-Full` (about 14 minutes).
- The full-size cases exactly as CI runs them: `pwsh -NoProfile -File .github/full-size-acceptance.ps1 -Results tmp/acceptance`.
- The whole benchmark suite against its baselines: `dotnet run --project src/Economicon.Cli -- bench engine`
  (exit 0; 45 of 45 scenarios inside their limits on this PC).
- The mod's refusal through the shipped binary:
  `dotnet run --project src/Economicon.Cli -- run testmods/TestMod/scenarios-refused/module-no-catalog-holds.json --json`
  (exits 2 naming the module the binary does not hold). The mod's other paths run through the same public
  entry point the tests use, since no mod assembly is loaded until the mod loader arrives later:
  `dotnet test tests/Economicon.Cli.Tests --filter "FullyQualifiedName~TestMod"`.
- The matrix itself: `grep -cE '^\|.*\| unrun \|' work/m2-tooling-acceptance/progress.md` (0) and the tables
  from `### The proof matrix` onwards in that file.

### The final review

**Adversary round 1 (commit `e03ff683`): FIX FIRST**, two findings, both against *Done when* items - CI was
red at the branch head, and the matrix still had two `unrun` rows. The CI failure became task T14 (and found
the save-allocation instrument problem below); E11's row was filled from T10's evidence, and E1's row was
recorded as half-provable until the merge.

**Adversary round 2 (commit `1caed97f`): SHIP.** Both fixes confirmed, each with a probe that goes red when
the behaviour the fix guards is broken: an extra object per chunk and a 1 KiB per-save allocation are both
still caught by the allocation test, turning off its deliberate collect-through makes its self-proof fail, and
the bound itself is unchanged at 256 bytes plus 32 a chunk. The matrix gate reads 0, E11's citations check out
and E1's row claims no merge result it does not have. Sixteen consecutive runs of the allocation test on the
shared PC passed.

**Disagreements: none.** Nothing in either report was disputed.

### Assumptions (reverse any of them)

- **A1** - the new end-to-end picture test (it crosses four goals' work) runs on every quick check rather than
  only in the slow set, because the repo's rule for the slow set is a time bracket and these two tests take
  225 ms and 87 ms. Reversing it is one line on the test class.
- **A3** - under the owner's answer to Q3, the publication copy's allowance is 1 ms instead of 0.5 ms (worst
  measured 813,900 ns) and ten invariant rules may add three tenths of the same world's time instead of one
  tenth (worst quiet reading 26.1 %); the off path keeps its tenth, and both baselines were re-recorded as the
  median of five runs on this PC.

### Decisions recorded on the way

- **T1** - the proof matrix is kept as Markdown tables in progress.md with an `unrun` marker, over a
  `matrix.json` twin: one file to read, and the gate is one grep.
- **T1** - the whole benchmark suite was rerun three times rather than the two misses alone, because `bench`
  has no scenario filter and a suite run costs about 95 s.
- **T2** - the per-row counts were derived from the committed full-suite transcripts rather than re-running
  each row's filter: the same evidence, 36 fewer builds.
- **T9** - the full-size cases run in one ubuntu job in sequence, not a three-way matrix or inside the `check`
  job: the cases are seconds behind a build that costs minutes, and the `check` job must keep its reduced
  entity count.
- **T9** - a case proves it ran its whole proof by the fewest passing tests each class must contribute, not by
  exit code (which cannot tell "all six ran" from "the filter matched nothing") or by exact test names.
- **T13** - the content read's cost was cut by sizing its collections from the file's def count rather than by
  pooling buffers: the overage is collection pressure, measured at 169 MB a load, and sizing is the change
  that needs nothing pooled or returned.
- **T14** - an exact allocation bound is read off the lowest of a run's readings, because
  `GC.GetAllocatedBytesForCurrentThread` only ever over-reports; an earlier attempt to filter by collection
  count bracketed too wide a window and rejected three exact readings on CI. The bound was never loosened.

### Notes for review, with their reasons

The `check.ps1 -Full` guard scan reports three, all explained in progress.md:

- `tests` - a renamed test,
  `Scenarios_TheEnginesSuite_HoldTheRuleCheckingCoreLoadsAtATenthOverTheWorldTheyAreReadAgainst` (T11): it now
  judges the three-tenths allowance the owner approved in Q3, so its name says three tenths instead of a
  tenth. Nothing was removed or skipped.
- `.github/workflows/ci.yml` - changed (T9): the new `full-size-acceptance` job.
- `.github/full-size-acceptance.ps1` - changed (T9, then T12): the case table, filters and required counts;
  T12 added the new full-size autosave-restore proof to the `stores` case.

`benchmarks/baselines.jsonl` carries two re-recorded baselines, which the owner approved in Q3 (A3 above).

### Still open

**Parked questions: none.** Q2 (how the automatic checks reach the trading game) and Q3 (the two speed
limits) were both answered by the owner on 2026-12-17 and both answers are carried out.

**One item waits on the merge.** E1 asks for all fourteen children merged with every check green on the shared
copy. The branch half is proved - nine of nine CI jobs green and `bench engine` exiting 0 with a baseline for
all 45 scenarios on this PC - but this goal's own branch reaches the shared copy only when the owner merges
this pull request. That is the one half no task can run, and it is the single *Done when* subclause without a
run result.

**T10 was rescoped by the owner's answer to Q2.** goal.md still describes an engine-side CI job that checks
out the trading game; the owner chose instead that the game owns its own checks, pinned to the engine commit
it uses plus a nightly run against engine main. The engine-side work is therefore the recorded evidence of the
game's own job, not a job in this repo (follow-up 50).

**Follow-ups raised by this goal (25-54), none of them in its scope:**

- 25, 35 - two benchmark baselines were recorded on a different machine shape than their neighbours; only the
  owner can re-record them.
- 26, 43 - `econ bench` has no `--scenario` filter, so confirming one budget costs the whole suite.
- 27, 34, 42 - `SamplePackNamesTests` scans every file under `tests/` and breaches the 3 s fast cap under
  core contention; it wants a cheaper scan, not a looser cap.
- 28 - `m2-field-images`'s notes call `FieldImageLoadTests` slow-tier; it is not, and it is cheap.
- 29 - `PublicApiGateTests` gates the live worktree, which makes it the repo's flakiest test under load.
- 30, 31 - a save-size difference worth a note in `m2-snapshots`, and a desync scenario named for a drift it
  does not produce as peers.
- 32, 33 - `engine:snapshot-diff` and `engine:snapshot-query` sit over their own baselines while far inside
  their budgets.
- 36, 37 - setting a tunable a world does not have answers twice, and the only engine tunable is read at world
  build time.
- 38 - `content ids` of an unchecked pack set answers `total: 0` with `ok: true`.
- 39 - `hash-trail`'s exit-code-0 row is slow-tier because its only trail takes seconds.
- 40, 41 - the full-size job runs on ubuntu only, and nothing reads `runner-timings.json` across runs.
- 44 - `AddedCostLimit` judges two scenarios whose medians are measured minutes apart in one pass.
- 45 - `engine:content-read` and `engine:content-load` allocate 1.9 GB a pass and sit within 10 % of their
  budgets, so they stay the suite's most load-sensitive scenarios.
- 46, 47, 48 - three allocations in the content path (`DefBinding.Positions`, `DefBinding.References`,
  `DefSet.Reading.ReadEntry`, and `resolve`'s 15 MB for a pack with no parent).
- 49 - the serve determinism test takes 161 ms alone but has flaked in the fast tier under load.
- 50 - goal.md's wording for the trading game's CI job no longer matches the owner's answer to Q2.
- 51 - the ~120 µs regression in the invariant-checking path was never root-caused; the allowance the owner
  re-set accommodates it.
- 52 - a mod's own benchmark suite cannot be run from the CLI, so TestMod's scenarios are measured only
  through tests. A moddability gap.
- 53 - `CommittedPackTests` scans gitignored scratch folders, so a repo copy under `tmp/` turns the fast check
  red on a duplicate pack ID that is not in the commit.
- 54 - `SaveReport` reports `mostAllocated`, a maximum, so the counter inflation T14 characterised can show up
  in reported numbers.

### The checks

- CI run **50154817240** at `527abc95`: green in all nine jobs - `check` on ubuntu, windows and macOS,
  `multi-peer` on all three, `native-aot`, `full-size-acceptance` (`core-load` 6 passed, `stores` 6 passed,
  `save-round-trip` 1 passed) and `compare-trails`, whose four trails were 645,874 bytes each with one sha256.
  Everything after that commit is documentation and evidence.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` at the branch head: **GREEN in 860.6s** (build 42.6 s, all tests 815.3 s, guard scan 2.7 s), with the three
  notes below and nothing else.
