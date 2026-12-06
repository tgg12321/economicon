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
