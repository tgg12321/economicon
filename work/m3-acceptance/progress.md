# Progress

## 2026-12-19: Planned 8 tasks

Eight tasks: one per approved *Done when* item apart from T1, which opens the acceptance record every other
task writes into, and T8, which closes items 8 and 9 together because both are final evidence that can only be
gathered once everything else is accounted for.

What the plan is built on, all checked in this planning session:

- **Every preceding child has a summary on the main branch.** Reading each child's summary.md out of
  origin/main succeeds for all eleven, m3-rules-world, m3-hot-reload and m3-save-pack-changes included (the
  last merged at 47ccf7ba). Nothing is blocked on an absent child; T1 records the merge commits and T8
  rechecks the merge state before acceptance is claimed.
- **The full gate runs every test.** scripts/check.ps1 applies the TestCategory!=Slow filter only when not
  given -Full, so any test in a test project is in check.ps1 -Full and in all three CI gate jobs; macOS runs
  the subset in .github/macos-gate.slnf, which carries the Content, Cli, Persistence, HotReload, Session, Sim
  and Quality test projects. The round-trip, staged-fault and save proofs therefore need verifying and naming
  in the record, not re-running in a new gate.
- **The fingerprint comparison already spans four builds.** .github/sample-fingerprints.ps1 appends the sample
  base pack's and the base-pack-plus-data-mod's fingerprint lines to each machine's artifact, and the
  compare-trails job compares four of them with -Expected 4. T3 verifies the missing-artifact and
  missing-value failures rather than building a comparison.
- **The peers job already walks the scenario folder.** .github/peered-scenarios.ps1 plays every file in
  scenarios/ as 2 and 4 peers on all three systems, and pack-load.json and pack-mod-load.json are in it. The
  cross-system data-mod rules trail is the engine trail's pack-rules section
  (src/Economicon.Cli/PackRulesTrail.cs), which ticks the sample world with the base pack alone and with every
  other sample pack over it, and is compared across the four builds. T5 verifies and records.
- **Every *Performance* scenario already has a baseline for the owner's PC.** benchmarks/baselines.jsonl holds
  pack-order, content-read, content-load, defs-lookup, patched-content-load, content-fingerprint,
  core-load-8-worlds-from-content, rules-load, modifier-load, reload-under-load and save-remap for the
  9950X3D, each recorded median inside its budget. T2 is a measuring and accounting task, and the goal's
  owner-file allowance for a first baseline is expected to stay unused.
- **The one plain gap found while planning:** CI runs econ content validate on both sample pack sets only
  inside sample-fingerprints.ps1, which throws on a non-zero exit or a missing fingerprint and looks at
  nothing else, not the error list, not the load order, not whether defs were checked rather than manifests
  read. That is T4, and it is the only task expected to change .github/workflows/ci.yml.
- **The game's own CI is reachable.** Listing runs for the tradegame-game repository shows scheduled check
  runs on its main branch succeeding on 2026-12-18 and 2026-12-19, which is the nightly against engine main
  the owner settled on 2026-12-17 (work/m2-tooling-acceptance/questions.md, Q2). T8 reads the run itself for
  the engine commit it tested, rather than trusting the pinned version file.

Risk order: budget drift and any missing baseline are T2, the second task, because a budget miss is the one
finding that could need the owner. The stale-evidence risk is answered by the shape of the whole plan, which
re-verifies the current integrated paths and names them in a record a test reads, instead of copying older
summaries' success claims.

Three technical questions were decided rather than parked, and are logged as assumptions A1 to A3 in
questions.md: the reload-under-load maximum (the owner's 2026-12-18 answer supersedes the literal frame figure
in this goal), the acceptance record's form and location, and how the final evidence identifies the engine
commit the game's CI tested. None meets the bar for stopping, so no task is blocked.

## Orchestrator notes (2026-12-19, outside gap check of main at 4f2914df; verify before relying on them)
- m3-save-pack-changes is now merged (47ccf7ba); its items are no longer 'arriving'.
- The owner set engine:reload-under-load its own ~100 ms maximum on 2026-12-18 (work/m3-hot-reload/questions.md Q1); that answer supersedes any literal 13.9 ms reload requirement in this goal.
- Likely gaps per the check: a consolidated proof inventory per child (Mods/Visibility mapping, integrated Speed evidence); consolidated full-size Release measurements (ordinary CI cuts core-load to 10,000 entities, so it is not full-size proof); a trade-game CI run against engine main (the earlier evidence is only a local sibling gate).
- Known noise: reload-under-load exceeded 100 ms in 2 of 40 runs on a busy PC (hot-reload A6); GPU frame timing, Windows key injection and a help test have flaked before.

## 2026-12-19 — T1: the acceptance record, and a test that keeps it honest

**What changed**

- `work/m3-acceptance/acceptance.md`: 30 rows, one per item the M3 epic is accepted on
  (`work/m3-content-data-mods/goal.md`, `## Done when`). Items 7 (*Mods*) and 8 (*Visibility*) list a bullet
  per child goal, so they are accounted for by one row per child (`7.m3-fingerprint`, `8.m3-rules-world`, ...)
  rather than a row of their own; the other eight items get a row each. Every row names its proofs as
  `test:<class>`, `job:<job>`, `file:<path>` or `gap:<what is missing>`, and the task of this goal that
  confirms it.
- `tests/Economicon.Quality.Tests/AcceptanceRecordTests.cs`: six tests that read the record against the epic
  and against the repository the proofs live in.

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1`: `[ok] build 8.0s`, `[ok] tests (fast) 21.9s`,
  `[ok] guard scan 2.5s`, `GREEN in 32.4s`.
- `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~AcceptanceRecordTests"`:
  `Passed! - Failed: 0, Passed: 6, Skipped: 0, Total: 6, Duration: 98 ms`.
- The bug each test catches, shown by mutating the record and re-running the six (each mutation failed exactly
  one test, and only that one):
  - dropping the row for item 9 -> `Record_HoldsARowForEveryItemTheEpicIsAcceptedOn`;
  - `test:CompareTrailsTests` -> `test:ComparedTrailsTests` ->
    `Record_NamesOnlyTestClassesStillInTheRepository`;
  - `job:multi-peer` -> `job:multi-peers` -> `Record_NamesOnlyJobsStillInTheWorkflows`;
  - `file:benchmarks/baselines.jsonl` -> `file:benchmarks/baseline.jsonl` ->
    `Record_NamesOnlyFilesStillInTheRepository`;
  - a proof rewritten as `prose:it works` -> `Record_GivesEveryRowAProofOfAKnownKind`;
  - a row's *Checked by* `T2` -> `T99` -> `Record_PointsEveryRowAtATaskOfThisGoal`.
- Looked at the record itself, not only the tests: read it rendered, and verified its contents against the
  repository by hand as well as by the test - all 75 distinct `test:` classes live in a file of that name
  under `tests/` (excluding build output) declaring `class <Name>`; the `job:` keys match
  `grep -nE '^(jobs:|  [a-z0-9_-]+:)$' .github/workflows/*.yml` (ci.yml `check`, `multi-peer`,
  `full-size-acceptance`, `native-aot`, `compare-trails`; nightly.yml `bench`); the three `file:` paths exist.
  A second parser written independently in Python agreed with the C# one on all 30 keys, with no missing row,
  no extra row, no unknown proof kind and no unplanned task.
- Two gaps are recorded rather than papered over: item 3 (CI looks only at the sample packs' exit code and
  fingerprint, not the error list, the load order or whether defs were checked - T4's work) and item 10 (the
  game's own gate cannot be proved from this repository - T8 records the run).

**Prerequisite check (T1 acceptance item 4)**

Every preceding M3 child is merged on `main`. The commit that brought each child's summary file onto
`origin/main`:

| Child | Commit | Date |
|-------|--------|------|
| `m3-content-packs` | `d49dd37b` | 2026-12-09 |
| `m3-defs-binding` | `428da70f` | 2026-12-10 |
| `m3-rules-compile` | `67ba0f03` | 2026-12-10 |
| `m3-pack-dependency-versions` | `81b59ef3` | 2026-12-10 |
| `m3-defs-database` | `7adb8b19` | 2026-12-11 |
| `m3-inheritance-patching` | `fa419d47` | 2026-12-12 |
| `m3-world-content` | `7f9118a7` | 2026-12-17 |
| `m3-fingerprint` | `9a3a78bb` | 2026-12-17 |
| `m3-schema-session-checks` | `e8a7f5ab` | 2026-12-17 |
| `m3-rules-world` | `03bdeb86` | 2026-12-18 (landed as `4c10e13a`) |
| `m3-hot-reload` | `2eadf9d3` | 2026-12-18 (landed as `415e99b6`) |
| `m3-save-pack-changes` | `ac1e6aa4` | 2026-12-19 (landed as `c03f5f1e`) |

`origin/main` was at `47ccf7ba` and this branch one commit ahead of it (`b0b4e371`) when the goal's work
started. Nothing is blocked on a child.

`pwsh -NoProfile -File scripts/check.ps1 -Full` before this goal's work, on the owner's 9950X3D with the
session inside the agent job: **14.3 minutes (860 s), exit 1**. The single failure was
`Economicon.Render.Tests.FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime`
(`Expected: greater than 2.612d But was: 2.1543d`, `tests/Economicon.Render.Tests/FrameReportTests.cs:284`),
which is the GPU frame-timing flake the orchestrator notes list as known noise: re-running
`dotnet test tests/Economicon.Render.Tests --filter "FullyQualifiedName~FrameReportTests"` passed all nine in
301 ms. The build in that run finished at 42.1 s, before this task's test file existed, so the failure is not
this task's. T8 re-runs the full gate and records its wall clock beside this one; if the same test flakes
there, it is a flake to raise with the owner, not a finding against the milestone.

**Decisions**

Chose one row per child for items 7 and 8 over one row for the whole item: those items are written as a
bullet per child goal, and the epic is accepted child by child, so a single row would hide which child's proof
is missing. Chose a key of `<item>` or `<item>.<child>` over quoting the item's text as the key: the text
wraps across lines in goal.md and would not survive a reword, while the numbering is what the owner approved.
The record's form and location themselves were decided at planning time (questions.md, A2) and this task
implements that assumption unchanged.

The test reads the epic's *Done when* section rather than a copied list, so an item added to the epic fails
the record instead of passing unnoticed. The parser counts only an indented `- ` bullet as a child, because an
item's own text wraps onto continuation lines that name child goals in backticks too (the *Data mod* item
names two), which a looser rule would read as bullets of their own.

**Notes for review**

None: the guard scan reported no notes for this change.

**Follow-ups**

- The record names proofs by test class, not by test method. A class that keeps its name while losing the
  method that proves the item would still pass. Naming methods would mean parsing C#; the per-row confirmation
  by T2 to T7 is what covers it for this goal.
- `AcceptanceRecordTests` finds a class by a file of the same name. A test class in a differently named file
  would read as missing. Every class the record names follows the repository's one-class-per-file convention,
  so nothing in the record hits this.

## 2026-12-19: T2 - every M3 scenario measured at full size, with its baseline

`econ bench engine --json` ran in Release on the owner's PC (AMD Ryzen 9 9950X3D, x64, windows, 16 logical
processors visible, processors 16-31 of 32, mask 0xFFFF0000 - the agent job's affinity) from
`src/Economicon.Cli/bin/Release/net10.0/econ.dll`, with `ECONOMICON_CI_ENTITIES` unset so every scenario built
its full size. **Exit 0, 50 scenarios passed, 0 failed.** The report is the evidence for item 9 of
`acceptance.md`, whose row T2 confirms; nothing in `src/` or `tests/` changed.

**Every *Performance* scenario, measured against its governing budget**

Times in milliseconds, median / 99th percentile / maximum. The budget column is the limit the suite itself
holds the scenario to, and where that limit was set.

| Scenario | Measured | Budget (median / 99th / max) | Where the budget comes from |
|----------|----------|------------------------------|-----------------------------|
| `pack-order` (200 packs, 3 dependencies each; 5200 orderings over 26 ticks) | 12.88 / 14.48 / 14.48 | 50 / 150 / 150 | `EngineSuite.PackOrder.cs:45`: the pack child's goal set the 50 ms median and it stands as the tighter of the two numbers available; the tail is 2.3x the slowest tick of that child's 22 measured passes. The epic's row 1 number and the child's settled tail, both retained |
| `content-read` (20,000 defs of 4 types, 10 fields and 2 references each, 1 thread) | 186.65 / 238.14 / 238.14 | 300 / 900 / 900 | `EngineSuite.ContentRead.cs:36`: epic row 2 |
| `content-load` (the same read plus reference resolution and database construction) | 174.87 / 287.34 / 287.34 | 400 / 900 / 900 | `WholeContentLoad.cs:43`: epic row 3 |
| `defs-lookup` (1,000,000 def-field reads by dense ID a tick; 106,000,000 reads over the pass) | 0.68 / 0.80 / 0.97 | 2 / 4.9 / 6.9 | `DefsLookupLoad.cs:48`: epic row 3 |
| `patched-content-load` (2,000 patches, 1,000 replaces, 500 removes, 5,000 defs inheriting 3 deep) | 227.58 / 269.18 / 269.18 | 600 / 1350 / 1350 | `PatchedContentLoad.cs:75`: epic row 4 |
| `content-fingerprint` (the patched set: 24,500 defs, 2 packs, 9 modules, 16 fingerprints a pass) | 40.61 / 68.35 / 68.35 | 70 / 157.5 / 157.5 | `ContentFingerprintLoad.cs:43`: the fingerprint child's owner answer of 2026-12-12, settling the epic's provisional 50 ms at 70 ms |
| `core-load-8-worlds-from-content` (8 worlds from one database) | 15.66 / 16.12 / 16.12 | 32 / 55.2 / 111.2 | `EngineSuite.CoreLoadBudgets.cs:170`: eight times `core-load`'s M1 budget, epic row 7 |
| `core-load` (the one world, for the "remains within its M1 budget" half of row 7) | 1.65 / 1.81 / 2.09 | 4 / 6.9 / 13.9 | `EngineSuite.CoreLoadBudgets.cs:42`: the M1 budget |
| `rules-load` (100,000 evaluations a tick of a 16-node formula and a 4-term condition, 1 thread) | 1.41 / 1.94 / 2.10 | 2.9 / 4.1 / 6.9 | `RulesLoad.cs:59`: the compiler child's tightened limit, below epic row 8's provisional 3 ms |
| `modifier-load` (100,000 values with 8 modifiers each combined a tick, 1 thread) | 2.40 / 3.08 / 3.43 | 3.0 / 4.3 / 6.9 | `ModifierLoad.cs:55`: epic row 9 |
| `reload-under-load` (one edited file of the patched set while `core-load` runs on 8 threads) | 1.66 / 1.89 / 3.20 | - / - / 100 | `EngineSuite.ReloadUnderLoad.cs:30`: the owner's answer to m3-hot-reload's Q1, 2026-12-18. It supersedes this goal's table figure of 13.9 ms; see A1 below |
| `save-remap` (a `core-load`-size save, 100,000 content references remapped after a pack change) | 91.45 / 108.99 / 108.99 | 2000 / 2000 / 2000 | `EngineSuite.SaveRemap.cs:31`: the save child's whole-load budget; the remap's own 20 ms limit (epic row 11) is read off the pass's counts below |

Every scenario is inside its budget. Three scenarios also carry a limit the time column cannot show, so each
was read off the pass's own counts:

- **Eight worlds hold the defs once.** `core-load-8-worlds-from-content` reports `defsLoaded` 20,001 and
  `defsHeldByTheWorlds` 20,001 - one database for the eight worlds, not eight copies (epic row 7).
- **The remap stays under 20 ms.** `save-remap` reports `remapNanoseconds` 17,935,100 over `loadsMeasured` 9,
  so **1.99 ms a load**, against the 20 ms epic row 11 allows on top of M2's load time, and 9 of 9 loads came
  back with all 100,000 references on the run's own numbering (`referencesNotOnThisRunsNumbering` 0). The
  loads ran in the background between ticks (`BeforeEachTick`), and no running world's tick went over budget.
- **The reload's two other limits hold.** `reload-under-load` produced "in use 690 ms after the save, swap
  4.4 us": new content in use **690 ms** after the save against the 2 s the epic allows, and a tick-boundary
  swap of **4.4 us** against 100 us. `reloadsApplied` 1 and `defsInUseAfterTheSwap` 24,500 say the measured
  pass really swapped the whole patched set in, and the scenario reported no fault.

**The zero-byte rule**

`defs-lookup`, `rules-load`, `modifier-load`, `core-load` and `reload-under-load` each reported
`allocatedBytes` 0 against `bytesAllowed` 0, and none of them sets `MayAllocate`, so a byte would have failed
the pass. The loading scenarios (`pack-order`, `content-read`, `content-load`, `patched-content-load`,
`content-fingerprint`, `save-remap`) set `MayAllocate` and their bytes are reported alone: loading runs as a
background job and never inside a tick (design section 4.2), which is what the goal's *Performance* note
allows.

The three small fast proofs the goal asks for, all using `Economicon.Testing`'s `Allocation.Measure`, run in
the fast check (no `[Category("Slow")]` on any of them) and were run on their own for this task -
`dotnet test tests/Economicon.Content.Tests --filter "TestCategory!=Slow&(...)"`, **6 passed in 135 ms**:

- def lookup by dense ID: `DefDatabaseTests.Get_EveryFieldKindOfEveryDefBySlotAndByReferenceAfterWarmUp_AllocatesNothing`
  (`tests/Economicon.Content.Tests/DefDatabaseTests.cs:413`);
- rule evaluation: `CompiledRuleAllocationTests` - both cases, the second over rules that fail on the rows
  they reach (`tests/Economicon.Content.Tests/CompiledRuleAllocationTests.cs:29`, `:52`);
- modifier combining: `ValueModifiersAllocationTests` - adds and multiplies, a modifier that fails, and gated
  modifiers (`tests/Economicon.Content.Tests/ValueModifiersAllocationTests.cs:25`, `:47`, `:66`).

**Baseline coverage on the owner's PC**

All 50 scenarios of the suite found a stored baseline for this machine, so **no first baseline was recorded
and `benchmarks/baselines.jsonl` is unchanged**. The machine key is cpu `AMD Ryzen 9 9950X3D 16-Core
Processor`, architecture `x64`, os `windows`, logicalProcessors 16 - the count an agent-job session sees,
which is the key every engine baseline in the file was stored under. The stored line each *Performance*
scenario was read against, median / 99th / maximum in milliseconds:

| Scenario | Stored baseline | This pass against it |
|----------|-----------------|----------------------|
| `engine:pack-order` | 17.11 / 22.71 / 22.71 | median -24.7 %, 99th -36.2 % |
| `engine:content-read` | 212.25 / 226.08 / 226.08 | median -12.1 %, 99th +5.3 % |
| `engine:content-load` | 350.28 / 504.80 / 504.80 | median -50.1 %, 99th -43.1 % |
| `engine:defs-lookup` | 1.30 / 1.68 / 1.80 | median -47.6 %, 99th -52.5 % |
| `engine:patched-content-load` | 274.38 / 307.61 / 307.61 | median -17.1 %, 99th -12.5 % |
| `engine:content-fingerprint` | 57.89 / 80.82 / 80.82 | median -29.8 %, 99th -15.4 % |
| `engine:core-load-8-worlds-from-content` | 17.37 / 18.08 / 18.08 | median -9.9 %, 99th -10.9 % |
| `engine:core-load` | 2.06 / 2.25 / 2.42 | median -19.7 %, 99th -19.7 % |
| `engine:rules-load` | 1.54 / 1.62 / 1.66 | median -8.2 %, 99th +20.0 % |
| `engine:modifier-load` | 2.47 / 2.62 / 2.74 | median -2.5 %, 99th +17.7 % |
| `engine:reload-under-load` | 1.87 / 2.89 / 16.63 | median -11.5 %, 99th -34.7 % |
| `engine:save-remap` | 80.88 / 102.20 / 102.20 | median +13.1 %, 99th +6.6 % |

A difference from a stored baseline is information and never fails a pass; `--against <commit>` is how a
slowdown is judged (`econ bench` usage text). Two differences are worth naming for the owner all the same:

- `save-remap`'s median is **+13.1 %** over its baseline, past the 10 % tolerance the report prints against.
  It is still 91.45 ms inside a 2000 ms budget, and its own 20 ms remap limit is met at 1.99 ms, so no budget
  is missed. The scenario decompresses 7.67 MB nine times a pass and its cost is dominated by that
  (`decompressNanoseconds` 753,676,400 over 9 loads = 83.7 ms each, 92 % of the measured time), which is the
  part most exposed to the owner's game competing for memory bandwidth - this run was taken while the machine
  was in use, inside the agent job. Nothing in this goal touched the save path; the baseline is not
  re-recorded and the budget is not loosened.
- `rules-load`'s and `modifier-load`'s 99th percentiles are +20.0 % and +17.7 % over baselines whose own
  99th percentiles sat within 6 % of their medians - a quiet-PC tail. Both medians are at or below baseline
  and both tails are inside their budgets (1.94 against 4.1 ms, 3.08 against 4.3 ms).

**`core-load` at 8 threads while content reloads (A1)**

The measured maximum was **3.20 ms**, against the **100 ms** maximum the owner set for this one scenario on
2026-12-18 (m3-hot-reload Q1) and, as it happens, inside the 13.9 ms this goal's own table asked for. The pass
collected once in each generation with 6.67 ms of total pause, far below the 91 ms worst tick of the ten
Release passes the owner ruled on; the hitch that answer was about did not land in this pass's measured ticks.
The scenario is held to the owner's figure rather than the table's, recorded as assumption A1 in
questions.md - the later, more specific decision, taken with the measurements in front of him. No
re-measurement on a quieter PC was needed: the scenario passed with 31x of headroom on the first run.

**Evidence**

- `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json` - exit 0, `"passed":50`,
  `"failed":0`, nothing on stderr.
- `dotnet test tests/Economicon.Content.Tests --filter "TestCategory!=Slow&(FullyQualifiedName~CompiledRuleAllocationTests|FullyQualifiedName~ValueModifiersAllocationTests|FullyQualifiedName~DefDatabaseTests.Get_EveryFieldKindOfEveryDefBySlotAndByReference)"`
  - `Passed! - Failed: 0, Passed: 6, Skipped: 0, Total: 6, Duration: 135 ms`.
- `pwsh -NoProfile -File scripts/check.ps1` - `GREEN in 32.5s` (build 7.9 s, fast tests 22.1 s, guard scan
  2.5 s), run before the task and again after it with no repository file changed outside `work/`.
- Looked at the run itself and not only its exit code: read the per-scenario objects of the JSON report for
  the twelve scenarios above - the baseline each was compared with, the counts (`defsHeldByTheWorlds`,
  `remapNanoseconds`, `reloadsApplied`, `defsFingerprinted`), the `produced` lines ("5200 packs ordered",
  "106000000 fields read", "in use 690 ms after the save, swap 4.4 us") and the parallel work each tick cut
  (`reload-under-load` and `core-load` both at 8 threads, 1,108 chunks of 1,024).

**Decisions**

No decision with a trade-off was taken: the budgets, the baselines and the three fast allocation proofs all
existed before this task, and the task's work was to run them at full size and account for each one. The one
judgement call, which figure `reload-under-load` is held to, was settled while planning and is recorded as
assumption A1; this task records the supersession beside the measurement as that assumption promised.

**Notes for review**

None: the guard scan reported no notes, and no file outside `work/m3-acceptance/` changed.

**Follow-ups**

- `benchmarks/baselines.jsonl` holds `engine:diag-load` twice, once under logicalProcessors 16 and once under
  32: the same PC seen from inside and outside the agent job is two machines to the baseline file. Only that
  one scenario has the 32 line, so nothing is read against the wrong key today, but a pass run outside the job
  would find no baseline for the other 49 scenarios. Not an acceptance item; worth a line to the owner if he
  ever runs the suite outside the job.
- `save-remap`'s median sits 13 % over a baseline taken on a quieter machine. If a later goal touches the save
  path it will be comparing against a baseline this run already exceeds; `--against <commit>` is the tool for
  that and no re-record is proposed here.

## 2026-12-19 — T3: the round trip read as content, and a comparison that cannot pass empty

**What changed**

Two gaps in what the epic is accepted on for the round trip and the four-build fingerprint comparison, each
closed with the test that catches it.

1. `tests/Economicon.Cli.Tests/ContentRoundTripTests.cs` (new) reads the round trip as content and not as a
   hash: the sample base pack loads, `CanonicalContent` writes the loaded defs back out as def files, those
   files load again, and the two databases are compared def by def (every def's `pack:name` and the slot the
   database gave it) and field by field (every printed field's path, kind, value and, for a reference, the
   slot it points at, through the public `DefPrinter.FieldsOf`). The existing
   `ContentFingerprintRoundTripTests` compares only fingerprints, and a fingerprint is a hash of the canonical
   text: a def or a field the writer drops is absent from the written files, absent from the reload and
   absent from both canonical texts, so the hashes agree and the test passes.
2. `.github/compare-trails.ps1` takes `-Required`, a comma-separated list of line names every arrived trail
   must carry with a non-empty `value=`. `.github/workflows/ci.yml` passes the two shipped-sample names to
   the fingerprint comparison. Four files are the same bytes whether or not `sample-fingerprints.ps1` ever
   appended its lines to them, so before this the job could be green having compared nothing about the sample
   base pack or that pack under the sample data mod.

`tests/Economicon.Quality.Tests/SampleFingerprintLines.cs` (new, internal) names the two lines once; the
script's tests, the comparison's tests and the workflow test now read the same two names.
`work/m3-acceptance/acceptance.md` row `2` names the new test, the comparison script and its tests, the
workflow test and the macOS gate's solution filter with the test that holds the filter to the solution.

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 53.5s` (build 29.7s, tests (fast) 21.2s, guard scan
  2.5s).
- `ContentRoundTripTests` (2 tests, 54 ms, fast tier): `RoundTrip_OfTheSampleBasePack_LoadsEveryDefAgainUnder
  TheSameNameAndSlot` and `..._LoadsEveryFieldOfEveryDefWithTheSameValue`. The bug they catch, proved by
  mutation: with `CanonicalContent.WriteFields` made to skip the field named `note`, the field test fails and
  all three fingerprint tests still pass (`Failed: 1, Passed: 3`). Without the mutation all four pass. The
  mutation was reverted with `git checkout --`.
- `CompareTrailsTests` (10 tests, 2 s, `[Category("Slow")]`): three added —
  `CompareTrails_WhenEveryRequiredLineCarriesAValue_ExitsZero`,
  `..._WhenARequiredLineIsInNoneOfTheFiles_ExitsRed_AndNamesTheLineAndTheFile` (four trails that are the same
  bytes and carry neither sample line: red, and it names each file and each line) and
  `..._WhenARequiredLineCarriesNoValue_ExitsRed_AndNamesThatLine`. The absent-artifact half of the acceptance
  item is the existing `..._WhenOneFileNeverArrived_...` and `..._WhenAFileArrivedEmpty_...`.
- `CiWorkflowTests.CheckWorkflow_HoldsTheFingerprintComparisonToBothSampleLinesOnFourMachines` reads the
  workflow step whole (its folded command spans lines) and holds it to `-Expected 4` and to both names.
  Proved by mutation: deleting the `-Required` line from `ci.yml` fails it; restored.
- Acceptance item 2's "runs in the three OS jobs": `Economicon.Cli.Tests` has no `[Category("Slow")]` test
  here, so the round trip runs in `check.ps1`, in `check.ps1 -Full` and in all three `check` matrix jobs; the
  macOS job runs `.github/macos-gate.slnf`, and `GateSolutionTests.MacGateFilter_HoldsEveryProjectOfThe
  Solution_ButTheTestsThatNeedAGpuDevice` holds that filter to every project but the six that need a GPU
  device, which is what puts `Economicon.Cli.Tests` in it.
- `AcceptanceRecordTests` green on the edited row (6 tests).

**Looked at, not only tested**

Ran the real thing by hand in a scratch folder, with the Debug CLI:
`econ hash-trail content --out fingerprint-linux-x64.txt`, then
`.github/sample-fingerprints.ps1 -Econ dotnet -Assembly <econ.dll> -Out <that file>`. The file came out 1,503
bytes over 6 lines, the last two being
`samples:base-pack value=0x1C6B718E74CE60AF pack=sample/1.0.0 module=... hash=0xBCC6A2DF4E02EC47` and
`samples:base-pack-and-data-mod value=0x48E80F017FB24D62 pack=sample/1.0.0 pack=sample.mod/1.0.0 module=...
hash=0x04CD84FCFF134759` — the mod's pack in the second and a different fingerprint, as it should be. Copied
to the four platform names and compared: `All 4 trails are the same bytes and carry every line that was
required`, exit 0. Cut every file back to its first two lines (the generated fixtures only) and compared
again: red, with `does not carry samples:base-pack` and `does not carry samples:base-pack-and-data-mod` named
for each of the four files — the case that used to pass. The scratch folder was deleted afterwards.

**Decisions**

Chose one comma-separated `-Required` string over a `[string[]]` parameter: `pwsh -NoProfile -File` hands a
script each argument as one string, so `-Required a,b` binds as the single element `a,b` and `-Required a b`
binds as `a` and drops `b`. Measured in this session with a two-line scratch script, both forms printing
`count=1`. The alternative is `-Command` in CI, which would change how every other step invokes the script.

Chose to compare the reloaded content through `DefPrinter.FieldsOf` over reading `BoundDef.Value` by
reflection: it is the engine's own visibility surface (the same one `econ content def` prints), so a field the
printer cannot reach is a visibility gap the test should also show, and no test-only reflection is introduced.
Routine: the repo already prints defs this way.

Defs are walked in slot order and not in `ContentLoad.Defs` order, because that order is the order the pack's
files were read in: the committed pack is four def files and the written canonical form is one file per pack,
so the orders differ while every def keeps its slot. Slots are what a reference and a save carry, so slot
order is the order worth comparing.

**Notes for review**

- `.github/compare-trails.ps1 : changed (CI)` — adds the `-Required` check above; the comparison could
  otherwise pass over four trails that never had the sample fingerprint lines appended.
- `.github/workflows/ci.yml : changed (CI)` — passes the two sample line names to that check in the
  fingerprint comparison step.

**Follow-ups**

- The required-line check reads a name as text and does not accept a wildcard; nothing in the repo passes one.
- `.github/compare-trails.ps1` names eight problems when four trails each lack both lines, one per file per
  line. That reads clearly in a CI log but is longer than it needs to be; a later goal could fold the ones
  that name every file into a single line.

## 2026-12-19 — T4: CI reads the shipped packs' content, not only their fingerprints

`.github/sample-validation.ps1` runs `econ content validate --json` twice on every CI machine, over the
sample base pack and over that pack with the sample data mod, and is red unless each load exits 0, reports no
content errors, says the defs were checked (not only the manifests read), lists every pack folder given with
the reason it sits where it does and after which pack, names at least one def with its pack, file and line,
and prints a fingerprint with its pack, module and content-hash parts. It prints what it read for both loads
whether it holds or refuses, so a CI log shows the load order and the fingerprint parts without a rerun. The
two by-hand commands are in the script's header.

It runs in both machine jobs: in `check` (all three OS runners) against the Release build's `econ.dll`, and in
`native-aot` against the published binary, so a stage that behaves differently once AOT-compiled is caught.
`CiWorkflowTests.Workflows_ReadTheSamplePacksOnEveryBuildWhoseFingerprintIsCompared` ties the two together:
every build whose fingerprint is compared must also have its content validated, with the same econ and the
same assembly, so a later job added for one and not the other is red.
`Workflows_PipeNothingOutOfTheContentCheck` keeps the step's exit code from being swallowed by a pipeline.

**Evidence**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 32.2s` (build 8.5s, fast tests 21.0s, guard scan 2.8s).
- `SampleValidationTests` (slow, 13 tests, 4 s): the real build over both loads exits 0 and accounts for both;
  ten `[TestCase]`s take one checked thing out of the real report and each is red with the thing named
  (`SampleValidation_WhenABuildStopsReportingOneOfTheThingsChecked_ExitsRed_AndNamesIt`); a load that exits
  non-zero over a sound report is red with its exit code; a build that cannot run at all is red.
- `CiWorkflowTests`: 8 passed. Red before the workflow steps existed, naming both missing builds.
- `AcceptanceRecordTests`: 9 passed, with the three new ones each proved red on its own fault — a stage
  renamed in the record, a stage naming a test method no longer in the repository, and a stage naming a test
  in a project the solution does not list (a probe class under a folder with no project, removed afterwards).

**Looked at it**

Ran the script by hand against the Debug build: exit 0, both loads printed. The base pack load lists
`pack sample/1.0.0 id-tie-break`, 1 pack, defs checked, fingerprint `0x1C6B718E74CE60AF` with content hash
`0xBCC6A2DF4E02EC47`. The modded load adds the second pack with reason `follows-dependency after sample`,
and its fingerprint `0x48E80F017FB24D62` (hash `0x04CD84FCFF134759`) differs, over 9 modules. An earlier run
printed "no reason" for every pack: the script's local `$packs` collided case-insensitively with its own
`[string[]]$Packs` parameter and coerced the pack objects to strings. Renamed to `$listed`.

Record: item 3's gap is closed (the CI jobs, the script and its two tests are now its proofs), and a
*Validation stages* table names, per stage, the test that places one fault exactly once with its pack, file
and IDs and the test that reports every fault of that stage in one run. All four "every fault" tests assert an
exact set of fault kinds, which is also what proves no follow-on error from a later stage arrives.
`SampleValidationTests` no longer spells the data pack's folder or ID: it finds the sample pack that brings
files and no code on disk, because no test file but the pack's own may name it (`SamplePackNamesTests`).

**Notes for review**

- `.github/sample-validation.ps1 : changed (CI)` — new script: the content check both machine jobs run.
- `.github/workflows/ci.yml : changed (CI)` — adds the `The shipped packs validate` step to `check` and to
  `native-aot`, after each job's fingerprint upload.

**Follow-ups**

- `.github/sample-fingerprints.ps1:45` builds its `-Assembly` splat as `[string[]]$beforeTheVerb = if (...)
  { ... } else { @() }`, which is `$null` when no assembly is given. Splatting `$null` passes nothing to a
  native command, so the `native-aot` call is unharmed, but passes one empty argument to a `.ps1`: the same
  idiom in the new script made every stand-in load read one pack too many until it was built in two steps.
  Worth making that script build its splat the same way before anything calls it with a script.
- The script names a pack's problems one per pack per missing thing; a load of many packs would print a long
  list. Nothing in the repo loads more than two.

## 2026-12-19 — T5: the content scenario as peers, and the data mod's trail on every system

**What changed**

Every piece of item 1 and item 3 already ran in CI; what was missing was anything holding them there. Three
cycles closed that, one per criterion.

- The peered sweep walks a folder, so it would stay green if the folder lost a scenario, lost a peer count or
  lost a system. `EveryScenarioAsPeersTests.TheScenariosTheRepoShips_LoadTheBasePackAloneAndWithAPackOverIt`
  reads every shipped scenario's resolved pack list and asserts one loads the base pack alone and one loads
  another pack over it, found by the base pack's own folder rather than by naming the data pack (which
  `SamplePackNamesTests` forbids outside the pack itself).
  `CiWorkflowTests.CheckWorkflow_PlaysTheShippedScenariosAsBothPeerCountsOnEverySystem` holds the
  `multi-peer` job to `-Folder scenarios`, `-Peers 2,4` and the three-system matrix. New helper `JobNamed`
  folds a job and all its steps into one line, beside the existing `StepNamed`.
- The engine-trail comparison passed no `-Required`, so four trails that all stopped writing the pack-rules
  section would compare equal and say nothing about the half of the trail that moves when a machine reads a
  pack's rules differently. `ci.yml`'s comparison step now requires both lines by name, taken from the new
  `PackRulesTrail.RequiredLines` so the workflow and the writer cannot drift;
  `CiWorkflowTests.CheckWorkflow_HoldsTheTrailComparisonToBothPackRulesLinesOnFourMachines` holds it there.
- `acceptance.md` gained a `## Session and replay refusals` table: the three things a refusal is about (a
  peer whose packs differ, a peer whose modules differ, a replay over other content), what each refusal must
  name, and the fourteen tests they are accepted on. Three new `AcceptanceRecordTests` hold the kinds to
  those three, every named test to still being declared, and every one of them to running in the full check.
  `StageRows` became `RowsUnder(heading)` so each table is read from its own section.

**Evidence**

- `check.ps1`: GREEN in 53.9s (build 29.0s, fast tests 22.0s, guard scan 2.8s) after the last cycle; green
  after each of the three.
- Each new test proved red by mutation and the mutation reverted: pointing `pack-mod-load.json` at the base
  pack alone; `-Peers 2` instead of `2,4`; dropping `macos-latest` from the `multi-peer` matrix only;
  `-Required` absent from the comparison step; renaming one refusal test in the record; commenting out
  `Economicon.Persistence.Tests` in `Economicon.slnx`.
- Looked at it through the CLI, not only the tests. `econ hash-trail engine` wrote
  `engine:pack-rules base-pack … ok 5d06b3db24715b5f` and
  `engine:pack-rules base-pack-and-mods … ok 72cee29595aeb644`: the data-mod load's hash differs from the
  base-only load's, which is what item 3's first half asks for. Copied to all four platform names,
  `compare-trails.ps1 … -Required "engine:pack-rules base-pack,engine:pack-rules base-pack-and-mods"` exited
  0 ("All 4 trails are the same bytes and carry every line that was required"); with the section stripped
  from all four it exited 1, naming each trail and each missing line. `econ run` played
  `scenarios/pack-load.json` and `scenarios/pack-mod-load.json` as 2 and as 4 peers: all four exited 0,
  "Compared 5 checkpoints of every peer's state: they agree."
- Item 2 needed no engine change: every refusal test it names already existed and already passes. The record
  now names them and proves the full check runs them.

### Decision: how the comparison recognises a required line's value (T5, 2026-12-19)
**Options:** (a) make `PackRulesTrail` write its hash as `value=<hex>` like the sample fingerprint lines, so
`compare-trails.ps1` keeps its one `' value=\S'` check — but that changes the trail's bytes, so the stored
reference trail and the shape every other trail section uses would both move, for the convenience of the
comparing script. (b) Generalise the check to both shapes a trail line has: a value under a key, or the
line's last field, with an empty `key=` counting as no value.
**Sources:** the two writers in this repo, `SampleFingerprintLines` (`value=` under a key) and
`PackRulesTrail.Section` (the hash as the last field); the pre-existing
`CompareTrailsTests.CompareTrails_WhenARequiredLineCarriesNoValue_ExitsRed_AndNamesThatLine`, which pins the
behaviour that must survive. The experiment: the new
`CompareTrails_WhenARequiredLineCarriesItsValueAsItsLastField_ExitsZero` failed against the old check and
passes against the new one, with all 11 `CompareTrails` tests green together.
**Chosen:** (b). The trail is the artefact the whole epic compares; a script that reads it must take the
shapes it has rather than ask it to change. The problem message is unchanged, so the empty-value case is
still reported the same way.

**Notes for review**

- `.github/compare-trails.ps1 : changed (CI)` — the required-line value check now accepts both shapes a
  trail line has (see the decision above); the empty-value case and its message are unchanged.
- `.github/workflows/ci.yml : changed (CI)` — the engine-trail comparison step gains `-Required` naming both
  pack-rules lines, so four trails that all lost that section are red instead of equal.

**Follow-ups**

- `JobNamed` and `StepNamed` both fold a region of the workflow into one line and differ only in how the
  region starts. If a third such reader appears they should share one helper.

## 2026-12-19 - T6: hold the changed-pack save cases in the full gate

The epic's two save items and the goal's third save case are now accounted for clause by clause, and the one
clause that had no executable proof at the save boundary is closed with a narrow test.

**What changed**

- `tests/Economicon.Persistence.Tests/SampleDataModLoadMissingContentTests.cs`:
  `ReadTheSave_OfASaveNamingAGonePacksContentButReferringToNone_RestoresOntoThisRunsNumbering`. Criterion 3
  ("a save referring to nothing from a removed pack still loads") was proved only at the sim layer
  (`SampleDataModRestoreRemapTests.Restore_OfASaveNamingContentOfAPackThatIsGoneButReferringToNone_LoadsOntoThisRunsNumbering`),
  which is handed a `SavedWorldState` and never the save's own header. The new test goes through
  `SaveLoad.ReadTheSave()` and `RestoreTheWorld()` over real save bytes, so the save's own pack list and the
  names in its ID table are in the path. It saves with the mod, refers only to `sample:thing-swap` (a base def
  whose dense ID the mod moves), loads over the base pack alone, and asserts the read is not refused, the
  reference comes back on this run's number for the same name, and the tick count is the saved one.
- `work/m3-acceptance/acceptance.md`: a new `## Changed-pack saves` table, one row per clause of items 5 and 6
  plus the third save case, each naming the tests as `<class>.<test>` and the gate that runs them. The rows in
  the main table name classes only, which says nothing about which clause a class's tests reach.
- `tests/Economicon.Quality.Tests/AcceptanceRecordTests.cs`: three tests over that table -
  `Record_AccountsForEveryCaseOfASaveWhosePacksChanged` (the eight cases, in order),
  `Record_NamesOnlyChangedPackSaveTestsStillInTheRepository` (every named test is still declared, and no case
  is accepted on none), and `Record_RunsEveryChangedPackSaveTestInTheGateItsCaseNames` (the gate cell is one
  of this repository's two, `check.ps1 -Full` runs every named test, and a case claiming the fast gate names
  no test the fast gate filters out). `OnlyTheFullCheckRuns` reads the attribute block above a test's or its
  class's declaration for `[Category("Slow")]`, which is what `check.ps1`'s `TestCategory!=Slow` filter drops.

**Evidence**

- `scripts/check.ps1`: `GREEN in 54.4s` (build 29.1s, fast tests 22.6s, guard scan 2.6s).
- Each new test was proved red by mutation and green after the revert:
  - `ContentRemap.WhatIsMissing` was changed to list a saved name whose pack is gone even with no reference to
    it (`referred > 0 || _currentOfSaved[saved] == Gone`), modelling a read refused by the names in the ID
    table rather than by the state's references:
    `ReadTheSave_OfASaveNamingAGonePacksContentButReferringToNone_...` failed on
    "nothing of the state is of the pack that is gone".
  - A case renamed a test it names to one no file declares: `Record_NamesOnlyChangedPackSaveTestsStillInTheRepository`
    failed with "no test file declares ...".
  - A case named a slow test beside the fast gate (`SpritesLoadScenarioTests.SpritesLoadScenario_StartedAndTicked_...`):
    `Record_RunsEveryChangedPackSaveTestInTheGateItsCaseNames` failed with "is marked slow, so check.ps1 does
    not run it".
  - A gate cell set to `dotnet test`: the same test failed with "which is neither of this repository's".
- Every test the table names is in the fast tier, so each case names `check.ps1`; the full gate runs them too.

**Looked at it through the CLI**

Two scenarios over the sample packs in a scratch folder (since removed), driven with the built `econ`:

- Saved with both packs, loaded over the base pack alone: exit `3`, and the listing was exactly
  `1 pack missing: sample.mod` with `sample.mod:thing-added: 1 in state, 0 in commands` and
  `sample.mod:thing-gated: 1 in state, 0 in commands`. `--json` carried the same under
  `"what":"save-content"` with `packs.total 1` and `ids.total 2`, each id with its `stateReferences` and
  `commandReferences`.
- Saved over the base pack alone, loaded with the mod added: exit `0`, three ticks ran, and the report said
  `World built from 2 packs: sample 1.0.0, sample.mod 1.0.0` beside `Save made with 1 pack: sample 1.0.0`.

**Decisions**

- Chose a per-clause table in the record over naming the tests inside the main table's rows: the main rows
  are one per epic item and already carry four class names each, and `AcceptanceRecordTests` can hold a
  separate table to its own shape (as it already does for the validation stages and the refusals). Cheap to
  fold back if the record is ever restructured.
- The gate cell is `check.ps1` for every case because every named test is fast. The test accepts
  `check.ps1 -Full` too, so a case can move a test to the slow tier without rewriting the check.

**Notes for review**

The three CI notes (`.github/compare-trails.ps1`, `.github/sample-validation.ps1`, `.github/workflows/ci.yml`)
are T4's and T5's, already explained in their entries; T6 changed no CI file.

**Follow-ups**

- The third save case has no `econ run` proof over the sample packs, because every def the sample data mod
  adds is referenced by the sample world's store. `RunSaveTests.Run_WithASaveMadeWithAPackNothingInItsStateNeeds_LoadsItAnyway`
  covers the CLI with a pack of its own; a sample pack whose content nothing references would let the sample
  mod prove it too.

## 2026-12-19 - T7: Account for every child's mod and visibility proof

The acceptance record now accounts for items 7 and 8 child by child, in two tables `AcceptanceRecordTests`
reads: *Mods* (twelve rows: the child, how its mod reaches a run, and the `<class>.<test>` pairs it is
accepted on) and *Visibility* (eleven rows: the child, the command its surface is read through, the tests of
that surface, and the tests of its bound, total and paging). Both tables were filled from a sweep of the
repository rather than from the row summaries above them: every `<class>.<test>` pair in them was confirmed
present before it was written down.

Seven tests hold the tables to the epic: the Mods table has a row per child of item 7 and one for this goal;
every row reaches its mod as a pack, through the public module API, or both; the Visibility table has a row
per child of item 8; every surface is read through a verb `src/Economicon.Cli/Verbs.cs` declares, with
`--json` on all but `econ call`, which answers with the served world's own JSON; every row is accepted on at
least one test, and a Visibility row on at least one bounding test as well; and every test either table names
is still declared and still run by `check.ps1 -Full`.

Each new test was proved by a planted fault in the record, reverted after: a dropped Mods row, a reach the
item does not accept, an empty reach cell, a verb the binary lacks, a command without `--json`, a renamed
test, a dropped Visibility row, a Mods row accepted on nothing, and a surface bounded by nothing - one
failure each. `Record_NamesOnlyChildProofTestsTheFullCheckRuns` could not be made red by an edit to the
record, because every test project is in the solution; it shares `TheFullCheckRuns` with the stage and
changed-pack rows, whose red steps T1 and T6 recorded.

Criterion 3, the two mods named nowhere they should not be, was already proved for the engine and the data
mod. `EngineSourcesNameNoModTests` now scans any folder, which added the base-pack half: the sample base pack
names the stand-in mod nowhere either, with a control test (its own `record MeasureDef` line) so a search
that found no file could not pass. Planting `// TestMod` in `samples/SampleBasePack/SampleDefs.cs` failed it;
reverting passed all four. The `git grep` evidence behind the record's claim, all four searches empty:

```
git grep -in "testmod" -- src
git grep -inE "sample\.mod|sampledatamod|SampleDataMod" -- src
git grep -inE "testmod|sample\.mod|sampledatamod" -- src/Economicon.Testing tests/Economicon.Testing*
git grep -inE "testmod|sample\.mod|sampledatamod" -- samples/SampleBasePack
```

Criterion 4 found one gap in the inventory: `8.m3-fingerprint`'s bounded-output clause had no test, because
the fingerprint's pack and module lists are deliberately unbounded - a list cut to the reader's page would
read as agreement between two machines that loaded different content
(`src/Economicon.Cli/ContentFingerprinted.cs`). `ContentValidateFingerprintTests.ContentValidate_WithAPageSmallerThanThePackSet_StillPrintsEveryPackOfTheFingerprint`
closes it: under `--limit 1` the fingerprint still names both packs. Planting `.Take(asked.Limit)` on that
list in `src/Economicon.Cli/ContentCommand.Fingerprint.cs` failed it. It builds its second pack with
`PackFolder` rather than using the sample data mod, so it can live beside the other fingerprint tests instead
of in a file named after that pack. `8.m3-world-content` looked like a second gap and is not:
`WorldDefQueryTests` proves both the total and the paging.

One change to an existing test file beyond the new tests: `Rows` now reads only the main table
(`TakeWhile` up to the first `## ` heading). The tables below it hold a backticked key in their first cell
too, so a sweep of the whole file took their rows for rows of the main table once *Mods* and *Visibility*
were added.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 54.2s (build 28.8s, tests (fast) 22.6s,
guard scan 2.7s). `AcceptanceRecordTests` 22 of 22. The three "Notes for review" lines are T4's and T5's CI
changes, already explained in their entries; T7 adds none.

**Looked at it.** `econ content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json
--limit 1` shows both claims of the fingerprint row at once: `packs` reports total 2, limit 1, one shown,
while `fingerprint.packs` still lists `sample 1.0.0` and `sample.mod 1.0.0`. `econ content ids ... --json
--limit 2 --skip 1` shows the ids row's own claim: total 11, skipped 1, limit 2, two entries shown.

**Follow-ups.** The record's main rows name test classes while these three tables name tests inside them;
nothing checks that a class named above still has a row below it accounting for the same child. T8 reads
every row anyway, so this is a note, not a task.

## Orchestrator review notes (2026-12-19, Codex mid-goal review)
- **Should fix before finishing:** `.github/compare-trails.ps1:115-116` accepts any non-empty suffix as a value, so `samples:base-pack pack=sample/1.0.0 hash=abc` (no fingerprint key) and `engine:pack-rules base-pack . ok` (no rules hash) both pass. Check for the specific required key (`fingerprint=`/the rules hash token) per line kind, and add tests for a missing key and a missing trailing hash.
- The engine-gate row in acceptance.md must cite the final full-gate result and the engine CI run ID before it says `met`.

## 2026-12-19 - T8: the milestone's verdict, with the game's run and the gates behind it

**What changed.** The acceptance record now answers every row. The main table gained a *Verdict* cell, all 30
rows read `met`, and item 10's proof is no longer a gap but the trading game's own CI run. A new `## The
result` section states the verdict for the owner in his own layer. `work/m3-acceptance/summary.md` was written:
the owner layer, what the goal built child by child, the game's run, the gates and the follow-ups.
`AcceptanceRecordTests` grew four tests that hold the record to its answers, and a `run:` proof kind.

**The trading game's gate against engine `main`** (goal.md, *Done when* 9; questions.md, A3). Run
**50484991570** of `tgg12321/tradegame-game`: the scheduled `check` workflow on that repository's `main`
(commit `ea0ed96478c8bc4966e527e95ff1d03827cc3dd7`), started 2026-12-19T12:03:18Z, **success** in 1m6s. Read
from the run's own log, not from the game's pinned version:

- the workflow's engine checkout on a schedule is `ref=main` (its other branch reads `engine-version.txt`);
- the run printed `engine: 4f2914df775b53e7ab38b1544a579813843b896c (asked for main)`;
- it ran `pwsh -NoProfile -File scripts/check.ps1 -Full` and reported `GREEN in 39.2s`.

`git merge-base --is-ancestor 4f2914df 47ccf7ba` succeeds, so the engine commit the game checked is an
ancestor of this repository's `main` (`docs: goal content-load-memory`, 2026-12-18). No file of the game's
repository is changed by this goal: its newest commit is the 2026-12-17 merge of its PR #1, which predates the
goal.

**The full gate** (goal.md, *Done when* 8). `pwsh -NoProfile -File scripts/check.ps1 -Full` on the owner's
9950X3D inside the agent job, 18:08:26Z to 18:22:23Z: **GREEN in 836.8s**, exit 0 (build 25.4 s, all tests
808.8 s, guard scan 2.6 s). Beside T1's before-time of **860 s, exit 1**: the goal costs the gate nothing
measurable, and T1's GPU frame-timing flake
(`FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime`) did not recur,
so there is nothing to raise with the owner on that count.

**The branch's CI** (goal.md, *Done when* 8). Run **50520993970** of `check` on `goal/m3-acceptance` at commit
`a3ca327b` - the last commit touching code or tests - is green in every job: `check (windows-latest)` 47m37s
(Windows x64), `check (ubuntu-latest)` 44m53s (Linux x64), `check (macos-latest)` 44m8s (macOS ARM64),
`native-aot` 4m16s, `full-size-acceptance` 2m26s, `multi-peer` on all three operating systems, and
`compare-trails` 10s, which is the cross-machine fingerprint and trail comparison. The commits after
`a3ca327b` change only this goal's notes.

**Every preceding child merged** (goal.md, *Approach* 0). On `origin/main` at `47ccf7ba`, each of the eleven
earlier children has every task passing in its plan.json and a summary.md: m3-content-packs 13/13,
m3-defs-binding 12/12, m3-defs-database 9/9, m3-fingerprint 13/13, m3-hot-reload 11/11,
m3-inheritance-patching 11/11, m3-rules-compile 10/10, m3-rules-world 10/10, m3-save-pack-changes 9/9,
m3-schema-session-checks 12/12, m3-world-content 14/14. This child completes the twelve when it merges.

**An earlier red job, diagnosed and not a regression.** Run 50519788430 (commit `2f7ed71f`) had
`full-size-acceptance` fail on
`AutosaveLoadAllocationTests.Saves_OfAWorldSixteenTimesTheSize_AllocateOnTheWritingThreadOnlyForTheirChunks`:
`a save of 20497169 bytes in 313 chunks has 10272 bytes to allocate ... But was: 10464`, all three readings
identical. Its three `check` jobs in that run were cancelled by the next push, not failed (the run's own
annotation says so), so only the one job counts. The test file is untouched by this branch; the branch's only
engine change is eight lines in `src/Economicon.Cli/PackRulesTrail.cs`; the same job was green on `main` at
`47ccf7ba`, this branch's base, three hours earlier (run 50502128905); it is green on run 50520993970 over the
same tree plus the record; and locally in Release it passes
(`dotnet test tests/Economicon.Cli.Tests -c Release --filter "FullyQualifiedName~AutosaveLoadAllocationTests"`,
1 passed in 4 s). So the failure is the hosted Linux runner's reading, not this goal's work. The excess is
exactly 14 chunk compressors' worth (10464 = 32 x 327, against 327 - 313 = 14 chunks more than the test counts),
which looks like a partial final chunk for every store rather than noise - listed as a follow-up, not fixed
here, because nothing in this goal reaches it and the fix would be to the test's bound, which is the owner's.

**Evidence.** `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~AcceptanceRecordTests"`:
red first (5 failed, 21 passed - the verdict cell plus the four new tests), then **26 passed, 0 failed**. Each
new test proved with a planted fault, one failure each over the committed green: a row's verdict changed to
`not yet` fails only `Record_AnswersEveryRowWithTheVerdictOfItsTask`; item 10's run put back as a gap fails
`Record_RestsNoItemItCallsMetOnAGap` (and the run test, whose subject then vanishes); the run named without its
id fails only `Record_NamesEveryRunOutsideThisRepositoryByItsRepositoryAndId`; `All 9` for `All 10` in the
verdict fails only `Record_TellsTheOwnerTheVerdictOverEveryRequirementTheEpicAsksFor`. Fast check **GREEN in
32.7s**; full gate **GREEN in 836.8s**.

**Decisions**

Chose a `run:` proof kind naming `<owner>` and `<name>` with the run id over a bare URL or a free-text note:
the record's other kinds are all checkable from this repository, and a run outside it cannot be, so the kind
itself says why item 10 is different while still giving a test something to hold (the id must be digits and the
repository must name an owner). Cheap to change: one constant and one regexp-free split.

Chose to keep the verdict as a cell in the main table over a second table of verdicts: a row and its verdict
are read together, and the table's reader already splits cells.

**Notes for review.** T8 adds none. The three standing notes are T4's and T5's, with their reasons in those
entries: `.github/sample-validation.ps1` and `.github/compare-trails.ps1` are CI scripts the goal wrote or
changed, and `.github/workflows/ci.yml` carries the jobs that run them.

**Follow-ups.**

- Nothing checks that a class named in the record's main rows still has a row in the **Mods** or **Visibility**
  tables; each direction is checked against the repository, not against the other (T7).
- The allocation bound above: whether a save's fixed part needs room for a partial final chunk per store.
- `main`'s nightly `bench` run 50502255865 is red at `47ccf7ba`, from before this branch, in its "Judge the
  engine suite against 019708a7" step. Outside this goal (its gate is `check`), but it wants diagnosing.

## Adversary round 1 (2026-12-19)

**Verdict: FIX FIRST**, on commit `c99e30de`. One blocking finding, eight notes, and the probe list below.
The reviewer's own full gate came back red twice on that commit, each time on a different timing-sensitive
test outside this branch's diff.

**Finding 1 (goal gap, accepted; T9 and Q1).** *Done when* 8 asks that `pwsh scripts/check.ps1 -Full` passes,
and this goal's product is the verdict that says it does. The record (acceptance.md, item 8) and the owner
layer of summary.md state it without qualification, yet the gate came back red in both of the reviewer's runs
on the owner's PC:

- `Economicon.Sim.Tests.PublicationHandoverScaleTests.SequenceLock_AtPublishLoadsSize_MakesItsReaderReadAgain`
  asserted `ReadsAgain` is greater than 0 and saw `-1212716572`. Confirmed in the source this session:
  `tests/Economicon.Sim.Tests/PublicationHandoverScaleTests.cs:150` declares the counter `internal int`, and
  line 178 increments it once per reader spin inside an unbounded `while (true)` retry loop, so a long spin
  under load passes `int.MaxValue` and wraps negative. The same symptom is already on record twice
  (`work/m3-save-pack-changes/summary.md`, red on `check (macos-latest)`; `work/m4-text/progress.md`,
  `-1242257067`), left as a follow-up both times. A `long` counter fixes the overflow without touching the
  assertion, so it is this goal's to fix: T9.
- `Economicon.Render.Tests.FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime`
  (`Expected: greater than 2.3888d But was: 2.1694d`). This is the same flake T1 recorded above, and T1 said
  that if it recurred in the final gate it was a flake to raise with the owner. T8's own run happened to be
  green, so it was never raised. Changing the ratio it asserts would loosen a check, which is the owner's
  call: parked as Q1. T9 does not wait on the answer; it qualifies the record and the summary honestly
  meanwhile, citing the green CI run.

Branch CI is green on the head this round reviewed: run **50526683603** of `check` on `c99e30de`, success.
The red gate is therefore a local-machine, timing-sensitive red, not a broken milestone -- but the record must
say so instead of claiming an unqualified pass.

**Notes fixed in this session** (no second review earned): the trading game's `main` commit was cited as
`28fb6ac5` in acceptance.md, progress.md and summary.md; `gh run view 50484991570 --repo tgg12321/tradegame-game`
gives `headSha ea0ed96478c8bc4966e527e95ff1d03827cc3dd7`, so all three now cite `ea0ed964` (the engine commit
the row actually depends on, `4f2914df`, was right). summary.md said `.github/sample-validation.ps1` runs the
seeded-fault cases, which it does not -- the gate's tests do, as the record already says. summary.md listed
the `full-size-acceptance` CI job among what this goal added; the job pre-dates the branch at `47ccf7ba`, and
what T2 added is the verdict test over it.

**Agreed, not disputed, and not this goal's to fix** (follow-ups, listed in the summary):

- `AcceptanceRecordTests.DeclaresTheTest` matches `<MethodName>(` anywhere in the class's source and does not
  require a `[Test]` attribute, so a commented-out method would satisfy it. The guard scan catches `[Ignore]`
  and `[Explicit]` separately, and nothing in the repo reaches this case.
- `econ bench engine --only engine:content-fingerprint` misses its 99th-percentile budget 3 runs out of 3
  (218.5 / 224.0 / 239.1 ms against 157.5 ms) because the cold first tick dominates that scenario's 11 samples
  when it is the only scenario run; the full suite the goal measures with passes 50 of 50. Pre-existing
  scenario shape, not this branch's code, and no gate runs `--only`.
- Nothing cross-checks the record's main rows against its **Mods** and **Visibility** sub-tables (already this
  goal's own follow-up from T7).
- Item 10 rests on a scheduled run in a repository no check here can reach; if that workflow stops running,
  nothing here goes red.

**Disagreements: none.** Two reviewer notes needed no change: A1 carries no `Owner review:` heading prefix
because it applies the owner's own later decision (`work/m3-hot-reload/questions.md`) rather than making a new
one, which the reviewer itself allowed; and goal.md's "How the owner will check it" commands live in
progress.md and the script headers, which the reviewer raised as a note -- T9 puts them in the summary's
Details, where the goal asked for them.

## Orchestrator notes (2026-12-19, after the lane exited with T9 open)
- Q1 is answered: best of several overdrawn frames, factor 8 unchanged. Implement it in T9 and record it as an Owner review assumption.
- The mid-goal review note above on `.github/compare-trails.ps1:115-116` is still unfixed (no commit touches it). Fix it in T9: require the fingerprint key on fingerprint lines and the rules hash on pack-rules lines, with tests for each missing case.

## 2026-12-19 — T9: the milestone's verdict made true on the owner's PC

Four changes, each its own commit, and the two full gates the item asks for.

**1. The sequence lock's retry counter is 64-bit** (`c2462a29`). `PublicationHandoverScaleTests`'s private
`SequenceLock` counted the reads it threw away in an `int`; the reader spins without a bound, so a spin that
ran for minutes under contention passed `int.MaxValue` and came back negative, failing
`SequenceLock_AtPublishLoadsSize_MakesItsReaderReadAgain` at `-1212716572` over a reader that had in fact
retried (Adversary round 1, Finding 1). `ReadsAgain` is now a `long`, and the new
`SequenceLock_CountsTheReadsItThrowsAway_InSixtyFourBits` asserts the counter's type, so narrowing it again is
red. The class passes in Release: 4 of 4 in 469 ms.

**2. The heavy-frame check reads its quietest frame** (`9c9122df`, assumption A5, answering Q1).
`FrameReportTests.EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime` draws the
overdrawn frame once as a warm-up and five more times and asserts the factor on the reading with the smallest
`CpuTimeToSubmit`; the factor of 8 and the assertion are unchanged. Measured in Release on the owner's PC:
quietest of five idle 0.024 ms CPU against a 1.804 ms frame (factor 75), quietest of five under 24 competing
spinners 0.025 ms against 1.803 ms (factor 72), where single readings in those same runs reached 0.168 ms.
Every reading goes to the test output, so a future failure shows its whole sample.

**3. A required trail line must carry the hash itself** (`d4ab70c4`, `40b7b61b`) — the mid-goal review note on
`.github/compare-trails.ps1:115-116`, which no earlier commit touched. The old check only asked for a field
after the line's name and for no empty key, so a fingerprint line that lost `value=` still had its packs,
modules and content hash, and a pack-rules line that lost the hash it ends on still had its counts and its
`ok`: four trails all missing the one number that moves between machines compare equal and prove nothing. The
check now requires sixteen hexadecimal digits under `value=` or as the line's last field.
`CompareTrails_WhenARequiredLineLostItsFingerprintKey_ExitsRed_AndNamesThatLine` and
`CompareTrails_WhenARequiredLineLostTheHashItEndsOn_ExitsRed_AndNamesThatLine` are red when the check is
removed.

The first form of that check was wrong and the CLI caught it before CI did: it demanded lower case and no
prefix, which is what `TrailRow.Hex` writes for pack-rules lines, but `ContentTrail.cs:65` writes a fingerprint
as `value=0x48E80F017FB24D62` — prefixed and upper case — so CI's fingerprint comparison would have gone red
over perfectly good trails. `CompareTrails_WhenARequiredLineCarriesTheHashInTheShapeEconPrints_ExitsZero`
fixes that shape in a test, and the check now accepts an optional `0x` in either case on either shape.

**4. The record says what the gate really does** (`8530a5e0`). `acceptance.md`'s row 1 now reads "and the full
gate green on the owner's PC", a paragraph after the table names CI's green branch run 50526683603 on
`c99e30de` beside the local gate and both timing-sensitive tests (with Q1/A5 for the drawing one), and *The
result* tells the owner in his own words that two checks measure time, that both were put right, and that
neither was made easier to pass. The verdict line still carries the count `AcceptanceRecordTests` holds it to;
26 of 26 pass.

**The two full gates, on the owner's PC, after the counter fix** (`pwsh -NoProfile -File scripts/check.ps1
-Full`, AMD Ryzen 9 9950X3D inside the agent job, the owner using the machine):

| Run | Started (UTC) | Build | Tests (all) | Guard scan | Result |
|-----|---------------|-------|-------------|------------|--------|
| 1 | 2026-12-19T20:11:14Z | 47.8s | 848.7s | 3.0s | **GREEN in 899.6s** |
| 2 | 2026-12-19T20:26:20Z | 21.5s | 813.9s | 2.7s | **GREEN in 838.1s** |

**No failure in either run**, so neither Adversary round 1 test reappeared and nothing else surfaced to close.
Both runs list the same three notes for review. The fast gate after the trail fix: GREEN in 69.2s (build
43.5s, fast tests 22.8s, guard scan 2.9s).

Goal.md item 8 asks for the full gate's time before and after the goal. Before the work (T1): 860 s, exit 1 on
the drawing check this task has now settled. At T8: 836.8 s, green. Now: 899.6 s and 838.1 s, green both
times. The gate grew by this goal's own tests and by nothing else; the spread between the two runs here is
wider than that growth, because the owner was using the machine.

**Looked at, not only tested.** `econ content validate samples/SampleBasePack/pack samples/SampleDataMod/pack
--json` prints `"fingerprint":{"value":"0x48E80F017FB24D62",...,"contentHash":"0x04CD84FCFF134759"}` with the
mod's patches visible per field (`chunkSize` from `sample.mod` `defs/changes.json:92`) — the shape that
exposed the casing fault above. Then both comparisons end to end over output the real producers wrote, four
copies each, in a scratch folder since removed: `.github/sample-fingerprints.ps1` →
`compare-trails.ps1 -Required "samples:base-pack,samples:base-pack-and-data-mod"` → *All 4 trails are the same
bytes and carry every line that was required*, exit 0; and `econ hash-trail engine` (whose lines read
`engine:pack-rules base-pack packs=1 defs=10 ticks=16 ok 5d06b3db24715b5f`) →
`compare-trails.ps1 -Required "engine:pack-rules base-pack,engine:pack-rules base-pack-and-mods"`, exit 0.

**Notes for review, with their reasons.** The three standing CI notes are unchanged in kind:
`.github/compare-trails.ps1` — this task's required-hash check, the mid-goal review note;
`.github/sample-validation.ps1` — T4's new content check both machine jobs run; `.github/workflows/ci.yml` —
T4's and T5's steps for those two scripts and the peered scenarios. No test was removed, renamed, skipped or
loosened by this task, and no analyzer setting or package version changed.

### The commands goal.md's *How the owner will check it* names (for the summary's Details)

Everything below runs in this checkout after `dotnet build src/Economicon.Cli -c Release --nologo`. The
engine's own gate is `pwsh -NoProfile -File scripts/check.ps1 -Full`.

**Sample validation** (owner check 2; the same script and arguments the Windows, Linux and macOS jobs run,
`.github/workflows/ci.yml:174`):

```
pwsh -NoProfile -File .github/sample-validation.ps1 -Econ dotnet -Assembly src/Economicon.Cli/bin/Release/net10.0/econ.dll
```

It makes the two loads by hand as well, each one documented and runnable on its own:

```
dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll content validate samples/SampleBasePack/pack --json
dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll content validate samples/SampleBasePack/pack samples/SampleDataMod/pack --json
```

Exit 0, `"ok":true`, every pack listed with the reason it sits where it does, defs carrying pack, file and
line, and a fingerprint with its pack, module and content-hash parts. The fault cases keep their diagnostics
through `ContentValidate*Tests`.

**The multi-peer scenario** (owner check 2; the `multi-peer` job's own command, `.github/workflows/ci.yml:206`,
in command mode because `-File` cannot bind two peer counts):

```
pwsh -NoProfile -Command "./.github/peered-scenarios.ps1 -Econ src/Economicon.Cli/bin/Release/net10.0/econ.dll -Folder scenarios -Peers 2,4 -Threads 2"
```

Exit 0: every scenario file in `scenarios/`, including `pack-load.json` and `pack-mod-load.json`, played as 2
and as 4 peers of one game with every peer agreeing at each checkpoint.

**The benchmark run** (owner check 3; Release, the owner's PC, `ECONOMICON_CI_ENTITIES` unset so every
scenario builds its full size):

```
dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll bench engine --json
```

Exit 0 with 50 of 50 scenarios passed, each inside its governing budget and carrying its stored baseline from
`benchmarks/baselines.jsonl` (T2's table above has every scenario's median, 99th percentile and maximum).

### Follow-ups noticed (not this goal's)

- Running the whole `Economicon.Quality.Tests` project on its own in Release makes
  `PublicApiGateTests.Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted`
  red, because its nested gates run four at a time on the same 16 cores and the nested fast suite then trips
  the 3 s per-test limit over `Help_AdvertisesOneFormatForEveryWriterTheEngineHas` (4.4s nested; 125 ms run on
  its own). Not a defect and not reachable from either gate: both full gates above ran that test green. A third
  contention-sensitive spot all the same, if the owner ever wants the per-test limit measured against CPU time
  rather than wall clock.

## Adversary round 2 (2026-12-19)

**Verdict: SHIP**, on commit `fd12773f`. No findings. Round 2 confirmed round 1's four fixes only, as the
workflow asks, each by reverting it in the reviewer's own worktree and watching the guarding test go red.

- **The 64-bit retry counter** (`c2462a29`): confirmed. Narrowed back to `int`,
  `SequenceLock_CountsTheReadsItThrowsAway_InSixtyFourBits` fails with
  `Expected: <System.Int64> But was: <System.Int32>`; restored, the class is 4 of 4 green including the
  assertion that failed in round 1.
- **The heavy frame's quietest reading** (`9c9122df`, A5): confirmed, and nothing loosened —
  `git show c99e30de:` against the head shows `AtLeastTimesTheCpuTime = 8` and the comparison byte-identical;
  only the sampling changed. The reviewer mutated the engine instead (`Renderer.SubmitAndWaitFor` returning
  CPU-to-submit as the frame time) and the test went red, so it still catches an engine that stops reporting a
  heavy frame above its CPU time. Unmutated in Release on the owner's PC: factor 81.
- **The required hash on every trail line** (`d4ab70c4`, `40b7b61b`): confirmed. With the check deleted, both
  "lost its hash" tests pass wrongly (`All 4 trails are the same bytes...`, exit 0); with the regex narrowed to
  bare lower case, only `CompareTrails_WhenARequiredLineCarriesTheHashInTheShapeEconPrints_ExitsZero` reddens.
  The reviewer also ran CI's two exact comparisons over real `econ hash-trail` and `sample-fingerprints.ps1`
  output copied to the four artifact names: exit 0 both times, so CI cannot redden over good trails.
- **The honest record** (`8530a5e0`): confirmed. `gh run view 50526683603` verifies the cited run
  (`success`, `headSha c99e30de...`); `AcceptanceRecordTests` 26 of 26. summary.md's owner layer is unchanged
  from `c99e30de` because the claim became true rather than being softened: both timed tests are fixed, the
  local gate is green on `fd12773f`, and Q1 is answered as A5, so nothing is left open.

**The full gate on the branch head**, `pwsh -NoProfile -File scripts/check.ps1 -Full` on the owner's PC at
`fd12773f` (the first gate to cover the trail fix `40b7b61b`): **GREEN in 851.7s** (build 42.7s, tests 806.4s,
guard scan 2.6s), with only the three standing CI notes.

**Disagreements: none.** The reviewer's two notes needed no change: the new counter test asserts the counter's
type rather than overflow behaviour, which is exactly what round 2 required of it (a behavioural proof would
have to spin past `int.MaxValue`); and Q1 keeps its `## Q` heading with an `**Answer:**` line beside the `## A5`
entry, which is how this repository has recorded every answered question.

**Follow-ups the round added** (not this goal's):

- The heavy-frame factor now rests on the quietest of five readings, so a GPU-side regression while the CPU
  side stays quiet would still pass; only the printed sample would show the drift.
- The reviewer's first fast check on a cold worktree reddened on
  `Help_AdvertisesOneFormatForEveryWriterTheEngineHas` at 4.8s against the 3s per-test limit and was green on
  re-run - the third contention-sensitive spot, already recorded as a follow-up under T9.
