# The engine reports on itself: logging, metrics and profiler zones, one `econ` verb and its run folder

## For the owner
**What changed for you:**
- The engine now keeps logs, measurements and a timeline of where time goes
- None of it uses new memory or noticeably slows the game
- Mods can log, measure and time their own code the same way
**Before you merge:**
- Nothing; already merged.

**Status: ready to merge.** All eight *Done when* items are met, the full gate is green, CI is green on the
head and the third adversary round says SHIP with no finding. No question is open. This completes M0.

## What was built

- **Logging** (`Economicon.Core`): `JsonLinesLog`, our own sink behind the `Microsoft.Extensions.Logging`
  API. Each line is one JSON object with `world`, `tick`, `system`, the level, the category and the message,
  ending in `\n`, with the tick and never a wall-clock time. The package's generated log methods work and
  cost nothing for fixed messages; a message with parameters on a tick path uses the typed call
  `JsonLinesLogger.Write` (Q1), which allocates nothing in Debug, Release and NativeAOT.
- **Metrics** (`Economicon.Core`): `MetricSampler` owns a `MeterListener` and the meters made through it.
  `Counter<long>` and `Gauge<long>` named `pack:name` are sampled once per tick into fixed rings; anything
  else is refused when it is created, with a message naming it. `metrics.json` is written by hand, series in
  name order.
- **Profiler zones** (`Economicon.Core`): `Profiler` is handed a `TimeProvider` by the host, so Core reads no
  clock. `OpenZone(name)` returns a `ref struct` whose `Dispose` writes one record into a fixed ring.
  `ChromeTrace.Write` writes the ring as Chrome-trace JSON.
- **`econ diag [--json] [--runs <folder>]`**: runs ten ticks of the `diag-load` scenario and writes
  `runs/<id>/log.jsonl`, `metrics.json` and `trace.json`. `--json` prints
  `{"runId":"...","log":"...","metrics":"...","trace":"..."}`. An unknown argument exits 2.
- **The mod stand-in** (`testmods/TestMod`, tier L): references only `Economicon.Core`'s public API, records
  `testmod:widgets`, logs under its own category and opens its own zone; tests find all three in the verb's
  files.
- **The benchmark** (`benchmarks/Economicon.Benchmarks`): `diag-load` for 10,000 ticks after 100, a new
  process per run, exit code 1 over budget.
- **CI**: the `native-aot` job runs `diag` on the native binary and on the JIT build and compares
  `log.jsonl` and `metrics.json` byte for byte.

**See it working** (goal.md, *How the owner will check it*):

1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- diag --json`, open the `runs/<id>/` folder it prints, read
   `log.jsonl` and `metrics.json`, drop `trace.json` into ui.perfetto.dev.
3. Run it twice and compare: `log.jsonl` is 108,500 bytes (SHA-256 `FF52D5C12BD44F8A...`) and `metrics.json`
   7,342 bytes (`2E3011E152BA89F8...`) every time; `trace.json` differs.
4. `dotnet build benchmarks/Economicon.Benchmarks -c Release`, then
   `benchmarks/Economicon.Benchmarks/bin/Release/net10.0/Economicon.Benchmarks.exe`. The three decision
   records are in progress.md under T1 (profiling), T2 (metrics) and T3 (logging).
5. CI on the head before this summary (`9b2794e`), three OS jobs and `native-aot` green:
   https://github.com/tgg12321/economicon/actions/runs/47638544878

**Numbers** (your PC, Ryzen 9 9950X3D, Release). Budget: median 200 µs, 99th percentile 400 µs, maximum
2 ms, 0 bytes.

| runs | median | 99th percentile | maximum | allocated |
|---|---|---|---|---|
| T8, three runs | 56.8 µs | 186.3 to 196.3 µs | 568.3 to 736.2 µs | 0 B |
| T8, twenty more | 56.4 to 57.6 µs | 175.5 to 212.1 µs | 487 to 992 µs | 0 B |
| final code (T15), three runs | 55.3 to 55.6 µs | 139.0 to 141.4 µs | 479.5 to 831.3 µs | 0 B |
| adversary round 3, three runs | 54.7 to 54.8 µs | 140.0 to 140.3 µs | 614.9 to 651.9 µs | 0 B |

Fast gate, warm: 4.1 to 4.6 s in T15's three runs, 4.1 to 5.2 s in the adversary's (limit 6 s). Slow tier: `tests (all)` 22.0 s against the 17.5 s baseline, so
it grew by 4.5 s of the 60 s allowed. `tradegame-game`'s full gate against this worktree: `GREEN in 2.8s`
with no file changed there.

## Adversary

Three rounds.

- **Round 1 (FIX FIRST)**: the verb's tick loop did not set the log's tick, so a mod's line carried the
  previous tick and the built-in load's last system (T17, fixed); no test held the number guard where the
  log's 64 KB buffer ends (T18, test added); the benchmark's comment named a thread that does not exist
  (T18, comment corrected).
- **Round 2 (FIX FIRST)**: no test held that the log's system is cleared before each workload and not once
  per tick, and `DiagWorkload`'s summary disagreed with the built-in load about the tick (T19, test added,
  summary corrected). No production code changed.
- **Round 3, final (SHIP)** at `9b2794e`: no finding. It re-ran every *Done when* item, took two of the
  decision records' measurements again and got the same numbers, and killed eight of nine mutations. Its
  three risks are follow-ups below (zero-length zones, the budget across several worlds, two surviving
  mutations).

Disagreements: none in any round.

## Questions

**Still open:** none.

**Answered:** **Q1** A log method written by the package's generator cannot hand an integer to a sink without
allocating, so "source-generated log methods" and "zero bytes per log call" could not both hold. Option 1:
the engine's logger offers a typed call beside `ILogger`. Decided by the orchestrating Claude session under
your delegation on 2026-12-05 and confirmed by you on 2026-12-06; the design doc on `main` (`af54c4b`)
carries it. A generator that writes the typed calls is planned for M1.

## Assumptions (each can be reversed)

- **A1** How many ticks the fast `diag-load` allocation test runs: the full tick shape for 100 warm-up ticks
  and as many measured ticks as fit the 1 s limit (100 since T16); the benchmark's 10,000 also report bytes.
- **A2** Proof for the benchmark numbers, `tradegame-game`, CI and the 6 s gate: the commands run and their
  output recorded in progress.md, no test that reaches outside the repo.
- **A3** What a spike leaves: its decision record and numbers; the prototype is uncommitted under `tmp/`.
- **A4** A series whose instrument is made after sampling began holds zero for the earlier ticks.
- **A5** An exception handed to the log is written as a further field, `"exception":"<ToString()>"`.
- **A6** The benchmark is a small program of our own, not BenchmarkDotNet and not a slow-tier test:
  neither of those reports the bytes over the measured ticks or a per-tick 99th percentile in a new process.
- **A7** `econ` and the benchmark run with `TieredCompilationQuickJitForLoops=false`; without it a new
  process's worst tick was 6 to 8 ms. **A game's own host needs the same line and nothing gives it one**
  (first follow-up below).
- **A8** T15 (the final proof) waited for T16 and was taken again on the code after it.
- **A9** The fixtures that measure allocation are `[NonParallelizable]` and their three test projects switch
  background collection off, each with a test that the host started that way. Assertions are still exact zero.
- **A10** A line written by a workload that named no system carries `"system":""`.

## Decision records (progress.md)

- **T1** Profiler time and storage: the host hands the profiler a `TimeProvider` and a capacity; a zone is a
  `ref struct`; a full ring overwrites its oldest record and counts what it lost.
- **T2** Metrics: push. The listener's `long` callback adds into the instrument's own series; the host
  samples once per tick. A sampler sees only meters made through it. A counter's sample is the tick's sum,
  a gauge's the last value.
- **T3** Logging: `Microsoft.Extensions.Logging.Abstractions` 10.0.15 referenced by `Economicon.Core`;
  context held by the sink and set by whoever drives the tick; lines written by hand as UTF-8 into a buffer
  flushed to the host's stream; byte-identical under NativeAOT.
- **T6** The typed log call is `Write(level, template, values)`, named `Write` so a wrong type cannot fall
  through to `ILogger`'s boxing `Log` extension.
- **T7** `DiagLoad.RunTick` is the one tick shared by the allocation test, the benchmark and the verb; each
  caller hands in its own three mechanisms.
- **T7** Allocation is counted on the tick's thread; the benchmark also reports the whole process.
- **T8** Quick JIT for loops off removes the 6 to 8 ms tick (A7).
- **T8** The benchmark's form (A6); every tick's time is kept for the percentile; lines go to `Stream.Null`;
  CI builds it and runs its fast tests but never runs it, so no time is asserted on a shared runner.
- **T9** The trace: complete (`X`) events in an object with `traceEvents`, times as decimal microseconds.
- **T10** `metrics.json`: `{"ticks":[...],"series":[{"name":...,"values":[...]}]}` on one line, series in
  ordinal name order.
- **T11** The verb is `econ diag [--json] [--runs <folder>]`; runs are rooted in the current directory; the
  run id is the UTC second and six random hex digits; the workload is ten ticks of `diag-load`, world 1.
- **T12** The two-run test reads two different clocks (a fake one a year back, then the real one), so a
  leaked date or timestamp fails it.
- **T13** The stand-in is a class library under `testmods/`, handed to `Program.Run` as a `DiagWorkload`,
  the same way the built-in load starts. Loading by path fails the AOT checks and is M6.
- **T14** CI gives each build its own `--runs` folder and compares with `cmp`, one step per file.
- **T16** Allocation tests stay exact through A9; a forced collection (banned) and measuring on a new thread
  (wrong on macOS) were tried and not kept.
- **T16** The fast `diag-load` test measures 100 ticks, not 400 (1.0 to 1.2 s on a CI runner).
- **T17** An unset system is `""` (A10); `DiagLoad` keeps setting its own tick because the benchmark and
  tests call it with no run around it.
- **T19** `DiagWorkload`'s summary was changed to say a workload may set the tick it was handed; the code
  was left alone.

## Owner-controlled files changed under the goal's grant

- `quality/Packages.props` (+2, none changed): a comment and
  `Microsoft.Extensions.Logging.Abstractions` 10.0.15.
- `.github/workflows/ci.yml` (+12, none changed): three steps at the end of `native-aot` that run `diag` on
  both builds and `cmp` the two `log.jsonl` and the two `metrics.json`.
- `src/Economicon.Core/PublicAPI.Unshipped.txt` (+57, none changed): the new public API of
  `Economicon.Core`.

No other protected path changed. Not protected, but worth knowing: `Economicon.slnx` gained three projects;
`src/Economicon.Cli/Economicon.Cli.csproj` and the benchmark's project gained the quick-JIT line (A7); three
test projects gained `ConcurrentGarbageCollection=false` (A9).

## Follow-ups (none is a task)

**For you to decide**
- **A game's host does not get the quick-JIT setting (A7).** The 2 ms maximum rests on it, and only `econ`
  and the benchmark have it. `quality/Economicon.props` could set it for every program on the engine. Two
  adversary rounds asked that you see this now and not in M1.
- **A game's Release build, built through its solution, gets the engine's Debug build** (`tradegame-game`,
  also against `main`): its frame and tick numbers would be measured on an unoptimised engine. The fix is in
  the game's solution or the shared build settings. Seen in two builds, the MSBuild rule not looked up.
- The tick budget is per world: eight `diag-load` worlds at once reach a 99th percentile of 598 to 630 µs
  and a maximum of 1.36 to 1.99 ms (0 B). A budget question for M1.
- The allocation-test rules (`.claude/rules/tests.md`, `performance.md`) do not say a fixture must run apart
  with background collection off (A9); the setting would sit better in `quality/Economicon.Tests.props`.
- `quality/BannedSymbols.txt` bans `GC.Collect()` only without arguments; the other three overloads compile.
- A tick thread that calls a generated log method can be charged the runtime's shared dispatch table (12 KB
  to 393 KB, a few times per process, again after a collectible assembly unloads). The typed call does not
  go through it. Whether tick paths should keep to the typed call is yours.
- `trace.json`'s first zone carries the JIT's compile of the step (6.4 ms); a warm-up tick would hide it.
- `actions/checkout@v4` and `actions/setup-dotnet@v4` print a Node 20 deprecation notice.

**Engine**
- `econ diag` has no error path: an unwritable `--runs` folder or a run-id collision ends with a stack
  trace, not design §9's exit code 3; `--runs ""` writes into the current directory; a workload that throws
  leaves a 0-byte `log.jsonl` and no other file. One change: `try`/`finally` around the tick loop, a catch
  that names the path and returns 3.
- The log's file write runs on the tick's thread, about every sixth `diag-load` tick: maximum 476 to 630 µs
  on an idle NVMe, not bounded on a slow disk. Moving it to a thread of its own is M1 work.
- A meter made with `new Meter(...)` and not through `MetricSampler.CreateMeter` is silently not sampled;
  the loud boundary belongs with the mod loader (M6).
- 5,061 of a run's 10,000 zones have `dur: 0` on this PC (100 ns clock step); worth a sentence in the zone
  API's summary.
- `MetricSampler.HasSeries` makes registering quadratic: 10,000 series on one sampler take 656 ms. The goal
  registers 101.
- For M1's worker threads: `ChromeTrace.Write` fixes `tid` at 1, and the log's context is one mutable
  `Tick`/`System` pair. Downsampling needs more than a new writer (one tick ring per sampler).
- `default(Zone).Dispose()` throws; a zone disposed twice is recorded twice; a mod that opens more than
  10,000 zones in a run pushes the run's first zones out of `trace.json` unreported.
- The trace and metric writers hold the whole file in memory until disposed (17.6 MB for a 5.5 MB trace);
  fine once after a run, not for M2's hitch capture.
- `LogValue` takes integers and strings only; a bad template is reported only when the level is enabled; a
  logged exception's stack trace differs between JIT and NativeAOT (nothing in M0 logs one).
- `DiagLoad.RunTick` also closes the tick's metric samples, the driver's job; M1's schedule replaces it.
- M1: the generator for typed log calls (Q1); `econ bench` replaces the benchmark program.

**Tests**
- Two mutations survive: `FileMode.CreateNew` to `Create` in `DiagRun.CreateFile`, and the `+ 99` in
  `DiagLoadCost.AtPercent` (the test's 200 samples and the benchmark's 10,000 both divide evenly).
- The process test compares printed paths with one built from the worktree root; a checkout under a symlink
  would fail it.
- CI's comparison passes if both builds write the same wrong file (the tests hold the content), and a mod
  never takes part in it until M6.

**On this PC**
- Git-ignored scratch in the worktree: `tmp/t1` to `tmp/t16`, `tmp/quality-tests`, `tmp/t18-mutation.txt`,
  and 14 run folders under `runs/`.

**Size.** Planned with 15 tasks, finished with 19: T16 (allocation tests failing now and then on CI) and
T17 to T19 from the two adversary rounds.

## Check

`pwsh -NoProfile -File scripts/check.ps1 -Full` at `9b2794e`:
`[ok] build 1.0s`, `[ok] tests (all) 22.0s`, `[ok] guard scan 1.3s`, `GREEN in 24.3s`.
