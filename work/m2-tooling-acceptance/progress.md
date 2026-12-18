# Progress

## 2026-12-16 - Planned 10 tasks

The eight *Done when* items became ten tasks, two over the usual six to eight. Why: the first item alone
maps every *Done when* item and subclause of the M2 epic and sixteen merged child goals, whose goal.md and
summary.md files are about 650 KB together - more than one session can read. The matrix is split into four
family tasks of four children each (T2 bytes/images/reports/commands, T3 sessions/peers/snapshots/saves,
T4 replays/diff/bisect/invariants/queries, T5 control API/tier A/decimal math/faulted world), so each
session reads four children's *Done when* sections and summaries, reruns those proofs at full size and
fills its own rows. The remaining items are one task each; the three that are nearly whole goals of their
own (TestMod across every path, the scenarios working together, full-size CI) are not split further
because each needs one build and one set of worlds in front of it.

Order follows the goal's *Approach*: T1 pins the ground truth and measures the whole engine suite on the
owner's PC first, so a budget miss or a missing baseline shows before any CI wiring. The family tasks are
independent of each other and only need T1's matrix format. TestMod (T6) comes before the combined run
(T7), which snapshots and restores a TestMod world. CI wiring (T9) comes after the combined cases exist,
so it wires cases that have already run here. The trading-game job (T10) depends only on T1 and can be
taken whenever a session has the machine free, since it spends most of its time waiting on two gates.

No task is blocked. All of M1 and every one of the sixteen listed children are on `main` already (checked
with `git log origin/main --grep "finish <child>"` on 2026-12-16), and `origin/main` is an ancestor of this
branch, so the *Decisions already made* "waits on `<child>` reaching main" case does not arise. T1 records
the merge commits as the goal's closure item asks.

What the first session will find waiting for it, from the survey done while planning (each to be confirmed
in the session, not taken from here):

- `benchmarks/baselines.jsonl` holds 54 entries for this PC covering 53 scenario names; `engine:id-keys` is
  the one registered scenario with no entry. T1's fourth criterion is that gap.
- The nightly job runs `econ bench engine` over the whole suite with no filter, so M2 benchmarks are
  covered by construction; T1's fifth criterion is the test that keeps it that way.
- `.github/` is marked `open` in `quality/protected-paths.txt`, so the two CI tasks are the agents' to do
  with a reason here. `scripts/` is not: neither CI task may change the gate script.
- The game finds the engine by walking up for a folder named `economicon` holding `Economicon.slnx`
  (`tradegame-game/Directory.Build.props`, `scripts/check.ps1`), and `Directory.Packages.props` imports
  `quality/Packages.props` from the same place. T10's checkout layout has to satisfy both; locally that
  means `-p:EngineRoot=` pointing at this worktree.
- Help is already table-driven (`src/Economicon.Cli/Verbs.cs` is read by both `Program` and `HelpCommand`),
  and `HelpCommandTests` covers much of item 4. T8's work is the subcommands, the verbs added outside M2,
  the exit-code coverage and the deliberate-failure demonstration.
- Follow-up 24 lists budgets already at or past their limit on the owner's PC (content read, publish,
  sprites). `econ bench engine` exits non-zero on any of them, so T1 may meet a miss that is not M2's.
  A miss is remeasured on a quieter PC; if it stands, it is a narrow fix or a parked question, never a
  loosened budget.

## 2026-12-17 - T1: the acceptance ground truth, the whole engine suite measured, the nightly guard

Pinned what the rest of the goal proves against: the proof matrix and its rules, the environment the
measurements were taken in, the engine suite measured whole on the owner's PC, and a test that keeps the
nightly job judging that whole suite.

### Decision: how the proof matrix is kept, and how a row with no result fails acceptance (T1, 2026-12-17)
**Options:**
- *Markdown tables in progress.md, `unrun` in the Actual column until a task fills it.* The matrix lives
  where the goal's second acceptance criterion says it must, and every later task edits it in the same file
  it already appends its entry to. A row with no result carries the literal word `unrun` in its Actual cell,
  so counting table lines whose Actual cell is still that word -
  `grep -cE '^\|.*\| unrun \|' work/m2-tooling-acceptance/progress.md` - is the mechanical gate:
  `finish-goal` cannot close the goal and summary.md cannot claim an item passes
  while the count is above zero. The pattern is anchored at the table's own leading pipe so that prose
  about the matrix (this record included) never counts as an unfinished row. Cost: a 154-row table
  is edited by hand, and a typo in a row id is caught by nothing.
- *A machine-readable `matrix.json` beside progress.md plus a test that fails on any row with no result.*
  Gives schema checks and a red gate instead of a grep, but progress.md must still carry the matrix the
  criterion asks for, so every row would be maintained twice - two sources of truth over 154 rows, and the
  one the owner reads would be the one that drifts.

**Sources:** the goal's own acceptance text (`work/m2-tooling-acceptance/plan.json`, T1 criteria 1 and 2,
and `work/m2-commands-persistence/goal.md` *Done when*); the repo's existing habit of keeping per-goal
evidence as committed text under `work/<goal>/`; measured here: the anchored gate over the written skeleton
returns 154, one per row, while an unanchored `grep -c unrun` returns 164 - the ten extra lines are prose
about the matrix, which is why the gate is anchored at the leading pipe of a table row.

**Chosen:** Markdown tables in progress.md with `unrun` as the no-result marker. One source of truth, the
owner reads it without opening anything else, and the grep is as mechanical a gate as a test would be.

**Rows carry:** `#` (the row id; a subclause written later as `E4.1` when an item splits), the item or proof
family in the epic's or the goal table's own words, the proof (the test name, the command or the artifact
that shows it), the inputs it was given, the expected result, the actual result (`unrun` until a task fills
it), and the evidence path.

**Evidence lives** under `work/m2-tooling-acceptance/evidence/<task>/`: small textual reports (JSON reports,
gate output, command transcripts) are committed there; anything large or binary (snapshots, saves, PNG field
images) is referenced by path and size and not committed. The Evidence column holds that path.

### The environment the matrix was pinned in

| What | Value |
|------|-------|
| Tested commit | `6e93cd95dda503971b3b8c967d308c8b57791ebb` (2026-12-16T21:54:29-06:00, "docs: plan m2-tooling-acceptance"), branch `goal/m2-tooling-acceptance` |
| SDK | .NET SDK 10.0.405, commit 13555f31c6, MSBuild 18.9.25+13555f31c; host 10.0.16 x64 |
| Platform | Windows 11 Pro 10.0.26300, RID `win-x64` |
| CPU | AMD Ryzen 9 9950X3D 16-Core Processor, 16 cores / 32 logical, 4.3 GHz max, 33,345,097,728 bytes of RAM |
| Processors the agent job sees | 16 (`scripts/agent-job.ps1` holds this session to CPUs 16-31; the stored baselines were recorded with the same 16, which is why they match) |

M1 and the sixteen children land on `main` by fast-forward, so there is no merge commit per child: the
commit that closes a child is its own `docs: finish <child>` commit. Those, in merge order:

| Goal | Closing commit on `main` | Date |
|------|--------------------------|------|
| `m1-measurement` | `0f9b9e1a` | 2026-12-06 |
| `m1-fixed-math` | `83e1dc07` | 2026-12-08 |
| `m1-rng-ids` | `be5209cf` | 2026-12-08 |
| `m1-entities` | `e2572230` | 2026-12-09 |
| `m1-table-stores-hashing` | `9e82b84e` | 2026-12-09 |
| `m1-world-schedule` | `d844294e` | 2026-12-09 |
| `m1-determinism-analyzers` | `b75be0f6` | 2026-12-09 |
| `m1-ci-hash-compare` | `b6a119a4` | 2026-12-09 |
| `m1-jobs` | `cf23b916` | 2026-12-10 |
| `m1-acceptance` (closes M1) | `10cb3ba2` | 2026-12-10 |
| `m2-binary-format` | `37c404b0` | 2026-12-09 |
| `m2-field-images` | `e807d5fb` | 2026-12-09 |
| `m2-run-reports` | `1aca3753` | 2026-12-10 |
| `m2-commands-events` | `a56aa8ef` | 2026-12-10 |
| `m2-play-sessions` | `463f8b1c` | 2026-12-11 |
| `m2-snapshots` | `2bc0585d` | 2026-12-11 |
| `m2-replays` | `2d4fcc82` | 2026-12-12 |
| `m2-multi-peer-checks` | `b74a253e` | 2026-12-15 |
| `m2-invariants-bundles` | `50cb6295` | 2026-12-15 |
| `m2-queries-watches` | `22d6d6e3` | 2026-12-15 |
| `m2-control-api` | `b553ff3c` | 2026-12-15 |
| `m2-faulted-world` | `d262744e` | 2026-12-15 |
| `m2-saves` | `cef2a311` | 2026-12-16 |
| `m2-diff-bisect` | `9c37e012` | 2026-12-16 |
| `m2-tier-a-stores` | `1b070470` | 2026-12-16 |
| `m2-decimal-math` | `2b03bad8` | 2026-12-16 |

The M1 epic folder `work/m1-core-sim-runtime/` holds only goal.md and status.md: the epic itself was closed
by `m1-acceptance`. Five children were touched again after their closing commit by later fixes
(`m2-play-sessions` `a60e6ce8`, `m2-faulted-world` `3bc6dcb8`, `m2-saves` `5e3982d7`, `m2-diff-bisect`
`1bd1808b`, `m2-tier-a-stores` `f336af72`); the matrix proves behaviour at the tested commit above, which
contains all of them.

### The proof matrix (skeleton)

Every row is filled by the task that runs its proof; until then the actual result is the word unrun.

### The epic's eleven *Done when* items

| # | Item | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|------|-----------------------------------|--------|----------|--------|----------|
| E1 | All fourteen children merged, CI green on main (three OS, NativeAOT, hash comparison, multi-peer); econ bench exits 0 on the M1 and M2 suites on the owner's PC with a stored baseline for every *Performance* scenario | the `check` workflow over all nine jobs on this goal's branch head (T14); `econ bench engine --json` in Release on the owner's PC (T1's three passes, T11's five, T13's four); the merge itself is the owner's and cannot be proved by an agent | the branch head `527abc95`, which carries every child plus T11, T12 and T13, run once through the three `check` gates, the three `multi-peer` jobs, `native-aot`, `full-size-acceptance` and `compare-trails`; the whole engine suite's 45 scenarios at 16 processors on a quiet PC | every job green and the benchmark suite exiting 0 with a stored baseline for every *Performance* scenario | **proved on the branch; only the merge itself waits on the owner.** Run 50154817240 is green in all nine jobs - `check` ubuntu 1,844.6 s, macos 2,125.5 s, windows 2,560.6 s, all three `multi-peer` jobs, `native-aot`, `full-size-acceptance` (all three cases, every proof ran) and `compare-trails` (4 trails, the same 645,874 bytes and sha256 each). `bench engine` **exits 0, 45 of 45 scenarios inside their budgets** (T13's quiet pass `bench-engine-4.json`), and all 45 report a stored baseline for this PC, so every *Performance* scenario has one and `benchmarks/baselines.jsonl` gained no line it was missing (T1). The sixteen children already on `main` are green there; this goal's own branch reaches `main` only when the owner merges the pull request, which is the one half of this item no task can run | GitHub run 50154817240, `evidence/t14/ci-nine-jobs.txt`, `evidence/t13/bench-engine-4.json`, `evidence/t1/bench-engine*.json`, `evidence/t11/bench-engine-final-5.json` |
| E2 | **Record and replay.** Every sample records a replay; econ replay exits 0 with equal checkpoints and final trail, at 1 and 8 threads in both directions and regular-to-NativeAOT; a changed command exits 1 naming the first differing checkpoint; a foreign version or module list is refused with a documented code | `Cli.Tests/EveryScenarioRecordedAndReplayedTests` (slow, added by this task); RP3-RP6's `RunReplayTests`, `ReplayedRunTests`, `ReplayCommandTests` and `ReplayRecordedElsewhereTests`; a NativeAOT binary published and driven here | the seven scenario files the engine ships and the two TestMod ships, each recorded at 1 worker and played back at 8 and the reverse, at the size they ship at (no entity cap set); the eight regular-build recordings replayed by a NativeAOT `econ.exe` published here; one bit flipped in a recording's last checkpoint hash | every playback exits 0 with every checkpoint and the final trail equal; the changed recording exits 1 naming the first differing checkpoint; a foreign version or module list is refused as a usage error | 19 passed, 0 failed (8.9 s, Release), the final trail equal whichever way round the thread counts are - `autosave-load c0ad091f4ee148e9`, `core-load adf0535f24c8719b`, `desync-component 8a28aa7c4baaf330`, `desync-off 93b1cfc03da264f7`, `desync-table 65a8b21b8e063e5e`, `diag-load e4f564b215f1ab88`, `dispatch d5339dee56f31073`, `stockroom 19a577a355072972`, `turn-order db328d2d95c105c5`; the NativeAOT binary (11.9 MB, tier L for Core and Sim) replayed all eight recordings with exit 0, pass true and no differing tick; the flipped bit gave pass false at tick 5, `db328d2d95c105c4` against `db328d2d95c105c5`, exit 1; the refusals stand at RP5's 27 and RP6's 8 passed | `evidence/t7/record-replay-threads.txt`, `evidence/t7/cli/aot-source-runs.jsonl`, `evidence/t7/cli/aot-replays.jsonl`, `evidence/t7/cli/replay-8-threads.json`, `evidence/t7/cli/replay-tampered.json` |
| E3 | **Continuing a loaded world.** Multi-slot and TestMod worlds, snapshotted and saved at tick 300, match uninterrupted ticks 301-600 at 1 and 8 threads, one case with commands already received for tick 301 or later; the non-store state checklist survives the round trip; command buffers and the sim event queue are empty at a boundary | `Cli.Tests/ScenarioSessionContinuationTests` and `TestModSessionContinuationTests` (the later-tick orders case added by this task); SN3-SN5's `Persistence.Tests/WorldSnapshotTests` and `WorldRestoreTests` and `Core.Tests/EntityIdAllocatorRestoreTests` | the multi-slot scenario world and TestMod's, snapshotted and saved at tick 300 and carried on to tick 600 at the other worker count (1 then 8, and 8 then 1), one case submitting 400 orders in the tick before the save for a tick the world has not run; the nine non-store state items re-checked against this build | each loaded run gives the uninterrupted run's whole hash trail for ticks 301-600, the save carries the orders for the ticks not yet run, and every non-store item survives the round trip with the command buffers and the sim event queue empty at the boundary | 10 passed, 0 failed (182 ms); the loaded save held all 400 orders aimed at tick 300 and later; the checklist re-ran green here, 27 passed for the snapshot and restore list and 13 for the allocator, the same 40 T3 recorded; reverting the one line that copies kept orders into a save failed exactly the two new cases and nothing else | `evidence/t7/non-store-state-persistence.txt`, `evidence/t7/non-store-state-core.txt` |
| E4 | **Desync found automatically.** Three shipped desync scenario files; econ bisect --json reports tick 537 with the store (and the entity); econ diff of the two tick-537 snapshots lists exactly the changed field by pack:name; two equal runs report no divergence and exit 0; all through the binary's entry point | `econ bisect --json` and `econ diff --json` rerun here through the published binary; DB1-DB5's `Persistence.Tests/SnapshotDiffTests`, `BisectCountTests` and `Cli.Tests/BisectCommandTests`, `DiffCommandTests`, `DiffRefusalTests` | the three shipped desync scenario files: `desync-off` against `desync-table`, against `desync-component`, and against itself, each at the size they ship at | each differing pair names tick 537 with the store and the row or the entity; `econ diff` of the two tick-537 snapshots lists exactly the one changed field by `pack:name`; the equal pair reports no divergence and exits 0; all of it through the binary's entry point | the table pair exits 1 at tick 537, store `engine:desync-ledger`, row 2, field 0, 1,614 against 1,615, inside interval 501-599, 7 checkpoints, 2 re-simulations; the component pair exits 1 at tick 537, store `engine:desync-stock`, entity `2#1`, field 0, 539 against 540; the equal pair exits 0 with a null tick and 0 re-simulations; each `econ diff` of the snapshots bisect wrote exits 1 listing that one field and nothing else; DB1-DB5 stand at 0 failed | `evidence/t7/cli/bisect-desync-table.json`, `evidence/t7/cli/bisect-desync-component.json`, `evidence/t7/cli/bisect-equal.json`, `evidence/t7/cli/diff-split-table.json`, `evidence/t7/cli/diff-split-component.json` |
| E5 | **Many peers.** Every sample as 2 and 4 in-process peers at k = 2 with peer 0 ordering; equal checkpoint hashes and passing assertions; CI on three operating systems; an altered peer fails naming tick and store; a tier A system and a differing module list are refused by name | `Cli.Tests/EveryScenarioAsPeersTests` (its turn-delay pin added by this task); MP1-MP6; the `multi-peer` CI job on windows, ubuntu and macos | the nine shipped scenario files as 2 and as 4 in-process peers at a turn delay of 2 with peer 0 ordering, at the size they ship at; the discovery guard over the folders they ship in | every peer of every scenario ends on equal checkpoint hashes with its claims passing, the run reports the turn delay of 2, discovery finds every eligible file and fails when none is found, and an altered peer, a tier A system or a differing module list is refused by name | 19 passed, 0 failed (12.2 s, Release) with the delay now pinned at 2 - setting the pin to 1 failed 18 of the 19, so the pin bites; `econ run scenarios/turn-order.json --peers 2 --threads 2 --json` exits 0 with 2 peers, turn delay 2, and 6 of 6 checkpoints compared and agreed; MP1's 37, MP3's 16 and MP4's 7 passed carry the altered peer and both refusals, with the `multi-peer` job green on all three operating systems | `evidence/t7/peers-2-and-4.txt`, `evidence/t7/cli/peers-2-turn-order.json`, GitHub run 49980791594 |
| E6 | **Autosave.** autosave-load: 1,000 ticks, 8 workers, a save every 100; no tick over 13.9 ms; non-save ticks keep core-load's median and p99; zero bytes on the sim thread and tick workers; compression and writing on the host's background worker with progress; background allocation reported and flat in world size; GC count and total pause reported with no generation 2; all ten saves restore to the run's hash at their tick | `econ bench engine` scenarios `engine:autosave-load` and `engine:core-load` (T1's three Release passes on the owner's PC); SN7-SN10's `Persistence.Tests/BackgroundSaveTests`, `BackgroundSaveAllocationTests` and `Cli.Tests/BenchAutosaveLoadReportTests`, `AutosaveLoadScenarioTests`, `SnapshotWriteThreadTests` | the full-size autosave world, 1,301 ticks at 8 workers with a save every 100, Release, three passes, read against the same world without saving | no tick over 13.9 ms, the plain world's median and p99 kept, nothing allocated on the sim thread or the tick workers, compression and writing on the host's background worker with progress, background allocation flat in world size, the collection count and pause reported with no generation 2, and all ten saves restoring to the run's hash at their tick | median 1.85 ms, p99 2.32 ms, maximum 4.82 ms against `core-load`'s 1,923,300-1,946,000 ns medians, 0 hitches; **0 bytes** on the sim thread and the tick workers; 13 saves written, 36,524,945 bytes of save progress reported, 4,480 background bytes a save; **no collection of any generation and 0 ns of pause**; every save restored to the world of its own tick (SN9), each compressed to 7.73-7.86 MB on the host's background worker in 140 reported chunks (SN7); SN8 5 passed, SN10 3 passed, 0 failed | `evidence/t1/bench-engine.json`, `evidence/t1/bench-engine-run2.json`, `evidence/t1/bench-engine-run3.json`, `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt` |
| E7 | **Saves.** Snapshot plus design section 6 metadata plus commands received for later ticks; a different store order loads through the ID table with every store hash unchanged; a version 1 store loads under version 2; missing modules and a newer format version are refused by name; truncated, oversized and fuzzed files are refused without a crash or unbounded allocation; loading reports progress on the background worker | SV1-SV8's `Persistence.Tests/SaveTests` (golden `Save.Bytes.verified.txt`), `SaveReaderTests`, `SaveStoreVersionTests`, `SavedModuleTests`, `SaveBytesFuzzTests`, `BackgroundLoadTests`; `Sim.Tests/WorldRestoreRemapTests`, `StoreMigrationTests`, `WorldRestoreDisagreeingStoresTests`; `Cli.Tests/StockroomSaveTests`; `econ bench engine` scenario `engine:save-load` | a save of a snapshot with its metadata and the orders received for later ticks; a save whose stores are written in another order; a version 1 store loaded under version 2; a save missing a module and one of a newer format version; truncated, oversized and randomly changed files (100,000 cases over the whole file and 100,000 over the payload, Release); a full-size load in the background | the bytes are exactly the documented format and read back field by field, a different store order loads through the ID table with every store hash unchanged, the old store version migrates in order, the missing module and the newer format version are refused by name before any mutation, every bad file is refused without a crash or unbounded allocation, and the load reports its stages on the background worker | SV1 14 passed for the bytes and the reader and 47 for the documented verbs, SV3 18, SV5 14 (both 100,000-case runs in Release), SV6 7, all 0 failed; `engine:save-load` loaded 9 of 9 saves back to hash `0xF0CA63AB8486FB84` at tick 100 from 7,461,422 bytes of 36,524,528 over 282 chunks, stages read 18.6-19.3 ms, decompress 835-837 ms, check 9.8-10.0 ms, remap 4.1-5.1 ms; the orders a save carries for ticks not yet run reload and carry on identically (E3) | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Sim.txt`, `evidence/t3/tests-Cli.txt`, `evidence/t1/bench-engine.json`, `evidence/t7/non-store-state-persistence.txt` |
| E8 | **Claude at the controls.** The complete econ serve sequence in a test run: per-run token start, step 1 tick, run to tick 100, paged table and entity JSON, grid PNG matching the documented mapping, watched field change with tick and system, tunable and command taking effect next tick, snapshot queried by econ inspect giving the live JSON of that tick; a tokenless request refused; loopback or user-limited pipe only; nothing listens unless a host starts it | CA1-CA18's `Cli.Tests/ServeCommandTests`, `ServedQueryTests`, `ServedOrdersTests`, `CallCommandTests`, `DrivingAServedWorldTests`, `ServedRoundTripTests`, `TestModQueryAndWatchTests`; `Net.Tests/ControlListenerTests`; the whole sequence driven by hand against this build, in T5 and again here | `core-load` served in T5 and `turn-order` and `autosave-load` served here, each driven over its own run's connection file with `econ call`: the tick, a step, run to tick 100, a paged table page and an entity, a grid column as a PNG, a watch and the change it caught, a tunable and a command, a snapshot read back by `econ inspect`, then stop; plus a request carrying an emptied and a changed token, and one sent after the host stopped | the host starts paused behind a per-run token, each request answers with the tick it applies to, the tunable and the command take effect in the next tick and no sooner, the watched change names its tick and system, the snapshot gives `econ inspect` the same JSON the live query gave at that tick, the PNG follows the documented mapping, a tokenless or wrong token is refused, the listener is a loopback socket or a user-limited pipe only, and nothing answers unless a host is running | T5's `core-load` run: a named-pipe endpoint with a 43-character token, tick 0 before anything, one step to 1, run to 100 at hash `434579d5074d4bb6`, a 65,536-row page then `--from 20 --limit 3`, a watched change at tick 101 in `engine:core-load-fold`, a 1,281,172-byte snapshot over 6 stores whose `econ inspect` JSON was byte-identical to the live query, a flipped token refused `-32001`, and `host:stop` at tick 102 withdrawing the connection file. Here: on `turn-order` a client's own mark submitted at tick 0 was refused as no mark of that world and logged with the tick, system and reason, then one submitted for tick 1 turned the trail from 12345 to **125345** at the next step, reported by `world:watched` as tick 1, system `engine:apply-commands`, was `0` now `125345`, and the snapshot of tick 2 answered `econ inspect` with exactly the live query's JSON; on `autosave-load`, setting the one engine tunable gave `f98ada8b81c9d320` after a step against `417041fa0cc45057` on an untouched run served from the same tick-0 hash, with 0 and a rate value refused by name and the set counted in the run's command log; `world:field-image` gave a 9,614-byte 1000x1000 PNG whose columns are flat and whose rows ramp 0 to 6,999,993 through the nine documented viridis stops, which is what the fill writes; an emptied token was refused by the client and a changed one by the host (`-32001`), and after `host:stop` a request was told no world is served there. CA1-CA18 stand at 0 failed | `evidence/t7/cli/serve/sequence-commands-and-tunables.txt`, `evidence/t7/cli/serve/autosave-grid-column0-tick1.png`, `evidence/t7/cli/serve/serve-turn-order.json`, `evidence/t7/cli/serve/serve-autosave-set.json`, `evidence/t7/cli/serve/serve-autosave-plain.json`, and T5's by-hand section below |
| E9.1 | Its own commands, accepted and refused, recorded and replayed identically with the refusals in the report | `Cli.Tests/TestModScriptedCommandTests`, `TestModReplayTests`, `RunSnapshotImageTests` (`RunOfAModsScenarioWithOrders_CountsTheOneItsModApplied_AndNamesTheOneTheModRefused`) | the mod's scenario of two of its own orders, one its desk accepts and one its lane-full rule refuses, through the CLI entry point; the recording replayed at 1 and 8 threads, without the mod, and against another version of it | both orders are in the run's command log, the report lists the refusal with the mod's own command type and reason, and the replay refuses the same order for the same reason at every checkpoint | 13 passed, 0 failed | `evidence/t6/tests-Cli.txt` |
| E9.2 | Another pack reads its event in the tick it was published | `Cli.Tests/TestModEventReadByAnotherPackTests` (added by T6) | the mod's shipped dispatch scenario with a second pack (`watcher:crates`) inserted in its module list, run through `Program.Run` with both modules in the catalog | the watching pack is handed every dispatch in the tick the mod published it, and the run passes | 1 passed, 0 failed; with the watcher taken back out of the module list the case fails, so it is not vacuous | `evidence/t6/tests-Cli.txt` |
| E9.3 | Its tunable and its command over the control API, then replayed | `Cli.Tests/ServedOrdersTests` (`SetTunable_`, `SubmitCommand_`, `TheOrdersAClientSends_`) | the mod's crates-a-tick tunable and its own command type set and submitted over `econ serve`, then the run's recording played back | each takes effect in the next tick, what the world would refuse is refused with the engine's own reason and queues nothing, and the recording plays back to the same state | 9 passed, 0 failed | `evidence/t6/tests-Cli.txt` |
| E9.4 | Its broken rule bundled and reproduced at the same tick | `Cli.Tests/RunBundleTests` (`Run_OfAScenarioWhoseRuleBreaks_`, `Run_OfAScenarioHashedEveryTick_`), `ReplayBundleTests` (`Replay_OfABundleOfABrokenRule_`, `Replay_FromTheBundledWorldInsteadOfTheRunsStart_`) | the mod's workshop capacity rule broken through `econ run`, and the bundle that run wrote replayed both from the run's start and from the bundled world | the bundle holds the world the failing tick was handed, and `econ replay` of it meets the same failure at the same tick and fails as the run did | 4 passed, 0 failed | `evidence/t6/tests-Cli.txt` |
| E9.5 | Its version 1 store loads under version 2, and a save made with it is refused when it is missing | `Cli.Tests/StockroomSaveTests` | a save of the mod's stockroom written a version behind, loaded by the mod at version 2 and ticked on; the same save loaded into a world built without the mod | the mod's own migration runs, the next delivery lands in the migrated store, and the load without the mod is refused naming the mod's module and its version | 3 passed, 0 failed | `evidence/t6/tests-Cli.txt` |
| E9.6 | The same refusal through a snapshot restore | `Cli.Tests/TestModSnapshotTests` (`RestoreInto_AWorldBuiltWithoutTheMod_IsRefusedNamingTheModsMissingStore`) | a snapshot of the mod's world restored into a world built without the mod | the restore is refused naming the mod's missing store rather than leaving a half-filled world | 1 passed, 0 failed | `evidence/t6/tests-Cli.txt` |
| E9.7 | Its stores in diffs by `pack:name` | `Cli.Tests/ModStoreDiffTests`, `DiffCommandTests` (`Diff_OfTwoStatesThatPartedAtOneField_`) | two snapshots of the mod's world parted at one field of one of its stores, compared by `econ diff` in text and JSON | the difference names the mod's store by its pack-qualified name with the row, the field and both values | 3 passed, 0 failed | `evidence/t6/tests-Cli.txt` |
| E9.8 | Live and snapshot queries of its stores, asserted on the decoded answer | `Cli.Tests/TestModQueryAndWatchTests`, `InspectQueryTests` (`Inspect_OfTheModsStockroom_PrintsTheCratesItsOwnDeliveriesPutOnEveryShelf`, pinned by T6) | every query of the mod's own state put to a running world and to a snapshot of it, a watch on a field of its store, and `econ inspect` of the snapshot's `testmod:stock` | live and snapshot answer the same bytes, the watch logs the change naming the mod's own system and module, and the snapshot answer is the page of the mod's four shelves with the crates its own deliveries put on them (2, 4, 6, 8), its total and its next page | 11 passed, 0 failed | `evidence/t6/tests-Cli.txt` |
| E9.9 | Decoded pixels of its grid stores | `Cli.Tests/RunSnapshotImageTests` (`RunOfAModsScenarioWithOrders_ThenInspectOfItsSnapshot_DrawsTheModsGridAsItStoodAtTheLastTick`), `DrivingAServedWorldTests` | the mod's grid drawn by `econ inspect --image` from the snapshot a run left, and its floor drawn over the served API, both read back pixel by pixel | every pixel is the colour the public mapping gives that cell's value, at the tick the picture was taken | 2 passed, 0 failed | `evidence/t6/tests-Cli.txt` |
| E9.10 | Its passing scenarios as 2 and 4 peers | `Cli.Tests/TestModPeersTests`, `EveryScenarioAsPeersTests` (`Run_WithAScenarioTheRepoShips_AsPeers_AgreesAtEveryCheckpoint`, slow) | every scenario the mod ships, and every scenario the repo ships, as 2 and 4 in-process peers at turn delay 2 | each run exits zero and every peer agrees at every checkpoint; a peer holding the mod at another version refuses the run naming the mod and both versions | 28 passed, 0 failed (the shipped sweep counts the engine's own scenarios in the same cases) | `evidence/t6/tests-Cli.txt` |
| E9.11 | Its failing scenarios reach their declared refusals instead of counting as passes | `Cli.Tests/TestModRefusedScenarioTests` (added by T6), over `testmods/TestMod/scenarios-refused/` | the two files the mod expects refused, a claim that does not hold and a module no catalog holds, each solo and as 2 and 4 peers | each exits on the code it declares, 1 for the failed claim and 2 for the missing module, and says why; no peer count turns a refusal into a pass; and the folder of files that must pass holds none of them | 7 passed, 0 failed; the shipped binary refuses the second file the same way, exit 2, naming `testmod:cold-store` 1.0.0 | `evidence/t6/tests-Cli.txt`, `evidence/t6/cli/refused-no-module.json` |
| E9.12 | The tier A test mod's storage and maths proofs | `Persistence.Tests/AuthorityModDecimalTests` | the authority-tier mod's decimal ice grid and melt rate saved, restored, advanced at 1 and 8 threads, and played back from a recording | every store reaches the recorded hash of its melt whatever the thread count, and the saved world's hashes come back unchanged | 8 passed, 0 failed | `evidence/t6/tests-Persistence.txt` |
| E9.13 | The tier A test mod is refused for multi-peer play | `Session.Tests/SessionStartCheckTests` (`Build_AWorldRunningAnAuthorityTierSystem_`, `Build_AWorldWhoseStoreHoldsDecimalNumbers_`) | a peer group built over a world running an authority-tier system, and one whose store holds decimal numbers | the group is refused by name, naming the system (`authority:warming`) or the store and the tier, before any tick runs | 2 passed, 0 failed | `evidence/t6/tests-Session.txt` |
| E9.14 | No engine file names the mod | `Quality.Tests/EngineSourcesNameNoModTests`; `git grep -in testmod -- src/` rerun in T6 | every line of `src/` searched for the mod's name, the search itself proven by a canary it does find | nothing under `src/` names the mod | 2 passed, 0 failed; the grep returns no output and exits 1, no matches | `evidence/t6/tests-Quality.txt` |
| E10 | **Visibility.** run, sweep, replay, diff, bisect, inspect and serve each have --json and design section 9's exit codes with a test per code; econ help --json lists every verb with its options and exit codes, checked against the verbs the binary has; each run writes runs/<id>/ with report.json, log.jsonl and trace.json when asked; a slowed test tick appears as a hitch with its zones and the writer flushes as it goes; every listing has a default limit, a total and paging, shown by a 1,000,000-row query; any failed run writes a bundle that econ replay <bundle> reproduces with that one command | `Cli.Tests/EveryExitCodeTests` (a row per declared verb and exit code, and one test that compares the table with the verbs the binary dispatches), `HelpAgreesWithTheBinaryTests`, `HelpCommandTests`, `RunReportTests`, `FailedRunAsAToolReadsItTests` (added by T8), `HitchCaptureTests`, `ContentIdsCommandTests`, `InspectQueryTests`, `SnapshotQueryCostTests` (slow), `BenchSystemTimesTests`, `CoreLoadWorldsTests`, `RunBundleTests`, `ReplayBundleTests`; the shipped binary driven by hand in T8 | every (verb, exit code) pair the binary declares, each reached by an input of its own; each verb's own usage text against its help entry; a failed run asked for a trace, followed from the `folder` its own JSON names; ticks the clock made slower than the budget, with and without capture and at page sizes 3 and 0; a def-ID listing paged with a limit and a skip; a query page of a million-row grid; bench reports of one and of two modules; the bundle a failed run's report names, replayed in one command | every exit code is reachable and no row reaches a code no verb declares; help names every verb, subcommand, option, exit code and format the binary has and nothing it does not; the folder the run's JSON names holds the report, the log, the commands, the replay, the trace and the bundle and no file besides; a slowed tick appears as a hitch with its zones and the log is whole however the run ended; every listing carries a limit, a total and a page; every system's three times are attributed to the module whose pack names it; and one command reproduces the failure, matching the rule, tick and module the report recorded | 160 passed, 0 failed over the eleven fast classes; the table stands at 51 verb-and-code pairs, equal to the binary's, and deleting one row fails the comparison; help was stale three ways before T8 (`content`'s `def` and `ids` subcommands, its `--id` option and its exit code 4) and the comparison caught all three; the shipped binary gave exit 4 for `content def --id nothing:here`, a paged `content ids --json` with its total, skipped and limit, and a passing `run --json --trace` whose `folder` held the five files such a run leaves with `bundle.file` null | `evidence/t8/tests-Cli.txt` |
| E11 | pwsh scripts/check.ps1 -Full passes in tradegame-game built against main, with no file in that repo changed | The game repo's own `check` job (`tgg12321/tradegame-game`, `.github/workflows/check.yml`), which checks the engine out beside the game at the ref it names and runs `pwsh scripts/check.ps1 -Full` in the game folder; and the same gate run locally against a worktree of this branch's tip (T10) | The game's `main` at `ea0ed96` against engine `main` commit `ea53a447` in CI (runs 50121148345 and 50121157457); locally the game at `ea0ed96` against a detached worktree of this branch at `7c3b7389`; a deliberate game-test failure on `ci/red-proof` as the controlled red | The game's full gate passes against engine `main` with no tracked game file changed, and goes red when a real game test fails | Both `main` runs green; the local gate `GREEN in 25.9s` (build 17.8s, tests (all) 7.8s, guard scan 0.3s) against this branch's tip with no tracked game file changed; `ci/red-proof` red at the `Full gate` step with every earlier step green | pass | `evidence/t10/game-gate-local.txt` |

### The child goals' proof families

#### `m2-binary-format`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| BF1 | Primitive round trips | `ByteFormatRoundTripTests`, `ByteFormatOneByteFormTests` (Core, fast) | every fixed- and variable-size kind, at its bounds and at random values | every value reads back as written; one byte form a kind | 35 cases passed, 0 failed | `evidence/t2/tests-Core.txt` |
| BF2 | Generated round trips | `ByteFormatMarkedStructTests`, `ByteFormatRoundTripTests.MarkedStruct_AnyValue_ReadsBackAsWritten`, `Economicon.Analyzers.Tests/ByteFormatGeneratorTests` | structs marked for the generator, with the reader and writer the generator emits compiled from source | a generated pair round-trips every member of its struct | 4 + 8 = 12 passed, 0 failed | `evidence/t2/tests-Core.txt`, `evidence/t2/tests-Analyzers.txt` |
| BF3 | Canonical bytes | `ByteFormatGoldenTests` against its three recorded golden files | the fixed-size kinds, the variable-size kinds and the marked structs; win-x64, Release | the bytes equal the recorded goldens | 5 passed, no golden changed | `evidence/t2/tests-Core.txt` |
| BF4 | Bounds and allocation checks | `ByteFormatAllocationTests`, `ByteWriterTests`, `ByteReaderRefusalTests`, `ByteReaderVariableSizeRefusalTests` | buffers too short, lengths claiming up to 2 GB, text that is not Unicode, repeated writes over one buffer | refused without a crash, under 16 KB held on a claim of 2 GB, 0 bytes over a round trip | 115 passed, 0 failed | `evidence/t2/tests-Core.txt` |
| BF5 | 100,000-case slow fuzz runs | `ByteFormatFuzzTests` slow tier (`Read_OfManyRandomAndDamagedBytes_IsRefusedOrReadWithinItsTimeAndMemory`, `SlowCases = 100_000`) | 100,000 random and damaged cases for each of the 18 kinds, plus records with a damaged id; Release, full size | every case is refused or read inside its time and memory, never a crash | 39 of 39 passed in 6.7 s, exit 0 | `evidence/t2/bf5-fuzz.txt` |
| BF6 | Golden bytes across platforms | the `check` job of `.github/workflows/ci.yml` on three operating systems, running the golden tests with `-Full` | ubuntu-latest, windows-latest, macos-latest on this branch | the same goldens pass on all three | all three `check` jobs green on the branch head at `527abc95`: ubuntu in 1,844.6 s, macos in 2,125.5 s, windows in 2,560.6 s (the earlier run 50039204875 had them at 2,384.7 s, 2,233.2 s and 2,517.5 s) | GitHub run 50154817240, `evidence/t14/ci-nine-jobs.txt`, `evidence/t9/ci-three-platforms.txt` |
| BF7 | Generator diagnostics and caching | `ByteFormatRefusalTests`, `ByteFormatGeneratorCachingTests` (Analyzers) | a member of a type the format has no kind for, a member the generated reader cannot set, a name clashing with a generated method; a second compilation with nothing changed | ECON0120-0122 reported at the member; the generator's output is reused, not generated again | 27 passed, 0 failed | `evidence/t2/tests-Analyzers.txt` |
| BF8 | NativeAOT generated serialization | the `native-aot` CI job (publish, run `Economicon.Benchmarks --serialize-load`, compare against the recorded sample); locally `SerializeLoadCheckTests` | 110,000 records through the published ahead-of-time binary | the ahead-of-time bytes equal the recorded sample | job green at the merge base and on this branch (49975340473); 4 local checks passed | GitHub runs 49970465748 and 49975340473, `evidence/t2/tests-Benchmarks.txt` |
| BF9 | serialize-load | `econ bench engine` scenario `engine:serialize-load`; `SerializeLoadTests` | 1,000 records of a 32-byte payload a tick, 2 warm-up and 8 measured ticks; Release, 16 processors, three passes | median <= 50 us, p99 <= 100 us, max <= 300 us, 0 bytes a record | 13.5/20.5/48.0, 13.7/23.8/47.3 and 13.7/23.9/49.4 us median/p99/max, 0 bytes, 10,101,000 records written, 7.5 % under its baseline; the child recorded 14.5-16 us at the median. 17 shipped checks passed | `evidence/t1/bench-engine.json`, `bench-engine-run2.json`, `bench-engine-run3.json`, `evidence/t2/tests-Cli.txt` |
| BF10 | TestMod's generated struct | `WidgetSaleTests` against its recorded golden | TestMod's own marked struct, written and read through the public API only | the mod's struct round-trips and its bytes equal the golden | 3 passed, golden unchanged | `evidence/t2/tests-Cli.txt` |

#### `m2-field-images`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| FI1 | PNG structure and CRCs | `Crc32Tests`, `PngEncoderTests`, `PngEncoderErrorTests` (Core) | images from one pixel to 2,048 x 2,048, with and without alpha, rows of every byte multiple; a dimension below one and pixels of the wrong length | the file has the structure and the checksums a PNG reader expects; wrong sizes throw naming both lengths | 38 passed, 0 failed | `evidence/t2/tests-Core.txt` |
| FI2 | Decoded pixels and orientation | `PngDecoderTests`, `PngDecoderRefusalTests`, `PngDecoderAllocationTests`, `PngDecoderFuzzTests` (slow, 10,000 cases), `Sim.Tests/GridStoreImageTests` | every written image read back; damaged, truncated and foreign PNGs; 10,000 fuzzed files; row-major orientation of a grid store | every pixel comes back in row order; a damaged file is refused without unbounded allocation | 120 passed, 0 failed | `evidence/t2/tests-Core.txt`, `evidence/t2/tests-Sim.txt` |
| FI3 | Mapping edges and culture-independent descriptions | `FieldRasterizerTests`, `FieldImageJsonTests` (Core) | values on, below and above each end of the scale; the description read under several cultures | an out-of-scale value takes the nearer end's colour; the description reads the same in every culture | 33 passed, 0 failed | `evidence/t2/tests-Core.txt` |
| FI4 | Pixel fingerprints and goldens | `FieldImageFingerprintTests`, `FieldImageGoldenTests` (Core), `Cli.Tests/DecimalFieldImageGoldenTests` | the bowl, the orientation grid and the fixed-point diagonal; win-x64, Release | the pixels and their fingerprint equal the recorded goldens | 19 + 1 = 20 passed, no golden changed | `evidence/t2/tests-Core.txt`, `evidence/t2/tests-Cli.txt` |
| FI5 | 2,048 x 2,048 rendering | `econ bench engine` scenario `engine:field-image`; `PngEncoderTests.Write_TwoThousandAndFortyEightSquare_RoundTripsEveryPixel` (slow); `FieldImageLoadTests`; `EngineSuiteTests` | 2,048 x 2,048 = 4,194,304 cells, 5 warm-up and 101 measured ticks; Release, 16 processors, three passes | median, p99 and max <= 500 ms (the child's tightened budget), the picture's bytes unchanged | 52.5/62.2/64.1, 57.4/65.6/66.7 and 56.2/65.6/66.3 ms median/p99/max, 2,347,158 bytes of PNG every pass; the child recorded 54.3/89.2/89.9 ms and the same byte count. 9 shipped checks passed | `evidence/t1/bench-engine*.json`, `evidence/t2/tests-Core.txt`, `evidence/t2/tests-Cli.txt` |
| FI6 | Grid registration and unchanged hashes | `Sim.Tests/TableStoreGridShapeTests`, `GridStoreImageTests` | a table store registered with and without a grid shape, before and after the shape was added | a grid store draws row-major; a store with no shape is refused; every store hash is what it was before the shape | 28 passed, 0 failed; `engine:hash-load` still at its unchanged baseline | `evidence/t2/tests-Sim.txt`, `evidence/t1/bench-engine.json` |
| FI7 | Reused-buffer allocation | `FieldImageAllocationTests`, `FieldRasterizerTests` (the reused-buffer checks); the `engine:field-image` allowance | the same picture drawn over and over into one buffer, at 1,024 x 1,024, 2,048 x 2,048 and 4,096 x 4,096 | rasterizing and filtering allocate 0 bytes; a picture costs no more than the 512 bytes a tick the scenario allows | 5 passed; the scenario held 28,280 bytes of the 51,712 allowed over 101 ticks, which is 280 bytes a picture - the number the child recorded, flat in picture size | `evidence/t2/tests-Core.txt`, `evidence/t1/bench-engine*.json` |
| FI8 | TestMod images | `FloorPictureTests`, `InspectImageTests`, and the new `RunSnapshotImageTests` (T2) | TestMod's workshop floor as a grid store, drawn through `econ inspect --image`: from a world in process, and from the snapshot `econ run --snapshot` left of a scenario of the mod's own | the picture is the mod's grid at the tick it was taken, addressed by `pack:name`, with no engine file naming the mod | 21 + 2 = 23 passed, 0 failed | `evidence/t2/tests-Cli.txt`, `evidence/t2/fi8-run-snapshot-image.txt` |

#### `m2-run-reports`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| RR1 | Catalog and scenario refusals | `RunCommandTests`, `SweepCommandTests`, `Sim.Tests/ModuleVersionTests` | a scenario file that is missing, unreadable, of a foreign format version, naming a module or a version the catalog has not, with a seed range that is not one, with a command line the binary does not know | each is refused by name with exit 2 and the usage, and nothing is run | 53 + 23 = 76 passed, 0 failed | `evidence/t2/tests-Cli.txt`, `evidence/t2/tests-Sim.txt` |
| RR2 | Selectors and assertions | `ScenarioAssertionTests`, `EntitySelectorTests`, `RunAllocationTests` | selectors over stores, entities and fields, including state the world has not and values a field cannot hold; assertions that hold and assertions that fail | a passing claim exits 0; a failing one exits 1 naming the selector and the tick; a malformed one exits 2 | 43 passed, 0 failed | `evidence/t2/tests-Cli.txt` |
| RR3 | Complete reports and logs | `RunReportTests`, `RunFolderTests`, `RunSummaryTests`, `TickTimesTests`, `CoreLoadScenarioTests` (slow); `econ bench engine` scenario `engine:core-load-run-report` | a run writing its own folder with the report, the log and the trace; 100,000 entities over 1,301 recorded ticks at 8 workers | the report carries every field the format names; recording costs at most a tenth of core-load's median and the writer holds no more than its flush bound | 47 passed; recording added 11,300, 48,400 and 14,700 ns to a median of about 1,940,000 against the ~193,000 allowed, and the writer never held more than 4,134 bytes over 1,301 ticks - the child recorded +11,200 ns and the same 4,134 bytes | `evidence/t2/tests-Cli.txt`, `evidence/t1/bench-engine*.json` |
| RR4 | Repeat-run equality | `RunReportTests` (the repeat-run check), `WorkerThreadsTests` (slow) | the same scenario run twice, and run at 1 and 8 worker threads | both runs give the same trail, report and assertions | 6 passed, 0 failed | `evidence/t2/tests-Cli.txt` |
| RR5 | Every exit path | `RunCommandTests`, `ScenarioAssertionTests`, `RunSummaryTests`, `RunReportTests`, `SweepCommandTests`, `HelpCommandTests` | a run that passes, a claim that fails, a usage error and a module that throws, for both `run` and `sweep` | exit 0, 1, 2 and 3 each reached by a test, with its message on the right stream | 47 passed, 0 failed, every exit path covered | `evidence/t2/tests-Cli.txt` |
| RR6 | Bounded hitch capture including 10,000 captured hitches | `HitchCaptureTests`, including `MostBytesBuffered_OfARunOfTenThousandHitches_IsNoMoreThanOfARunOfAHundred` | runs capturing 100 and 10,000 hitches against a 13,900 us budget with 64 listed at most | a run of 10,000 hitches never holds more bytes waiting than a run of 100, because each goes onto the file as it is written (bound 8 KiB) | 12 passed, 0 failed; the bench run's writer held at most 4,134 bytes, the number the child recorded | `evidence/t2/tests-Cli.txt`, `evidence/t1/bench-engine*.json` |
| RR7 | 32-world sweep-load for 100 ticks on one 8-worker pool with solo-trail equality | `econ bench engine` scenarios `engine:sweep-load` and `engine:sweep-load-solo`; `EngineSuiteTests` (the pair's definition); `SweepCommandTests` (slow, solo equality at a smaller size) | 32 worlds of seeds 1-32, 100 ticks each, on one pool of 8 workers, against the same 32 seeds run one at a time; Release, 16 processors, three passes | the swept time is at most 1.1 x the summed solo time and every swept world's trail equals that seed's trail alone | ratios 0.994, 0.995 and 1.001 of the 1.1 allowed (3.514/3.529, 3.566/3.545, 3.564/3.630 s); all 32 trail hashes byte-identical between swept and solo in every pass; the child recorded 0.994. 53 shipped checks passed | `evidence/t1/bench-engine*.json`, `evidence/t2/tests-Cli.txt` |
| RR8 | Regular/native equality | the `native-aot` job (core-load through the managed library and the ahead-of-time binary, trails compared) and the `compare-trails` job of `.github/workflows/ci.yml`; locally `CoreLoadTrailTests`, `TestModTrailTests` | `core-load` at 2 threads through both builds; the three operating systems' trails against the linux reference | the trails are byte-identical between the managed and the ahead-of-time build and across the three operating systems | all five green on the branch head at `527abc95`: the three `check` gates, `native-aot`, and `compare-trails` reporting all 4 trails the same bytes at 645,874 bytes and sha256 `DE615D14F1FB521AD91D0D45FCA78BE97AEA238B6C6DDCCE685460E6D16D50C0` each; 8 local checks passed | GitHub run 50154817240, `evidence/t14/ci-nine-jobs.txt`, `evidence/t9/ci-three-platforms.txt`, `evidence/t2/tests-Cli.txt` |
| RR9 | TestMod runs and sweeps | `TestModScenarioTests`, `RunSnapshotTests` | TestMod's shipped scenarios run and swept through the public API only, one of them to a snapshot `econ inspect` then reads | the mod's runs pass their claims and its stores are reachable by `pack:name` | 12 passed, 0 failed | `evidence/t2/tests-Cli.txt` |

#### `m2-commands-events`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| CE1 | Command ordering | `Sim.Tests/WorldCommandTests` | commands submitted out of order, in the same tick, from several slots | they apply in slot then sequence order, the same on every machine | 12 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE2 | Queue limits | `WorldCommandRefusalTests`, `WorldCommandTests` (the queue limit) | a queue filled to its limit and past it, with payloads at and over their size | the command past the limit is refused by name and nothing is allocated for it | 15 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE3 | Actions and access checks | `WorldActionAccessTests`, `WorldActionCallTests`, `CommandRegistrationTests` | actions reading and writing stores they declared and stores they did not; a command type registered twice or not at all | an undeclared access is refused naming the store; a bad registration is refused by name | 18 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE4 | Deterministic rejection and reporting | `WorldCommandRejectionTests`, `WorldRejectedCommandTests`, `WorldRejectionEventTests` | commands a module refuses, more rejections than the report lists, the same run twice | the same commands are rejected with the same reason in the same order, counted and listed in the report | 19 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE5 | Same-tick and outbound events | `WorldEventTests`, `WorldEventRefusalTests`, `WorldEventRegistrationTests`, `WorldOutboundEventTests`; `Cli.Tests/DispatchTests` | events published and read in the same tick, events leaving the world for a host, an unregistered event type | a same-tick event is read in that tick; an outbound event reaches the host; an unregistered one is refused by name | 27 + 12 = 39 passed, 0 failed | `evidence/t2/tests-Sim.txt`, `evidence/t2/tests-Cli.txt` |
| CE6 | Tunables | `WorldTunableTests`, `WorldSetTunableTests`, `TunablesStoreReadBackTests` | a tunable set in the middle of a tick, read back, and set to a value outside its range | the new value takes effect next tick, never inside the tick it was set in; an out-of-range value is refused | 25 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE7 | Generated payloads and fuzzing | `CommandPayloadFuzzTests` (fast 200 cases, slow 50,000), `CommandPayloadTests` | 50,000 payloads of up to 48 random bytes, bytes added and lost, bits flipped; 16 ticks of hashes kept | a payload that is not a valid order changes nothing and is reported with the engine's reason, never a crash | 13 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE8 | Entity targets and structural changes | `WorldEntityCommandTests` | commands naming an entity, including one removed in the same tick, and commands that add or remove entities | a command for an entity that is gone is rejected by name; structural changes land at the tick boundary | 10 passed, 0 failed | `evidence/t2/tests-Sim.txt` |
| CE9 | Full command-load: 1,000 commands per tick, 10 % rejected, 10,000 events published and read | `econ bench engine` scenario `engine:command-load`; `Sim.Tests/CommandLoadTests`; `EngineSuiteTests` (the definition and the full-size suite line) | core-load's 100,000 entities plus 1,000 commands a tick with 100 of them rejected and 10,000 sim events published and read, over 1,301 ticks at 8 workers; Release, three passes | at most 1 ms over core-load's median and 0 bytes on the tick thread and the pool | added 178,600, 191,600 and 187,700 ns of the 1,000,000 allowed, 0 bytes; 900,900 applied, 100,100 rejected, 10,010,000 events published and 10,010,000 read; the child recorded +213,700 to +366,500 ns. 4 shipped checks passed | `evidence/t1/bench-engine*.json`, `evidence/t2/tests-Sim.txt`, `evidence/t2/tests-Cli.txt` |

#### `m2-play-sessions`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| PS1 | Transport ordering, limits and isolation | `Net.Tests/LoopbackTransportTests`, `LoopbackTransportRefusalTests`, `LoopbackTransportAllocationTests`, `NetStaticStateTests` | messages between one and several peers; a message over the 64-byte limit; an inbox filled past its 1,024-byte capacity; 2,000 measured send-and-receive rounds after 100 warm-up rounds | each peer sees only its own messages, in the order sent, exactly once; an over-sized message and a full inbox are refused by name; sending and receiving allocate nothing and no state is shared between transports | 24 passed, 0 failed, 0 skipped | `evidence/t3/tests-Net.txt` |
| PS2 | Next-tick and delayed turns | `Session.Tests/PlaySessionTurnDelayTests`; also PS6's `ScriptedCommandTests` and MP1's `ScenarioPeersTests` (slow) end to end | a turn delay of 0 (next tick) and of 2 ticks, 11 ticks run first | a command submitted at tick t applies at t + delay, the same on every machine | 2 passed, 0 failed | `evidence/t3/tests-Session.txt` |
| PS3 | Waiting for a turn | `Session.Tests/PlaySessionWaitingTests` (helper `HeldTransport`) | 2 slots, 11 ticks, a transport held open so one peer's turn never arrives | the session waits on the named tick instead of advancing, and goes on when the turn arrives | 5 passed, 0 failed | `evidence/t3/tests-Session.txt` |
| PS4 | 100,000-case message fuzzing | `Session.Tests/PeerMessageFuzzTests` (fast 2,000 cases, slow 100,000), `Persistence.Tests/CommandLogFuzzTests` (slow) | 100,000 generated peer messages and command-log records: bytes added, lost and flipped | every bad message is refused with the engine's reason, changes nothing and never crashes | 4 passed, 0 failed; both 100,000-case slow variants ran here in Release at full size | `evidence/t3/tests-Session.txt`, `evidence/t3/tests-Persistence.txt` |
| PS5 | Runs inside sessions | `Cli.Tests/RunSessionTests`, `SweepCommandTests` | `econ run` with a session over 20 ticks, and a sweep of sessioned worlds | the run inside a session leaves the same trail as the same run without one | 36 passed, 0 failed | `evidence/t3/tests-Cli.txt` |
| PS6 | Scripted-command refusals | `Cli.Tests/ScriptedCommandTests`, `RunCommandTests` | scripted commands naming an unknown slot, an unknown command type, a bad payload, and a tick past the run | each is refused by name before the run starts, with the slot or type in the message | 33 passed, 0 failed | `evidence/t3/tests-Cli.txt` |
| PS7 | Identical logs and bounded buffering for 1,000,000 commands | `Persistence.Tests/CommandLogTests`, `CommandLogWriterCostTests` (slow, 1,000,000 commands through a 4 KiB buffer); `Session.Tests/PlaySessionCommandLogTests` | 1,000,000 commands written through a 4 KiB buffer and through the 64 KiB default | every peer's log is byte-identical and the writer never holds its buffer capacity or more | 16 passed, 0 failed; the child recorded that over 1,000,000 commands the writer never held the buffer capacity or more (`work/m2-play-sessions/progress.md:834-838`) | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Session.txt` |
| PS8 | The four-slot order-sensitive scenario | `Cli.Tests/TurnOrderScenarioTests`, `TurnOrderAllocationTests` | the shipped four-slot scenario, 20 marks in file order, commands arriving in every order | the trail is the recorded 912345678912 every time and the run allocates nothing | 9 passed, 0 failed | `evidence/t3/tests-Cli.txt` |
| PS9 | Full-size session overhead and allocation | `econ bench engine` scenario `engine:core-load-in-session`; `Cli.Tests/EngineSuiteTests` (`Scenarios_...HoldCoreLoadInASessionAtItsSizeWithTheGoalsAllowanceOverIt`, slow `BenchJson_...RunsCoreLoadInASessionAfterCoreLoad_AndLeavesTheSameStateHash`); `Session.Tests/PlaySessionAllocationTests`; `Cli.Tests/RunAllocationTests` | core-load's 100,000 entities run inside a session for 1,301 ticks at 8 workers, against the same run without one; Release, 16 processors, three passes | at most 50 us over core-load's median, 0 bytes, the same final state hash | added median -3,000, +900 and -400 ns of the 50,000 allowed; 99th percentile +70,800, -43,300 and -21,500 ns; 0 bytes; 1,301 turns gathered, 0 commands recorded; final hash `0x6CF0D71E08FB928E`, equal to core-load's; the child recorded median +3,900 ns (`work/m2-play-sessions/progress.md:1047`). 8 shipped checks plus both suite lines passed | `evidence/t1/bench-engine*.json`, `evidence/t3/tests-Session.txt`, `evidence/t3/tests-Cli.txt` lines 1437 and 1486 |
| PS10 | A mod can use sessions | `Cli.Tests/TestModScriptedCommandTests`, `TestModScenarioTests` | TestMod's scripted commands and scenarios run in a session through the public module API only | the mod's commands apply at the delayed tick and its scenario claims pass | 11 passed, 0 failed | `evidence/t3/tests-Cli.txt` |

#### `m2-multi-peer-checks`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| MP1 | Every eligible shipped scenario as 2 and 4 peers at k = 2 | `Cli.Tests/EveryScenarioAsPeersTests` (fast and slow), `ScenarioPeersTests` (slow); the `multi-peer` CI job on windows, ubuntu and macos (`.github/peered-scenarios.ps1 -Folder scenarios -Peers 2,4 -Threads 2`) | every shipped scenario eligible for peers, run as 2 peers and as 4, turn delay 2, 2 threads | every peer of every scenario ends on the same state hash with no mismatch, and each peer's claims match | 37 passed, 0 failed; the `multi-peer` job succeeded on all three operating systems | `evidence/t3/tests-Cli.txt`, GitHub run 49980791594 |
| MP2 | Checkpoint and assertion equality | `Session.Tests/PeerHashCheckTests`, `PeerGroupTests`; `Cli.Tests/PeerReviewRegressionTests`, and MP3's `RunPeersTests` (slow) | peers compared every k = 2 ticks at checkpoints and at each scenario assertion | every checkpoint compares and agrees; a peer that drifts is caught at the first checkpoint after it drifts and named | 30 passed, 0 failed | `evidence/t3/tests-Session.txt`, `evidence/t3/tests-Cli.txt` |
| MP3 | Injected table and component mismatches | `Cli.Tests/RunPeersTests` (slow); `Session.Tests/PeerHashCheckTests` (the injected `play:stock` and `play:tons` drifts, helper `PeerDriftModule`) | a table value and a component changed on one peer only, mid-run | the mismatch is reported with the tick, the peer and the store, and comparing stops after it | 16 passed, 0 failed (the injected PeerHashCheck cases are counted in MP2) | `evidence/t3/tests-Cli.txt`, `evidence/t3/tests-Session.txt` |
| MP4 | Module and tier refusals | `Session.Tests/SessionStartCheckTests`, and MP2's `PeerGroupTests`; MP3's `RunPeersTests` | peers whose module lists differ by version, by a missing or an extra module, or carry 257 modules; a world with an authority-tier system or a decimal store | the group refuses to start and names exactly what differs | 7 passed, 0 failed | `evidence/t3/tests-Session.txt` |
| MP5 | Message fuzzing | `Session.Tests/SessionStartClaimFuzzTests` (fast 2,000 cases, slow 100,000), `SessionStartClaimTests`; PS4's `PeerMessageFuzzTests` | 100,000 generated session-start claims and 100,000 generated peer messages | every bad claim is refused by name and none starts a group | 8 passed, 0 failed; the 100,000-case slow variant ran here in Release | `evidence/t3/tests-Session.txt` |
| MP6 | TestMod peers | `Cli.Tests/TestModPeersTests` (all but its first case slow) | TestMod's scenarios as peers, 2 slots it plays, turn delay 2, 5 ticks | a mod's own content runs as peers through the public API and every peer agrees | 10 passed, 0 failed | `evidence/t3/tests-Cli.txt` |
| MP7 | Full peers-load against four solo worlds on one 8-worker pool | `econ bench engine` scenarios `engine:peers-load` and `engine:core-load-4-worlds`; `Cli.Tests/PeersLoadScenarioTests` (slow), `PeersLoadAllocationTests`; `EngineSuiteTests` (`Scenarios_...HoldFourWorldsAloneAndTheSameFourAsPeers`, `Scenarios_...MeasureTheFourWorldsAloneBeforeTheSameFourAsPeers`, slow `BenchJson_TheFourWorldsAndTheSameFourAsPeers_ReportTheAddedCostAndTheSameState`) | four solo worlds and the same four as peers on one pool of 8 workers, 400,000 live entities, 100 measured ticks after 5 warm-up; Release, 16 processors, three passes | at most 1.1 x the four worlds alone, every checkpoint compared with no mismatch, 0 bytes on the caller and all eight workers | medians 8,627,300, 9,456,300 and 9,437,000 ns; added -63,600, +130,700 and -84,400 ns of the 869,090 to 952,140 allowed; 105 checkpoints compared, 0 mismatches, 400,000 live entities, 0 bytes; hash `0xF4311D0C293E113D`; the child recorded ratio 0.95 of the 1.1 allowed (`work/m2-multi-peer-checks/progress.md:609-620`). 5 shipped checks plus all three suite lines passed | `evidence/t1/bench-engine*.json`, `evidence/t3/tests-Cli.txt` lines 1580 to 1582 |
| MP8 | Peers carried on from a save of every peer (the combined path no child test proved) | `Session.Tests/PeeredSaveContinuationTests`, added by this task | 4 peers, 4 slots, turn delay 2, checkpoints every 50 ticks: play to tick 1,000, save every peer, play that group on to 3,000; a second group of 4 peers built from those four saves and played to 3,000 | the loaded game's peers agree at every checkpoint, run only the ticks after the save, and every peer ends on the state hash the uninterrupted run ended on | 1 passed in 392 ms in Release and 193 ms in the fast tier; fails when the session restore is removed (1 failed, 161 ms) | `evidence/t3/tests-Session.txt` line 150 |

#### `m2-snapshots`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| SN1 | Boundary-copy measurements | no shipped test: the child's measurement at `work/m2-snapshots/progress.md:51-166` (a throwaway harness, re-measured by its reviewer at :2111-2113); its result is carried today by `engine:autosave-load`'s per-save cost (SN9) | 36,524,528 bytes over 8 stores copied at a tick boundary, 50 copies of each of the two ways | the copy fits in the tick budget's slack and the chosen way allocates nothing | the child measured medians 1.485, 1.510 and 1.500 ms with 0 bytes (the chosen way) against 11.48 ms of slack; the rerun here is SN9's 13 full-size saves of 36,524,945 bytes each, 4,480 background bytes a save and no hitch | `work/m2-snapshots/progress.md:51-166`, `evidence/t1/bench-engine*.json` |
| SN2 | Content-reference and ID-table bytes | `Content.Tests/ContentRefTests`, `ContentRefGoldenTests`, `IdTableTests`, `IdTableBytesTests`, `IdTableFuzzTests` (fast 300 cases, slow 100,000); `Sim.Tests/ContentRefInStateTests`, `TableStoreReadBackTests` | content references held in state, the ID table's bytes against its golden, 100,000 generated tables | a reference survives the round trip by stable ID, the table's bytes match the golden, and a malformed table is refused with a bounded allocation | 68 passed, 0 failed; the child recorded 100,000 cases with 14,570 read whole and at most 9,264 bytes allocated (`work/m2-snapshots/progress.md:177-180`) | `evidence/t3/tests-Content.txt`, `evidence/t3/tests-Sim.txt` |
| SN3 | Every store and non-store state item | `Persistence.Tests/WorldSnapshotTests` (the item-by-item list test), `WorldRestoreTests`; `Core.Tests/EntityIdAllocatorRestoreTests`; helper `WorldLook.EveryPieceOutsideTheStores` | a full world snapshotted and restored, every store and every item of the checklist below compared | the restored world equals the original item by item, with nothing outside the stores left behind | 40 passed, 0 failed; see the checklist below for the item-by-item mapping | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Core.txt` |
| SN4 | Tick-boundary refusals | `Persistence.Tests/WorldSnapshotTests` and `WorldRestoreTests` (their refusal cases) | a snapshot asked for mid-tick, with a sim event waiting, or with a spawn waiting; a restore into a running world | each is refused by name before anything is copied or mutated | 27 passed, 0 failed (the same two classes counted in SN3; the refusals are `WorldSnapshotTests.cs:152-203` and `WorldRestoreTests.cs:97-191`) | `evidence/t3/tests-Persistence.txt` |
| SN5 | Cross-thread continuation | `Persistence.Tests/RestoredWorldContinuationTests` (fast and slow), `RestoredHashTrailTests`; `Cli.Tests/TestModSnapshotTests` | a snapshot taken on the tick thread and restored on another, then ticked on | the restored world's trail continues the original's, hash for hash, whichever thread restored it | 29 passed, 0 failed | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt` |
| SN6 | Bounded chunks and fuzzing | `Persistence.Tests/SnapshotBytesTests`, `SnapshotBytesRefusalTests`, `SnapshotBytesFuzzTests` (fast 300 cases, slow 100,000) | chunk sizes 64, 256 and 1 MiB; nine malformed-byte refusals; 100,000 generated chunk streams | every chunk size round trips, each refusal names its reason within 4 KiB, and no case allocates over 192 KiB or crashes | 19 passed, 0 failed; the 100,000-case slow variant ran here in Release | `evidence/t3/tests-Persistence.txt` |
| SN7 | Compression and background progress | `Persistence.Tests/BackgroundSaveTests`; `Cli.Tests/SnapshotWriteThreadTests`; the child's compression measurement at `work/m2-snapshots/progress.md:1000-1094` (a throwaway harness) | Brotli quality 1, window 22, 256 KiB chunks over a full-size world; progress read while the write runs | the write reports its progress as it goes and the save file is a fraction of the raw bytes | 9 passed, 0 failed; the child measured a 29,251,025-byte file (80.1 % of raw) in 140 chunks, write median 76.3 ms, read back 138.2 ms, 32 bytes a save; this build writes the same 36,524,945 bytes in the same 140 chunks to a 7,711,288-byte file (21.1 % of raw), which agrees with SN9's 7.73-7.86 MB and is 3.8 times smaller than the child's figure - see the note on it below the matrix | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt`, `evidence/t1/bench-engine*.json` |
| SN8 | Continued ticking during writing | `Persistence.Tests/BackgroundSaveAllocationTests` (8 threads), `PooledCopyFirstSaveAllocationTests`, and SN7's `BackgroundSaveTests`; `Cli.Tests/LoadedQueuedCommandAllocationTests` | the world ticked on while a save is written in the background, including a save of a world with queued commands | ticking continues, the save is of the boundary it was asked at, and the tick thread allocates nothing | 5 passed, 0 failed | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt` |
| SN9 | Full autosave-load with all ten snapshots restored and checked | `econ bench engine` scenario `engine:autosave-load`; `Cli.Tests/FullSizeAutosaveRestoreTests` (slow, added by T12: the scenario's own ten saves kept, read back and restored), `BenchAutosaveLoadReportTests` (the same proof over a 400-entity pass), `AutosaveLoadAllocationTests` (slow) | the full-size world autosaved while it ticks, ten measured saves at ticks 500 to 1,400; Release, 16 processors, three passes | every measured save restores to the world of its own tick, the tick stays inside the frame budget, and the tick thread allocates nothing | medians 1,850,400, 2,004,600 and 2,067,700 ns, maxima 4,819,300, 5,927,900 and 5,187,500 ns, all under 13.9 ms; 13 saves written, 0 refused; each 36,524,945 bytes uncompressed to 7.73-7.86 MB with 4,480 background bytes and 97-112 ms of background work; all ten measured saves of a full-size pass of the scenario restored and checked, each restored state equal to the hash the run recorded at its own tick (ticks 500 to 1,400, 36,524,945 bytes each in 7.73-7.86 MB written, the tenth `0x048840F5B07C2948`, the same hash the bench pass ends on); 0 bytes on the tick thread; hash `0x048840F5B07C2948`; the child recorded median 1.4977 ms, 13 saves, 0 refused (`work/m2-snapshots/progress.md:2262-2267`). 7 shipped checks passed | `evidence/t1/bench-engine*.json`, `evidence/t3/tests-Cli.txt`, `evidence/t12/full-size-autosave-restore.txt` |
| SN10 | `autosave-load` as a shipped scenario file | `Cli.Tests/AutosaveLoadScenarioTests` (slow, 100,000 entities) | the shipped autosave-load scenario file run by `econ run` at its full size | the scenario runs through the same path a mod's scenario file would and reports the grid and the saves it claims | 3 passed, 0 failed | `evidence/t3/tests-Cli.txt` |
| SN11 | A mod can use snapshots | `Cli.Tests/TestModSnapshotTests` | TestMod's world snapshotted, written, restored and inspected through the public module API only | the mod's stores survive the round trip and stay reachable by their pack-qualified names | 10 passed, 0 failed (the same class as SN5) | `evidence/t3/tests-Cli.txt` |

#### `m2-saves`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| SV1 | Save bytes and metadata | `Persistence.Tests/SaveTests` (golden `Save.Bytes.verified.txt`), `SaveReaderTests`; `Cli.Tests/HelpCommandTests` (the documented save verbs); `docs/formats/save-file.md` | a save's header, metadata and body bytes against the golden; the reader over each field | the bytes are exactly the documented format and the reader reads back every field | 14 passed for the bytes and the reader, 47 for the documented verbs, 0 failed | `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt` |
| SV2 | ID remapping | `Sim.Tests/WorldRestoreRemapTests`, `WorldRestoreGroupingTests` | entity IDs that collide with the loading world's, free slots and reuse counters, a save whose grouping differs | every reference is remapped to the loaded world's IDs; a different grouping is refused by name rather than remapped (assumption A10) | 10 passed, 0 failed | `evidence/t3/tests-Sim.txt` |
| SV3 | Migration chains and refusals before mutation | `Sim.Tests/StoreMigrationTests`; `Persistence.Tests/SaveStoreVersionTests`, `SavedModuleTests`, and SV1's `SaveReaderTests`; `Cli.Tests/StockroomSaveTests` | a save two store versions behind, a chain of migrations, a missing migration, a module version the build does not have | the chain runs in order; a missing or impossible migration is refused by name before any mutation of the world | 18 passed, 0 failed | `evidence/t3/tests-Sim.txt`, `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt` |
| SV4 | Inconsistent-store rejection | `Sim.Tests/WorldRestoreDisagreeingStoresTests` | a save whose stores disagree about the same entity | the load is rejected with the store and the entity named, before anything is mutated | 3 passed, 0 failed | `evidence/t3/tests-Sim.txt` |
| SV5 | 100,000-case fuzz runs over both the file and the uncompressed payload | `Persistence.Tests/SaveBytesFuzzTests` (fast 300 cases, slow 100,000 over the whole file and a second slow 100,000 over the uncompressed payload), `SaveLimitTests`, `BadSaveTests` | 100,000 generated save files and 100,000 generated uncompressed payloads: bytes added, lost and flipped | every bad save is refused with the engine's reason, inside its read limits, and never crashes | 14 passed, 0 failed; both 100,000-case slow variants ran here in Release | `evidence/t3/tests-Persistence.txt` |
| SV6 | Background progress | `Persistence.Tests/BackgroundLoadTests` (profiler zones `save:read`, `save:decompress`, `save:check`, `save:remap`, `save:restore`) | a load run in the background while the caller goes on | progress is reported stage by stage and the caller is never blocked | 7 passed, 0 failed | `evidence/t3/tests-Persistence.txt` |
| SV7 | Full-size save round trip and staged load timing | `econ bench engine` scenario `engine:save-load`; `Persistence.Tests/FullSizeSaveRoundTripTests` (slow), `LoadCostTests` (slow); `Cli.Tests/SavedWorldLoadTests`, `ScenarioSessionContinuationTests`, `EngineSuiteTests` (`Scenarios_...HoldSaveLoadAtAutosaveLoadsSaveAndTheLoadBudget`, slow `BenchJson_TheSaveLoadScenario_ReportsEveryStageTheSaveAndAHashOfEveryLoad`); `Session.Tests/PlaySessionSaveTests` | the full-size world saved and loaded nine times with every stage timed; Release, 16 processors, three passes | every load ends on the state hash it was saved at, inside the 2-second budget, with every stage reported | medians 99,222,900, 104,719,300 and 103,000,200 ns; 9 of 9 loads to hash `0xF0CA63AB8486FB84` at tick 100 from 7,461,422 bytes of 36,524,528 over 282 chunks; stages read 18.6-19.3, decompress 835-837, check 9.8-10.0, remap 4.1-5.1, restore 41.8-68.3 ms; the child recorded a load median of 95.3 ms, 21 times inside the budget (`work/m2-saves/progress.md:974-1000`). 14 shipped checks plus both suite lines passed | `evidence/t1/bench-engine*.json`, `evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Cli.txt` lines 1446 and 1502, `evidence/t3/tests-Session.txt` |
| SV8 | A mod can use saves | `Cli.Tests/TestModSessionContinuationTests`, and SV3's `StockroomSaveTests` | TestMod's world saved and loaded through the public module API only, then carried on in a session | the mod's save round trips and its scenario carries on from it with the same trail | 4 passed, 0 failed | `evidence/t3/tests-Cli.txt` |

##### The non-store state checklist of `m2-snapshots` and `m2-saves`

Item by item, so the combined run can be judged against it later. Every proof below ran here in Release
(`evidence/t3/tests-Persistence.txt`, `evidence/t3/tests-Core.txt`, `evidence/t3/tests-Session.txt`), counted in
rows SN3, SN4, SN8 and SV7.

| Item | Listed in | Proof | Actual |
|------|-----------|-------|--------|
| The tick | `work/m2-snapshots/goal.md:81` | `WorldSnapshotTests.cs:226` (the item-by-item list), `WorldRestoreTests.cs:36` | passed |
| The entity ID allocator's free slots and their order | `work/m2-snapshots/goal.md:82` | `Core.Tests/EntityIdAllocatorRestoreTests.cs:30`, `WorldRestoreTests.cs:36` | passed |
| Every reuse counter | `work/m2-snapshots/goal.md:82` | `Core.Tests/EntityIdAllocatorRestoreTests.cs:43` and its cases at :93-165 | passed |
| The world seed (the random root) | `work/m2-snapshots/goal.md:83` | `WorldSnapshotTests.cs:226`, `WorldRestoreTests.cs:36` | passed |
| The queued commands, in apply order, with their bytes | `work/m2-snapshots/goal.md:84` | `WorldSnapshotTests.cs:226`, `WorldRestoreTests.cs:65`; `Cli.Tests/LoadedQueuedCommandAllocationTests.cs:33` | passed |
| Each store's written mark | `work/m2-snapshots/goal.md:85` | `WorldSnapshotTests.cs:226`, helper `WorldLook.EveryPieceOutsideTheStores` | passed |
| Command buffers and the sim event queue empty at the boundary (checked, never saved) | `work/m2-snapshots/goal.md:218-221` | `WorldSnapshotTests.cs:183` (an event waiting) and :203 (a spawn waiting), both refusals | passed |
| The session's per-slot sequence numbers | `work/m2-saves/goal.md:89-100` | `Session.Tests/PlaySessionSaveTests.cs:44`, over `Plays.EveryPieceOfTheSession` | passed |
| The session's turn bytes | `work/m2-saves/goal.md:89-100` | `Session.Tests/PlaySessionSaveTests.cs:44-48`; the refusal at `PlaySessionSaveTests.cs:58` | passed |

##### The one child figure this build does not reproduce (SN7)

`m2-snapshots` recorded a 29,251,025-byte save file for the full-size world, 80.1 % of its 36,524,845
uncompressed bytes (`work/m2-snapshots/progress.md:1010-1026`). This build writes the same world far smaller.
`econ inspect` on the snapshot this task wrote (`evidence/t3/cli/inspect-summary.json`) reports 36,524,945
uncompressed bytes in the same 140 chunks, in a file of 7,711,288 bytes: 21.1 % of raw, 3.8 times smaller than
the child measured. Two independent measurements here agree on the smaller figure: this CLI run and the
engine suite's own `engine:autosave-load`, whose saves are 7.73-7.86 MB (SN9). The child's own chunk sizes
were about 221 KB where this build's are about 50.6 KB, so the compressor is doing more work per chunk than
it did then. Nothing is worse: the saves shrank and every snapshot test passes. The row records this build's
number as its Actual and keeps the child's as history.

#### `m2-replays`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| RP1 | Hash intervals | `Sim.Tests/WorldStoreHashesTests`; `Cli.Tests/FloorHashIntervalTests` | per-tick hashing, a world interval of three, a store with its own interval, a store no system writes, a write caught at its next hash, four build refusals (an interval under one, a store asked for fewer than one tick, an interval for a store no module registered, two intervals for one store); a mod's floor store at its own interval | every store is hashed at its own interval, a hash-every-tick run and one that is not share every checkpoint they both take, each bad interval is refused by name at build time, and nothing is allocated between two checkpoints | 19 passed, 0 failed | `evidence/t4/tests-Sim.txt`, `evidence/t4/tests-Cli.txt` |
| RP2 | Bounded replay bytes and fuzzing | `Persistence.Tests/BadReplayTests`, `ReplayFuzzTests` (fast 300 cases, slow 100,000); `econ replay` over a file cut short | 100,000 generated replay files with bytes added, lost and flipped; the 600-tick `desync-off` recording cut to its first 200 bytes | every bad replay is refused with the engine's reason and the byte reading stopped at, inside its read limits, and never crashes | 22 passed, 0 failed, the 100,000-case slow variant ran here in Release; the cut file was refused with exit 2 and `At byte 197, reading chunk (Block): needs 4 bytes, 3 left`, and the whole 600-tick recording is 342 bytes | `evidence/t4/tests-Persistence.txt`, `evidence/t4/cli/replay-cut-refusal.json` |
| RP3 | Recordings of every sample | `Cli.Tests/RunReplayTests`, `SweepCommandTests` | each scenario the engine ships run and its recording played back (`diag-load`, `turn-order`, `autosave-load`, `core-load`, the three desync files), a run whose claim did not hold, and a sweep's recording of every sample | every run leaves a replay of the world it built and the ticks it played, even a failed one, and every recording plays back to that run's final hash | 41 passed, 0 failed (`autosave-load` recorded in 4 s and replayed in 8 s here at full size) | `evidence/t4/tests-Cli.txt` lines 1192 and 1219 |
| RP4 | Checkpoint verification at 1 and 8 threads in both directions | `Persistence.Tests/ReplayedRunTests` (including the public `PlayTo` call at `ReplayedRunTests.cs:76`); `econ replay --threads` run here | a recording made on one thread played back on eight and one made on eight played back on one; the 600-tick `desync-off` recording replayed here at 1 and at 8 threads | every checkpoint is compared and equal whichever way round the thread counts are, and `PlayTo` stops after the tick it was asked for and hands back that world | 16 passed, 0 failed; both CLI replays pass with 7 of 7 checkpoints compared and the same final hash `93b1cfc03da264f7` | `evidence/t4/tests-Persistence.txt`, `evidence/t4/cli/replay-desync-off.json`, `evidence/t4/cli/replay-8threads.json` |
| RP5 | Changed-command mismatch, every exit code and `--json` | `Cli.Tests/ReplayCommandTests` | a replay whose recorded command bytes were changed; each of the verb's four exit codes, including an engine error as 3; the `--json` form of what the playback found | the changed command is caught at the first checkpoint after it, with the tick named, and each exit code is the one the help text documents | 27 passed, 0 failed | `evidence/t4/tests-Cli.txt` |
| RP6 | Version and module refusals | `Persistence.Tests/ReplayRecordedElsewhereTests` | a replay recorded by another engine version, and one recorded against another module list | each is refused as a usage error naming both versions or the module, before anything is played | 8 passed, 0 failed | `evidence/t4/tests-Persistence.txt` |
| RP7 | Snapshot-start replay and the frozen file form | `Persistence.Tests/ReplayTests`, with goldens `Replay.Bytes.verified.txt` and `Replay.SnapshotBytes.verified.txt`; `docs/formats/replay-file.md` | a replay that starts from a snapshot instead of tick 0; the bytes of both forms against their goldens | a snapshot-start replay plays from the tick it was taken at, and both forms are exactly the documented bytes | 7 passed, 0 failed | `evidence/t4/tests-Persistence.txt` |
| RP8 | Regular-to-NativeAOT replay | the `native-aot` CI job, step *Replay every shipped scenario with the native binary* (`.github/workflows/ci.yml:268-276`) | every file in `scenarios/` recorded by the managed build at two threads and played back by the published ahead-of-time binary | each recording plays back under the build games ship as, with every checkpoint equal | job green at the merge base and on this branch (49975340473) | GitHub runs 49970465748 and 49975340473 |
| RP9 | The 1,000-tick replay budget | `econ bench engine` scenario `engine:core-load-replay`; `Cli.Tests/EngineSuiteTests` (`Scenarios_TheReplayScenario_PlaysBackTheRecordedRunsTicksAtATenthOverIt`, and slow `BenchJson_TheReplayScenario_PlaysEveryRecordedTickAtNoAllocationAndReadsAgainstTheRun`) | the full-size `core-load` world recorded and played back, 1,301 ticks and 1,401 checkpoints; Release, 16 processors, three passes | the playback's median stays within a tenth of the recorded run's own median and allocates nothing per tick | medians 1,929,900, 1,951,400 and 1,956,000 ns against the 1,971,000 ns baseline, 99th percentiles 2,125,500-2,177,600 and maxima 2,280,700-2,373,100 ns, 0 bytes, 0 hitches, 1,401 checkpoints compared and 29,550 replay bytes for 1,301 ticks; the child recorded replay medians of 1,936,700 to 1,997,700 ns over five passes, each within 1.1 % of its own recorded run (`work/m2-replays/progress.md:1228-1234`). Both suite checks passed | `evidence/t1/bench-engine*.json`, `evidence/t4/tests-Cli.txt` lines 1444 and 1511 |
| RP10 | The verb listed and a later version refused | `Cli.Tests/HelpCommandTests`; RP6's `ReplayRecordedElsewhereTests` | `econ help` and `econ help --json` over every verb; a replay whose format version is later than this build reads | `replay` is listed with its options and its four exit codes, and a later version is refused rather than guessed at | 47 passed, 0 failed | `evidence/t4/tests-Cli.txt` |
| RP11 | Recording costs nothing per tick | `Persistence.Tests/ReplayWriterCostTests`, `ReplayedRunCostTests` | a run recorded tick after tick after warm-up | recording allocates nothing on the tick thread | 2 passed, 0 failed; RP9's measured pass confirms it at full size with 0 bytes over 1,301 recorded ticks | `evidence/t4/tests-Persistence.txt`, `evidence/t1/bench-engine*.json` |
| RP14 | A mod can record and replay | `Cli.Tests/TestModReplayTests` | TestMod's scenario recorded and played back through the public module API only | the mod's run records and plays back to the same hash, with its own stores at their own hash intervals | 7 passed, 0 failed | `evidence/t4/tests-Cli.txt` |

#### `m2-diff-bisect`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| DB1 | Exact and paged table, component and entity diffs | `Persistence.Tests/SnapshotDiffTests`; `Cli.Tests/DiffCommandTests` | two snapshots differing in a table row, in a component field and in a store only one of them holds; pages taken with `--limit` and `--from` | every difference names the store by its `pack:name`, the row or the entity, the field and what each state holds there, and a page says its total and where the next one starts | 17 passed, 0 failed | `evidence/t4/tests-Persistence.txt`, `evidence/t4/tests-Cli.txt` |
| DB2 | All three desync files | `Sim.Tests/DesyncDemoModuleTests`; `Cli.Tests/DesyncDemoScenarioTests` | the shipped `desync-off`, `desync-table` and `desync-component` scenario files | each plants exactly what its name says, or nothing at all, and the plant reaches the state the run hashes | 15 passed, 0 failed (`TheShippedDesyncScenarios_DifferOnlyInWhatTheyPlant` among them) | `evidence/t4/tests-Sim.txt`, `evidence/t4/tests-Cli.txt` line 260 |
| DB3 | Tick 537 and exact field discovery through the binary entry point | `Cli.Tests/DesyncDemoTests`; `econ run`, `econ bisect --snapshots` and `econ diff` rerun by hand here | the three shipped scenarios run, each planted run bisected against the unplanted one, and the two worlds bisect wrote at the split diffed | the report names tick 537, the store, the row or the entity, the field and both values, and a diff of bisect's own snapshots gives that same page | 1 passed, 0 failed; rerun here: bisect exits 1 at tick 537, store `engine:desync-ledger`, row 2, field 0, 1,614 against 1,615, inside interval 501-599, with 2 re-simulations each stopping at tick 538, and `econ diff` of the two snapshots it wrote gives that one difference and nothing else | `evidence/t4/tests-Cli.txt`, `evidence/t4/cli/bisect-desync.json`, `evidence/t4/cli/diff-split.json` |
| DB4 | No divergence | `Persistence.Tests/RunDivergenceTests`; `econ bisect` over two recordings of `desync-off` run here | two recordings of the same run, and two runs of different lengths whose shared checkpoints agree | exit 0 with no tick and no stores named, and neither run re-simulated at all | 16 passed, 0 failed; the CLI pair reports pass with 7 checkpoints compared, 0 re-simulations and a null tick | `evidence/t4/tests-Persistence.txt`, `evidence/t4/cli/bisect-no-divergence.json` |
| DB5 | Checkpoint edges and refusals | the same class as DB4 | parting inside an interval, before the first checkpoint, on a checkpoint tick and after the last one from the final hash; two runs that checkpointed at different intervals, began at different ticks or were recorded of different modules; a run that does not play its own recording back; another engine version; a system that throws while being re-simulated | each edge names the tick it parted at and not the one after it, each mismatch is refused naming both sides before any search, and a thrown system comes back as an engine error rather than a refusal | counted in DB4's 16 passed | `evidence/t4/tests-Persistence.txt` |
| DB6 | Full snapshot diff | `econ bench engine` scenario `engine:snapshot-diff`; `Cli.Tests/EngineSuiteRegistrationTests`, `EngineSuiteTests` (the scenario's registration and its leave to allocate) | two snapshots of `autosave-load`'s full-size world on disk, 36,524,528 bytes of state each, differing in a few cells; Release, 16 processors, three passes | the whole pair is diffed inside the budget, reporting every difference and nothing else | medians 282,483,700, 325,571,200 and 325,768,200 ns against the 267,225,800 ns baseline, maxima 319,453,900-402,014,500 ns, passing in all three passes, 5,652,496,880 bytes allocated of what the scenario may; the child recorded verification passes at median 220.8 ms and 183.8 ms over files of 7,459,683 and 7,459,774 bytes, 3 differences and a 298-byte page (`work/m2-diff-bisect/progress.md:296-305`). Both suite checks passed: the scenario is registered and is one of the three the suite lets allocate | `evidence/t1/bench-engine*.json`, `evidence/t4/tests-Cli.txt` |
| DB7 | 10,000-tick bisect counts for D = 1, 99, 100, 101, 5,037 and 9,999 | `Persistence.Tests/BisectCountTests` (a fast 300-tick case and a slow case for each of the six ticks) | two 10,000-tick runs that part ways at each of those ticks in turn | each run is re-simulated exactly once and plays no further than that tick, so the counts are the same number on every machine | 7 passed, 0 failed: every case reports 2 re-simulations with both runs stopping at the parted tick plus one | `evidence/t4/tests-Persistence.txt` |
| DB8 | Diff's exit codes, `--json`, listing and unreadable-snapshot refusal | `Cli.Tests/DiffRefusalTests`; RP10's `HelpCommandTests` | a snapshot that cannot be read, one holding a store this binary has no module for, an unknown option; `econ help` over the verb | 0 for no differences, 1 for differences listed, 2 for a usage error and 3 for a snapshot that could not be read, each with the file and where reading stopped, and the verb listed with those codes | 16 passed, 0 failed; the reruns here show both halves of it: exit 1 with the one difference (DB3) and exit 0 for two equal states (DB4) | `evidence/t4/tests-Cli.txt`, `evidence/t4/cli/diff-split.json` |
| DB9 | Bisect's report, its snapshots at the split and its `--json` | `Cli.Tests/BisectCommandTests` | the verb over two run folders, with `--limit`, `--from`, `--snapshots` and `--threads` | the report carries the tick, the stores, the interval it searched, the re-simulation counts and the page of differences, and `--snapshots` writes both worlds as they stood at that tick | 15 passed, 0 failed; the rerun here wrote `snapshot-first-tick537.esnap` and `snapshot-second-tick537.esnap`, which `econ diff` reads back to the same single difference the report held | `evidence/t4/tests-Cli.txt`, `evidence/t4/cli/bisect-desync.json` |
| DB11 | A mod can diff and bisect | `Cli.Tests/ModStoreDiffTests`, `ModRunBisectTests` | TestMod's stores diffed between two snapshots, and two recordings of its scenario bisected, through the public module API only | the mod's stores are named by their pack-qualified names in both reports | 2 passed, 0 failed | `evidence/t4/tests-Cli.txt` |

#### `m2-invariants-bundles`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| IB1 | Registration and order | `Sim.Tests/WorldInvariantTests`, `WorldBuilderInvariantErrorTests` | invariants registered by two modules, the same set registered in reverse order, a rule asked for past the last one | every invariant is listed with its ID and the module that registered it, the check order is the same whichever order they were registered in, and a bad registration fails the build by name | 12 passed, 0 failed | `evidence/t4/tests-Sim.txt` |
| IB3 | Intervals and what a failure reports | `Sim.Tests/WorldInvariantCheckTests` | an interval of 1 and of 7, an invariant reading what a system wrote this tick, two broken rules at once, the same break in three cultures, a rule that throws | checks run on exactly the ticks the interval names, two breaks are reported in check order, the message is the same in every culture, the tick is left unfinished, and a throwing rule is an engine error rather than a break | 16 passed, 0 failed | `evidence/t4/tests-Sim.txt` |
| IB4 | Read-only checks | `Sim.Tests/WorldInvariantStoreAccessTests` | a check that reads a store it did not declare, one that writes, and one that names a store no module registered | each is refused naming the store and the invariant, and the world says so rather than carrying on | 5 passed, 0 failed | `evidence/t4/tests-Sim.txt` |
| IB5 | Overflow on sim and worker threads | `Sim.Tests/WorldOverflowTests` | an overflow on a tick that checks nothing, one inside an invariant, one on a chunk a system scheduled on a worker (1 and 8 threads), with checks on and with them off, in three cultures | the overflow is reported against the system that scheduled the work, with the operation named, the tick left unfinished, and the same words in every culture; with checks off it escapes as the engine error it is | 13 passed, 0 failed | `evidence/t4/tests-Sim.txt` |
| IB6 | Unchanged trails with checks on and off | `Sim.Tests/WorldInvariantStoreAccessTests` (`Advance_WithTheRulesCheckedAndWithThemOff_LeavesTheSameHashTrail`) | the same world advanced with the rules checked and with them off | the hash trail is identical, hash for hash: checking changes nothing a player or a peer would see | counted in IB4's 5 passed | `evidence/t4/tests-Sim.txt` |
| IB7 | Ten-invariant overhead | `econ bench engine` scenarios `engine:core-load-invariants` and `engine:core-load-invariants-off`, read against `engine:core-load-debug-run` and `engine:core-load`; `Cli.Tests/EngineSuiteTests` (`Scenarios_TheEnginesSuite_HoldTheRuleCheckingCoreLoadsAtATenthOverTheWorldTheyAreReadAgainst`, `Scenarios_TheRuleCheckingCoreLoads_BuildTheirWorldsToCheckWhatTheirNamesSay`, `Scenarios_ThatRunAWorld_BuildItToCheckNeitherStoreAccessNorItsRules`) | the full-size `core-load` world with ten invariants checked every tick over 100,000 live entities, and the same world with the checks off; Release, 16 processors, three passes | ten invariants checked every tick add at most a tenth to the tick they are read against, and with the checks off add nothing | **over budget, and recorded as a failure**: `engine:core-load-invariants` medians 2,505,700, 2,416,500 and 2,509,100 ns against its 2,090,300 ns baseline, adding 502,300 ns over `engine:core-load-debug-run`'s 2,003,400 ns where it may add 200,340; `engine:core-load-invariants-off` passes at 1,968,200-2,001,600 ns and 0 bytes. The child recorded 2,152,400 ns, adding 153,300 ns (7.7 %) of a 199,910 ns allowance (`work/m2-invariants-bundles/progress.md:868`). T1 recorded it as one of the two scenarios over budget on this build and gave it task T11; nothing was loosened here. All three shape checks passed | `evidence/t1/bench-engine*.json`, `evidence/t4/tests-Cli.txt` lines 1473, 1508 and 1512, this file's T1 entry |
| IB8 | Report and sweep exit codes | `Cli.Tests/RunInvariantTests`; `econ run --json` rerun here | a run whose rule breaks, one whose rule overflows with checks on and with them off, one whose rule throws, an interval of 7, a bundle log-line count that is too large, a negative rule setting, `--json` paging | exit 1 names the rule and the tick, exit 3 covers an engine error, exit 2 covers each refusal, and the report lists every rule with the number of checks it ran | 20 passed, 0 failed; the full-size run here reports interval 1, 200 checks, 0 broken rules and exit 0 | `evidence/t4/tests-Cli.txt`, `evidence/t4/cli/autosave-watch-run.json` |
| IB9 | Bounded failure bundles | `Persistence.Tests/FailureBundleTests`, `FailureBundleRefusalTests`, `FailureBundleFuzzTests` (fast 300 cases, slow 100,000); `Cli.Tests/RunBundleTests` | a broken rule, a failed claim, an engine error, a first-tick failure, an oversized message, 100,000 generated bundle files | every failure kind is bundled with its world and its reason inside the bundle's limits, and every malformed bundle is refused by name without crashing | 33 passed, 0 failed, the 100,000-case slow variant ran here in Release | `evidence/t4/tests-Persistence.txt`, `evidence/t4/tests-Cli.txt` |
| IB10 | Exactly one reconstruction | `Cli.Tests/RunBundleTests` (`Run_OfAScenarioThatHeld_WritesNoBundle_AndReSimulatesNothing`, `Run_OfAModuleThatDriftsOnItsSecondBuild_SaysSoInTheBundle_AndKeepsTheRunsOwnExitCode`) | a run that held, a run that failed, and a module that builds a different world the second time | a run that held writes no bundle and re-simulates nothing; a failed run reconstructs its world exactly once, and a module that drifts on that one rebuild says so in the bundle and leaves the run's own exit code | counted in IB9's 33 passed | `evidence/t4/tests-Cli.txt` |
| IB11 | One-command reproduction of every failure kind | `Cli.Tests/ReplayBundleTests`, `ReplayBundleRefusalTests` | a bundle of each failure kind (broken rule, failed claim, engine error, first-tick failure, entity-capacity fault) replayed by `econ replay <bundle>`; a bundle cut short, one of another engine version, one naming a module the catalog lacks, two with a forged field | one command brings each failure back the same way, and a bundle that cannot be trusted is refused as a usage error instead | 17 passed, 0 failed | `evidence/t4/tests-Cli.txt` |
| IB12 | A passing check costs nothing | `Sim.Tests/WorldAllocationTests` (ten invariants, checked every tick) | a world of ten invariants advanced after warm-up with every rule checked | the tick thread allocates nothing while the checks pass | 22 passed, 0 failed; IB7's measured passes confirm it at full size, 0 bytes over 10,000 measured ticks with the checks on, as the child recorded (`work/m2-invariants-bundles/progress.md:578`) | `evidence/t4/tests-Sim.txt`, `evidence/t1/bench-engine*.json` |
| IB14 | One switch and the debug-run default | `Sim.Tests/WorldInvariantDefaultTests` | a world built with no interval asked for, one with the store-access check off, and one with an interval of zero | the default checks every tick, the switch off never checks, and an interval of zero never checks: one setting governs it all | 5 passed, 0 failed | `evidence/t4/tests-Sim.txt` |
| IB15 | A mod's invariant and its failure through the CLI | IB8's `RunInvariantTests`, IB10's `RunBundleTests` and IB11's `ReplayBundleTests`, each over TestMod's `WorkshopModule` rule (`testmods/TestMod/WorkshopModule.cs:76`) | the mod's capacity rule registered through the public module API, broken through `econ run`, bundled, and replayed from that bundle | a mod's own rule is checked, reported, bundled and reproduced by the same commands the engine's own rules use | counted in IB8, IB10 and IB11 | `evidence/t4/tests-Cli.txt` |

#### `m2-queries-watches`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| QW1 | Query grammar and refusals | `Sim.Tests/WorldStateJsonTests`; `Core.Tests/StateQueryTests`; `docs/formats/state-query.md` | every shape the grammar takes (store, row, field, entity, component, series) and every refusal kind: an unknown store, a row or field past the end, a malformed path, an entity that is not alive | each shape answers in the documented JSON, and each refusal names what it could not find rather than guessing | 87 passed, 0 failed | `evidence/t4/tests-Sim.txt`, `evidence/t4/tests-Core.txt` |
| QW2 | Complete stable paging | `Sim.Tests/TableStorePageReadTests`; `Core.Tests/StatePageTests` | every page of a store read from the first upward, with `--limit` and `--from` | each row is given once and in the same order, and a page says its total and where the next one starts | 17 passed, 0 failed | `evidence/t4/tests-Sim.txt`, `evidence/t4/tests-Core.txt` |
| QW3 | A default page and total from 1,000,000 rows | `Sim.Tests/WorldStateJsonTests` (`Write_AStoreOfAMillionRows_GivesOneDefaultPageAndTheTotalInsideTheBudget`, the same class as QW1) | a 1,000,000-row by 4-column store, the default page of 20 after one warm-up call | the default page and the total come back inside the query budget, without reading the whole store | passed, 0 failed, the whole case in 33 ms here; the child measured the page itself at 0.025 ms against a 100 ms budget on the owner's PC (`work/m2-queries-watches/progress.md:187-189`) | `evidence/t4/tests-Sim.txt` line 871 |
| QW4 | Exact values across cultures | `Sim.Tests/DecimalStateQueryTests` and QW1's culture cases; `Cli.Tests/DecimalQueryTests` | decimal and fixed-point state queried under several cultures | the same bytes come back whatever the culture, with no value rounded or reformatted | 16 passed, 0 failed | `evidence/t4/tests-Sim.txt`, `evidence/t4/tests-Cli.txt` |
| QW5 | Equal live and snapshot JSON | `Persistence.Tests/SavedWorldStateJsonTests`, `SavedWorldPageQueryTests` | the same query put to a running world and to a snapshot of it on disk | the answer is the same JSON, word for word, from either | 35 passed, 0 failed | `evidence/t4/tests-Persistence.txt` |
| QW6 | Snapshot retention and inspection | `Cli.Tests/InspectSummaryTests`, `InspectQueryTests`, `InspectRefusalTests`, `RunSnapshotTests`; `Persistence.Tests/SnapshotRangeTests`; `econ run --snapshot` and `econ inspect` rerun here | a run asked to keep the world it ends with, then its summary, a field query and each refusal kind over the kept file | the run keeps `world.snapshot`, the summary lists every store with its bytes and hash, and a query answers word for word as a running world does | 41 passed, 0 failed; the full-size rerun here passes at 200 ticks, 13 systems, 4 of 4 claims, 200 invariant checks and 0 broken rules, and `econ inspect` answers `engine:autosave-grid/1/0` with the long 7 the scenario asserts | `evidence/t4/tests-Cli.txt`, `evidence/t4/tests-Persistence.txt`, `evidence/t4/cli/autosave-watch-run.json`, `evidence/t4/cli/inspect-query.json` |
| QW7 | Decoded image pixels | `Cli.Tests/InspectImageTests`, `RunSnapshotImageTests`; `Sim.Tests/GridStoreImageTests`; `econ inspect --image` rerun here | a grid store written as a picture and read back pixel by pixel, and a column that is no grid of numbers | the picture's width, height and every pixel follow the store's values through the named mapping, and a store it cannot draw is refused | 37 passed, 0 failed; the picture written here of `engine:autosave-grid` column 0 is a 1,000 by 1,000 8-bit colour PNG of 9,614 bytes over values 0 to 6,999,993 in the `viridis-9` mapping | `evidence/t4/tests-Cli.txt`, `evidence/t4/tests-Sim.txt`, `evidence/t4/cli/inspect-image.json` |
| QW8 | Watch attribution and removal | `Sim.Tests/WatchTests`, `WatchedEntityTests`, `WatchAllocationTests`; `Cli.Tests/RunWatchTests` | a watch set on a field and on an entity, a watch removed, a watch asked for while the world's checks are off, a watched world advanced after warm-up | every change is logged against the system that made it, a removed watch logs nothing more, a watch with the checks off is refused saying why, and a watched tick allocates nothing | 28 passed, 0 failed; the run here reports its watch set, with 0 changes because nothing writes that cell | `evidence/t4/tests-Sim.txt`, `evidence/t4/tests-Cli.txt`, `evidence/t4/cli/autosave-watch-run.json` |
| QW9 | Query and watch budgets | `econ bench engine` scenarios `engine:live-query`, `engine:snapshot-query`, `engine:watch-load` and `engine:watch-load-no-watch`; `Cli.Tests/SnapshotQueryCostTests`, `EngineSuiteWatchLoadTests` | a live query of the full-size world; the default page of its largest store from a snapshot on disk; the full-size world ticked with a watch set and with none; Release, 16 processors, three passes | a query answers inside its budget, and one watch costs a tick a fraction of it with nothing allocated | `live-query` 3,200, 6,400 and 3,200 ns against a 4,300 ns baseline (543,784 of 620,544 bytes allowed); `snapshot-query` 4,429,500 ns against 3,828,800 (7,301,616 bytes); `watch-load` 2,017,800, 2,010,300 and 2,008,700 ns against 1,903,600 with 256 watched changes and 1,301 logged, `watch-load-no-watch` 1,999,400-2,007,100 ns against 1,892,600, both at 0 bytes a tick; all four passed. The child recorded a live query at 3.8-4.3 µs and 5,376 bytes, a snapshot query it first parked at 94.8-125.4 ms and then brought to 3.8 ms against the same 100 ms budget, and a watch costing 1,700 ns a tick (`work/m2-queries-watches/progress.md:484-501`). 4 shipped checks passed | `evidence/t1/bench-engine*.json`, `evidence/t4/tests-Cli.txt` line 1015 |
| QW10 | Scenario assertions, documented and listed | `Cli.Tests/ScenarioAssertionTests`, `CommittedScenarioTests`; `docs/formats/scenario-file.md`; RP10's `HelpCommandTests` | every claim form a scenario file may make, over every scenario the repo ships | each claim reads the value through the same query path and is listed in the report, and the form is documented and shown by the verb's help | 32 passed, 0 failed | `evidence/t4/tests-Cli.txt` |
| QW11 | Metric series | `Core.Tests/MetricJsonTests` | a metric series queried as state | the series answers in the documented JSON with its values in order | 9 passed, 0 failed | `evidence/t4/tests-Core.txt` |
| QW13 | A mod can query, image and watch | `Cli.Tests/TestModQueryAndWatchTests` | TestMod's stores queried, drawn and watched through the public module API only | the mod's state is reachable by its pack-qualified names through all three | 10 passed, 0 failed | `evidence/t4/tests-Cli.txt` |

#### `m2-control-api`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| CA1 | Authenticated startup | `Cli.Tests/ServeCommandTests` (serve, state hash, stop), `ConnectionFileTests`, `ControlClientConnectionTests`; by hand `econ serve scenarios/core-load.json` | a served sample scenario writing a per-run connection file; a client reading it back | the host starts and writes the run id, the endpoint and a fresh token to a per-run file, serves until stopped, and withdraws the file on stop | 25 passed, 0 failed; by hand the file held `pipe://economicon-20261217-065002-eb4af5` with a 43-character token, the host answered until `host:stop` gave `{"tick":102}` at exit 0, and the file was gone afterwards | `evidence/t5/tests-Cli.txt`, `evidence/t5/cli/sequence-1.txt`, `evidence/t5/cli/host-stop.json` |
| CA2 | Step | `Cli.Tests/ServeCommandTests` (the step requests), `DrivingAServedWorldTests` | one `world:step` against a world sitting at tick 0 | the tick advances by exactly one and the answer carries the new tick | 2 passed, 0 failed; by hand `world:tick` gave 0, `world:step` gave `{"tick":1}` | `evidence/t5/tests-Cli.txt`, `evidence/t5/cli/sequence-1.txt` |
| CA3 | Run to tick 100 | `Cli.Tests/ServeCommandTests` (the run-to requests), `CallCommandTests` (`Call_OfRunTo...`) | `world:run-to --tick 100` from tick 1, then asked for the tick and the state hash | the world lands on exactly tick 100 and reports a hash of that tick | 5 passed, 0 failed; by hand `{"tick":100}`, then `world:tick` 100 and `world:state-hash` `434579d5074d4bb6` | `evidence/t5/tests-Cli.txt`, `evidence/t5/cli/sequence-1.txt` |
| CA4 | Paged table and entity queries | `Cli.Tests/ServedQueryTests` (the query requests) | `world:query` of a 65,536-row table store: the default page, then `--from 20 --limit 3`; an entity component by `pack:name/slot#reuse` | each answer carries the tick, the columns, the total, where the page starts and where the next one does; an entity answers as one row | 7 passed, 0 failed; by hand the default page reported `total 65536, from 0`, `--from 20 --limit 3` reported `from 20` with 3 rows and `next 23`, and `engine:decimal-rate/0#1` answered `{"shape":"row","columns":["float"],"entity":"0#1","values":[0.21617684]}` | `evidence/t5/tests-Cli.txt`, `evidence/t5/cli/query-default-page.txt`, `evidence/t5/cli/decimal-sequence.txt` |
| CA5 | Grid PNG | `Cli.Tests/ServeCommandTests` and `ServedQueryTests` (the field-image requests) | `world:field-image --store <grid store> --column 0` against a served world | a PNG of the grid store is written and its path is reported; a store with no grid shape is refused with what to do | 7 passed, 0 failed; by hand the 32x32 `engine:decimal-field` store drew a 1,097-byte PNG at tick 50 (a smooth radial height field, looked at), and `engine:core-load-field` was refused: "has no grid shape, so its 65536 rows are no grid" | `evidence/t5/tests-Cli.txt`, `evidence/t5/cli/field-image-call.json`, `evidence/t5/cli/decimal-field-tick50.png`, `evidence/t5/cli/sequence-2.txt` |
| CA6 | Attributed watch change | `Cli.Tests/ServedQueryTests` (the watch and watched requests) | `world:watch` on one entity field, then a step, then `world:watched` | the next change is logged with the tick, the system and the module that made it, and the value before and after | 4 passed, 0 failed; by hand the log read tick 101, system `engine:core-load-fold`, module `engine:core-load`, `was 1.5982748952`, `now 1.6070892976`; watching a whole store was refused with how to name a field | `evidence/t5/tests-Cli.txt`, `evidence/t5/cli/sequence-2.txt` |
| CA7 | Next-tick tunable and command application | `Cli.Tests/ServedOrdersTests` (the tunable and command requests) | `world:set-tunable` and `world:submit-command` against a running world | both are taken now and take effect on the next tick, not inside the tick in flight | 8 passed, 0 failed | `evidence/t5/tests-Cli.txt` |
| CA8 | Snapshot and equal inspection JSON | `Cli.Tests/ServeCommandTests` and `ServedQueryTests` (the snapshot requests) | `world:snapshot` at tick 100, then the same query run live and run with `econ inspect` over the snapshot | the snapshot is written and `econ inspect` answers the same JSON as the live query at that tick | 3 passed, 0 failed; by hand the snapshot was 1,281,172 bytes over 6 stores and `inspect`'s state object for `engine:core-load-total` was byte-identical to the live query's | `evidence/t5/tests-Cli.txt`, `evidence/t5/cli/snapshot-call.json`, `evidence/t5/cli/query-live-total.json`, `evidence/t5/cli/query-snapshot-total.json`, `evidence/t5/cli/inspect-summary.json` |
| CA9 | Token refusal | `Cli.Tests/CallCommandTests` (the token and connection-file refusals), `Session.Tests/ControlConnectionTests` | requests carrying no token, a malformed token and a well-formed token from another run | every one is refused, nothing is served, and the message says what was wrong | 17 passed, 0 failed; by hand a mangled token was refused on its format ("expected 43 base64url characters") and a well-formed wrong token gave error `-32001` "the request carried no token, or not this run's token." at CLI exit 3 | `evidence/t5/tests-Cli.txt`, `evidence/t5/tests-Session.txt`, `evidence/t5/cli/refusal-wrong-token.txt` |
| CA10 | Listener restrictions | `Net.Tests/ControlListenerTests`, `LoopbackTransportTests` | a listener asked for loopback, for a named pipe, and for anything else | it listens on loopback or on a named pipe limited to the current user, and refuses any other endpoint | 22 passed, 0 failed; by hand the served run's endpoint was `pipe://economicon-20261217-065002-eb4af5` | `evidence/t5/tests-Net.txt`, `evidence/t5/cli/sequence-1.txt` |
| CA11 | Bounded and fuzzed requests | `Session.Tests/ControlRequestReaderTests`, `ControlRequestFuzzTests`; `Net.Tests/LoopbackTransportRefusalTests` | truncated, oversized, mis-typed and randomly mutated request bytes against the reader's bounds | every one is refused inside its bound with a JSON-RPC error, and the host keeps serving | 48 passed, 0 failed | `evidence/t5/tests-Session.txt`, `evidence/t5/tests-Net.txt` |
| CA12 | Serve overhead | `econ bench engine` scenario `engine:core-load-served` read against `engine:core-load`; `Cli.Tests/ServedAllocationTests` | the full-size `core-load` world served with nobody connected, 1,301 ticks at 8 workers; Release, 16 processors, three passes | serving costs the tick a small fraction of its budget and allocates nothing | medians 1,933,000, 1,960,600 and 1,960,300 ns against `core-load`'s 1,923,300-1,946,000, so an added cost of 9,700, 25,400 and 14,300 ns of the 126,330 allowed - about 0.7 % of a tick; 0 bytes, 0 hitches, 1 shipped allocation check passed. The child recorded 1,280,300/1,554,600/1,714,100 ns with an added 17,000 ns and 0 bytes (`work/m2-control-api/progress.md:571-578`). Its stored baseline (1,398,500 ns, recorded on a quieter machine) now reads +38 to +40 %, which `econ bench` reports but never fails on; see follow-up 35 | `evidence/t1/bench-engine*.json`, `evidence/t5/tests-Cli.txt` |
| CA13 | Starts paused | `Cli.Tests/ServeCommandTests` (`Serve_WithNoRequestSent_...`, `..TheSameSequenceOfRequests_..`) | a host served and left alone, and the same request sequence sent twice | the world sits at tick 0 until a request moves it, and the same sequence leaves the same state | 2 passed, 0 failed; by hand `world:tick` answered 0 before any step | `evidence/t5/tests-Cli.txt`, `evidence/t5/cli/sequence-1.txt` |
| CA14 | Several clients at once | `Cli.Tests/ServeCommandTests` (`TwoClientsAtOnce_...`, `StateHash_AfterInterleaved...`); `Net.Tests/ControlListenerTests` (`AcceptAsync_...`) | two clients connected to one host interleaving their requests | every request is answered, the world advances once per step whoever sent it, and the state hash is the same as the same requests sent in order | 6 passed, 0 failed | `evidence/t5/tests-Cli.txt`, `evidence/t5/tests-Net.txt` |
| CA15 | Replays stay true | `Cli.Tests/ServedOrdersTests` (`TheOrdersAClientSends_...`) | a served run whose client sets tunables and submits commands, then replayed | the orders a client sends are recorded like any other, so the replay reaches the same state | 1 passed, 0 failed | `evidence/t5/tests-Cli.txt` |
| CA16 | A mod is reachable through the API | `Cli.Tests/TestModQueryAndWatchTests`, `TestModSnapshotTests` | TestMod's own stores queried, drawn, watched and snapshotted through the served API | a mod's state is reachable by its pack-qualified names through every method, with no engine-side knowledge of it | 20 passed, 0 failed | `evidence/t5/tests-Cli.txt` |
| CA17 | Step round trip | `Cli.Tests/ServedRoundTripTests` | 1,000 `world:step` requests after 100 uncounted, Release | a request and its answer, less the tick itself, stay well inside the 5 ms the goal allows | 1 passed, 0 failed. The child measured median 162,815 ns, p99 217,087 ns, max 667,300 ns with a host tick of 803 ns, so 162,012 ns of control path - 31 times under the 5 ms budget (`work/m2-control-api/progress.md:567`). Measured again per platform by the `check` job's "Report the control API's step round trip" step on this branch: 124,192 ns of control path on ubuntu, 142,928 ns on macos, 531,872 ns on windows, each at least 9 times under the budget | `evidence/t5/tests-Cli.txt`, `evidence/t9/ci-three-platforms.txt`, `work/m2-control-api/progress.md:552-580` |
| CA18 | Visible from the CLI | `Cli.Tests/HelpCommandTests` (`Help_WithJson_GivesTheServeAndCallVerbs`), `CallCommandTests` (no method, an unserved method, the method listing) | `econ help --json`, `econ call` with no method and with one nothing serves | both verbs are listed, and a call that names no known method lists every method the host does answer | 16 passed, 0 failed; by hand `world:stop` (not a method) was refused with the full list of 11 methods and their parameters | `evidence/t5/tests-Cli.txt`, `evidence/t5/cli/methods.json`, `evidence/t5/cli/sequence-3.txt` |

#### `m2-tier-a-stores`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| TA1 | Floating-point table and component layouts | `Sim.Tests/TableStoreColumnTypeTests`, `ComponentFieldTests`, `ComponentRegistrationTests` | table columns and component fields declared as `double`, `float` and the whole-number types, in every order | a tier A assembly may declare decimal columns and fields, a tier L one may not, and the layout is the declared one | 49 passed, 0 failed | `evidence/t5/tests-Sim.txt` |
| TA2 | Unchanged existing integer-store bytes | `Sim.Tests/TableStoreByteFormTests`, `TableStoreHashSkipTests` | the whole-number stores the engine already had, before and after decimal columns existed | their bytes and their hashes are exactly what they were | 27 passed, 0 failed; `engine:hash-load`'s fingerprint is still `0xDB34E59C3CEE6BE5`, the number the child recorded. Checked per platform and against the native build at the branch head `527abc95`: the three `check` gates and `native-aot` green, and `compare-trails` found all 4 trails the same bytes | `evidence/t5/tests-Sim.txt`, `evidence/t14/ci-nine-jobs.txt`, `evidence/t9/ci-three-platforms.txt`, `evidence/t1/bench-engine*.json` |
| TA3 | Exact IEEE bit preservation including special values | `Sim.Tests/TableStoreDecimalBitsTests`, `ComponentDecimalBitsTests` | every IEEE 754 shape written and read back: zero and negative zero, both infinities, quiet and signalling NaN payloads, subnormals, the largest and smallest finite values | the bits come back exactly as written, with no normalising of NaN payloads or of negative zero | 10 passed, 0 failed | `evidence/t5/tests-Sim.txt` |
| TA4 | Snapshot, save and migration round trips | `Persistence.Tests/DecimalSnapshotTests`, `DecimalSaveTests`; `Sim.Tests/StoreMigrationTests` | a world of decimal tables and components snapshotted, saved, loaded and migrated across store versions | every round trip returns the same bits and the same hashes, and a migration carries decimal columns like any other | 15 passed, 0 failed | `evidence/t5/tests-Persistence.txt`, `evidence/t5/tests-Sim.txt` |
| TA5 | Store-based multi-peer refusal | `Session.Tests/SessionStartCheckTests`; by hand `econ run scenarios/single-machine/decimal-load.json --peers 2 --json` | a world holding a tier A store or system asked to start as several peers | the session refuses to start and names the store or system and why a lockstep game cannot run that world | 7 passed, 0 failed; by hand exit 3 with "Peer 0 runs system 'engine:decimal-step' from a tier A assembly, whose results hold on one machine alone, so the peers of a lockstep game cannot run that world (design section 5)." | `evidence/t5/tests-Session.txt`, `evidence/t5/cli/tier-a-sequence.txt` |
| TA6 | Repeated and 1/8-thread same-machine replay equality | `Cli.Tests/DecimalLoadTests`; `Persistence.Tests/AuthorityModDecimalTests`; by hand `econ run scenarios/single-machine/decimal-load.json --threads 1/--threads 8 --snapshot` compared with `econ inspect` | the decimal scenario run twice over, and run at 1 and at 8 worker threads on this machine | the same binary on the same machine reaches the same state every run and at every thread count | 14 passed, 0 failed; by hand both thread counts reached tick 8 with identical store hashes - `engine:decimal-field` `0x2C5BB805D44DDD76`, `engine:decimal-rate` `0xA78F051A2A287C3B`, `engine:entity-ids` `0x8977F2EFED501404` | `evidence/t5/tests-Cli.txt`, `evidence/t5/tests-Persistence.txt`, `evidence/t5/cli/run-threads-1.json`, `evidence/t5/cli/run-threads-8.json`, `evidence/t5/cli/inspect-threads-1.json`, `evidence/t5/cli/inspect-threads-8.json` |
| TA7 | Exact inspection and images | `Cli.Tests/DecimalFieldImageTests`, `DecimalFieldImageGoldenTests`, `DecimalQueryTests`; `Sim.Tests/DecimalPublicationTests`, `DecimalStateQueryTests` | decimal stores queried as JSON and drawn as pictures | the JSON carries the exact value, not a rounded one, and the picture is the recorded one | 29 passed, 0 failed; by hand `engine:decimal-field` answered 17-digit doubles (`0.5422323246155403`) and drew the 32x32 PNG at tick 50 | `evidence/t5/tests-Cli.txt`, `evidence/t5/tests-Sim.txt`, `evidence/t5/cli/decimal-sequence.txt`, `evidence/t5/cli/decimal-field-tick50.png` |
| TA8 | Zero allocation | `Sim.Tests/DecimalColumnAllocationTests` | decimal columns read, written and hashed tick after tick after warm-up | nothing is allocated per tick | 3 passed, 0 failed; TA9's measured bench passes confirm it at a million rows with 0 bytes | `evidence/t5/tests-Sim.txt`, `evidence/t1/bench-engine*.json` |
| TA9 | Million-row hashing cost | `econ bench engine` scenario `engine:hash-load` (the per-byte budget the child chose, assumption A6 of `m2-tier-a-stores`); `Sim.Tests/DecimalColumnHashPathTests`; `Cli.Tests/HashLoadTests` | 4 columns x 1,000,000 rows = 32,000,024 bytes hashed; Release, 16 processors, three passes | hashing a million decimal rows costs no more per byte than hashing whole-number rows, inside the 5 % `econ bench` judges by | 21 passed, 0 failed; `engine:hash-load` medians 1,533,700, 1,627,000 and 1,756,200 ns, p99 1,798,900 and up, 0 bytes, fingerprint `0xDB34E59C3CEE6BE5` in all three passes. The child measured 613,000 ns for 4 decimal columns against 628,100 for 4 whole-number columns - decimal 2.4 % *faster* - and `engine:hash-load` at 1,521,800 ns (`work/m2-tier-a-stores/progress.md:973-1000`); this build's 1,533,700 ns is 0.8 % over that | `evidence/t1/bench-engine*.json`, `evidence/t5/tests-Sim.txt`, `evidence/t5/tests-Cli.txt` |
| TA10 | Its tier A test mod | `Persistence.Tests/AuthorityModDecimalTests` | a tier A mod declaring its own decimal store, run, snapshotted and replayed through the public module API only | a mod reaches decimal stores by the same path the engine does | 8 passed, 0 failed; by hand `scenarios/single-machine/decimal-load.json` served, queried, drawn and stopped | `evidence/t5/tests-Persistence.txt`, `evidence/t5/cli/decimal-sequence.txt` |
| TA11 | The world knows it is single-machine | `Sim.Tests/WorldDecimalStoreTests` | a world of decimal tables and components, and a world of whole numbers only | the world lists its decimal stores in ordinal id order through the public API, and lists none when it has none | 2 passed, 0 failed; by hand `econ run --json` reported the tier A refusal using that list | `evidence/t5/tests-Sim.txt`, `evidence/t5/cli/tier-a-sequence.txt` |
| TA12 | The analyzers stay as they are | `Analyzers.Tests/SimTierOfAssemblyTests`; `Quality.Tests/SimTierReferenceTests`, `FloatingPointUseTests`, `TierLEngineKeepsTheFloatingPointRuleTests` | every simulation assembly's tier stamp, its references, and tier L's floating-point rule | tier A is a stamp an assembly opts into; tier L still refuses floating point everywhere; no tier L assembly references a tier A one | 18 passed, 0 failed | `evidence/t5/tests-Analyzers.txt`, `evidence/t5/tests-Quality.txt` |

#### `m2-decimal-math`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| DM1 | Every specified function's allocation and source restrictions | `FloatMath.Tests/AllocationTests`, `LibrarySourceTests`, `ReferenceSourceTests` | every function the goal names, called over and over after warm-up; the library's own sources | no function allocates, and the library's source stays inside what the goal allows it to use | 31 passed, 0 failed | `evidence/t5/tests-FloatMath.txt` |
| DM2 | Million-input fingerprints per function in Debug and Release and in NativeAOT across platforms | `FloatMath.Tests/FingerprintTests`, `SingleFingerprintTests` | 1,000,000 inputs a function, fingerprinted in Debug and in Release | every function reaches its recorded fingerprint in both builds | 48 passed, 0 failed in Release here, and the fast gate runs the same checks in Debug at every push. The same checks ran per platform and in the native build on this branch, where the three `check` gates and `native-aot` are green | `evidence/t5/tests-FloatMath.txt`, `evidence/t9/ci-three-platforms.txt`, `evidence/t5/build-release.txt` |
| DM3 | 100,000-input accuracy tests within 1 ULP | `FloatMath.Tests/AccuracyTests`, `SingleAccuracyTests`, `ErrorInUlpsTests`, `RealTests`, `AccuracyReferenceGrowthTests`, `AccuracyReferenceInverseTests`, `AccuracyReferenceRangeTests`, `AccuracyReferenceTurningTests` | 100,000 inputs a function against a higher-precision reference, every function, slow tier included | no result is more than 1 unit in the last place from the correctly rounded one | 192 passed, 0 failed. The child recorded worst cases of 0.7401 last places for `Sin`, 0.7418 for `Cos` and 0.8572 for `Tan` over doubles (`work/m2-decimal-math/progress.md:798-815`) and 0.4992-0.5 for the single-precision set (`:1130-1148`); its reviewer's independent oracle over 7,978 hard cases reached 0.690 at worst. Each is the same shipped check that passed here | `evidence/t5/tests-FloatMath.txt` |
| DM4 | Special values and fixed NaNs | `FloatMath.Tests/SpecialValueTests`, `SingleSpecialValueTests` | zero and negative zero, both infinities, NaN inputs and the boundary arguments of every function | each returns what IEEE 754 says, and every NaN it produces is the one fixed quiet NaN, bit for bit | 177 passed, 0 failed | `evidence/t5/tests-FloatMath.txt` |
| DM5 | Unfused arithmetic | `Cli.Tests/UnfusedArithmeticTests`, `ArithmeticNaNTests` | arithmetic the JIT could fuse into a single multiply-add, and arithmetic producing NaN, run through the shipped binary | nothing is fused, so the same expression gives the same bits on every machine, and NaN comes out fixed | 11 passed, 0 failed | `evidence/t5/tests-Cli.txt` |
| DM6 | Analyzer coverage | `Quality.Tests/SimBannedMathCallTests`, `SimBannedCallTests`, `FloatingPointInTierLBuildTests`; `Analyzers.Tests/FloatingPointInTierLAnalyzerTests`, `SimBannedSymbolsTests` | calls to `System.Math`, `MathF` and the banned symbols from tier L and tier A assemblies | the analyzer reports every banned call as a build error, and the banned list covers every function the goal names | 85 passed, 0 failed | `evidence/t5/tests-Quality.txt`, `evidence/t5/tests-Analyzers.txt` |
| DM7 | Both full-size benchmarks | `econ bench engine` scenarios `engine:decimal-math-double` and `engine:decimal-math-float`; `Cli.Tests/FMathDoubleLoadTests`, `FMathFloatLoadTests`, `FMathAgainstTheSystemTests` | 110,000 double calls and 70,000 single calls a tick on one thread; Release, 16 processors, three passes | double at most 6.9 ms, single at most 4.4 ms, exactly 0 bytes, with the result reported | 29 passed, 0 failed; `decimal-math-double` medians 4,877,700, 4,922,700 and 4,939,500 ns (produced `0x579ECB904CF6515C` every pass), `decimal-math-float` 2,972,500, 2,972,400 and 3,002,500 ns (produced `0x0013776F01F7D30E`), 0 bytes and 0 hitches throughout, both inside budget and passing. The child's baselines are 4,827,200 and 2,951,200 ns from the median of five processes (`work/m2-decimal-math/progress.md:1478-1499`), so this build is 1.0 % and 0.7 % over them | `evidence/t1/bench-engine*.json`, `evidence/t5/tests-Cli.txt` |
| DM8 | Tier A mod replay | `Persistence.Tests/AuthorityModDecimalTests` | a tier A mod calling the decimal library, run and replayed through the public module API | a mod reaches every function and its replay reaches the same state | 8 passed, 0 failed | `evidence/t5/tests-Persistence.txt` |
| DM9 | Argument reduction and the table it reads | `FloatMath.Tests/ReductionTests` (over the shared `KnownValues` table) | the two-over-pi table, the largest argument a double holds, and the recorded corner values | the table is derived from pi itself and is wide enough for every argument, and the corners hold to the bits recorded | 11 passed, 0 failed | `evidence/t5/tests-FloatMath.txt` |
| DM10 | Gates | `Quality.Tests/PublicApiGateTests` (slow), `GateSolutionTests`, `CiWorkflowTests` | the declared public API against the built one, the gate's own solution, and the CI workflow | a public API change with the declared file untouched turns the gate red naming the symbol; the gate covers every project; CI runs the full gate | **11 passed, 1 failed.** `GateSolutionTests` and `CiWorkflowTests` passed (9), and 2 of `PublicApiGateTests`' 3 cases passed. The failed case (a constant added to `EngineInfo`) failed on something else: the nested gate it runs is red because `SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne` took 4.0-5.4 s of the 3 s a fast test may take, under the load of a 16-way Release suite. The class alone takes 173 ms and all 4 cases pass. That is the load-sensitive flake `m2-control-api` already recorded three times (`work/m2-control-api/progress.md:209`, `:1343`, `:1538`); the public-API mechanism itself is proven by the two cases that passed. Nothing was recategorised, suppressed or loosened; see follow-up 34 | `evidence/t5/tests-Quality.txt`, `evidence/t5/tests-Quality-retry.txt`, `evidence/t5/tests-Quality-retry2.txt`, `evidence/t5/tests-Quality-retry3.txt` |

#### `m2-faulted-world`

| # | Proof family | Proof (test, command or artifact) | Inputs | Expected | Actual | Evidence |
|---|--------------|-----------------------------------|--------|----------|--------|----------|
| FW1 | Fault sources and diagnostics | `Sim.Tests/WorldFaultSourceTests` | a world faulted by each source in turn: a command action that threw, spawning past the entity-id bound, publishing past the event capacity, an invariant that failed and one that threw, and a system that overflowed | each fault names the step, the system or invariant, and its module | 10 passed, 0 failed | `evidence/t5/tests-Sim.txt` |
| FW10 | What the fault says and the unfinished tick | `Sim.Tests/WorldFaultTests` | a world whose system threw, asked for its fault and advanced again | an unfaulted world has no fault; a faulted one names the tick, the system, its module and what it threw, still throws what the system threw, leaves the tick unfinished, and refuses to advance saying to restore | 5 passed, 0 failed | `evidence/t5/tests-Sim.txt` |
| FW2 | Refused mutations without further changes | `Sim.Tests/WorldFaultedSubmitTests`, `WorldFaultedEntityIdsTests`; `Persistence.Tests/FaultedWorldSaveTests`; `Session.Tests/FaultedWorldSessionTests` | every mutation offered to a faulted world: advancing, submitting commands, spawning and despawning, saving, and running it in a session | each is refused with the fault, and nothing in the world changes as a result | 16 passed, 0 failed | `evidence/t5/tests-Sim.txt`, `evidence/t5/tests-Persistence.txt`, `evidence/t5/tests-Session.txt` |
| FW3 | Allowed reads | `Sim.Tests/WorldFaultedReadsTests` | a faulted world queried, hashed and inspected | every read still answers, so the fault can be looked at | 7 passed, 0 failed | `evidence/t5/tests-Sim.txt` |
| FW4 | Restore clearing the fault | `Persistence.Tests/RestoredFaultTests`; `Sim.Tests/WorldFailedTickTests` | a world faulted, then restored from a snapshot taken before it failed | the restore clears the fault and the world runs on from the restored tick | 10 passed, 0 failed | `evidence/t5/tests-Persistence.txt`, `evidence/t5/tests-Sim.txt` |
| FW5 | Unchanged hash semantics | `Sim.Tests/WorldFaultDeterminismTests` | the same world faulted and restored, hashed at each step, against the same world that never faulted | a fault and a restore leave the hash semantics exactly as they were | 4 passed, 0 failed | `evidence/t5/tests-Sim.txt` |
| FW6 | 1/8-thread recovery equality | `Persistence.Tests/FaultedWorldDeterminismTests` | a fault and a restore driven at 1 worker thread and at 8 | the recovered world is the same state at either thread count | 4 passed, 0 failed | `evidence/t5/tests-Persistence.txt` |
| FW7 | Zero-allocation recovery | `Sim.Tests/WorldAllocationTests` (`Advance_OfATickThatThrows_...`, `Advance_OfAWorldFaultedOnceAndRestored...`) | a tick that throws, and a world faulted once and restored, advanced after warm-up | faulting and recovering allocate nothing | 3 passed, 0 failed | `evidence/t5/tests-Sim.txt` |
| FW8 | Healthy-world cost | `econ bench engine` scenario `engine:core-load` | the full-size healthy world, 100,000 entities over 1,301 ticks at 8 workers, with fault checking in place; Release, 16 processors, three passes | the fault machinery costs a healthy world nothing it can measure, at 0 bytes | medians 1,923,300, 1,935,200 and 1,946,000 ns - 5.4 to 6.5 % *under* its 2,056,900 ns baseline - with 0 hitches, 0 bytes and the same final hash `0x6CF0D71E08FB928E` in all three passes. The child recorded 1,684,400 and 2,260,400 ns over two passes of the same scenario against the same baseline, both passing, both at 0 bytes, with that identical hash (`work/m2-faulted-world/progress.md:452-470`). No baseline was re-recorded | `evidence/t1/bench-engine*.json` |
| FW9 | Host and TestMod failure behaviour | `Cli.Tests/RunFaultTests`, `ModFaultTests`, `ServedFailureTests` | a scenario whose module throws, a mod that throws, and a served world that faults mid-request | the run reports the fault and exits non-zero, the mod's fault names the mod, and a served client is told rather than left hanging | 13 passed, 0 failed. Not reachable by hand: these build their throwing module in process, and `econ run` has no way to make a shipped scenario throw | `evidence/t5/tests-Cli.txt` |


Rows at the end of T1: 154, every one of them `unrun`.

### The gate and the engine suite on the owner's PC

`pwsh -NoProfile -File scripts/check.ps1 -Full` on this branch at the tested commit, before any acceptance
work: **GREEN in 774.9 s** (build 42.0 s, all tests 730.7 s, guard scan 2.2 s), started 03:56:23Z and done
04:09:24Z; no "Notes for review" lines.
Evidence: `work/m2-tooling-acceptance/evidence/t1/full-gate-before.txt`.

`dotnet run --project src/Economicon.Cli -c Release -- bench engine --json` ran three times on an idle PC
(processor load 0 % before the first run, 6 % after the third; nothing of the owner's was playing).
**All three exited 1: 43 of 45 scenarios pass, the same two miss every time.** Every scenario the
*Performance* table names is in the report - `core-load`, `serialize-load`, `field-image`,
`core-load-run-report`, `core-load-served`, `sweep-load` and `sweep-load-solo`, `command-load`,
`core-load-in-session`, `peers-load`, `autosave-load`, `save-load`, `core-load-replay`, `snapshot-diff`,
`core-load-invariants` and `core-load-invariants-off`, `live-query` and `snapshot-query`, `watch-load` and
`watch-load-no-watch`, `hash-load`, `decimal-math-double` and `decimal-math-float` - and so are the
comparison scenarios each budget is measured against.
Evidence: `bench-engine.json`, `bench-engine-run2.json`, `bench-engine-run3.json`, `bench-engine.exit.txt`,
`bench-engine-start.txt`, `machine-load-before.txt`, all under `work/m2-tooling-acceptance/evidence/t1/`.

What the reports carry for the autosave budget (E6): `engine:autosave-load` passes at a median of 1.85 ms
and a p99 of 2.32 ms with a maximum of 4.82 ms, 0 hitches, **0 bytes allocated** on the sim thread and tick
workers, 13 saves written, 36,524,945 bytes of save progress reported, and **no collection of any
generation and 0 ns of collection pause**. `engine:save-load` loaded all 9 saves back to the recorded state
hash `0xF0CA63AB8486FB84`, with its stages reported (read 19.3 ms, decompress 836.0 ms, remap 4.4 ms,
restore 41.8 ms, check 9.9 ms).

#### The two scenarios over budget

| Scenario | Median (3 runs) | Baseline median | Budget it breaks |
|----------|-----------------|-----------------|------------------|
| `engine:publish-load` | 1,035,600 / 1,038,200 / 1,076,100 ns | 626,700 ns (+65 %) | may add 500,000 ns over `engine:publish-load-no-view`; adds 781,000 ns |
| `engine:core-load-invariants` | 2,505,700 / 2,416,500 / 2,509,100 ns | 2,090,300 ns (+20 %) | ten invariants may add 10 % of `engine:core-load-debug-run`'s median (200,340 ns); add 502,300 ns |

Neither is the PC: the scenarios each is measured against are on or under their own baselines in all three
runs (`publish-load-no-view` 254,600-284,500 ns against 255,900 ns; `core-load-debug-run` 2,003,400-2,021,700 ns
against 1,982,600 ns; `core-load` 1,923,300-1,946,000 ns against 2,056,900 ns), both scenarios allocate 0
bytes and report 0 hitches, and the misses repeat within 6 % of each other. The second one is a budget this
goal's *Performance* table names ("Ten invariants checked every tick: adds <= 10% to median tick"); the
first is inherited from presentation, where follow-up 24 already recorded publishing as at its limit.

Recorded, not loosened and not re-recorded (goal.md, *Owner decides*): **T11 is appended** to find what
slowed each path and fix it, because the epic's first *Done when* item needs `econ bench` to exit 0. If the
fix turns out not to be the small integration fix the goal's *Scope* allows, T11 parks it as a question with
the measurements above.

#### First baselines: none were missing

The planning survey expected `engine:id-keys` to be the one registered scenario with no baseline entry. It
is not a benchmark scenario at all: `src/Economicon.Cli/EngineTrail.cs:51` registers it as a **hash-trail
section** (`IdKeys.WriteTo`), and nothing in `EngineSuite.Scenarios()` carries that name. Measured instead:
all 45 scenarios of `bench engine` report a stored baseline for this machine, every `baseline` field in the
report is filled and no `recorded` field is, so **`benchmarks/baselines.jsonl` is unchanged and gains zero
lines** - there is no gap for T1's fourth criterion to fill. The file keeps its 54 entries: 53 recorded with
the 16 processors the agent job allows, and one `engine:diag-load` entry recorded at 32, from outside the
job. That stray entry is left exactly where it is; removing or re-recording a stored baseline is the
owner's (goal.md, *Owner decides*).

#### The nightly job judges the whole engine suite

`NightlyWorkflow_JudgesTheWholeEngineSuite` in `tests/Economicon.Quality.Tests/CiWorkflowTests.cs` reads
`.github/workflows/nightly.yml`, insists on exactly one `bench` invocation, that the word after `bench` is
`EngineSuite.Name`, and that the only options beside the suite are `--against` and `--json`. **No workflow
change was needed**: the shipped job already measures the suite whole, so `nightly.yml` is untouched.

Red before green, by narrowing the shipped job to one scenario
(`bench engine --scenarios engine:core-load --against ...`): the test failed with
`Extra (1): < "--scenarios" >` (`evidence/t1/nightly-guard-red.txt`), and passes with the job as shipped
(`evidence/t1/nightly-guard-green.txt`, 4 of 4 in `CiWorkflowTests`). The bugs it catches: a suite renamed
or swapped (`engine-render` measures two scenarios, not 45), a filter added later, a second bench step added
beside it, and `--baselines` or `--record` appearing in the one job that must read and write no baseline.
It is deliberately not a second copy of `EngineSuiteRegistrationTests`, which already pins all 47 scenario
names in order and so already fails if a scenario is moved out of the `engine:` pack.

### Decisions and notes

- Chose Markdown tables in progress.md with an `unrun` marker over a `matrix.json` twin: see the decision
  record above.
- Chose to re-run the whole suite three times rather than re-measure the two misses alone: `bench` has no
  scenario filter (`src/Economicon.Cli/BenchOptions.cs` takes only `--json`, `--record`, `--baselines`,
  `--pictures`, `--against`), and a suite run costs about 95 s, so three runs were cheaper than adding one.
- No "Notes for review" lines were added: the only file this task changed is a test, `nightly.yml` and
  `benchmarks/baselines.jsonl` are byte-identical to the tested commit, and the fast gate reports none.

### Follow-ups

- 25. The `engine:diag-load` baseline recorded at 32 logical processors (`benchmarks/baselines.jsonl`, last
  line) is the only entry not taken inside the agent job. It compares against a run at 16 and so is a
  looser number than its neighbours. Only the owner can remove or re-record it.
- 26. `econ bench` has no way to measure one scenario, so confirming a single budget costs the whole suite.
  A `--scenario <name>` option would have made this task's remeasurement 2 s instead of 285 s. Out of scope
  here, and the nightly guard above would have to learn that a filter is allowed on the command line but
  never in the workflow.
- 27. `SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne` breached the 3 s fast-test cap once
  at the end of this task (4.4 s, red gate), then ran in 151 ms on its own and the fast gate was green in
  30.6 s immediately after. It scans every file under `tests/`, so it is disk-bound and breaches the cap
  when the gate's test projects contend for the agent job's cores on a cold file cache. Nothing was changed
  for it here; if it recurs it wants a cheaper scan, not a looser cap.

## 2026-12-17 - T2: the bytes, images, reports and commands proofs rerun at full size

Filled the 36 rows of the four children's proof families in the matrix above (BF1-BF10, FI1-FI8, RR1-RR9,
CE1-CE9): every row now carries its proof, its inputs, what it had to show, what it showed on this machine
at this commit, and where the evidence sits. The `unrun` count went 154 -> 118; the 118 left are the eleven
epic rows and the five later children's families, which belong to T3-T8 and T10.

**Every one of the 36 rows but one is proved by a test that already shipped with its child.** The exception
is FI8: no child test ran a mod's own scenario all the way from `econ run --snapshot` through the report to
a picture of the mod's grid store, which is the one path the four children share. T2 added it
(`tests/Economicon.Cli.Tests/RunSnapshotImageTests.cs`, commit `9f4a36b1`): a two-module TestMod scenario
whose scripted orders carry byte payloads the mod accepts and refuses, run to a snapshot, then drawn with
`econ inspect --image`. Two tests, both shown to discriminate (with `WarmthAfter(0)` substituted for the
expected grid, both go red; restored, both green).

Full-size reruns, all at the pinned commit on the owner's PC in Release, with no `ECONOMICON_CI_ENTITIES`
set, so every scenario ran at its shipped size:

- fast gate green in 31.9 s before the new test and 43.9 s after (build 13.8 s, fast tests 25.0 s, guard 5.0 s).
- Release runs of every test project at both tiers: Core 4,515, Analyzers 341, Benchmarks 35, Sim 1,113,
  Cli 1,702, Persistence 322, all exit 0, 0 failed and 0 skipped. Transcripts under `evidence/t2/tests-*.txt`.
- The 100,000-case byte-format fuzz on its own: 39 of 39 in 6.7 s (`evidence/t2/bf5-fuzz.txt`).
- The three `bench engine` passes recorded under T1 supply every measured number (`evidence/t1/bench-engine*.json`);
  all seven scenarios these four children own pass in all three passes.

Each row's "Actual" count was derived from those transcripts rather than from 36 extra filtered runs:
`evidence/t2/rows/filters.txt` maps a row to its test classes and `rows/count.py` counts Passed/Failed/Skipped
per row out of the transcripts, expanding `TestName` renames. It reports 0 failed and 0 skipped on every row.
Thirty-six more `dotnet test --filter` runs would have cost about 20 minutes and risked `obj/bin` clashes
with concurrent sessions for no extra information.

Acceptance 4 (the child's historical number beside this run's) is in the Actual cell of every measured row:
BF9 14.5-16 us then, 13.5-13.7 us now; FI5 54.3/89.2/89.9 ms then, 52.5-57.4 ms at the median now, the same
2,347,158 PNG bytes; FI7 280 bytes a picture then and now; RR3 +11,200 ns and 4,134 bytes buffered then,
+11,300 ns and the same 4,134 bytes now; RR7 ratio 0.994 then, 0.994-1.001 now; CE9 +213,700 to +366,500 ns
then, +178,600 to +191,600 ns now. No child's measurement regressed.

Acceptance 3 (refusals and deliberate failures) is covered by BF4, BF7, FI1, FI2, RR1, RR2, RR5, CE2, CE3,
CE4, CE7 and CE8: a failing assertion exits 1, a malformed scenario or command line exits 2, a module that
throws exits 3, and every reader refusal is named.

Two rows are proved on CI only and say so: BF6 (the same goldens on ubuntu, windows and macos) and RR8 (the
managed and ahead-of-time trails, and the three operating systems' trails against each other). Both are now
green on this branch: GitHub run 50039204875 has all nine jobs green, including the three `check` gates,
`native-aot`, `multi-peer` on all three operating systems and `compare-trails` ("All 4 trails are the same
bytes."). T9 recorded that run; the earlier reading from the merge base is no longer needed.

Looked at the work, not only the tests: ran the new scenario through `econ run --snapshot` and `econ inspect
--image` inside the test and read back the written PNG's width, height and every pixel.

### Decisions and notes (T2)

- Chose to keep `RunSnapshotImageTests` in the fast tier over marking it `Slow` as the task's own acceptance
  wording suggested: `.claude/rules/tests.md` puts a test in `Slow` when it takes over a second, and these
  two take 225 ms and 87 ms. The tier is a time bracket, not a label for integration tests, and a fast test
  runs on every gate instead of only at finish.
- Chose to derive the per-row counts from the committed full-suite transcripts over re-running each row's
  filter: same evidence, 36 fewer builds, and no `obj/bin` contention. The mapping and the counter are
  committed so the derivation can be rerun.
- `evidence/t2/tests-Quality.txt` records one failure, and it is not a defect:
  `PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbol...` runs a
  nested `check.ps1`, whose fast-tier cap was breached by two tests (3.5 s and 7.5 s) while sibling Quality
  tests held the agent job's 16 cores. The gate test is about the public API gate, not about timing; the
  same test passes when it is not competing for cores. Follow-up 29.
- No "Notes for review" lines were added by this task: it changed one new test file and the goal's own
  progress, plan and status files.

### Follow-ups (T2)

- 28. `work/m2-field-images/progress.md:908` describes `FieldImageLoadTests` as slow-tier, but the class
  carries no `[Category("Slow")]` and runs on every fast gate. It is cheap (48 x 32), so the note is wrong
  rather than the test; worth correcting when that goal's notes are next touched.
- 29. `PublicApiGateTests` builds and gates the live worktree, so an uncommitted, uncompiling file in the
  tree fails it (it did here until the new test's usings were fixed), and its nested fast-tier cap is
  sensitive to how many cores the outer test run is already using. Both make it the flakiest test in the
  repo under load. A fix would run the nested gate with a tests filter of its own, or against a clean
  export rather than the live tree.

## 2026-12-17 - T3: the sessions, peers, snapshot and save proofs rerun at full size

The four children `m2-play-sessions`, `m2-multi-peer-checks`, `m2-snapshots` and `m2-saves` now have 37 filled
matrix rows (PS1-PS10, MP1-MP8, SN1-SN11, SV1-SV8) and none says `unrun`. The epic's `unrun` count fell from
118 to 86. Five rows beyond T1's skeleton were added where a *Done when* subclause had no row: PS10 and SN11
and SV8 (a mod reaching sessions, snapshots and saves through the test mod), SN10 (`autosave-load` as a
shipped scenario file) and MP8 (the peers-and-save path no child test covered).

**The build the rows are measured on.** `dotnet build -c Release` then `dotnet test -c Release` per project,
transcripts in `evidence/t3/tests-{Net,Session,Persistence,Content,Sim,Cli,Core}.txt` with the exit codes in
`tests-exit.txt` and `tests-exit-rerun.txt`. Every project exited 0: Net 37/37 (1.29 s), Session 173/173
(2.93 s), Persistence 322/322 (17.2 s), Content 1201/1201 (46.2 s), Sim 1113/1113 (10.49 s), Cli 1704/1704
(3.22 min) and Core 4515/4515 (24.86 s). No failure, no skip, nothing inconclusive anywhere. Slow tests are included, so the full-size cases
acceptance 2 lists all ran here: both 100,000-case message fuzz variants, the 1,000,000-command log, the
full-size session overhead and allocation runs, every eligible scenario as 2 and 4 peers, `peers-load` on one
8-worker pool, the boundary-copy and ID-table measurements, `autosave-load` with all ten snapshots restored,
the 100,000-case fuzz over both the save file and its uncompressed payload, and the full-size save round trip
with staged load timing.

Per-row counts were derived from those transcripts the same way T2 did it: `evidence/t3/rows/filters.txt` maps
each row to its test classes and `rows/count.py` counts Passed/Failed/Skipped out of the transcripts. It runs
clean over all 55 rows: 0 failed, 0 skipped, nothing `NOT RUN`. Rows that live inside `EngineSuiteTests` were
read line by line instead, because counting that whole class would have been meaningless: PS9 at
`tests-Cli.txt:1437` and `:1486`, SV7 at `:1446` and `:1502`, MP7 at `:1580-1582`, all Passed.

Acceptance 3 (refusals and injected failures) is covered row by row: PS1r (transport limits and isolation),
PS6 and PS6r (scripted-command refusals), MP2 and MP3 (injected table and component mismatches), MP4 and MP5
(module, tier and claim refusals), SN4 and SN6 (tick-boundary and reader refusals), SV3 and SV3v (migration
refusals before any mutation), SV4 (inconsistent-store rejection) and SV5 (bad and over-limit saves).

Acceptance 4 (the non-store state checklist) is a sub-table of nine items under the snapshot and save
families, each line naming the goal.md line it comes from and the test that proves it, so a combined run can
be judged against it later. Every item is `passed`.

Acceptance 5 (each child's historical measurement linked and rerun): the measured rows carry the child's
number and this build's side by side - session overhead +3,900 ns then and the T1 bench's -3,000/+900/-400 ns
of 50,000 allowed now; `peers-load` ratio 0.95 then, the bench's 8.63-9.46 ms and 400,000 live entities now;
the boundary copy 36,524,528 B over 8 stores at 1.485-1.510 ms and 0 B then and now; save load 95.3 ms then,
the bench's 99.2-104.7 ms now. One child figure does not reproduce and has its own note above: `m2-snapshots`
recorded a 29,251,025-byte save file (80.1 % of raw) where this build writes 7,711,288 bytes (21.1 %) for the
same world, which two independent measurements here agree on. Nothing regressed; the saves got smaller.

**The new integration test.** No shipped test crossed the peers with a save, so
`Session.Tests/PeeredSaveContinuationTests` was added (commit `226003d2`): four peers play to tick 1,000, every peer is
saved, the group plays on to 3,000, and a second group built from those four saves plays to 3,000 and must
agree at every checkpoint, run only the ticks after the save, and end on the same state hash per peer. Red
evidence: with the session restore removed it fails in 161 ms; with it, it passes in 193 ms in the fast tier
and 392 ms in Release.

Looked at the work, not only the tests, all in Release: `econ run scenarios/turn-order.json --peers 4 --json`
(pass, 4 peers, 6 checkpoints compared and agreed, no mismatches), `econ run scenarios/desync-table.json
--peers 2 --json` (pass, 600 ticks, 6 checkpoints agreed - the shipped desync scenario does not drift on its
own as peers, its injection comes from `RunPeersTests`, so no MP3 claim was made from this run), `econ run
scenarios/autosave-load.json --snapshot --json` (pass, 200 ticks, 13 systems, 4 of 4 assertions, 200 invariant
checks, 0 broken rules) and `econ inspect` over the snapshot it wrote (tick 200, 36,524,945 uncompressed bytes,
8 stores by pack-qualified name with bytes and hashes, 140 chunks, the ID sections listed, and the field query
`engine:autosave-grid/1/0` returning the 7 the scenario asserts). Outputs in `evidence/t3/cli/`.
`ECONOMICON_CI_ENTITIES` is unset here, so the scenarios ran at shipped full size.

### Decisions and notes (T3)

- Chose the fast tier over `[Category("Slow")]` for the new test, although acceptance 5 words it as a
  slow-tier test: `.claude/rules/tests.md` puts a test in `Slow` when it takes over a second, and this one
  takes 193 ms. Same reasoning as T2's `RunSnapshotImageTests`, and it now runs on every gate instead of only
  at finish. Costs the fast suite nothing measurable (21.6 s before and after).
- Chose to prove the peers-and-save path at the `PeerGroup` level in `Economicon.Session.Tests` over driving
  it through a shipped scenario file: `ScenarioPeers` keeps its worlds and peers private, and opening them up
  would be new production API for a test's benefit. The group-level test reaches the same code.
- Chose to derive per-row counts from the Release transcripts again rather than re-run 55 filters: same
  evidence, far fewer builds, no `obj/bin` contention with other sessions. The mapping and counter are
  committed next to the transcripts.
- The `evidence/t3/cli/runs/` folder the CLI wrote is not committed: `.gitignore` ignores `runs/`, and its
  `world.snapshot` is 7.7 MB. Its `report.json` was copied out to `evidence/t3/cli/autosave-load-report.json`
  and the rest deleted.
- No "Notes for review" lines were added by this task: it added one test file and wrote the goal's own files.

### Follow-ups (T3)

- 30. The 3.8-fold difference between `m2-snapshots`'s recorded save size and this build's deserves a line in
  that child's own record if anyone revisits it; nothing here depends on it.
- 31. `scenarios/desync-table.json` is named for a drift it does not itself produce when run as peers. A
  scenario that drifts on its own would make the peer mismatch path visible from the CLI.

## 2026-12-17 - T4: the replay, diff, bisect, invariant and inspection proofs rerun at full size

The four children `m2-replays`, `m2-diff-bisect`, `m2-invariants-bundles` and `m2-queries-watches` now have 36
filled matrix rows (RP1-RP11 and RP14, DB1-DB9 and DB11, IB1-IB15, QW1-QW11 and QW13) and none says `unrun`.
The epic's `unrun` count fell from 86 to 50. Seventeen rows beyond T1's skeleton were added where a *Done
when* subclause had no row of its own: RP10 (the verb listed and a later version refused), RP11 (recording
costs nothing per tick), RP14, DB8 (diff's exit codes and refusals), DB9 (bisect's report and its snapshots at
the split), DB11, IB12 (a passing check costs nothing), IB14 (one switch and the debug-run default), IB15,
QW10 (scenario assertions), QW11 (metric series) and QW13 (the four mod rows cover acceptance's
"a mod can reach it" subclause for each child). Six skeleton numbers fold into another row rather than
standing alone, and each is written into that row: RP12 into RP5 and RP13 into RP4 (both are cases of the same
classes), DB5 into DB4 and DB10 into DB3/DB9, IB2 into IB1, IB6 into IB4, IB10 into IB9, IB13 into IB3,
QW3 into QW1 and QW12 into QW8.

**The build the rows are measured on.** `dotnet build -c Release` then `dotnet test -c Release --no-build` per
project, transcripts in `evidence/t4/tests-{Persistence,Sim,Cli,Core,Content,Analyzers,Benchmarks}.txt` with
the exit codes in `tests-exit.txt`. Every project exited 0: Persistence 322/322 (17.86 s), Sim 1113/1113
(10.59 s), Cli 1704/1704 (4.39 min), Core 4515/4515 (47.81 s), Content 1201/1201 (1.11 min), Analyzers 341/341
(11.50 s) and Benchmarks 35/35 (1.92 s) - 9,231 tests, 0 failed, 0 skipped, nothing inconclusive. Slow tests
are included, so the full-size cases acceptance 2 lists all ran here: the 100,000-case replay fuzz, the
100,000-case failure-bundle fuzz, checkpoint verification at 1 and 8 threads in both directions, the
snapshot-start replay, every shipped scenario recorded and replayed (`autosave-load` recorded in 4 s and
replayed in 8 s), and all six 10,000-tick bisect cases.

Per-row counts were derived from those transcripts the way T2 and T3 did it: `evidence/t4/rows/filters.txt`
maps each row to its test classes and `rows/count.py` counts Passed/Failed/Skipped out of the transcripts. It
runs clean over all 51 row keys: 0 failed, 0 skipped, nothing `NOT RUN`. Rows that live inside
`EngineSuiteTests` were read line by line instead, because counting that whole class would say nothing: RP9 at
`tests-Cli.txt:1444` and `:1511`, IB7 at `:1473`, `:1508` and `:1512`, QW3 at `tests-Sim.txt:871`, QW9's
snapshot half at `tests-Cli.txt:1015`, DB2's shipped-scenario case at `tests-Cli.txt:260`, all Passed.

Acceptance 3 (refusals and deliberate failures) is covered row by row: RP2 (bad and cut-short replays), RP5
(the changed-command mismatch and every exit code), RP6 and RP10 (version and module refusals), DB4 and DB5
(the no-divergence case, the checkpoint edges and every bisect refusal), DB8 (diff's exit codes and an
unreadable snapshot), IB3 and IB4 (a throwing rule and a check that reads or writes what it did not declare),
IB8 (report and sweep exit codes), IB9 and IB11 (bounded bundles, exactly one reconstruction, and one-command
reproduction of all five failure kinds plus four bundle refusals), QW1 (every query-grammar refusal), QW6
(inspection refusals), QW7 (a store it cannot draw) and QW8 with QW12 (watch removal and a watch asked for
with the world's checks off).

Acceptance 4 (each child's historical measurement linked and rerun): RP9, DB6, IB7 and QW9 each carry this
run's numbers beside the child's, with the child's `progress.md` line range in the Actual cell. Three of the
four come in at or below their children's figures. **IB7 does not, and is recorded as a failure, not
loosened**: `engine:core-load-invariants` reports medians of 2,505,700, 2,416,500 and 2,509,100 ns against its
2,090,300 ns baseline, adding 502,300 ns over `engine:core-load-debug-run` where the suite lets it add
200,340. The child recorded 2,152,400 ns, adding 153,300 ns (7.7 %) of a 199,910 ns allowance. T1 already
recorded this scenario as one of the two over budget on this build and gave it task T11; nothing was changed
here to make it pass, and its companion `engine:core-load-invariants-off` still passes at 1,968,200-2,001,600
ns and 0 bytes.

Acceptance 5: **every row of all four children is already covered by a shipped test, so no new slow-tier
integration test was added by this task.** The combined paths these children share were each checked for a
gap and each already has one: replay over the bundle path is `Cli.Tests/ReplayBundleTests` (IB11), bisect
writing snapshots that `econ diff` then reads is `Cli.Tests/DesyncDemoTests` (DB3), a mod's invariant broken,
bundled and replayed through the CLI is `RunInvariantTests`/`RunBundleTests`/`ReplayBundleTests` over
TestMod's `WorkshopModule` rule (IB15), and query-against-snapshot equality is
`Persistence.Tests/SavedWorldStateJsonTests` (QW5). The rows with no class of their own (RP8, RP9, DB6, IB7,
QW9) are a CI job and bench scenarios, which is what their *Done when* items ask for.

Looked at the work, not only the tests, all in Release with `--no-build`, outputs in `evidence/t4/cli/`:

- `econ run scenarios/desync-off.json --json --threads 1`, `desync-table.json`, then `desync-off.json` again:
  three passing runs, 600 ticks each.
- `econ bisect` over the first two run folders with `--json --snapshots --threads 1`: exit 1 at **tick 537**,
  store `engine:desync-ledger`, row 2, field 0, 1,614 against 1,615, inside checkpoint interval 501-599, 7
  checkpoints compared, 2 re-simulations each stopping at tick 538, 151 ms. One difference, total 1.
- `econ diff` over the two snapshots that bisect wrote at the split: exit 1 with that same single difference
  and nothing else - the report and the snapshots agree.
- `econ replay` over the unplanted run's own recording, at `--threads 1` and at `--threads 8`: both exit 0, 7
  of 7 checkpoints compared, the same final hash `93b1cfc03da264f7`, 600 ticks, 43 ms.
- the same recording cut to its first 200 bytes: exit 2, `At byte 197, reading chunk (Block): needs 4 bytes, 3
  left`. (The whole 600-tick recording is 342 bytes, so an earlier 4,000-byte cut truncated nothing.)
- `econ bisect` over the two runs of the unplanted scenario: exit 0, no tick, no stores, 7 checkpoints
  compared, **0 re-simulations** - the no-divergence case costs nothing.
- `econ run scenarios/autosave-load.json --snapshot --watch "engine:autosave-grid/1/0" --json`: pass, 200
  ticks, 13 systems, 4 of 4 claims, invariants at interval 1 with 200 checks and 0 broken rules, the watch
  listed with 0 changes (nothing in that scenario writes that cell).
- `econ inspect` over the snapshot it kept, querying `engine:autosave-grid/1/0`: the long 7 the scenario
  asserts.
- `econ inspect` again over `engine:autosave-grid` with `--image --column 0`: 1,000 by 1,000, element type
  long, 0 to 6,999,993, mapping `viridis-9` with its nine stops; the picture reads back as a valid
  1,000x1,000 8-bit colour file of 9,614 bytes.

`ECONOMICON_CI_ENTITIES` is unset here, so every scenario ran at shipped full size.

### Decisions and notes (T4)

- Chose to fold ten skeleton numbers into neighbouring rows rather than give each its own row: RP12, RP13,
  DB5, DB10, IB2, IB6, IB10, IB13, QW3 and QW12 are each a *case* of a class another row already names, so a
  separate row would have repeated the same Proof, Inputs and Evidence cells with a different title. Each is
  written into the row that holds it, named, so no subclause lost its trace. Cheap to split later if the
  adversary wants one row per subclause.
- Chose to count IB7 as a failed row rather than leave it `unrun` or read it against a different scenario:
  the measurement ran, at full size, and it is over budget. Loosening the budget or re-recording the baseline
  is the owner's call and T11 exists for the fix.
- Chose the transcript-derived counts again over 51 `dotnet test --filter` invocations: same evidence, one
  build, no `obj/bin` contention with other sessions. Mapping and counter committed beside the transcripts.
- Branch CI: run 49986476428 (`check`) is in progress on the latest commit; the two before it were **cancelled
  by the hosted queue, not failed**, so by the skill's rule there is nothing to act on. The local fast check
  is green and the full Release suite above is green on this machine.
- The CLI runs wrote their run folders under `tmp/t4/`, which `.gitignore` ignores; only the JSON outputs are
  committed. Nothing was deleted outside `tmp/t4/`.
- No "Notes for review" lines were added by this task: it wrote only the goal's own files.

### Follow-ups (T4)

- 32. `engine:snapshot-diff` ran 6-22 % over its recorded baseline here (282.5-325.8 ms against 267.2 ms) but
  inside its budget, so it passes. If T11 revisits budgets, this one is the next closest to its edge.
- 33. `engine:snapshot-query` is 16 % over its own baseline (4.43 ms against 3.83 ms) while sitting 22-fold
  inside its 100 ms budget. Worth a baseline refresh if the owner ever asks for one; not worth a task.

## 2026-12-17 - T5: the control API, tier A, decimal-math and faulted-world proofs rerun at full size

The four children `m2-control-api`, `m2-tier-a-stores`, `m2-decimal-math` and `m2-faulted-world` now have 50
filled matrix rows (CA1-CA18, TA1-TA12, DM1-DM10, FW1-FW10) and none says `unrun`. The epic's `unrun` count
fell from 50 to 11, which is E1-E11, the epic's own rows and T7's work. Eleven rows beyond T1's skeleton were
added where a *Done when* subclause had no row of its own: CA13 (starts paused), CA14 (several clients at
once), CA15 (a client's orders are recorded, so replays stay true), CA16 (a mod reachable through the API),
CA17 (the step round trip, the other half of *Speed*), CA18 (the verbs and the method listing, the *Visible*
subclause), TA11 (the world lists its decimal stores through the public API), TA12 (the analyzers stay as they
are), DM9 (argument reduction and its table), DM10 (the gates) and FW10 (what the fault says and the
unfinished tick). Unlike T4, no skeleton number folded into a neighbour: each of the 39 skeleton rows named a
distinct class or scenario of its own.

**The build the rows are measured on.** `dotnet build -c Release` (exit 0, 0 errors, `evidence/t5/build-release.txt`)
then `dotnet test -c Release --no-build -v n` per project, transcripts in
`evidence/t5/tests-{FloatMath,Sim,Persistence,Session,Net,Quality,Analyzers,Core,Cli}.txt` with the exit codes
in `tests-exit.txt`. **8,881 passed, 1 failed, 0 skipped, nothing inconclusive**: FloatMath 459/459 (1.20 min),
Sim 1113/1113 (10.53 s), Persistence 322/322 (19.03 s), Session 173/173 (2.74 s), Net 37/37 (1.57 s),
**Quality 217 passed and 1 failed (10.11 min, exit 1)**, Analyzers 341/341, Core 4515/4515 and Cli 1704/1704
(3:07.58). No `--filter` was passed, so the slow tier ran too and every full-size case acceptance 2 lists ran
here: the million-input fingerprints of every decimal function in Release (the fast gate runs the same set in
Debug at every push), the 100,000-input accuracy sets including the four reference classes, the 177
special-value cases, exact IEEE bit preservation with NaN payloads and subnormals, and the fuzzed control
requests.

Per-row counts came from those transcripts as in T2-T4: `evidence/t5/rows/filters.txt` maps each row to its
classes and `rows/count.py` counts Passed/Failed/Skipped out of them. It resolves all 65 filter lines with
nothing `NOT RUN` and 0 skipped anywhere; it exits 1 only because of DM10's one failure. `count.py` gained one
feature over T4's copy: a class entry may be narrowed to method-name prefixes (`Class:Step_,RunTo_`), which is
what lets eight rows share `ServeCommandTests` and five share `ServedQueryTests` without any row claiming
another's cases.

**The one failure, and what was not done about it.** `PublicApiGateTests`'
`Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted` case for a
constant added to `EngineInfo` failed. It builds
a scratch copy of the repo, breaks the public API, runs the gate (expecting red), reverts, and runs the gate
again expecting green. The second run went red - but on the fast-test time limit, not on the public API:
`SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne` took 9.8 s in the full-suite run and 4.0,
4.0 and 5.4 s in three reruns of the case alone, against the 3 s a fast test may take. That test reads every
file under `tests/` and the class takes **173 ms** when nothing else is running; the other two cases of
`PublicApiGateTests` (both `SimTier` constants) passed, so the mechanism the row proves works. `m2-control-api`
recorded the same load-sensitive flake three times (`work/m2-control-api/progress.md:209`, `:1343`, `:1538`).
`PublicApiGateTests` is `[Category("Slow")]`, so the fast gate is unaffected and green. **Nothing was
recategorised, suppressed, skipped or loosened**: marking the sample-pack test slow or raising the 3 s limit
is weakening a check to get green, which is the owner's call. Row DM10 records the failure with its cause, and
follow-up 34 proposes the fix that needs no rule change.

**Bench evidence.** No engine source has changed on this branch since T1 measured the suite
(`git log --name-only -- src/ quality/ benchmarks/` shows the newest `src/` commits are the merged children's),
so T1's three `econ bench engine --json` passes are this build's numbers. The four rows that need them:
`engine:core-load-served` (CA12) adds 9,700/25,400/14,300 ns over `engine:core-load` of the 126,330 allowed;
`engine:hash-load` (TA9) at 1,533,700/1,627,000/1,756,200 ns with fingerprint `0xDB34E59C3CEE6BE5`;
`engine:decimal-math-double` and `engine:decimal-math-float` (DM7) at 4,877,700-4,939,500 and
2,972,400-3,002,500 ns, produced `0x579ECB904CF6515C` and `0x0013776F01F7D30E`, both inside their 6.9 ms and
4.4 ms budgets; `engine:core-load` (FW8) at 1,923,300-1,946,000 ns, 5-6 % under baseline, final hash
`0x6CF0D71E08FB928E`. All four allocate 0 bytes and pass in all three passes. Neither of the two scenarios T1
found over budget belongs to these four children.

**Acceptance 4, each child's historical number beside this run's.** CA12: child 1,280,300 ns median with
+17,000 ns of overhead (`work/m2-control-api/progress.md:571-578`), here 1,933,000 ns with +9,700 ns - the
world itself is slower on this build and the overhead smaller. CA17: child 162,012 ns of control path against
a 5 ms budget (`:552-580`), rerun as a shipped test here and measured per platform by CI's step. TA9: child
613,000 ns for four decimal columns against 628,100 for four whole-number ones, `hash-load` 1,521,800 ns
(`work/m2-tier-a-stores/progress.md:973-1000`), here 1,533,700 ns, 0.8 % over. DM3: child's worst cases 0.7401,
0.7418 and 0.8572 last places (`work/m2-decimal-math/progress.md:798-815`, `:1130-1148`), every one of those
shipped checks passed here. DM7: child baselines 4,827,200 and 2,951,200 ns (`:1478-1499`), here 1.0 % and
0.7 % over. FW8: child 1,684,400 and 2,260,400 ns against the same baseline and the same final hash
(`work/m2-faulted-world/progress.md:452-470`), here 1,923,300-1,946,000 ns and that hash.

**Acceptance 5, wired by T9.** DM2's per-platform and native fingerprints come from the `check` job's three-OS
matrix (ubuntu, macos, windows) and the `native-aot` job, both in `.github/workflows/ci.yml`; TA2's unchanged
bytes from the same two (the `native-aot` job already compares the regular and native binaries' outputs byte
for byte); CA17's round trip from the `check` job's "Report the control API's step round trip" step. All of
them are filled from GitHub run 50039204875 (`evidence/t9/ci-three-platforms.txt`).

### Looked at the work, not only the tests (T5)

Driven with the Release binary `src/Economicon.Cli/bin/Release/net10.0/econ.exe`; outputs under
`evidence/t5/cli/`, run folders under `tmp/t5-*` (gitignored).

- **The epic's whole `econ serve` sequence, end to end** (`work/m2-commands-persistence/goal.md:97-105`), on
  `core-load`: the per-run connection file held a named-pipe endpoint and a 43-character token; `world:tick`
  answered **0** before anything was asked of it; `world:step` gave 1; `world:run-to --tick 100` gave 100 and
  `world:state-hash` `434579d5074d4bb6`; `world:query` of `engine:core-load-field` gave the default page
  (`total 65536, from 0`) and then `--from 20 --limit 3` (`from 20`, 3 rows, `next 23`); `world:watch` on one
  field plus a step logged the change with tick **101**, system `engine:core-load-fold`, module
  `engine:core-load`, `was 1.5982748952`, `now 1.6070892976`; `world:snapshot` wrote 1,281,172 bytes over 6
  stores; and `econ inspect` over that snapshot returned a state object **byte-identical** to the live query's
  for `engine:core-load-total`. A copy of the connection file with a flipped token was refused with
  `-32001` at exit 3; `host:stop` gave `{"tick":102}`, exit 0, and the connection file was gone afterwards.
- The grid PNG had to come from the tier A scenario: `core-load` registers no grid store, and
  `world:field-image` says so helpfully ("has no grid shape, so its 65536 rows are no grid"). On
  `scenarios/single-machine/decimal-load.json` at tick 50 it drew a 1,097-byte 32x32 PNG, which I looked at: a
  smooth radial height field, blue rim through green to a yellow centre - the eroded grid the module builds.
- The same served tier A world answered `world:query` with full 17-digit doubles
  (`0.5422323246155403`), refused `engine:decimal-rate/0#0` because a live entity's reuse counter is odd, and
  answered `engine:decimal-rate/0#1` as one row of `float`.
- `econ run scenarios/single-machine/decimal-load.json --peers 2 --json` exits **3** naming
  `engine:decimal-step` and why a lockstep game cannot run that world.
- The same scenario at `--threads 1` and `--threads 8`, snapshotted and compared with `econ inspect`, reaches
  **identical store hashes** at tick 8 (`engine:decimal-field` `0x2C5BB805D44DDD76`, `engine:decimal-rate`
  `0xA78F051A2A287C3B`, `engine:entity-ids` `0x8977F2EFED501404`).
- Asking for `world:stop`, which is not a method, listed all 11 methods the host answers with their
  parameters - the behaviour CA18 records.
- The faulted-world rows have no hand-driven half: `RunFaultTests` and `ModFaultTests` build their throwing
  module in process and no shipped scenario can be made to throw from the command line. Noted in row FW9.

### Decisions and notes (T5)

- Chose to record DM10 as a failed row rather than rerun until it passed or set the test aside: the
  measurement ran at full size and the nested gate was genuinely red, even though the cause is a known
  load-sensitive flake and not the behaviour the row proves. Its two sibling cases carry the mechanism.
- Chose method-prefix narrowing in `count.py` over splitting `ServeCommandTests` and `ServedQueryTests` into
  per-row files: the classes are the children's own and belong to several rows each. The alternative was to
  name one row per class and lose the subclause trace. Eight lines of counter against a weaker matrix.
- Chose to reuse T1's bench reports over a fourth `bench engine` pass: no engine source changed between them
  (verified by `git log` over `src/`, `quality/` and `benchmarks/`), and a fresh pass on a machine the owner
  may be gaming on would be noisier evidence, not better.
- The CLI runs wrote run folders under `tmp/t5-runs`, `tmp/t5-bad`, `tmp/t5-decimal`, `tmp/t5-th1` and
  `tmp/t5-th8`, all gitignored; only the JSON, text and PNG outputs are committed. Nothing was deleted outside
  those folders.
- No "Notes for review" lines were added by this task: it wrote only the goal's own files.

### Follow-ups (T5)

- 34. `SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne` reads every file under `tests/` and
  so takes 4-10 s under load against the 3 s fast-test limit, while taking 173 ms idle. Reading only the files
  that can name a pack (or caching the sweep across the class's four cases) would stop it tripping the limit
  and would stop `PublicApiGateTests` failing with it. No rule change needed; a real fix, not a loosening.
- 35. `engine:core-load-served`'s stored baseline is 1,398,500 ns, recorded on a quieter machine than the one
  `engine:core-load` itself was baselined on, so the scenario now reads +38 to +40 % against it while its
  *added cost over core-load* - the thing the budget is about - is 0.7 % of a tick. `econ bench` reports that
  comparison but never fails on it. Worth a baseline refresh whenever the owner next approves one; not worth a
  task.

## 2026-12-17 - T6: the test mod's own paths, end to end through the public API

Row E9, the epic's mods item, is filled as fourteen subrows E9.1-E9.14, one per clause of the item, and the
epic's `unrun` count fell from 11 to 10 (E1-E8, E10, E11 remain). Most clauses already had a proof from the
children; three did not, and T6 wrote them:

- **E9.2, a second pack reading the mod's event in the same tick, through the CLI entry point.**
  `CrateWatchModule` existed but only `DispatchTests` used it, library-level. `TestModEventReadByAnotherPackTests`
  (commit `845d168`) copies the mod's shipped `dispatch.json`, inserts `watcher:crates` in its module list, and
  runs it through `Program.Run` with both modules in the catalog, asserting the watching pack saw every
  dispatch at the tick it was published. Taking the watcher back out of the module list turns the case red, so
  it is not vacuous.
- **E9.8, the snapshot query asserted on the decoded answer rather than on the request being accepted.**
  `InspectQueryTests.Inspect_OfTheModsStockroom_PrintsTheCratesItsOwnDeliveriesPutOnEveryShelf` (commit
  `cc16908`) pins `econ inspect`'s whole answer for `testmod:stock`, shelves at 2, 4, 6, 8 with the total and
  next page, so a wrong value or a dropped field fails it.
- **E9.11, failing scenarios reaching their declared refusals instead of counting as passes** (goal.md, Risks:
  expected refusals). `testmods/TestMod/scenarios-refused/` now ships two files the mod expects refused, a
  claim that does not hold and a module no catalog holds, and `TestModRefusedScenarioTests` (commit `124cb2a`)
  declares each file's exit code and the words its refusal must carry, asserts them solo and as 2 and 4 peers,
  and guards that the declared set is exactly the folder and that the folder of files that must pass holds
  none of them. The sweeps that must pass (`ModScenarios.Files`, `EveryScenarioAsPeersTests`,
  `CommittedScenarioTests`) read only `testmod/scenarios`, so nothing counts a file written to fail as a
  passing sample. Mutating one declared message turns three cases red and the failure text shows the peered
  runs did run ("Ran 'testmod:stockroom-claim-that-does-not-hold' as 2 peers at turn delay 2 ... Fail.").

**The build the rows are measured on.** `dotnet test -c Release -v n` per project (Release builds included),
transcripts in `evidence/t6/tests-{Cli,Persistence,Session,Quality}.txt` with exit codes in `tests-exit.txt`:
**Cli 1,713/1,713 passed** (3:06, up 9 from T5's 1,704 - the three new classes' 9 cases), Persistence 322/322,
Session 173/173, Quality 216 passed and 2 failed. No `--filter`, so the slow tier ran: the mod's peer sweeps
and the whole shipped-scenario peer sweep are in these numbers. Per-row counts come from
`evidence/t6/rows/filters.txt` and `rows/count.py` (T5's copy with `BASE` repointed); it resolves all fourteen
filter lines with nothing `NOT RUN`, 0 failed and 0 skipped in every E9 row, and exits 0.

**Quality's two failures are the known load-sensitive flake, not T6's.** Both are
`PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`;
the nested gate each runs went red on the fast-test time limit, with
`SamplePackNamesTests.NoTestFileButTheSampleDataPacksOwn_NamesOne` at 7.3 s and 4.5 s against the 3 s a fast
test may take. Rerunning the class alone (`evidence/t6/tests-Quality-retry.txt`) still fails that one case for
the same reason while the other two pass, which is what row DM10 and follow-up 34 already record. No E9 row
depends on it; `EngineSourcesNameNoModTests`, which E9.14 needs, passed in both runs. Nothing was
recategorised, suppressed, skipped or loosened.

**Acceptance 5, the grep, for summary.md to carry:** `git grep -in testmod -- src/` returns no output and
exits 1, no matches - no engine source names the stand-in mod. `EngineSourcesNameNoModTests` is the shipped
test of the same thing, with a canary (`"class TableStore"`) proving the search finds what is there.

**Looked at, not only tested.** `econ run testmods/TestMod/scenarios-refused/module-no-catalog-holds.json --json`
through the Release binary exits 2 with "names module 'testmod:cold-store' 1.0.0, which this program does not
have", the same refusal the test declares, listing the seven engine modules the binary does hold
(`evidence/t6/cli/refused-no-module.json`). The mod's other paths are not reachable from the shipped binary at
all: it loads no mod assembly until the mod loader arrives in M6, so the public-API path a mod uses is
`Program.Run` with a catalog, which is what every E9 row runs.

Chose to declare expected outcomes in the test rather than in the scenario file format: goal.md says this goal
adds no new mod registration or content format, and integration-test structure is the agents' to decide
(goal.md, *Agents decide / owner decides*). A declared-outcome table beside the folder costs nothing to change later.

Chose not to add a `TestMod.Authority` reference to `Economicon.Cli.Tests` for a CLI-level multi-peer refusal
of the tier A mod. `Economicon.Cli.Tests` does not reference that mod today; `SessionStartCheckTests` already
refuses an authority-tier system and a decimal store by name before a tick runs (E9.13), `DecimalLoadTests`
already proves the same refusal through `econ run` for the engine's own `engine:decimal-step`, and
`AuthorityModDecimalTests` proves the mod's own storage and maths (E9.12). Adding the reference would prove
nothing those three do not, and would give a tier A assembly a path into the CLI test project.

Follow-ups: none new. The two refused files are the mod's declared-refusal set; a third case (a module the
catalog holds but whose version differs) is already covered as a peer refusal by `TestModPeersTests`.

## 2026-12-17 - T7: record and replay, peers, continuation and the control API, proven against this build

Filled the epic's rows E2 to E8 of the proof matrix. Three rows are still `unrun`: E1 (the goal's own finish),
E10 (T8) and E11 (T10). Three small test additions, each of which fails when its subject is reverted:

- `Cli.Tests/EveryScenarioRecordedAndReplayedTests` (new, slow): every shipped sample recorded at one worker
  count and played back at the other, both ways round, at the size it ships at, printing each sample's final
  trail hash. 19 passed, 0 failed in 8.9 s (Release).
- `Cli.Tests/ScenarioSessionContinuationTests` and `TestModSessionContinuationTests`: a new case that submits
  400 orders in the tick before the save, all aimed at a tick the world has not run, and asserts the loaded
  save still holds them and carries on to the uninterrupted run's hash trail. 10 passed, 0 failed in 182 ms.
- `Cli.Tests/EveryScenarioAsPeersTests`: the reported turn delay is now pinned to `ScenarioPeers.LongestTurnDelay`
  (2), the count goal.md names. 19 passed, 0 failed in 12.2 s (Release).

**Acceptance 1, record and replay at full size.** The new sweep covers the seven engine scenario files and
TestMod's two (the tier A single-machine scenario is refused for replay comparison by design, so it is not
eligible). Final trail hashes, identical in both directions: `autosave-load c0ad091f4ee148e9`,
`core-load adf0535f24c8719b`, `desync-component 8a28aa7c4baaf330`, `desync-off 93b1cfc03da264f7`,
`desync-table 65a8b21b8e063e5e`, `diag-load e4f564b215f1ab88`, `dispatch d5339dee56f31073`,
`stockroom 19a577a355072972`, `turn-order db328d2d95c105c5`. Non-vacuity: flipping one bit of the final
checkpoint hash in a recording (`turn-order`, byte offset 274) made `econ replay` report pass false, first
differing tick 5, `db328d2d95c105c4` against `db328d2d95c105c5`, exit 1.

**Acceptance 2, the build games ship as.** Published here with `dotnet publish src/Economicon.Cli -c Release
-r win-x64 -p:PublishAot=true`: an 11.9 MB native binary whose `info --json` reports Core and Sim at tier L
and 15 job threads. All eight regular-build recordings replayed under it with exit 0, pass true and no
differing tick: `turn-order` 6 of 6 checkpoints, `desync-table` 7, `desync-off` 7 (twice), `desync-component`
7, `core-load` 200, `diag-load` 2, `autosave-load` 200. The published folder was deleted after the run (57 MB
of binary, not evidence worth keeping); the commands and their JSON are in `evidence/t7/cli/aot-replays.jsonl`.

**Acceptance 3, many peers.** Discovery and the 2-and-4-peer sweep were already shipped and green; what was
missing was the turn-delay count. `ScenarioPeers.LongestTurnDelay` is a public const and `econ run --peers`
always uses it, so the count is fixed in code; the new assertion holds the reported delay to 2 and fails if a
run ever plays at a shorter one (setting the pin to 1 failed 18 of the 19 cases). Through the binary:
`econ run scenarios/turn-order.json --peers 2 --threads 2 --json` exits 0 with 2 peers, turn delay 2, 6 of 6
checkpoints compared and agreed.

**Acceptance 4, continuing a loaded world.** The one case the children never proved was a save carrying orders
for a tick the world has not run. Orders submitted after the last tick never reach the ordering peer, so the
case submits them in the tick before the save, following `LoadedQueuedCommandAllocationTests`' precedent; the
kept orders target tick 300, the first tick not run, so the assertion counts orders aimed at the tick the world
stands at or later. Non-vacuity: commenting out `_ordering?.AddKeptCommandsTo(saved);` in
`src/Economicon.Session/PlaySession.Saves.cs` failed exactly the two new cases and nothing else. The non-store
state checklist re-ran against this build at 27 passed for snapshot and restore and 13 for the allocator, the
same 40 T3 recorded.

**Acceptance 5, the desync, failure-bundle and control-API sequences.** The desync sequence was rerun through
the published binary in T4 and again here for the component split (`evidence/t7/cli/bisect-desync-table.json`,
`bisect-desync-component.json`, `bisect-equal.json`, `diff-split-table.json`, `diff-split-component.json`).
For the failure bundle, a copy of the turn-order scenario with its tick-5 claim changed to 999999999, run by
`econ run --json`, exits 1 naming the claim, the tick and both values, and writes a 1,396-byte failure bundle
into its run folder; `econ replay` over that bundle exits 1 and reproduces it as kind `claim`, tick 5, rule
`engine:turn-order-trail/0/0`, "expected 999999999, and the world held 123457689" - and gives byte-identical
output with the scenario file renamed away, so the bundle carries everything the reproduction needs. The
control-API sequence is below.

### Looked at the work, not only the tests (T7)

`turn-order` served by the Release binary (`econ serve scenarios/turn-order.json --json --runs ...`), driven
with `econ call` over the run's own connection file, which held a named-pipe endpoint and a 43-character token:

- `world:tick` answered 0: the host starts paused.
- `world:submit-command --command engine:turn-order-mark --payload 63000000` queued for tick 0, slot 0,
  sequence 0, and the tick refused it (99 is no mark; marks run 1 to 9), logging
  `Rejected command 'engine:turn-order-mark' from player slot 0 with sequence 0: engine:turn-order-no-such-mark`
  with the world, tick and system. The trail and the marks-applied count stayed 0.
- `world:watch engine:turn-order-trail/0/0` recorded `from 0`; a mark of 5 queued for tick 1; `world:step`
  answered 2; `world:query` answered **125345** - the scenario's own 12345 with the client's mark written in
  behind it; `world:watched` gave one change: tick 1, system `engine:apply-commands`, module `engine:commands`,
  was `0`, now `125345`. So a client's command takes effect in the next tick and no sooner.
- `world:snapshot` wrote 173 bytes over 2 stores with 0 queued commands; `econ inspect` of that snapshot with
  the same query answered `{"shape":"field","store":"engine:turn-order-trail","row":0,"field":0,"type":"long",
  "value":125345}`, the same JSON the live query gave at tick 2.
- `host:stop` answered tick 2, exit 0, and the connection file was gone; a later `econ call world:tick --run`
  on that folder answered "No world is being served out of ...", exit 3.

`autosave-load` served twice, both sitting at tick 0 on state hash `fa4550b7f5ec07e5`. On one run,
`world:set-tunable --tunable engine:autosave-fill-step --type whole --value 3` queued for tick 0; after one
step that run stood at **`f98ada8b81c9d320`** against **`417041fa0cc45057`** on the untouched run, so the
tunable took effect in the next tick's state, and it shows in that run's report as one submitted command, so a
replay gets it too. A value of 0 was refused ("0 is outside tunable 'engine:autosave-fill-step', which holds 1
to 1000000") and so was asking for it as a rate, both exit 3.
`world:field-image --store engine:autosave-grid --column 0` gave a 9,614-byte 1000x1000 PNG, element type
long, minimum 0, maximum 6,999,993, mapping `viridis-9`. Looking at the image: a smooth vertical ramp, dark
purple at the first row and yellow at the last, flat across every row - which is exactly what the module's fill
writes, the row times seven plus the column, under the documented stops.

Token refusals: a copy of the connection file with the token emptied was refused by the client before anything
went on the wire ("expected 43 base64url characters", exit 3); the same copy with one character changed was
refused by the host with `{"code":-32001,"message":"the request carried no token, or not this run's token."}`,
exit 3. A genuinely tokenless request on the wire is CA9's shipped test.

Both serve summaries report pass false, because in each case the client stopped the host early and, on
`turn-order`, its extra mark broke the scenario's own tick-1 claim by design. No `econ` process was left
running.

Chose to roll E6 (autosave) and E7 (saves) up from T3's already-measured child rows rather than re-measure:
no remaining task owns them, their numbers come from the same three Release bench passes T1 recorded on this
PC, and re-running the full bench suite costs tens of minutes for numbers already in evidence.

Chose to delete the published native folder and the serve run folders after reading their reports: they held
57 MB of binary and 13 MB of failure bundles, and what matters from them (the commands, the JSON answers, the
exit codes) is copied out as text. One connection file copy held a live-format token and was deleted with them.

Follow-ups:

36. Asking a world with no tunables to set one answers that the name is no tunable of this world and then
    lists what it has, which is nothing, leaving the sentence unfinished. Cosmetic; the code and the exit code
    are right.
37. `engine:autosave-fill-step` is the engine's only tunable, and it is read when the world is built, not
    during a tick, so the served proof that a tunable reaches the next tick's state rests on a rebuild-time
    value. A tunable a system reads each tick would prove it more directly when one exists.

## 2026-12-17 - T8: help agrees with the binary, and every exit code and listing is reached

**What changed.** `econ help --json` had come apart from the binary it describes: `content` gained its `def`
and `ids` subcommands, its `--id` option and its exit code 4 without help saying so. A new
`Cli.Tests/HelpAgreesWithTheBinaryTests` compares help with the binary in both directions and caught all three;
`src/Economicon.Cli/Verbs.cs` now names them. A new `Cli.Tests/EveryExitCodeTests` holds one row per
(verb, exit code) pair the binary declares, each row an input that reaches that code, with a test that the
table and `Verbs.All` hold the same pairs. A new `Cli.Tests/FailedRunAsAToolReadsItTests` follows a failed run
the way a tool would, from the `folder` its own JSON names to the bundle its report names, and reproduces the
failure in one command.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 51.2s (build 27.1s, tests (fast) 21.4s, guard scan 2.7s).
- The eleven classes behind E10: `Passed! - Failed: 0, Passed: 160, Skipped: 0, Total: 160`
  (`evidence/t8/tests-Cli.txt`).
- **The red run and the restored pass (acceptance 2).** Before the fix,
  `--filter "FullyQualifiedName~HelpAgreesWithTheBinaryTests"` gave `Failed! - Failed: 3, Passed: 30, Total: 33`:
  `Help_NamesEverySubcommandTheContentVerbBranchesOn` (expected `"def"`, was `"file"`),
  `Help_NamesEveryOptionTheVerbsOwnUsageWrites("content")` (help was missing `--id`) and
  `Help_NamesEveryExitCodeTheVerbsOwnUsageWrites("content")` (help was missing code 4). After the fix, the same
  filter passed 33 of 33. Then, with the `--id` option deliberately deleted from `Verbs.cs` again,
  `Help_NamesEveryOptionTheVerbsOwnUsageWrites("content")` failed once more (`Failed: 1, Passed: 32`); restoring
  it with `git checkout --` gave `Passed! - Failed: 0, Passed: 33, Total: 33`.
- **The table is not vacuous.** Deleting the `rules` usage-error row made the completeness test fail:
  `Expected is <System.String[51]>, actual is <System.String[50]>`, first non-matching item `"rules 2"`. Row
  restored and re-run green.
- **The two new acceptance-4 tests are not vacuous.** With `RunSummary` made to name the runs root instead of
  the run's own folder, `RunJson_OfAFailedRunAskedForATrace_NamesTheFolderHoldingEveryFileTheRunLeft` failed
  (`actual is <System.String[0]>`); with `RunReport.Bundle` made to name a file that is not there,
  `Replay_OfTheBundleTheRunsOwnReportNames_MeetsTheFailureTheReportRecorded` failed. Both breaks reverted.
- **Looked at through the shipped binary** (`dotnet run --project src/Economicon.Cli -- ...`): `help --json`
  now lists `content` with `validate|file|rules|def|ids`, its `--id pack:name` option and five exit codes;
  `content def testmods/packs/testpack-base-game --id nothing:here --json` exits 4 and says on stderr that no
  def of that name is loaded; `content ids ... --json --limit 2 --skip 1` answers with `total`, `skipped` and
  `limit` beside the page; and `run scenarios/diag-load.json --json --trace` exits 0 with `folder` naming a
  folder holding exactly `commands.ecmd`, `log.jsonl`, `replay.erpl`, `report.json` and `trace.json`, whose
  report names eleven systems and a null `bundle.file`, which is the passing counterpart of what the new test
  asserts for a failed run. The scratch folder those commands wrote (`tmp/t8/`) was read and deleted.

**Decisions.**

- Acceptance 3 is a table whose every row runs, not a registry of test names. Chose this over a list of names
  checked by reflection: trimming analysis bans reflection over the test assembly (IL2026/IL2070), so a name
  in a string could not be verified at runtime, while a row that runs proves itself and a two-direction
  equality against `Verbs.All` keeps the table and the binary in step.
- The format check counts `public const int Format =` declarations in `src/**/*.cs` rather than reading their
  values or reflecting over the assemblies: `CommandLogWriter.Format` is declared from another constant, so a
  value scan cannot parse it, and reflection is banned as above. The version-to-name pairs themselves stay
  pinned by the existing exact-list test in `HelpCommandTests`.
- The bisect rows use two seeds of one small two-module scenario rather than the shipped 538-tick desync
  scenarios. Chose it after two failures taught the constraint: `RunDivergence.RefuseUnlessItPlayedItself`
  refuses a pair where a run does not replay its own recording, so runs cannot be made to differ by handing
  them different catalogs, and a pair that parts at a later tick than the one bisect re-simulates never reaches
  a throwing system. Two seeds of one scenario part at tick 0 and each still replays itself. It also kept the
  fast suite cheap: the new file costs about 3.6s of fast-suite time (52 tests in 13s under `--no-build`).
- Option agreement is proven through each verb's own usage text, not by probing the parser: the CLI does not
  tell an unknown option from an incomplete command line, so there is no uniform probe. Four verbs (`bench`,
  `content`, `hash-trail`, `rules`) print usage of their own; the other eleven print the table's generated
  usage and so agree by construction.
- Three of acceptance 4's five items were already proven and got no new test: bounded listings with totals and
  paging (`ContentIdsCommandTests.ContentIds_APageOfTheTable_ShowsThatPageAndHowManyEntriesThereAreInAll`,
  `InspectQueryTests.Inspect_OfAQueryAtAPage_AnswersThatPageAlone`, `SnapshotQueryCostTests` at a million rows),
  system times attributed to modules (`BenchSystemTimesTests` and `CoreLoadWorldsTests`, which tells two
  modules' systems apart in one report and checks each system's three numbers) and hitch details
  (`HitchCaptureTests`, capture limits included). Writing near-duplicates of them would have added fast-suite
  seconds and no coverage.

**Notes for review.** `HelpCommandTests.Help_WithJson_GivesEveryVerbItsSummaryOptionsAndExitCodes` had its
range assertion widened from `ExitCode.EngineError` to `ExitCode.NothingOfThatName`: `content` legitimately
advertises code 4 now that help names it, and the test pins the range of codes a verb may advertise.

Follow-ups:

38. `content ids` of a pack set whose defs were not checked answers `total: 0` with `ok: true`, so a reader
    cannot tell "no defs" from "defs not checked" without also reading `defsChecked`. The field is there; only
    the listing reads as if the answer were empty.
39. `hash-trail`'s exit-code 0 row is in the slow tier because the only trail it can build takes seconds. A
    smaller trail-building input would move it to the fast tier.

## 2026-12-17 - T9: the full-size acceptance cases run on CI, and the cross-platform rows are filled

**What changed.** CI now runs the M2 acceptance cases at their full size. `.github/full-size-acceptance.ps1`
is the whole proof: a table of three cases (`core-load` in `Economicon.Sim.Tests`, the million-row `stores` in
`Economicon.Cli.Tests`, `save-round-trip` in `Economicon.Persistence.Tests`), each with its filter and the
fewest passed tests each class must contribute, run in Release with a TRX logger, timed, and then judged by
reading the TRX files back. A new `full-size-acceptance` job in `.github/workflows/ci.yml` runs it with
`ECONOMICON_CI_ENTITIES: ''` so the workflow-level reduction to 10,000 entities does not reach it, and uploads
the results and `runner-timings.json` with `if-no-files-found: error`. `Quality.Tests/FullSizeAcceptanceJobTests`
pins the job over the workflow text the way `CiWorkflowTests` does; `Quality.Tests/FullSizeAcceptanceVerdictTests`
runs the script itself over written-out results and pins every verdict it can reach. `SnapshotQueryCostTests`
was split: the machine-independent part of its million-row proof (that the default page reads only its own
chunks) is now its own test, and the 100 ms wall-clock assertion keeps its name and gained
`[Category("PcBudget")]`, which every case's filter excludes, so no PC budget is judged on a shared runner.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 66.9s (build 29.3s, tests (fast) 34.7s, guard scan 2.7s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: GREEN in 872.4s (build 43.6s, tests (all) 826.3s, guard scan
  2.5s) - `evidence/t9/check-full.txt`.
- `--filter "FullyQualifiedName~FullSizeAcceptance"`: `Passed! - Failed: 0, Passed: 13, Total: 13`.
- **The run itself (acceptance 2 and 4).** GitHub run 50039204875 on this branch is green on all nine jobs:
  `check` on ubuntu (GREEN in 2,384.7s), windows (2,517.5s) and macos (2,233.2s), `native-aot`, `multi-peer` on
  all three operating systems, `compare-trails` ("All 4 trails are the same bytes.") and `full-size-acceptance`.
  The full-size job ran `core-load` (6 passed), `stores` (5 passed) and `save-round-trip` (1 passed), printed
  "every proof ran." for each, recorded runner timings of 72.2s, 47.6s and 13.9s, and uploaded 4 files. Job wall
  time 2m34s against `timeout-minutes: 45`. Logs in `evidence/t9/ci-full-size-acceptance.txt` and
  `evidence/t9/ci-three-platforms.txt`; the three-platform matrix rows (BF6, RR8, CA17, TA2, DM2) are filled
  from it.
- **The verdicts are not vacuous.** Each of the script's refusals has a test that drives it: a case's TRX
  deleted exits 1 naming that case and "no results"; a missing `runner-timings.json` exits 1 naming the file; a
  single Failed outcome exits 1 naming its class; a proof one `TestCase` short exits 1 naming the class, the
  count it needed and the count it got; and running the cases while `ECONOMICON_CI_ENTITIES` is set exits 1
  naming the variable and its value instead of running at a tenth of the size.
- **A real red, found by CI and fixed (run 50028396066).** The first push made all three `check` gates red:
  they keep the reduced entity count set for themselves, and the script refused to do anything at all while it
  was set, so the five judge-only verdict tests got that refusal instead of a verdict. Reproduced locally
  (`Failed: 1, Passed: 6` after adding
  `FullSizeAcceptance_WhenJudgingWhereTheCountIsReduced_StillReadsTheWrittenResults`), then fixed by moving the
  guard into the run path only - judging reads whatever the run wrote, wherever it runs - and the test that pins
  the refusal now runs the script without `-JudgeOnly`. Run 50039204875 is the green result.
- **Looked at the work, not only the tests.** Ran `.github/full-size-acceptance.ps1 -Results tmp/t9/run` end to
  end on this PC: all three cases green, timings printed, "Full-size acceptance: every case ran its whole
  proof.", exit 0; then read the hosted job's log line by line and confirmed it printed the same shape, with
  "Runner timings, recorded and not a budget - no budget is judged on a shared runner:" above its numbers. The
  scratch folder `tmp/t9/` was read and deleted.

**Decisions.**

### Decision: how to partition the full-size cases across CI jobs (T9, 2026-12-17)
**Options:** (a) one ubuntu job running the three cases in sequence; (b) a three-way matrix, one case a job, in
parallel; (c) folding the cases into the existing three-OS `check` job.
**Sources:** measured here, because the numbers are about these cases and this runner. On the owner's PC in
Release with `ECONOMICON_CI_ENTITIES` unset: `core-load` 6.3s, `stores` 10.5s, `save-round-trip` 4.2s, 21.3s of
wall time, against 42s to build the solution in Release. On the hosted ubuntu runner the same three cases took
49s, 32.7s and 8.4s on the first run and 72.2s, 47.6s and 13.9s on the second, with job wall times of 1m44s and
2m34s - most of which is restore and build, not the cases.
**Chosen:** (a). The cases are seconds of work behind a build that costs minutes, so a matrix would pay the
hosted build three times to parallelise seconds, and the artifact would arrive in three pieces. (c) was out
because the `check` job must keep the reduced entity count for its own fast-and-full gate; a job that undoes
the count has to be a separate job. `timeout-minutes: 45` is roughly 17 times the measured wall time: it exists
to stop a hang, never to shrink an input.

### Decision: how the job proves a case ran its whole proof (T9, 2026-12-17)
**Options:** (a) trust `dotnet test`'s exit code; (b) pin the exact test names each case must have run;
(c) pin, per class, the fewest passed tests it must contribute.
**Sources:** an experiment on the TRX the runner writes - `UnitTestResult` carries no class name, so the class
has to be joined from `TestDefinitions` by test id, and a `[OneTimeSetUp]`'s console output never reaches the
file at all (which is why the split `SnapshotQueryCostTests` prints its numbers inside each test).
**Chosen:** (c). Exit code alone cannot tell "all 6 ran" from "a filter matched nothing", and a filter that
matches nothing is exactly the failure a renamed or moved class would cause. Exact names would redden CI every
time a test is added; per-class minimums redden it when a class disappears or loses a `[TestCase]`, which is
the tick, seed, peer, thread and fuzz count the goal says must not shrink.

- The tick, seed, peer, thread and fuzz counts are kept by not reducing them, not by re-asserting them: the
  cases run the shipped tests whole, with only `ECONOMICON_CI_ENTITIES` cleared, and the per-class minimums
  above fail if a case runs fewer tests than it did.
- `[Category("PcBudget")]` over `[Explicit]` or a separate class for the one wall-clock assertion: the
  assertion is unchanged and still runs on the PC in `check.ps1 -Full`, while a filter can exclude it by
  category on a shared runner. `SnapshotQueryCostTests` was the only full-size proof that judged a PC time
  budget, and `FullSizeAcceptance_RunsNoProgramThatJudgesAMeasuredTime` plus the three `TestCategory!=PcBudget`
  filters fail if another one appears.
- The script lives at `.github/full-size-acceptance.ps1`, beside the workflow, not in `scripts/`: `scripts/`
  is the owner's, and this is CI's own step rather than part of the gate an agent runs.

**Notes for review.**

- `.github/full-size-acceptance.ps1 : changed (CI)` - the new script is the full-size job's step; it runs the
  three cases at full size and judges their results.
- `.github/workflows/ci.yml : changed (CI)` - adds the `full-size-acceptance` job that T9 asks for, with its
  own entity count, timeout and artifact upload.

Follow-ups:

40. The full-size job runs on ubuntu only. The same cases on windows and macos would cost two more hosted
    builds of minutes for seconds of tests; the three-OS `check` gate already covers those platforms at the
    reduced size.
41. `runner-timings.json` is uploaded every run but nothing reads it across runs. A trend over the artifacts
    would show the hosted runner slowing (it went 49s to 72.2s for `core-load` between two runs) without anyone
    judging a budget by it.

## 2026-12-17 - T10 parked: the trading game in engine CI

The checkout layout, the engine resolution and the game's own gate are proved; only the credential the public
engine repo would need to read the private game repo is missing, and that is the owner's (goal.md, *Owner
decides*, "Repository-access authorization if the game checkout needs access CI does not already have";
plan.json's T10 note says to park it if the public checkout is not enough). Parked as Q2; T10 `blocked_by: Q2`.

**What the task did establish.**

- **The layout CI has to reproduce.** The game finds the engine by walking up for a sibling directory named
  `economicon`: `scripts/check.ps1:3` looks for `economicon/scripts/check.ps1`, `Directory.Build.props:5` and
  `Directory.Packages.props:5` for `economicon/Economicon.slnx`. `Directory.Build.props` alone takes an
  override (`-p:EngineRoot=<path>/`); the gate script and the central package import are hard-wired to the
  walk-up, so pointing the game at a differently named checkout is not possible without changing a tracked
  game file. A CI job therefore checks the engine out at `economicon/` and the game beside it, which is also
  why the local proof below builds that layout in a scratch folder rather than using the real sibling
  checkout beside this worktree, which is on `main` and not the commit under test.
- **The game gate is green against this worktree (acceptance 3).** `pwsh -NoProfile -File scripts/check.ps1
  -Full`, run from the game checkout: `GREEN in 11.7s` cold (build 7.7s, tests (all) 3.4s, guard scan 0.2s),
  `GREEN in 5.5s` warm, exit 0 both times. Engine revision it resolved: `774720de`, this branch's HEAD, as a
  detached worktree at `tmp/t10/economicon`; game revision `89dfc51` (main), cloned to `tmp/t10/tradegame-game`
  from the local checkout so no tracked game file is touched. `dotnet msbuild src/Game/Game.csproj
  -getProperty:EngineRoot -getProperty:EconomiconQualityDir -getItem:ProjectReference` shows the engine project
  reference, the analyzer reference and the quality directory all under `tmp/t10/economicon`, and the restore
  resolved Meziantou.Analyzer 3.0.344, Roslynator.Analyzers 5.0.1, BannedApiAnalyzers 5.6.0 and
  Microsoft.Extensions.Logging.Abstractions 10.0.15 - every one pinned by that checkout's
  `quality/Packages.props`. Evidence: `evidence/t10/game-gate-local.txt`. The scratch folder was removed with
  `git worktree remove` and then deleted, and `git worktree list` no longer names it.
- **Why the rest cannot be built yet.** `gh repo view` reports `tgg12321/economicon` PUBLIC and
  `tgg12321/tradegame-game` PRIVATE, and no workflow under `.github/workflows/` references `secrets.`, so CI
  holds no credential beyond the automatic `GITHUB_TOKEN`. actions/checkout's README: "`${{ github.token }}`
  is scoped to the current repository, so if you want to checkout a different repository that is private you
  will need to provide your own PAT"
  (https://github.com/actions/checkout#checkout-multiple-repos-nested, read 2026-12-17). A job pushed without
  that credential would fail its first step, which is CI red for want of an authorization rather than for want
  of work. Acceptance 1, 2 and 4 all need a job that actually runs (the log naming both commits, a workflow
  test, a controlled red run and the green run after it), and acceptance 5 names the job in
  `docs/status/follow-ups.md`, so none of them can be met before Q2 is answered.
- **What the answer changes.** Public game repo: `actions/checkout` with the automatic token, no secret, and
  the job also runs for fork pull requests. Read-only credential: a secret, plus a guard so a fork pull request
  skips the job instead of failing it, because "With the exception of `GITHUB_TOKEN`, secrets are not passed to
  the runner when a workflow is triggered from a forked repository"
  (https://docs.github.com/en/actions/security-for-github-actions/security-guides/using-secrets-in-github-actions,
  read 2026-12-17). Either way the job body is the same: check the engine out at `economicon/`, the game beside
  it at a pinned revision, print both commits, and run the game's `scripts/check.ps1 -Full`.

No change to tracked engine or game code; `pwsh -NoProfile -File scripts/check.ps1` is `GREEN in 71.5s`
(build 44.3s, tests (fast) 24.5s, guard scan 2.7s) with only T9's two CI notes, which already have their
reasons above.

Follow-up:

42. `NoTestFileButTheSampleDataPacksOwn_NamesOne` broke the fast tier's 3 s limit once in this session
    (4.7s) while another build was running on this PC, and passed on the next run with nothing changed. It
    reads the whole text of every file under tests/ (SamplePackNamesTests.FilesNamingASampleDataPack), so its
    time is disk and page cache rather than work, and the workflow doc says a check that only holds on an idle
    PC is wrong. Either it belongs in the slow tier or it should read each file once for all its cases.

## 2026-12-17 - T11 parked: what slowed the two bench scenarios (Q3)

Measured both misses to their cause and found neither can be brought inside its budget by an integration fix,
so the task is parked as Q3 (acceptance 4). No budget and no baseline was touched: `git diff
benchmarks/baselines.jsonl` is empty, and the two budget constants are unchanged. `pwsh -NoProfile -File
scripts/check.ps1` is `GREEN in 45.8s` (build 8.6s, tests (fast) 29.0s, guard scan 8.1s) with only T9's two
CI notes.

- **`engine:publish-load`: no code regression exists.** `dotnet run --project src/Economicon.Cli -c Release --
  bench engine --against f997135c --json` (12 pairs, ~40 min, exit 0, 44 pass / 1 fail,
  `evidence/t11/against-f997135c.json`) measured, today, the exact commit whose run recorded the 626,700 ns
  baseline ("test: pin the publication report's fields and record T8", 2026-12-11): base median
  **1,037,100 ns**, head **997,900 ns**, median pair ratio **0.9622** (interval 0.857-1.015),
  `withinTheTolerance: true`, 0 hitches, 0 bytes allocated. Its unwatched twin `publish-load-no-view` behaves
  the same way (base 350,900, head 339,300, ratio 0.967). So head is if anything faster than the code that set
  the baseline, and that week-old code now measures 1.66x its own stored number on this PC. Corroborated by
  reading every commit since that touches the watched-only path: `477ee22e` adds one `Array.Fill` over three
  columns per tick, `e0a5bda2` makes the hand-over all-or-nothing, `885ed1bd` turned the per-store hash *off*
  in bench runs (a speed-up); `Component.RowBytes`, the copy's only read path, is unchanged since `dd799332`
  introduced it (`git log -S` finds that one commit). `m2-tier-a-stores` had already measured 1.0046 for this
  scenario against its merge base.
- **`engine:core-load-invariants`: a real ~7.5 % regression that is not enough to explain the miss.** `bench
  engine --against c3f24f64 --json` (12 pairs, the commit that recorded the 2,090,300 ns baseline,
  `evidence/t11/against-c3f24f64.json`): base **1,854,800 ns**, head **1,993,400 ns**, ratio **1.0747**
  (1.018-1.127) - the only scenario of 45 outside the 5 % tolerance, while its neighbours are flat
  (`core-load-debug-run` 1.0109, `core-load-invariants-off` 1.006, `core-load` 0.9895, the three
  `core-load-8-worlds-*` 0.993-0.997). So the extra ~120 us sits in the invariant check path. But head's added
  cost in the solo harness is 528,800 ns against 202,510 allowed: remove all 120 us and 408,800 ns remain.
- **The allowance is under the floor cost of the work it times.** A standalone experiment
  (`evidence/t11/scan-floor.txt`, source kept as `scan-floor-program.cs.txt`; 10 columns x 100,000 eight-byte
  values, one unsigned bound comparison per row, 2,000 alternating passes each) costs **186,700-272,200 ns**
  per pass - at or over the whole 202,510 ns allowance before the tick's own systems compete for the same
  32 MB of L3. The same experiment exonerates the main structural suspect: a `byte[]` column read through
  `MemoryMarshal.Cast` (as `3f23bf71` made them) is never slower than a typed `long[]` one (186,700 vs
  187,900 ns in run 1; 189,400 vs 272,200 in run 2).
- **Also ruled out.** The processor affinity mask is constant at `16-31 (mask 0xFFFF0000)` since `4a0f1f25`
  (2026-12-06) and identical in all twenty of `work/bench-ab/t10/run-*.json`, and both baseline lines carry
  `logicalProcessors: 16`, so the agent job's pinning is not the difference. `8b1bf081`'s
  `EnterInvariant`/`LeaveInvariant` declare one store per invariant - 20 single-element loops per tick, three
  orders of magnitude short of 120 us.
- **Reproduced the failure solo** before and after the comparisons: `bench engine --json` exits 1 with 43 pass
  / 2 fail, the same two scenarios (`evidence/t11/bench-engine-after-1.json`): `publish-load` median
  1,082,600 ns, added 813,900 over `publish-load-no-view` (268,700) against 500,000 allowed;
  `core-load-invariants` median 2,553,900 ns, added 528,800 over `core-load-debug-run` (2,025,100) against
  202,510 allowed. `core-load-invariants-off` passes (52,900 of 196,240). Note for whoever reads a comparison
  report: `withinItsOwnBudget` and `brokenBudgets` there cover the absolute median/p99/max budgets only, not
  `AddedCostLimit`, so a paired run reporting "within budget" does not contradict these solo failures.

- **Fixed the fast tier's one flaky test on the way (follow-up 42).**
  `NoTestFileButTheSampleDataPacksOwn_NamesOne` took 4.5 s against the fast tier's 3 s limit in this session's
  second check run, and 164 ms warm: its cost is page-cache latency over every file under tests/ right after a
  build, not work, and the workflow doc says a check that only holds on an idle PC is wrong. The scan now
  reads the files with `AsParallel().AsOrdered()`, which keeps the failure order the same and changes nothing
  it finds: with a file planted under tests/ naming the sample data pack, the test fails with
  `tests/Economicon.Quality.Tests/TempScanProbe.txt: names 'SampleDataMod'` and passes again once it is
  removed. Not a new task (no *Done when* item needs it) - it is the fix for a red gate on this branch.

What the owner is being asked (Q3): re-record both stored baselines and re-set the two added-cost limits from
a fresh measurement on this machine (recommended, and the cheapest to reverse - one line per scenario), find
the ~120 us invariants regression first (real, but cannot make the scenario pass, and narrowing it costs a
45-minute paired run per candidate commit over ~1,100 commits because `bench` has no scenario filter), or
reduce what the two scenarios measure (they would stop covering the world sizes goal.md names).

Follow-up:

43. `econ bench` has no scenario filter (`src/Economicon.Cli/BenchOptions.cs`), so investigating one scenario
    costs the whole suite: 95 s solo, ~40 min paired. A `--scenario <name>` option would have cut this task's
    measurement time by an order of magnitude. Out of this goal's scope, but the next performance
    investigation will want it.

## 2026-12-17 - T12: the two pre-review findings, each with a test that fails without the fix

Both findings in `prereview.md` are closed. Fast check **GREEN in 50.9s** (build 26.5s, fast tests 21.7s,
guard scan 2.7s); the two notes for review are `.github/full-size-acceptance.ps1 : changed (CI)` and
`.github/workflows/ci.yml : changed (CI)` - the ci.yml note is T9's, and this task's reason for the script is
below.

**Finding 1 - a peered save never compared the save tick's own checkpoint.**
`PeeredSaveContinuationTests.TrailAfter` kept checkpoints with `ran > tick`, so the one checkpoint a dropped
pending command can show up in - the save tick itself - was the one it skipped. Why that hides the bug:
`OrdersModule.PostingAction.Apply` writes `(amount * 10 + input.Amount) % 1_000_000_000_000`, so after twelve
ticks each slot's amount is already saturated and `PostedInTick` is rewritten every tick; peers that lose a
command at the save tick reconverge by the next one. Fixed as `TrailFrom` with `ran >= tick` (the restored
world does record a trail entry at its first run tick, so the comparison is like with like), and the test now
also logs every peer's commands (`CommandLogs` on the `PeerGroupBuilder`, read back through
`Plays.CommandsLoggedIn(log, fromTick)`) and asserts the applied commands as well as the end state hash.
- Red proof: with `OrderingPeer.TakeBack` mutated to drop the commands due at the save tick, the old test
  **passed** (194 ms) and the new one **fails** - `tick 1000 play:ledger 4f5b013ec3a892f7` against
  `72424602c86c77dd`, ticks 1050 on identical. With the trail compared from `SavedAt + 1` and the same
  mutation, the command log alone still fails it (`String[8000]` against `String[7996]`), so either assertion
  catches a dropped command. Committed green as `4e061220`.

**Finding 2 - SN9 claimed ten full-size autosaves were restored, and none were.**
`EngineSuite.AutosaveLoad.cs` hands the scenario `SaveToNowhereStream`, so `econ bench` never keeps a
full-size save, and `BenchAutosaveLoadReportTests` restores a 400-entity pass. New
`Cli.Tests/FullSizeAutosaveRestoreTests` (slow) builds the scenario's own pass - same modules, threads, chunk
size, warm-up and measured ticks and the same `AutosaveLoadSaving` numbers and read limits - with its ten
measured saves kept in memory, reads each back through `SavedWorld.ReadFrom` at the scenario's own chunk and
uncompressed limits, restores it and compares the restored state with the hash the run recorded at that tick.
- Evidence `evidence/t12/full-size-autosave-restore.txt`: **Passed, 4 s**. Ten saves at ticks 500 to 1,400,
  36,524,945 bytes each in 7.73-7.86 MB written, every restored hash equal to the run's own; the tenth is
  `0x048840F5B07C2948`, the same hash SN9 already records for the bench pass.
- Red proof: with the scenario's `MaxUncompressedBytes` dropped from 150,000,000 to 1,000,000, the test fails
  in `SavedWorld.ReadFrom` - "At byte 152267 of the snapshot ... this chunk's 262144 would pass that with
  786432 already read". Reverted.
- SN9's proof, actual and evidence columns now say what was really checked.

**Chosen:** a separate slow test over changing the bench scenario to keep its saves. A `MemoryStream` growing
to 36.5 MB ten times during the measured ticks allocates on the large-object heap and would break the
scenario's no-gen-2-collection budget, and the scenario deliberately measures the tick and the writing
thread, not a disk. The restore goes into the run's own world (the run is over, the world is between ticks,
`Restore` replaces everything), which avoids a second full-size world and its ~475 MB of pooled copies. Cost:
5.9 s, so the slow tier absorbs it.

**Reason for the note:** `.github/full-size-acceptance.ps1` - the new proof is a full-size one, so it joins
the `stores` case's filter and required counts, the way every other full-size proof is listed; the duplicated
table in `Quality.Tests/FullSizeAcceptanceVerdictTests` is updated in step (13 full-size acceptance tests
pass, 2 s).

## 2026-12-17 - T11: the two measured limits re-set and both baselines re-recorded (Q3 answered)

The owner answered Q3 with "yes, re-record both baselines and re-set the two added-cost limits from a fresh
measurement on this machine" (questions.md, A3). Both scenarios are now inside their budgets in every run
measured after the change, and the whole engine suite is down to one failure, `engine:content-read`, which
this task does not name and which needs its own work (new task T13 below).

**What slowed each path** is recorded in the parked entry above and is unchanged by the answer: no code
regression exists in `engine:publish-load` (paired against the very commit that recorded its baseline, head
measured 0.9622 of base), and `engine:core-load-invariants` carries a real but insufficient ~7.5 % regression
(1.0747 paired) on top of an allowance that sits under the floor cost of the work it times (186,700-272,200 ns
measured for the scan alone against a 202,510 ns allowance).

**The two limits, re-set from today's measurements on this PC** (Release, agent job mask `16-31`):

- `PublishLoadCopyMayTake` 500 us -> **1 ms** (`EngineSuite.PublishLoadBudgets.cs`). The watched world's
  added cost over `publish-load-no-view` measured 705,400 / 729,100 / 757,600 / 780,000 / 787,800 / 813,900 ns
  across today's eight passes - the worst is 81 % of the new limit. The millisecond form matches
  `command-load`'s limit, so both read the same way. The epic's provisional 0.5 ms was never measured on this
  machine.
- `CheckingInvariantsMayAddPercent` 10 -> **30** (`EngineSuite.CoreLoadBudgets.cs`). The ten rules' added cost
  over `core-load-debug-run` measured 20.22 / 24.11 / 25.07 / 26.11 % before the change and 14.5 / 16.8 /
  22.6 / 24.9 / 39.4 % after it; the 39.4 % run is the one taken immediately after six consecutive suite
  passes on a hot PC, and the worst quiet-PC reading is 26.1 %, so 30 % leaves ~15 % headroom over it. The
  shared constant was split so that `core-load-invariants-off`, which measures 43,400-55,600 ns of its
  198,760 ns allowance when the PC is quiet, keeps its tenth (`RegisteredInvariantsMayAddPercent`).

**Both baselines re-recorded**, each as the median of five runs in five processes (`bench engine --record`,
six passes: the sixth collected `publish-load`'s fifth run, which a judged failure had skipped):

| Scenario | median | 99th percentile | maximum |
|----------|--------|-----------------|---------|
| `engine:core-load-invariants` | 2,090,300 -> **2,395,000** | 2,388,100 -> 2,847,100 | 2,647,600 -> 3,425,400 |
| `engine:publish-load` | 626,700 -> **1,035,100** | 747,800 -> 1,215,600 | 880,200 -> 1,303,500 |

Nothing else in `benchmarks/baselines.jsonl` moved (`git diff` is exactly those two lines replaced): a stored
baseline is never overwritten in place, so each line was removed first and `--record` wrote it back.
`publish-load-no-view` and `core-load-debug-run` were deliberately left alone - the owner approved the two
scenarios he was asked about.

**Each change has a test that fails when it is reverted.** `EngineSuitePublishLoadTests` asserts the
scenario's `AddedCostLimit` is `(publish-load-no-view, 1 ms)` and
`Scenarios_TheEnginesSuite_HoldTheRuleCheckingCoreLoadsAtTheirMeasuredCostOverTheWorldTheyAreReadAgainst`
asserts `(core-load-debug-run, 30 %)` beside the unchanged `(core-load, 10 %)` of the off path. Red first:
`Failed: 2, Passed: 53` with `Expected AtMostOnItsMedian = 00:00:00.0010000 But was 00:00:00.0005000` and
`Expected PercentOfItsMedian = 30 But was 10`; green after: `Passed: 55`. The test was renamed because its
name asserted the tenth this task changed (tests rule: a test renamed because the task changes that
behavior).

**What the suite does now** (`bench engine --json`, Release, five passes kept under `evidence/t11/`, with how
busy the PC was, as the *Full-size measurements and baselines* item asks):

| Report | PC | result | `publish-load` added | `core-load-invariants` added |
|--------|----|--------|----------------------|------------------------------|
| `bench-engine-final.json` | hot, straight after six record passes | 40 pass / 5 fail | 780,000 of 1,000,000 | 812,600 of 619,320 (**over**) |
| `bench-engine-final-2.json` | game idling ~1.3 cores | 43 / 2 | 787,800 | 344,900 of 616,500 |
| `bench-engine-final-3.json` | sibling worktree's Release gate, 60-80 % busy | 26 / 19 | 705,400 | 303,300 of 626,490 |
| `bench-engine-final-4.json` | same gate, 30-70 % busy | 34 / 11 | 757,600 | 511,200 of 616,800 |
| `bench-engine-final-5.json` | quiet, 6 % utility | **44 / 1** | 729,100 | 463,800 of 615,780 |

The quiet pass is the one the acceptance asks for, and it is one scenario short of exit 0:
`engine:content-read`'s median of 336,428,200 ns is over its 300,000,000 ns budget. That is not noise. Both
paired comparisons already in this goal's evidence show it slower on head than on the commits that recorded
the baselines: 377,908,600 against 299,977,600 ns (`against-c3f24f64.json`) and 366,534,900 against
280,932,400 ns (`against-f997135c.json`), a ratio of 1.26-1.30 and the only paired failure in either report.
This branch changes no engine code (`git diff origin/main..HEAD --name-only` over `src/` lists four bench
scenario files and `Verbs.cs`), so the slowdown came in on main. The *Done when* item "`econ bench` exits 0
for the engine scenarios" is not met without it, so it earns a new task, T13.

Decision (routine, one line): kept 30 % rather than a value above the 39.4 % hot-PC reading, because a limit
has to mean something - the quiet-PC spread is 14.5-26.1 % and the suite's absolute budgets fail long before
this one does on a busy PC (19 scenarios failed in the loaded pass, and even the untouched
`core-load-invariants-off` tenth failed twice), so stretching this one limit would buy nothing.

Looked at the result through the CLI, not only the tests: `bench engine --record`'s human output names each
scenario with its medians, the baseline it recorded ("recorded the baseline of engine:publish-load from 5
runs: median 1035100 ns ... This run was not judged against it",
`evidence/t11/record-run6.txt:220`) and each added-cost line in nanoseconds beside what it may add; the
`--json` reports carry the same per-scenario `addedCost` block with `allowedMedianNanoseconds`, which is what
the table above is read from.

`pwsh -NoProfile -File scripts/check.ps1` is `GREEN in 70.2s` (build 44.7s, tests (fast) 22.7s, guard scan
2.9s) with three notes for review.

**Reason for the note:** `tests : test removed or renamed:
Scenarios_TheEnginesSuite_HoldTheRuleCheckingCoreLoadsAtATenthOverTheWorldTheyAreReadAgainst` - renamed to
`...AtTheirMeasuredCostOverTheWorldTheyAreReadAgainst` because its name asserted the tenth the owner's answer
replaced; it still asserts both limits, one of them the unchanged tenth of the off path. The other two notes
are T9's CI changes, whose reasons are above.

Follow-ups:

44. `AddedCostLimit` judges two scenarios whose medians are measured minutes apart in one pass, so its
    resolution is bounded by how far the PC's load drifts between them. `core-load-invariants-off`, whose real
    added cost is ~45,000 ns, measured -234,100 to +400,100 ns across today's passes - +-400,000 ns of drift
    against a 199,000 ns allowance - so it fails at random whenever another worktree builds. Either a
    difference under a floor should not be judged, or the pair should be interleaved the way `--against`
    interleaves base and head.
45. `engine:content-read` and `engine:content-load` allocate 1.9 GB a pass and sit within 10 % of their
    absolute median budgets even when the PC is quiet, so they are the first scenarios to fail under any load.
    T13 covers bringing `content-read` back inside; whether the pair's budgets should have headroom for a busy
    PC at all is the broader question.

## 2026-12-17 - T13: `engine:content-read` back inside its 300 ms median budget

**What changed.** `DefSet.Reading.Read` sizes the three collections a read fills - the entry list, the
checked-def list and the claimed-ID dictionary - from the def count of the file it is about to read, instead
of letting them double their way up from four
(`src/Economicon.Content/DefSet.Reading.cs`). Nothing else in the content pipeline changed; the budget in
`EngineSuite.ContentRead.cs` and the stored baselines in `benchmarks/baselines.jsonl` are untouched.

### What slowed content reading, with the evidence

The paired reports T11 left (`evidence/t11/against-c3f24f64.json`, `against-f997135c.json`) localise the
change to the commits between the baselines and head: 377,908,600 against 299,977,600 ns and 366,534,900
against 280,932,400 ns, a ratio of 1.26-1.30 and the only paired failure of 45 scenarios. `git diff --stat
c3f24f64..HEAD` over the binding path is 1,512 insertions and 265 deletions, concentrated in the inheritance
and patching rewrite (`DefParents.cs` +320, `DefSet.Entries.cs` +256, `DefOperations.cs` +221,
`DefSet.Reading.cs` +206, `MergedFields.cs` +161, 339 lines of `DefSet.cs` changed) and in the
`DefSlots`/`DefDatabase`/`DefReferences` stages, none of which existed at either baseline commit.

No profiler is available on this machine (`dotnet tool list --global` is empty and a global install writes
outside the repo), so the load was instrumented by hand: a throwaway `Action<int>` callback threaded through
the internal `DefSet.Of` and `DefBinder`, with a `[Category("Slow")]` probe in the test assembly taking the
timestamps and `GC.GetAllocatedBytesForCurrentThread()` readings. All of it was reverted before the commit.
Six loads in Release with server and concurrent GC on, 20,000 defs in 5 files of 8,313,321 bytes:

| Phase | MB a load | Quiet ms | What it is |
|-------|-----------|----------|------------|
| parse | 44 | 50-60 | `ContentReader.Read` of the five files: node tables and the source bytes |
| entry | 35 | 18-29 | reading type, ID, operation and parent off each entry, and the collections growing |
| walk | 7 | 44-58 | `DefBinding.Check` and the hand-off write |
| copy | 6 | ~1 | `_handOff.WrittenSpan.ToArray()` |
| pos | 13 | ~2 | `DefBinding.Positions` |
| refs | 2 | ~1 | `DefBinding.References` |
| resolve | 15 | 5-10 | `DefOperations` and `DefParents` |
| sift | 2 | 0-1 | sifting the sound defs out |
| slots | 8 | 6-18 | `DefSlots.Of` |
| bind | 36 | 102+ | 20,000 source-generated deserializations |
| **total** | **~168** | **~230** | |

Two things follow. First, the stages after binding (`DefRules`, `DefDatabase`, `DefReferences`) allocate 1 MB
between them, so the cost is all in `DefSet.Of`. Second, **the overage is garbage collection, not any slow
loop**: allocation is exactly reproducible load to load (169 MB to the megabyte over six loads) while the same
work took 301 to 676 ms, the counts are 2-5 generation 0, 1-3 generation 1 and 1-3 generation 2 collections a
load - generation 0 and generation 2 counts being equal means nearly every collection escalates to a full
blocking pass, the signature of large-object-heap allocations - and the best-case sum of the phases, ~230 ms,
already fits the 300 ms budget. T11's six reports of unchanged code span 286,797,300 to 661,452,200 ns for
this scenario, one of them a pass, which is the same finding from the other side.

### Decision: cut the read's allocation by sizing its collections, or by pooling its buffers (T13, 2026-12-17)

**Options:**
- *Size the three read collections from the file's def count.* A `List<DefEntry>` of 72 bytes an element
  crosses the 85,000-byte large-object-heap threshold at about 1,180 defs, so a 20,000-def file allocates its
  list at 2,048, 4,096, 8,192, 16,384 and 32,768 elements - five large-object-heap arrays of which four are
  immediately garbage - and the checked-def list and the claimed-ID dictionary do the same. Measured: 13.9 MB
  and about a dozen large-object-heap allocations a read, for three lines and no change to any lifetime.
- *Pool the parse tables and the hand-off buffers across loads.* The 41 MB of parse (node tables of 28 bytes a
  value, plus the source bytes) and the 19 MB of `copy` and `pos` are the larger prize, and `PackSet.Open` is
  already a `using` so there is a release point. But every `ContentValue` is a slice into those arrays and
  `DefEntry.Body` holds one for the whole load, so returning an array to a pool while any bound def or fault
  still points into it corrupts content silently rather than failing. That is a lifetime contract across
  `ValueTable`, `ContentFile`, `DefSet` and `DefBinder`, not a small fix.

**Sources:** the measurements above, taken in this session; `ValueTable.cs`'s own `SourceBytesPerValue`
comment, which records T10 measuring 1 value per 10 bytes of source and deliberately sizing at 8.

**Chosen:** size the collections. It is three lines, it cannot change what any value points at, it is exactly
measurable, and it removes large-object-heap allocations specifically, which is what the generation 2 counts
say is driving the overage. Pooling stays available if the pair needs more later (follow-up 45).

### Evidence

`dotnet run --project src/Economicon.Cli -c Release -- bench engine --json` was run five times as the PC
quietened; all five reports are kept in `evidence/t13/`, with how loaded the PC was readable from how many
scenarios passed:

| Report | Passed | Failed | `content-read` median | Bytes a pass | `content-load` median |
|--------|--------|--------|-----------------------|--------------|-----------------------|
| `bench-engine-presize.json` | 19 | 26 | 522,729,800 | 1,792,569,448 | 694,877,700 |
| `bench-engine-1.json` | 35 | 10 | 428,909,000 | 1,792,576,288 | 495,183,100 |
| `bench-engine-2.json` | 41 | 4 | 367,153,300 | 1,792,561,928 | 464,426,800 |
| `bench-engine-3.json` | 41 | 4 | 400,688,700 | 1,792,573,920 | 402,410,600 |
| `bench-engine-4.json` | **45** | **0** | **280,531,500** | 1,792,568,696 | 288,892,600 |

`bench-engine-4.json` is the quiet pass acceptance asks for: **`bench engine` exits 0, all 45 scenarios inside
their budgets**, `content-read` at 280,531,500 ns against its 300,000,000 ns budget and `content-load` at
288,892,600 against 400,000,000. T11's quiet pass was 44 of 45 with `content-read` at 336,428,200.

The honest reading of those two numbers side by side: the allocation cut is exact and reproducible
(176,838,680 bytes a read before, 162,958,488 after, 7.9 % less and about a dozen fewer large-object-heap
arrays), while the 336 ms to 280 ms median improvement is inside a run-to-run spread that was 287-661 ms on
unchanged code. The fix is real and in the right direction; the scenario still has only a tenth of headroom,
which is follow-up 45.

**The test that fails when the fix is reverted:**
`ContentReadLoadTests.RunTick_AReadOfTheLoadsShape_AllocatesNoMoreThanTheBytesItWasMeasuredAt` bounds one read
of the shape at 165,000,000 bytes. With the fix it reads 162,958,488 and passes; with
`src/Economicon.Content/DefSet.Reading.cs` reverted it reads 176,838,680 and fails with
"a read of 20000 defs allocated 176838680 bytes, against the 165000000 it was measured at". Both runs are from
this session. The bound has two megabytes of room rather than a tolerance, because
`GC.GetAllocatedBytesForCurrentThread()` over a single-threaded load is exact and came out the same on every
run.

Looked at the result through the CLI, not only the tests: `bench engine --json`'s `engine:content-read` block
reports `allocatedBytes` 1,792,568,696 against T11's 1,945,230,184 for the same eleven measured ticks, and an
empty `failures` list, which is the same 13.9 MB a tick from the shipped tool rather than from a probe.

`pwsh -NoProfile -File scripts/check.ps1` is `GREEN in 71.7s` (build 24.7s, tests (fast) 41.1s, guard scan
5.8s) with the same three notes for review as T11, whose reasons are above; this task added none.

CI: the newest run on this branch (50109737384) was still in progress, so the earlier failure
(50097511602) was not acted on, per the rule that a newer run in progress supersedes it.

Follow-ups:

46. `DefBinding.Positions` and `DefBinding.References` build a fresh immutable array for every def
    (13 MB and 2 MB a read, all of it surviving the load) only so `econ def print` can say where each field
    was written. One shared buffer with an offset and a count in `CheckedDef` would remove it, at the cost of
    rippling through `CheckedDef`, `BoundDef`, `DefReferences` and `DefPrinter`.
47. `DefSet.Reading.ReadEntry` builds a one-element immutable array of the type ID's text for every entry, on
    the no-fault path as well, where only a fault reads it.
48. `resolve` allocates 15 MB for a pack that declares no parent and no operation, where the pre-sized
    dictionaries and arrays of `DefOperations` and `DefParents` account for about 4 MB of it. Worth a look if
    the pair needs more headroom.
49. `TheSameSequenceOfRequests_SentToTwoServes_LeavesBothWorldsAtTheSameStateHash` takes 161 ms on its own but
    was measured at 4.3 s once in the parallel fast suite on a busy PC, over the 3 s fast-tier limit, and made
    `check.ps1` red for one run. It starts three serves and waits on each, so it contends with the rest of the
    suite for processes rather than for CPU; the same run of `check.ps1` repeated came back green in 33.3 s.
    Worth either cutting a serve out of it or moving it to the slow tier before it flakes CI. Nothing was
    changed here: the limit and the test are as they were.

## 2026-12-17 - T10: the trading game's CI recorded engine-side (Q2 answered)

The owner answered Q2 on 2026-12-17 with neither engine-side option: **the game owns its checks.** The game
repo runs its own CI, pinned to the engine commit it uses (`engine-version.txt`), plus a nightly run against
engine `main`; the engine is public, so no secret and no visibility change is needed. The orchestrator added
the workflow in `tgg12321/tradegame-game` PR #1 (`.github/workflows/check.yml`). This task only records that
engine-side: **no engine workflow changed** (`.github/workflows/ci.yml` and `.github/full-size-acceptance.ps1`
are untouched by this task; their "changed (CI)" notes belong to T9), and nothing outside this repo was
written.

**The checkout layout the game job uses.** The game walks up for a folder named `economicon`
(`scripts/check.ps1` looks for `economicon/scripts/check.ps1`; `Directory.Build.props` and
`Directory.Packages.props` look for `economicon/Economicon.slnx`), so the job checks both repos out side by
side under the workspace: the game into `tradegame-game`, the engine into the sibling `economicon` at the
chosen ref. The ref is `engine-version.txt` on a push or pull request, `main` on the nightly run (06:17 UTC),
or whatever a manual run asks for. The job then names both commits and runs `pwsh scripts/check.ps1 -Full` in
the game folder. `setup-dotnet` takes the game's `global.json`; the engine checkout supplies the package
versions through `quality/Packages.props`, which is what follow-up 18's second half was about.

**Evidence.** Both runs the acceptance names were checked with `gh run view --repo tgg12321/tradegame-game`:
50120562519 green (push on `ci/own-check`, job `check` in 53s) and 50120863564 red (push on `ci/red-proof`, a
deliberately failing game test; every step green up to `Full gate`, which exits 1). `gh run list` shows the
pull-request run 50121148345 green and 50121157457 green on the game's `main` once the branch merged, so the
job is red only for a real failure. The pin `ea53a447` is an engine `main` commit of 2026-12-17.

The local proof was rerun at this branch's tip, since the earlier one (commit `774720de`) predates T11's and
T13's engine changes: a detached worktree of `7c3b7389` as `tmp/t10/economicon` with a clone of the game
(`ea0ed96`) beside it, `EngineRoot` and `EconomiconQualityDir` resolving into that worktree, the game's full
gate `GREEN in 25.9s` (build 17.8s, tests (all) 7.8s, guard scan 0.3s) and no tracked game file changed. Both
runs are in `evidence/t10/game-gate-local.txt`; the scratch folder was removed afterwards.

`docs/status/follow-ups.md` item 18 now records all of this, and its "Tracked" line keeps only `m3-acceptance`
for the engine side of a version bump. `pwsh -NoProfile -File scripts/check.ps1` is `GREEN in 79.2s` (build
51.9s, tests (fast) 24.0s, guard scan 3.2s) with the three notes for review this goal already explained; this
task added none and changed no code.

Follow-ups:

50. goal.md's *Done when* item still describes an **engine** CI job that checks out the game, which the
    owner's answer to Q2 replaced with a game-side job. The item's substance (the game's gate runs against a
    named engine commit in CI, both commits logged, a controlled red run, no tracked game file changed) is met
    by the game's own job; the wording is the owner's to change. summary.md must say so plainly rather than
    tick the item as written.

## 2026-12-17 - Adversary round 1

**Verdict: FIX FIRST** (two findings, both against goal.md's *Done when* items; the review ran against commit
`e03ff683` on `goal/m2-tooling-acceptance`). The adversary's own `check.ps1 -Full` was red only on three
classes that time a child `dotnet build` out at two minutes under machine contention
(`DesktopOnlySdlRuntimesTests`, `PassBaselinesTests`, `BaseBuildCacheTests`, none of them touched by this
branch); rerun quietly they gave `Passed! - Failed: 0, Passed: 13`. The same three failed the same way in this
session's own `-Full` run, which overlapped the adversary's, and its fast run was `GREEN in 80.3s`.

**Finding 1 (goal gap, task added): CI is red at the branch head.** Run 50123335891 at `e03ff683`:
`check (ubuntu-latest)` red on
`AutosaveLoadAllocationTests.Saves_OfAWorldSixteenTimesTheSize_AllocateOnTheWritingThreadOnlyForTheirChunks`
("a save of 20497169 bytes in 313 chunks allocated 10912 bytes, against the 10272 a compressor a chunk comes
to"); `check (macos-latest)` never acquired a hosted runner ("The job was not acquired by Runner of type
hosted even after multiple attempts", with GitHub's own macOS-arm64 capacity annotation); `compare-trails` red
only because three of the four trails arrived, the three that did being byte-identical. The other six jobs
(three `multi-peer`, `native-aot`, `full-size-acceptance`, `check (windows-latest)`) are green. goal.md's
*Done when* item asks for a green branch run across the three OS gates, NativeAOT, the hash comparison, the
multi-peer checks and the full-size acceptance, so this is a goal gap: **T14** takes it. `gh run rerun` is
outside the allowed command set, so the rerun comes from the push that closes this session. The matrix rows
that cite 50039204875 for the three-OS and trail families (BF6, RR8, TA2) are to be re-cited against the run
T14 lands on, which includes T11, T12 and T13.

**Finding 2 (part fixed here, part recorded): the matrix still had two `unrun` rows.** The goal's own
mechanical gate is `grep -cE '^\|.*\| unrun \|' progress.md` = 0.
- **E11 is now filled** from evidence T10 already gathered: the game's own `check` job green against engine
  `main` commit `ea53a447` (runs 50121148345 and 50121157457), the same gate `GREEN in 25.9s` locally against
  a worktree of this branch's tip, and a controlled red on `ci/red-proof`. No new work was needed, only the
  row.
- **E1 can only be filled after the merge**: it asks for all fourteen children merged with CI green on
  `main`, which is true of the sixteen children already on `main` but not of this goal's own branch until the
  owner merges it. Its `bench engine` half is proved (45 of 45 scenarios have a baseline for this PC; T1 and
  T11). This is a recorded exemption, not a missing proof, and summary.md must say plainly that the one item
  waits on the merge.

**Notes the adversary raised, and what became of them.** The raised invariant-checking allowance (30 %, Q3,
owner-approved with the numbers in front of him) and T10's rescope (follow-up 50) were already recorded and
must appear plainly in summary.md. The `engine:content-read` margin (follow-up 45), the serve determinism
flake (follow-up 49, correctly a follow-up: the test and its limit are untouched and it is 161 ms alone) and
the stray 32-processor `engine:diag-load` baseline line (T1, left alone because re-recording is the owner's)
stand as recorded. The three notes for review each have their reason (the renamed invariants test in T11, the
two `.github/` changes in T9). Two new follow-ups below. Nothing in the report was disagreed with.

Follow-ups:

51. **The ~120 µs regression in the invariant-checking path was never root-caused** (Q3 measured it at a ratio
    of 1.0747 against `c3f24f64` with its neighbours flat); the limit the owner re-set accommodates it. It is
    discussed inside Q3 but was not a numbered follow-up.
52. **A mod's own benchmark suite cannot be run from the CLI**: `BenchSuites` knows `engine`, `engine-render`
    and `presentation` only, so `econ bench testmod` is not reachable and TestMod's three scenarios are
    measured only through `TestModBenchTests`. Out of this goal's scope, but it is a moddability gap.

## 2026-12-17 - T14 (part 1): the Linux allocation failure is the instrument, not the save

**What the extra bytes are.** Run 50123335891's `check (ubuntu-latest)` measured 10912 bytes for a save of
20497169 bytes in 313 chunks, against a bound of 10272 (256 + 32 a chunk). Two probes under `tmp/t14/`
(gitignored, deleted at the end of the task) settle what the extra 896 bytes over the 313 compressors are:

- A **save probe** (a program against `src/Economicon.Cli`, the test's own loop across grid sides 200, 400,
  600, 800, 1000) measures **exactly 32 bytes a chunk and no fixed overhead at all**, at every size, on both
  platforms: 20 chunks → 640, 79 → 2528, 177 → 5664, 313 → **10016**, 489 → 15648, each 256 bytes *under* the
  bound. Linux (WSL Ubuntu 24.04.4, .NET 10.0.16, workstation GC) gives byte-identical numbers to Windows, at
  `DOTNET_PROCESSOR_COUNT=4` (what `ubuntu-latest` has) and at 16.
- A **Brotli probe** (just `new BrotliEncoder(1, 22)` + compress 64 KiB + dispose, N times) gives the same 32
  bytes a chunk on Linux at 1, 10, 100, 313 and 1000 chunks. The compressor handle costs the same on both
  platforms, so nothing about the save path or Brotli is per-platform.

So the cost is **neither per chunk nor per save nor per platform**: it is the *measurement*.
`GC.GetAllocatedBytesForCurrentThread()` over-reports whenever a collection retires the thread's allocation
context inside the measured window — the thread's counter then takes credit for bytes of the context it never
used. Measured on Windows with the Brotli probe under churn: of 24 windows of 313 chunks, the **23 that no
collection landed in read exactly 10016** (32.000 a chunk, 0 over), and the **one with 3 collections read
10240** (+224). Hammered (a thread forcing gen0 collections continuously), the same 313 chunks read 516600
and 618464 bytes (363 and 303 collections). The inflation is a bounded one-off per collected window, not
proportional to the count: 34106 forced collections also added only 224 bytes to a small save. CI's 896 extra
bytes sit in that range, and the hosted runner is exactly where a collection is most likely to land in the
window (four shared vCPUs, a build and a test host alongside).

**The fix** (`tests/Economicon.Cli.Tests/AutosaveLoadAllocationTests.cs`): each measured save now carries the
collections that landed in its window, and the exact bound is held against the windows that are quiet. The
bound itself is unchanged, nothing is loosened and no margin is allowed — a quiet window still has to read
within 256 + 32 a chunk. The run also asserts that a quiet window exists for each world, so the test cannot
pass by having nothing to measure, and the smaller world's last save is deliberately collected through so the
run proves the other half: that reading is higher than the same save's quiet reading.

**Why no question was parked.** The acceptance allowed for the bound being wrong on a platform whose
compressor handle costs more, which would be the owner's call. The measurements show it is not: Linux costs
the same 32 bytes a chunk, so the save path is correct and the bound is right. Nothing about a budget changed,
so there is nothing for him to decide.

**Evidence.**
- `dotnet test tests/Economicon.Cli.Tests -c Release --filter "FullyQualifiedName~Saves_OfAWorldSixteenTimesTheSize"`:
  Windows `Failed: 0, Passed: 1` (1 s); Linux in a clone of this branch, `Failed: 0, Passed: 1` at
  `DOTNET_PROCESSOR_COUNT=4` (904 ms) and at `=16` (908 ms). The original test also passed on Linux, which is
  why the failure had to be chased with probes rather than reproduced.
- **Fails when reverted:** with the quiet-window filter removed (the maximum taken over all windows again, as
  before), the same run is red: `Expected: greater than 864 / But was: 864`. The collected-through save is the
  reading the filter exists to exclude.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 32.5s` (build 8.4 s, fast tests 20.9 s, guard 3.1 s),
  with the three notes for review this goal already explains (the renamed invariants test in T11, the two
  `.github/` changes in T9).

### Decision: how to keep an exact allocation bound against a counter a collection inflates (T14, 2026-12-17)
**Options:**
- *Hold the bound against quiet windows and record each window's collections* (chosen). The bound stays exact;
  the test states what it can measure and proves both readings. Costs one extra counter read a save and a
  deliberately-collected save for the proof. The probes show quiet windows are available even at four
  processors in a lean test process: all six saves in the Linux runs had zero collections in their windows.
- *Allow a measured margin over the bound* (e.g. the +896 CI saw). Rejected: that is loosening an allocation
  budget, which is the owner's decision and never an agent's, and it would hide a real per-save regression of
  the same size.
- *Measure with `GC.GetTotalAllocatedBytes(precise: true)`.* Rejected: process-wide, so the sim thread's and
  the test host's bytes would be charged to the save; it answers the collection problem by breaking
  attribution.
- *Run the save inside `GC.TryStartNoGCRegion`.* Rejected: process-wide and fragile (it throws when the budget
  cannot be reserved and ends on its own when exceeded), so on a loaded runner it trades a wrong number for a
  flaky one.
- *Carry collection counts in `ScenarioSave`/`SaveCost` so the CLI reports them.* Rejected for this task:
  `ScenarioSave` is a declared public API surface and the counts feed the bench report and its goldens; the
  instrument's limits belong to the test that uses it, not to the engine's save record.
**Sources:** .NET's documented behaviour for `GC.GetAllocatedBytesForCurrentThread` (an approximation whose
per-thread accounting is the allocation context) and the two experiments above, which are the measurements
this rests on: 23 of 24 quiet windows exact to the byte, every collected window over, the over-count bounded
rather than proportional.

**Found on the way (fixed here, not a task).** `CommittedPackTests` scans the whole worktree for `pack.json`,
excluding only `bin/` and `obj/`, so the scratch clone this task used under `tmp/t14/` (gitignored) made the
fast check red with `duplicate-pack-id`. The clone is deleted and the check is green. Nothing is wrong on CI,
where no such folder exists, but it is a trap for any session that clones or unpacks a repo copy inside the
worktree: follow-up 53.

Follow-ups:

53. **`CommittedPackTests` finds packs in gitignored scratch folders**, because it scans `Worktree.Root` for
    `pack.json` and skips only `bin/` and `obj/`. A repo copy under `tmp/` turns the fast check red on a
    duplicate pack ID that is not in the commit. The scan should skip what git ignores.

## 2026-12-17 - T14 (part 2): the bound goes against the lowest reading, not the quiet windows

Run 50140261930, the first run of the part-1 fix at head `0458328e`, came back with eight of nine jobs
settled and only one real failure. Green: all three `check` jobs (macOS among them, so the queue did give it
a runner this time), `multi-peer` on ubuntu and windows, `native-aot`, and `compare-trails` with all four
trails the same bytes. `multi-peer (macos-latest)` was cancelled by the hosted queue again, which is not a
failure. `full-size-acceptance` was red - on the assertion part 1 added:

```
a save of 20497169 bytes in 313 chunks has 10272 bytes to allocate, a compressor a chunk; its saves counted
 [10016 bytes over a window 2 collections landed in] x3
Assert.That(QuietWindows(large.Saves), Is.GreaterThan(0))  Expected: greater than 0  But was: 0
```

Every reading was 10016, the exact, in-budget number. The filter threw all three away.

**Why.** Part 1 bracketed the collection count on the sim thread, around the whole tick and the wait for its
save. That window is far wider than the one the byte counter covers: the tick itself copies twenty megabytes
of world for the writer, so on a loaded runner a collection lands inside it almost every time while the
writing thread's own window stays clean. The bracket over-rejected, and the same test passed in
`check (ubuntu-latest)` on that very run, which is what a load-dependent instrument looks like.

**The fix (`527abc95`).** The bracket is gone. `GC.GetAllocatedBytesForCurrentThread` is only ever too high,
never too low - a retired allocation context adds bytes the thread never allocated and nothing ever subtracts
- so the *lowest* of a run's readings is both the reading closest to the truth and still an upper bound on it.
The bound is held against that, and the smaller world still collects through its last save so the run proves
in itself that the highest reading is inflated. Nothing about the bound changed: it is still 256 bytes plus
32 a chunk, and a save that regressed to a second object a chunk would push every reading, lowest included,
past it.

**What was tried and did not work.** Collecting through the *larger* world's last save, to make the inflated
reading run past the bound and so make the revert fail on a number, starves the save: gen0 collections
hammered through a five-second, twenty-megabyte save left `3 of 4 saves were written within 00:00:30` after
three minutes. The proof stays on the smaller world, whose save finishes while being collected through.

**Evidence.**
- Windows, Release, the test alone: `Passed! - Failed: 0, Passed: 1` in 2 s.
- Linux (WSL Ubuntu 24.04, .NET 10.0.405) at `DOTNET_PROCESSOR_COUNT=4` and `=16`, from a clean clone of the
  branch: passed in 1 s and 935 ms. Four processors is ubuntu-latest's shape, which is where part 1 failed.
- The CI `stores` case exactly as the workflow runs it (same filter, full size, `ECONOMICON_CI_ENTITIES`
  unset, four processors) on Linux: `Passed! - Failed: 0, Passed: 6` in 9 s.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 64.7s` (build 40.9 s, fast tests 21.1 s, guard 2.7 s),
  with the three notes for review this goal already explains (the renamed invariants test in T11, the two
  `.github/` changes in T9).
- Reverted, the pre-fix assertion is what both red runs show: 50123335891 measured 10912 against 10272, and
  50140261930 rejected three exact readings. Neither reproduces on a quiet PC, which is the point: the
  assertion the fix replaces can only be judged on a loaded runner, and there it fails.

**The run that closes the task: 50154817240, green in all nine jobs.** Pushed at 20:51:42Z on head
`527abc95` and finished at 21:36:37Z, with no job cancelled and none rerun:

| job | result | wall |
|-----|--------|------|
| `check (ubuntu-latest)` | GREEN in 1,844.6 s | 32m10s |
| `check (windows-latest)` | GREEN in 2,560.6 s | 43m52s |
| `check (macos-latest)` | GREEN in 2,125.5 s | 36m30s |
| `multi-peer (ubuntu-latest)` | success | 1m09s |
| `multi-peer (windows-latest)` | success | 1m47s |
| `multi-peer (macos-latest)` | success | 2m10s |
| `native-aot` | success | 3m58s |
| `full-size-acceptance` | success | 2m15s |
| `compare-trails` | success | 0m17s |

`full-size-acceptance` ran all three cases and each reported every proof: `core-load` 6 passed,
**`stores` 6 passed** (the case the part-1 assertion was failing), `save-round-trip` 1 passed, 0 failed
anywhere. `compare-trails` collected all four trails at 645,874 bytes each with the same sha256
`DE615D14F1FB521AD91D0D45FCA78BE97AEA238B6C6DDCCE685460E6D16D50C0`, so the regular Linux, NativeAOT Linux,
macOS arm64 and Windows builds all produced byte-identical hash trails. `multi-peer (macos-latest)` got a
runner nine minutes after the others and passed, which is the job the hosted queue had cancelled on the two
previous runs.
Evidence: `evidence/t14/ci-nine-jobs.txt`, GitHub run 50154817240.

The three matrix rows that cited the older run 50039204875 for the three-OS and hash-trail families (BF6,
RR8, TA2) are re-cited against this run, which carries T11, T12 and T13; E1's row is filled too, with the
one half that waits on the owner's merge said plainly.

**The full gate locally, on a quiet PC:** `pwsh -NoProfile -File scripts/check.ps1 -Full` is **GREEN in
839.0s**, with the three notes for review this goal already explains (the renamed invariants test in T11,
and `.github/full-size-acceptance.ps1` and `.github/workflows/ci.yml` changed in T9). That is T14's fifth
acceptance criterion.
Evidence: `evidence/t14/full-gate.txt`.

### Decision: how to read an exact allocation bound off a counter a collection inflates (T14, 2026-12-17)
This supersedes part 1's decision record above, which chose to record each window's collections and hold the
bound against the quiet ones. The option was sound; the window it could actually bracket was not.
**Options:**
- *Hold the bound against the lowest of the run's readings* (chosen). Needs nothing from the engine, cannot be
  made red by load, and is sound in one line: the counter only over-reports, so the lowest reading is an upper
  bound on what the save allocated. A per-chunk or per-save regression raises every reading, so none of the
  bound's strength is given up. The cost is that a regression appearing in only some saves would hide behind a
  clean one - acceptable, since what the save allocates per chunk is the same work every time.
- *Keep the collections filter, bracketed on the writing thread.* Rejected after being costed: the count has to
  be taken inside `SnapshotWriteThread.WriteOneSaveAndWhatItCost`, around the same code the byte counter
  brackets, which means a field on `SaveCost` and a way to carry it to the test. That is engine surface added
  to describe a test instrument's limits, for a filter the lowest reading makes unnecessary.
- *Allow a measured margin over the bound.* Rejected again, for the same reason as in part 1: a loosened
  allocation budget is the owner's decision and never an agent's, and a margin that size would hide a real
  regression of that size.
**Sources:** the two red CI runs above and the three local reproductions, all run in this session. The probe
numbers part 1 recorded are what the soundness argument rests on: 23 of 24 quiet windows exact to the byte,
every collected window over, and the over-count bounded (+224 whether 3 collections landed in the window or
34,106) rather than proportional - an instrument that adds and never subtracts.

## 2026-12-17 - Adversary round 2

**Verdict: SHIP.** The round ran against commit `1caed97f` on `goal/m2-tooling-acceptance` and confirmed
round 1's two findings as fixed, each with a probe that goes red when the behaviour the fix guards is broken.
It swept nothing new, as a second round must not.

**Finding 1 (CI red at the branch head) - confirmed fixed.** `gh run view 50154817240` returns
`conclusion: success` at head sha `527abc95` with all nine jobs `success`, exactly as
`evidence/t14/ci-nine-jobs.txt` transcribes (including `stores` 6 passed and four trails at 645,874 bytes with
one sha256). `git diff --name-only 527abc95..HEAD` is docs and evidence only - nothing under `src/`, `tests/`,
`.github/`, `quality/`, `scripts/`, `docs/` or `.claude/`. The bound is unchanged
(`BytesASaveAllocatesBesides = 256`, `BytesAChunksCompressorAllocates = 32`); only the aggregation and the
added self-proof moved. Three probes against the final form:
- one extra object a chunk in `SnapshotChunkWriter.Compressed` → red on both worlds (`1120` against 896,
  `17528` against 10272); reverted, green.
- one 1 KiB allocation a save in `EmitTheEndMarker` → red on both worlds (`1688` against 896, `11064` against
  10272), so the 256-byte allowance is not a hiding place.
- turning off the deliberate collect-through → red on the self-proof (`Expected: greater than 640 But was:
  640`), so that assertion is not vacuous.
Sixteen consecutive Release runs of the test on the shared PC: 16 of 16 passed, no flake.

**Finding 2 (two `unrun` matrix rows) - confirmed fixed.** The goal's own gate
`grep -cE '^\|.*\| unrun \|' progress.md` reads **0**. E11's row is backed by what it cites
(`evidence/t10/game-gate-local.txt`, the game's runs 50121148345 and 50121157457 and the controlled red
50120863564). E1's row states its exemption honestly - it claims the branch half it has and says plainly that
the merge itself waits on the owner. BF6, RR8 and TA2 are re-cited against run 50154817240.

**status.md** reads correctly for the owner: the three lines, present tense, no ids or jargon. No weakened
check anywhere in the diff since round 1: no test removed, skipped or loosened, no suppression, no raised
budget; `plan.json`'s only change is T14 passing.

**Notes it raised (non-blocking, nothing done in this session).** Holding the bound against the lowest of
three readings could let a regression that appears in only some saves hide behind a clean one - stated and
accepted in T14's decision record, since per-chunk work is identical every save. The fast check went red once
under contention (`Help_AdvertisesOneFormatForEveryWriterTheEngineHas` at 5.3 s against the 3 s fast limit)
and green at 32.6 s immediately afterwards on a quiet PC: the contention artifact, not a finding. It could not
check summary.md, which this skill writes after the round; the two things it asked summary.md to say plainly
(E1's post-merge half and T10's rescope) are in it. One new follow-up below. Nothing was disagreed with.

Follow-ups:

54. **`SaveReport` still reports `mostAllocated`, a maximum**, so the same counter inflation T14 characterised
    can show up in the CLI and bench numbers a save reports. Harmless today and pre-existing (the budget the
    tests hold is the one that matters), but the lowest reading is the honest one to report.

## 2026-12-17 - Finish: the gate at the head and the summary

`pwsh -NoProfile -File scripts/check.ps1 -Full` at head `c4dea8c8`: **GREEN in 860.6s** (build 42.6 s, all
tests 815.3 s, guard scan 2.7 s), with the three notes for review this goal already explains - the renamed
invariants test from T11 and the two `.github/` changes from T9. summary.md says plainly what round 2 asked
for: E1's half that waits on the merge, and T10's rescope under the owner's answer to Q2.

## 2026-12-17 - Finish: the head run's macOS jobs were not acquired, so the push reruns them

Run 50169505496 at head `684bb1ca` came back with seven of nine jobs green and no real failure:
`check (ubuntu-latest)`, `check (windows-latest)`, `multi-peer` on ubuntu and windows, `native-aot` and
`full-size-acceptance` all passed. `check (macos-latest)` and `multi-peer (macos-latest)` were both cancelled
after 15m01s with GitHub's own annotation - "The job was not acquired by Runner of type hosted even after
multiple attempts", beside its macOS arm64 capacity notice - so no macOS trail was uploaded and
`compare-trails` then failed for the only reason it can in that case: "Expected 4 trail files, 3 arrived".
The three that did arrive were 645,874 bytes each with the same sha256
`DE615D14F1FB521AD91D0D45FCA78BE97AEA238B6C6DDCCE685460E6D16D50C0`, the same bytes as the green nine-job run
50154817240 at `527abc95`, which this head differs from only in documentation and evidence.

Nothing on the branch is red: this is the hosted queue, the same capacity cancellation the first round saw at
`e03ff683` and the part-1 fix saw at `0458328e`, and which went away on the next run both times. `gh run
rerun` is outside the allowed command set, so the rerun comes from this push, as it did then.
