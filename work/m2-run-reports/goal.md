# Runs that leave a full report: the module catalog, scenario files, `econ run` and `econ sweep` with run folders, hitch capture and `econ help --json`

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude under the owner's delegation of 2026-12-09 (overnight push; he reviews decisions after the fact), from the approved epic's Breakdown (child 3). No choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds only the guardrails
- **Parent:** m2-commands-persistence
- **Repo:** economicon

## For the owner
**Name:** Runs that leave a full report
**Summary:** Lets you or Claude run any test world with one command and get a full report: whether its checks held, how long each part took, and what was running whenever a moment went slow. Many worlds can also run at once, with one combined report.
**You'll get:**
- One command runs a test world and writes a full report
- Which part of the engine, or which mod, used the time
- Slow moments recorded with what was running at the time
- Many worlds run together, each with the same result as alone

## Why
Today `econ` can only benchmark (`bench`), describe itself (`info`) and run M0's fixed diagnostics workload
(`diag`). Nothing runs a world described in a file, checks what it ended with, or leaves a report another tool
can read. Design §9 defines that layer: `econ run <scenario>` writing `runs/<id>/` with `report.json`,
`log.jsonl` and an optional `trace.json`; `econ sweep` running many worlds in one process with an aggregated
report (design §4.5: "a sweep of 32 worlds is a normal workload"; the owner deferred a many-worlds target to M2
on 2026-12-06); hitch capture, so the cause of a slow tick is in the report and not guessed (placed in M2 by
`m0-diagnostics`, `m1-measurement` and the M1 epic); and `econ help --json`, "a self-describing command and
schema list" (placed in M2 by `m0-build-guarantees`). The epic puts this child early (*Approach*, step 2) so
every later M2 child proves itself with `econ run` and reads `report.json` instead of building a throwaway
harness: `m2-play-sessions` adds scripted commands to the scenario file, `m2-replays` records from every run,
`m2-diff-bisect` reads the hash trail, `m2-invariants-bundles` writes bundles from failed runs, `m2-queries-watches`
extends the assertion selector.

## Done when
Items and clauses marked **[waits]** need M1 work that may not be on `main` when this goal starts; their tasks
are planned after every task not marked [waits] (see *Approach*, step 0, for the blocking rule).
- [ ] **Module catalog and scenario files.** Every verb this goal adds runs through one entry point that takes a
      module catalog (module ID and version to the code that registers it). The `econ` binary's catalog holds
      only the engine's own synthetic modules; tests call the same entry point in-process with a catalog that
      adds `testmods/TestMod` and test-only modules, and no engine file names TestMod (`git grep` output in the
      summary). A scenario file has a format version, names its modules by ID and version, and gives the seed,
      the tick count, settings (checkpoint interval, hitch budget, hitch list limit, default page size; worker
      threads once `m1-jobs` is on `main`, see **Sweeps**) and assertions. Its format is documented with an
      example. A file naming a module the catalog lacks is refused before any tick runs, with exit code 2 and a
      message naming that module and its version; a module whose version differs from the catalog's is refused
      naming both versions (the rule is exact match). A file that is not readable, is not well-formed, has an
      unknown format version, lacks a required field, has an unknown field, or has a value of the wrong type or
      out of range is refused with exit code 2 and a message naming the file and the field or position; there
      is one test per reason. Parsing uses no reflection (source-generated contexts, as `EconJsonContext`
      already is).
- [ ] **Assertions by one selector.** A selector names state as the `pack:name` of a store, then a row, then a
      field (for entity components, an entity instead of a row). A scenario asserts that the world hash at a
      named tick equals a value, and that a selected value at a named tick (default: the last) equals a value.
      `report.json` lists every assertion with its selector, tick, expected and actual value and pass or fail;
      any failure makes the run exit 1. A selector naming a store, row or field that does not exist, or an
      assertion tick past the scenario's tick count, is refused before any tick runs with exit code 2, naming
      the selector and the part that is wrong; one test per part. **[waits]** Selectors on entity components
      need `m1-entities` on `main`.
- [ ] **Run folders and the report.** `econ run <scenario>` makes a new folder `runs/<id>/` (the runs folder is
      the `--runs` option, as in `econ diag`; an existing folder or file is never overwritten) holding:
      `report.json` with a format version, the engine version, the scenario and its modules with versions, the
      seed, pass or fail, each assertion, the whole tick's and each system's tick time as median, 99th
      percentile and maximum with each system attributed to its module, a summary of every registered metric
      series (at least its last, minimum and maximum value), the hash trail (the world hash at every checkpoint
      tick and at the last tick, each with its tick) and errors with tick and system; `log.jsonl`, where every
      line written during a tick carries `tick` and `system`; and `trace.json` only when asked. A test runs the
      same scenario twice and shows the two `log.jsonl` files are byte-identical and the two `report.json` files
      are identical except for a documented list of fields (times, captured hitches, the run ID and paths).
- [ ] **Verbs, exit codes and help.** `econ run`, `econ sweep` and `econ help` have `--json` output and design
      §9's exit codes: 0 ok, 1 a failed assertion, 2 a usage error (unknown verb or option, bad scenario file,
      refused module or selector), 3 an engine error. A test-only module whose system throws at tick N makes
      `econ run` exit 3 with `report.json` written, saying fail, and naming tick N, the system, its module and
      the exception's message; every log line written before the error is in `log.jsonl` (the log is flushed
      on failure), and every file in the run folder parses as complete JSON or JSON lines. There is a test for
      every code each of the three verbs can return. Printed output is bounded: `econ run --json` prints a short
      summary (pass or fail, the run folder, counts) whose lists (failed assertions, errors) show at most a
      default number of entries plus the total. `econ help --json` lists every verb the binary has (`bench`,
      `diag`, `info`, `run`, `sweep`, `help`) with its options and exit codes, and the file formats this goal
      defines (scenario file, `report.json`) with their format versions; it is built from the same table the
      binary dispatches by, and a test checks the list against the verbs the binary dispatches, so a verb
      without an entry, or an entry without a verb, fails it. An unknown verb exits 2 naming the verbs from
      that same list.
- [ ] **Hitch capture.** Hitch capture is an `econ run` option, on by default in debug runs as the epic defines
      them, with a hitch budget passed in (default 13.9 ms, design §9's hitch line). A tick that a test clock
      makes slower than the budget appears in `report.json` with its tick, its duration and its profiler zones
      (name, start, duration); ticks under the budget do not. A captured tick whose zones did not all fit in the
      profiler's ring reports how many it lost. The number of hitches kept in full has a limit passed in; past
      it hitches are only counted, and the report gives the total. The report writer flushes as it goes (M0
      follow-up): with the limit set to at least 10,000, a test that captures 10,000 hitches shows the bytes the
      writer buffers (reported by the writer) never exceed a fixed bound that does not depend on their number.
      After warm-up the threads that run the tick allocate exactly 0 bytes per tick with the report recording
      and hitch capture on, captured ticks included (checked with the `Economicon.Testing` allocation helper).
      **[waits]** Each zone's thread needs `m1-jobs` (worker thread IDs) on `main`.
- [ ] **A mod can use it.** `testmods/TestMod`, through the public API alone, ships a scenario file naming its
      module and asserting on its own table store by a `testmod:` selector, and registers one metric series (if
      it has none yet). A test runs the file through the entry point in-process with TestMod in the catalog:
      exit 0; `report.json` attributes TestMod's system time to TestMod's module and lists its metric series;
      the same file with one expected value changed exits 1 naming that assertion; the same file through the
      binary's catalog (without TestMod) exits 2 naming TestMod and its version.
- [ ] **[waits] Sweeps.** Needs `m1-jobs` on `main` (one pool shared by many worlds). The worker-thread setting
      and option take effect. `econ sweep <scenario> --seeds a..b` runs one world per seed in one process on one
      worker pool and writes `runs/<id>/` with an aggregated `report.json` (per world its seed, pass or fail,
      final hash, failed-assertion count and tick times; totals of worlds, passed and failed; the whole sweep's
      tick numbers) plus each world's own `report.json`. Every world runs even when another fails. It exits 3 if
      any world has an engine error, otherwise 1 if any world fails an assertion (both counts reported). A
      malformed or empty seed range exits 2. Each world's hash trail equals the trail `econ run` gives for the
      same seed alone, with 1 and with 8 worker threads, and `econ run` of one scenario gives the same hash
      trail and assertion results with 1 and with 8 worker threads. `econ sweep --json` lists worlds a default
      page at a time with the total and a way to ask for the next page; a test sweeps more worlds than one page.
      TestMod's scenario sweeps over 4 seeds in-process.
- [ ] **[waits] Benchmarks and the shipped scenario.** Needs `m1-acceptance` on `main` (`core-load`; and through
      it `m1-ci-hash-compare`'s regular-versus-NativeAOT comparison). The repo ships `core-load` as a scenario
      file, run by the binary's catalog. `econ bench` has the scenarios in *Performance*; on the owner's PC in
      Release each exits 0 within its budget at exactly 0 bytes per tick on the threads that run the tick, and
      each has a newly committed baseline for that PC. The numbers are in progress.md. In CI the NativeAOT job
      runs `econ run` on the `core-load` scenario file (at CI size) and exits 0 with the same hash trail as the
      regular build.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs and
      the NativeAOT job.

## Scope
**In:**
- The module catalog, the one CLI entry point that takes it, and the binary's catalog of engine synthetic
  modules (`core-load` once it is on `main`).
- The scenario file format, its documentation and parsing, refusal of unknown modules and versions; the
  selector and assertions on hashes, table store values and (once `m1-entities` lands) entity components.
- `econ run`: run folders, `report.json`, `log.jsonl`, optional `trace.json`, exit codes, bounded printed
  output, the error path with the log flushed on failure.
- Hitch capture: the hitch budget, capturing an over-budget tick's zones, and a report writer that flushes as
  it goes.
- `econ help --json` over every verb the binary has and the formats this goal defines, from the same table the
  binary dispatches by.
- `econ sweep` with an aggregated, paged report.
- The `core-load` scenario file; the bench scenarios in *Performance* and their baselines on the owner's PC;
  `econ run` in the NativeAOT CI job.
- TestMod's scenario file, its metric series and its in-process tests.
- Decision records for every choice under *Agents decide*.

**Out:**
- Scripted commands in the scenario file, the multi-slot scenario and running every world inside a session
  (`m2-play-sessions`); here `econ run` steps the world directly and `m2-play-sessions` moves it into a session.
- The replay file every run records, the per-store hash interval and `econ replay` (`m2-replays`).
- Failure bundles, invariants, and reporting M1's overflow failures as invariant failures (`m2-invariants-bundles`).
  Until then an exception escaping a tick, overflow included, is an engine error (exit 3).
- Snapshots kept in the run folder, `econ inspect`, queries and watches (`m2-snapshots`, `m2-queries-watches`), which
  extend this goal's selector; `econ diff`, `econ bisect` (`m2-diff-bisect`), which read this goal's hash trail;
  `econ serve` (`m2-control-api`); `econ run --peers` (`m2-multi-peer-checks`). Each of those verbs adds its own entry
  to `econ help --json` through the table this goal builds.
- Content packs in a scenario, per-pack time attribution, the content fingerprint and def schemas in
  `econ help --json` (M3); the pack list a report would carry is left out until then.
- Downsampling old metric data (design §9's ring buffers), the dev UI and its plots (M5).
- Changing `econ bench`'s or `econ diag`'s own behaviour or output, beyond listing them in `econ help --json`.
- Any change to `tradegame-game`.

## Decisions already made
- **One entry point, one catalog** (epic, *Decisions*): scenario, replay, save and bundle files name modules by
  ID and version; the binary's catalog holds only engine synthetic modules; tests add TestMod and test-only
  modules in-process; a file naming a module the catalog lacks is refused naming it and its version. M6's mod
  loader becomes one more source for the catalog.
- **Module versions match exactly** (Claude, 2026-12-09): a scenario naming a module at a version other than the
  catalog's is refused naming both, the same rule replays and multi-peer sessions apply to module lists (epic,
  *Done when*).
- **Scenario assertions** check hashes and store or entity values named by one selector (`pack:name`, row or
  entity, field); `m2-queries-watches` extends it into the query form, so there is one way to name state (epic).
- **CLI**: every verb has `--json` and exit codes 0, 1, 2, 3; every listing has a compact default, a limit,
  totals and paging (design §9, *Bounded output*).
- **Run artifacts**: `runs/<id>/` with `report.json` (pass or fail, assertions, timings per system, metrics
  summary, hash trail, errors with tick and system), `log.jsonl`, optional `trace.json` (design §9).
  `report.json` attributes each system's time to its module (design §9 *Profiling*; packs come in M3).
- **Hitch capture** records the profiler zones of a tick over budget, in dev builds (design §9) and test runs
  (epic, *Debug runs*); zones record only while a capture is on, one flag check otherwise (the diagnostics cost
  model, owner 2026-12-06, built by `m1-jobs`). A writer called while a world runs flushes as it goes (M0
  follow-up).
- **Debug runs** mean what the epic and M1's access check mean: Debug builds and every test run; off in
  `econ bench`'s Release runs unless a scenario turns a feature on.
- **Sweep**: many worlds in one process share one worker pool (design §4.5, built by `m1-jobs`).
- **Core and Sim read no wall clock; no static mutable state; background threads come from the host** (design
  §5). Times come from the `TimeProvider` the host hands in, as `Program` already passes to `econ bench` and
  `econ diag`.
- **NativeAOT-safe JSON**: System.Text.Json with source-generated contexts, no reflection (principle 8). No new
  package (design §11).
- **Engine numbers a game or mod would tune** (checkpoint interval, hitch budget, hitch list limit, default page
  size, worker threads) are passed in by whoever builds the world or run, so they can move into content in M3.
- **Code goes only into projects the design §3 diagram names**, under the dependency rule.
- **Performance is measured on the owner's PC** in Release by `econ bench`; allocation tests are exact.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. This child starts once `m1-world-schedule` and `m1-table-stores-hashing` are on `main`. It needs no other M2
   child. A task that needs other M1 work merges `origin/main` first; if that work is not on `main` yet, the
   task is marked blocked with the reason "waits on `<child>` reaching main" (not an owner question), and the
   orchestrating session restarts the autopilot when it lands. Waiting work: entity selectors on
   `m1-entities`; each zone's thread, the worker-thread setting and the sweep tasks on `m1-jobs`; the
   `core-load` scenario file, both bench scenarios and the NativeAOT `econ run` check on `m1-acceptance`.
   These are planned last.
1. The catalog, the entry point and the scenario file first, with test-only modules, so every later task
   runs through `econ run`'s real path.
2. `econ run` with the run folder, `report.json`, `log.jsonl`, `trace.json`, the exit codes and the error path.
3. Assertions and the selector on table stores.
4. Hitch capture, after a short spike measuring the zone count of a busy tick and where the writer writes.
5. `econ help --json` from the dispatch table; TestMod's scenario.
6. [waits] Entity selectors; zone threads; `econ sweep`; the `core-load` scenario file, the bench scenarios and
   the NativeAOT check.

Rejected: a separate test harness for each later child (the epic chose to build the CLI early); writing the
whole report once at the end from memory (memory grows with the run, and M0 measured its trace and metric
writers holding over three times the file size: 17.6 MB for a 5.5 MB trace); a help list kept by hand beside
the dispatch (it drifts; one table serves both).

## Performance
Measured on the owner's PC by `econ bench`, Release build, exactly 0 bytes per tick after warm-up on the threads
that run the tick.

| Child | Scenario | Budget | Where the number comes from |
|-------|----------|--------|-----------------------------|
| 3 `m2-run-reports` | `core-load` under `econ run` with the report recording and hitch capture on | per-tick numbers within the M1 regression budget of `core-load` under `econ bench` | M1 budget |
| 3 `m2-run-reports` | `sweep-load`: `econ sweep` of 32 `core-load` worlds, seeds 1 to 32, 100 ticks, one pool of 8 workers | total time ≤ 1.1 × the sum of each world run alone on the same pool; each world's trail equals its solo trail | provisional (design §4.5 sets the 32; the owner deferred a many-worlds target to M2 on 2026-12-06) |

How they are measured: the first row is its own bench scenario (name the agents' choice) that runs `core-load`
through `econ run`'s path (report recording, `log.jsonl` written, hitch capture on). In the same bench run as
plain `core-load`, its median and 99th-percentile tick must be within `econ bench`'s regression tolerances
(`m1-measurement`: 10 % and 25 %) of plain `core-load`'s, and it has its own baseline. The second times the
sweep and, in the same bench run, each world alone on the same pool, and fails if any world's trail differs.
Both wait on `m1-acceptance` (`core-load`), and the second also on `m1-jobs`.

Provisional budgets follow the epic's rule: measure early; a budget that is met stands; agents may tighten one,
never loosen it; one that cannot be met is parked as a question with the measurements, and tasks that do not
depend on it go on. Speed measured while other lanes run is judged as measured: a pass stands; a miss is
re-measured once the PC is quieter before it counts. Parsing a scenario file and writing the final report
happen once per run, outside the tick, and have no budget. Developer loop: no new limit; each fast test stays
within the gate's 1 s; sweeps and full-size runs go in the slow tier; CI may run smaller worlds, since equality
is what CI proves. The summary states the full gate's time before and after.

## Moddability
No packs until M3 and no mod loader until M6: a mod is a C# assembly on the public API, put in the module
catalog by a test and run in-process; `testmods/TestMod` plays that part. What it reaches:
- **Scenarios:** a scenario file is data naming its modules by ID and version; a mod ships its own, run by
  `econ run` and `econ sweep` once its module is in the catalog.
- **Assertions:** a mod's stores (and, once `m1-entities` lands, its components) are reached by the selector
  through their `pack:name`, with no registration beyond the store itself.
- **Reports:** a mod's systems' times are attributed to its module, and its metric series appear in the metrics
  summary, exactly as the engine's.
- **Refusal:** a scenario that needs a mod the catalog lacks is refused naming the mod and its version.
- Engine numbers a game or mod would tune (checkpoint interval, hitch budget, hitch list limit, default page
  size, worker threads) are scenario settings or options, never constants buried in the runner.
- No hooks, callbacks or options are added for modders.
Proof: the *Done when* item "A mod can use it" and TestMod's sweep under "Sweeps".

## Visibility
This goal is how later work is seen. Every run leaves `runs/<id>/report.json` and `log.jsonl` as JSON an agent
reads; `econ run --json` and `econ sweep --json` print a bounded summary with totals and paging; `econ help
--json` tells an agent which verbs, options, exit codes and file formats exist without reading code; a slow
tick's zones are in the report; an engine error names its tick, system and module. Agents use `econ run` on
what they build in this goal (TestMod's scenario, `core-load`), not only the tests, and quote a report in
progress.md.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the catalog's form (default: a list of module ID, version
and the code that registers it); which diagram project hosts the scenario runner and the catalog within the
dependency rule (default: `Economicon.Cli`); the scenario file's format and field names (default: JSON through a
source-generated context, unknown fields refused) and the folder shipped scenario files live in; the selector's
text form, how expected values of each field type are written, and any assertion kinds beyond equality that this
goal's own scenarios need; the run folder ID (never reused, never overwriting); `report.json`'s field names and
the documented list of fields that may differ between identical runs; how per-system median, 99th percentile
and maximum are computed with no allocation per tick and bounded memory on long runs (with the precision stated
in the decision record); the default checkpoint interval (default: 100 ticks), hitch budget (default: 13.9 ms),
hitch list limit, profiler ring size and page size; how the report writer flushes and on which thread it
writes; option names; the exit code for each refusal within design §9's four (default: 2 for anything wrong
with the command line, the scenario file, a module or a selector); the human-readable output without `--json`;
the sweep folder's layout and the default worker count (default: cores − 1, from the host, design §4.5); the
first bench scenario's name; how help and dispatch share one table.
**Owner decides (park in questions.md):** loosening any budget, provisional or not; re-recording an existing
baseline; any package; anything that weakens a check; any departure from the design, including a project the
design §3 diagram does not have.

## Risks and unknowns
- **M1 is still landing.** The world, each system's tick time, the metric sampling, the store interface and the
  hash trail come from `m1-world-schedule` and `m1-table-stores-hashing`; entities, the shared pool, worker
  thread IDs, the capture switch and `core-load` come later. Use the shapes that shipped, not the ones guessed
  here, and follow the blocking rule in *Approach*, step 0.
- **Hitch capture needs the slow tick's zones.** `Profiler`'s ring has a capacity passed in, and a full ring
  overwrites its oldest records and counts what it lost; a tick with more zones than the ring loses its first
  ones. `ZoneRecord` holds no thread today. Spike first: measure the zone count of a busy tick, size the ring
  from it, and report how many zones a captured tick lost.
- **Writing during the run.** M0 measured the log's file write on the tick's thread at 476 to 630 µs on an idle
  NVMe and unbounded on a slow disk, and its trace and metric writers holding the whole file in memory. The
  report writer must flush in bounded pieces without allocating per tick or stalling a tick; measure where it
  writes. `m1-jobs` moves log file writes off the tick thread; reuse that path if it is on `main`.
- **Percentiles without allocation.** Exact percentiles over every tick of a long run need memory that grows
  with the run; a fixed-size method trades precision. Measure and record the choice.
- **NativeAOT and JSON.** Reflection-based serialization breaks under NativeAOT; the NativeAOT job today runs
  only `econ info --json`, and the `econ run` check added here catches it once `core-load` ships.
- **The scenario file and the report are read by every later M2 child** (commands, replays, bisect, bundles,
  queries); costly to change once they build on them. Version both formats from the first task.
- **CI time:** sweeps of many worlds on small runners. Keep CI sizes small.
- **Context size.** Plan each spike and its implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- run <the core-load scenario file, named in the summary> --json`:
   exit code 0; open `runs/<id>/report.json` and see each system's times by module and the hash trail.
3. `dotnet run --project src/Economicon.Cli -- sweep <the same file> --seeds 1..32 --json`: exit code 0, one
   page of worlds and the total.
4. `dotnet run --project src/Economicon.Cli -- help --json`: every verb with its options and exit codes.
5. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`: exit
   code 0, both *Performance* scenarios listed with their numbers and baselines.
6. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
