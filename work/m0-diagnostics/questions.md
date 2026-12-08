# Questions for the owner

## A1 (plan, 2026-12-05): The quick memory test runs fewer ticks; the full speed test covers the rest
**Question:** goal.md asks for a fast-tier test that shows zero bytes per tick of `diag-load` after its warm-up
ticks. The scenario is 10,000 ticks after 100 warm-up ticks, and a fast test must finish in 1 s in a Debug
build. How many ticks does the fast-tier test run?
**Options:** (a) The fast-tier test runs the full per-tick shape (1,000 zones, 1,000 metric values across 100
series, 100 log lines) for 100 warm-up ticks and then as many measured ticks as fit the 1 s limit, and the
benchmark's full 10,000-tick run also reports bytes allocated, which must be zero. (b) All 10,000 ticks in the
fast tier: at the budgeted 200 µs a tick that is 2 s in Release and more in Debug, over the limit `check.ps1`
enforces. (c) Only in the slow tier: goal.md says fast tier. No measurement yet; the tick count is set in T7
from what a Debug tick costs.
**Chosen:** (a), in T7 and T8. Allocation per tick is exact and does not depend on how many ticks are run;
anything that only shows up late (a buffer that grows) is caught by the benchmark's full run.
**To change it later:** One constant in the fast-tier test, or its category.

## A2 (plan, 2026-12-05): Speed numbers and outside checks are proven by recorded runs, not tests
**Question:** Four things in *Done when* cannot be proven by a test in the suite: the benchmark's numbers on the
owner's PC, `tradegame-game`'s gate (a sibling repo CI does not have), CI green on the goal branch, and the 6 s
fast gate. What counts as proof?
**Options:** (a) Run the goal's commands and record their output, the machine and the CI run URL in
progress.md (T6, T8, T14, T15), as `m0-build-guarantees` did (its A2). (b) Tests that reach into the sibling
repo, call GitHub or assert times on any machine: they fail on CI runners and for anyone without that
checkout, and a time asserted on a shared runner flakes.
**Chosen:** (a). The owner can repeat each from goal.md's *How the owner will check it*.
**To change it later:** Nothing to redo.

## A3 (plan, 2026-12-05): Throwaway experiments keep only their notes and numbers, not their code
**Question:** goal.md asks for the research spike and the implementation of each mechanism as separate tasks.
What does a spike leave in the repo?
**Options:** (a) Its decision record and measurements in progress.md; the prototype is throwaway code under
git-ignored `tmp/t<n>/` and is not committed (T3 may add the chosen package's one version line to
`quality/Packages.props`, which goal.md grants). (b) Commit the prototypes as benchmarks or tests: code nobody
asked for, kept green from then on, and each mechanism's own allocation test and the `diag-load` benchmark
replace them within a few tasks.
**Chosen:** (a). The numbers that last come from T4 to T8.
**To change it later:** Nothing to redo; a prototype can be re-created from its record.

## Q1 (T3, 2026-12-05): How should logging avoid using memory while the game runs?
**Decision:** How should logging avoid using new memory while the game runs?
**Why it matters:** The standard logging tool uses a little memory whenever a line carries a number. New memory while the game runs causes stutters, so the tool, the rule or the plan had to give.
**Choices:**
- **Our own fast log call** (recommended): About 60 lines of extra code and no new memory in any build; modders use it in code that runs every tick.
- **Build our own code generator now**: Keeps the original plan exactly, but pulls several hundred lines of later work into this job.
- **Adopt an outside logging library**: Brings four more packages and its own way of writing files, and was never measured here.
- **Accept some memory use**: A small cost per log line, so the rule that nothing uses new memory while the game runs is loosened.
**Recommendation:** The only measured choice that keeps new memory at exactly zero in every build, with no new package. A later code generator can write these calls automatically.
**Question:** A log method written by the logging package's source generator cannot hand an integer (any
value-type parameter) to a sink without allocating, in any build; in a Debug build, which the fast gate
tests, it cannot hand over any parameter without allocating. goal.md decides "source-generated log methods"
(design section 9: "so no allocation") and asks for fast-tier tests that show zero bytes per log call, for a
message with an integer and a string among them, and per `diag-load` tick. The two cannot both hold. Which
gives way?
**Context:** Measured in T3 (progress.md, *T3*, the table "Bytes allocated per log call"; bytes per call,
message without parameters / with an integer and a string / with one string):
- generated method, sink calls the formatter: 0 / 80 / 48 in every build (the message string);
- generated method, sink reads the values as key-value pairs with the state cast at each use (the cheapest
  way to read them): 0 / 24 / 0 in optimised code (JIT and
  NativeAOT; 24 is the boxed integer), 48 / 184 / 96 in a Debug build, and in a Release build until the JIT
  has optimised the sink;
- a typed call that writes the values straight into the sink's buffer: 0 / 0 in every build, at the same
  speed (6 µs per 100 lines).

The cause is in the package, not in the sink: the generated method passes `ILogger.Log` a private struct
(`LogValues<int, string>`, `LoggerMessage.cs:552` in `release/10.0`) whose only ways out are `ToString()` (a
new string, `LogValuesFormatter.cs:195`) and an indexer that returns each value as `object`
(`LoggerMessage.cs:567`); the generated code is in `tmp/t3/sources/generated-LoggerMessage.g.cs:20`. The
docs' "eliminates boxing" is true at the call site only. In `diag-load` with 50 parameterised lines a tick
the formatter path allocates 4 KB a tick (a gen0 collection about every 10,000 ticks) and the key-value path
1.2 KB a tick in optimised code. Blocked: T6 (its allocation test for a message with an integer and a
string) and T7 (zero bytes per tick with parameterised lines); T8 and T11 to T15 depend on them. T4, T5, T9
and T10 do not and go on.
**Options:**
1. **(recommended) The engine's logger offers typed log calls beside `ILogger`.** The sink's loggers
   implement `ILogger`, so the package's generated methods and any library work through it: free without
   parameters, one string per call with them. For messages with parameters on a tick path, engine and mod
   code call a typed method on the same logger (a template and its values, written straight into the line;
   the exact shape is T6's). Zero bytes in Debug, Release and NativeAOT, the same line bytes, about 60 lines
   in the prototype. The allocation tests then cover a generated method without parameters and a typed call
   with an integer and a string, and `diag-load` uses both. Cost: two ways to log, and a mod author has to
   know which one a hot path needs; design section 9's sentence and this goal's "source-generated log
   methods" would be read as "the logging API, generated methods where they are free". A generator of our
   own (M1, `Economicon.Analyzers`) can later write the typed calls from attributed partial methods, so call
   sites become generated again without the sink changing.
2. **Write that generator now**, in this goal: attributed partial methods that compile to the typed call.
   Keeps "source-generated" to the letter. It brings the generator project forward from M1 (out of scope
   here), is several hundred lines with its tests, and needs a boundary on parameter types.
3. **Adopt ZLogger** (2.6.2, MIT): its own generator and interpolated-string calls avoid the boxing. It
   depends on `Microsoft.Extensions.Logging`, `System.IO.Hashing`, `System.Threading.Channels` and
   `Utf8StringInterpolation`, brings its own writer pipeline where design section 9 says "our own sinks", and
   was not measured here (whether it reaches zero bytes in a Debug build, and under NativeAOT, is unknown).
4. **Accept the allocation** for generated methods with parameters. At best (the key-value path) that is 24
   bytes per value-type parameter in optimised code, 1.2 KB a tick in `diag-load`, and nothing for string
   parameters; but a Debug build then allocates for every message, fixed ones included (48 to 184 bytes), so
   the allocation tests could not stay exact in the fast tier. Through the formatter it is 48 to 80 bytes a
   call in every build and fixed messages stay free. Either way the *Done when* item and the performance
   rule (nothing allocates per tick) are loosened.
5. **Only fixed messages and string parameters on tick paths, and the allocation tests for logging run in
   Release only** (slow tier or the full gate): zero bytes with the package's generated methods on the
   key-value path in optimised code. A line can then carry a number only as a string its caller already
   holds, and the fast gate no longer shows the zero. The zero rests on the JIT's and the NativeAOT
   compiler's escape analysis removing a box, not on anything the logging API promises; the Release test
   would be the only guard if a runtime update changed it.
**Answer:** Option 1, decided on 2026-12-05 by the orchestrating Claude session under the owner's delegation, and confirmed by the owner on 2026-12-06 ("Sure lets go with your recommendation for now"), with the generator that writes the typed calls planned for M1 (design section 9 on `main`, commit `af54c4b`). The engine's loggers implement `ILogger`, so the package's generated methods work and are used where T3 measured them free (messages without parameters); a message with parameters on a tick path uses a typed call on the same logger that writes its values straight into the line. Reasons: it is the only measured option that keeps zero bytes exact in Debug, Release and NativeAOT; it adds no package and no project; options 4 and 5 loosen a *Done when* item, option 2 brings M1's generator project into this goal, option 3 is unmeasured and brings four packages and its own writer pipeline. goal.md's "source-generated log methods" and design section 9's "(source-generated log methods, so no allocation)" are read as "the logging API, generated methods where they are free"; the design doc's sentence is the owner's to amend. The allocation tests cover a generated method without parameters and a typed call with an integer and a string, and `diag-load` uses both. Keep the typed call small (T3's prototype was about 60 lines) and give it a boundary: the parameter types it takes are listed, anything else fails with a clear message and a test. To reverse: remove the typed call and its call sites; the sink and the `ILogger` path do not change. Follow-up for M1: a generator in `Economicon.Analyzers` can write the typed calls from attributed partial methods.

## A4 (T5, 2026-12-05): A measurement added mid-run reads zero for the moments before it existed
**Question:** T2's record left open where a series starts when its instrument is created after sampling began
(a mod that makes a counter on tick 500). What does the series hold for the ticks before it existed?
**Options:** (a) Zero for every earlier tick still in the ring. It follows from what T2 already defined: a
counter's sample is 0 when nothing was added in the tick, and a gauge's is 0 until its first record. Every
series then has one sample for every tick held, so the ticks stay stored once per sampler and the metric file
(T10) is a rectangle. Costs nothing: the new series' ring is zeros. (b) The series remembers its first tick and
has no sample before it: a reader can tell "did not exist" from "was 0", but every series then carries its own
start, readers and the file writer handle series of different lengths, and nothing in this goal reads the
difference. (c) Refuse instruments once sampling has begun: a mod could then only register metrics before the
first tick, which the goal does not say.
**Chosen:** (a). Tested by `Sample_SeriesMadeAfterSamplingBegan_HasZeroForTheTicksBeforeIt`.
**To change it later:** For (b), a first-tick field per series in `MetricSampler`, a way to read it, and the
writer of T10; the instruments and the recording path do not change.

## A5 (T6, 2026-12-05): Errors handed to the log are written out in full on the same line
**Question:** `ILogger.Log` hands the sink an exception beside the message, and the package's generated
methods do not put it in the message. goal.md lists the fields of a line (`world`, `tick`, `system`, a level,
a message) and says nothing of exceptions. What does a line do with one?
**Options:** (a) Write it as a further field, `"exception":"<Exception.ToString()>"`, after the message: a few
lines of code, nothing lost; a thrown exception's stack trace differs between JIT and NativeAOT, so a run
that logs one is not byte-identical between the two (nothing in this goal logs one). (b) Write only the type
and the message: identical everywhere, but inner exceptions and the trace are lost when they are wanted most.
(c) Drop it, as T3's prototype did: the log then hides the cause of every logged failure. (d) Throw: a logger
that throws while a failure is being logged hides the failure.
**Chosen:** (a). Tested by `Log_WithAnException_WritesItAfterTheMessage`.
**To change it later:** Five lines in `JsonLinesLog.WriteLine` and that test's expected line.

## A6 (T8, 2026-12-06): The speed test is a small program of our own, not an outside tool
**Question:** `.claude/rules/performance.md` says "Until `econ bench` exists, use a BenchmarkDotNet benchmark
or a `[Category("Slow")]` timing test, and say which", and goal.md leaves the choice between those two to the
agents. Neither can report what the goal asks of the `diag-load` benchmark. What form does it take?
**Options:** (a) BenchmarkDotNet, one iteration a tick: measured here, it counts the bytes of one extra tick
and not of the 10,000 measured ones, times a tick 20% to 25% slower than a plain loop, and has no 99th
percentile per launch. (b) A slow-tier test: it runs in the test host beside the other fixtures, not in the
new process the scenario states, and a time asserted there fails by chance on CI runners. (c) A small
program of our own in its own project (`benchmarks/Economicon.Benchmarks`, about 100 lines): a new process
per run, `Stopwatch` around each tick, both allocation counters around the measured ticks, exit code 1 over
budget. The evidence is in progress.md (*T8*, "Decision: the benchmark's form").
**Chosen:** (c). It keeps the rule's intent (a benchmark in a separate project, never in the test suite, with
median, 99th percentile and maximum) and is the only one that reports the bytes over the measured ticks.
**To change it later:** For (a), replace `DiagLoadBenchmark.Run` and `Program` with a BenchmarkDotNet class
and config (`tmp/t8/BdnLook` was 80 lines; the package is already approved) and accept its numbers as they
are; `DiagLoadCost` can stay. `econ bench` (M1) replaces either.

## A7 (T8, 2026-12-06): The engine's tools turn off a compile setting that caused 6 to 8 ms stutters
**Question:** A new process's worst `diag-load` tick took 6 to 8 ms against the 2 ms budget, because the JIT
compiled the tick's loop a second time on the tick's own thread (on-stack replacement, after tiered PGO put
its instrumented version in). Which runtime setting does the engine's host run with?
**Options:** (a) Quick JIT for loops off (`<TieredCompilationQuickJitForLoops>false` in the host's project):
maximum 0.5 to 1.0 ms in 20 of 20 runs; a warm tick is 56 µs against 51.5 (methods that loop take no part
in PGO) and `econ info` starts 10 ms later (108.5 ms against 98.9). (b) Tiered PGO off: maximum 0.5 to
0.7 ms, a tick 59 µs, PGO lost everywhere. (c) Tiered compilation off: maximum 0.4 ms, a tick 60 µs, the
slowest start. (d) Leave the settings and ask the owner to judge the budget on a warm process only or to
raise the maximum: both change his number. Measurements and sources in progress.md (*T8*, "Decision: what
removes the 6 to 8 ms tick").
**Chosen:** (a), in `src/Economicon.Cli/Economicon.Cli.csproj` (and the benchmark's project, held equal by a
test). Only `econ` is covered: a game's own program needs the same line, which is not decided here.
**To change it later:** One line in each of the two projects and the test
`Econ_CompilesAMethodThatLoopsOnce_WhenItIsFirstCalled`; the benchmark then says whether the budget still
holds. To give every program on the engine the setting, the line would go into `quality/Economicon.props`
(the owner's file).

## A8 (T15, 2026-12-06): The final check waited for the last fix and was taken again after it
**Question:** T15 (the final proof) asks for CI green on the branch's latest commit. Everything else in it
was proven, and CI was green on `0616734`, but the run on T15's own commit (`a26e01e`, a change to
progress.md only) was red on `check (macos-latest)` with T16's intermittent allocation failure
(`Expected: 0 But was: 12360`). T16 was appended after T15, and its note allows either order ("If T15 has
passed before this task, its CI proof is taken again on this task's last commit"). Does T15 pass now?
**Options:** (a) T15 does not pass and depends on T16: the final proof is taken once, after the last code
change, and no task is marked passed with a criterion that failed. Cost: T15's commands are run again after
T16 (minutes). (b) Mark T15 passed on the green run of `0616734` and let T16 retake the CI proof (the
reviewer's proposal, and what T16's note foresaw): T15 would be passed with its latest commit red, and if
T16 changes a mechanism the recorded gate times, benchmark runs and `tradegame-game` gate would be those of
the code before it. (c) Re-run the red job, or push again, until a run is green: that is a retry around the
very failure T16 is there to remove.
**Chosen:** (a). `plan.json`: `T16` added to T15's `depends`; nothing else in T15 changed.
**To change it later:** Remove `T16` from T15's `depends` and set `passes` on the evidence in progress.md
(*T15*).

## A9 (T16, 2026-12-06): Memory tests run alone, with background cleanup off, so they stay exact
**Question:** The fast-tier allocation tests failed now and then on bytes the tested code did not allocate:
a table the runtime shares between threads (12,360 bytes, charged to whichever thread is calling when other
threads' calls fill it), and its byte counter rising by up to 8 KB when a background collection ends its
mark phase. goal.md asks for exact zero in the fast tier and says the tests "measure directly". How are the
tests kept exact in a host that runs other fixtures beside them?
**Options:** (a) The fixtures that measure allocation are `[NonParallelizable]`, and the test projects that
hold them switch background collection off (`ConcurrentGarbageCollection`), with a test in each that the
host started that way. Measured: 0 of 60 fast-tier runs red with scratch fixtures beside that made 15 of 60
red before, and 0 of 40,000 passes of a harness that read wrong in 8% of them. (b) A forced collection
before each measurement: `GC.Collect` is banned. (c) Measure on a new thread: tried, wrong on macOS, where
a thread allocates as it starts. (d) A tolerance, a retry, the slow tier: each weakens the check, and that
is the owner's. The evidence is in progress.md (*T16*, "Decision: how the allocation tests are kept exact").
The `diag-load` test's measured ticks went from 400 to 100 under A1, for the 1.0 to 1.2 s it took on CI.
**Chosen:** (a). The assertions and the way the bytes are read are unchanged.
**To change it later:** Remove the attribute from five fixtures, the property from three test project
files and the three `TestHostTests`; `DiagLoadTests.MeasuredTicks` is one constant. If the setting moves to
`quality/Economicon.Tests.props` (the owner's file), the three project lines go and the tests stay.

## A10 (T17, 2026-12-06): Log lines written outside any part of the game leave that field empty
**Question:** In a run of `econ diag` the tick loop now sets the log's tick before each workload. What
`system` does a line carry when the workload that wrote it named none?
**Options:** (a) `""`, the value `JsonLinesLog.System` starts with: the field is there and says no system was
named. (b) A name the driver invents per workload, or a name added to `DiagWorkload`: an invented name can
collide with a real system's, and the second is a new public member. (c) What the workload before left
behind, which was the bug (adversary round 1, finding 1).
**Chosen:** (a). Tested by
`Diag_WithAWorkloadThatSetsNoLogContext_WritesItsLinesWithTheRunningTickAndNoSystem` (a workload that runs
first in the tick gets no system left over from the tick before) and
`Diag_WithAWorkloadAfterOneThatNamedItsSystem_WritesItsLinesWithTheRunningTickAndNoSystem` (the system is
cleared before each workload, not once per tick; added in T19).
**To change it later:** One line in `DiagRun.Write` and those tests' expected lines.
