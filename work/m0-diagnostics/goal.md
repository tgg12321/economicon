# The engine reports on itself: logging, metrics and profiler zones, one `econ` verb and its run folder

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-05 by Claude from the approved epic, under the owner's delegation of that day (he stepped away and asked for the work to continue without him)
- **Parent:** m0-foundations
- **Repo:** economicon

## For the owner
**Name:** The engine reports on itself
**Summary:** Before the game world exists, the engine needs ways to report on itself: logs that say where and when, measurements over time, and a timeline of where time went. This builds all three, cheap enough not to slow the game, and one command that runs them.
**You'll get:**
- Logs that say which world, moment and part of the game wrote each line
- Measurements over time and a timeline of where time went
- No wasted memory, and all of it within a strict speed budget
- Mods can add their own logs, measurements and timings

## Why
M1's world, schedule and systems need somewhere to report: a log line that says which world, tick and system
wrote it, metric series a run can be judged by, and a trace that shows where time went (design §9). None of
the three exists. This goal builds the thin working slice of each in `Economicon.Core`, reachable through the
same public API a mod will use, and one `econ` verb that drives all three so an agent can see the output as
files. It is the second child of the `m0-foundations` epic and completes M0.

## Done when
- [ ] One `econ` verb runs a fixed built-in workload and writes `runs/<id>/` with `log.jsonl` (one JSON object
      per line carrying `world`, `tick`, `system`, a level and a message), the sampled metric series as JSON,
      and `trace.json` in Chrome-trace format. With `--json` it prints one JSON object with the run id and the
      three paths and exits 0. A test runs the verb and parses all three files.
- [ ] Two runs of the verb with the same arguments give byte-identical `log.jsonl` and metric files (a test
      compares them).
- [ ] Fast-tier allocation tests show zero bytes allocated per log call, per metric sample and per profiler
      zone after warm-up, and zero bytes per tick of the `diag-load` scenario after its warm-up ticks.
- [ ] The `diag-load` benchmark (see *Performance*) meets its budget on the owner's PC: median at most 200 µs
      per tick, 99th percentile at most 400 µs, maximum at most 2 ms. The numbers of three runs are in
      progress.md.
- [ ] A test assembly that references only `Economicon.Core`'s public API (no `InternalsVisibleTo`) registers
      its own metric `testmod:widgets`, logs under its own category and opens its own zone, and all three
      appear in the verb's output files.
- [ ] The NativeAOT CI job runs the verb on the published binary and on the JIT build on the same runner and
      fails unless `log.jsonl` and the metric file are byte-identical between the two.
- [ ] `work/m0-diagnostics/progress.md` holds a decision record for each of logging, metrics and profiling:
      at least two options compared, links to the sources opened, measurements where taken, and the reason for
      the choice.
- [ ] `pwsh scripts/check.ps1 -Full` is green here; `pwsh scripts/check.ps1 -Full` is green in
      `../tradegame-game` built against this worktree (`-p:EngineRoot=<this worktree>/` where its gate takes
      it, otherwise its build and test commands with that property), with no file in that repo changed; CI on
      the goal branch is green (three OS jobs and the NativeAOT job); and `check.ps1` without `-Full` finishes
      in at most 6 s on the owner's PC in the warm loop (three runs recorded in progress.md).

## Scope
**In:**
- Logging through the `Microsoft.Extensions.Logging` API with source-generated log methods, into our own JSONL
  sink that adds `world`, `tick` and `system` context.
- Metrics: `System.Diagnostics.Metrics` instruments, sampled once per tick into fixed-size ring buffers and
  written out as JSON.
- Profiler zones opened by name and written as Chrome-trace JSON.
- One `econ` verb that runs a built-in workload through all three and writes the run folder.
- The allocation tests, the `diag-load` benchmark and the three decision records.
- The public-API-only test assembly standing in for a mod.
- The NativeAOT job extended to compare the verb's output between JIT and NativeAOT.
- The declared public API files (`PublicAPI.*.txt`) updated for the new public types.

**Out:**
- World, ticks as a simulation concept, the schedule, per-system timing, hitch capture and invariants (M1, M2).
  The verb's workload is a plain loop that supplies `world`, `tick` and `system` values itself.
- The `entity` log field, a human-readable console sink, downsampling of older metric data, live metric views,
  `report.json` and failure bundles (M1, M2, M5).
- Compiling zones out of a retail build: no retail configuration exists yet. The zone API must not rule it out.
- Any other `econ` verb (`run`, `sweep`, `bench`, `inspect`, `help --json`, ...).
- The `Economicon.Testing` allocation helper, `econ bench`, stored baselines and the nightly benchmark job
  (M1). The allocation tests here measure directly.
- The `Economicon.Analyzers` project (M1). Content packs (M3). The mod SDK (M6).
- Comparing `trace.json` between runs or between JIT and NativeAOT: it holds measured times.
- Any commit in `tradegame-game`.

## Decisions already made
- **Logging uses the `Microsoft.Extensions.Logging` API with source-generated log methods and our own sinks;
  metrics use `System.Diagnostics.Metrics`; traces are Chrome-trace JSON** (design §9, §11; owner, in the epic).
- **`Economicon.Core` stays tier L with no exception to `quality/BannedSymbols.Sim.txt`.** It never reads a
  wall clock itself. How the profiler gets its time without one is the first thing to research.
- **Log lines and metric files carry the tick, never wall-clock time**, so they are identical between runs and
  between JIT and NativeAOT. Measured times appear only in `trace.json`.
- **No static mutable state** (principle 4) and **no reflection-based serialization** (principle 8): JSON is
  written with source-generated `System.Text.Json` or a hand-written writer.
- **Metric names are namespaced `pack:name`** (for example `testmod:widgets`; owner, in the epic).
- **The run folder is `runs/<id>/`** (design §9; already git-ignored).
- **The public API is checked by `Microsoft.CodeAnalysis.PublicApiAnalyzers`** (design §12 as amended on
  2026-12-05): every new public type and member is declared in `Economicon.Core`'s `PublicAPI.*.txt` files.
  Verify is not used.
- **Developer-loop time is judged in minutes, not seconds** (owner, 2026-12-05); frame, tick and allocation
  budgets are exact.
- **Tests that build a project or run the published binary are in the slow tier** and use the build harness
  `m0-build-guarantees` added.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*): logging, metrics and
  profiling each get a decision record before the code is written. Prior art is evidence for trade-offs, never
  something to copy.

## Approach
Build the thinnest slice of each of the three that the M1 systems can report through, and prove it from the
outside: the verb's files, the allocation tests, the benchmark, the published NativeAOT binary and an assembly
that sees only the public API. Research comes first for each mechanism, because the obvious way to do each
(a wall clock in Core, a `MeterListener` callback per measurement, string formatting per log line) may break
tier L, the zero-allocation rule or the budget. Rejected: a full skeleton with empty interfaces for everything
design §9 names (speculative, nothing to test); a separate diagnostics assembly (design §3 puts logging,
metrics and profiling in `Economicon.Core`).

## Performance
Scenario `diag-load`, Release build on the owner's PC: 10,000 ticks after 100 warm-up ticks; each tick opens
1,000 profiler zones, records 1,000 metric values across 100 series and writes 100 log lines to the JSONL sink.
- Zero bytes allocated per tick after warm-up (exact; a fast-tier test).
- Time added per tick: median at most 200 µs, 99th percentile at most 400 µs, maximum at most 2 ms.
- The fast gate (`check.ps1` without `-Full`) finishes in at most 6 s in the warm loop; the slow tier grows by
  at most 60 s on the owner's PC.
The tick numbers come from the frame budget (3% of a 6.9 ms frame), not from a measurement. Measure early. If
the research shows one cannot be met, changing it is the owner's decision: park the question with the
evidence and keep working on the tasks that do not depend on it.

## Moddability
No content yet (packs arrive in M3), so there are no defs or patch operations. What a C# mod reaches is the
same public API the engine's own code uses:
- **Metrics:** a mod registers its own instruments under a namespaced name; they are sampled and written out
  exactly like the engine's.
- **Logging:** a mod logs under its own category through the standard logging API, and its lines carry the
  same context fields.
- **Profiling:** a mod opens zones by name, and they appear in the trace.
- No hooks, callbacks or options are added for modders.
Proof: the *Done when* item with the test assembly that references only the public API. It stands in for a
test pack until packs exist.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** internal naming and file layout; the public type and
member names; the name of the verb, its arguments and how the run id is formed; the shape of the metric file
and of the `--json` summary beyond the fields listed; what the built-in workload does; how the profiler gets
its time; ring buffer sizes; whether the benchmark is BenchmarkDotNet or a slow-tier timing test; which
logging package is added and whether it is referenced by `Economicon.Core` or only by the host; how the public-
API-only test assembly is built and loaded.
**Owner decides (park in questions.md):** changing a number in *Performance*; an owner-controlled file not
granted below; changing or removing an existing line in a granted file; any package other than the logging
package; anything that weakens a check; any departure from the design doc beyond those the epic lists.

## Owner files this goal may change
- `quality/Packages.props`: add the logging package the research picks (`Microsoft.Extensions.Logging.Abstractions` or the package that carries the same API)
- `.github/workflows/ci.yml`: extend the NativeAOT job to run the verb and compare its output with the JIT build's
- `src/**/PublicAPI.*.txt`: declare the new public API of `Economicon.Core`

## Risks and unknowns
- The profiler needs elapsed time and `Stopwatch` is banned in tier L `Economicon.Core`: research and spike
  this first.
- `System.Diagnostics.Metrics` delivers measurements through listener callbacks; whether that path is
  allocation-free and fast enough for 1,000 values a tick is unmeasured. Spike it against the budget before
  building on it.
- Source-generated log methods avoid boxing, but the path from the logger to a JSONL line (scopes for `world`,
  `tick`, `system`; UTF-8 writing; flushing) can still allocate. Measure it.
- The `diag-load` budget is unmeasured. Get a first number in the first tasks, not the last.
- The logging package under NativeAOT trimming: prove the published binary writes the same lines early.
- A granted file is still held to the build guards: it may gain lines, never lose or change an existing one.
- Tasks that grow past one session's context (two did in `m0-build-guarantees`, at 218k and 260k tokens): plan
  the research spike and the implementation of each mechanism as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. Run the diagnostics verb with `--json` (`dotnet run --project src/Economicon.Cli -- <verb> --json`), open
   the `runs/<id>/` folder it prints, read `log.jsonl` and the metric file, and drop `trace.json` into
   ui.perfetto.dev.
3. Run it twice and compare the two `log.jsonl` files: identical.
4. The benchmark numbers and the three decision records in `work/m0-diagnostics/progress.md`.
5. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
