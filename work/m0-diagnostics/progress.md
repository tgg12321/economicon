# Progress

## 2026-12-05: Planned 15 tasks

Read goal.md, the parent epic, design sections 2 to 5, 9, 11 and 12, the rules in `.claude/rules/`,
`quality/`, `scripts/check.ps1`, the CI workflow, both source projects, the test harness in
`tests/Economicon.Quality.Tests`, `m0-build-guarantees`' summary and plan, and `../tradegame-game`'s build files.

- **Order.** Three spikes first, one per mechanism, each ending in the decision record goal.md asks for and
  in measured numbers: profiler time without a clock in Core (T1, goal.md's first risk), the metrics listener
  path (T2), the logging path and the logging package under NativeAOT (T3). T3 adds the three measured shares
  into the first estimate of a `diag-load` tick. Then the three mechanisms (T4 zones, T5 metrics, T6 logging),
  and straight after them the scenario's allocation test (T7) and the benchmark (T8), so the real number
  arrives before the verb is built on it. Then the two file writers (T9 trace, T10 metric file), the verb
  (T11), run-to-run identity and the process test (T12), the mod stand-in (T13), the CI comparison (T14) and
  the final proof (T15).
- **Spikes and implementations are separate tasks**, as goal.md asks after two tasks of the last goal outgrew
  their sessions. A spike commits its record, not its prototype (A3).
- **Owner files.** T3 or T6 adds one version line to `quality/Packages.props`; T4, T5, T6, T9, T10 and
  possibly T13 add lines to `src/Economicon.Core/PublicAPI.Unshipped.txt`; T14 adds steps to
  `.github/workflows/ci.yml`. Nothing else owner-controlled is touched.
- **Found while planning.**
  - `../tradegame-game/Directory.Packages.props` imports `quality/Packages.props` from the main `economicon`
    checkout whatever `EngineRoot` says. The last goal added no package, so it did not matter; this one adds
    the logging package, which main will not have until the merge. T6 proves the sibling repo still builds
    as soon as the package is referenced, not at the end.
  - `../tradegame-game/scripts/check.ps1` forwards to the main checkout's gate script, which has no parameter
    for `EngineRoot`. MSBuild reads environment variables as properties, so setting `EngineRoot` in the
    environment may be how "its gate takes it"; untried, T6 tries it.
  - `System.Diagnostics.Metrics` is part of the shared framework; the logging API is not, so a package is
    needed, and goal.md grants exactly one.
  - `TimeProvider.System` is not in `quality/BannedSymbols.Sim.txt` but reads the clock; Core must not call
    it (goal.md: Core never reads a wall clock itself). Noted in T1.
  - The unknown-verb message lists the commands, so two existing tests' expected text changes when the verb
    is added (T11 says so).
- **Baseline at `7eb04f0`, owner's PC, before any change:** `check.ps1 -Full`: `build 1.3s`,
  `tests (all) 17.5s`, `guard scan 0.2s`, `GREEN in 19.1s`. `check.ps1`, warm, twice: `build 0.9s`,
  `tests (fast) 1.4s`, `guard scan 0.2s`, `GREEN in 2.5s`. The slow tier may grow by at most 60 s over this
  (goal.md, *Performance*); the fast gate must stay at or under 6 s.
- **plan.json has a `notes` field per task** (the outcome it serves, granted owner files, traps), as in the
  last goal; it is guidance, not part of the contract.
- Three planning assumptions are logged in questions.md (A1 to A3). Nothing is parked for the owner.

## 2026-12-05: T1, spike: profiler time without a clock in Core, and what 1,000 zones a tick cost

No source file changed. The prototype is throwaway code under git-ignored `tmp/t1/` (not committed):
`ZoneSpike.Sim` is a tier L library (`<EconomiconSimTier>L</EconomiconSimTier>`, references `Economicon.Core`)
holding every option below; `ZoneSpike.Bench` is the host that reads `Stopwatch` and times them. Both build
under the repo's real settings (`dotnet build tmp/t1/ZoneSpike.Bench -c Release`: 0 warnings, 0 errors). The raw
output of the four process runs is in `tmp/t1/run1.txt` to `run4.txt`.

### Decision: how a zone gets elapsed time while Economicon.Core reads no clock, and how a zone opened by name is recorded into fixed storage (T1, 2026-12-05)

**Scenario and machine.** 1,000 zones per tick (100 outer zones, each with 9 nested inside it, names taken
from 10 strings), 10,000 measured ticks after 100 warm-up ticks, per-tick time read with `Stopwatch` in the
host, bytes from `GC.GetAllocatedBytesForCurrentThread` over the measured ticks. Release, .NET 10.0.15 (JIT),
Windows 11 10.0.26200, AMD Ryzen 9 9950X3D (16 cores, 32 threads), `Stopwatch.Frequency` 10,000,000. Each
variant runs three passes in one process: pass 1 is the first measured pass of that variant's newly compiled
code after its 100 warm-up ticks, passes 2 and 3 are the same code run again ("steady"). The variants run one
after another in a process, so only the first is in a truly cold process; the chosen class was therefore also
run alone in fresh processes (below). Ranges are over four process runs for the time sources (`run1` to
`run4`) and three for the chosen class (`run2` to `run4`).

**What a zone costs is the clock.** `Stopwatch.GetTimestamp()` alone: 14.5 to 14.9 ns per call (20,000,000
calls). A zone reads it twice, so 29 of the 30.3 ns a zone costs is the clock, whichever way Core reaches it.
With no clock read at all the same 1,000 zones take 1.1 to 1.3 µs a tick (steady median, four runs).

**Options, time source** (all with the same store: one record per zone, ring of 65,536; µs per tick of 1,000 zones):

| How Core gets the time | median, steady | p99, steady | max, steady | pass 1: median / p99 / max | bytes |
|---|---|---|---|---|---|
| Clock as a struct type parameter (the host's struct calls `Stopwatch` directly; the lower bound) | 30.3 to 30.4 | 32.6 to 32.8 | 48 to 75 | 30.3 to 30.4 / 58 to 60 / 636 to 663 | 0 |
| `TimeProvider` the host passes in (`GetTimestamp()`, a virtual call) | 30.3 to 30.4 | 32.6 to 32.7 | 50 to 78 | 30.5 to 30.6 / 49.5 to 49.7 / 764 to 787 | 0 |
| `Func<long>` the host supplies | 30.8 to 35.3 | 34.8 to 39.3 | 50 to 83 | 30.9 to 35.3 / 48.6 to 49.2 / 638 to 648 | 0 |
| `delegate*<long>` (function pointer) the host supplies | 30.7 to 30.9 | 33.8 to 38.3 | 54 to 81 | 31.0 to 31.6 / 50.4 to 51.7 / 623 to 665 | 0 |
| Our own interface, implemented by the host | 30.3 to 31.2 | 33.7 to 37.2 | 69 to 90 | 30.5 to 31.1 / 51.6 to 64.3 / 760 to 1,414 | 0 |

The five are within 1 ns a zone of each other in three of the four runs; in the fourth (`run3`) `Func<long>`
read 34 to 35 µs a tick, 4 ns a zone above the rest, against 30.8 to 31.1 in the others. Speed does not choose
between them. What does:
- *Struct type parameter*: the type parameter spreads to the profiler, the zone and every signature that
  takes either, so a mod would be generic over the host's clock. Rejected.
- *Function pointer*: `unsafe` in a public constructor (declaring and calling one needs an unsafe context)
  for no measured gain. Rejected.
- *Own interface*: a new public type with one implementation, which the code-quality rule rules out, when the
  runtime already has the abstraction. Rejected.
- *`Func<long>`*: the smallest seam, and Core would name no time type at all. But a timestamp means nothing
  without its frequency (10,000,000 here, 1,000,000,000 on Unix), so the host would pass two values that must
  agree, and a wrong pair gives a wrong trace with no error.
- *`TimeProvider`*: the runtime's own abstraction for time ("Provides an abstraction for time"). `GetTimestamp()`
  and `TimestampFrequency` are both virtual and come from one object, the default implementation is
  `Stopwatch.GetTimestamp()` and `Stopwatch.Frequency`, and `TimeProvider.System` overrides nothing. A fake
  for tests is a subclass with two overrides (8 lines in the prototype, `CountingTimeProvider`), so the
  `Microsoft.Extensions.Time.Testing` package is not needed.

**Options, record and store** (µs per tick of 1,000 zones, steady passes of `run1`; "no clock" isolates the
store, "with clock" is `Func<long>` over `Stopwatch`; 0 bytes in every row):

| How a zone is recorded; when full | no clock: median / p99 / max | with clock: median / p99 / max | worst pass 1 max |
|---|---|---|---|
| One record `(name, start, duration)` written at close; full: new zones dropped and counted; host clears each tick | 1.1 / 1.5 to 1.8 / 12 to 25 | 30.8 to 30.9 / 34.5 to 35.0 / 59 to 87 | 698 |
| The same, never cleared, so every zone is dropped (the cost of a dropped zone) | 0.6 to 0.7 / 1.0 to 2.0 / 4 to 61 | 30.5 / 33.7 to 35.1 / 75 to 80 | 76 |
| One record written at close; full: the oldest is overwritten (ring of 1,024) | 1.1 / 1.6 / 7 | 30.8 / 34.4 to 34.5 / 58 to 79 | (compiled earlier) |
| The same, ring of 65,536 | 1.3 / 1.3 to 2.4 / 7 to 9 | 31.0 / 34.2 to 34.7 / 57 to 83 | (compiled earlier) |
| Slot taken at open (records in start order), duration filled at close; full: dropped | 1.2 / 1.6 to 1.8 / 23 to 39 | 31.1 / 34.0 to 34.1 / 75 to 79 | 791 |
| Begin and end events, two per zone; full: a begin is dropped unless its end also fits | 1.5 to 1.7 / 2.1 to 19.0 / 23 to 661 | 31.2 / 34.3 / 63 to 112 | 757 |
| Record holds a name id found by dictionary lookup instead of the string reference | 4.1 / 5.4 to 5.5 / 25 to 53 | 33.5 / 39.9 to 40.6 / 55 to 108 | 2,577 |

Storing costs 1.1 to 1.7 ns a zone against 29 ns of clock, so again the numbers only rule one option out (the
dictionary: 3 ns more a zone, for a table of names nothing needs). What chooses:
- *Record form.* A complete record written at close is self-contained: nothing is held between open and
  close but the zone value itself, records may be lost or kept one by one, and zones need not be told their
  depth (in a trace, nesting follows from start and duration). Begin and end events need pairs kept intact
  when the store is full or wraps and twice the entries; the trace format's own document says complete events
  "can reduce the size of the trace to about half" and may be in any order, where begin and end events must be
  in increasing order and nested. A slot taken at open leaves an index that is wrong after the store wraps or
  is cleared. Keeping the string reference costs nothing measurable and needs no table of names.
- *When full.* Both policies exist in Perfetto (`RING_BUFFER` overwrites the oldest data, `DISCARD` drops the
  newest; each counts what it lost). For this engine the ring fits: a long run in fixed memory can only keep a
  window, and the window wanted is the latest (design section 9's hitch capture needs the zones of the tick
  that just ran over; a trace written when a run ends should show its end). A ring never stops recording, so
  the cost per zone stays the same for a whole run and the host has nothing to clear; with drop-when-full the
  benchmark would measure dropped zones after the first tick unless the host cleared the store every tick.

**Sources** (all opened in this session):
- `TimeProvider`: https://learn.microsoft.com/en-us/dotnet/api/system.timeprovider?view=net-10.0 ,
  https://learn.microsoft.com/en-us/dotnet/api/system.timeprovider.gettimestamp?view=net-10.0 ,
  https://learn.microsoft.com/en-us/dotnet/api/system.timeprovider.timestampfrequency?view=net-10.0 , and its
  source https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/Common/src/System/TimeProvider.cs
- `Stopwatch` source (Windows: `QueryPerformanceCounter`; Unix: frequency fixed at 1,000,000,000):
  https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Diagnostics/Stopwatch.cs ,
  https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Diagnostics/Stopwatch.Windows.cs ,
  https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Diagnostics/Stopwatch.Unix.cs
- Function pointers against delegates: https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/unsafe-code
- Buffer policies when full: https://perfetto.dev/docs/concepts/buffers
- Trace Event Format (complete events against begin and end events), read as the text export of
  https://docs.google.com/document/d/1CvAClvFfyA5R-PhYUmn5OOQtYMH4h6I0nSsKchNAySU/preview
- Compiling zones out, prior art: https://raw.githubusercontent.com/wolfpld/tracy/master/public/tracy/Tracy.hpp
  (zone macros expand to nothing without `TRACY_ENABLE`) and Unity's `ProfilerMarker`
  (https://docs.unity3d.com/ScriptReference/Unity.Profiling.ProfilerMarker.html , which redirects to
  docs.unity.com: `Begin` and `End` carry
  `ConditionalAttribute` and are compiled away outside development builds)
- https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.conditionalattribute?view=net-10.0 and
  https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.codeanalysis.featureswitchdefinitionattribute?view=net-10.0
- The measurements above (experiment run in this session).

**Chosen:** the host constructs the profiler with a `TimeProvider` and a capacity. Core calls only
`GetTimestamp()` and `TimestampFrequency` on the instance it was handed and never `TimeProvider.System`, so
it reads no clock itself; `econ` (no tier) passes `TimeProvider.System`, tests pass a fake. Opening a zone by
name returns a `readonly ref struct` holding the profiler, the name and the start; its `Dispose` reads the
time again and writes one record (name reference, start, duration, in the time source's units) into a ring
that overwrites its oldest record when full. The profiler counts every zone closed, so what was overwritten
is that count less the records held. It is an instance (principle 4), not design section 9's static
`Profiler.Zone`. Names are T4's to pick.

The chosen shape was then written as the concrete class it would be in Core (`RingZoneProfiler` and `RingZone`
in the tier L prototype) and measured in the same harness, ring of 65,536: three process runs after the
other variants (`run2` to `run4`), then three fresh processes running it alone (`run-chosen-alone.txt`), which
is the scenario as goal.md states it (a cold process, 100 warm-up ticks):

| | median | p99 | max | bytes |
|---|---|---|---|---|
| alone in a fresh process, pass 1 (cold) | 30.6 to 33.6 µs | 46.9 to 47.6 µs | 727 to 757 µs | 0 |
| alone in a fresh process, passes 2 and 3 | 30.4 to 30.5 µs | 32.7 to 32.8 µs | 66 to 79 µs | 0 |
| after the other variants, pass 1 | 31.4 to 34.3 µs | 51.3 to 58.5 µs | 736 to 746 µs | 0 |
| after the other variants, passes 2 and 3 | 30.5 to 32.8 µs | 33.3 to 37.4 µs | 76 to 97 µs | 0 |

A record is a string reference and two `long`s, 24 bytes: the ring of 65,536 is 1.5 MB and holds 65 ticks of
`diag-load`; a ring of 1,024 is 24 KB. The two measured 1.3 and 1.1 ns a zone, so capacity is the host's to
set by how much history it wants, not by speed.

A check with a fake time source that advances one unit per read (capacity 3; zones `outer` around `a` and
`b`, then `c`) printed `closed 4, kept 3` and the records `b (start 4, duration 1)`, `outer (1, 5)`,
`c (7, 1)`: the oldest (`a`) was overwritten and the rest are in close order.

**Tier L build.** The prototype library holds all five time sources and the chosen class and builds as tier L
with no RS0030. The ban is live there: a file calling `Stopwatch.GetTimestamp()` added to it failed with
`error RS0030: The symbol 'Stopwatch' is banned in this project: Wall-clock time is not allowed in the sim`,
and the build was clean again once the file was removed.

**Share of the `diag-load` budget** (1,000 zones a tick, the chosen class):
- median 30.4 to 34.3 µs of 200 µs: 15 to 17%;
- 99th percentile 33 to 59 µs of 400 µs: 8 to 15% (the upper end is a first pass);
- maximum 66 to 97 µs steady, 727 to 757 µs in a first pass, of 2 ms: 3 to 5% steady, 36 to 38% in a first pass.
It fits alone, so nothing is parked and T8 is not blocked.

**Room to compile zones out of a retail build.** A zone is opened through one non-virtual method on a sealed
class and closed by the `Dispose` of a struct, with no interface, virtual call or delegate in between. A
retail build of Core can therefore make `Open` return `default` and `Dispose` do nothing (under a build
constant, or behind a `[FeatureSwitchDefinition]` property that trimming and NativeAOT substitute at publish
time), the JIT then inlines both to nothing, and no call site in a game or a mod changes or needs
recompiling. The stand-in for that (no clock read, nothing stored, same call sites) measured 0.1 to 0.3 µs per 1,000
zones once fully compiled (pass 3 of four runs). `[Conditional]` is the other route (Unity's) and is ruled out by this API on purpose: it
works only on `void` methods, so it needs `Begin`/`End` pairs instead of a `using` scope, and it removes the
call in the caller's compilation, so every mod would have to be built for retail too. Nothing is built for
retail now (out of scope); what would close the door is an interface or virtual `Open`, or returning
`IDisposable`.

**For T4 and T9.**
- One profiler instance is written by one thread. M0 has no job scheduler; a store per worker thread is M1's.
- Starts are raw timestamps of the host's time source. Converting to microseconds as `timestamp * 1,000,000 /
  frequency` overflows a `long` once the timestamp passes 9.2e12: 10.7 days after boot at 10 MHz (Windows)
  but 2.6 hours at 1 GHz (Unix). T9 must convert without that product (whole seconds and remainder, or starts
  taken relative to the profiler's first timestamp). `TimeProvider.GetElapsedTime` uses `double`, so tier L
  code cannot use it.
- Zones need not close in the order they opened: no depth or stack is kept.

**Risks and follow-ups noticed.**
- *For T8:* every variant's maximum is 0.6 to 0.8 ms (once 1.4 ms) in its first pass and under 0.12 ms in the
  passes after it, with the same code and inputs. The likely cause is the runtime recompiling the hot methods
  during the first measured ticks, since 100 warm-up ticks last only about 3 ms; that cause is inferred from
  the pattern, not verified. Zones alone stay under 2 ms; T8 measures whether the three mechanisms together do.
- *For the owner (owner file, not changed):* `TimeProvider.System` and `GetUtcNow()` are not in
  `quality/BannedSymbols.Sim.txt`. A probe file in the tier L prototype calling
  `TimeProvider.System.GetTimestamp()` and `TimeProvider.System.GetUtcNow()` built with 0 warnings. Banning
  `P:System.TimeProvider.System` there would let a sim assembly use only a time source it was handed. Until
  then "Core reads no clock itself" is held by review, not by the compiler.
- NativeAOT has no run-time profile to devirtualize `GetTimestamp()` with; the cost there is unmeasured (no
  C++ workload on this PC). At worst it is a virtual call beside a 14.5 ns clock read.
- The clock read is 95% of a zone's cost. A cheaper clock in the host would need no change in Core.
- The guard hook refuses a `Directory.Build.props` anywhere, `tmp/` included, so a spike's harness builds
  under the repo's full analyzer settings like the code it measures.

**Review.** The `reviewer` agent passed T1 (`9a5716a..513c61a`) with no required finding. Its four optional
ones: pass 1 was called a cold process when only the first variant of a process is (fixed: reworded, and the
chosen class re-run alone in fresh processes); three single values quoted where the runs give a range (fixed);
the capacity's memory cost was missing (added); and the `TimeProvider.System` ban should go in questions.md.
The last stays a follow-up here, by the workflow's rule: it blocks no task and no *Done when* item, so it is
listed for the owner in the goal's summary, not parked.

**Evidence.** `check.ps1 -Full`: `build 1.1s`, `tests (all) 16.9s`, `guard scan 0.2s`, `GREEN in 18.3s`. A
spike adds no test; what was looked at is the prototype's output (`tmp/t1/run1.txt` to `run4.txt`,
`run-chosen-alone.txt`, and the self-check above).

## 2026-12-05: T2, spike: System.Diagnostics.Metrics from instrument to a per-tick sample, at 1,000 values a tick

No source file changed. The prototype is throwaway code under git-ignored `tmp/t2/` (not committed):
`MetricSpike.Sim` is a tier L library (references `Economicon.Core`) holding every option below;
`MetricSpike.Bench` is the host that reads `Stopwatch` and times them. Both build under the repo's real
settings (`dotnet build tmp/t2/MetricSpike.Bench -c Release`: 0 warnings, 0 errors, so `MeterListener` and the
instruments raise no RS0030 in a tier L project). The runtime source read for this record is in
`tmp/t2/sources/` (`release10/` is the branch this PC runs). Output kept: `tmp/t2/alone1.txt` to `alone4.txt`,
`nopgo1.txt`, `nopgo2.txt`, `notiering-state.txt`, `gc-ring65536.txt`, `gc-floor65536.txt` (in each, the
report lines of one fresh process per option, appended one after another, header lines cut);
`stray-default.txt`, `stray-notiering.txt`, `stray-noconcurrent.txt` (30 processes each of the 65,536 ring,
with a line for every tick whose byte reading moved); `selfcheck.txt`, `stray-experiment.txt`,
`first-attempt/run1.txt` to `run4.txt`.

### Decision: how values recorded on System.Diagnostics.Metrics instruments become one sample per tick per series (T2, 2026-12-05)

**Scenario and machine.** Each tick records 1,000 values across 100 series (10 rounds over 50 `Counter<long>`
and 50 `Gauge<long>`) and samples every series once. 10,000 measured ticks after 100 warm-up ticks, per-tick
time read with `Stopwatch` in the host, bytes from `GC.GetAllocatedBytesForCurrentThread` over the measured
ticks. Release, .NET 10.0.15 (JIT), Windows 11 10.0.26200, AMD Ryzen 9 9950X3D (16 cores, 32 threads),
`Stopwatch.Frequency` 10,000,000 (so times are in steps of 0.1 µs). **Each option runs alone in a fresh
process**, six passes of the scenario in a row: pass 1 is the scenario as goal.md states it (a cold process,
100 warm-up ticks); passes 5 and 6 are the same code once the JIT has settled ("steady"). Ranges are over four
process runs. The options agree on what they sampled: the sum of the latest sample of all 100 series is
521,625 for the floor and every push option.

Why alone: the first attempt ran all options one after another in one process with three passes each
(`first-attempt/`), as T1 did. A pass here lasts tens of milliseconds, less than the JIT takes to reach its
final tier, and the options share the method that records the values, so the numbers followed the order the
options ran in: the chosen option read 8.3 to 8.5 µs a tick in its first passes when it ran third and 2.8
to 3.4 µs when it ran last. Those numbers are not used.

**Options** (µs per tick of 1,000 values and one sampling; ring of 4,096 samples a series):

| How a recorded value reaches its series | steady: median / p99 / max | pass 1: median / p99 / max | bytes per tick |
|---|---|---|---|
| Floor: the series written directly, no instrument and no listener (lower bound) | 0.5 to 0.6 / 0.6 to 4.5 / 3 to 95 | 4.2 to 4.4 / 4.9 / 12 to 31 | 0 |
| Instruments with no listener (what a value costs when nothing samples it) | 0.4 / 0.5 / 0.5 to 22 | 14.7 to 14.9 / 15.2 to 15.6 / 32 to 65 | 0 |
| **Push:** `MeterListener` callback; the state object given to `EnableMeasurementEvents` is the series | 3.0 to 3.1 / 3.2 to 3.4 / 13 to 22 | 23.0 to 23.7 / 25.8 to 26.5 / 373 to 642 | 0 |
| Push, the same, state cast with `Unsafe.As` (no type check) | 2.5 to 2.7 / 2.6 to 5.5 / 6 to 128 | 21.9 to 22.1 / 24.4 to 24.8 / 374 to 536 | 0 |
| Push, no state object: the callback finds the series in a `Dictionary<Instrument, Series>` | 6.5 to 6.7 / 6.8 to 7.6 / 23 to 59 | 33.4 to 34.1 / 36.5 to 37.1 / 385 to 573 | 0 |
| Push, state object holds an index: pending values in one array, samples in one array with a row per tick | 2.0 / 2.2 to 4.2 / 6 to 50 | 23.4 to 23.8 / 26.0 to 26.4 / 367 to 543 | 0 |
| **Pull:** the owner keeps the number; `ObservableCounter`/`ObservableGauge` with a `Func<long>`, read by `RecordObservableInstruments()` once per tick | 1.6 / 2.0 to 3.6 / 280 to 664 | 12.8 to 13.0 / 17.0 to 17.3 / 910 to 989 | 5,600 to 7,200 |
| Pull, our own `ObservableInstrument<long>` subclass handing back one reused array | 1.3 to 1.4 / 1.8 to 2.0 / 277 to 3,266 | 11.9 to 12.0 / 16.6 to 17.0 / 37 to 61 | 3,200 |

- *Pull allocates on .NET 10.* In the `release/10.0` source a built-in observable instrument answers each
  reading with `new Measurement<T>[1]`, and the listener walks it as an `IEnumerable<Measurement<T>>`:
  measured 72 bytes per instrument per tick (56 once the JIT has optimized it), up to 7,200 bytes a tick, and
  the collections that follow show as maxima of 0.3 to 4.6 ms. Our own instrument class with a reused array
  still costs the enumerator, 32 bytes each. The runtime's `main` branch has since added a path that calls a
  `Func<T>` directly ("avoiding the per-observation Measurement<T>[1] allocation", its comment), which is not
  in the runtime this PC runs. Pull is the cheapest to record (a field written by its owner) and the docs
  recommend it for the hottest paths ("more than one million calls per second per thread"), but it cannot
  meet zero bytes per tick today, and it would make every mod keep its own totals and hand the engine a
  callback. Rejected for now; nothing in the chosen design stops observable instruments being taken later.
- *Dictionary lookup*: twice the cost of the state object for nothing; the docs call it "much slower" too.
  Rejected.
- *`Unsafe.As`*: 0.5 ns a value saved by not checking a cast on a path mods reach. Rejected.
- *Index and flat rows*: 1 ns a value faster than a series object (2.0 against 3.0 to 3.1 µs a tick, a
  difference of 0.5% of the 200 µs budget), but the number of series must be fixed when the sampler is made,
  or the rows re-laid when an instrument appears. Not worth it at this size; it is the layout to move to if a
  benchmark ever shows sampling matters (the change is inside the sampler).
- *State object is the series*: what the listener's state object is for (docs: "it is stored with that
  instrument and returned to you as the `state` parameter in the callback"). Zero bytes, 3 ns a value, 2.5 ns
  of it over the floor.

**The slow first pass is the JIT's tiers, not the mechanism** (verified): with `DOTNET_TieredCompilation=0`
the chosen option's pass 1 is 3.2 to 3.3 / 3.3 to 3.6 / 11 to 64 µs, the same as its later passes (three
runs, `notiering-state.txt`). The floor and the listener-less instruments show the same pattern with no
listener involved. With `DOTNET_TieredPGO=0` (the nearest this PC gets to NativeAOT, which has no run-time
profile) the chosen option's passes after the first are unchanged at 3.0 to 3.1 / 3.2 to 3.9 / 8 to 49 µs
(two runs, each option again alone in its own process), so it does not depend on profile-guided inlining of the callback; the dictionary option does (10.6 µs).

**How one sampler sees only its own instruments** (design principle 4; meters are process-wide: a started
listener is told of every instrument of every meter):

| Option | What the source and the check say |
|---|---|
| The sampler is the meters' **scope**: meters are made through the sampler (`new Meter(new MeterOptions(name) { Scope = sampler })`), and its `InstrumentPublished` takes an instrument only if `instrument.Meter.Scope` is the sampler itself | `Meter.Scope` exists for this ("You can use the scope object to link several Meters with a particular scope", its source), and it is what the runtime's own `IMeterFactory` contract does ("Attaching the factory instance as a scope"), which the docs give as the way tests running in parallel "only observe measurements produced from within the same test case". Checked: two samplers in one process, each with a meter `testmod` and a counter `testmod:widgets`, each sampled only its own values; a counter on a meter with no scope reached neither; each listener was also told of 21 or 22 foreign instruments (the runtime's own and the other sampler's) and left them alone. |
| The mod registers each instrument with the sampler (by the source, `EnableMeasurementEvents` works on a listener that never called `Start`; not run) | A second step to forget: an instrument that is created but not registered is silently never sampled. |
| Filter by meter or instrument name | Two worlds in one process load the same packs, so the names are the same. Fails principle 4. |
| Implement `IMeterFactory` on the sampler | The interface is in the shared framework, but its contract adds caching meters by name, version and tags, and disposing them; the default implementation is in `Microsoft.Extensions.Diagnostics`, a package the goal does not grant. The scope option is the same mechanism without the extra duties, and can grow into the interface. |

**Chosen:** push. One sampler object per host (later per world) owns a `MeterListener` and is the scope of the
meters created through it. When an instrument of one of its meters is published it makes that instrument's
series and passes it to `EnableMeasurementEvents` as the state object; the `long` measurement callback casts
the state back and records into the series; once per tick the host calls the sampler with the tick, and it
writes each series' value for that tick into the series' ring. Zero bytes per value and per sampling.

What the slice takes, and what a tick's sample means:
- **`Counter<long>`: the sum of the values added during the tick** (0 if none), then it starts again from 0.
  Per-tick sums stay right after the ring has wrapped, and the pending sum cannot grow over a run. The sum is
  `checked`: overflow within a tick throws at the `Add` call (tier L: overflow must fail).
- **`Gauge<long>`: the last value recorded in or before the tick**, carried forward through ticks with no
  record; 0 until the first record.
- **Every series has exactly one sample for every tick the sampler is called with.** The ticks are held once
  per sampler, not per series.
- **Everything else is refused when the instrument is created**, with an exception thrown out of the mod's own
  `CreateCounter`/`CreateGauge` call that names the instrument: `UpDownCounter`, `Histogram` and the observable
  kinds (nothing in this goal records them; a histogram needs more than one number a tick); `int`, `short`
  and `byte` (tier L counts are `long`; widening them is one callback each when a caller needs it); `float`,
  `double` and `decimal` (tier L). Silently ignoring them would leave a mod with a metric that never appears.
- **A name that is not `pack:name`** (one colon, something on both sides) **is refused the same way**:
  `Metric 'widgets' (meter 'testmod') must be named 'pack:name'.` The refused instrument gets no series, and
  asking for it again is refused again (checked). The moddability rule: a bad mod fails loudly at load.
- **A value recorded with tags is refused** at the call (`Metric 'testmod:widgets' was recorded with tags; a
  series has none`): a series is one instrument, and folding tagged values together would hide them.
- The prototype's output for all of the above is in `tmp/t2/selfcheck.txt`.

**Ring buffer size.** One capacity for all of a sampler's series, set by the host when it makes the sampler,
as T1 chose for the profiler; fixed afterwards. A series costs 8 bytes a sample, plus 8 bytes a sample once
per sampler for the ticks. Measured with the chosen option, 100 series:

| capacity | memory | steady: median / p99 / max |
|---|---|---|
| 1,024 | 0.8 MB | 2.9 to 3.1 / 3.0 to 3.2 / 7 to 34 |
| 4,096 | 3.2 MB | 3.0 to 3.1 / 3.2 to 3.4 / 13 to 22 |
| 65,536 | 52 MB | 3.1 to 3.3 / 4.3 to 6.2 / 8 to 36 |

**4,096 samples a series** is what a host should pass unless it has a reason: 32 KB a series, no measurable
cost over 1,024, and at 65,536 the 99th percentile doubles (100 arrays of 512 KB no longer sit in cache) for
52 MB. A run longer than the capacity keeps its latest ticks; downsampling older data is out of scope.

**Sources** (all opened in this session):
- Runtime source, branch `release/10.0` (and `main` where said), fetched as raw files from
  https://github.com/dotnet/runtime/tree/release/10.0/src/libraries/System.Diagnostics.DiagnosticSource/src/System/Diagnostics/Metrics :
  `MeterListener.cs` (a callback per value type, `EnableMeasurementEvents`, no check that the listener was
  started), `Instrument.cs` and `Instrument.common.cs` (`RecordMeasurement` walks a lock-free list of
  subscriptions; publishing calls every started listener), `Meter.cs` (scope, the instrument cache, the
  feature switch), `ObservableInstrument.cs` and `ObservableGauge.cs` (the array per reading),
  `IMeterFactory.cs` (`Instrument.cs` was read from `main` only; what is drawn from it, that every started
  listener is told of a new instrument, is also what the self-check shows on the installed runtime); and
  https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Diagnostics.DiagnosticSource/src/System/Diagnostics/Metrics/ObservableInstrument.cs
  (the later fast path), and
  https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/libraries/Microsoft.Extensions.Diagnostics/src/Metrics/DefaultMeterFactory.cs
- https://learn.microsoft.com/en-us/dotnet/core/diagnostics/metrics-collection (the state object, "a few
  nanoseconds", the dictionary being "much slower", a callback per value type)
- https://learn.microsoft.com/en-us/dotnet/core/diagnostics/metrics-instrumentation (instrument kinds, the
  seven value types, thread safety, "<10 ns when no data is being collected", when to prefer observable
  instruments, `IMeterFactory` and isolation between tests)
- https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.metrics.meterlistener?view=net-10.0 and
  https://learn.microsoft.com/en-us/dotnet/api/system.diagnostics.metrics.meter.scope?view=net-10.0
- The measurements above (experiments run in this session).

**Share of the `diag-load` budget** (1,000 values across 100 series and one sampling a tick, the chosen
option, rings of 1,024 to 65,536; "after" is every pass after the first, a wider and worse range than
passes 5 and 6 alone):
- median 2.9 to 3.3 µs after, of 200 µs: 1.5 to 1.7% (21 to 24 µs, 10 to 12%, in a first pass);
- 99th percentile 3.0 to 7.1 µs after, of 400 µs: under 2% (24 to 27 µs, 6 to 7%, in a first pass);
- maximum 7 to 70 µs after, 358 to 642 µs in a first pass, of 2 ms: under 4% after, 18 to 32% in a first pass.
It fits alone, so nothing is parked and T8 is not blocked. With T1's zones the two mechanisms come to a
steady median of 33 to 38 µs a tick, 17 to 19% of the budget; T3 adds logging.

**For T5.**
- The callback runs on the thread that records, inside the `Add` or `Record` call, and the series is written
  without a lock: one sampler is written by one thread, as T1 chose for the profiler. Jobs are M1's.
- Series are kept in the order their instruments were created (a list), never read out of a dictionary; T10
  sorts by name for the file.
- The prototype gives a series made after sampling began zeros for the ticks before it existed. T5 has to
  say where a late series starts.
- An exception thrown from `InstrumentPublished` comes out of the mod's `CreateCounter` call and the meter
  does not cache the instrument for that name, though it still lists it; harmless, since it has no series.
- A mod that makes its own `new Meter("mypack")` instead of asking the sampler gets no series and no error
  (the self-check's meter with no scope). That is the chosen design's one silent path, and the listener
  cannot tell such a meter from a library's; T5 decides the public shape with that in mind (the fewer ways
  a mod has to get a `Meter` other than from the sampler, the better).
- The very first value a new process's listener received allocated 24 bytes once (seen at tick 0 with no
  warm-up, `stray-experiment.txt`). Warm up before measuring.

**For T4, T5, T7 and T8: the allocation counter can move without an allocation.** In 7 of 288 passes with
rings of 65,536 (`alone1` to `alone4` 24 passes, `nopgo1` and `nopgo2` 12, `gc-ring65536` 72,
`stray-default` 180) the bytes read for the measured ticks were not 0 (384 to 6,872; in `stray-default`,
which prints the tick, it was a single tick each time). Followed up (`stray-experiment.txt`): 400 short passes, each making 52 MB of new rings
so that gen2 collections overlap the ticks. The reading of `GC.GetAllocatedBytesForCurrentThread` moved in 18
ticks **with the floor option, which has no metrics code at all**, and in 29 with the chosen option; by less
than 8 KB each time (the ones printed); never with `DOTNET_gcConcurrent=0` (0 of 400 passes for either, the
one-time 24 bytes aside); still there with `DOTNET_TieredCompilation=0` (14 and 22). So it is the counter
moving while a background collection runs, not an allocation by the tick. That the cause is the runtime's
accounting of the thread's allocation context is inferred from the sizes, not read in its source. It never
happened with rings of 1,024 or 4,096 (inferred: no large arrays, so no background collection). An allocation test
that builds large arrays just before its measured ticks can read a few KB nobody allocated: keep the arrays
small, or let the collection finish before measuring.

**Risks and follow-ups noticed.**
- *For T8:* a cold process spends its first tenths of a second in unoptimized code whatever the mechanism,
  so in a 10,000-tick run the 99th percentile and the maximum are set by those first ticks, not by steady
  state: here a first-pass maximum of 0.36 to 0.64 ms for metrics beside T1's 0.73 to 0.76 ms for zones. If
  the two fall in one tick that is 1.4 ms of the 2 ms before logging.
- *For T3 and T14:* `Meter` has a feature switch, `System.Diagnostics.Metrics.Meter.IsSupported` (MSBuild
  `MetricsSupport`); with it off, listeners and instruments do nothing and no series would be sampled. The
  SDK on this PC (10.0.404) passes it to the build only when a project sets it, and no NativeAOT build was
  run here. T3's NativeAOT prototype is the cheapest place to see a counter reach a listener in a native
  binary, before T14 depends on it.
- When the runtime the engine ships on has the direct `Func<T>` path for observable instruments, pull
  becomes allocation-free and is the cheaper way to sample numbers a system already holds (entity counts,
  money supply). Not needed for this goal.
- A `Counter<long>` is not stopped from adding a negative value (.NET does not check either).
- Refusing by throwing out of `InstrumentPublished` stops the runtime telling the listeners after ours about
  that instrument (it calls them in a loop with no catch), and the refused instrument stays in the meter's
  list, so a listener started later is handed it again. Nothing in this goal reaches either: a sampler
  refuses only instruments of its own meters, and it starts its listener when it is made.

**Review.** The `reviewer` agent passed T2 (`c6012ad..68733e3`) with no required finding; it rebuilt the
prototype, reran the chosen option and the self-check, and checked the tables against the files. Its optional
notes are applied above: ranges that mixed passes 2 to 4 into "steady" are relabelled; the kept files and the
288-pass count are described; the `Instrument.cs` provenance is corrected; the silent path of an unscoped
meter and the side effect of throwing from `InstrumentPublished` are written down. One note is not taken: it
read the `DOTNET_TieredPGO=0` runs as all options in one process; they were one process per option (the
files only look alike because the header lines were cut), and the record now says so.

**Evidence.** `check.ps1 -Full`: `build 1.1s`, `tests (all) 16.9s`, `guard scan 0.2s`, `GREEN in 18.3s`. A
spike adds no test; what was looked at is the prototype's output (the files listed at the top), including
the self-check of the chosen sampler's edges.

## 2026-12-05: T3, spike: a source-generated log call to a JSONL line, and the logging package under NativeAOT

One source change: `quality/Packages.props` gains the version line of `Microsoft.Extensions.Logging.Abstractions`
10.0.15 (granted to this task). The prototype is throwaway code under git-ignored `tmp/t3/` (not committed):
`LogSpike.Sim` is a tier L library (references `Economicon.Core` and the package) holding the sink and every
option below; `LogSpike.Bench` is the host: the log methods the package's source generator writes, the load,
the timing and the checks. Both build under the repo's real settings (`dotnet build tmp/t3/LogSpike.Bench -c
Release`: 0 warnings, 0 errors, so `ILogger` and the generator raise no RS0030 in a tier L project). Output
kept: `bytes-alone.txt` and `bytes-optimised.txt` (bytes per call, one kind of sink per process),
`bytes-release.txt` and `bytes-debug.txt` (the first attempt, all sinks in one process), `time1.txt` to
`time3.txt` (one fresh process per option per file), `time-summary.md` (their ranges, made by
`summarize.py`), `aot/run.sh` and `aot/run-output.txt` (the container run), `aot/alone.sh`, `sources/` (the runtime source, docs and package manifests read, and
`generated-LoggerMessage.g.cs`, the code the generator wrote for the prototype).

**One thing is parked for the owner (Q1): a generated log call with a value-type parameter (an integer)
cannot reach a line without allocating in any build, and in a Debug build, which the fast gate tests, no
parameter can.** T6 and T7 are blocked by it. Everything else below is decided.

### Decision: which package, how world, tick and system reach a line, how the line is written and when it is flushed (T3, 2026-12-05)

**Scenario and machine.** 100 lines a tick: 10 systems, each 5 times a fixed message (`Market cleared`) and 5
times one with an integer and a string (`Built {Count} widgets for {Owner}`), 121 bytes a line on average
(12.1 KB a tick). 10,000 measured ticks after 100 warm-up ticks, per-tick time read with `Stopwatch` in the
host, bytes from `GC.GetAllocatedBytesForCurrentThread`. Release, .NET 10.0.15 (JIT), Windows 11 10.0.26200,
AMD Ryzen 9 9950X3D (16 cores, 32 threads), files on drive C: (an SSD), `Stopwatch.Frequency` 10,000,000. As in T2,
**each option runs alone in a fresh process**, six passes in a row, each pass to a new file (122.3 MB, deleted
after the pass): pass 1 is the scenario as goal.md states it (a cold process); "later" is passes 2 to 6.
Ranges are over three process runs. A self-check (`selfcheck`) shows every option below writes the same
35,324 bytes for the same 300 lines, and that a message, category and system holding a quote, a backslash, a
newline, a control character, `é`, `☃` and an emoji parse back unchanged with `System.Text.Json`.

**The package.**

| Option | What its manifest and source say |
|---|---|
| `Microsoft.Extensions.Logging.Abstractions` 10.0.15 | Holds `ILogger`, `LogLevel`, `LoggerMessageAttribute`, `LoggerMessage` and, packed as an analyzer, the source generator. One dependency on net10.0: `Microsoft.Extensions.DependencyInjection.Abstractions` (it comes along; no version line of its own is needed). MIT. |
| `Microsoft.Extensions.Logging` 10.0.15 ("the package that carries the same API") | Depends on the package above and adds `LoggerFactory`, filtering and options through `Microsoft.Extensions.DependencyInjection` and `Microsoft.Extensions.Options`: at least three more assemblies for a factory and a configuration system the engine's own sink does not use (design section 9: "our own sinks"). |

10.0.15 is the newest 10.0 version in the NuGet index and the runtime version this PC runs; 11.0.0 exists
and is left for when the engine moves to .NET 11.

**Who references it.**
- *`Economicon.Core` (chosen).* The sink is in Core (design section 3) and must implement `ILogger`, so Core
  needs the package. A project that references only Core then gets the API and the generator with no
  reference of its own: `LogSpike.Bench` has no package reference, reaches the package through its project
  reference to the tier L library, and its `[LoggerMessage]` methods were generated. The reference in Core
  must not be `PrivateAssets="all"`.
- *Only the host.* Core could then not implement `ILogger`; every host (`econ`, a game, a test) would carry
  the sink, and every mod its own package reference. Rejected.

**What a generated log call hands the sink** (read in the generated code and the `release/10.0` source, not
assumed). For `WidgetsBuilt(ILogger logger, int count, string owner)` the generator writes a static
`LoggerMessage.Define<int, string>(...)` delegate and `if (logger.IsEnabled(level)) callback(logger, count,
owner, null)`. The delegate calls `logger.Log(level, eventId, new LogValues<int, string>(formatter, count,
owner), exception, LogValues<int, string>.Callback)`. `LogValues<,>` is a private struct of the package. The
sink can get at the values in exactly two ways:
- call the formatter it was handed: `state.ToString()`, which is `string.Format(InvariantCulture, ...)`, a new
  string per call. With no parameters it returns the template string itself, so nothing is allocated;
- read the state as `IReadOnlyList<KeyValuePair<string, object?>>`: the cast boxes the struct unless the
  compiler can remove the box, and each pair holds its value as `object`, so an integer is boxed inside the
  package's own indexer.

Nothing is boxed at the call site, which is what the docs promise ("eliminates boxing, temporary allocations,
and copies to the maximum extent possible"); the allocation is on the sink's side of `ILogger.Log`, because
the only typed view of the values is private to the package.

**Bytes allocated per log call after warm-up** (100,000 calls after 10,000, four rounds, all equal; one kind
of sink per process). Messages: none = no parameters, int = an integer and a string, str = one string.

| What is called | unoptimised code (Debug build): none / int / str | optimised JIT code: none / int / str | NativeAOT: none / int / str |
|---|---|---|---|
| Generated method; sink calls the formatter | 0 / 80 / 48 | 0 / 80 / 48 | 0 / 80 / 48 |
| Generated method; sink reads the key-value pairs (`state is IReadOnlyList<...> values`) | 24 / 64 / 32 | 0 / 64 / 32 | 24 / 64 / 32 |
| Generated method; the same with the state cast at each use, so the compiler can drop the boxed state | 48 / 184 / 96 | 0 / 24 / 0 | 0 / 24 / 0 |
| Typed call on the sink's own logger (not `ILogger.Log`): template and values written straight into the line buffer | 0 / 0 / not measured | 0 / 0 (the timed load: 0 bytes a tick) | 0 / 0 / not measured |
| A scope pushed and popped (`LoggerExternalScopeProvider`; a key and a `long`, a key and a string) | 176, 152 | not measured | 176, 152 |

A message below the enabled level costs 0 in every row. Sources: `bytes-alone.txt` (Debug), `bytes-optimised.txt`
(Release with `DOTNET_TieredCompilation=0`, and the native binary), `aot/run-output.txt`. The timed load
agrees with the optimised column: the formatter path allocates 3,990 bytes a tick (50 strings) in 10 of the
15 later passes and 4,661 to 5,190 in the first one or two of each run, while the JIT is still settling; the
cast path 1,200 (50 boxed integers) and the typed call 0 in all 15. (The is-pattern path reads 4,400
there, 24 more per fixed message than with tiering off; it is rejected either way.)

**The first attempt measured the wrong code** (`bytes-release.txt`, kept; found by the reviewer): it ran the
Release build with default settings and each row lasted about 30 ms, less than the JIT waits before it
optimises a method, so its "Release" numbers were unoptimised code and equal to the Debug ones (48 and 184
for the cast path). T2 met the same trap with timings. The same holds for the first seconds of any process:
until the JIT has optimised the sink, a Release build allocates what the Debug column says.

What the table says:
- **An integer cannot get through.** The best any build does is 24 bytes a call: the box the package's
  indexer makes. The formatter's string is 80.
- **A string parameter alone gets through free in optimised code** (0 on the cast path) **but not in a Debug
  build** (96, or 48 through the formatter). The fast gate runs its tests in Debug.
- **A fixed message is free in every build only through the formatter.** The cast path costs 48 in Debug
  even then.
- (In the container's JIT run, in the first attempt, the formatter path with `Utf8JsonWriter` read 104 bytes
  and a last round of two rows read 93 and 95 where Windows read 80; not followed up, that attempt is
  superseded and the option is rejected below.)

**Options, how a message with parameters reaches the line.** With the package's generated methods: the
formatter (80 bytes a call with an integer and a string, 4 KB a tick in this load, one gen0 collection per
10,000 ticks) or the key-value pairs (24 bytes per value-type parameter in optimised code, 1.2 KB a tick
here; 96 to 184 in a Debug build). Without them: a typed call the sink itself offers (0 bytes in every
build; measured below at the same speed). ZLogger, the established zero-allocation logger on this API, gets
there the same way: its own interpolated-string handlers and its own `[ZLoggerMessage]` generator ("we have
managed to avoid the boxing of values", its README), not the package's generator. goal.md decides
"source-generated log methods" and asks for zero bytes per log call, with fast-tier tests; both cannot hold
for a message with an integer, and in the fast tier for a message with any parameter. Which gives way is the
owner's: **Q1**. For the package's generated methods the spike's choice is the formatter: it is the only
path that is free for a fixed message in a Debug build. If Q1's answer is to accept an allocation, the cast
path is the cheaper one in optimised builds and T6 should weigh the two again.

**Options, how `world`, `tick` and `system` reach a line** (generated methods, formatter path, file written
when the buffer is full; µs per tick of 100 lines):

| Option | later: median / p99 | bytes per tick | |
|---|---|---|---|
| **Held by the sink:** the log object has the world, and whoever drives the tick sets the tick and the system on it | 6.3 to 14.1 / 65 to 142 | 3,990 to 5,190 (the message strings) | one field write per tick and per system |
| **Logger scopes:** `BeginScope` per tick and per system on `LoggerExternalScopeProvider`, read back with `ForEachScope` for every line | 11.8 to 19.9 / 95 to 116 | 6,478 to 7,663 | each push allocates a scope object and changes an `AsyncLocal` (152 to 176 bytes); 11 pushes a tick |
| Passed as parameters of every message | not measured | | every log method of every mod would declare and pass three more values it does not own |

Scopes allocate per tick whatever the message costs and double the time. Design section 9's "per-world
scopes" is met by the log object being per world: the line carries `world` because the object that wrote it
belongs to that world, not because of a static or ambient scope (principle 4). `BeginScope` on the sink's
loggers does nothing in this slice.

**Options, writing the line as UTF-8** (generated methods, formatter path, file when the buffer is full):

| Option | later: median | per line |
|---|---|---|
| **By hand:** fixed parts as UTF-8 literals, numbers with `IUtf8SpanFormattable.TryFormat` (invariant), strings escaped (`"`, `\`, control characters) and converted with `Utf8.FromUtf16`, straight into the sink's byte buffer | 6.3 to 14.1 (6.3 to 6.6 in passes 5 and 6) | 63 to 66 ns |
| `Utf8JsonWriter` over the same buffer, `Flush` and `Reset` per line, relaxed encoder | 10.6 to 11.0 | 106 to 110 ns |
| A string per line and a `StreamWriter` | not measured | at least the 80-byte string again per line |

Both measured options allocate nothing themselves and give the same bytes for this load. By hand takes 40%
less time, is about 100 lines of code, and is the only one a typed call can write values into without first making a
string or a scratch buffer. `Utf8JsonWriter` escapes more than JSON needs even with the relaxed encoder (the
emoji came out as two backslash-u escapes, D83D and DE00, where the hand writer wrote the emoji), which is valid but not what a person reading the log wants. JSON Lines
asks for UTF-8, no byte order mark, one JSON value per line and `\n`; the hand writer does that, and a lone
surrogate becomes U+FFFD so a line is always valid UTF-8.

**Options, when the bytes leave the buffer** (typed call, by hand, a 64 KB buffer; µs per tick of 100 lines):

| Option | pass 1: median / p99 / max | later: median / p99 / max |
|---|---|---|
| No file at all (the cost of writing the lines into the buffer) | 16.6 to 21.9 / 84 to 95 / 363 to 631 | 6.0 to 6.4 / 12.5 to 16.7 / 106 to 219 |
| **Written to the file when the buffer is full**, by the tick's own thread | 20.4 to 23.3 / 137 to 138 / 611 to 2,071 | 5.9 to 6.3 / 69 to 116 / 452 to 2,392 |
| **The same, but the full buffer is handed to a thread of the host's that writes the file** (64 blocks of 64 KB; a write waits only when all are in flight) | 17.2 to 20.0 / 97 to 116 / 493 to 880 | 6.1 to 7.1 / 21 to 32 / 167 to 404 |
| Written to the file at the end of every tick | 22.5 to 25.4 / 126 to 135 / 528 to 751 | 10.2 to 11.5 / 68 to 95 / 256 to 620 |
| Each line handed to a `FileStream` with its default 4 KB buffer | 45.6 to 47.0 / 181 to 226 / 518 to 805 | 14.3 to 15.4 / 108 to 165 / 312 to 47,955 |
| Each line written to the file on its own (`FileStream` without a buffer) | 180 to 183 / 393 to 429 / 688 to 798 | 181 to 215 / 374 to 441 / 597 to 39,619 |
| Flushed to the disk every tick (`Flush(true)`; 1,000 ticks) | 1,082 to 1,106 / 1,362 to 3,717 / 1,911 to 71,683 | 1,070 to 1,137 / 1,274 to 3,419 / 1,438 to 72,198 |

- A write per line is 1.8 to 2.1 µs a line and alone takes the whole 200 µs median. Flushing to the disk
  every tick is over a millisecond. Both rejected.
- **Any write to the file on the tick's thread now and then takes milliseconds**, with the same code and
  input: of the 18 passes of "when the buffer is full" three had a worst tick over 2 ms (2.1, 2.1 and 2.4 ms),
  and the other options that write on the tick's thread had single passes with a worst tick of 4 to 48 ms
  (`time1.txt` to `time3.txt`; the cause is below the engine, in the file system, and was not looked into).
  The median does not show it and the 99th percentile barely does.
- With a thread of the host's doing the write, the worst tick of 15 later passes is 167 to 404 µs, the 99th
  percentile a third. Two of 18 passes filled all 64 blocks once or twice and the tick then waited (the load
  here produces 12 KB every 6 µs, about 2 GB a second, far more than a game's ticks would).

**Sources** (all opened in this session; the files are in `tmp/t3/sources/`):
- Package manifests and version list:
  https://api.nuget.org/v3-flatcontainer/microsoft.extensions.logging.abstractions/index.json ,
  https://api.nuget.org/v3-flatcontainer/microsoft.extensions.logging.abstractions/10.0.15/microsoft.extensions.logging.abstractions.nuspec ,
  https://api.nuget.org/v3-flatcontainer/microsoft.extensions.logging/10.0.15/microsoft.extensions.logging.nuspec
- Runtime source, branch `release/10.0`, under
  https://github.com/dotnet/runtime/tree/release/10.0/src/libraries (fetched as raw files):
  `Microsoft.Extensions.Logging.Abstractions/src/LoggerMessage.cs` (`Define`, the `LogValues` structs),
  `LogValuesFormatter.cs` (`Format()` returns the template; `Format<T0, T1>` is `string.Format`),
  `LoggerExternalScopeProvider.cs` (a new `Scope` and an `AsyncLocal` change per push), `ILogger.cs`,
  `gen/LoggerMessageGenerator.Emitter.cs` (when `Define` is used and when a struct is generated; both give the
  sink a formatter and key-value pairs, nothing else), the two packages' project files,
  `System.Private.CoreLib/src/System/IO/FileStream.cs` (default buffer 4,096) and
  `Strategies/FileStreamHelpers.cs` (buffered only when the buffer size is over 1),
  `System.Text.Json/src/System/Text/Json/Writer/Utf8JsonWriter.cs` (`Reset()` keeps the output)
- The generated code itself: `tmp/t3/sources/generated-LoggerMessage.g.cs` (generator 10.0.15.3008)
- Docs, read as their source files under https://github.com/dotnet/docs/tree/main/docs :
  `core/extensions/logging/source-generation.md` and `high-performance-logging.md` (what the generator
  promises), `overview.md` (scopes), `library-guidance.md`,
  `standard/serialization/system-text-json/use-utf8jsonwriter.md` and `character-encoding.md` (the default
  and the relaxed encoder)
- https://jsonlines.org/ (UTF-8, no byte order mark, a JSON value per line, `\n`)
- Prior art for the trade-off: https://raw.githubusercontent.com/Cysharp/ZLogger/master/README.md and
  https://api.nuget.org/v3-flatcontainer/zlogger/2.6.2/zlogger.nuspec (its dependencies)
- The measurements above (experiments run in this session).

**Chosen.**
- **Package:** `Microsoft.Extensions.Logging.Abstractions` 10.0.15, referenced by `Economicon.Core` (not as a
  private asset); its version line is in `quality/Packages.props` as of this task.
- **Context:** held by the sink. One log object per host (per world from M1) is made with its world; the
  code that drives the tick sets the tick and the system on it; it hands out a logger per category, and
  every line a logger writes carries the three values of that moment.
- **The line:** written by hand as UTF-8 into a byte buffer the log object owns; one JSON object and `\n`.
- **Flushing:** Core writes the buffer to a `Stream` the host gave it when the buffer is full, and when the
  host calls flush or disposes the log. Core opens no file and starts no thread; what the stream is belongs
  to the host. On a path with a tick budget the host must not let the tick's thread write the file (the
  measurements above): it hands over a stream that passes full buffers to a thread, or keeps the lines in
  memory until the run ends. T8 decides which for the benchmark and T11 for the verb.
- **The package's generated methods:** the sink implements `ILogger` and calls the formatter. A fixed message
  costs 0 bytes in every build; one with parameters costs its message string (80 bytes here).
- **Messages with parameters on a tick path:** Q1.

**NativeAOT.** In a Linux container on this PC (`mcr.microsoft.com/dotnet/sdk:10.0-aot`, Ubuntu 24.04.5,
.NET 10.0.15), from a copy of the worktree's `quality/`, build props, `src/Economicon.Core` and the two
prototype projects, so under the repo's real settings (trim and AOT warnings are errors):
`docker run --rm -v "<worktree>:/src:ro" -v "<worktree>\tmp\t3\aot\out:/out" mcr.microsoft.com/dotnet/sdk:10.0-aot sh /src/tmp/t3/aot/run.sh`,
which runs
- `dotnet build tmp/t3/LogSpike.Bench -c Release`: 0 warnings, 0 errors;
- `dotnet publish tmp/t3/LogSpike.Bench -c Release -r linux-x64 -p:PublishAot=true -o /work/aot`: exit 0, a
  2,134,552-byte binary;
- `dotnet .../LogSpike.Bench.dll lines /out/jit.jsonl` and `/work/aot/LogSpike.Bench lines /out/aot.jsonl`:
  25,012 lines each, through the generated methods on the formatter path (by hand and with `Utf8JsonWriter`),
  the key-value path and the typed call, with the awkward characters, `long.MinValue` and `long.MaxValue`, a
  lone surrogate and a message below the enabled level. **2,975,227 bytes each**;
- `cmp /out/jit.jsonl /out/aot.jsonl`: exit 0, and the same SHA-256 (`80a10edb...1606a2e`). With one byte
  changed in a copy `cmp` exits 1 (`differ: char 1001, line 9`).

T2's open point is closed there too: in the native binary a `Counter<long>` on a meter whose scope is the
listener delivered 42 of 42 to its `MeterListener` (`meter`), with `MetricsSupport` left at its default.

**First estimate of a `diag-load` tick** (T1's zones, T2's metrics, this task's 100 lines with the typed call;
µs; the sums assume the three worst ticks fall together, which nothing has measured yet):

| | zones | metrics | log lines, file written by a host thread | sum | budget |
|---|---|---|---|---|---|
| median, later passes | 30.4 to 34.3 | 2.9 to 3.3 | 6.1 to 7.1 | 39 to 45 | 200 |
| 99th percentile, later passes | 33 to 59 | 3.0 to 7.1 | 21 to 32 | 57 to 98 | 400 |
| maximum, later passes | 66 to 97 | 7 to 70 | 167 to 404 | 240 to 571 | 2,000 |
| maximum, pass 1 (a cold process) | 727 to 757 | 358 to 642 | 493 to 880 | 1,578 to 2,279 | 2,000 |

The median and the 99th percentile use a quarter of the budget or less. The maximum fits with room once the
process is warm. In a cold process it is at the limit: each mechanism's worst tick is one of the first after
the 100 warm-up ticks, while the JIT is still replacing code (T2 verified that cause), so they may well fall
together. That is T8's first thing to measure. It is not parked: the sum is a bound, not a measurement, and
if the tick's own thread wrote the file the bound would be 1,696 to 3,470 µs, which is why it must not.
Allocation: 0 bytes a tick for zones, metrics and typed log calls; 4 KB a tick if the 50 parameterised lines
went through the package's generated methods.

**For T6.**
- The generator reaches a project through its reference to Core only if Core's package reference lets
  analyzers flow (the default did in the prototype; `PrivateAssets="all"` would not).
- `Microsoft.Extensions.DependencyInjection.Abstractions.dll` ships beside the package's assembly.
- The generator gives each method an event id (a number derived from the method name); the line does not
  carry it.
- The formatter and `TryFormat` are both invariant-culture; the repo builds with `InvariantGlobalization`.
- The prototype throws when one piece of a line is longer than the buffer; T6 needs a rule for a message
  longer than the buffer (write it in pieces).
- The prototype's template reader knows neither `{{` nor a format after `:`; whichever answer Q1 gets, a
  typed call needs a stated boundary for templates.
- Level names (`info`, `warn`, ...) and the order of the fields are T6's; the prototype's line is
  `{"world":1,"tick":0,"system":"market","level":"info","category":"spike.market","message":"Market cleared"}`.

**Risks and follow-ups noticed.**
- *For T8 and T11:* a file write on the tick's thread reached 2 to 48 ms in single passes here. The benchmark
  must say where its lines go, and the verb's file is identical either way (the bytes do not depend on which
  thread writes them).
- *For T14:* the comparison between the JIT build and the native binary held for 25,012 lines in the
  container; `cmp` and a one-byte change behave as T14 needs.
- A background writer is the host's in this design. If M1's world needs one for every game, it can move
  into the engine then; `Thread` is not on the tier L ban list, but nothing in M0 needs Core to own one.
- The line buffer is written by one thread, as T1 and T2 chose for the profiler and the sampler. Jobs are M1's.
- Lines still in the buffer are lost if the process dies; flushing to the disk per tick costs over a
  millisecond, so a failure bundle (M2) has to flush on failure instead.
- ZLogger (Q1's third option) was read, not measured: whether its generated calls reach a sink of ours with
  zero bytes in a Debug build and under NativeAOT is unknown. If the owner leans that way, measure it first.
- An allocation test of a Release build must let the JIT finish optimising before it measures (the first
  attempt above); a Debug build has no such delay. For T4 to T7.
- *For T15:* `tests (all)` read 23.0 to 23.4 s in this task's three full gates against 16.9 s after T2, with
  no test added. Not looked into (Docker Desktop was running; the package line is the only change the tests
  see).

**Review.** The `reviewer` agent's first pass (`770b15f..8c436d0`) asked for changes. Required and fixed: the
bytes table's "Release" column was unoptimised code, so the claim that no build helps was too strong (each
sink was re-measured alone, in optimised JIT code and in the native binary; the table, the conclusion and Q1
now say 24 bytes per value-type parameter in optimised code, nothing free with a parameter in Debug); and the
`Utf8JsonWriter` sentence quoted the emoji instead of its escapes. Its notes are applied: the list of slow
file writes is given as a range, the container's odd JIT readings are all named, and ZLogger being
unmeasured is a follow-up. It confirmed the timings, the NativeAOT run and the quotations against the raw
files, and that parking Q1 is the right call. Its second pass (`8c436d0..f79ad8a`) was PASS: it reproduced
the corrected bytes rows itself. Its three notes are applied: the formatter path's bytes per tick are given
for the settled passes and the others, Q1 names the cast-at-each-use path its numbers come from, and Q1's
fifth option says its zero rests on the compilers' escape analysis, not on the API.

**Evidence.** `check.ps1`: `build 2.4s`, `tests (fast) 2.2s`, `guard scan 0.5s`, `GREEN in 5.1s` (the first
build after the package line). `check.ps1 -Full`: `build 1.7s`, `tests (all) 23.0s`, `guard scan 0.4s`,
`GREEN in 25.1s`; after the review fixes `build 1.2s`, `tests (all) 23.4s`, `guard scan 0.4s`, `GREEN in 25.0s`. A spike adds no test; what was looked at is the prototype's output: the self-check on
Windows and in the native binary, the two byte tables, the three timing files and the container run.

## 2026-12-05: T4, profiler zones in Economicon.Core

Built what T1's record chose, in `src/Economicon.Core` (commit `db993ba`):
- `Profiler` (sealed, an instance): the host constructs it with a `TimeProvider` and a capacity. `OpenZone(name)`
  reads the handed time source and returns a `Zone`; `ZonesClosed` counts every zone closed; `RecordCount` and
  `GetRecord(index)` read the records held, oldest first.
- `Zone` (`readonly ref struct`): `Dispose` reads the time again and writes one record.
- `ZoneRecord` (`readonly record struct`): `Name`, `Start`, `Duration`, in the time source's timestamp units.
- A full store is a ring: each closed zone overwrites the oldest record. What was overwritten is
  `ZonesClosed - RecordCount`.
- `PublicAPI.Unshipped.txt` gained 25 lines (granted), none changed. Two carry the analyzer's `~` (oblivious)
  mark: the `Equals(object)` and `ToString()` the compiler writes for a record struct.
- `Economicon.Core.csproj` is unchanged (still tier L) and `quality/` is untouched. Core's only time call is
  `GetTimestamp()` on the instance it was handed.

**Names (agents decide).** `Profiler`, `Zone`, `ZoneRecord`, in namespace `Economicon.Core` beside the existing
types. `OpenZone` instead of design section 9's `Zone("name")`: the method would share its name with the type
it returns, and "open" pairs with the close that `Dispose` does. The call site keeps the design's shape:
`using var _ = profiler.OpenZone("name");`.

**Left out on purpose.** `Profiler` does not expose the time source's frequency: nothing in T4 reads it. T9
needs it to convert to microseconds and adds it then (one property over `TimeProvider.TimestampFrequency`).

**Arguments are checked at the public boundary** (a mod calls these): a null time source or name throws
`ArgumentNullException`, a capacity under 1 and an index outside the records held throw
`ArgumentOutOfRangeException`, each naming the parameter.

**Tests** (`tests/Economicon.Core.Tests/ProfilerTests.cs`, fast tier, 11 cases; `FakeTime` is a `TimeProvider`
that stands still until the test moves it):
- `OpenZone_Closed_RecordsNameStartAndDuration`, `OpenZone_NestedInAnother_RecordsEachWhenItCloses`;
- `OpenZone_MoreClosedThanCapacity_KeepsTheLatestOldestFirst`,
  `ZonesClosed_MoreClosedThanCapacity_CountsTheOverwrittenToo`;
- `Constructor_CapacityNotPositive_ThrowsNamingCapacity`, `Constructor_NoTimeSource_ThrowsNamingTime`,
  `OpenZone_NoName_ThrowsNamingName`, `GetRecord_IndexOutsideTheRecordsHeld_ThrowsNamingIndex`;
- `OpenZone_AfterWarmUp_AllocatesNothingPerZone`: 1,000 nested pairs to warm up, then 10,000 pairs measured
  with `GC.GetAllocatedBytesForCurrentThread`, real `TimeProvider.System`, ring of 64 so it wraps: 0 bytes.

**Red seen for each.** The first test: `CS0246` for the missing types (a stub that records nothing cannot
build here: CA1822 and IDE0060 are errors). The ring: `IndexOutOfRangeException`. Validation: "no exception
thrown", `OverflowException`, `IndexOutOfRangeException`. The allocation test, with `GC.KeepAlive(new
object())` added to `Close` by hand: `Expected: 0 But was: 480000` (20,000 zones of 24 bytes); removed, never
committed. The nested test passed as soon as the first did, so it was checked by mutation: with the start kept
in the profiler instead of in the zone it failed with `Expected: ZoneRecord { Name = market, Start = 10,
Duration = 20 } But was: ZoneRecord { Name = market, Start = 20, Duration = 10 }`; reverted.

**What was looked at.** No `econ` verb reaches zones until T11, so a throwaway host under git-ignored
`tmp/t4/ZoneProbe` (builds under the repo's settings, 0 warnings) ran the real `Profiler` with
`TimeProvider.System`. Capacity 3, zones `outer` around `first` and `second`, then `third`:
`closed 4, kept 3, frequency 10000000` and the records `second (duration 1)`, `outer (duration 1308)`,
`third (duration 0)`, in close order with `first` overwritten.

The same probe ran T1's scenario (1,000 zones a tick, 10,000 ticks after 100 warm-up ticks, ring of 65,536,
Release, three passes in each of three fresh processes, same PC as T1):

| | median | p99 | max | bytes |
|---|---|---|---|---|
| `Profiler` (T4), pass 1 | 33.4 to 34.0 µs | 92 to 105 µs | 920 to 1,006 µs | 0 |
| `Profiler` (T4), passes 2 and 3 | 33.1 to 33.7 µs | 67 to 103 µs | 151 to 258 µs, once 1,579 µs | 0 |
| T1's prototype class, rerun now, pass 1 | 34.5 to 35.8 µs | 96 µs | 861 to 872 µs | 0 |
| T1's prototype class, rerun now, passes 2 and 3 | 33.3 to 33.6 µs | 68 to 76 µs | 205 to 235 µs | 0 |

Both are slower than T1's record (30.4 µs median, 33 µs p99, 66 to 79 µs max when steady), and by the same
amount, so the difference is the PC at the time of this run and not the code in Core: the prototype's
unchanged binary was rerun minutes apart from the probe (two processes). What loaded the PC was not found. The
argument checks T4 added do not show: the real class is at or under the prototype in every column but one
outlier. One steady pass had a 1.6 ms maximum. Zones alone are still inside the budget (median 17%, p99 at
most 26%, maximum at most 79% of 2 ms in that one pass), but the maximum has less room than T1 measured.

**Evidence.** `check.ps1`: `build 1.4s`, `tests (fast) 2.0s`, `guard scan 0.4s`, `GREEN in 3.9s`.
`check.ps1 -Full`: `build 1.5s`, `tests (all) 23.1s`, `guard scan 0.5s`, `GREEN in 25.1s` (T3's was 23.0 to
23.4 s, so T4 adds nothing measurable to the slow tier).

**Review.** The `reviewer` agent passed T4 (`3d71a07..db993ba`) with no required finding and one follow-up
(below).

**Follow-ups noticed.**
- `default(Zone).Dispose()` throws `NullReferenceException`, and the struct's implicit `Zone()` is public API.
  Nothing in the repo reaches a default `Zone`. A retail build that makes `OpenZone` return `default` (T1's
  record) has to make `Dispose` accept it, so it belongs with that work.
- *For T8:* the first-pass maximum is about 1 ms for zones alone on a loaded PC, half the 2 ms budget. Run the
  benchmark on a quiet PC and say in its record what else was running.
- A zone disposed twice (a `using` plus an explicit `Dispose`) is recorded twice: a `readonly ref struct`
  cannot know it was closed. Nothing in the repo does this.

## 2026-12-05: T5, metrics in Economicon.Core

Built what T2's record chose, in `src/Economicon.Core` (commits `5980048`, `dca5d93`, `85ed2c7`):
- `MetricSampler` (public, sealed, `IDisposable`): the host makes it with a capacity. `CreateMeter(name)` returns
  a `System.Diagnostics.Metrics.Meter` whose scope is the sampler; a `Counter<long>` or `Gauge<long>` created
  on it gets a series, and its values reach the series through the listener's state object. `Sample(tick)`
  closes a tick: every series gets its sample for it. Read back with `SeriesCount`, `GetSeriesName(series)`,
  `SampleCount`, `GetTick(sample)` and `GetValue(series, sample)`, samples counted from the oldest held.
- `MetricSeries` (internal): the value for the tick in progress and the ring of samples. A counter's sample is
  the `checked` sum of the tick, then it starts again from 0; a gauge's is the last value, carried forward.
- The ring is one slot per tick shared by every series (ticks held once per sampler); once full, each tick
  overwrites the oldest.
- Refused, with an exception out of the caller's own `CreateCounter`/`CreateGauge` (or `Add`) that names the
  metric: a name that is not `pack:name` (`Metric 'widgets' (meter 'testmod') must be named 'pack:name'.`);
  anything but `Counter<long>` and `Gauge<long>` (`... is not a Counter<long> or a Gauge<long>; nothing else is
  sampled.`); a value recorded with tags (`Metric 'testmod:widgets' was recorded with tags; a series has
  none.`). A refused instrument gets no series.
- `PublicAPI.Unshipped.txt` gained 10 lines (granted), none changed. `Economicon.Core.csproj` and `quality/`
  are untouched; Core is still tier L.

**Decided here, beyond T2's record.**
- *Where a late series starts:* zero for the ticks before it existed. Logged as assumption A4 in questions.md
  with the options.
- *A name that is already a series of the sampler is refused* (`Metric 'testmod:widgets' (meter 'othermod') is
  already a series of this sampler.`). A series' identity is its `pack:name` (moddability rule), T10 writes
  series under that name, and two meters of one sampler (or a counter and a gauge on one meter) could
  otherwise give two series with one name. Asking the same meter for the same instrument twice is not a
  duplicate: the meter hands back the one it has.
- *The sampler disposes the meters it made.* The runtime keeps every meter in a static list until it is
  disposed (`Meter.cs`, `s_allMeters`, lines 18, 95 and 509 of the `release/10.0` file in `tmp/t2/sources/`),
  and a listener started later is told of all their instruments. Options: the caller disposes each meter (a
  mod will forget, and a process that makes many worlds keeps every instrument of every one), or the sampler,
  which is already the meters' scope, keeps them and disposes them with itself (6 lines). Experiment: without
  it, `Dispose_WithAMeterMade_TakesItsInstrumentsOutOfTheProcess` fails with `Expected: <empty> But was:
  < "testmod:widgets" >`.
- *Exception types:* the name and duplicate refusals are `ArgumentException`, as in T2's prototype. The
  analyzer (MA0015) requires a parameter name, so the message ends in `(Parameter 'instrument')`, the
  parameter of the sampler's own method and not of the mod's call; the tests match the sentence with
  `StartsWith`. The kind and tag refusals are `NotSupportedException`. The kind message no longer prints the
  type through reflection (the prototype's "Counter`1 of Int32").
- *The read API is on the sampler* (five members), not a public series type: a series' samples sit in the
  sampler's ring, so a series object could not answer "the value at sample 3" by itself.
- *Names (agents decide):* `MetricSampler`, `CreateMeter`, `Sample`, in namespace `Economicon.Core`.
- *The silent path T2 noted stays:* a mod that makes its own `new Meter("mypack")` gets no series and no
  error; a listener cannot tell such a meter from a library's. `CreateMeter` is the one way the engine offers.

**Arguments are checked at the public boundary:** a capacity under 1, a series index or a sample index outside
those held throw `ArgumentOutOfRangeException` naming the parameter. A null meter name is refused by the
runtime's `MeterOptions`.

**Tests** (`tests/Economicon.Core.Tests/MetricSamplerTests.cs`, fast tier, 29 cases):
- `Sample_CounterAddedSeveralTimesInATick_GivesTheSumOfThatTick`,
  `Sample_GaugeRecordedSeveralTimesInATick_GivesTheLastValueAndCarriesItForward`,
  `Add_SumOfATickOverflows_Throws`;
- `CreateCounter_NameNotPackName_ThrowsNamingTheMetric` (4 names),
  `CreateInstrument_NotACounterOrGaugeOfLong_ThrowsNamingTheMetric` (`Counter<int>`, `Gauge<double>`,
  `UpDownCounter<long>`, `Histogram<long>`, `ObservableGauge<long>`),
  `CreateGauge_NameAlreadyASeries_ThrowsNamingTheMetric`, `Add_WithATag_ThrowsNamingTheMetric`;
- `Sample_MoreTicksThanCapacity_KeepsTheLatestInTickOrder`,
  `Sample_TwoSamplersWithTheSameMetric_EachHoldsOnlyItsOwnValues` (with a third meter that has no sampler),
  `Sample_SeriesMadeAfterSamplingBegan_HasZeroForTheTicksBeforeIt`;
- `Dispose_WithAMeterMade_TakesItsInstrumentsOutOfTheProcess`;
- `Constructor_CapacityNotPositive_ThrowsNamingCapacity`, `GetSeriesName_NoSuchSeries_ThrowsNamingSeries`,
  `GetTick_SampleOutsideThoseHeld_ThrowsNamingSample`, `GetValue_NoSuchSeriesOrSample_ThrowsNamingIt`;
- `AddRecordAndSample_AfterWarmUp_AllocateNothing`: a counter and a gauge, 100 warm-up ticks, then 1,000 ticks
  of 20 values and one sampling each, measured with `GC.GetAllocatedBytesForCurrentThread`, ring of 64 so it
  wraps (and small, as T2's note on the byte counter asks): 0 bytes.

**Red seen for each.** The first test: `CS0246` for the missing type (a stub cannot build here). The gauge:
`Expected: (2, 7) But was: (2, 107)`. Overflow: `no exception thrown`. The ring: `IndexOutOfRangeException`.
The four refusals: `no exception thrown` (11 cases). Dispose: `But was: < "testmod:widgets" >`. Validation:
`no exception thrown`, `OverflowException`, `IndexOutOfRangeException`, `"index"` for the parameter name.
Three tests passed as soon as they were written, so each was checked by a mutation, then reverted, never
committed:
- two samplers, with the scope check changed to `instrument.Meter.Scope is not MetricSampler`: failed;
- the late series, with a series keeping its own position in the ring: `Expected: (4, 0) But was: (4, 8)`;
- allocation, with `GC.KeepAlive(new object())` in the series' `Record`: `Expected: 0 But was: 480000`
  (20,000 values of 24 bytes); the same in its `Sample`: `But was: 48000` (2,000 samplings: two series a tick).

**What was looked at.** No `econ` verb reaches metrics until T11, so a throwaway host under git-ignored
`tmp/t5/MetricProbe` (builds under the repo's settings, 0 warnings; output in `tmp/t5/probe1.txt` to
`probe3.txt`) ran the real `MetricSampler`. Capacity 3, five ticks, a counter added `tick` and 10 each tick, a
gauge recorded twice each tick but not in tick 4: `2 series, 3 samples held of 5 ticks`,
`testmod:widgets` = 13, 14, 15 and `testmod:stock` = 21, 21, 35 for ticks 3, 4, 5, and
`refused: Metric 'widgets' (meter 'testmod') must be named 'pack:name'. (Parameter 'instrument')`.

The same probe ran T2's scenario (1,000 values across 100 series and one sampling a tick, 10,000 ticks after
100 warm-up ticks, ring of 4,096, Release, six passes in each of three fresh processes, same PC as T2; µs per
tick). T2's unchanged prototype binary (its chosen option) was rerun minutes apart, two processes
(`tmp/t5/t2state1.txt`, `t2state2.txt`):

| | median | p99 | max | bytes | latest sum |
|---|---|---|---|---|---|
| `MetricSampler` (T5), pass 1 | 33.4 to 33.8 | 78.6 to 83.9 | 464 to 507 | 0 | 521,625 |
| `MetricSampler` (T5), passes 2 to 6 | 3.6 to 3.7 | 7.5 to 8.0 | 93 to 192 | 0 | 521,625 |
| T2's prototype, rerun now, pass 1 | 7.2 to 9.9 | 68.8 to 71.0 | 436 to 589 | 0 | 521,625 |
| T2's prototype, rerun now, passes 2 to 6 | 3.6 to 3.9 | 7.6 to 8.2 | 103 to 200 | 0 | 521,625 |

- Once the JIT has settled the real class and the prototype are the same (3.6 µs median, 1.8% of 200 µs; p99
  under 2% of 400 µs; maximum under 10% of 2 ms), and both sample the same values as T2's record (521,625).
  Both are slower today than T2 recorded (3.0 to 3.1 / 3.2 to 3.4 / 13 to 22), by the same amount, so it is
  the PC at the time of the run, as T4 found for zones; what loaded it was not found.
- The first pass of the real class has a higher median than the prototype's first pass today (33 against 7 to
  10 µs; T2 recorded 23). It is the JIT's tiers, not the sampler: with `DOTNET_TieredCompilation=0` the
  probe's pass 1 is 3.6 / 7.8 / 141 µs, the same as its later passes (`tmp/t5/probe-notiering.txt`); with
  `DOTNET_TieredPGO=0` pass 1 is 29.8 / 60.2 / 440 µs and later passes are unchanged (`probe-nopgo.txt`). How
  long a cold process stays in unoptimized code depends on what else it has compiled, which differs between
  the two hosts.

**Evidence.** `check.ps1`: `build 1.6s`, `tests (fast) 2.0s`, `guard scan 0.6s`, `GREEN in 4.1s`.
`check.ps1 -Full`: `build 1.5s`, `tests (all) 23.5s`, `guard scan 0.7s`, `GREEN in 25.7s` (T4's was 23.1 s, so
T5 adds nothing measurable to the slow tier).

**Review.** The `reviewer` agent passed T5 (`5f3ffdf..85ed2c7`) with no required finding; it reran the full
gate (`GREEN in 24.8s`) and repeated the scope-check mutation. Its nit is applied (the test helpers moved to
the end of the test file, in a `test:` commit after the reviewed range); its follow-up is the last one below.

**Follow-ups noticed.**
- *For T8:* in a cold process the first 10,000 ticks of metrics alone have a median of 33 µs and a 99th
  percentile of about 80 µs (17% and 20% of the budget), beside T4's 33 µs and about 100 µs for zones. The
  benchmark as goal.md states it (100 warm-up ticks in a fresh process) measures mostly unoptimized code.
- `Sample` does not check that ticks increase; the host supplies them, and World (M1) will own the tick.
- `MetricSampler` and `Profiler` each hold the same few lines of ring arithmetic (oldest slot, wrap). A shared
  piece is worth it when a third ring appears.
- After `Dispose`, `Sample` still adds samples, `CreateMeter` still returns a meter (never disposed by the
  sampler, never sampled) and recording on the old instruments does nothing, all silently. Nothing in the
  repo uses a disposed sampler.

## 2026-12-05: T9, write the recorded zones as Chrome-trace JSON

T6 and T7 are blocked by Q1 (unanswered) and T8 depends on T7, so T9 was the first workable task.

### Decision: which events and which top-level form the trace uses, and how times become microseconds (T9, 2026-12-05)
**Options, events.** What the profiler holds is one record per closed zone (name, start, duration), in the
order zones closed, so an inner zone comes before the zone around it.
- *Complete events (`ph: "X"`), one per record.* The format: "Each complete event logically combines a pair of
  duration (B and E) events", with `ts` the start and `dur` the duration, and "using complete events to replace
  the duration events can reduce the size of the trace to about half". "Unlike duration events, the timestamps
  of complete events can be in any order." So a record becomes an event as it is: no sorting, no second pass,
  nothing kept between records.
- *Begin and end pairs (`ph: "B"` and `"E"`).* "The timestamps for the duration events must be in increasing
  order for a given thread" and "The B event must come before the corresponding E event". The records are in
  close order, so the writer would have to split each into two events and sort all of them by time (an index
  array of twice the ring), and break ties so that an outer zone's B precedes an inner one's at the same
  timestamp, which the records cannot tell apart: no depth is stored (T1). Twice the events and about twice the
  file. Its one advantage, an event for a zone that never closed, does not apply: the profiler records a zone
  when it closes.
- Both forms must nest on a thread ("It is not possible to have non-nested duration events for a given
  thread"; Perfetto: "requires duration events (B/E pairs and X events) to nest"). Zones opened with `using`
  on one thread nest, and what a full ring leaves is a subset of nested zones, which still nests.

**Options, top level.**
- *A bare array of events.* The shortest. Its own advantage is that "the ] at the end of the JSON Array Format
  is optional", for tracers that cannot finish the file cleanly; this writer writes the whole ring at once
  after the run, so it never needs that.
- *An object with `traceEvents`.* "There is one required property, traceEvents, and some optional properties",
  and other properties "are assumed to be metadata for the trace". A reader (T11's tests, a script) asks for a
  named property, and the file can later say more about itself (how many zones the ring overwrote, for one)
  without its shape changing for anyone who reads it. Costs 16 bytes.

**Options, times.** `ts` and `dur` are in microseconds ("provided at microsecond granularity"; `dur` "in
microseconds"); the spec's examples carry fractions (`"ts": 1.1`, `1234523.3`) and Perfetto's importer turns a
fractional value into whole nanoseconds (`llround(value * 1000.0)`, the same function for `ts` and `dur`).
Whole microseconds would write most zones as 0: T4 measured 33 ns a zone.
- *Decimal arithmetic:* `units * 1,000,000 / frequency` in `decimal`. A `long` times a million always fits
  (9.2e24 against 7.9e28), so nothing overflows; the result is exact for the real frequencies (10,000,000 on
  Windows gives one decimal, 1,000,000,000 on Unix gives three); no `float` or `double`; `Utf8JsonWriter`
  writes it with `Utf8Formatter`, which has no culture. One line.
- *Whole seconds and remainder in `long`* (T1's note): `units / frequency` seconds plus `units % frequency`
  scaled, then the integer and fraction parts formatted by hand. Also exact and float-free, but three steps and
  hand-written digits, and a negative value (a broken time source) needs its own care.
- *Starts relative to the earliest zone held* (T1's other suggestion): smaller numbers, but a pass over the
  ring to find the origin, and a trace no longer says when on the host's clock a zone ran. Not needed for
  overflow once the arithmetic is decimal.
- Ruled out: `TimeProvider.GetElapsedTime` (uses `double`, T1) and the product in a `long`, which wraps in
  silence: with it `Write_StartTooLargeToMultiplyInALong_IsStillExact` gave `Start = -2011107970`.

**Sources** (opened in this session):
- Trace Event Format (Google, "Last updated: October 2016"):
  https://docs.google.com/document/d/1CvAClvFfyA5R-PhYUmn5OOQtYMH4h6I0nSsKchNAySU/preview . The preview page
  returned only its title; the text was read through the same document's `/export?format=txt`. All the quotes
  above without another name are from it.
- Perfetto on the format: https://perfetto.dev/docs/getting-started/other-formats ("Chrome JSON files can be
  opened directly in the Perfetto UI"; X events shown as slices; nesting required; overlapping events go to a
  separate overflow track) and https://perfetto.dev/docs/faq ("a legacy trace format ... supported on a
  best-effort basis").
- Perfetto's importer, `main` on raw.githubusercontent.com/google/perfetto:
  `src/trace_processor/sorter/trace_sorter.h` (once an X event is pushed, events are ordered by `ts` and then,
  for X, by `max - dur`: at the same timestamp the longer event comes first, file order last),
  `src/trace_processor/importers/common/slice_tracker.cc` (a slice that starts inside the open one and ends
  after it is an overlap; one that fits is its child), `src/trace_processor/importers/json/json_trace_parser.cc`
  (an overlapping X goes to the `thread_overlapping_slice` track) and `json_trace_tokenizer.cc` (`CoerceToTs`;
  `pid`, `tid` and `cat` may be missing).

**Chosen.** Complete events in an object with `traceEvents`, times as decimal microseconds on the host's
clock. X is the form whose rules match what the profiler stores: any order, start and duration together.
Whether an outer zone written after an inner one with the same start (common on Windows, where the clock
steps by 100 ns and a zone lasts 33 ns) still nests was the open point, and the importer's source settles it:
it sorts X events itself, longer first. Each event carries `name`, `cat` (`"zone"`), `ph`, `pid`, `tid`, `ts`
and `dur`: the spec's general event structure lists the first six and `args` and marks only `tts` and `cname`
optional; `args` is "any arguments provided", and a zone has none. `pid` and `tid` are both 1: a profiler is
written by one thread (T1), so its zones are one track.

### What was built
- `ChromeTrace.Write(Profiler profiler, Stream output)` (`src/Economicon.Core/ChromeTrace.cs`, public, static):
  writes `{"traceEvents":[...]}` with `Utf8JsonWriter`, one X event per record held, oldest first. No
  reflection, no serializer: the writer is called field by field. The stream is the host's, as T3's record
  chose for the log; Core opens no file and does not close the stream.
- `Profiler.TimestampFrequency` (public): the handed time source's units per second, as T4 left for T9. Public
  because a mod that reads `GetRecord` has no other way to turn `Start` and `Duration` into time.
- `PublicAPI.Unshipped.txt` gained 3 lines (granted), none changed. `Economicon.Core.csproj` and `quality/`
  are untouched: still tier L, no exception added; `System.Text.Json` is in the shared framework, so no
  package.
- `FakeTime` (tests) gained a `Frequency`, 1,000,000 unless a test sets it.

**Tests** (`tests/Economicon.Core.Tests/ChromeTraceTests.cs`, fast tier, 8 cases, each parses the output with
`System.Text.Json`):
- `Write_ClosedZone_WritesACompleteEventWithStartAndDurationInMicroseconds` (10 MHz: 1,234,567 units is
  123,456.7 µs, 25 units is 2.5 µs);
- `Write_ClosedZone_PutsTheEventOnOneThreadOfOneProcessUnderACategory`;
- `Write_NestedZones_WritesEachWithItsOwnStartAndDuration`,
  `Write_MoreZonesClosedThanCapacity_WritesTheOnesStillHeld`;
- `Write_StartTooLargeToMultiplyInALong_IsStillExact` (1 GHz, 9e15 units: 9,000,000,000,000.123 µs, 0.033 µs);
- `Write_NameWithCharactersJsonMustEscape_EscapesThem` (quote, backslash, tab, newline, U+0001, `é`);
- `Write_NoProfiler_ThrowsNamingProfiler`, `Write_NoOutput_ThrowsNamingOutput`.

**Red seen for each.** The first: `CS0103: The name 'ChromeTrace' does not exist` (a stub cannot build here,
as in T4). The track fields: `KeyNotFoundException` for `cat`. The null checks: `NullReferenceException`, and
`ArgumentNullException` naming `utf8Json` (the writer's parameter) instead of `output`. Four passed as soon
as they were written, so each was checked by a mutation, reverted and never committed:
- times computed in `long`: `Expected: Start = 123456.7, Duration = 2.5 But was: Start = 123456, Duration = 2`
  and `Expected: Start = 9000000000000.123, Duration = 0.033 But was: Start = -2011107970, Duration = 0`;
- `GetRecord(0)` for every event: the nested test `Expected: market, Start = 10, Duration = 20 But was: bids,
  Start = 12, Duration = 3`, the full-ring test `Expected: c ... But was: b ...`;
- the name written without escaping: `JsonReaderException: 'h' is invalid after a value`.
The escape test first asked for `\"` and was red for that: `Utf8JsonWriter` writes `\u0022` (and `\u00E9` for
`é`), which is as valid, so the test now asks that the name reads back and that no raw quote, tab, newline or
control character is in the file.

**What was looked at.** No `econ` verb reaches the trace until T11, so a throwaway host under git-ignored
`tmp/t9/TraceProbe` (builds under the repo's settings, 0 warnings) ran the real `Profiler` with
`TimeProvider.System` and wrote files. Four zones, `outer` around `first "quoted"` and `second`, then `third`:

```
{"traceEvents":[{"name":"first \u0022quoted\u0022","cat":"zone","ph":"X","pid":1,"tid":1,"ts":467225267151.8,"dur":135.6},
{"name":"second","cat":"zone","ph":"X","pid":1,"tid":1,"ts":467225267321.2,"dur":778.6},
{"name":"outer","cat":"zone","ph":"X","pid":1,"tid":1,"ts":467225267131.7,"dur":968.2},
{"name":"third","cat":"zone","ph":"X","pid":1,"tid":1,"ts":467225268100,"dur":0}]}
```

(one line in the file; broken here to fit). The starts are this PC's time since boot (5.4 days); `outer`
(…131.7 to …099.9) contains `first` and `second`. The file was not opened in ui.perfetto.dev: no browser in
this session. That it nests there rests on the importer's source above, and step 2 of *How the owner will
check it* shows it.

The same probe wrote a full ring of 65,536 zones (the size T1 measured with), Release, same PC as T1, three
passes: 5,515,020 bytes (84 a zone) in 40.3, 34.1 and 31.3 ms, with 17.6 MB allocated each time.

**Evidence.** `check.ps1`: `build 1.5s`, `tests (fast) 2.0s`, `guard scan 0.7s`, `GREEN in 4.1s`.
`check.ps1 -Full`: `build 1.5s`, `tests (all) 22.8s`, `guard scan 0.6s`, `GREEN in 25.0s` (T4's was 23.1 s:
nothing added to the slow tier).

**Follow-ups noticed.**
- Writing a full ring allocates 17.6 MB for a 5.5 MB file: `Utf8JsonWriter` keeps everything until it is
  disposed and its buffer doubles. That is once, after the run, in this goal. A writer that is called while a
  game runs (M2's hitch capture) should flush as it goes (`BytesPending` over a threshold), which makes the
  memory constant.
- The trace does not say how many zones the ring overwrote (`ZonesClosed - RecordCount`). The object form
  has room for it as a property beside `traceEvents`; T11 can also put it in the `--json` summary.
- A time source whose `TimestampFrequency` is 0 makes `Write` throw `DivideByZeroException`. Nothing in the
  repo has one (`TimeProvider`'s default is `Stopwatch.Frequency`).
- Perfetto reads `ts` through a `double`. On a nanosecond clock that leaves whole nanoseconds only up to 2^53
  ns, 104 days after boot; past that, starts and ends are rounded separately by a few nanoseconds and a zone
  could land on the overflow track. Writing starts relative to the earliest zone held would remove it.
- `MicrosecondsPerSecond / frequency` has a repeating fraction for a frequency that does not divide a power
  of ten (none exists on the three OSes): `decimal` then writes up to 28 digits, still valid JSON.

**Review.** The `reviewer` agent passed T9 (`6922130..83fa768`) with no required finding; it ran `-Full`
itself (`GREEN in 25.1s`) and repeated two of the mutations. Its nit (a cast in a test's `foreach`) is
applied. Its follow-up: no test writes a profiler with no closed zones; the output is `{"traceEvents":[]}` by
construction and nothing in the repo reaches it.

## 2026-12-05: T10, write the sampled metric series as JSON

T6 and T7 are still blocked by Q1 (unanswered) and T8 depends on T7, so T10 was the first workable task.

### Decision: the shape of the metric file and its name (T10, 2026-12-05)
What the sampler holds is a rectangle: one tick per slot, shared by every series, and one value per series per
tick held (T5; A4 gives a late series zeros so that it stays one).

**Options, shape.** Measured at `diag-load` size with a throwaway host (below): 100 series, a full ring of
4,096 ticks, Release, three passes in one process, each shape written with `Utf8JsonWriter` to a file.

| shape | file | time | allocated |
|---|---|---|---|
| ticks once, a `values` array per series (chosen; the real `MetricJson`) | 2,497,353 bytes | 8.1 to 13.4 ms | 8.8 MB |
| `[tick, value]` pairs per series | 5,354,162 bytes | 16.1 to 27.0 ms | 17.7 MB |
| a line per tick naming every series (JSON Lines) | 9,493,695 bytes | 49.3 to 58.8 ms | 20.6 MB |

- *Ticks once, values per series:* `{"ticks":[...],"series":[{"name":"pack:name","values":[...]}]}`. It is the
  rectangle as it is held. Grafana's wide format is this: "When a collection of time series shares the same
  _time index_ ... they can be stored together", so "less data is sent to the browser", in a frame that is "a
  collection of fields organized as columns" where "All fields in the frame must be of the same length". The
  condition (identical time fields) always holds here. A reader gets a series as one array to plot or sum.
- *Pairs per series:* a Prometheus range result gives each series its own `"values" : [ [ 1435781430.781,
  "1" ], [ 1435781445.781, "1" ] ]`. It suits series whose sample times differ, which these never do; here it
  repeats every tick 100 times and is 2.1 times the size.
- *A line per tick:* streams (a line can be appended as each tick closes) and matches `log.jsonl`. But the
  file is written once from the ring after the run, a late series would change the keys from one line to the
  next, and it is 3.8 times the size.

**Options, how a series is keyed.**
- *An array of `{"name", "values"}` objects in name order (chosen).* An array's order is part of JSON, so the
  order written is the order every reader sees, and an object per series has room for more about it later (its
  kind, a unit) without the shape changing.
- *An object keyed by `pack:name`.* Shorter to look up (`.series["testmod:widgets"]`). But RFC 8259: "An object
  is an unordered collection of zero or more name/value pairs", and "JSON parsing libraries have been observed
  to differ as to whether or not they make the ordering of object members visible"; and the name of a metric,
  which a mod chooses, would be a key instead of a value.

**Options, line ends.** One line, as `trace.json` is (chosen: `Utf8JsonWriter` as it comes, no line end at
all, so nothing to get wrong between OSes); or indented, which puts each of 400,000 numbers on its own line;
or a line per series, which `Utf8JsonWriter` cannot lay out, so it means a hand-written writer. Nothing in the
goal reads the file by line.

**Order of series.** By name, ordinal (`StringComparer.Ordinal`): character codes, no culture, the same on
every machine. The repo sets `InvariantGlobalization`, so a culture comparer happens to give the same order
here (tried: `StringComparer.InvariantCulture` passes every test); ordinal is still what the code says, since
a host built without that setting would differ.

**Numbers.** Ticks and values are JSON integers, every digit of the `long` written. RFC 8259: "numbers that
are integers and are in the range [-(2**53)+1, (2**53)-1] are interoperable"; beyond that a reader that keeps
numbers as doubles (JavaScript) rounds. `System.Text.Json` reads them exactly (the tests read back
`long.MinValue` and `long.MaxValue`). Prometheus writes its values as strings; the alternative here would be
the same, and every reader would then have to convert. Not done: see the follow-ups.

**Sources** (opened in this session):
- Grafana, data frames: https://grafana.com/developers/plugin-tools/key-concepts/data-frames (the wide and
  long formats; the quotes above).
- Prometheus HTTP API: https://prometheus.io/docs/prometheus/latest/querying/api/ . The matrix example under
  "Range queries" is quoted as read. The fetch cut the page off before its "Range vectors" section, so why its
  values are strings was not read and is not claimed here.
- RFC 8259: https://www.rfc-editor.org/rfc/rfc8259.txt (sections 1, 4 and 6).
- The experiment: `tmp/t10/MetricFileProbe` (git-ignored, builds under the repo's settings with 0 warnings),
  output in `tmp/t10/probe1.txt`, same PC as T1 to T9.

**Chosen.** `metrics.json`: `{"ticks":[...],"series":[{"name":"pack:name","values":[...]}, ...]}` on one line,
series in ordinal order of their names, `values[i]` being the series' sample for `ticks[i]`, oldest tick held
first. It is the smallest and fastest of the three, it is what the sampler already holds, and its order does
not rest on a parser. The name is T11's to use: Core writes to the host's stream and opens no file, as for the
log (T3) and the trace (T9).

### What was built
- `MetricJson.Write(MetricSampler sampler, Stream output)` (`src/Economicon.Core/MetricJson.cs`, public,
  static, 63 lines): `Utf8JsonWriter` called field by field through the sampler's public read API. No
  reflection, no serializer, no float, nothing read from the machine or a clock.
- `PublicAPI.Unshipped.txt` gained 2 lines (granted), none changed. `Economicon.Core.csproj` and `quality/` are
  untouched: still tier L, no exception added, no package.

**Tests** (`tests/Economicon.Core.Tests/MetricJsonTests.cs`, fast tier, 7 cases):
- `Write_SampledSeries_WritesEachSeriesUnderItsNameWithItsTicksAndValues` (a counter and a gauge over three
  ticks, parsed with `System.Text.Json`);
- `Write_SameSamplesFromInstrumentsCreatedInAnotherOrder_GivesIdenticalBytes` (two samplers, instruments made
  in opposite orders, the same values);
- `Write_SeveralSeries_WritesThemInOrdinalOrderOfTheirNames` (`b:`, `a:`, `B:` come out `B:`, `a:`, `b:`);
- `Write_SampledSeries_WritesExactlyTheseBytes`: the whole file as a string, with `long.MinValue` and
  `long.MaxValue`. It runs on the three OSes in CI, so it is also the check that the bytes do not depend on
  the machine: no line end, no byte order mark;
- `Write_NameWithCharactersJsonMustEscape_EscapesThem` (a metric's name is a mod's input);
- `Write_NoSampler_ThrowsNamingSampler`, `Write_NoOutput_ThrowsNamingOutput`.

**Red seen for each.** The first: `CS0103: The name 'MetricJson' does not exist` (a stub cannot build here).
Creation order: `Values differ at index [40] Expected: 119 But was: 115`. Name order: `Expected: "B:widgets"
But was: "b:widgets"`. The null checks: `NullReferenceException`, and `ArgumentNullException` naming
`utf8Json` instead of `output`. Two passed as soon as they were written, so each was checked by a mutation,
reverted and never committed:
- the writer made with `Indented = true`: the exact-bytes test `Expected string length 103 but was 193`;
- the name written without escaping: `JsonReaderException: 'h' is invalid after a value`.
A third mutation, sorting with `OrdinalIgnoreCase`, turned the name-order test red (`But was: "a:widgets"`).

**What was looked at.** No `econ` verb reaches the metric file until T11, so the throwaway host ran the real
`MetricSampler` and `MetricJson`. T5's small scenario (capacity 3, five ticks) wrote

```
{"ticks":[3,4,5],"series":[{"name":"testmod:stock","values":[21,21,35]},{"name":"testmod:widgets","values":[13,14,15]}]}
```

which is what T5's probe read from the sampler, with `stock` first though `widgets` was created first. The
`diag-load`-size file from two separate processes has the same SHA-256 (`5A54E259...AD64AEC0`) and holds no
`\r` and no `\n`.

**Evidence.** `check.ps1`: `build 1.5s`, `tests (fast) 2.0s`, `guard scan 0.7s`, `GREEN in 4.3s`.
`check.ps1 -Full`: `build 1.5s`, `tests (all) 23.7s`, `guard scan 0.7s`, `GREEN in 25.9s` (T9's was 22.8 s
for the tests; these seven are fast-tier and add nothing to the slow tier).

**Follow-ups noticed.**
- A value or tick beyond 2^53 is exact in the file but rounded by a reader that keeps numbers as doubles (a
  browser, some `jq` builds). Nothing in this goal reads the file that way; if a chart in a browser ever does,
  the choice is values as strings.
- Writing the `diag-load`-size file allocates 8.8 MB for 2.5 MB, for the reason T9 noted for the trace (the
  writer keeps everything until it is disposed). Once, after the run.
- The file does not say whether a series is a counter or a gauge, nor how many ticks the ring overwrote. The
  object per series and the top-level object have room for both.
- No test writes a sampler with no series or no samples: `{"ticks":[],"series":[]}` by construction.

**Review.** The `reviewer` agent passed T10 (`ac913ed..cfe5178`) with no required finding and no nit; it ran
`-Full` itself (`GREEN in 26.2s`). Its follow-up: the exact-bytes test pins an ASCII name only, so the bytes
of an escaped, non-ASCII metric name are read back but not pinned for the JIT and NativeAOT comparison (T14).
The escaping is the library's and no metric in the repo has such a name; the cheapest fix later is that name
in the pinned expectation.

## 2026-12-05: T6, logging: a JSONL sink behind the Microsoft.Extensions.Logging API

Q1 was answered (option 1, under delegation), so this builds T3's record plus the typed call beside `ILogger`.
Commits `16b388b..4c2b22d` and this entry.

### Decision: the shape of the typed log call (T6, 2026-12-05)
**Question:** Q1's answer asks for "a typed method on the same logger (a template and its values, written
straight into the line)" with a listed set of parameter types. Which C# shape?
**Options:**
- *(a) A template and `params ReadOnlySpan<LogValue>`*, `LogValue` being a small struct an integer (`long`) or a
  string converts to implicitly: `logger.Write(level, "Built {Count} widgets for {Owner}", count, owner)`. One
  method for any number of values; the listed types are the conversions that exist, so another type does not
  compile. The csharplang proposal does not promise where the span's storage lives (it only says the argument is
  built "as though the arguments were used as expression elements in a collection expression", and its
  motivation is that the "compiler is able to avoid an implicit array allocation"), so the allocation tests are
  the guard: measured 0 bytes a call in Debug (the fast gate) and Release (the full gate and the host below).
- *(b) Generic overloads per number of values* (`Write<T0, T1>(level, template, T0, T1)` with
  `IUtf8SpanFormattable`), T3's prototype shape: `string` does not implement that interface, so every mix of
  number and string positions needs its own overload, or an unconstrained `T` that is tested at run time and
  boxed in a Debug build.
- *(c) An interpolated string handler* (`logger.Write(level, $"Built {count} widgets for {owner}")`), ZLogger's
  way: the compiler calls `AppendLiteral` and `AppendFormatted` per piece, a trailing `out bool` skips the holes
  when the level is off, and the handler's overloads choose the types. No template to read at run time. But
  the holes lose their names (design section 9 wants structured lines later, and M1's generator starts from
  the same `{Name}` templates the logging package uses), the handler begins the line before the holes are
  evaluated, so a hole that throws leaves half a line unless the message is buffered first, and Q1's answer
  describes a template and its values.
**Sources:** opened in this session:
https://raw.githubusercontent.com/dotnet/csharplang/main/proposals/csharp-13.0/params-collections.md ,
https://learn.microsoft.com/en-us/dotnet/csharp/whats-new/csharp-13 (the `params` collections section; it says
nothing about allocation),
https://learn.microsoft.com/en-us/dotnet/csharp/advanced-topics/performance/interpolated-string-handler ;
T3's record for (b) and ZLogger; the measurements below. The record was written after (a) was built, not
before: (b) and (c) were weighed against the working code, and neither gave a reason to rebuild.
**Chosen:** (a). It is the shape Q1's answer names, keeps the hole names, cannot leave half a line, and is 0
bytes in every build measured. The method is called `Write`, not `Log`: `ILogger` has an extension
`Log(LogLevel, string, params object[])`, so a typed `Log` handed a value of another type would compile
against that extension and box, silently.

### What was built
- `JsonLinesLog` (`src/Economicon.Core/JsonLinesLog.cs`, public): made with the host's `Stream`, the world and
  the lowest level written; `Tick` and `System` are set by whoever drives the tick; `CreateLogger(category)`;
  `Flush()`. A line is
  `{"world":7,"tick":42,"system":"market","level":"info","category":"testmod.trade","message":"Market cleared"}`
  and `\n`. Levels are `trace`, `debug`, `info`, `warn`, `error`, `critical`. It never reads a clock.
- `JsonLinesLogger` (public, `ILogger`): the package's generated methods go through `Log<TState>` and the
  formatter (0 bytes without parameters, the message string with them, as T3 measured); `Write(level,
  template, values)` is the typed call. `BeginScope` does nothing (T3). A logged exception is written as an
  `exception` field after the message (A5).
- `LogValue` (public struct): converts from `long` (so from every smaller integer) and from `string`; no
  string is written `(null)`, as the package's formatter writes it.
- `LogTemplate` (internal): a template is text with `{Name}` holes. `{{`, `}}`, a format after `:`, an
  alignment after `,`, an unclosed or stray brace, and a number of values other than the number of holes are
  refused with an `ArgumentException` naming the template, before the first byte of the line is written.
- `LineBuffer` (internal): 64 KB of UTF-8 written by hand (T3), flushed to the stream when full. A text longer
  than the buffer goes out in pieces; a lone surrogate becomes U+FFFD.
- `Economicon.Core.csproj` references `Microsoft.Extensions.Logging.Abstractions` (not private, so the API
  and the generator reach projects that reference Core; the test project's `[LoggerMessage]` methods are
  generated that way). The version line was already in `quality/Packages.props` (T3); nothing in `quality/`
  changed. `PublicAPI.Unshipped.txt` gained 17 lines (granted), none changed. Core is still tier L with no
  exception added.
- `tests/Economicon.Quality.Tests/FixtureProject.cs` references the logging assembly beside
  `Economicon.Core.dll`, as a project reference would bring it: a fixture that uses Core's logging types
  could not compile otherwise.

**Where T3's record is amended.** The log has `Flush()` and is not `IDisposable`: it owns nothing but a byte
array, the stream is the host's, and one way to get the last lines out is enough. The buffer size is fixed
(T3's 64 KB), not a parameter: nothing needs another size. T3's "a message longer than the buffer" is
handled (in pieces), and its template boundary is the one above.

**Tests** (`tests/Economicon.Core.Tests/JsonLinesLogTests.cs`, fast tier, 36 cases;
`tests/Economicon.Quality.Tests/TypedLogCallTests.cs`, slow tier, 1):
- acceptance 1: `Log_GeneratedMethodOnANamedCategory_WritesOneLineCarryingContextLevelCategoryAndMessage`,
  `Log_CharactersJsonMustEscape_ReadBackUnchanged` (quote, backslash, newline, return, tab, two control
  characters, `é`, `☃`, an emoji, in the system, the category and the message),
  `Log_BelowTheEnabledLevel_WritesNothing`, `Log_CalledWithoutAskingWhetherTheLevelIsEnabled_WritesNothing`,
  `Write_BelowTheEnabledLevel_WritesNothing`, `Write_AtEachLevel_WritesTheLevelsName`,
  `Write_TickAndSystemSetBetweenLines_EachLineCarriesThoseOfItsMoment`;
- the typed call: `Write_TemplateWithAnIntegerAndAString_WritesExactlyTheseBytes`,
  `Write_SameMessageAsAGeneratedMethod_WritesTheSameBytes` (with `long.MinValue` and a quoted string),
  `Write_NoString_WritesWhatTheGeneratedMethodWrites`, and its boundary:
  `Write_FewerValuesThanHoles_...`, `Write_MoreValuesThanHoles_...`,
  `Write_TemplateWithMoreThanTextAndNamedHoles_ThrowsNamingTheTemplateAndWritesNothing` (8 templates), and
  `Build_OfATypedLogCallWithAValueThatIsNeitherIntegerNorString_FailsNamingTheValuesType` (a fixture passing
  `1.5` fails with only CS1503, "cannot convert from 'double' to 'Economicon.Core.LogValue'");
- acceptance 2: `Log_GeneratedMethodWithoutParametersAfterWarmUp_AllocatesNothingPerCall` and
  `Write_AnIntegerAndAStringAfterWarmUp_AllocatesNothingPerCall`: 10,000 calls after 1,000, into a fixed
  2 MB `MemoryStream` so the buffer is flushed some 18 times inside the measured calls, and the bytes written
  are checked so the calls cannot have been skipped;
- also `Write_MessageLongerThanTheBuffer_WritesItWhole` (270,006 characters),
  `Write_LoneSurrogate_...`, `Log_WithAnException_WritesItAfterTheMessage`, and four null-argument checks.

**Red seen for each.** The first test: `CS0246: 'JsonLinesLog' could not be found`. Level check: `Expected: 0
But was: 111` and `ArgumentOutOfRangeException` for `None`. Escaping: 4 line feeds where 1 was expected. The
typed call: `CS1061: 'JsonLinesLogger' does not contain a definition for 'Write'`. The template boundary: "no
exception thrown" for 8 of 10 cases and `ArgumentOutOfRangeException` for 2. The exception field: `Expected
string length 169 but was 108`. The fixture build: `CS0234` until the fixture referenced the logging
assembly. Tests that passed when written were each turned red by a mutation, reverted and never committed
(output kept in `tmp/t6/mutations*.txt`): a string made per line (`Expected: 0 But was: 480000`, both
allocation tests); the tick kept from its first set; the rest of a long text dropped; the surrogate not
replaced (`But was: "Note: half "`); each null check removed; a null string not replaced (`"Note: 0"`); the
typed call ignoring the level; and a conversion from `double` added to `LogValue` (the fixture then builds:
`Expected: not equal to 0 But was: 0`).

**What was looked at.** No `econ` verb reaches the log until T11, so a throwaway host (`tmp/t6/LogLook`, not
committed) ran the real sink from a project that references only Core. Its file, read back:

```
{"world":1,"tick":1,"system":"transport","level":"info","category":"look.market","message":"Market cleared"}
{"world":1,"tick":1,"system":"transport","level":"warn","category":"look.market","message":"Built 12 widgets for Ana \"the smith\" ☃"}
```

and so on for three ticks; the Debug-level call between them wrote nothing; two runs gave the same SHA-256
and no `\r`. Release, the same machine as T3 (Ryzen 9 9950X3D, .NET 10.0.15), 100 lines a tick (10 systems,
each 5 generated fixed messages and 5 typed calls with an integer and a string), 10,000 ticks after 100,
three passes in a process, three processes, bytes discarded (`Stream.Null`): **0 bytes allocated in every
pass**; median 10.5 to 11.2 µs a tick in passes 2 and 3 (12.4 to 15.8 in pass 1), 99th percentile 24 to 29
µs (112 to 119 in pass 1), maximum 190 to 321 µs (411 to 605 in pass 1). Into a `MemoryStream` the numbers
are the same. T3's prototype read 6.0 to 6.4 µs for 100 typed calls: here half the lines go through
`ILogger.Log` and the formatter, and every typed call checks its template first. It is 5% of the 200 µs
median and was not tuned; T8 measures the whole tick.

**tradegame-game** (acceptance 3). With the environment variable `EngineRoot` set to
`C:/Users/Trenton/source/repos/economicon--m0-diagnostics/`, in `../tradegame-game`:
`pwsh -NoProfile -File scripts/check.ps1 -Full` gave `build 1.8s`, `tests (all) 2.0s`, `guard scan 0.2s`,
`GREEN in 4.0s`, exit 0, and `git -C ../tradegame-game status --porcelain` printed nothing. The planner's
trap did not bite: that repo's `Directory.Packages.props` imports the main checkout's `Packages.props`, which
has no logging line, but the package comes through the project reference to this worktree's Core with the
version Core resolved. Its `bin/Release/net10.0` holds `Microsoft.Extensions.Logging.Abstractions.dll`
10.0.15 and an `Economicon.Core.dll` that contains `JsonLinesLog`, so it was this worktree's Core that was
built. The environment variable works as the property (the planner's unverified guess).

**Evidence.** `check.ps1`: `build 1.4s`, `tests (fast) 1.9s`, `guard scan 0.9s`, `GREEN in 4.2s`.
`check.ps1 -Full`: `build 1.6s`, `tests (all) 24.4s`, `guard scan 0.9s`, `GREEN in 27.0s` (T10's was 23.7 s
for the tests; the one new slow test builds a fixture, about 1 s).

**Follow-ups noticed.**
- M1: a generator in `Economicon.Analyzers` can write the typed calls from attributed partial methods (Q1's
  answer), and could check templates at build time instead of on every call.
- `LogValue` takes integers and strings. `Fixed64`, booleans and IDs get a conversion when a caller has them.
- A bad template or a wrong number of values is only reported when the call's level is enabled.
- The line carries neither the event id nor the values as separate fields; the hole names are in the
  template for when a structured line is wanted.
- The exception field holds `Exception.ToString()`: a thrown exception's stack trace differs between JIT and
  NativeAOT, so a run that logs one is not byte-identical between them. Nothing in M0 logs an exception.
- `JsonLinesLog.System` hides the `System` namespace inside that one class; nothing there needs the
  qualified name.
- The category is escaped again for every line; pre-encoding it per logger is the first thing to try if T8
  shows the log lines matter.
**Review.** The `reviewer` agent passed T6 (`16b388b..58bc133`) with no required finding; it ran both gates
(`GREEN in 26.0s`, `GREEN in 4.7s`) and the `tradegame-game` gate itself (`GREEN in 3.2s`, clean status),
fuzzed the 64 KB flush from outside the repo (800 alignments of awkward text, 81 of `long.MinValue` and
`long.MaxValue`, 20,000 mixed lines: no mismatch), ran 29 odd templates through `Write`, and confirmed that an
8-character string per call reads as 400,000 bytes in the allocation measurement. Its two test nits are
applied: `Write_SameMessageAsAGeneratedMethod_WritesTheSameBytes` now also asserts the message itself, so it
cannot pass on two empty streams, and the exact-bytes test's string holds `é ☃`, which pins that non-ASCII
text is written as itself and not as backslash-u escapes. Its other notes:
- a `char` converts to `long`, so `logger.Write(level, "{C}", 'x')` logs `120`: a follow-up with the other
  `LogValue` conversions above;
- the typed call's decision record was written after the code, which inverts *Decide with evidence*. Agreed:
  Q1 had fixed the mechanism, but the shape should have been compared first.
After the nits: `check.ps1 -Full`: `build 1.2s`, `tests (all) 23.8s`, `guard scan 0.9s`, `GREEN in 26.0s`.

## 2026-12-05: T7, the diag-load scenario and a fast-tier test that a tick of it allocates nothing

Commits `14e6c5f` and this entry. Starting commit `3d09bcb`. Throwaway code and raw output are under
git-ignored `tmp/t7/` (not committed).

### Decision: where the diag-load scenario lives, and what its three users share (T7, 2026-12-05)
**Question:** The allocation test (here), the benchmark (T8) and the verb's workload (T11) must not each have
their own idea of a `diag-load` tick. Which assembly holds it, and what is shared?
**Options:**
- *(a) `Economicon.Cli` (the `econ` host), as a public class the callers hand a `Profiler`, a `MetricSampler`
  and a `JsonLinesLog`.* Design section 9 makes benchmark scenarios something `econ bench` runs ("A new hot
  path adds a scenario") and section 3 lists `Economicon.Cli` under Tooling, so this is where the scenario
  will be wanted in M1 and where T11's verb is. `econ` references only `Economicon.Core`, and Core names no
  assembly in an `InternalsVisibleTo` (none in the repo), so the scenario can only reach the public API, as a
  mod does: the compiler holds it to that. `Economicon.Cli.Tests` already references `econ` and drives
  `Program.Run`; a BenchmarkDotNet project or a slow-tier test (T8's choice) references it the same way. Cost:
  one public type in an executable, which nothing but tests and the benchmark will use.
- *(b) `Economicon.Core`, public.* Everything could reference it, but a synthetic load would become part of
  the engine's declared public API (`PublicAPI.Unshipped.txt`), shipped to every game and mod, in the tier L
  assembly. It is not a mechanism.
- *(c) A library of its own (`src/Economicon.Scenarios` or the like).* Clean references, but design section 3
  lists the engine's assemblies and has no such one: a new engine assembly for one class is a departure from
  the design, which is the owner's.
- *(d) A test project.* The verb in `src/` cannot reference a test assembly, so T11 would copy the tick.
- *(e) One source file linked into each user (`<Compile Include Link>`).* No new assembly, but three compiled
  copies under three projects' settings, and the test would no longer prove the code the benchmark times.
**Sources:** `docs/design/2026-12-04-engine-design.md` sections 3 (the assembly table and the dependency
rule) and 9 ("How performance is tested", the `econ` verb table); `src/Economicon.Cli/Program.cs` and
`tests/Economicon.Cli.Tests/InfoCommandTests.cs` (the public entry the tests already drive); a search of the
repo for `InternalsVisibleTo` (no match under `src/` or `quality/`).
**Chosen:** (a). **Shared:** the tick itself, `DiagLoad.RunTick(tick)`: its 10 systems of 100 steps, the
zones, the instruments and their names, the log lines. **Each caller's own:** the three mechanisms it hands
in, so the time source, the ring sizes, the log's stream, the world and the number of ticks. The test uses
rings of 64 and a stream that only counts line feeds; the benchmark runs 10,000 ticks after 100 and decides
where its lines go (T8); the verb writes real files and decides whether its workload is this tick (T11). The
100 warm-up ticks are the callers' too: a constant in the test, and T8 has its own.

### Decision: how allocation is counted on every thread the scenario uses (T7, 2026-12-05)
**Question:** The test must show zero bytes for the whole tick. Which counter, on which threads?
**Options:**
- *(a) `GC.GetAllocatedBytesForCurrentThread()` around the measured ticks, on the thread that runs them.*
  The docs: "Gets the total number of bytes allocated to the current thread since the beginning of its
  lifetime." Exact for that thread and blind to every other, so it is the whole count only if the tick uses
  no other thread.
- *(b) `GC.GetTotalAllocatedBytes(precise: true)`.* The docs: "Gets a count of the bytes allocated over the
  lifetime of the process"; "Gathering a precise value entails a significant performance penalty." It sees
  every thread, the scenario's or not.
- *(c) Both in the fast test.*
**Sources:** opened in this session:
https://learn.microsoft.com/en-us/dotnet/api/system.gc.getallocatedbytesforcurrentthread?view=net-10.0 ,
https://learn.microsoft.com/en-us/dotnet/api/system.gc.gettotalallocatedbytes?view=net-10.0 ,
https://docs.nunit.org/articles/nunit/writing-tests/attributes/parallelizable.html (`ParallelScope.Fixtures`:
"fixtures may be run in parallel with one another"; `quality/TestAssemblyInfo.cs` sets it for every test
assembly). The experiments below (Ryzen 9 9950X3D, .NET 10.0.15):
- *Does the tick use another thread?* `tmp/t7/DiagLook`, a Release host with nothing else running: 10,000
  ticks after 100, three passes a process, reading both counters around the measured ticks
  (`diaglook-release.txt`, `diaglook-settings.txt`). This thread: **0 bytes in 33 of 33 passes.** The whole
  process: 0 bytes in 30 of 33, and exactly 6,192 bytes in the other three, each in pass 1 or 2 of a process
  with tiered compilation on; 0 in 6 of 6 with `DOTNET_TieredCompilation=0`. So the tick allocates nothing on
  any thread; the 6,192 bytes belong to the runtime's own background work (inferred from the setting that
  removes them, not read in the runtime's source). `DiagLoad` starts no thread, and the three mechanisms
  each say "written by one thread"; a meter's listener is called on the recording thread (T2).
- *Can the process-wide counter be used in the fast tier?* The test, changed for this only to print (b)
  beside (a) and reverted, run 30 times with the rest of `Economicon.Cli.Tests`
  (`testhost-counters.txt`): (a) read **0 in 30 of 30**; (b) read 680,432 to 685,200 bytes for the same
  ticks. The other fixture and NUnit's own threads allocate while the ticks run.
**Chosen:** (a). In the test host (b) measures the other tests, and making this fixture run alone to quiet
it would slow the gate for a number that still would not be exact (the runtime's 6,192 bytes). What (a)
cannot see, work the tick might one day hand to another thread, is the benchmark's to catch: it runs alone
in its process, so T8 should report the process-wide count beside this thread's, and read a small constant
there (6,192 bytes) as the runtime's, not the tick's.

### What was built
- `DiagLoad` (`src/Economicon.Cli/DiagLoad.cs`, public sealed): made with a `Profiler`, a `MetricSampler` and
  a `JsonLinesLog`; `RunTick(tick)` sets the log's tick, runs 10 systems (`system0` to `system9`) of 100
  steps, and samples the metrics. A step is: one zone named after its system; one metric value
  on one of the system's 10 series (`diag:system3.series4`; even ones are `Counter<long>` given 1, odd ones
  `Gauge<long>` given the step); and every tenth step a log line under the category `diag.load`, by turns
  the package's generated method (`Step reached`) and the typed call with an integer and a string
  (`Step 30 of system3 done`). A tick is exactly 1,000 zones, 1,000 values across 100 series (10 each) and
  100 lines (50 of each kind). Names are built in the constructor; the tick builds none. No owner file
  changed, no package, nothing in Core.
- `tests/Economicon.Cli.Tests/DiagLoadTests.cs` (fast tier, 4 tests) and `LineCountingStream.cs` (a stream
  that keeps only the number of line feeds, so the test makes no large array: T2's note on the byte counter).

**Tests.**
- acceptance 2: `RunTick_AfterWarmUp_AllocatesNothing`: 100 warm-up ticks, then 400 measured: 0 bytes, and
  the work is checked so the ticks cannot have been skipped (500,000 zones closed, the last tick sampled
  with the values of a full tick, 50,000 lines). 400 ticks, not 10,000 (A1): the test takes 131 ms in a Debug
  build here (about 0.26 ms a tick), which leaves room under the 1 s limit on a slower runner.
- the tick's shape: `RunTick_OneTick_ClosesAThousandZones`,
  `RunTick_OneTick_SamplesAThousandValuesAcrossAHundredSeries` (every series' value: 10 for a counter, the
  last step that reached it for a gauge), `RunTick_OneTick_WritesAHundredLinesHalfOfThemWithValues` (three
  lines compared whole, 50 of the 100 typed).

**Red seen.** The shape tests: `CS0246: The type or namespace name 'DiagLoad' could not be found`. The
allocation test passed when written, so acceptance 3's mutation is its red: in `DiagLoad.WriteLogLine` the
typed call's last argument `_systemNames[system]` was replaced by
`"system" + system.ToString(CultureInfo.InvariantCulture)` (a string built per typed log line):

```
  Failed RunTick_AfterWarmUp_AllocatesNothing [187 ms]
  Error Message:
  Expected: 0
  But was:  800000
```

(400 ticks of 50 lines, 40 bytes a string; `tmp/t7/mutation-string-per-line.txt`.) Reverted with
`git checkout`, never committed.

**What was looked at.** No verb reaches the scenario until T11, so `tmp/t7/FilesLook` (throwaway) ran two
ticks into real files through Core's writers. `log.jsonl`: 200 lines, the first two
`{"world":1,"tick":0,"system":"system0","level":"info","category":"diag.load","message":"Step reached"}` and
`...,"message":"Step 10 of system0 done"}`, the last `"tick":1,"system":"system9",...,"Step 90 of system9
done"`. `metrics.json`: `{"ticks":[0,1],"series":[{"name":"diag:system0.series0","values":[10,10]},
{"name":"diag:system0.series1","values":[91,91]},...` with 100 series. `trace.json`: 2,000 events
(`{"name":"system0","cat":"zone","ph":"X",...}`), parsed.

**For T8: a first number, and the cold process is over the maximum.** `tmp/t7/DiagLook` (Release, the
`econ` project's runtime settings: server GC, concurrent GC, tiered PGO; lines to `Stream.Null`, rings of
4,096, timed with `Stopwatch` around each tick; µs a tick, 10,000 ticks after 100, three processes):

| | median | 99th percentile | maximum |
|---|---|---|---|
| pass 1 (a cold process) | 60.9 to 65.8 | 263 to 287 | **6,452 to 8,345** |
| passes 2 and 3 | 51.6 to 52.0 | 109 to 135 | 336 to 363 |
| budget | 200 | 400 | 2,000 |

The median and the 99th percentile fit in every pass. The maximum fits once the process is warm and is three
to four times over the budget in the first pass, where T3's estimate put it "at the limit". It is the JIT's
tiering, not the mechanisms and not the collector: pass 1's maximum is 336 to 423 µs with
`DOTNET_TieredCompilation=0` (median 59.6), 534 to 599 µs with `DOTNET_TieredPGO=0` (median 59.2), still
6,669 to 7,461 µs with `DOTNET_TC_BackgroundWorkerTimeoutMs=0` and 5,913 to 6,189 µs with workstation GC
(`diaglook-settings.txt`, two processes each). Which tick it is and what the runtime does in it was not
looked at. Nothing is parked: this host is not T8's benchmark, and what the 100 warm-up ticks may be made of
is T8's to settle with its own measurement; if the budget cannot be met as written, the number is the
owner's.

**Evidence.** `check.ps1`: `build 1.4s`, `tests (fast) 2.1s`, `guard scan 0.9s`, `GREEN in 4.4s`.
`check.ps1 -Full`: `build 1.3s`, `tests (all) 25.1s`, `guard scan 1.0s`, `GREEN in 27.4s` (T6's was 23.8 s
for the tests; nothing here is in the slow tier).

**Follow-ups noticed.**
- T8: report the process-wide allocation count beside the thread's (the decision above), and start from the
  cold-pass maximum.
- T11 decides whether the verb's workload is this tick; if it is not, the verb's own loop still has to take
  the three mechanisms the same way so T13's stand-in can take part.
- `DiagLoad`'s counts (10 systems, 100 steps, 10 series, a line every tenth step) are private constants, and
  the tests state the totals as numbers of their own, so a change to one side fails the other.
**Review.** The `reviewer` agent passed T7 (`3d09bcb..9cfd14b`) with no required finding. It ran the full gate
(`GREEN in 27.1s`), re-derived the tick's counts and the expected sample values from the code, and repeated
acceptance 3 itself in a scratch project outside the repo: 0 bytes as committed, 800,000 with the recorded
mutation. Its one optional nit is applied: `PairOf` now reads as five pairs per system
(`system * (SeriesPerSystem / 2) + series / 2`, the same value). It asks T8's reviewer to hold the cold-pass
maximum to "no number is loosened". After the nit: `check.ps1 -Full`: `build 1.3s`, `tests (all) 23.8s`,
`guard scan 1.0s`, `GREEN in 26.2s`.

## 2026-12-06: T8, the diag-load benchmark: median, 99th percentile and maximum per tick, three runs

Commits `9a9b7e8` (the benchmark), `47b2c8d` (the fix it led to) and this entry. Starting commit `f74b639`.
Throwaway code and raw output are under git-ignored `tmp/t8/` (not committed). Machine for every number
here: the owner's PC, AMD Ryzen 9 9950X3D (16 cores, 32 threads), Windows 11 Pro 10.0.26200, .NET SDK
10.0.404, runtime 10.0.15, Release builds.

### The three runs (acceptance 3)
`dotnet build benchmarks/Economicon.Benchmarks -c Release`, then the program three times, each a new process
(`tmp/t8/benchmark-after-fix.txt`):

```
diag-load, 10000 ticks after 100 warm-up ticks
median 56.8 us, 99th percentile 186.3 us, maximum 693.8 us; allocated 0 B on the tick's thread, 0 B in the whole process
budget: median 200 us, 99th percentile 400 us, maximum 2000 us, 0 B on the tick's thread: met
exit code 0
median 56.8 us, 99th percentile 191.9 us, maximum 568.3 us; allocated 0 B on the tick's thread, 0 B in the whole process
budget: median 200 us, 99th percentile 400 us, maximum 2000 us, 0 B on the tick's thread: met
exit code 0
median 56.8 us, 99th percentile 196.3 us, maximum 736.2 us; allocated 0 B on the tick's thread, 0 B in the whole process
budget: median 200 us, 99th percentile 400 us, maximum 2000 us, 0 B on the tick's thread: met
exit code 0
```

Twenty more runs (`benchmark-20-runs.txt`): exit 0 in 20 of 20; median 56.4 to 57.6 µs (28% of the budget),
99th percentile 175.5 to 212.1 µs (at most 53%), maximum 487 to 992 µs (at most 50%); 0 bytes on the tick's
thread and 0 bytes in the whole process in 20 of 20. No number was loosened: the runs are the scenario as
goal.md states it, a new process each, 100 warm-up ticks.

### Before the fix the maximum was 6 to 8 ms, and why
The benchmark as first committed (`9a9b7e8`, econ's settings as they were) failed its budget in 3 of 3 runs
(`benchmark-before-fix.txt`): median 60.0 to 64.0 µs, 99th percentile 260 to 286 µs, **maximum 6,615 to
7,983 µs**, exit code 1. T7 had seen the same and traced it to the JIT's tiering. What it is, measured with
`tmp/t8/ColdLook` (T7's loop plus the tick's index and, on request, an `EventListener` on the runtime's JIT
and tiering events; `coldlook-settings.txt` and the output quoted here):

- It is **one tick in each process** ("over 2 ms: 1" in 5 of 5 runs), measured tick 1,572 to 1,721, 0.28 to
  0.31 s after the first measured tick. Every other tick is under 0.8 ms.
- In that tick the tick's own thread compiles `DiagLoad.RunTick`. The events for that method in one run
  (µs from the first measured tick; thread 31336 is the tick's thread, 25908 the runtime's background
  compiler; the tier is bits 7 to 9 of `MethodFlags`):

  | when | thread | what |
  |---|---|---|
  | -28,499 to -28,329 | the tick's | first call: quick, unoptimized code (flags 392, tier 3) |
  | -17,986 to -16,181 | the tick's | on-stack replacement, 1.8 ms, inside the warm-up (flags 648, tier 5) |
  | 464,485 to 464,591 | background | tiered PGO's instrumented version (flags 776, tier 6) |
  | **465,979 to 472,727** | **the tick's** | **on-stack replacement again, 6.7 ms: the worst tick, 6,923 µs** |
  | 886,764 to 893,848 | background | the final optimized version (flags 520, tier 4) |

  So: `RunTick` loops 1,000 times a call. The runtime starts such a method in quick code and, when a call
  has gone round its loops often enough, compiles an optimized version and switches to it in the middle of
  the call, on the thread that is running it (on-stack replacement). The first time that happens during the
  100 warm-up ticks. Tiered PGO then replaces the method with an instrumented version, which is quick code
  again, so it happens a second time, and this time the compile uses the profile and takes 6 to 8 ms.
- The settings that remove it, five new processes each (`coldlook-settings.txt`; µs):

  | setting | median | 99th percentile | maximum | ticks over 2 ms |
  |---|---|---|---|---|
  | as it was | 60.8 to 63.4 | 257 to 282 | 6,394 to 7,487 | 1 in each |
  | `DOTNET_TC_QuickJitForLoops=0` | 56.8 to 57.5 | 192 to 205 | 487 to 1,052 | 0 |
  | `DOTNET_TC_OnStackReplacement=0` | 51.8 to 52.7 | 246 to 262 | 550 to 927 | 0 |
  | `DOTNET_TieredPGO=0` | 59.1 to 59.3 | 188 to 214 | 507 to 732 | 0 |
  | `DOTNET_TieredCompilation=0` | 59.7 to 59.8 | 129 to 153 | 373 to 439 | 0 |
  | `DOTNET_ReadyToRun=0` (two processes) | 51.5 | 294 to 303 | 5,242 to 6,090 | 1 in each |

### Decision: what removes the 6 to 8 ms tick (T8, 2026-12-06)
**Question:** The budget's maximum cannot be met while a tick's thread compiles its own loop a second time.
What is changed, and where?
**Options:**
- *(a) Quick JIT for loops off in the host's project (`<TieredCompilationQuickJitForLoops>false`).* The
  documented setting: "Enabling quick JIT for loops may improve startup performance. However, long-running
  loops can get stuck in less-optimized code for long periods." A method that loops is then compiled once,
  optimized, when first called, and never on-stack replaced. Measured: maximum 487 to 1,052 µs in a new
  process. Cost: such methods take no part in tiered PGO, so a warm process is slower, median 56.2 to 56.4 µs
  a tick against 51.4 to 51.5 (`diaglook-passes.txt`, passes 2 and 3 of two processes each), 2.4% of the
  200 µs budget; and `econ info --json` starts in a median of 108.5 ms against 98.9 (40 runs each, taken in
  turn).
- *(b) On-stack replacement off (`DOTNET_TC_OnStackReplacement=0`).* The best numbers (the warm median stays
  52 µs), but the setting is not on the documentation page, has no project property, and a method that is
  called once and loops for long would stay in unoptimized code for good.
- *(c) Tiered PGO off.* Maximum 507 to 732 µs, median 59 µs. Loses PGO for every method, not only for those
  that loop, and the first on-stack replacement stays (it only happens to fall inside the warm-up here).
- *(d) Tiered compilation off.* The lowest maximum (373 to 439 µs), median 59.7 µs, and every method is
  compiled optimized at first call: the slowest start, no PGO at all.
- *(e) `[MethodImpl(MethodImplOptions.AggressiveOptimization)]` on `RunTick`.* The same effect as (a) for one
  method, in the code and not in the host. Every system a game or a mod writes would need it, and nothing
  would say when one is missing.
- *(f) Give `RunTick`'s inner loop a method of its own,* so no call goes round a loop 1,000 times. It hides
  the effect in this scenario; a real system that walks a few thousand entities meets it again.
- *(g) More warm-up ticks, or judging only a warm process.* That changes the scenario or the number, which
  are the owner's.
**Sources:** opened in this session:
https://learn.microsoft.com/en-us/dotnet/core/runtime-config/compilation (the quote above; the names
`System.Runtime.TieredCompilation.QuickJitForLoops`, `TieredCompilationQuickJitForLoops`,
`DOTNET_TC_QuickJitForLoops`; `TieredPGO`; "Disabling this option forces the runtime to JIT-compile framework
code" for ReadyToRun) and
https://github.com/dotnet/runtime/blob/main/docs/design/features/OnStackReplacement.md ("In the current OSR
implementation the transitions are synchronous; there is one local patchpoint counter per frame shared by all
patchpoints"). Two things the pages do not say and the measurements do: the documentation page says of quick
JIT for loops "If you omit this setting, quick JIT is not used for methods that contain loops", but on .NET
10.0.15 it is on when omitted (the on-stack replacement events above, and the change when it is set to 0);
and neither page mentions that tiered PGO makes on-stack replacement happen a second time. The counter
values of on-stack replacement were not found in either page and are not relied on.
**Chosen:** (a), in `src/Economicon.Cli/Economicon.Cli.csproj` and, the same line, in the benchmark's
project. It is the documented switch for exactly this trade (a slower start for no compile in the middle of
a running loop), it keeps tiering and PGO for everything that does not loop, and it costs 2.4% of the tick
budget in a warm process where the hitch cost 300 to 400% of the maximum once. `econ` is the host this goal
has; what a game's host does is assumption A7 (questions.md). Tests:
`Econ_CompilesAMethodThatLoopsOnce_WhenItIsFirstCalled` (red before the project line: the property was not
in `econ.runtimeconfig.json`) and `RuntimeSettings_AreTheOnesEconRunsWith` (red when only `econ` had the
line: "Expected string length 379 but was 312", `drift-red.txt`). With the setting overridden
(`DOTNET_TC_QuickJitForLoops=1`) the committed benchmark is back at a maximum of 5,963 to 6,022 µs and
exit code 1, so the line is what does it.

### Decision: the benchmark's form (T8, 2026-12-06)
**Question:** What runs `diag-load` for 10,000 ticks after 100 warm-up ticks and reports the median, the
99th percentile and the maximum per tick and the bytes allocated over the measured ticks: BenchmarkDotNet in
its own project, a slow-tier timing test, or something else? (`.claude/rules/tests.md`: benchmarks are "in a
separate project, never in the test suite"; `performance.md`: "Until `econ bench` exists, use a
BenchmarkDotNet benchmark or a `[Category("Slow")]` timing test, and say which"; design section 9: the
scenario reports "median, 99th percentile and maximum tick or frame time".)
**Options:**
- *(a) BenchmarkDotNet in its own project,* one iteration a tick: `RunStrategy.Monitoring` ("by default you
  get 1 iteration = 1 operation"), 100 warm-up iterations, 10,000 measured, three launches, forced
  collections off, outliers kept (the default "`OutlierMode.RemoveUpper`" removes "all upper outliers", which
  is the maximum), `MemoryDiagnoser`. Tried (`tmp/t8/BdnLook`, 0.15.8): it builds and runs under the repo's
  settings (the benchmark class may not be sealed, BDN1002), a run takes 23 to 27 s, and it shows the same
  picture (maximum 5,309 to 5,902 µs as it was, 810 to 1,028 µs with quick JIT for loops off). Against it:
  - *The bytes are those of one tick, not of the measured ticks.* The diagnoser makes one extra run of the
    final invocation count (`gcStats = MeasureWithGc(data.InvokeCount / data.UnrollFactor)`), here 1, and
    the report keeps the last launch's only (`ExecuteResults[ExecuteResults.Count - 1].GcStats`). Its own
    engine allocates between iterations, so the 10,000 measured ticks cannot be counted from inside it.
  - *The tick it times is slower:* median 75.6 to 77.1 µs against 60.0 to 64.0 in a plain loop (68.2 to 69.0
    against 56.8 with the fix), from what the engine does between two ticks.
  - There is no 99th percentile column ("predefined `StatisticColumn.P0`..`StatisticColumn.P100`", the
    examples go to P95) and the statistics merge the launches, so our own code would compute the three
    numbers per launch from the raw measurements anyway.
- *(b) A `[Category("Slow")]` timing test.* It runs in the test host, where the other fixtures of the
  assembly run at the same time (T7 read 680 KB allocated by them during its ticks) and `DiagLoadTests` has
  already run the tick, so it is neither the new process the scenario states nor a quiet one; the other test
  projects build fixture projects meanwhile. Its numbers are in a TRX file the gate does not print. And it
  runs on every CI runner, where a time asserted against the owner's PC's budget fails by chance, so either
  it asserts no time or it has to know which machine it is on.
- *(c) A program of our own in its own project,* which is what T7's throwaway `DiagLook` was: a loop with
  `Stopwatch` around each tick and both allocation counters around the measured ticks. A new process per
  run, nothing between two ticks but two timestamp reads, the bytes of exactly the measured ticks, on the
  tick's thread and in the whole process. About 100 lines with the budget and the text. Against it: it is
  neither of the two forms the rule names, and `econ bench` (M1) will replace it.
**Sources:** opened in this session:
https://benchmarkdotnet.org/articles/guides/choosing-run-strategy.html ,
https://benchmarkdotnet.org/articles/configs/jobs.html ,
https://benchmarkdotnet.org/articles/features/statistics.html ,
https://benchmarkdotnet.org/articles/configs/toolchains.html ("generates, builds and executes a new console
app per every benchmark"), https://benchmarkdotnet.org/articles/configs/diagnosers.html ("we perform a
separate run if any diagnoser is used"), and at tag v0.15.8
https://raw.githubusercontent.com/dotnet/BenchmarkDotNet/v0.15.8/src/BenchmarkDotNet/Engines/GcStats.cs
(`GC.GetTotalAllocatedBytes(precise: true)`),
https://raw.githubusercontent.com/dotnet/BenchmarkDotNet/v0.15.8/src/BenchmarkDotNet/Engines/Engine.cs and
https://raw.githubusercontent.com/dotnet/BenchmarkDotNet/v0.15.8/src/BenchmarkDotNet/Reports/BenchmarkReport.cs
(the lines quoted above). The experiment: `bdnlook-default.txt`, `bdnlook-noloops.txt`.
**Chosen:** (c), `benchmarks/Economicon.Benchmarks`, logged as assumption A6 because the rule names (a) and
(b). It is the only one of the three that reports what acceptance 2 asks for, the bytes allocated over the
measured ticks, in the process the scenario states.
- **The 99th percentile and the maximum:** every measured tick's time is kept (`Stopwatch.GetTimestamp`
  before, `Stopwatch.GetElapsedTime` after, into an array made before the warm-up), sorted, and read by
  nearest rank: of 10,000 ticks the median is the 5,000th shortest, the 99th percentile the 9,900th, the
  maximum the last. Nothing is averaged and no outlier is dropped.
- **Where the log lines go:** `Stream.Null`. The tick pays for writing its 100 lines into the log's buffer
  and for handing every full buffer to the host's stream; the stream then drops it. What a host does with
  the bytes is not in the number: T3 measured that a file written on the tick's thread costs single ticks 2
  to 48 ms and decided that a host with a tick budget hands the buffers to a thread of its own. The rings
  hold 4,096 zones and 4,096 samples and wrap during the run, as T7's first number had them.
- **The bytes:** on the tick's thread (`GC.GetAllocatedBytesForCurrentThread`, judged: must be 0) and in the
  whole process (`GC.GetTotalAllocatedBytes(precise: true)`, printed, not judged: T7 read 6,192 bytes there
  in some passes that belong to the runtime's own threads). Both were 0 in all 23 runs with the fix.
- **On a CI runner:** the benchmark is not run. The project is in the solution, so the gate builds it on the
  three systems, and its fast tests run there (the cost's arithmetic, the budget's limits, the text, a short
  run that must allocate nothing on its thread, the runtime settings). No test anywhere asserts a time, so
  nothing can fail by chance on a shared runner. What the owner's PC proves is not weakened by that: the
  program itself compares its run with the budget and exits 1 when it is over ("a regression beyond the
  budget is a failure, not a note"), so whoever runs it there (T15, `finish-goal`, the owner) gets a
  verdict, not a number to read.

### What was built
- `benchmarks/Economicon.Benchmarks` (a program, in the solution): `DiagLoadBenchmark.Run(warmUpTicks,
  measuredTicks)` runs the scenario's ticks and returns a `DiagLoadCost` (median, 99th percentile, maximum,
  the two byte counts; `IsWithinBudget`; `Describe()`); `Program.Main` runs 10,000 after 100, prints and
  exits 0 or 1 (design section 9's codes). Run it with
  `dotnet run -c Release --project benchmarks/Economicon.Benchmarks`. The scenario's tick is T7's
  `DiagLoad`, unchanged.
- `src/Economicon.Cli/Economicon.Cli.csproj`: `<TieredCompilationQuickJitForLoops>false`, with the reason.
- `tests/Economicon.Benchmarks.Tests` (10 fast tests) and `tests/Economicon.Cli.Tests/RuntimeSettingsTests.cs`
  (1). No owner file changed, no package added (BenchmarkDotNet stays unused in `quality/Packages.props`).

**Tests.**
- acceptance 2 (what is reported): `Of_TickTimes_GivesTheMedianThe99thPercentileAndTheMaximum` (200 known
  times, slowest first: 100, 198, 200 µs), `Describe_WithinBudget_GivesTheNumbersTheBudgetAndThatItIsMet`
  (the whole text), `Describe_OverBudget_SaysItIsNotMet`,
  `Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread` (50 ticks after 100).
- the budget: `IsWithinBudget_AtAndJustOverEachLimit` (at 200, 400, 2,000 µs and 0 bytes: met; one over
  each: not met; 6,192 bytes in the process alone: met).
- the fix: the two tests named in its decision.

**Red seen.** The first tests: `CS5001: Program does not contain a static 'Main' method` (the project had no
code). The two settings tests as described above. The benchmark as a whole: exit code 1 in 3 of 3 runs
before the fix, and again with the setting overridden. With T7's mutation (a string built per typed log
line in `DiagLoad.WriteLogLine`, reverted with `git checkout`, never committed) the benchmark printed
`allocated 20000000 B on the tick's thread, 20000672 B in the whole process` and `NOT MET`, exit code 1
(10,000 ticks of 50 lines, 40 bytes a string).

**What was looked at.** The program's own output, above, in a terminal: three separate runs and twenty
more. No `econ` verb reaches the scenario until T11.

**Evidence.** `check.ps1`, three times in a row with the two new projects: `GREEN in 4.5s`, `4.1s`, `4.2s`
(`build 1.2s` to `1.4s`, `tests (fast) 1.9s` to `2.0s`, `guard scan 1.0s` to `1.1s`); T7's was 4.4 s.
`check.ps1 -Full`: `build 1.8s`, `tests (all) 27.1s`, `guard scan 1.2s`, `GREEN in 30.2s`. **The slow tier:**
this task adds no slow test; `tests (all)` was 23.8 to 25.1 s after T7 and 17.5 s at the planning baseline.

**Follow-ups noticed.**
- *For the owner (A7):* a game's own host needs the same project line, or its first second has the same
  hitch for every system whose method loops a thousand times a call. `quality/Economicon.props` could set it
  for every program built on the engine; that file is not this goal's to change.
- *For T11:* the verb's tick loop runs in `econ`, which now has the setting. If the verb writes `log.jsonl`
  on the tick's thread its ticks are not within this budget (T3); nothing in this goal times the verb.
- *For M1:* `econ bench` replaces this program; `DiagLoadCost`'s arithmetic and budget check are what would
  move. The hitch count of design section 9 is not reported here (the goal's budget is the maximum).
- A Debug build of the benchmark also prints `met` (median 120.6 to 120.7 µs, maximum 522 to 727 µs, three
  runs), at twice the Release median: the budget is for Release, as the program's summary says, but the
  output does not say which build it is. One word in its first line would; nothing in *Done when* needs it.
- Run it on a quiet machine: the reviewer's one run while the full gate was building and testing read a
  maximum of 24,313 µs and exit code 1.
- Under BenchmarkDotNet a tick reads 20% to 25% slower than in a plain loop; worth knowing when it is first
  used for a micro-benchmark here.
**Review.** The `reviewer` agent passed T8 (`f74b639..2d03703`) with no required finding. It ran the full
gate (`GREEN in 27.5s`, `tests (all) 24.6s`) and the fast gate (`GREEN in 4.2s`), ran the Release benchmark
as seven separate processes on a quiet machine (median 56.6 to 57.2 µs, 99th percentile 184 to 213 µs,
maximum 700 to 846 µs, 0 bytes, exit 0), and with `DOTNET_TC_QuickJitForLoops=1` read a maximum of 7,722 and
8,593 µs, exit 1. On "no number is loosened", which T7's reviewer asked for: the budget in `DiagLoadCost` is
the owner's four numbers, the program judges the maximum of all 10,000 measured ticks of a new process after
100 warm-up ticks, and nothing is trimmed or averaged. Its two nits are applied: the follow-up about a Debug
build said `NOT MET` at about 260 µs, which did not reproduce (corrected above from three runs), and a blank
line was missing before A6 in questions.md. Its third point, that the output should name the build
configuration, stays the follow-up it already was. After the nits, `check.ps1 -Full`: `build 1.1s`, `tests (all) 23.0s`, `guard scan 1.2s`, `GREEN in 25.3s`.

## 2026-12-06: T11, the econ verb: run the built-in workload and write runs/<id>/

Commits `b238b1f` (the verb), `efb1d8b` (options in any order) and this entry. Starting commit `1528226`.
Throwaway script and output are under git-ignored `tmp/t11/` (not committed).

### Decision: the verb's name, its arguments, the run id, where runs/ is rooted, the workload (T11, 2026-12-06)
Each is an agents' decision in goal.md.

**The name: `econ diag`.** Options: `diag`; `diagnostics`; `run diag-load`. `econ run <scenario>` is design
section 9's verb for scenarios with content, a seed and assertions, and goal.md puts it out of scope ("Any
other `econ` verb"), so the verb must not take its name or its shape. `diag` is the word the goal already
uses for the scenario (`diag-load`) and the metric pack (`diag:`), and it is short to type.

**The arguments: `econ diag [--json] [--runs <folder>]`, in any order.** `--json` is goal.md's. `--runs` is
there because something must say where the run folders go when the current directory is not the place: the
tests run the verb in-process, in parallel fixtures, and may not change the process's current directory, and
T12's process test and T14's CI steps need folders of their own. Options: (a) an argument (chosen); (b) a
parameter of the in-process entry only, which the built binary's users (T12, T14, an agent) could not reach;
(c) an environment variable, which is hidden state. Nothing else is an argument: the workload is fixed
(goal.md), so there is no tick count, world or seed to pass. Anything else exits 2 with the usage line and
the command line it got, and runs nothing. The first build took the two options only in the order of the
usage line; `econ diag --runs x --json`, tried by hand, was a usage error, so they are now read in any order
(`DiagJson_...("--runs","<folder>","--json")`, red first: exit code 2).

**Where `runs/` is rooted: the current directory, unless `--runs` names a folder.** Options: (a) the current
directory (chosen): `dotnet run --project src/Economicon.Cli -- diag` from the repo root writes the repo's
git-ignored `runs/`, as design section 9 names it, and a game repo gets its own; (b) the repo root, found by
walking up: `econ` is used from game repos and as a published binary with no repo around it; (c) beside the
binary: a published binary's folder may be read-only, and `dotnet run` would write into `bin/`.

**The run id: the UTC second the run started and six random hex digits, `20261206-061948-dd708e`.**
- *Options.* (a) the timestamp alone; (b) the timestamp and a counter when the folder is taken (`-2`); (c)
  the timestamp and random digits (chosen); (d) a sequence number (`0001`); (e) a GUID.
- *What the sources say.* TensorBoard's guide names a run's folder
  `"logs/fit/" + datetime.datetime.now().strftime("%Y%m%d-%H%M%S")`: "Place the logs in a timestamped
  subdirectory to allow easy selection of different training runs." Hydra's default is
  `./outputs/${now:%Y-%m-%d}/${now:%H-%M-%S}`. Both are to the second, and neither page says what happens
  when two runs start in one second. (The Weights & Biases and MLflow pages opened say nothing on how their
  run folders are named, so they are not cited for it.)
- *What was tried.* A run takes a few milliseconds in-process, so two runs in one second is the usual case
  here, not the rare one: `Diag_TwoRunsInTheSameSecond_AreWrittenSideBySide` with the random digits replaced
  by `000000` fails with `IOException: The file '...\20261206-210507-000000\log.jsonl' already exists`. So
  (a) is out. (b) and (d) choose a name by looking at what exists, which two processes started together do at
  the same moment; .NET has no call that makes a folder only if it is new, so they would need a lock file.
  (c) needs no look and nothing shared: two runs in the same second collide once in 16.7 million (16^6), and
  then the second fails on its first file (`FileMode.CreateNew`) rather than writing into the other's.
  (e) is unique too, but run folders then do not sort by time and nobody can say one aloud.
- *The clock.* `econ` has no tier; the id's second comes from the same `TimeProvider` the verb hands the
  profiler (`TimeProvider.System` in `Main`). The id is in the folder's name and the `--json` summary only,
  never in `log.jsonl` or `metrics.json`, so those stay equal between runs (below). UTC, so an id means the
  same on the owner's PC and a CI runner.
- **Sources** (opened in this session): https://www.tensorflow.org/tensorboard/get_started ,
  https://hydra.cc/docs/configure_hydra/workdir/ . The experiment: mutation M4 below.

**The built-in workload: ten ticks (0 to 9) of the `diag-load` scenario, world 1.** Options: (a) T7's
`DiagLoad` tick (chosen): one idea of a tick for the allocation test, the benchmark and the verb, no new
code, and what the owner reads in the files is what the budget was measured on; (b) a smaller workload
written for the verb, easier to read, but a second scenario to keep and nothing the benchmark proves about
it. Ten ticks because the files are for reading: `log.jsonl` is 1,000 lines (108,500 bytes), `metrics.json`
100 series of ten values (7,342 bytes), `trace.json` 10,000 events (about 860 KB), and the run takes a few
milliseconds, so the tests stay in the fast tier. The profiler's ring is sized to hold every zone of the run
(`Ticks * DiagLoad.ZonesPerTick`) and the sampler's to hold every tick, so nothing is overwritten. The log
is written to the file on the tick's thread through `FileStream`'s own buffer and flushed after the last
tick: T8's note stands, the verb's ticks are not what the budget times.

**The `--json` summary:** `{"runId":"...","log":"...","metrics":"...","trace":"..."}`, one line, written by
the source-generated `EconJsonContext`; the paths are absolute, so they mean the same whatever directory the
reader is in. Without `--json`: two lines for a person, the run id with its folder and the three file names.

### What was built
- `DiagRun` (`src/Economicon.Cli/DiagRun.cs`, internal record, 64 lines): `DiagRun.Write(runsFolder, time)`
  makes the run folder, runs the ten ticks with the three mechanisms through Core's public API (the profiler
  on the host's `TimeProvider`), writes the three files and returns the id and paths; the record is also the
  `--json` shape.
- `Program`: `Run(args, output, error, TimeProvider time)` beside the existing three-argument `Run`, which
  passes `TimeProvider.System`; the `diag` case and its option loop; the unknown-verb message now reads
  `Commands: diag, info`.
- `DiagLoad.ZonesPerTick` (internal const), so the verb can size the profiler without repeating the scenario's
  counts. `EconJsonContext` lists `DiagRun`.
- Tests: `tests/Economicon.Cli.Tests/DiagCommandTests.cs` (11 cases, fast tier), `FakeClock.cs` (a
  `TimeProvider` whose date stands still and whose timestamp moves a microsecond a reading, so the run id and
  the trace's times are known), `RunsFolder.cs` (a new folder under the machine's temporary folder; on
  dispose it lists everything in it, throws if anything is not a run folder or one of the three files, and
  only then deletes that absolute path).
- No owner file changed, no package, nothing in `Economicon.Core`.

**Tests** (acceptance 2 and 3).
- `Diag_WritesEveryLogLineAsOneJsonObjectWithWorldTickSystemLevelAndMessage` (1,000 lines, each parsed:
  world 1, ticks 0 to 9, systems `system0` to `system9`, level `info`, first and last message);
- `Diag_WritesTheWorkloadsSeriesWithASampleForEveryTick` (ticks 0 to 9, 100 series, first and last by name
  with their ten values);
- `Diag_WritesEveryZoneOfTheWorkloadAsAChromeTraceEvent` (10,000 `"ph":"X"` events, first and last name,
  the second zone's `ts` 2 and `dur` 1 from the fake clock);
- `DiagJson_ExitsZero_AndPrintsOneJsonObjectWithTheRunIdAndThePathsOfTheThreeFiles` (two orders of the
  options; exactly one line; the four fields in order; the id matches `^20261206-210507-[0-9a-f]{6}$`; the
  paths are the three files in the one run folder);
- `Diag_WithoutJson_ExitsZero_AndWritesTextForAPersonNamingTheRunFolder`;
- `Diag_TwoRunsInTheSameSecond_AreWrittenSideBySide`;
- `Diag_WithAnArgumentItDoesNotKnow_ExitsTwo_NamesIt_AndRunsNothing` (`--jsno`; `--json extra`; `--runs`
  with no folder);
- `UnknownVerb_ListsTheCommands` (the whole message).
- The existing `info` tests are unchanged. `EconProcessTests.UnknownVerb_...` expects
  `Commands: diag, info` where it expected `Commands: info`, as the plan's note said it would (said in the
  commit message of `b238b1f`); `InfoCommandTests` needed no change (it looks for the verb's name only).

**Red seen.** The first run: `CS1501: No overload for method 'Run' takes 4 arguments`. The verb was then
written in one step and all ten cases passed, so each was turned red by a mutation of the committed code
(`tmp/t11/mutate.ps1`; each reverted with `git checkout`, none committed):

| mutation | test that failed | message |
|---|---|---|
| M1: no `diag` usage case | `Diag_WithAnArgumentItDoesNotKnow...` (3 cases) | `Expected: String containing "--jsno" But was: "Unknown command 'diag'...` |
| M2: no `log.Flush()` | `Diag_WritesEveryLogLine...` | `Expected: property Length equal to 1000 But was: 604` |
| M3: the profiler holds one tick | `Diag_WritesEveryZone...` | `Expected: property Length equal to 10000 But was: 1000` |
| M4: the id without random digits | `Diag_TwoRunsInTheSameSecond...` | `IOException: The file '...-000000\log.jsonl' already exists` |
| M5: the metric ring one tick short | `Diag_WritesTheWorkloadsSeries...` | `Expected: 0 But was: 1` (the first tick held) |
| M6: `--json` prints the text | `DiagJson_...` | `JsonReaderException: 'R' is an invalid start of a value` |
| M7: `Commands: info` | `UnknownVerb_ListsTheCommands` | `Expected: "...Commands: diag, info\r\n" But was: "...Commands: info\r\n"` |
| M8: `hh` for `HH` in the id | `DiagJson_...` | `Expected: String matching "^20261206-210507-[0-9a-f]{6}$" But was: "20261206-090507-0b80da"` |
| M9: the text without the folder | `Diag_WithoutJson...` | `Expected: String containing "C:\...\20261206-210507-c4eea6" ... But was: "Run 20261206-210507-c4eea6 written` |

The eleventh case (options in the other order) was written before its code and failed with exit code 2.

**What was looked at.** The verb as the owner will run it, from the worktree's root:
`dotnet run --project src/Economicon.Cli -- diag --json`, twice, then without `--json`, then with
`--runs tmp/t11/runs`, then with `--json --bogus`.
- Exit 0 and one line: `{"runId":"20261206-061948-dd708e","log":"C:\\...\\runs\\20261206-061948-dd708e\\log.jsonl","metrics":"...\\metrics.json","trace":"...\\trace.json"}`.
- The folder: `log.jsonl` 108,500 bytes, `metrics.json` 7,342, `trace.json` 860,162. The log's first lines
  `{"world":1,"tick":0,"system":"system0","level":"info","category":"diag.load","message":"Step reached"}`
  and `...,"message":"Step 10 of system0 done"}`, its last `"tick":9,"system":"system9",...,"Step 90 of
  system9 done"`. The metrics: `{"ticks":[0,1,2,3,4,5,6,7,8,9],"series":[{"name":"diag:system0.series0",
  "values":[10,10,10,10,10,10,10,10,10,10]},...`. The trace: `{"traceEvents":[{"name":"system0","cat":"zone",
  "ph":"X","pid":1,"tid":1,"ts":472942807545.6,"dur":6391.7},{"name":"system0",...,"dur":20.2},...` (the
  first zone holds the JIT's work on the step, 6.4 ms; the next is 20 µs).
- The two runs (ids `...061948-dd708e` and `...061949-b24a31`): `log.jsonl` and `metrics.json` have equal
  SHA-256 each, `trace.json` differs, and neither `log.jsonl` nor `metrics.json` holds a `\r` (on Windows).
  That is T12's to prove with tests.
- Without `--json`: `Run 20261206-061951-02b5fc written to C:\...\runs\20261206-061951-02b5fc` and
  `Files: log.jsonl, metrics.json, trace.json`. With `--json --bogus`: exit 2,
  `Usage: econ diag [--json] [--runs <folder>]. Got: econ diag --json --bogus`.
- `trace.json` was not opened in ui.perfetto.dev (no browser in this session); it parses, and T9 read the
  format's documentation.
The three run folders this left in the worktree's `runs/` were listed and removed.

**Evidence.** `check.ps1`: `build 1.5s`, `tests (fast) 2.1s`, `guard scan 1.3s`, `GREEN in 5.0s`.
`check.ps1 -Full`: `build 1.8s`, `tests (all) 26.1s`, `guard scan 1.4s`, `GREEN in 29.3s` (T8's was 23.0 to
27.1 s for the tests; the eleven new cases are fast-tier, 0.24 s together).

**Follow-ups noticed.**
- *For T12:* no test here runs the verb without `--runs` (the current directory is the process's, and the
  fixtures run in parallel), and none hands it a relative folder, so the default `runs` and the printed
  paths being absolute are proven only by the hand run above. The process test starts `econ` in a folder of
  its own and can assert both.
- *For T13:* `DiagRun.Write` makes the three mechanisms itself and hands them to `DiagLoad`; a stand-in that
  takes part needs them handed to it the same way, which is that task's decision.
- *For T14:* two runs side by side need no `jq`: give each build its own `--runs` folder and compare
  `<folder>/*/log.jsonl`.
- The run id's collision case (the same second and the same six digits) fails with an unhandled
  `IOException`, exit code neither 0 nor 2. Design section 9's code 3 (engine error) has no handler in `econ`
  yet; no test reaches it (it would need the random digits handed in).
- An `econ` that dies mid-run leaves a run folder with a partial `log.jsonl` and no other file.
- `trace.json`'s first zone of a run carries the JIT's compile of the step (6.4 ms here). True, and
  misleading at a glance; a warm-up tick before the recorded ones would hide it and is the owner's call on
  what the workload shows.
- A `--runs` folder the OS refuses (the reviewer tried `bad|name`) fails the same way as the id's collision:
  an unhandled `IOException`, exit code neither 0 nor 2. It belongs with whichever task gives `econ` design
  section 9's code 3.

**Review.** The `reviewer` agent passed T11 (`1528226..603b324`) with no required finding. It ran the full
gate (`GREEN in 28.9s`, `tests (all) 25.7s`) and the verb itself under `tmp/review-t11/` (both option orders,
`--bogus`, three runs: the sizes and contents above, `log.jsonl` and `metrics.json` equal by SHA-256,
`trace.json` different), and read the run id, the option loop, the `TimeProvider` overload and
`RunsFolder.Dispose` against the rules with no finding. Its nits are applied: the usage test now also asserts
the usage line, because for the `--runs` case "names it" was true of the valid prefix alone;
`DiagLoad.ZonesPerTick` is `internal` (its one user is `DiagRun`); `DiagRun.cs` is 64 lines, not 66. Its
follow-up is the line above. After the nits, `check.ps1 -Full`: `build 1.7s`, `tests (all) 24.5s`, `guard scan 1.4s`, `GREEN in 27.6s`.

## 2026-12-06: T12, two runs give byte-identical log.jsonl and metrics.json; the built binary as a process

Commits `eca6e32` (the tests), `d551bd9` (the reviewer's nits) and this entry. Starting commit `66d13f1`.
Tests only: no production code, no owner file, no package. The mutation script and its output are under
git-ignored `tmp/t12/` (not committed).

### What was built
- `DiagCommandTests.Diag_RunTwiceWithTheSameArguments_WritesTheSameBytes` (`log.jsonl`, `metrics.json`;
  fast tier): two runs into one runs folder with the same arguments (`diag --runs <folder>`), the two files
  read as bytes and compared. `trace.json` is not read.
- `DiagCommandTests.Diag_WritesNoCarriageReturn` (`log.jsonl`, `metrics.json`; fast tier, so it runs on the
  three CI OSes): the index of the first `\r` in the file is -1.
- `EconProcessTests.DiagJson_ExitsZero_WithTheOneJsonObjectOnStandardOutput_AndTheThreeFilesAtThePathsItPrints`
  (slow tier): the built `econ` started with `diag --json` through `Command.RunAsync` with the fixture's 30 s
  timeout, in a `ScratchFolder` of its own as the current directory and with no `--runs`. Exit code 0 and
  nothing on standard error; standard output is one line and a line end; the line's fields are `runId`,
  `log`, `metrics`, `trace`, with each path equal to the scratch folder, then `runs`, the run id and the
  file's name; the three paths exist. This closes T11's follow-up: the default `runs/` in the current
  directory and the absolute paths were proven only by hand until now.
- `ScratchFolder.Root` (was a private field), so a test can start a program in the folder;
  `EconProcessTests.RunEconInAsync(workingDirectory, ...)`, which the existing `RunEconAsync` now calls.

### Decision: which clocks the two runs read (T12, 2026-12-06)
**Options:** (a) both runs on the tests' `FakeClock` at the same date: the date stands still and the
timestamp counts from zero in both, so a date or a timestamp written into a file is the same in both runs and
the test cannot see it. (b) both on the real clock: a timestamp differs, but two runs take a few
milliseconds, so a date to the second is the same in both. (c) the first on a `FakeClock` a year before the
tests' date, the second on the real clock (`Program.Run` without a clock, as `Main` calls it): the year, the
second and every timestamp differ.
**Sources:** the experiment. With `World + time.GetTimestamp()` as the log's world (M1) and with
`World + time.GetUtcNow().Year` (N1), (c) fails; under (a) both mutations give equal files by construction
(`FakeClock.GetUtcNow` returns its constructor's value, `GetTimestamp` starts at 0 in each run).
**Chosen:** (c). The arguments are the same; the clock is not an argument, and the point of the outcome is
that nothing read from it reaches the two files. The reviewer's nit moved the fake clock a year back: the
tests' date is 2026-12-06, which is today, so on this one day a leaked date alone would have passed.

### Red seen
The behaviour existed (T11 saw it by hand), so every new test passed when written. Each was turned red by a
mutation of the committed code, reverted with `git checkout`, none committed:

| mutation | test that failed | message |
|---|---|---|
| M1: the log's world is `World + time.GetTimestamp()` | `Diag_RunTwice...("log.jsonl")` | `Expected is <System.Byte[120500]>, actual is <System.Byte[108500]> Values differ at index [9]` |
| N1: the log's world is `World + time.GetUtcNow().Year` (after the nit) | `Diag_RunTwice...("log.jsonl")` | `Values differ at index [12] Expected: 54 But was: 55` |
| M2: a counter `clock:read` holds a clock reading | `Diag_RunTwice...("metrics.json")` | `Expected is <System.Byte[7407]>, actual is <System.Byte[7395]> Values differ at index [72]` |
| M3: log lines end in CR LF | `Diag_WritesNoCarriageReturn("log.jsonl")` | `Expected: no item equal to 13` |
| M4: `metrics.json` written indented (its line end is the OS's) | `Diag_WritesNoCarriageReturn("metrics.json")` | `the index of the first carriage return Expected: -1 But was: 1` |
| M5: the default folder is `run` | the process test | `DirectoryNotFoundException` naming the scratch folder's `runs` |
| M6: the run folder's path as given, not absolute | the process test | `Expected: ("log", "C:\...\runs\20261206-063343-9d11ab\log.jsonl") But was: ("log", "runs\20261206-063343-9d11ab\log.jsonl")` and `Expected: all items file or directory exists` |
| M7: `Main` prints a line of its own first | the process test | `JsonReaderException: 'e' is an invalid start of a value` |
| M8: the summary goes to standard error | the process test | `Expected: (0, <string.Empty>) But was: (0, "{"runId":"20261206-063349-df002b",...` |
| M9: `trace.json` is not written | the process test | `Expected: all items file or directory exists` |

M3 and M4 leave the two-run test green, as they should: the `\r` is in both runs. The reviewer ran four
mutations of its own (CR LF in the log, indented metrics, the tick offset by the clock, relative paths) with
the same results, and saw that the in-process `--json` test stays green under relative paths: only the
process test proves the default folder and the absolute paths.

### What was looked at
From `tmp/t12/look/`, `dotnet run --project ../../../src/Economicon.Cli -- diag --json`, twice: exit 0 each,
one line each, run ids `20261206-063547-239348` and `20261206-063549-8e8044` in the `runs` folder there.
`log.jsonl` 108,500 bytes with SHA-256 `ff52d5c12bd44f8a...` in both; `metrics.json` 7,342 bytes with
`2e3011e152ba89f8...` in both; `trace.json` 860,076 and 861,917 bytes with different hashes; `grep -c` of
`\r` in `log.jsonl` and `metrics.json`: 0. The two run folders are left there (git-ignored).

### Evidence
- `check.ps1`: `build 1.6s`, `tests (fast) 2.3s`, `guard scan 1.5s`, `GREEN in 5.4s`.
- `check.ps1 -Full` after the nits: `build 1.4s`, `tests (all) 26.5s`, `guard scan 1.4s`, `GREEN in 29.3s`
  (T11's was 24.5 to 26.1 s for the tests; the process test takes about 0.15 s).
- CI on `eca6e32`: https://github.com/tgg12321/economicon/actions/runs/47618689918 , success (the three OS
  jobs and `native-aot`), so the no-`\r` test and the process test's path comparison ran on Linux and macOS.
  The run on `d551bd9` is red on `check (macos-latest)` for the reason under *Found on the way*; its other
  three jobs are green.

### Review
The `reviewer` agent passed T12 (`66d13f1..eca6e32`) with no required finding; it ran the full gate
(`GREEN in 29.7s`) and the mutations above. Its two nits are applied in `d551bd9`: the first run's clock a
year earlier (the decision above), and the no-`\r` test reports the index of the first one, where it printed
the whole file as a list of numbers (about 490 KB in the reviewer's run). Its third point is a follow-up,
not applied: the first line under *Follow-ups noticed*.

### Found on the way: allocation tests failed three times on CI (new task T16)
Looking at the branch's runs for the evidence above: three of the thirteen runs since T7's test was added
(`14e6c5f`) are red, each through an allocation test as run by a nested gate inside `PublicApiGateTests` (a
Debug build of a repo copy, beside the other slow fixtures), never in the job's own run of the suite. Two
are T7's `DiagLoadTests.RunTick_AfterWarmUp_AllocatesNothing` on `check (ubuntu-latest)`, one is T4's
`ProfilerTests.OpenZone_AfterWarmUp_AllocatesNothingPerZone` on `check (macos-latest)`:
- run 47617482941 (`efb1d8b`): `Assert.That(allocated, Is.Zero) Expected: 0 But was: 12360`;
- run 47617587865 (`603b324`): `took 1.0s` and `took 1.2s; fast tests must take <= 1s` (it takes 0.1 s on
  the owner's PC);
- run 47619310889 (`d551bd9`, this task's second commit, which changes one test file in another project):
  `Assert.That(allocated, Is.Zero) Expected: 0 But was: 5016`.
The runs before and after are green with the same code, so both come and go. The bytes put a number other
than zero against outcome 3, and either one makes outcome 8's "CI on the goal branch is green" a matter of
luck, so it is a task (T16, appended to plan.json), not a follow-up. Nothing was changed for it here. The
goal was planned with 15 tasks; this is the first added.

### Follow-ups noticed
- The process test compares the printed paths with a string built from `Worktree.Root`; the child's paths
  come from its current directory, which on Unix is the resolved one. A checkout under a symlink (or a
  `/private` prefix on macOS) would fail it for no fault of `econ`. Green on the three CI OSes; no checkout
  the repo uses is under a symlink.
- T11's other follow-ups stand (an `IOException` has no exit code of its own; a run that dies leaves a
  partial folder; the first zone of a run carries the JIT's work).

## 2026-12-06: T13, a mod stand-in that sees only Economicon.Core's public API takes part in the verb's run

Commits `639b953` (the stand-in, the seam, the tests), `e81c238` (the reviewer's nit) and this entry. Starting
commit `3a20516`. No owner file, no package, nothing new in `Economicon.Core` and no line in a
`PublicAPI.*.txt`. The experiments, the mutation script and its output are under git-ignored `tmp/t13/` (not
committed).

### Decision: how the stand-in assembly is built, and how it takes part in the verb's run (T13, 2026-12-06)
**How it is built.**
- *Options.* (a) A class library under `tests/`, as the plan's example has it. (b) A class library in a
  folder of its own outside `tests/` (`testmods/TestMod/`), in `Economicon.slnx`, referenced by the test
  project that runs the verb. (c) Source compiled on the fly by a slow-tier test (`FixtureProject`, as the
  build-guard tests do).
- *What was tried.* (a): `tmp/t13/UnderTests`, a library with one class that opens a zone, built with what
  `tests/Directory.Build.props` gives every project there (`quality/Economicon.Tests.props`). Its assembly
  references `System.Runtime, nunit.framework, Economicon.Core` (the linked `TestAssemblyInfo.cs` puts an
  NUnit attribute on it), its output folder holds the test platform's 30-odd files, and `dotnet test` treats
  it as a test file: "No test is available in ...UnderTests.dll". Undoing that in the project (five
  `Remove` items and `IsTestProject`) would have to follow every later change of the tests' props, and
  `tests/Directory.Build.props` is the owner's. (b): `testmods/TestMod` builds with the root
  `Directory.Build.props` alone, so with exactly the settings `src/` projects and game repos get
  (analyzers, trim and AOT checks as errors); its references are `System.Runtime, Economicon.Core,
  System.Diagnostics.DiagnosticSource, Microsoft.Extensions.Logging.Abstractions`. (c) was not built: the
  tests of the run would move to the slow tier (a compile each), and the stand-in would be a string in a
  test instead of code the analyzers and the owner read.
- **Chosen:** (b). `EconomiconSimTier` is `L` in its project: a mod that registers systems will be a
  simulation assembly (design section 7.1, "Mod code obeys the determinism policy"), and it built first time,
  so the three mechanisms are reachable under the determinism bans. `RepoCopy` copies what git tracks, so the
  nested gates see the new folder; the solution file gained three lines and lost none.

**How it takes part.**
- *Options.* (a) The code that runs `econ` in-process hands it in: `Program.Run(args, output, error, time,
  params ReadOnlySpan<DiagWorkload> mods)`. (b) The verb loads an assembly by path (`econ diag --mod
  <dll>`). (c) `econ` references the stand-in and always runs it.
- *What was tried.* (b): `tmp/t13/LoadByPath`, a program under the repo's settings that does
  `Assembly.LoadFrom(path)`, `GetType(name)` and `Activator.CreateInstance`: three build errors, `IL2026`
  twice ("Types and members the loaded assembly depends on might be removed") and `IL2072`. Every assembly
  is built AOT-compatible (`quality/Economicon.props`), the published `econ` loads no code at run time, and
  design section 7.1 with principle 8 make the mod loader "the one place that loads code at run time": that
  is M6, and it would also be an option added for modders, which goal.md rules out. (c) puts test code in
  the product and its lines in every run's `log.jsonl`, which the two-run and JIT-against-NativeAOT
  comparisons read.
- **Chosen:** (a). `DiagWorkload` (`src/Economicon.Cli`, a delegate: the run's profiler, metrics and log in,
  what to do each tick out) is how every workload of a run starts, the built-in one included
  (`DiagRun.StartDiagLoad`), so the stand-in gets the three exactly as `DiagLoad` does and nothing exists
  for mods alone. The four-argument `Program.Run` gained the `params` parameter instead of a third
  overload; `Main` and every existing caller compile unchanged.
- **Accepted limit** (the reviewer's point 4): a mod takes part only through the in-process entry, so
  `econ diag` from a shell, the NativeAOT binary and CI's comparison never carry one. The stand-in's series,
  lines and zones are seen by the tests and by a host program (below), not from the CLI, until M6.

**Sources:** the two experiments above (`tmp/t13/UnderTests`, `tmp/t13/LoadByPath`; commands `dotnet build`
and `dotnet test --no-build`, output quoted); `docs/design/2026-12-04-engine-design.md` lines 83 to 84 and
312 to 319; `quality/Economicon.Tests.props`. No web source was opened.

**Two smaller choices in `DiagRun`.**
- *Mods run before the built-in load in a tick.* `DiagLoad.RunTick` ends by closing the tick's metric
  samples (it is the whole tick for the allocation test and the benchmark). Options: move the sampling out
  of `DiagLoad` into the run, which changes what T7's test and T8's benchmark call; or run the built-in
  load last (chosen, with the reason in a comment). With the order reversed the stand-in's series reads
  0 to 9 where it recorded 1 to 10 (mutation M3).
- *The profiler holds twice the built-in load's zones* (20,000 records, 24 bytes each). A `Profiler`'s
  capacity is fixed when it is made, before any workload has opened a zone, and a workload does not say how
  many it opens, so the run cannot size the ring from `mods.Length`. Options: leave it at the built-in
  load's 10,000, where every zone of a mod pushes one of the run's first zones out (seen: the stand-in's
  first zone was gone, 10,000 events where 10,010 were expected); or give it room (chosen). Twice is a
  chosen number: a mod that opens more than the built-in load does still loses the run's first zones, which
  is the ring's documented behaviour (T1's record) and is not reported anywhere yet (follow-up).

### What was built
- `testmods/TestMod/` (`TestMod.csproj`, `Workshop.cs`, 48 lines): `Workshop(profiler, metrics, log)` makes
  the counter `testmod:widgets` on a meter `testmod` and a logger of category `testmod.workshop`;
  `RunTick(tick)` sets the log's tick and system (`workshop`), opens the zone `testmod.build`, adds
  `tick + 1` widgets and logs "Widgets built" through a `[LoggerMessage]` method on `ILogger` (goal.md: "the
  standard logging API"). It references `Economicon.Core` and nothing else of the engine.
- `src/Economicon.Cli/DiagWorkload.cs` (the delegate); `Program.Run(..., params ReadOnlySpan<DiagWorkload>
  mods)`; `DiagRun.Write(runsFolder, time, mods)` starts the mods and then the built-in load and runs each
  one's tick in that order; `ZoneCapacity`.
- `tests/Economicon.Cli.Tests/TestModTests.cs` (6 tests, fast tier) and the test project's reference to
  `TestMod`.

**Tests** (acceptance 2 and 3).
- `TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly`: the reference table of the `TestMod.dll` the
  tests run against, read with `PEReader` (`Assembly.GetReferencedAssemblies` is an `IL2026` error here), is
  exactly Core, the logging and metrics libraries and `System.Runtime`.
- `TestMod_DeclaresAReferenceToEconomiconCoreAlone` (the reviewer's nit): the test project's `.deps.json`
  lists `Economicon.Core` as `TestMod`'s only dependency. The reference table holds only what the code
  uses, so an unused project reference to `econ` passed the first test.
- `EconomiconCore_ShowsTestModNoInternals`: no `InternalsVisibleTo` on `Economicon.Core` starts with
  `TestMod` (Core has none at all).
- `Diag_WithTestModTakingPart_WritesItsSeriesWithTheValuesItRecorded`: `testmod:widgets` is 1 to 10.
- `Diag_WithTestModTakingPart_WritesItsLogLinesUnderItsCategoryWithWorldTickAndSystem`: the ten lines are
  exactly `{"world":1,"tick":<0 to 9>,"system":"workshop","level":"info","category":"testmod.workshop","message":"Widgets built"}`.
- `Diag_WithTestModTakingPart_WritesItsZonesBesideEveryZoneOfTheBuiltInWorkload`: ten `testmod.build`
  events, 10,010 events in all, the first one the stand-in's with `ts` 0 and `dur` 1 from the fake clock.
- The existing `DiagCommandTests` and `EconProcessTests` are unchanged and pass: a run without mods writes
  what it wrote.

**Red seen.** First `CS1501: No overload for method 'Run' takes 5 arguments`. With the seam in and the
profiler still at 10,000 records, four tests passed and the zone test failed: `Expected: 10 But was: 9`,
`Expected: property Length equal to 10010 But was: 10000`, `Expected: "testmod.build" But was: "system0"`.
The two tests about references passed when written, so each was turned red by a mutation of the committed
code (`tmp/t13/mutate.sh`, each reverted with `git checkout`, none committed):

| mutation | test that failed | message |
|---|---|---|
| M1: `[assembly: InternalsVisibleTo("TestMod")]` in Core | `EconomiconCore_ShowsTestModNoInternals` | `Expected: no item String starting with "TestMod" But was: < "TestMod" >` |
| M2: `TestMod` references `econ` and names `Economicon.Cli.Program` | `TestMod_ReferencesEconomiconCore...` | `Extra (1): < "econ" >` |
| M2b: `TestMod` references `econ` and does not use it | `TestMod_DeclaresAReference...` | `Expected: "Economicon.Core" But was: "Economicon.Core, econ"` |
| M3: the built-in load first (`[StartDiagLoad, .. mods]`) | the series test and the zone test | values `Expected: 1 But was: 0`; `Expected: "testmod.build" But was: "system0"` |
| M4: the profiler holds the built-in load's zones only | the zone test | `Expected: property Length equal to 10010 But was: 10000` |
| M5: no mod is started (`mods[..0]`) | the three run tests | `InvalidOperationException: Sequence contains no matching element`; `Expected: 10 But was: 0` |
| M6: `Program` passes no mods on, or `DiagRun` ignores them | the build | `IDE0060: Remove unused parameter 'mods'` |

M2 also showed that a tier L project may reference `econ`, which has no tier, without the build objecting
(follow-up). The reviewer ran four mutations of its own (the order, the capacity, the system's name, an
`InternalsVisibleTo` item in Core's project) with the same results.

### What was looked at
- The verb as the owner runs it, from `tmp/t13/look/`: `dotnet run --project ../../../src/Economicon.Cli --
  diag --json`, twice. Exit 0 each, one line each (run ids `20261206-065527-70cc9f` and `...065529-051071`).
  `log.jsonl` 108,500 bytes, SHA-256 `ff52d5c12bd44f8a...` in both; `metrics.json` 7,342 bytes,
  `2e3011e152ba89f8...` in both: the same bytes and hashes T12 recorded before this task, so a run without
  mods is unchanged.
- A run with the stand-in, through a throwaway host (`tmp/t13/WithMod`: its `Main` calls `Program.Run` with
  the real clock and `new Workshop(profiler, metrics, log).RunTick`): `diag --json --runs tmp/t13/look-mod`,
  exit 0. `log.jsonl` 109,620 bytes (1,010 lines), its first line the stand-in's
  `{"world":1,"tick":0,"system":"workshop","level":"info","category":"testmod.workshop","message":"Widgets built"}`
  and the next the built-in load's `..."system":"system0",...,"category":"diag.load","message":"Step reached"}`;
  ten `testmod` lines, the last with `"tick":9`. `metrics.json` 7,401 bytes: 101 series, ticks 0 to 9,
  `{"name":"testmod:widgets","values":[1,2,3,4,5,6,7,8,9,10]}` last (after `diag:system9.series9`, by
  name). `trace.json` 862,284 bytes: 10,010 events, ten named `testmod.build`, the first event
  `{"name":"testmod.build","cat":"zone","ph":"X","pid":1,"tid":1,"ts":475085887150.1,"dur":4919.5}` (the
  JIT's work on the first tick), the second `testmod.build` zone `"dur":2.1`. No `\r` in the log or the
  metrics.

### Evidence
- `check.ps1`: `build 1.4s`, `tests (fast) 1.8s`, `guard scan 1.1s`, `GREEN in 4.4s`.
- `check.ps1 -Full` on `e81c238`: `build 1.0s`, `tests (all) 21.0s`, `guard scan 1.2s`, `GREEN in 23.3s`
  (T12's was 26.5 s for the tests; the six new tests are fast-tier, about 0.1 s together).
- CI on `639b953`: https://github.com/tgg12321/economicon/actions/runs/47620221386 , success (the three OS
  jobs and `native-aot`).

### Review
The `reviewer` agent passed T13 (`3a20516..639b953`) with no required finding; it ran both gates
(`GREEN in 22.8s`, `GREEN in 4.5s`), the verb, and the mutations above. Its nits: (1) an unused project
reference to `econ` passed the reference test: applied in `e81c238` as a second test (M2b, red first);
(2) the exact reference list will need a line when the stand-in uses another runtime library: a comment says
so; (3) why the ring is doubled and not sized from the run: in the decision above; (4) the stand-in cannot
be reproduced from the CLI: the accepted limit in the decision above.

### Found on the way: two more sightings of the 12,360 bytes (evidence for T16, nothing changed here)
- **On the owner's PC**, once: the first `dotnet test tests/Economicon.Cli.Tests` after a build (Debug, all
  31 tests of the project, fixtures in parallel) failed `DiagLoadTests.RunTick_AfterWarmUp_AllocatesNothing`
  with `Expected: 0 But was: 12360`, the number of CI run 47617482941. It did not come back: 0 failures in
  15 runs of the whole project with `--no-build`, 0 in 15 without `TestModTests`, and the gates since are
  green. So it is not CI-only, and the one local failure was on a run that had just built.
- **On CI, a fourth red run and a third test**: run 47619572470 (`3a20516`, T12's docs commit) is red on
  `check (windows-latest)`, inside the nested gate of `PublicApiGateTests` again:
  `JsonLinesLogTests.Log_GeneratedMethodWithoutParametersAfterWarmUp_AllocatesNothingPerCall ... Expected: 0
  But was: 12360` (T6's test, in `Economicon.Core.Tests`).
- The same 12,360 bytes from three different tests (a `diag-load` tick, a log call), two test assemblies
  and two OSes says the bytes do not come from any one mechanism: something else allocates a fixed amount
  on the measuring thread, or the thread's counter moves by it. T16's reproduction can start from "the first
  test run after a build".

### Follow-ups noticed
- A mod that opens more zones in the run than the built-in load loses the run's first zones from
  `trace.json` with no word of it; `Profiler.ZonesClosed` against `RecordCount` already says how many, so the
  verb could report it when it reports anything beyond the three paths.
- A tier L project can reference an assembly with no tier (`econ`) and the build says nothing (seen in M2).
  Whether `SimTierReferenceTests`' rule is meant to cover that direction is for the task that owns it.
- When packs exist (M3), where a test pack's C# project lives is open again: anything under `tests/` gets
  the test settings, which is why this one is under `testmods/`.
- T11's and T12's follow-ups stand.

## 2026-12-06: T14, CI: the NativeAOT job compares econ diag's log.jsonl and metrics.json with the JIT build's

Commits `c486d2f` (the workflow steps) and this entry. Starting commit `66caad1`. One owner file changed, as
goal.md grants: `.github/workflows/ci.yml`, twelve added lines and none changed or removed
(`git diff --numstat 66caad1..c486d2f`: `12 0`). No code, no test, no package. The rehearsal's scripts and
output are under git-ignored `tmp/t14/` (not committed).

### What was built
Three steps at the end of the `native-aot` job, after the existing `info --json` comparison:
- `Run diag on both`: `dotnet src/Economicon.Cli/bin/Release/net10.0/econ.dll diag --runs "$RUNNER_TEMP/diag-jit"`,
  `"$RUNNER_TEMP/econ-aot/econ" diag --runs "$RUNNER_TEMP/diag-aot"`, then `ls -l` of the two run folders so
  the sizes are in the job's log;
- `The two log.jsonl files are byte-identical`: `cmp "$RUNNER_TEMP"/diag-jit/*/log.jsonl "$RUNNER_TEMP"/diag-aot/*/log.jsonl`;
- `The two metrics.json files are byte-identical`: the same for `metrics.json`.
`trace.json` is not compared. No pipe, `||` or command substitution: a step without `shell:` runs as
`bash -e {0}` on Linux (the job's log says so), so the verb's own exit code fails the first step.

### Decision: how the two runs' files are found and compared (T14, 2026-12-06)
**Options, finding the files.** (a) Each build gets a `--runs` folder of its own and the path is a glob over
the one run folder in it (T11's follow-up). (b) `diag --json` and the paths read from the summary: needs `jq`
(on the runner image, not in the SDK container the rehearsal uses) or a pipe after the command whose exit
code the step relies on, which the job's own comment rules out.
**Options, comparing.** (a) `cmp`, as the job's existing step does: exit 1 on the first differing byte, with
its offset and line. (b) `sha256sum` twice and a comparison of the two hashes: more lines, and the hash says
nothing about where the difference is. (c) `diff`: prints the differing lines, 108 KB of them at worst, and
is about lines where the outcome is about bytes.
**Sources:** the experiment below (no web source opened). What a glob does when it is wrong was tried, not
assumed: no match leaves the pattern as the file name and `cmp` exits 2 (`No such file or directory`); two
run folders in one runs folder hand `cmp` a path where it takes a number and it exits 2
(`invalid --ignore-initial value`). Neither passes.
**Chosen:** (a) and (a), one step per file so the failing file is the red step's name.

### The rehearsal before the push (acceptance 2)
In a Linux container on the owner's PC (Docker Desktop, server 29.4.3; `mcr.microsoft.com/dotnet/sdk:10.0-aot`,
`Linux x86_64`), on a tar of the staged tree (`git write-tree`, `050989e`; `git archive`), so on what git
holds and not on the Windows working folder. The steps are the workflow's own text: `tmp/t14/extract.py`
writes each `run:` of the `native-aot` job to `tmp/t14/steps/NN.sh`, and `tmp/t14/rehearse.sh` runs each with
`bash -e` and `RUNNER_TEMP=/runner-temp`. Commands, from the worktree's root in PowerShell:
```
$t = (Resolve-Path tmp/t14).Path
git add .github/workflows/ci.yml; git archive --format=tar -o "$t/tree.tar" (git write-tree)
python tmp/t14/extract.py .github/workflows/ci.yml "$t/steps"
docker run --rm -v "${t}:/in:ro" mcr.microsoft.com/dotnet/sdk:10.0-aot bash /in/rehearse.sh
```
The output is `tmp/t14/rehearse-output.txt`.

| step | exit code |
|---|---|
| 01 `dotnet build src/Economicon.Cli -c Release` (0 warnings, 0 errors) | 0 |
| 02 `dotnet publish ... -r linux-x64 -p:PublishAot=true -o "$RUNNER_TEMP/econ-aot"` | 0 |
| 03 to 05, the existing `info --json` steps | 0, 0, 0 |
| 06 `Run diag on both` | 0 |
| 07 `cmp` of the two `log.jsonl` | 0 |
| 08 `cmp` of the two `metrics.json` | 0 |

Both builds wrote `log.jsonl` of 108,500 bytes (SHA-256 `ff52d5c12bd44f8a...` in both) and `metrics.json` of
7,342 bytes (`2e3011e152ba89f8...` in both): the sizes and hashes T12 and T13 recorded on Windows, so the
bytes are also the same between Windows JIT, Linux JIT and Linux NativeAOT. `trace.json` was 898,803 bytes
(JIT) and 898,816 (NativeAOT).

Then the two comparison steps again, with the native binary's file changed (each change undone before the
next):

| change | step 07 (`log.jsonl`) | step 08 (`metrics.json`) |
|---|---|---|
| byte 50,000 of the native `log.jsonl` set to `X` (`cmp -l`: 1 byte differs) | **1**: `differ: char 50001, line 461` | 0 |
| byte 3,000 of the native `metrics.json` set to `X` (1 byte differs) | 0 | **1**: `differ: char 3001, line 1` |
| the native `log.jsonl` moved away | **2**: `cmp: /runner-temp/diag-aot/*/log.jsonl: No such file or directory` | not run |
| a second run in the native binary's runs folder | **2**: `cmp: invalid --ignore-initial value '...'` | not run |
| the first run alone again | 0 | 0 |

### CI on the pushed branch (acceptance 3)
https://github.com/tgg12321/economicon/actions/runs/47621385615 on `c486d2f`: success; `check (windows-latest)`,
`check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` each success, first attempt, no re-run. The
`native-aot` log (`gh run view --log`): `shell: /usr/bin/bash -e {0}`; run `20261206-070922-ab7a53` in
`diag-jit` and `20261206-070922-de48a4` in `diag-aot`; `log.jsonl` 108,500 bytes and `metrics.json` 7,342 in
both (the container's sizes); `trace.json` 871,259 and 870,437; both `cmp` steps ran and passed. T16's
intermittent allocation failure did not show in this run; it is still open.

### What was looked at
The container's and the runner's run folders through the steps' own `ls -l` (above), and the three files of
the container's two runs by size and hash. The verb itself is unchanged since T13.

### Evidence
- `check.ps1` before the change: `build 1.0s`, `tests (fast) 1.7s`, `guard scan 1.1s`, `GREEN in 3.8s`.
- `check.ps1 -Full` with the change: `build 0.9s`, `tests (all) 20.7s`, `guard scan 1.1s`, `GREEN in 22.7s`
  (the guard scan accepts the workflow's added lines on this branch).

### Review
The `reviewer` agent passed T14 (`66caad1..c486d2f`) with no required finding. It ran the full gate
(`GREEN in 23.2s`), read `extract.py` and the rehearsal's output against the workflow, checked the glob's
reachable cases against `DiagRun.Write` (`FileMode.CreateNew`, one run folder per `--runs` folder) and read
the CI job's log. Its one point was that this entry was not yet written.

### Follow-ups noticed
- The comparison passes if both builds write the same wrong or empty file; what the files must hold is the
  tests' job (`DiagCommandTests`), and the step's `ls -l` shows the sizes.
- A mod never takes part in this comparison (T13's accepted limit: the CLI carries none until M6).
- The job's log carries GitHub's Node 20 deprecation notice for `actions/checkout@v4` and
  `actions/setup-dotnet@v4`; changing those lines is the owner's (an existing line of a granted file).

## 2026-12-06: T15, final proof: both gates, tradegame-game, CI, the gate times, the decision records

This entry only; no code, test, package or owner file changed. Starting commit `0616734`. Machine for every
local number: the owner's PC, AMD Ryzen 9 9950X3D (16 cores, 32 threads), Windows 11 Pro 10.0.26200, .NET SDK
10.0.404, runtime 10.0.15. Scratch output is under git-ignored `tmp/t15/` and `runs/` (not committed).

### Both gates here (acceptance 1)
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `build 0.9s`, `tests (all) 20.5s`, `guard scan 1.1s`,
  `GREEN in 22.5s`, exit 0.
- Slow tier against the planning baseline (`7eb04f0`: `tests (all) 17.5s`, `GREEN in 19.1s`): 20.5 s, so it
  grew by 3.0 s of the 60 s allowed.
- `pwsh -NoProfile -File scripts/check.ps1`, three consecutive runs straight after it (warm), each exit 0:

| run | build | tests (fast) | guard scan | total |
|---|---|---|---|---|
| 1 | 1.0s | 1.7s | 1.1s | `GREEN in 3.8s` |
| 2 | 1.0s | 1.7s | 1.1s | `GREEN in 3.8s` |
| 3 | 1.0s | 1.7s | 1.1s | `GREEN in 3.7s` |

  At most 3.8 s against the 6 s limit (baseline 2.5 s, of which the guard scan was 0.2 s; it is 1.1 s now,
  cause not measured).

### tradegame-game against this worktree (acceptance 2)
With the environment variable `EngineRoot` set to `C:/Users/Trenton/source/repos/economicon--m0-diagnostics/`
(T6 showed the gate takes it that way), with the working directory in `../tradegame-game` (`main`, `89dfc51`;
its script forwards to the engine's, which gates the repo of the working directory, so run from here it
would gate this repo instead):
`pwsh -NoProfile -File scripts/check.ps1 -Full` gave `build 1.0s`, `tests (all) 1.5s`, `guard scan 0.1s`,
`GREEN in 2.7s`, exit 0. `git -C ../tradegame-game status --porcelain` printed nothing, before and after.
That it was this worktree's engine: the `Economicon.Core.dll` in its `src/Game/bin/Release/net10.0` contains
`JsonLinesLog` (main's Core is 5,120 bytes and has no logging), and beside it is
`Microsoft.Extensions.Logging.Abstractions.dll` 10.0.15.

### CI (acceptance 3): not met on the latest commit
- https://github.com/tgg12321/economicon/actions/runs/47621724370 on `0616734`, the branch's head when this
  task began: success; `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and
  `native-aot` each success.
- https://github.com/tgg12321/economicon/actions/runs/47622135977 on `a26e01e`, this entry's first commit
  (it changes only this file): **failure**. `check (macos-latest)` is red; the other two OS jobs and
  `native-aot` are green. It is T16's failure again, inside the nested gate of `PublicApiGateTests`:
  `RunTick_AfterWarmUp_AllocatesNothing ... Expected: 0 But was: 12360` (`DiagLoadTests.cs:95`), `RED in 76.1s`
  for the job. That is the fifth red run of the branch on an allocation test and the second on macOS, with
  the code of the green run before it.

So "CI on the goal branch's latest commit is green" does not hold, and it cannot be relied on to hold on any
commit while T16 is open. **T15 is not marked passed** (see *Outcome* below).

### The decision records and the benchmark runs (acceptance 3)
Read again, each holds what goal.md asks:
- **Profiling** (*T1*, "Decision: how a zone gets elapsed time ..."): five time sources and four ways to
  record and store, each measured (µs per tick of 1,000 zones, bytes); 14 links under "Sources (all opened in
  this session)"; "Chosen" with the reason.
- **Metrics** (*T2*, "Decision: how values recorded on System.Diagnostics.Metrics instruments ..."): push
  against pull in eight measured variants; 7 links; "Chosen: push" with the reason.
- **Logging** (*T3*, "Decision: which package, how world, tick and system reach a line ..."): four option
  groups (parameters, context, UTF-8 writing, flushing), measured; 8 links; "Chosen" (and Q1's answer).
- **T8's three runs** are in *T8*, "The three runs". Run again here on the final code (T11 to T13 came after
  T8), `dotnet build benchmarks/Economicon.Benchmarks -c Release` and
  `benchmarks/Economicon.Benchmarks/bin/Release/net10.0/Economicon.Benchmarks.exe` three times:

```
median 53.5 us, 99th percentile 135.9 us, maximum 642.2 us; allocated 0 B on the tick's thread, 0 B in the whole process
median 53.2 us, 99th percentile 135.8 us, maximum 607.9 us; allocated 0 B on the tick's thread, 0 B in the whole process
median 53.3 us, 99th percentile 136.2 us, maximum 470.9 us; allocated 0 B on the tick's thread, 0 B in the whole process
```
  each `budget: median 200 us, 99th percentile 400 us, maximum 2000 us, 0 B on the tick's thread: met`,
  exit code 0.

### What was looked at (goal.md, *How the owner will check it*, steps 2 and 3)
`dotnet run --project src/Economicon.Cli -- diag --json`, twice: each exit 0 and one JSON object with `runId`,
`log`, `metrics` and `trace` (runs `20261206-071458-daccb9` and `20261206-071459-52ed2b` under `runs/`).
- `log.jsonl`: 108,500 bytes, 1,000 lines, every one an object with exactly `world`, `tick`, `system`,
  `level`, `category`, `message`; world 1, ticks 0 to 9, `system0` to `system9` with 100 lines each, level
  `info`; fixed messages (`Step reached`) and parameterised ones (`Step 10 of system0 done`) alternate. No `\r`.
- `metrics.json`: 7,342 bytes, `{"ticks":[0..9],"series":[{"name":"diag:system0.series0","values":[...]},...]}`.
  No `\r`.
- `trace.json`: `{"traceEvents":[...]}`, 10,000 events, all `"ph":"X"` with `name`, `cat`, `pid`, `tid`, `ts`
  and `dur`, 1,000 per system name. Parsed here; not dropped into ui.perfetto.dev (no browser in this
  session), which is left to the owner's step 2.
- The two runs: `log.jsonl` SHA-256 `FF52D5C12BD44F8A...` in both and `metrics.json` `2E3011E152BA89F8...` in
  both, the sizes and hashes T12, T13 and T14's container and CI runs recorded. `trace.json` differs (859,636
  and 859,518 bytes), as it should.

### Follow-ups noticed
- **A game's Release build gets the engine's Debug build.** `tradegame-game`'s `-Full` gate builds
  `TradeGame.Game.slnx -c Release`, and the `Economicon.Core.dll` it puts in `src/Game/bin/Release/net10.0`
  is this worktree's *Debug* build (23,552 bytes, SHA-256 `ED1D170E7F65...`, the hash of
  `src/Economicon.Core/bin/Debug/net10.0/Economicon.Core.dll`). Building the project alone
  (`dotnet build ../tradegame-game/src/Game/Game.csproj -c Release -o tmp/t15/game-proj`) gives the Release
  build (23,040 bytes, `801785208548...`). So it is the solution build: Core is referenced by the game's
  projects but is not in the game's solution, and it then builds in its default configuration. The same
  happens against main (not new in this goal) and the gate is green either way, but a game's Release numbers
  (frame and tick budgets) would be measured on an unoptimised engine. The fix is in the game repo's solution
  or the shared build settings, both the owner's; nothing was changed. Not verified beyond the two builds
  above (the MSBuild rule itself was not looked up). The hashes are those of the builds at `0616734`: the dll
  carries the commit's SHA, so they differ on every commit while the Debug-against-Release match stays.
- T11's to T14's follow-ups stand.

### Review
The `reviewer` agent read `0616734..a26e01e` and repeated the proof: full gate `GREEN in 22.6s`
(`tests (all) 20.1s`), three warm fast gates `4.2s`, `3.7s`, `3.7s`, the `tradegame-game` gate `GREEN in 2.3s`
with a clean status, the benchmark (`median 52.7 us, 99th percentile 136.3 us, maximum 572.4 us`, 0 B, met),
the verb twice (the same sizes and hashes as above) and the three decision records. Verdict: changes
required. (1) The CI run on `a26e01e` finished red while it was reviewing: recorded above. (2) The reason
this entry first gave for the guard scan's 1.1 s was not measured (it counted 50 watched files changed
against main, two `git` calls each, and 22 `.cs` files in `src` against 7): cut to the numbers. Its nits
are applied: the working directory for the `tradegame-game` gate, and that the dll hashes are per commit. It
agreed the Debug engine in a game's Release build is a follow-up, not a task.

Where I did not follow it: it proposed marking T15 passed on the green run of `0616734` and carrying the
latest-commit proof to T16. An acceptance criterion that failed on the latest commit is not passed, and T16
may change a mechanism's code, after which the gate times, the benchmark and the `tradegame-game` gate
would be proof of the code before the last change.

### Outcome: T15 waits for T16 (A8 in questions.md)
`plan.json`: T15 stays `passes: false` and now depends on T16 as well, so the next task picked is T16 and
the final proof is taken once, after the last code change. Nothing else in T15 changed. What this entry
proved (acceptance 1 and 2, the decision records, the benchmark, the verb's files) is repeated then; it
takes a few minutes.

## 2026-12-06: T16, why the allocation tests failed now and then, and what stops it

Starting commit `739f353`. Tests and test projects only: nothing in `src/`, no package, no owner file. Machine
for every local number: the owner's PC, AMD Ryzen 9 9950X3D (16 cores, 32 threads), Windows 11 Pro
10.0.26200, .NET SDK 10.0.404, runtime 10.0.15. Scratch code and output are under git-ignored `tmp/t16/` (not
committed). "Pinned to four CPUs" below means the PowerShell process that starts the command, and so every
child, has its processor affinity set to four cores (`0x55`): the size of a GitHub runner.

### The three causes
Six failures were on record: `12360` four times (three on CI, in `DiagLoadTests` twice and `JsonLinesLogTests`
once, and once on this PC), `5016` once (`ProfilerTests`, macOS), and the `diag-load` test over its second
twice in one run. They are three different things, and no mechanism of the goal allocates in any of them.

**1. The 12,360 bytes are a table of the runtime's, charged to the thread that happens to be calling.**
A call to a generic method through an interface or a virtual slot is resolved at run time, and the runtime
keeps the answers in one table for the whole process (`VirtualDispatchHelpers.s_virtualFunctionPointerCache`,
a `GenericCache`). `ILogger.Log<TState>` is such a call, and a log method written by the logging package's
generator makes it on every call (`LoggerMessage.Define`'s closure, `tmp/t3/sources/LoggerMessage.cs:147`:
`logger.Log(logLevel, eventId, new LogValues(formatter), exception, LogValues.Callback)`). The table starts
with 128 entries and is lossy: a thread that looks up an entry another thread's entry has pushed out puts it
back, and when the eight places it may go are taken, **that thread** makes a table twice the size
(`GenericCache.cs`, `TrySet`, `while (TryGrow(table))`, then `new Entry[size + 1]`). An entry is 48 bytes (a
4-byte version, a key of an `int` and three pointers, a pointer), so the table of 256 entries is
24 + 257 × 48 = **12,360 bytes**: the number in every one of the four failures, on Windows, Linux and macOS.
What fills the table in a test host is the other fixtures: NUnit's `IConstraint.ApplyTo<TActual>` is a
generic interface method (read by reflection from `nunit.framework.dll`), so every `Assert.That` with a new
pair of constraint and value types is a new entry.
- *The tick itself allocates nothing* (`tmp/t16/Stray`: the fast test's shape alone in a Debug process, the
  counter read around every tick): 0 bytes in 5 runs of 400 ticks and 5 of 4,000 (which run past 100 ms, so
  through the JIT's second compilation).
- *The table grows inside the measured calls in ordinary runs.* A probe put into the allocation tests for
  this only (the table's length read by reflection before and after the measured calls; never committed), 100
  runs of the fast tier: the table went from 128 to 256 entries during 17 of the 100 `diag-load` tests and 7
  of the 100 profiler tests, and had already grown before 71 of the 100 log tests. None of those 100 failed:
  the growth was charged to another thread each time. In those 400 lines the table was never replaced by one
  of the same size, so nothing in the hosts unloads a collectible assembly (the other way the table is made
  again, below).
- *Reproduced outside NUnit* (`tmp/t16/Grow`: one thread calls a generated log method in a loop and reads its
  counter around every 100 calls while four other threads make 998 generic virtual calls nobody made before;
  the table holds some entries when it starts, as a test host's does). The logging thread read **exactly
  12,360 bytes** in 9 of 40 runs with 40 entries there first (49,224, a later size, in 1 more); in 13 of 40,
  20 of 60 and 14 of 40 with 70; in 3 of 40 with 90 (24,648, the next size, in 3 more); in 3 of 40 with 110.
  About one run in three at 70. A second thread that crowds the table without that start (`tmp/t16/Crowd`)
  grew it from 128 to 512 entries in 6 of 6 runs and the tick thread read 0: the bytes go to whoever grows
  it.
- *Reproduced as CI has it, once*: the commit before this task (`git archive 739f353` into
  `tmp/t16/prefix`), its fast tier's test command 400 times, pinned to four CPUs:
  **`RunTick_AfterWarmUp_AllocatesNothing ... But was: 12360`** in 1 of the 400. (Before that: 0 of 20
  pinned to two CPUs, 0 of 100 with the probe, 0 of 12 full gates pinned to four.)

**2. The 5,016 bytes are the byte counter moving with no allocation, which T2 saw and could not explain.**
`GC.GetAllocatedBytesForCurrentThread` is `alloc_bytes + alloc_bytes_uoh - (alloc_limit - alloc_ptr)`
(`comutilnative.cpp:926`): what the collector has handed the thread, less the unused rest of its current
allocation buffer (8 KB at most). An ordinary collection takes the unused rest off `alloc_bytes` when it
empties the buffer (`gc.cpp:8030`). The end of a **background** collection's mark phase does not: it calls
`repair_allocation_contexts (FALSE)` (`gc.cpp:39484`: "We need to void alloc contexts here"), which sets
`alloc_ptr` and `alloc_limit` to 0 and leaves `alloc_bytes` as it was (`void_allocation`, `gc.cpp:8053`). The
reading then rises by whatever was unused, between 0 and 8 KB, on a thread that allocated nothing. That is
the only call with `FALSE` in the file.
- `tmp/t16/Void`: the profiler test's shape 2,000 times in a process while another thread makes 1 MB arrays.
  **161 to 179 of the 2,000 passes read other than 0** in each of 6 runs (8 to 8,096 bytes).
- In the test hosts, with two scratch fixtures put beside the real ones (one making 1 MB arrays, as
  `JsonLinesLogTests` and `DiagCommandTests` make large ones; one making new generic virtual calls), the fast
  tier was red in 12 of 40, 9 of 40 and 15 of 60 runs, every failure under 8,200 bytes:
  `OpenZone_AfterWarmUp_AllocatesNothingPerZone` 312 to 6,640 (4,968, 4,984 and 4,992 among them),
  `Log_GeneratedMethodWithoutParametersAfterWarmUp_AllocatesNothingPerCall` 1,104 to 8,168,
  `AddRecordAndSample_AfterWarmUp_AllocateNothing` 8 to 8,176.
- The macOS 5,016 itself was not reproduced (there is no macOS here). That it is this is inferred: it is
  under 8 KB, on the test with no generic virtual call in it, and the same test reads 4,968 to 4,992 here.

**3. The 1.0 and 1.2 s are the ticks themselves on a busy runner.** The probe also timed the 400 measured
ticks: 58 to 60 ms on the idle PC (0.15 ms a tick); 59 to 457 ms over the 12 test hosts of three full gates
pinned to four CPUs, and the first of those three gates, the one with the 457 ms host, had a nested gate red
on `RunTick_AfterWarmUp_AllocatesNothing: took 1.0s` (that build had the probe in it; with it the pinned
full gate was red in 2 of 3 runs, the other two failures being `4432` on the `diag-load` test and `5744` on
the profiler test: cause 2). Nothing waits in the test: it is 500 Debug ticks sharing four CPUs with the
outer suite's fixtures and the nested gate's four hosts. CI's 1.2 s is 2.4 ms a tick over the whole test.

### Decision: how the allocation tests are kept exact beside everything else in a test host (T16, 2026-12-06)
**Question:** The counter the tests read can be moved by the runtime in two ways the tested code has no
part in. How do the tests stay exact (zero, no tolerance, fast tier)?
**Options, for the counter (cause 2):**
- *(a) A blocking gen0 collection just before the first reading.* It empties the thread's buffer with the
  bookkeeping done, so nothing is left for the background collection to drop: 0 of 2,000 passes in 3 of 3
  runs of `Void`. But `quality/BannedSymbols.txt` bans `GC.Collect` ("Never force garbage collection"). The
  line names the overload without arguments, so `GC.Collect(0, GCCollectionMode.Forced, blocking: true)`
  compiles; using it would walk around the owner's rule. Not taken.
- *(b) No background collection in the hosts of the test projects that measure allocation*
  (`<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>` in the project file, which becomes
  `"System.GC.Concurrent": false` in the project's `runtimeconfig.json`, the one its test host starts with).
  `Void` with `DOTNET_gcConcurrent=0`, the same switch: **0 of 2,000 passes in 20 of 20 runs.** Its
  weakness is that a test then rests on a host setting nobody reading it sees; a test of the setting answers
  that (a host that starts with background collection reports `GCLatencyMode.Interactive`, without it
  `Batch`: `gc.cpp:7905`). The hosts no longer run the collector `econ` runs with; no test here is about
  the collector.
- *(c) Run the measured calls on a new thread and read that thread's whole-life count.* A thread that has
  allocated nothing has no buffer to drop. `Thread.Start` makes the new thread allocate 200 bytes before the
  work begins; `Thread.UnsafeStart` 0, on Windows and in a Linux container, and with that 0 of 2,000 passes
  in 20 of 20 runs of `Void`. **Committed (`e4f4f76`) and wrong on macOS:** CI run 47628217275,
  `check (macos-latest)` red on seven tests of its own and in its three nested gates, each reading 152 bytes
  (168 in the nested gates' Debug build) for work that allocates nothing; the other two OS jobs and
  `native-aot` green. A thread there allocates when
  it starts, so it has a buffer like any other. Taken out again in `9112295`.
**Options, for the table (cause 1):**
- *(d) The fixtures that measure allocation are `[NonParallelizable]`.* NUnit runs non-parallel fixtures "one
  at a time, after all parallel work has finished" ("no two shifts are active simultaneously"); on a method
  inside a parallel fixture the attribute does not do that ("may actually be running in parallel with other,
  unrelated methods from other classes"), so it goes on the fixture. Checked in both hosts with scratch
  fixtures: a non-parallel one never saw the crowding fixture running (0 in 95 runs), a parallel one did.
  In `Grow`, with the other threads' calls over before the measured calls begin: 0 of 40 runs against 14 of
  40 beside them.
- *(e) Declare the generated method on `JsonLinesLogger` instead of `ILogger`,* to make the call direct: no
  effect, 18 of 60 against 20 of 60 in `Grow`. The generic interface call is inside the package's
  `LoggerMessage.Define`, not in the generated method.
- *(f) Fill the table to its largest size (8,192 entries) when the host starts,* so it can never grow again:
  several thousand contrived calls resting on a constant inside the runtime. Not taken.
- *(g) Take generated log methods out of the measured paths:* goal.md and Q1 put them there.
- *(h) A tolerance or a retry:* weakens the check; the owner's, and not needed.
**Sources (opened in this session):** dotnet/runtime, branch `release/10.0` (head `bc2f6ac` when read; not
the exact build of 10.0.15, but its numbers are the ones measured here):
https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/coreclr/System.Private.CoreLib/src/System/Runtime/CompilerServices/VirtualDispatchHelpers.cs
(the key struct at line 15, 128 and 8 × 1024 entries at 55 and 56, `TrySet` on a miss at 69),
https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/libraries/System.Private.CoreLib/src/System/Runtime/CompilerServices/GenericCache.cs
(`TrySet` at 252, growth at 332 and 413, the allocation at 220),
https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/coreclr/vm/comutilnative.cpp (919 to 929),
https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/coreclr/gc/gc.cpp (7905, 7978 to 8036,
8053 to 8063, 39484 to 39486),
https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/coreclr/vm/jithelpers.cpp (599 to 643) and
https://raw.githubusercontent.com/dotnet/runtime/release/10.0/src/coreclr/vm/loaderallocator.cpp (631, 632):
the table is also dropped, and made again at its last size by the next thread to miss, when a collectible
assembly is unloaded (the only caller found in the files read; the whole runtime was not searched).
https://docs.nunit.org/articles/nunit/technical-notes/usage/Framework-Parallel-Test-Execution.html and
https://docs.nunit.org/articles/nunit/writing-tests/attributes/nonparallelizable.html (the quotations in
(d)). The experiments above, all under `tmp/t16/`.
**Chosen:** (b) with its test, and (d). (b) is the only way found that removes cause 2 on every OS without
a forced collection; (d) is the only option that keeps other fixtures' calls out of the measured ones. Every
assertion is still `Is.Zero`, read as before.

### Decision: how many ticks the fast `diag-load` test measures (T16, 2026-12-06)
**Question:** 100 warm-up ticks and 400 measured took 1.0 and 1.2 s on a CI runner. A1 (questions.md) says
the count is "as many measured ticks as fit the 1 s limit", one constant.
**Options:** (a) 400, as it was: 131 ms here, over the limit on CI twice. (b) 100: 200 ticks in all, 0.48 s
at the 2.4 ms a tick of the slowest run on record, so twice the room; 45 ms here. Rings of 64 still wrap
(they wrap in the warm-up already) and the 64 KB line buffer is written out about every sixth tick. (c) 10
or fewer: more room, but the buffer would be written out once or twice. Moving the test to the slow tier or
raising the limit weakens a check.
**Sources:** the timings under cause 3; CI run 47617587865 and, on this PC, the pinned full gate.
**Chosen:** (b). Allocation per tick is exact whatever the count; what shows only late is the benchmark's
10,000 ticks to catch (A1).

### What was built (`e4f4f76`, then `9112295`; the second undoes the first's helper)
- `<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>` in the three test projects that measure
  allocation (`Economicon.Core.Tests`, `Economicon.Cli.Tests`, `Economicon.Benchmarks.Tests`), and in each a
  fixture `TestHostTests` with one test, `Collector_InThisTestHost_NeverCollectsInTheBackground`
  (`GCSettings.LatencyMode` is `Batch`). Three copies of a 20-line file: each tests its own host.
- `[NonParallelizable]` on the five fixtures that hold an allocation test: `ProfilerTests`,
  `MetricSamplerTests`, `JsonLinesLogTests`, `DiagLoadTests` and `DiagLoadBenchmarkTests` (found on the way:
  `Run_TimesTheMeasuredTicks_AndTheyAllocateNothingOnTheirThread` is a sixth allocation test, of a
  `diag-load` tick, and was open to both causes). All five, not only the three with a generated log call:
  the cast cache grows the same way (`castcache.cpp:289`), so the rule is "a fixture that measures
  allocation runs apart".
- `DiagLoadTests.MeasuredTicks` 400 to 100. Two comments that gave T2's unexplained note as the reason for
  small rings now give only the reason that still holds.
- The six allocation tests themselves are as they were: the counter read before and after the measured
  calls on the test's thread, `Assert.That(allocated, Is.Zero)`.

**Red seen.**
- `Collector_InThisTestHost_NeverCollectsInTheBackground`, written before the project setting:
  `Expected: Batch But was: Interactive`, in both hosts it was first written for.
- The six allocation tests still fail on an allocation, with the exact bytes (each change to `src/`
  reverted with `git checkout`, never committed). An object made in `MetricSampler.Sample`: `But was: 24000`
  (1,000 ticks × 24); in `Profiler.Close`: `480000` (20,000 zones × 24); in `JsonLinesLog.EndLine`: `240000`
  for each of the two log tests and for the `diag-load` test (10,000 lines × 24) and `120000` for the
  benchmark's (50 ticks × 100 × 24); T7's mutation (a string per typed line) together with the first two:
  `2602400` for the `diag-load` test (100 ticks × (50 × 40 + 1,000 × 24 + 24)) and `1301200` for the
  benchmark's (50 ticks).
- The reproductions under *Evidence*, which is where the faults themselves were seen.

### Evidence
- **Cause 2, before and after:** `Void`, 2,000 passes a run: 161 to 179 passes off in 6 of 6 runs with
  background collection; without it **20 of 20 runs with 0 of 2,000**
  (`tmp/t16/void-noconcurrent-*.txt`).
- **Both causes in the test hosts, before and after:** the fast tier with the two scratch fixtures beside
  the real ones: 12 of 40, 9 of 40 and 15 of 60 runs red before; **0 of 60** with `9112295`'s change (same
  scratch fixtures, the last configuration).
- **Cause 1, before and after:** `Grow`: 14 of 40 beside (35%), 0 of 40 apart.
- **The nested gate, as CI fails:** `check.ps1 -Full` pinned to four CPUs, 20 times on `9112295`: **20 of
  20 green** (`GREEN in 32.6s` to `39.6s`). The unchanged code was green 12 of 12 that way too (and red 2
  of 3 with the probe in it), so this count says the change broke nothing there; it is the harness and the
  scratch fixtures that show the faults going.
- **The fast tier as the nested gate runs it**, 400 times pinned to four CPUs: 1 of 400 red before
  (`12360`, above); **0 of 400** on `9112295` (pinned to four other cores, `0x5500`, while the 20 full
  gates ran).
- **Linux** (`mcr.microsoft.com/dotnet/sdk:10.0-aot`, `--cpus=4`, a tar of the working tree): the fast tier
  20 times, 0 red.
- **CI on the fix's commit, `9112295`:** https://github.com/tgg12321/economicon/actions/runs/47629095369 :
  success; `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` each
  success. One green run proves little by itself (5 of the 21 runs from `14e6c5f` to `739f353` were red on
  this); the counts above are the evidence. (The run before it, on `e4f4f76`, is the red macOS one in option (c).)
- `check.ps1 -Full`: `build 1.0s`, `tests (all) 21.9s`, `guard scan 1.3s`, `GREEN in 24.3s`. `check.ps1`,
  three runs straight after it: `GREEN in 4.7s`, `4.2s`, `4.1s` (`tests (fast) 2.0s`, `1.8s`, `1.8s`; it was
  1.7 s and 3.8 s in all before the change: the fixtures that now run one after another, and the guard scan
  reading more changed files). `RunTick_AfterWarmUp_AllocatesNothing` takes 46 ms (131 ms before).

### Commands (from the worktree's root; the scripts and harnesses are under `tmp/t16/`)
- `tmp/t16/Stray/bin/Debug/net10.0/Stray.exe 400` (and `4000`); `tmp/t16/Crowd/bin/Debug/net10.0/Crowd.exe 2000 600 200`.
- `tmp/t16/Grow/bin/Debug/net10.0/Grow.exe 100000000 4 gvm 70` (the last number is the entries there
  first; `direct` for `gvm` declares the method on `JsonLinesLogger`; a fifth argument `apart` ends the
  other threads' calls before the measured ones).
- `tmp/t16/Void/bin/Debug/net10.0/Void.exe 2000`, and the same with `DOTNET_gcConcurrent=0` set.
- `pwsh -NoProfile -File tmp/t16/natural.ps1 -Runs 400 -Affinity 0x55 -Root <tree>`: the nested gate's test
  command, `dotnet test Economicon.slnx -c Debug --no-build --nologo -v q --filter 'TestCategory!=Slow'`
  (with `--logger 'console;verbosity=normal'` to read the failures), on a built tree.
- `pwsh -NoProfile -File tmp/t16/neighbours.ps1 -Runs 60`: the same command in the worktree while the scratch
  fixtures (`tmp/t16/T16CrowdTests.cs.txt`, `T16ChurnTests.cs.txt`) are in the two test projects.
- `pwsh -NoProfile -File tmp/t16/full-pinned.ps1 -Runs 20 -Affinity 0x55`: `scripts/check.ps1 -Full`.
- `docker run --rm --cpus=4 -v "<worktree>/tmp/t16:/in:ro" mcr.microsoft.com/dotnet/sdk:10.0-aot bash
  /in/linux-fast.sh 20` on `git ls-files -co --exclude-standard -z | tar --null -T - -cf tmp/t16/tree.tar`.

### What is not proven
- The 12,360 could not be made to appear in the NUnit hosts on demand: once in 400 ordinary runs, never
  with the scratch fixtures (which produced cause 2 instead). That `[NonParallelizable]` removes it rests on
  NUnit's documented shifts, the scratch check that a non-parallel fixture does not run beside a parallel
  one, and `Grow`'s 0 of 40 apart; not on a count of failing and passing runs of the real tests.
- A non-parallel fixture is apart from the other fixtures, not from the host's other threads (NUnit's own,
  the test adapter's). If one of them made a kind of generic virtual call nobody had made, during a measured
  call, the 12,360 could still land on the test's thread. Not seen; not excluded.
- The macOS 5,016 is explained by inference (above), and macOS was reached only through CI.

### Follow-ups noticed
- **For the owner, about the engine and not the tests:** a tick thread that calls a generated log method
  (or makes any generic virtual call) in a process where other threads make new kinds of them can be
  charged the runtime's table: 12 KB to 393 KB, at most six times in a process, and once more after each
  unload of a collectible assembly (a mod reloaded, one day). It is the runtime's own start-up cost, like
  the JIT's, and not per call; the typed call (`JsonLinesLogger.Write`) does not go through it. Whether
  tick paths should keep to the typed call, or a host should care, is not this goal's to decide.
- `.claude/rules/tests.md` and `performance.md` describe an allocation test as "run it repeatedly after
  warm-up and assert zero bytes". Two more things are needed and nothing but `TestHostTests` and five
  comments says so: the fixture runs apart, and the host has no background collection. The setting would
  sit better in `quality/Economicon.Tests.props` (every test project, the game repos' too), and both belong
  in the `Economicon.Testing` allocation helper (M1). Both are the owner's files or out of scope here.
- `quality/BannedSymbols.txt` bans `GC.Collect()` only in its form without arguments; the three others
  compile. Whether the ban is meant for all four is the owner's.
- `DiagLoadBenchmark` (the program) reads the same counter around its 10,000 ticks with background
  collection on, as `econ` runs. A collection is only started by allocation, and the run reports 0 bytes
  in the whole process every time, so none starts during the ticks; if the process ever allocated there,
  the thread's number could be off by up to 8 KB as well.
- T2's note ("the allocation counter can move without an allocation") is explained by cause 2; its advice
  to keep arrays small before measuring is no longer needed in these three projects.
- T15's proof is taken again on this task's last commit (its own entry says so).

### Review
The `reviewer` agent read `739f353..f084b35` and passed T16 with no required finding. What it did itself:
`check.ps1 -Full` `GREEN in 24.4s` (`tests (all) 21.7s`) and `check.ps1` `GREEN in 4.2s`; an allocation of
its own put into `Profiler.Close`, `MetricSampler.Sample` and `JsonLinesLog.EndLine`, which turned all six
allocation tests red with exact counts (640,000; 32,000; 320,000 twice; 3,523,200; 1,761,600) and was
reverted; `TestHostTests` with `DOTNET_gcConcurrent=1` (`Expected: Batch But was: Interactive` in each of
the three projects) and without (green); `Grow` beside (`12360 B`) and apart (`0 B`); `Void` with background
collection (181 of 2,000 passes off) and without (0); the cited lines in the saved runtime sources and the
arithmetic of the 12,360; the CI runs. It judged the three changes (the attribute, the project setting, 100
measured ticks) to weaken no check and to be within T16's notes and A1.
CI after the entry was written: https://github.com/tgg12321/economicon/actions/runs/47630287064 on
`f084b35` (this entry's own commit): success, all four jobs.

Its two nits, neither applied:
- The three `TestHostTests.cs` are the same file three times. It agreed each must test its own host and
  that the shared places are the owner's (the follow-up above).
- `DiagLoadBenchmarkTests`' comment on `RuntimeSettings_AreTheOnesEconRunsWith` says the benchmark's numbers
  are `econ`'s only with `econ`'s settings, and the fixture's other test now runs the benchmark's code in a
  host without background collection. Nothing there is judged on time (zero bytes and the order of median,
  99th percentile and maximum), and the comment is about the benchmark program, whose settings did not
  change. Left as it is; said here so the two are not read as a contradiction.

## 2026-12-06: T15 again, the final proof on the code after T16

T16 passed (`98617d1`), so T15's dependencies pass and its proof is taken again, as A8 said. Starting commit
`98617d1`. This entry only; no code, test, package or owner file changed. Same machine as the first T15 entry
(the owner's PC, Ryzen 9 9950X3D, Windows 11 Pro 10.0.26200, .NET SDK 10.0.404, runtime 10.0.15). What the
first entry says of the three decision records, T8's runs and the Debug-engine follow-up stands and is not
repeated.

### Both gates here (acceptance 1)
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `build 1.5s`, `tests (all) 21.3s`, `guard scan 1.3s`,
  `GREEN in 24.1s`, exit 0. Against the planning baseline (`tests (all) 17.5s`) the slow tier grew by 3.8 s
  of the 60 s allowed.
- `pwsh -NoProfile -File scripts/check.ps1`, three consecutive runs straight after it, each exit 0:

| run | build | tests (fast) | guard scan | total |
|---|---|---|---|---|
| 1 | 1.4s | 1.9s | 1.3s | `GREEN in 4.6s` |
| 2 | 1.0s | 1.8s | 1.3s | `GREEN in 4.1s` |
| 3 | 1.0s | 1.8s | 1.3s | `GREEN in 4.1s` |

  At most 4.6 s against the 6 s limit (3.8 s before T16, whose allocation fixtures no longer run beside
  others).

### tradegame-game against this worktree (acceptance 2)
Environment variable `EngineRoot` = `C:/Users/Trenton/source/repos/economicon--m0-diagnostics/`, working
directory `../tradegame-game` (`main`, `89dfc51`): `pwsh -NoProfile -File scripts/check.ps1 -Full` gave
`build 1.1s`, `tests (all) 1.6s`, `guard scan 0.1s`, `GREEN in 2.8s`, exit 0.
`git -C ../tradegame-game status --porcelain` printed nothing before and after. The `Economicon.Core.dll` in
its `src/Game/bin/Release/net10.0` contains `JsonLinesLog`, so it is this worktree's engine.

### CI (acceptance 3)
https://github.com/tgg12321/economicon/actions/runs/47630934830 on `98617d1`, the branch's head: success;
`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` each success. So
are the two runs before it, on T16's fix `9112295` (47629095369) and its entry `f084b35` (47630287064): three
runs in a row since the fix, all four jobs green each time. The last commit that changes anything outside
`work/` is `9112295`. The run on this entry's own commit is recorded under *Outcome* below.

### The benchmark on the final code (outcome 4)
`dotnet build benchmarks/Economicon.Benchmarks -c Release`, then
`benchmarks/Economicon.Benchmarks/bin/Release/net10.0/Economicon.Benchmarks.exe` three times:
```
median 55.6 us, 99th percentile 139.0 us, maximum 781.4 us; allocated 0 B on the tick's thread, 0 B in the whole process
median 55.5 us, 99th percentile 141.4 us, maximum 479.5 us; allocated 0 B on the tick's thread, 0 B in the whole process
median 55.3 us, 99th percentile 140.1 us, maximum 831.3 us; allocated 0 B on the tick's thread, 0 B in the whole process
```
each `budget: median 200 us, 99th percentile 400 us, maximum 2000 us, 0 B on the tick's thread: met`, exit
code 0. (T16 changed no code under `src/` or `benchmarks/`.)

### What was looked at
`dotnet run --project src/Economicon.Cli -- diag --json` twice (runs `20261206-090552-b870d6` and
`20261206-090554-07ae6c`): each exit 0 and one line of JSON; `log.jsonl` 108,500 bytes, SHA-256
`FF52D5C12BD44F8A...` in both; `metrics.json` 7,342 bytes, `2E3011E152BA89F8...` in both; no `\r` in either;
`trace.json` 859,816 and 859,922 bytes. The same bytes as in the first T15 entry, where the three files'
contents are described.

### Review
The `reviewer` agent passed this entry (`98617d1..a924028`) and repeated the proof: full gate
`GREEN in 24.2s` (`tests (all) 21.5s`, 4.0 s over the baseline), three warm fast gates `4.7s`, `4.2s`, `4.1s`,
the `tradegame-game` gate `GREEN in 2.4s` with a clean status, the benchmark three times (median 55.1 to
56.3 µs, 99th percentile 141.9 to 147.3 µs, maximum 547 to 674 µs, 0 B, met), the verb twice (the same sizes
and hashes), the cited CI runs and the three decision records. Its one finding was that this *Outcome*
section, with the run on the entry's own commit, was not yet written.

### Outcome: T15 passes
https://github.com/tgg12321/economicon/actions/runs/47631321062 on `a924028`, this entry's commit and the
branch's head at the time: success; `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)`
and `native-aot` each success. That is four runs in a row since T16's fix with all four jobs green. The
commit that records this and sets `passes` changes only `work/` files; its own run cannot be cited in itself.
T16's entry says what could still turn a run red (a generic virtual call from the test host's own threads
during a measured window): not seen since the fix, not excluded.

Every task in plan.json now passes. Next is `finish-goal` (the adversarial review).

### Follow-ups noticed
- The first T15 entry's follow-up stands and is the one for the owner: a game's Release build, built through
  its solution, gets the engine's Debug build.

## 2026-12-06: Adversary round 1

Before the round: all 16 tasks pass; `pwsh -NoProfile -File scripts/check.ps1 -Full` on `9a96d1e`:
`GREEN in 24.2s` (`build 1.4s`, `tests (all) 21.5s`, `guard scan 1.3s`).

**Verdict: FIX FIRST.** The `adversary` agent worked in a worktree of its own, detached at `9a96d1e`, and
removed it afterwards; the goal worktree and the branch were not touched. Its own check: full gate
`GREEN in 25.9s`, three warm fast gates `5.9s`, `4.4s`, `4.3s`, CI run 47632019130 on `9a96d1e` green on all
four jobs. Six findings and three risks. Three findings became two tasks (T17, T18); the rest are follow-ups.
No finding needs the owner and none is disputed. The goal was planned with 15 tasks and now has 18.

### Finding 1 (bug): the verb's tick loop does not set the log's tick → T17
`src/Economicon.Cli/DiagRun.cs`, the `for (var tick = …)` loop, sets nothing on the log; `DiagLoad.RunTick`,
a workload, sets `_log.Tick` and the system. Mods run before the built-in load in each tick, so a mod that
does not set the context itself gets the previous tick and the built-in load's last system. T3's decision
record says the opposite is intended ("whoever drives the tick sets the tick and the system on it").
`TestModTests` is green only because `Workshop.RunTick` sets both. Confirmed here by reading `DiagRun.cs`.
Affects outcome 1 and outcome 5 (goal.md, *Moddability*: "its lines carry the same context fields").

The adversary's probe (a console project referencing only `Economicon.Cli`) and its output:
```csharp
var runs = Path.Combine(Path.GetTempPath(), $"probe3-{Guid.NewGuid():N}");
using var output = new StringWriter();
using var error = new StringWriter();
var exit = Economicon.Cli.Program.Run(
    ["diag", "--runs", runs], output, error, TimeProvider.System,
    static (profiler, metrics, log) =>
    {
        var logger = log.CreateLogger("quietmod");
        return tick => logger.Write(LogLevel.Information, "Quiet mod ran at tick {Tick}", tick);
    });
var folder = Directory.GetDirectories(runs).Single();
foreach (var line in File.ReadAllLines(Path.Combine(folder, "log.jsonl"))
                         .Where(l => l.Contains("quietmod", StringComparison.Ordinal)).Take(3))
{
    Console.WriteLine(line);
}
```
```
{"world":1,"tick":0,"system":"","level":"info","category":"quietmod","message":"Quiet mod ran at tick 0"}
{"world":1,"tick":0,"system":"system9","level":"info","category":"quietmod","message":"Quiet mod ran at tick 1"}
{"world":1,"tick":1,"system":"system9","level":"info","category":"quietmod","message":"Quiet mod ran at tick 2"}
```

### Finding 2 (untested): no test protects the number guard at the end of the log's buffer → T18
`src/Economicon.Core/LineBuffer.cs`, `WriteNumber`: it flushes when fewer than `LongestNumber` (20) bytes are
free. The shipped code is correct. With `LongestNumber = 1` the whole suite stays green (160 tests) and a
number at the boundary is dropped silently, leaving a line that is not a JSON object. The verb crosses the
boundary on every run (`log.jsonl` is 108,500 bytes). Affects outcome 1 ("one JSON object per line").

The adversary's probe (green on `9a96d1e` in 47 ms; red under the mutation at line 1316, `Expected string
length 137 but was 117`):
```csharp
[Test]
public void Write_ManyLinesAcrossTheBufferBoundary_EveryLineIsOneValidJsonObject()
{
    using var output = new MemoryStream();
    var log = new JsonLinesLog(output, world: long.MinValue, LogLevel.Information) { System = "market" };
    var logger = log.CreateLogger("testmod.trade");

    for (var line = 0; line < 4_000; line++)
    {
        log.Tick = long.MinValue + line;
        logger.Write(LogLevel.Information, "{Pad} {Number}", new string('p', line % 200), long.MinValue + line);
    }

    log.Flush();

    var lines = Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
    Assert.That(lines, Has.Length.EqualTo(4_000));
    for (var line = 0; line < lines.Length; line++)
    {
        using var parsed = JsonDocument.Parse(lines[line]);
        Assert.That(parsed.RootElement.GetProperty("world").GetInt64(), Is.EqualTo(long.MinValue), $"line {line}");
        Assert.That(parsed.RootElement.GetProperty("tick").GetInt64(), Is.EqualTo(long.MinValue + line), $"line {line}");
        Assert.That(
            parsed.RootElement.GetProperty("message").GetString(),
            Is.EqualTo($"{new string('p', line % 200)} {long.MinValue + line}"),
            $"line {line}");
    }
}
```

### Finding 5 (design): the benchmark's comment names a thread that does not exist → T18
`benchmarks/Economicon.Benchmarks/DiagLoadBenchmark.cs` says the host's file is "written by a thread of its
own" and so writes to `Stream.Null`. `LineBuffer.Flush` calls the stream's `Write` on the tick's thread, and
the verb hands the log a `FileStream`. Confirmed here by reading the comment. The budget holds either way;
the adversary's three runs of 10,000 ticks with the `FileStream` the verb uses:
```
median 49.9 us, p99 132.0 us, max 475.9 us; 0 B on the tick's thread (log 112,449,179 B)
median 50.0 us, p99 133.0 us, max 630.1 us; 0 B on the tick's thread
median 49.9 us, p99 131.3 us, max 476.6 us; 0 B on the tick's thread
```
A task and not a follow-up because the comment is the stated reason outcome 4's measurement leaves the file
out, and it is false for the verb the goal built. Only the comment changes.

### Follow-ups (true, not reached by the goal's own use; no task)
- Finding 3 (performance): `MetricSampler.HasSeries` scans every series on each instrument created, so
  registering is quadratic: 1,000 series 5.7 ms, 4,000 69.8 ms, 10,000 655.7 ms on one sampler, against
  37.2 ms for 10,000 split over ten samplers. The goal registers 101 series (about 4 ms). Fix when a world
  has thousands of series: an ordinal `HashSet<string>` of names beside `_series`.
- Finding 4 (design): `econ diag` has no error path. An unwritable or occupied `--runs` path, or a run-id
  collision under `FileMode.CreateNew`, ends the process with a stack trace and exit code 127, where design §9
  gives exit code 3 for an engine error; `--runs ""` writes the run folder into the current directory. None of
  the goal's commands, tests or CI steps passes such a path. Fix: catch `IOException` and
  `UnauthorizedAccessException` around `DiagRun.Write`, name the path on standard error, return 3; refuse an
  empty `--runs` with 2.
- Finding 6 (extensibility; agreed): M1's systems on worker threads will need `ChromeTrace.Write` split into
  "the events of one profiler" and the document around them (`tid` is fixed at 1), and a log context that is
  not one mutable `Tick`/`System` pair on a shared object; downsampling older metric data will need more than
  a new writer, because `MetricSampler` keeps one tick ring for every series. Both are M1, M2 or M5 and
  goal.md puts them out.
- Risk 1: `default(Zone).Dispose()` throws `NullReferenceException`; nothing in the engine or tests writes it.
- Risk 2: a meter made with `new Meter(...)` or an `IMeterFactory`, and not through
  `MetricSampler.CreateMeter`, is not sampled and nothing says so; the class's summary states it, and the
  filter by `Meter.Scope` is what lets two samplers share a process.
- Risk 3: the tick budget depends on `TieredCompilationQuickJitForLoops=false` in the host's project. Already
  A7 in questions.md, with the related follow-up from T15 (a game's Release build gets the engine's Debug
  build).

### What held (the adversary's probes, in short)
Two runs byte-identical; eight concurrent `econ diag` processes into one folder give eight ids and identical
logs; the benchmark as committed three times (median 55.0 to 55.9 µs, 99th percentile 140.5 to 148.3 µs,
maximum 500.6 to 752.1 µs, 0 B); 100,000 measured ticks with no drift; 4× and 10× the scenario linear in the
work at 0 B; fifteen mutations killed by the suite; edge inputs to the log, the rings and the metric names;
`trace.json` valid with no partly overlapping events; `TestMod.dll` references only `Economicon.Core` and
the logging and runtime assemblies; the three granted owner files gained lines only; the three decision
records each compare at least two options with sources opened in the session.

### Next
T17, then T18, each with `work-task`; then `finish-goal` again (round 2).

## 2026-12-06: T17, the verb's tick loop sets the log's tick and clears its system

Commits `8207174..598b385` (one code commit, `598b385`). Adversary round 1, finding 1.

### What changed
- `src/Economicon.Cli/DiagRun.cs`: the tick loop in `DiagRun.Write` sets `log.Tick` once per tick and sets
  `log.System = ""` before each workload's part of the tick. The driver now owns the context, as T3's record
  says ("whoever drives the tick sets the tick and the system on it").
- `src/Economicon.Cli/DiagWorkload.cs`: the summary says the run sets the tick and clears the system before a
  workload's part of a tick, and that a workload may set the system to name its own and leaves the tick alone.
- `testmods/TestMod/Workshop.cs`: no longer sets the tick, only its system (`workshop`). `TestModTests`,
  unchanged, now shows that the run supplies a mod's tick.
- `src/Economicon.Cli/DiagLoad.cs`: a comment only. It keeps setting its own tick (decision below).
- No new public member, no owner file touched.

### Red first
`DiagCommandTests.Diag_WithAWorkloadThatSetsNoLogContext_WritesItsLinesWithTheRunningTickAndNoSystem`: a
workload handed to `Program.Run` logs one line per tick under `quietmod` and sets neither field. Before the fix:
```
Values differ at index [1]
Expected: "{"world":1,"tick":1,"system":"","level":"info","category":"qu..."
But was:  "{"world":1,"tick":0,"system":"system9","level":"info","catego..."
```
The reviewer removed each of the two assignments in turn and the test was red for each (`"tick":0` without
the first, `"system":"system9"` without the second).

### Decision: what `system` a workload's line carries when it sets none (T17, 2026-12-06)
**Options:** (a) `""`, the value `JsonLinesLog.System` has before anything sets it
(`src/Economicon.Core/JsonLinesLog.cs:31`): the field is on every line, and empty says what is true, that no
system was named. One assignment in the loop. (b) A name the driver makes up per workload (`mod0`, or a name
added to `DiagWorkload`): a name the engine invents can collide with a real system's, and a name on the
delegate is a new public member with one caller. (c) Leave what the workload before left behind: the bug.
**Sources:** the code (the default above; the adversary's probe output in *Adversary round 1*, finding 1). No
outside source applies.
**Chosen:** (a). Also A10 in questions.md.

### Decision: `DiagLoad` keeps setting its own tick (T17, 2026-12-06)
**Options:** (a) Keep `_log.Tick = tick` in `DiagLoad.RunTick`, with a comment: the benchmark and
`DiagLoadTests` call it with no run around it, and `RunTick_OneTick_WritesAHundredLinesHalfOfThemWithValues`
asserts `"tick":7` from that call alone. In a run the value is the one the loop just set. (b) Remove it and
have the benchmark's two loops and the tests' four call sites set the tick: `DiagLoad` then follows
`DiagWorkload`'s summary to the letter, but existing tests change, which T17's third criterion rules out.
**Chosen:** (a). The benchmark's and the allocation test's code and behaviour are unchanged. The reviewer
noted the same thing as a nit (the summary says a workload leaves the tick alone and the built-in one sets
it) and did not ask for a change; left as it is for the reason in (b).

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 4.2s`. `-Full`: `GREEN in 24.7s` (`tests (all) 21.8s`);
  the reviewer's own run `GREEN in 24.1s`.
- Looked at: `dotnet run --project src/Economicon.Cli -- diag --json` twice (runs `20261206-094523-0f21c9`
  and `20261206-094524-a23bb6`): `log.jsonl` 108,500 bytes, SHA-256 `FF52D5C12BD44F8A...` in both;
  `metrics.json` 7,342 bytes, `2E3011E152BA89F8...` in both; no `\r`. The same sizes and hashes as T15's
  entry, so the built-in load's lines are the same bytes as before the change. The reviewer's two runs gave
  the same hashes.
- Reviewer: PASS on `8207174..598b385`.
- CI on `598b385` was not looked at here; T18's third criterion takes the CI proof on the code after both.

### Follow-ups
- None new. `DiagLoad.RunTick` also closes the tick's metric samples (`_metrics.Sample(tick)`), which is the
  driver's job by the same reading of T3's record; M1's schedule replaces this loop, so it is left.

### Next
T18 with `work-task`; then `finish-goal` again (round 2).

## 2026-12-06: T18, a test for the number guard where the log's buffer ends; the benchmark's comment

Commits `b73fb56..95c4c0c` (`ac63bb8` the test, `95c4c0c` the comment). Adversary round 1, findings 2 and 5.

### What changed
- `tests/Economicon.Core.Tests/JsonLinesLogTests.cs`: two parameterised fast-tier tests, each over the offsets
  65,517 to 65,536 (`[Range]`, 40 cases, 50 ms together):
  - `Write_NumberInAMessageWhereTheBufferEnds_IsWrittenWhole`: one line whose message is padding and then
    `long.MinValue`, so the number starts at the offset. The line is parsed and its tick and message asserted.
  - `Write_TickWhereTheBufferEnds_IsWrittenWhole`: a line of padding, then a line whose tick is
    `long.MinValue` and starts at the offset. Both lines are parsed, the tick and message of each asserted.
  - Each also asserts that the number is found at the offset in the bytes written, so a change to the line's
    format that moved the number off the boundary fails the test instead of leaving it testing nothing.
- `benchmarks/Economicon.Benchmarks/DiagLoadBenchmark.cs`: the summary only. It no longer names a thread of
  its own. It says the lines go to `Stream.Null` so that the times are the engine's code and not a disk's,
  that `LineBuffer.Flush` calls the stream's `Write` on the tick's thread, that `econ diag` gives the log a
  `FileStream`, and that the budget held when measured with that file (the adversary's three runs above).
- No production code, owner file, budget, baseline or measured number changed.

### Why this form and not the adversary's probe
T18 allows "an equivalent that puts `long.MinValue` at each offset from 65,517 to 65,536". The probe writes
4,000 lines of varying length and loops over them in its assertions (`.claude/rules/tests.md`: no loops in a
test body beyond setup); which offsets it reaches follows from its arithmetic. The two tests name the offset
in the case, so a failure says which one, and they reach `WriteNumber` from both of its callers (a value in a
message, `LogValue.WriteTo`; the line's own `world` and `tick`, `JsonLinesLog.BeginLine`).

### Shown to be able to fail
With `private const int LongestNumber = 1;` in `src/Economicon.Core/LineBuffer.cs` (not committed; the
constant is 20 in both commits), `dotnet test tests/Economicon.Core.Tests --filter
"FullyQualifiedName~WhereTheBufferEnds"`: `Failed: 38, Passed: 2, Total: 40`. The two that pass are offset
65,536 of each test: a buffer with nothing free is written out under any value of the constant.
```
Failed Write_NumberInAMessageWhereTheBufferEnds_IsWrittenWhole(65517) [49 ms]
   Assert.That(line.RootElement.GetProperty("message").GetString(), Is.EqualTo(padding + LongestNumber))
Expected string length 65445 but was 65425. Strings differ at index 65425.
Expected: "...ppppppppppppppppppppppppppppppppppppppppp-9223372036854775808"
But was:  "...ppppppppppppppppppppppppppppppppppppppppp"

Failed Write_TickWhereTheBufferEnds_IsWrittenWhole(65517) [4 ms]
 System.Text.Json.JsonReaderException : ',' is an invalid start of a value. LineNumber: 0 | BytePositionInLine: 18.
```
The second is outcome 1's failure itself: with the tick dropped the line is not a JSON object. The reviewer
ran the same mutation and got the same 38 of 40, then restored the file. Back at 20: `Passed: 40`.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 4.3s`. `-Full` on `95c4c0c`: `GREEN in 24.8s`
  (`build 1.5s`, `tests (all) 21.9s`, `guard scan 1.3s`); the reviewer's own run `GREEN in 24.0s`.
- The benchmark, three runs on the owner's PC (Windows 11 10.0.26200, AMD Ryzen 9 9950X3D, Release,
  `dotnet run -c Release --no-build --project benchmarks/Economicon.Benchmarks`, exit code 0 each):
  ```
  median 55.4 us, 99th percentile 141.9 us, maximum 744.4 us; allocated 0 B on the tick's thread, 0 B in the whole process
  median 55.3 us, 99th percentile 143.2 us, maximum 590.6 us; allocated 0 B on the tick's thread, 0 B in the whole process
  median 55.1 us, 99th percentile 142.3 us, maximum 611.5 us; allocated 0 B on the tick's thread, 0 B in the whole process
  ```
  Each `budget: median 200 us, 99th percentile 400 us, maximum 2000 us, 0 B on the tick's thread: met`.
- CI on `95c4c0c`, the task's last commit outside `work/`:
  https://github.com/tgg12321/economicon/actions/runs/47635478762, green on `check (ubuntu-latest)`,
  `check (windows-latest)`, `check (macos-latest)` and `native-aot`.
- Looked at: `dotnet run --project src/Economicon.Cli -- diag --json` twice (runs `20261206-095354-6db747`
  and `20261206-095355-2a720e`): `log.jsonl` 108,500 bytes, SHA-256 `FF52D5C12BD44F8A...` in both;
  `metrics.json` 7,342 bytes, `2E3011E152BA89F8...` in both; no `\r` in either. The same as T15's and T17's
  entries. `trace.json` differs between the two, as it should (859,868 and 859,830 bytes).
- Reviewer: PASS on `b73fb56..95c4c0c`, no findings.

### Decisions
- The `FileStream` variant was not added to the benchmark (T18's note allows it "if it is a few lines"): the
  adversary's three runs are recorded above and the comment points at them; a second scenario in the
  benchmark would be a number nobody's budget names.

### Follow-ups
- None new. Moving the log's file write off the tick's thread stays a follow-up (T18's note); the adversary's
  follow-ups (findings 3, 4, 6 and the three risks) stand as listed.

### Next
All 18 tasks pass. `finish-goal` again (adversary round 2).

## 2026-12-06: Adversary round 2

Before the round: all 18 tasks pass; `pwsh -NoProfile -File scripts/check.ps1 -Full` on `9acf99b`:
`GREEN in 24.1s` (`build 1.0s`, `tests (all) 21.8s`, `guard scan 1.3s`).

**Verdict: FIX FIRST.** The `adversary` agent worked in a worktree of its own, detached at `9acf99b`, and
removed it afterwards (`git worktree list` shows only the main checkout and this one); the goal worktree and
the branch were not touched. Its own check: full gate `GREEN in 24.1s` (an earlier run `25.4s`), three warm
fast gates `4.3s`, `4.1s`, `4.2s`, CI run 47635848080 on `9acf99b` green on all four jobs. Three findings and
three risks. Findings 1 and 3 became one task (T19); finding 2 is a follow-up. The verdict rests on finding 1
alone, a test-only change. No finding needs the owner and none is disputed. The goal was planned with 15
tasks and now has 19.

### Finding 1 (untested): nothing tests that the system is cleared before each workload → T19
`src/Economicon.Cli/DiagRun.cs:57`: T17 put `log.System = ""` inside the `foreach` over the workloads, and
the comment says why ("never the one the workload before it left behind"). Every test hands the verb exactly
one workload, which always runs first after the reset, so clearing once per tick passes them all. A10 in
questions.md names `Diag_WithAWorkloadThatSetsNoLogContext_WritesItsLinesWithTheRunningTickAndNoSystem` as
the test of that choice; it is not one. Confirmed here by reading the loop and A10. Affects outcome 1 (every
line carries `world`, `tick`, `system`) and outcome 5 with goal.md *Moddability* ("its lines carry the same
context fields"). The shipped code is correct.

The surviving mutation (in the adversary's worktree): `dotnet test tests/Economicon.Cli.Tests` gives
`Passed! - Failed: 0, Passed: 34`, and `tests/Economicon.Core.Tests` 135 of 135.
```csharp
log.Tick = tick;
log.System = "";          // hoisted out of the foreach
foreach (var runTick in started)
{
    runTick(tick);
}
```
The adversary's probe (green on `9acf99b`, `Passed: 1`; red under the mutation):
```csharp
[Test]
public void Diag_WithAWorkloadAfterOneThatNamedItsSystem_WritesItsLinesWithNoSystem()
{
    using var runs = RunsFolder.Create();
    using var output = new StringWriter();
    using var error = new StringWriter();

    var exitCode = Program.Run(
        ["diag", "--runs", runs.Path],
        output,
        error,
        new FakeClock(Now),
        static (_, _, log) =>
        {
            var logger = log.CreateLogger("loudmod");
            return _ =>
            {
                log.System = "loud";
                logger.Write(LogLevel.Information, "Loud");
            };
        },
        static (_, _, log) =>
        {
            var logger = log.CreateLogger("quietmod");
            return _ => logger.Write(LogLevel.Information, "Quiet");
        });

    var lines = File.ReadAllLines(Path.Combine(runs.Runs().Single(), "log.jsonl"));
    Assert.That((exitCode, error.ToString()), Is.EqualTo((0, string.Empty)));
    Assert.That(
        lines.Where(line => line.Contains("quietmod", StringComparison.Ordinal)).Take(2),
        Is.EqualTo(ExpectedQuietLines));   // static readonly string[] (CA1861)
}
```
`ExpectedQuietLines`:
```
{"world":1,"tick":0,"system":"","level":"info","category":"quietmod","message":"Quiet"}
{"world":1,"tick":1,"system":"","level":"info","category":"quietmod","message":"Quiet"}
```
Under the mutation: `Expected string length 87 but was 91. Strings differ at index 30. But was:
"{"world":1,"tick":0,"system":"loud",...`.

### Finding 3 (design; agreed): `DiagWorkload`'s summary and the built-in load disagree about the tick → T19
`src/Economicon.Cli/DiagWorkload.cs:11-13` says a workload "leaves the tick alone";
`src/Economicon.Cli/DiagLoad.cs:62` sets `_log.Tick = tick` on the first line of `RunTick` (and closes the
metric samples at its end, the driver's job by the same reading). T17's record kept the assignment so that no
existing test changed. Confirmed here by reading `DiagWorkload.cs`. A task criterion and not a follow-up
because T17's second acceptance made that summary the statement of what a workload may set, it is the
mod-facing contract of outcome 5, and the goal's own built-in workload is the example that contradicts it.
The comment-only form (the summary says a workload may set the tick to the one it was handed) is one
sentence; T19 chooses between that and moving the assignment to `RunTick`'s direct callers, and records why.

### Follow-ups (true, not reached by the goal's own use; no task)
- Finding 2 (design; agreed): when a workload throws, `DiagRun.Write` flushes nothing and writes neither
  other file, so the failed run's folder holds a 0-byte `log.jsonl` and no `metrics.json` or `trace.json`:
  up to 64 KB of lines already written are dropped with the `FileStream`. The adversary's probe (a workload
  that throws at tick 5): `files: log.jsonl`, `log.jsonl bytes: 0`. The built-in load cannot throw and the
  repo's one mod does not. Same place and same change as round 1's finding 4 (no error path, exit code 3):
  `try`/`finally` around the tick loop that flushes the log and writes the other two files, then the catch
  that names the path and returns 3. The adversary says it does not drive the verdict.
- Risk 1 (round 1's risk 2, restated): a meter made with `new Meter(...)` or an `IMeterFactory` is silently
  not sampled. The adversary agrees it stays a risk (filtering by name was rejected in T2's record; a
  listener-wide warning would fire on third-party meters) and places the loud boundary at the mod loader
  handing each pack its sampler (M6).
- Risk 2 (T18's follow-up, restated): the log's file write runs on the tick's thread, about every six
  `diag-load` ticks. Measured maximum 476 to 630 µs on an idle NVMe, inside the 2 ms budget; a slow or
  contended disk is not bounded. Moving the write off the tick stays a follow-up.
- Risk 3 (A7, round 1's risk 3, restated): the 2 ms maximum rests on
  `TieredCompilationQuickJitForLoops=false` in each host's project; only `econ` and the benchmark have it. A
  game's host needs the line, or `quality/Economicon.props` does (the owner's file). The adversary says this
  is worth the owner's attention now and not in M1: the summary puts it first among the follow-ups, beside
  A7. Not parked as a `Q`: no *Done when* item waits on it and A7 already states the choice and what
  changing it costs.

### Round 1's follow-ups, judged again
The adversary agrees findings 3 (quadratic `HasSeries`) and 6 (per-thread `tid`, the one mutable
`Tick`/`System` pair, downsampling) are correctly not tasks: no *Done when* item depends on either. Finding 4
is not a *Done when* gap; finding 2 above is the part of it to fix in the same change. Risks 1 to 3 stand.

### What held (the adversary's probes, in short)
T18's mutation again (`LongestNumber = 1`: 38 of 40 red, the same two survivors); T17 again (`Workshop` sets
no tick, `TestModTests` still asserts ticks 0 to 9; `log.jsonl` 108,500 bytes `ff52d5c12bd44f8a...`,
`metrics.json` 7,342 bytes `2e3011e152ba89f8...`, T15's hashes); twenty further mutations killed (two
survivors are equivalent mutants, `<` against `<=` where both branches give the same value); eight
concurrent in-process runs into one folder, all logs and metric files identical; five out-of-process runs
identical, one with `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1`; `trace.json` 10,000 complete events in order
with no partial overlap; the benchmark three times (median 54.8 to 55.4 µs, 99th percentile 139.8 to
142.6 µs, maximum 468.1 to 480.9 µs, 0 B), 200,000 ticks with no drift (median 54.7 µs, maximum 514.1 µs),
ten times the work per tick linear (median 545.0 µs, 0 B); outcome 8 on the head (the game repo's full gate
against this engine `GREEN in 3.3s`, its checkout clean before and after); the three granted owner files
gained lines only (`ci.yml` +12, `quality/Packages.props` +2, `PublicAPI.Unshipped.txt` +57); every
mechanism has a decision record and no game-design decision was made; `--runs` with no value exits 2, and
names with quotes, backslashes and control characters still give one JSON object per line.

### Next
T19 with `work-task`; then `finish-goal` again (round 3, the last).

## 2026-12-06: T19, a test for clearing the system before each workload; `DiagWorkload`'s summary and the tick

Commits `b6c8c60..8cd555e` (`0a6c6ec` the test, `4686484` and `8cd555e` the summary and A10). Adversary round
2, findings 1 and 3.

### What changed
- `tests/Economicon.Cli.Tests/DiagCommandTests.cs`: a new fast-tier test,
  `Diag_WithAWorkloadAfterOneThatNamedItsSystem_WritesItsLinesWithTheRunningTickAndNoSystem`. `Program.Run`
  gets two workloads: `loudmod` sets `JsonLinesLog.System = "loud"` and logs a line each tick; `quietmod` logs
  a line each tick and sets nothing. It asserts that `loudmod`'s ten lines carry `"system":"loud"` (so the
  premise cannot hold with nothing named) and that `quietmod`'s ten lines are exactly
  `{"world":1,"tick":<n>,"system":"","level":"info","category":"quietmod","message":"Ran in tick <n>"}` for
  ticks 0 to 9. The quiet workload and its expected lines became shared members (`QuietMod`, `QuietModLines`)
  that T17's test uses too; T17's test expects the same lines as before.
- `src/Economicon.Cli/DiagWorkload.cs`: the summary only (decision below).
- `work/m0-diagnostics/questions.md`: A10 names both tests and what each protects.
- No production code, public member, owner file, assertion, budget or baseline changed. The benchmark's code
  is unchanged, so it was not run again.

### Shown to be able to fail (acceptance 1)
With `log.System = "";` moved out of the `foreach` in `DiagRun.Write`, to the line after `log.Tick = tick;`
(not committed; restored with `git checkout -- src/Economicon.Cli/DiagRun.cs`), `dotnet test
tests/Economicon.Cli.Tests`: `Failed: 1, Passed: 34, Total: 35`.
```
Failed Diag_WithAWorkloadAfterOneThatNamedItsSystem_WritesItsLinesWithTheRunningTickAndNoSystem [31 ms]
   Assert.That(lines.Where(line => line.Contains("quietmod", StringComparison.Ordinal)), Is.EqualTo(QuietModLines))
Values differ at index [0]
Expected string length 95 but was 99. Strings differ at index 30.
Expected: "{"world":1,"tick":0,"system":"","level":"info","category":"qu..."
But was:  "{"world":1,"tick":0,"system":"loud","level":"info","category"..."
```
T17's test stays green under that mutation, which is the adversary's finding. The reviewer ran the same
mutation and got the same 1 of 35, then restored the file. With the assignment back in the loop: 35 of 35.

### Decision: how `DiagWorkload`'s summary and `DiagLoad.RunTick` come to agree about the tick (T19, 2026-12-06)
**Options:** (a) Comment only: the summary says a workload may set the tick only to the one it was handed,
which changes nothing in a run, and that the built-in load sets it because the benchmark and its tests call
it with no run around it. `DiagLoad.RunTick` is untouched. (b) `DiagLoad.RunTick` stops setting the tick and
its direct callers set it: the benchmark's two loops (`DiagLoadBenchmark.cs:31,39`) and four call sites in
`DiagLoadTests`. That puts a statement into the benchmark's timed loop (three runs to take again) and changes
four tests' setup, and `RunTick` would still end with `_metrics.Sample(tick)`, the driver's job by the same
reading (T17's follow-up), so the built-in load would be half moved and still not the pure example.
**Sources:** the code (the call sites above; `DiagRun.Write` hands each workload the tick it just set, so the
assignment in `DiagLoad.RunTick` writes the value already there). No outside source applies.
**Chosen:** (a). The summary now states what the code does, in the place T17 made the contract; nothing
measured moves. M1's schedule replaces both the loop and `DiagLoad`'s own driving of a tick.

### Evidence
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 4.4s`. `-Full` on `8cd555e`: `GREEN in 24.7s`
  (`build 1.5s`, `tests (all) 21.9s`, `guard scan 1.3s`); on `4686484` `GREEN in 24.6s`, the reviewer's own
  run `GREEN in 24.9s`.
- Looked at: `dotnet run --project src/Economicon.Cli -- diag --json` twice (runs `20261206-102041-399332`
  and `20261206-102043-178852`): `log.jsonl` 108,500 bytes, SHA-256 `FF52D5C12BD44F8A...` in both;
  `metrics.json` 7,342 bytes, `2E3011E152BA89F8...` in both; no `\r` in either: T15's values. `trace.json`
  differs between the two (859,689 and 859,888 bytes). The log's first and last lines read as before
  (`"tick":0,"system":"system0"` ... `"tick":9,"system":"system9"`). The reviewer's two runs gave the same
  hashes.
- CI on `8cd555e`, the task's last commit outside `work/`:
  https://github.com/tgg12321/economicon/actions/runs/47638245498, green on `check (ubuntu-latest)`,
  `check (windows-latest)`, `check (macos-latest)` and `native-aot`. (`4686484`, run 47637935181: green on
  the same four.)
- Reviewer: PASS on `b6c8c60..4686484`, two optional wording nits (the summary's sentence split in two; A10's
  "that test's" now "those tests'"). Both taken in `8cd555e`, which changes a comment and `questions.md` only
  and was not sent back for a second review.

### Follow-ups
- None new. Round 2's follow-ups stand as listed (finding 2 with round 1's finding 4; risks 1 to 3, risk 3
  first for the owner).

### Next
All 19 tasks pass. `finish-goal` again (adversary round 3, the last).

## 2026-12-06: Adversary round 3

Before the round: all 19 tasks pass; `pwsh -NoProfile -File scripts/check.ps1 -Full` on `9b2794e`:
`GREEN in 24.3s` (`build 1.0s`, `tests (all) 22.0s`, `guard scan 1.3s`).

**Verdict: SHIP.** No finding: the adversary could not show a *Done when* item unmet, and no probe or
mutation showed behaviour that is wrong for an input the goal's own use reaches. Three risks, all follow-ups;
no task added, nothing for the owner to settle, nothing disputed. The `adversary` agent worked in a worktree
of its own, detached at `9b2794e`, and removed it afterwards. Checked here after its report:
`git worktree list` shows only the main checkout and this one, `git status` here and
`git -C ../tradegame-game status --porcelain` print nothing, and CI run
https://github.com/tgg12321/economicon/actions/runs/47638544878 on `9b2794e` is `success`. Its own check:
full gate `GREEN in 25.4s` (`build 1.9s`, `tests (all) 22.3s`, `guard scan 1.3s`), three warm fast gates
`5.2s`, `4.1s`, `4.1s`. The goal was planned with 15 tasks and ends with 19.

### Follow-ups (true, not reached by the goal's own use; no task)
- Risk 1: half the built-in load's zones measure as zero. In a real `econ diag` run 5,061 of 10,000 complete
  events have `dur: 0`: a `diag-load` step is shorter than the host clock's 100 ns step on this PC
  (`TimestampFrequency` 10,000,000). Nothing in goal.md is broken (the trace carries the times the host's
  clock gives), but a modder who profiles short zones sees zeros, and M1's per-system zones are where it
  first matters. The adversary suggests a sentence in the zone API's summary, not code.
- Risk 2: the tick budget is per world and does not add up across worlds. Eight `diag-load` worlds at once in
  one process, a thread each (the adversary's probe, Release): median 86.9 to 105.3 µs, 99th percentile 598
  to 630 µs, maximum 1.36 to 1.99 ms, 0 B on every tick thread, wall 1.18 s against 0.73 s for one world. So
  nothing is bound by shared state, but the 400 µs and 2 ms are spent at eight worlds on an idle 16-core PC.
  The goal's scenario is one world: a budget question for M1. (It also repeats round 2's risk 3, A7: the
  2 ms maximum rests on `TieredCompilationQuickJitForLoops=false`, which only `econ` and the benchmark have.)
- Risk 3: two mutations survive, both unreached or equal at the sizes used.
  (a) `FileMode.CreateNew` to `FileMode.Create` in `DiagRun.CreateFile` leaves all 181 fast tests green
  (Core 135, Benchmarks 11, Cli 35), so the comment's "a run never writes over another run's file, whatever
  the id" has no test. It needs a run-id collision in the same second (1 in 16.7 million), and what happens
  then is round 1's finding 4 (no error path), already a follow-up.
  (b) Dropping the `+ 99` from `DiagLoadCost.AtPercent`'s nearest-rank rounding also leaves all 181 green:
  the two formulas agree whenever `length * percent` is a multiple of 100, which the test (200 samples) and
  the benchmark (10,000) both are. A one-line test with a sample count that is not would pin it.

### What held (the adversary's probes, in short)
- Outcomes 1 and 2 as the owner will check them: `dotnet run -c Release --project src/Economicon.Cli -- diag
  --json` twice, exit 0, one JSON object each; `log.jsonl` 1,000 lines, each one object with `world`, `tick`,
  `system`, `level`, `message`, ticks 0 to 9, ten systems; `metrics.json` ticks 0 to 9 and 100 series;
  `trace.json` 10,000 complete events. `log.jsonl` 108,500 bytes `ff52d5c12bd44f8a...` and `metrics.json`
  7,342 bytes `2e3011e152ba89f8...` in both runs (T15's hashes), no `\r`; `trace.json` differed (857,794 and
  857,928 bytes). The trace parsed with exact decimals: no overlapping or badly nested events.
- Outcome 4, three fresh runs: median 54.7, 54.8, 54.8 µs; 99th percentile 140.3, 140.3, 140.0 µs; maximum
  614.9, 630.3, 651.9 µs; 0 B on the tick's thread and in the process; exit 0 each.
- Outcome 8 again: slow tier 22.3 s against the 17.5 s baseline; `../tradegame-game` with `EngineRoot` at the
  adversary's worktree `GREEN in 2.6s`, its checkout clean before and after; CI green on the head.
- The log's escape path allocates nothing (10,000 calls with `\u0007` in the message, 10,000 with it in
  `JsonLinesLog.System`: 0 bytes each). A 4-byte character and `\u0007\"\\` at each offset from 65,530 to
  65,536 still give one JSON object per line (16 cases), so T18's guard holds beyond numbers.
- Two of the records' measurements taken again and found the same: a `[LoggerMessage]` method with an `int`
  and a `string` on a `JsonLinesLogger` allocates 72 B a call in Release (Q1: the typed call is needed), and
  100 observable counters read once a tick allocate 7,200 B a tick (T2's reason for rejecting the pull
  option).
- Nine mutations, eight killed; Core's edge cases (`LogLevel.None`, bad metric names, bad templates, lone
  surrogates, tags on a counter, overflow of a counter's sum) are already held by tests it could not break.
- T17 and T19 closed what they claimed: round 2's surviving mutation is now red, `DiagWorkload`'s summary and
  `DiagLoad.RunTick` agree, A10 names both tests.
- Owner files against the grants: `ci.yml` +12, `quality/Packages.props` +2, `PublicAPI.Unshipped.txt` +57,
  additions only (confirmed here with `git diff --numstat main...HEAD`); no other protected path changed;
  goal.md has one commit. Tier L: Core names `TimeProvider` only as `Profiler`'s parameter. The design doc
  on `main` (`af54c4b`) carries the owner's amendment for the typed log call.
- Moddability: a workload with its own series, category and zone through Core's public API alone reaches all
  three files with the same context fields; `TestMod.dll` references only Core, the logging and metrics
  libraries and `System.Runtime`. That a mod takes part only through `Program.Run` and not the shipped
  `econ diag` is T13's accepted limit until M6.

### Next
The summary and the pull request.
