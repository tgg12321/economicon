# M0 foundations: the build enforces the engine's guarantees, and the engine can report on itself

- **Status:** approved
- **Size:** epic
- **Created:** 2026-12-05 with the owner
- **Amended:** 2026-12-05 by the owner: the public API check is Microsoft's public-API analyzer with declared API files, not a golden file written with Verify
- **Repo:** economicon

## For the owner
**Name:** Safety checks and self-reporting
**Summary:** The groundwork everything else stands on. The build now refuses code that would break the engine's promises, such as running the same on every machine, and the engine can log, measure and time itself so agents can check their own work.
**You'll get:**
- Code that breaks the engine's rules fails to build
- Changes to what games and mods can use are flagged
- Logs, measurements and timings from every run
- Mods can log, measure and time their own code
**Parts:**
- `m0-build-guarantees`: The build catches rule-breaking code
- `m0-diagnostics`: The engine reports on itself

## Why
Design §13 defines M0 as the base every later milestone stands on. The layout, the 3-OS CI and the
banned-API lists exist, but nothing proves a banned call fails the build, a simulation assembly's tier
cannot be read at run time, a public API change is invisible, AOT compatibility is unchecked, and there is
no logging, metrics or profiling for M1's systems to report through. This epic closes those gaps. Its first
child is also the first real run of the autopilot, so it doubles as the workflow's shakedown.

## Done when
- [ ] Both child goals are merged and CI on `main` is green on Windows x64, Linux x64 and macOS ARM64.
- [ ] A test builds a tier L project containing a call listed in `quality/BannedSymbols.Sim.txt` and the
      build fails with RS0030 naming the symbol; the same source in a project with no tier builds. A call
      listed in `quality/BannedSymbols.txt` fails in both.
- [ ] Every assembly built with `<EconomiconSimTier>` carries `[SimAssembly]` with its tier: a test reads
      `L` from `Economicon.Core` and finds no stamp on an assembly without the property, and
      `econ info --json` lists each engine assembly with its tier.
- [ ] With a public type or member added to, removed from or changed in `Economicon.Core` and the declared
      API files untouched, `check.ps1` exits 1 and names the difference; with the change reverted it exits 0.
- [ ] CI has a job that publishes `econ` with NativeAOT (trim and AOT warnings are errors), runs the
      diagnostics verb, and fails unless its `log.jsonl` and metric values are byte-identical to the JIT
      build's.
- [ ] One `econ` verb runs a fixed built-in workload and writes `runs/<id>/` with `log.jsonl` (one JSON
      object per line carrying `world`, `tick`, `system`, level and message), the sampled metric series as
      JSON, and `trace.json` in Chrome-trace format; `--json` prints a summary with the paths. A test
      parses all three.
- [ ] Allocation tests show zero bytes allocated per log call, metric sample and profiler zone after
      warm-up, and the benchmark meets the budget in *Performance*.
- [ ] A test assembly that references only `Economicon.Core`'s public API registers its own metric
      `testmod:widgets`, logs under its own category and opens its own zone, and all three appear in the
      verb's outputs.
- [ ] `work/m0-diagnostics/progress.md` holds a decision record for each of logging, metrics and profiling:
      at least two options compared, links to the sources consulted, measurements where taken, and the
      reason for the choice.
- [ ] `pwsh scripts/check.ps1 -Full` passes in `tradegame-game` with the changed shared build settings.

## Scope
**In:**
- The `[SimAssembly]` stamp, generated from `<EconomiconSimTier>`, readable at run time and shown by
  `econ info --json`.
- Tests that prove both banned-symbol lists fail the build where they apply.
- The declared public API of `Economicon.Core`, checked by the build.
- The NativeAOT publish job in CI.
- Logging through the `Microsoft.Extensions.Logging` API into our own JSONL sink with `world`, `tick` and
  `system` context.
- Metrics: `System.Diagnostics.Metrics` instruments sampled into fixed-size ring buffers.
- Profiler zones written as Chrome-trace JSON.
- One `econ` verb that runs a built-in workload through all three and writes the run folder.
- Allocation tests and one benchmark for the three, and the decision records.

**Out:**
- Splitting the agent workflow into its own repo, and the file-driven agent dashboard and kanban board
  (planned for after M0, as their own goal).
- The workflow change that lets a goal grant owner-file edits, log assumptions and continue, and require
  research (done with the owner before the first child runs, not a child of this epic).
- The `Economicon.Analyzers` project and the custom determinism analyzers (M1).
- World, ticks, the schedule, per-system timing, hitch capture and invariants (M1, M2).
- The `entity` log field, a human-readable console sink, downsampling of older metric data, live metric
  views, `report.json` and failure bundles (M1, M2, M5).
- State-hash comparison between JIT and NativeAOT and across platforms (M1).
- Every other `econ` verb in design §9 (`run`, `sweep`, `bench`, `inspect`, `help --json`, ...).
- The `Economicon.Testing` allocation helper, `econ bench`, stored baselines and the nightly benchmark
  job (M1). M0's allocation tests measure directly.
- Content packs (M3) and the mod SDK package (M6).
- Any change to `tradegame-game` beyond keeping its gate green.

## Decisions already made
- **No `Economicon.Analyzers` project in M0.** The banned-API rules stay in the `BannedApiAnalyzers`
  package and the two `quality/` lists; the project appears in M1 with the first custom analyzer (design
  §3 "projects appear when needed", §5). This narrows the M0 row of design §13, decided by the owner here.
- **JIT and NativeAOT are compared on diagnostics output**, not state hashes, because there is no
  simulation state until M1 (narrows design §12 for M0 only).
- **The tier comes from `<EconomiconSimTier>`** and the build stamps it (design §5).
- **The public API check is `Microsoft.CodeAnalysis.PublicApiAnalyzers`** with `PublicAPI.Shipped.txt` and
  `PublicAPI.Unshipped.txt` next to the project (design §12 as amended by the owner on 2026-12-05).
- **Logging uses the `Microsoft.Extensions.Logging` API with source-generated log methods and our own
  sinks; metrics use `System.Diagnostics.Metrics`; traces are Chrome-trace JSON** (design §9, §11).
- **`Economicon.Core` stays tier L with no exception to `BannedSymbols.Sim.txt`.** It never reads a wall
  clock itself; how the profiler gets its time without one is for `m0-diagnostics` to research.
- **Log lines carry the tick, never wall-clock time**, so output is identical between runs and between JIT
  and NativeAOT.
- **No static mutable state** (principle 4) and **no reflection-based serialization** (principle 8).
- **Implementation choices are researched.** Each choice of mechanism gets a decision record. Prior art is
  evidence for trade-offs, never something to copy.

## Performance
Scenario `diag-load`, Release build on the owner's PC: 10,000 ticks after 100 warm-up ticks; each tick
opens 1,000 profiler zones, records 1,000 metric values across 100 series and writes 100 log lines to the
JSONL sink.
- Zero bytes allocated per tick after warm-up (exact; a fast-tier test).
- Time added per tick: median at most 200 µs (3% of the 6.9 ms frame), 99th percentile at most 400 µs,
  maximum at most 2 ms.
- The fast gate (`check.ps1` without `-Full`) finishes in at most 6 s (about 3 s today); tests that run a
  build are in the slow tier.
These tick numbers come from the frame budget, not from a measurement. If the research in `m0-diagnostics`
shows one is wrong, changing it is the owner's decision, asked with the evidence.

## Moddability
M0 adds no content, so there are no defs, packs or patch operations yet (packs arrive in M3). What a C#
mod reaches is the same public API the engine's own code uses:
- **Metrics:** a mod registers its own instruments under a namespaced name (`pack:name`, for example
  `testmod:widgets`); they are sampled and written out exactly like the engine's.
- **Logging:** a mod logs under its own category through the standard logging API, and its lines carry
  the same context fields.
- **Profiling:** a mod opens zones by name, and they appear in the trace.
- The declared public API files are the surface mods compile against, so every change to it is a visible diff.
- No hooks, callbacks or options are added for modders.
Proof: the Done-when item where a test assembly that references only the public API (no access to
internals) adds its own metric, log category and zone. It stands in for a test pack until packs exist.
The build guarantees (stamp, banned lists, CI) are not moddable in M0: they reach C# mods through the mod
SDK in M6.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** internal naming and file layout; the name of the
diagnostics verb; which runner the NativeAOT job uses; how the stamp is generated; how the profiler gets
its time; ring buffer sizes; whether the benchmark is BenchmarkDotNet or a slow-tier timing test; which
logging package, if any, is added.
**Owner decides (park in questions.md):** changing a number in *Performance*; an owner-file change the
child's goal.md does not grant; anything that weakens a check; any package other than a logging package;
any departure from the design beyond the two listed above.

## Risks and unknowns
- This is the first real autopilot run. Workflow defects it shows are fixed in the workflow, not worked
  around in the goal.
- The profiler needs wall-clock time and `Stopwatch` is banned in tier L `Economicon.Core`: research it
  first in `m0-diagnostics`.
- Assembly attributes and `econ info` under NativeAOT trimming: prove the stamp is readable in the
  published binary early in `m0-build-guarantees`.
- The `diag-load` budget is unmeasured; measure before building on it.
- The owner's Claude sign-in expires between 2026-12-07 and 2026-12-10: renew it before an unattended run.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full` in `economicon`, then in `tradegame-game`: both green.
2. `dotnet run --project src/Economicon.Cli -- info --json`: `Economicon.Core` shows tier `L`.
3. Run the diagnostics verb with `--json`, open the `runs/<id>/` folder it prints, and drop `trace.json`
   into ui.perfetto.dev.
4. GitHub Actions on `main`: the three OS jobs and the NativeAOT job are green.
5. Add a public constant to `EngineInfo` and run `check.ps1`: red, naming it. Add `DateTime.Now` to a
   `Economicon.Core` file and build: RS0030. Revert both.
6. Read the three decision records in `work/m0-diagnostics/progress.md`.

## Breakdown
Before the first child: the workflow change listed under *Out* is merged to `main`.
1. `m0-build-guarantees` (feature): the `[SimAssembly]` stamp and tiers in `econ info --json`; build tests
   for both banned-symbol lists; the declared public API of `Economicon.Core`; a NativeAOT CI job that
   publishes `econ` and runs `econ info --json`; `tradegame-game`'s gate still green. Granted owner files:
   `quality/Economicon.props`, `.github/workflows/ci.yml`, the declared API files. Depends on the
   workflow change.
2. `m0-diagnostics` (feature): logging, metrics and profiler zones; the `econ` verb and its run folder;
   allocation tests and the `diag-load` benchmark; the public-API-only mod test; the three decision
   records; the NativeAOT job extended to compare diagnostics output with the JIT build. Granted owner
   files: `quality/Packages.props` (a logging package, if the research picks one that is not already
   listed), `.github/workflows/ci.yml`, the declared API files. Depends on `m0-build-guarantees`.
