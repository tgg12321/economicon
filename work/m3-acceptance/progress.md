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
