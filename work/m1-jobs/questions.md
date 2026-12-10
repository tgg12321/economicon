# Questions for the owner

## A1 (plan, 2026-12-09): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the speed numbers and the
committed baselines on the owner's PC, `diag-load` against its stored baseline, the gate in
`../tradegame-game`, and CI green on the goal branch. What counts as proof?
**Options:** (a) Run the command and record its output, the machine, the processors allowed and what else was
running in progress.md (T1, T4 to T7, T9, T10), as `m1-rng-ids` and `m1-fixed-math` did (their A1). (b) Tests
that assert a real time or reach into the sibling repo: they fail on CI runners and on a busy PC, and the epic
says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-09): The spike keeps its notes and numbers; its throwaway code is not kept
**Question:** goal.md asks for a spike before the public scheduler. What does it leave in the repo?
**Options:** (a) Its decision records and measurements in progress.md; the prototype is throwaway code under
git-ignored `tmp/t1/`, not committed, as in `m1-rng-ids` (its A2) and `m1-fixed-math`. (b) Commit the
prototype: code nobody asked for, kept green from then on and replaced one task later by the real scheduler.
**Chosen:** (a).
**To change it later:** Nothing to redo; the prototype can be rebuilt from its record.

## A3 (plan, 2026-12-09): Tasks waiting on other lanes are planned unblocked and check main when they start
**Question:** T8 to T10 need other children on `main`, and none is there today. Are they marked blocked now?
**Options:** (a) Leave `blocked_by` empty and put them last by `depends`; each starts by merging `origin/main`
and marks itself blocked with "waits on `<child>` reaching main" only if the child is still missing, which is
the rule goal.md states (*Waiting on other lanes*). A later session that finds such a mark fetches and clears
it once the child has landed. (b) Mark them blocked at planning: by the time T1 to T7 pass the children may
have landed, and nothing but an owner's answer clears a `blocked_by` in the normal flow, so the goal could sit
stuck on a wait that is already over.
**Chosen:** (a).
**To change it later:** Nothing to redo; it is one field in plan.json.

## A4 (plan, 2026-12-09): The final gate is confirmed at finish; only its two extra parts sit in a task
**Question:** The *Gates* item asks for the full check here, the full check in `../tradegame-game`, CI on the
goal branch and a clean build under the six determinism rules. Which of these is a task?
**Options:** (a) The full check here and CI are confirmed once by `finish-goal`, as the planning rule says (no
task that only re-runs gates); the two parts `finish-goal` does not cover, the sibling game repo's check and
the six-rules build after `m1-determinism-analyzers` lands, are acceptance criteria of the last task, T10.
(b) A gate-only task at the end: a whole session that builds nothing.
**Chosen:** (a).
**To change it later:** Nothing to redo.

## A5 (T1, 2026-12-09): One thread means the calling thread does all the work; more threads add helpers
**Question:** Does the thread that submits parallel work run part of it, and what does a scheduler's thread
count count?
**Options:** (a) The count includes the calling thread: N threads make N - 1 workers, and with 1 there is no
worker and no hand-off (measured: no cost over a plain loop). A caller always advances its own job. With
several callers on one pool, running threads can number callers + N - 1. (b) N workers and the caller only
waits: exactly N busy threads, but 1 thread pays a hand-off on every call (draw 3437 to 3472 us against 3297)
and a caller depends on the workers for any progress. Numbers in progress.md, T1.
**Chosen:** (a). `econ`'s default of cores - 1 then counts the sim thread and its workers together.
**To change it later:** The scheduler's constructor, its wait for completion, the trace's thread numbering
(T5) and the pool-sharing record (T3); callers' code would not change.

## A6 (T1, 2026-12-09): Idle helper threads wait briefly, then sleep, so an idle pool uses no processor time
**Question:** How do workers wait for work and get woken?
**Options:** (a) Spin 64 short rounds (7 to 20 us), then block on the pool's gate: up to 30 % faster than
blocking at once when calls follow each other, 0.3 ms of processor time per isolated call, nothing when idle.
(b) Block at once: simplest, nothing spent, slower back to back. (c) Never block: fastest to answer, and 7
cores at 100 % while idle. Numbers and sources in progress.md, T1.
**Chosen:** (a).
**To change it later:** One constant and the worker's wait loop in the scheduler; no caller changes.

## A7 (T1, 2026-12-09): A piece of parallel work is written as a small reusable object, not an inline function
**Question:** How does a chunk's work reach the scheduler without allocating?
**Options:** (a) A class the caller makes once, with an overridden method handed each chunk's index and
range: 0 bytes, and no call shape that allocates by accident. (b) A delegate and a state object: 0 bytes
only while the lambda captures nothing; a capturing lambda costs 152 bytes a call unnoticed. (c) A struct
job: boxed to reach a worker, 56 bytes a call. Same speed for all three (progress.md, T1).
**Chosen:** (a).
**To change it later:** The public call's shape and every caller written against it (the scenarios, TestMod,
later the systems); cheapest to change before T2 declares the public API.

## A8 (T1, 2026-12-09): Each piece of work keeps its own partial results, combined in a fixed order at the end
**Question:** Where does an ordered reduction hold its per-chunk partials?
**Options:** (a) An array owned by the reduction's job object, one slot per chunk, grown only during warm-up,
folded by the caller in slot order. (b) A scheduler-owned buffer: a lookup by type per call, or boxed
partials. (c) The caller's stack: unsafe and unmanaged types only. Padding slots to a cache line gains
nothing from 1024 elements a chunk up (progress.md, T1).
**Chosen:** (a), slots packed.
**To change it later:** The reduction's base type; callers' combine and per-chunk code would not change.

## A9 (T1, 2026-12-09): The speed test splits a million items into pieces of 1,024, the fastest size measured
**Question:** Which chunk size and per-element work does `jobs-load` use?
**Options:** Chunk sizes 256 to 262144 measured twice with two bodies (progress.md, T1, grid 2). 1024 is best
or tied on the draw body (650 to 683 us with 8 threads; 4096 gives 795 to 803) and within the noise on a bare
sum; 256 and 262144 are clearly worse. Body: one chunk-stream draw, one `Fixed64` multiply and a checked add
per element (what design 4.5 says a system does), or a bare checked sum (also passes, 0.14 to 0.31).
**Chosen:** 1024 elements a chunk with the draw body. Callers hand in their own chunk size in any case.
**To change it later:** One number and one loop body in the scenario, and its two baselines recorded again.

## A10 (T1, 2026-12-09): Memory use on helper threads is checked by each thread counting its own
**Question:** How do tests prove a worker allocates nothing, when the testing helper reads the calling thread
only?
**Options:** (a) Each thread reads its own allocation count at the start of its first chunk and the end of
its last in the measured calls; the test sums them and asserts every worker ran a chunk. Exact, and no other
thread can move it. (b) The process-wide precise count: exact, but any other thread's allocation fails the
test (20 of 20 runs with one unrelated allocating thread). Both caught a closure and a boxed value made on
workers to the byte, where the caller's own count read 0 (progress.md, T1).
**Chosen:** (a), beside the existing helper for the calling thread.
**To change it later:** The scheduler's allocation tests only.

## A11 (T2, 2026-12-09): When a piece of parallel work fails, the caller always gets the same error
**Question:** What does the caller get when chunks throw, and do the other chunks still run?
**Options:** (a) Every chunk still runs and the caller gets the exception of the lowest-numbered chunk that
threw, unwrapped: the same report with any number of threads. (b) Stop at the first failure in time: cheaper
on a failing call, but which chunk is named differs from run to run. (c) One aggregate exception holding all
of them: the caller no longer catches the type that was thrown. Sources in progress.md, T2.
**Chosen:** (a).
**To change it later:** The scheduler's chunk loop and `JobSchedulerFailureTests`; callers that catch a
specific exception type would be unaffected by (b) and changed by (c).

## A12 (T2, 2026-12-09): Parallel work cannot start more parallel work on the same pool; it is refused
**Question:** How is a parallel call made from inside a chunk recognised without per-thread state?
**Options:** (a) From what the scheduler already holds: the calling thread holds the call's lock and a worker
is one of the scheduler's own threads; the call throws with a message that says so. (b) A per-thread flag:
banned (`[ThreadStatic]`, `ThreadLocal<T>`).
**Chosen:** (a). Two different schedulers calling into each other are not recognised (a follow-up; a host
hands out one pool).
**To change it later:** One private method of the scheduler; T3 keeps it when it changes how callers share.

## A13 (T2, 2026-12-09): The "no new threads" check watches which threads do the work, not the process
**Question:** How does the test of 1,000 later calls count threads without counting the runtime's own?
**Options:** (a) The identities of the threads that run chunks, with every thread made to take part in every
call: 0 false alarms in 30 repeats, and a thread made per call is caught (3,936 chunks on unknown threads).
It does not see a thread that never runs a chunk, nor prove the workers exist before the first call. (b) The
process's thread count: moved in 25 of 30 repeats with another fixture running beside it. (c) The runtime's
thread-created events: about 60 lines of harness and the same blind spot. Numbers in progress.md, T2.
**Chosen:** (a).
**To change it later:** One test and its helper (`Rendezvous`).

## A14 (T3, 2026-12-09): Worlds sharing the cores never wait for each other; helpers are dealt out in turn
**Question:** How does one pool share its workers between several callers (worlds), and what does "per-world
fairness" (design 4.5) mean in this goal?
**Options:** (a) Several calls at once: each caller's own thread runs its own call, and each worker takes its
next chunk from the next call in progress. 8 callers: at most 3.6 ms a call, fastest and slowest caller
within 20 %, 2365 to 2402 calls a second. (b) Take turns on a lock (T2): one caller waited 0.57 to 0.81 s for
a call while another made 200. (c) Take turns first come first served: fair, but 3.8 to 6.4 ms a call with 8
callers and a short call waits 755 us behind a long one (30 us alone). Numbers and sources in progress.md, T3.
**Chosen:** (a). Promised: no caller waits for another's call, so none waits forever, and calls in progress
get equal turns at the workers, counted in chunks. Left for later: shares by time or weight, priorities, a
cap on running threads (callers + workers can exceed the thread count), callers helping each other.
**To change it later:** Two internal types (`ChunkCall`, the worker loop in `JobScheduler`); no public member
and no caller's code.

## A15 (T3, 2026-12-09): A combined result is written as a small reusable object with two steps
**Question:** What is the public shape of the ordered reduction?
**Options:** (a) An abstract class, made once and reused like a `ChunkJob`: `ReduceChunk` gives a chunk's
partial, `Combine` folds the next partial into the running result on the calling thread; one type for both;
the starting value is handed in and is what a call over no elements returns; a second call on an object that
is still running is refused. (b) Two delegates and a state object: allocates when a lambda captures (T1's
measurement, A7). (c) A separate result type and a "finish" step: nothing in the repo needs it.
**Chosen:** (a), named `ChunkReduction<TPartial>` and `JobScheduler.Reduce`.
**To change it later:** The public call and every reduction written against it (`jobs-load`, TestMod, later
the systems); cheapest before T4 writes the first ones.

## A16 (T4, 2026-12-09): The half-time rule is a limit one speed test declares against another in the same run
**Question:** How does `econ bench` express "the 8-thread median is at most half the 1-thread median"?
**Options:** (a) Two scenarios, `engine:jobs-load-1-thread` and `engine:jobs-load-8-threads`, the second
declaring `MedianLimit` (at most 50 % of the first's median of the same pass); over it the scenario fails and
the verb exits 1. A mod's scenario can declare the same. (b) One scenario running both counts: one median in
the report where the goal asks for both, and one baseline. (c) A check for these two names inside the verb:
nothing a mod can use. BenchmarkDotNet and Google Benchmark mark a baseline and report a ratio; neither fails
a run on one (progress.md, T4).
**Chosen:** (a). The verdict is in whole nanoseconds and whole percent; exactly half passes.
**To change it later:** `BenchmarkScenario.MedianLimit`, its reading in `ScenarioJudgement` and the report's
`medianLimit` field; the two scenario names are also the names their baselines are stored under.

## A17 (T4, 2026-12-09): A speed test that uses helper threads counts their memory itself; the report adds it
**Question:** How do the workers' bytes reach `econ bench`, which reads the tick thread's count only?
**Options:** (a) The scenario hands the verb a running total it counted on its other threads
(`BenchmarkScenario.AllocatedOnOtherThreads`); `jobs-load` counts as A10 does. Cost of counting: inside the
run-to-run spread (1 thread 3139 to 3201 us without, 3146 to 3207 with). (b) A process-wide exact count in the
verb: any unrelated thread fails the scenario (T1: 20 of 20). (c) The scheduler reports its workers' bytes:
a new public member, needed only once a world's systems run on it.
**Chosen:** (a). The report's bytes are the tick thread's plus the workers'.
**To change it later:** One optional member of `BenchmarkScenario`, two lines of `ScenarioMeasurement` and the
counting inside `JobsLoad`; (c) can be added beside it for `core-load` without changing a scenario.

## A18 (T4, 2026-12-09): The parallel speed test's own time limit is one frame; the half-time rule is what binds
**Question:** goal.md budgets `jobs-load` by the 8-to-1 ratio alone. What time budget do its two runs carry?
**Options:** (a) The frame for both: median and 99th percentile 6.9 ms, slowest tick 13.8 ms, as `dmath` has.
Measured: 1 thread 3.2 ms, 8 threads 0.41 to 0.55 ms, so only heavy load from other work reaches it. (b)
Tighten each from its measurements (1.9 times the slowest median, as `rng-draws`): the 8-thread run would be
held to about 1 ms and fail whenever other lanes or a game take its processors, which says nothing about the
scheduler.
**Chosen:** (a). A budget may be tightened later and never loosened, so the looser start is the reversible one.
**To change it later:** One constant in `EngineSuite` and its test; tightening is the owner's call.

## A19 (T4, 2026-12-09): The engine's info report now includes the default thread count, which varies by machine
**Question:** `econ info --json` held nothing about the machine, so two builds print the same bytes. Where
does the default thread count go?
**Options:** (a) In `econ info --json` as `jobThreads`, as goal.md asks (*Visible*). Two builds on one machine
still print the same bytes, which is what CI compares (the regular and the NativeAOT build on one runner). (b)
A separate verb or flag: goal.md names `econ info --json`.
**Chosen:** (a). The count is the processors the process may use less one, at least 1; a scheduler's thread
count includes the calling thread (A5), so 15 here means the sim thread and 14 workers.
**To change it later:** One field of the info report and its test.

## A20 (T5, 2026-12-09): Each piece of parallel work says which thread it is on; the engine's timings use that
**Question:** How does a worker's thread number reach a zone, and a job's tick and system reach a log line,
with nothing held per thread?
**Options:** (a) The chunk is the argument of the zone call (`OpenZone(name, in chunk)`), and the logger a job
hands its chunks carries the job's `LogContext`; both kinds of log call work in a chunk. (b) A bare thread
number and a context argument on every log call: any number can be passed, and the logging package's
generated methods have no place for a context. (c) A scope or a thread-local: banned. Sources in
progress.md, T5.
**Chosen:** (a).
**To change it later:** Two public members (`Profiler.OpenZone(name, in chunk)`,
`JsonLinesLog.CreateLogger(category, context)`) and whatever systems were written against them.

## A21 (T5, 2026-12-09): Each thread keeps its own list of timings, so recording one never waits for another
**Question:** How does a profiler written by one thread take zones from a scheduler's workers?
**Options:** (a) A ring for each thread: 33.5 to 34.1 us for a thousand zones on one thread (33.1 to 34.2
today), 63 to 81 us on eight. (b) One ring, slots claimed atomically: 36.9 to 37.7 and 165 to 236 us. (c) One
ring under a lock: 41.3 to 47.7 and 844 to 889 us. Numbers in progress.md, T5.
**Chosen:** (a). The capacity is per thread, and a profiler belongs to one calling thread: worlds on a shared
pool each bring their own.
**To change it later:** `Profiler` and `ZoneRing` only; the record's `ThreadNumber` and the trace's `tid`
stay.

## A22 (T5, 2026-12-09): Log lines from several threads take turns, one whole line at a time
**Question:** How does a log written by one thread take lines from a scheduler's workers?
**Options:** (a) One buffer and one gate held for a line: 4 ns a line more on one thread; 0.9 us a line when
eight threads only write; with no free core a waiting thread can stall its call for milliseconds. (b) A
buffer for each thread: no waiting (0.11 us a line on eight), but the generated log methods cannot be used in
a chunk and a worker's lines reach the file far from their tick. The gate is a monitor because a first wait
on `System.Threading.Lock` allocates 432 B. Numbers in progress.md, T5.
**Chosen:** (a), with lines from chunks kept few by the per-tick limit of T7.
**To change it later:** `JsonLinesLog` and `LineBuffer`, and for (b) the shape of a log call made in a chunk.
T6 redoes the buffers in any case.

## A23 (T5, 2026-12-09): The diagnostics run gained a parallel part and a way to say how many threads it uses
**Question:** What does `econ diag` run so its trace shows the workers, and on how many threads?
**Options:** (a) A loop of 64 chunks a tick beside the built-in load, one zone a chunk and no log line (a
run's log stays the same bytes every time), on the default thread count or `--threads <count>`; each thread's
first chunk waits until every thread has one, so every thread is in the trace on any machine. (b) Leave which
threads appear to chance: 10 runs of 10 missed threads. (c) No option, the default only: the verb's test
would see 1 to 3 threads on a build server.
**Chosen:** (a).
**To change it later:** `ParallelDiagLoad`, one option of the verb and its tests.

## A24 (T6, 2026-12-09): The log is written to disk by a helper thread, with 1 MB of room to run ahead of it
**Question:** How do log lines get from the thread that writes them to the thread that writes the file?
**Options:** (a) Whole 64 KiB buffers change hands: 1.7 us a hand-over, and with a file the tick's 99th
percentile falls from 94-98 to 55 us. Sixteen buffers (1 MiB a log): under other lanes' load a tick waited
for the writer 351 times in 800,000 with four, 37 with sixteen, once with sixty-four (4 MiB a log). (b) One
ring of bytes: twice the cost when ticks do nothing else, and every write has to handle the ring's end. (c)
A queue of unformatted messages, as other loggers have: a line here has no fixed size. Numbers and sources
in progress.md, T6.
**Chosen:** (a) with sixteen buffers.
**To change it later:** One constant for the count; `LogStreamWriter` and `LineBuffer` for another scheme. No
caller changes.

## A25 (T6, 2026-12-09): If the disk cannot keep up, the game waits for it and no log line is lost
**Question:** What happens when the writer thread is behind by more than the log's buffers hold?
**Options:** (a) The thread that logs waits; every line arrives. A disk that stops for longer than 1 MiB of
lines takes to fill still stops the tick, as it does today; never worse than today (1.76 against 2.05 ms a
buffer on a stream that takes 2 ms a write). (b) Drop lines and count them: the tick never waits, but lines
are lost whenever the writer thread gets no core for a moment (103 to 520 of 11,000 in a burst on a busy PC;
84 % on the slow stream), so a log's contents would depend on how busy the machine was. Other loggers split
both ways (progress.md, T6).
**Chosen:** (a).
**To change it later:** `LogStreamWriter.Exchange`, a rule that a line is dropped whole, and a line that
reports the count (T7 builds one for its own limit); the two tests that fill every buffer.

## A26 (T6, 2026-12-09): A log must now be closed when its owner is done, which writes out what is left
**Question:** How does the writer thread end, and what does a failing disk do?
**Options:** (a) `JsonLinesLog` is disposable: `Dispose` writes every line left, ends the thread and joins
it; the thread is a background thread, so a host that forgets cannot hang at exit (it loses the lines not yet
flushed, as an unflushed log always did). A failure of the stream is thrown by the next hand-over, `Flush` or
`Dispose` on the calling thread. (b) A `Close` method beside `Flush`: the same, without `using`. (c) Let a
failing stream end the process from the writer thread: nothing can catch it or test it.
**Chosen:** (a).
**To change it later:** One public member (`JsonLinesLog.Dispose`) and the callers that dispose a log.

## A27 (T7, 2026-12-09): The engine's fine-grained timings are off until someone switches a capture on
**Question:** What form does the zone capture switch take, and is a new profiler capturing?
**Options:** (a) A settable flag on the profiler, `Capturing`, off on a new profiler; a zone remembers
whether it was opened in a capture. One check for a zone that is not recorded (39 ns less than a recorded one; a
`diag-load` tick falls from 60 to 21 us with it off). (b) The same flag, on by default:
nothing existing changes, but a game that forgets to switch it off pays 39 ns a zone forever, and the design
says zones record only while a capture is on. (c) A capture object or a do-nothing profiler: more API for the
same check. Sources and numbers in progress.md, T7.
**Chosen:** (a). The code that wants zones (`econ diag`, `diag-load`, the tests) switches the capture on.
**To change it later:** One property's default; the callers that set it would drop the line.

## A28 (T7, 2026-12-09): The log's limit is a number of lines per tick; the first lines are kept
**Question:** What is the unit of the rate limit, what is dropped, and how is the count reported?
**Options:** (a) Lines per tick for the whole log (one world's), the first N written and the rest counted;
when the tick moves on, one line of the log's own says how many were dropped in the tick before. Every level
counts, and lines from jobs count with the rest. (b) Lines per second: the engine reads no wall clock, and a
log's contents would depend on the machine's speed. (c) Bytes per tick: exact for the buffer, hard for a
modder to reason about. (d) A limit per call site or category: per-call-site state, and no bound on the tick
as a whole. Sources in progress.md, T7.
**Chosen:** (a). A log made without a limit (the three-argument constructor) writes everything, for tools.
**To change it later:** `JsonLinesLog.AdmitLine` and `CloseTick`; an exemption for errors would be a few
lines there and one test.

## A29 (T7, 2026-12-09): Game statistics keep the standard counters; a reading is stored every few ticks
**Question:** What do published metrics look like, and do they keep the `Meter` instruments?
**Options:** (a) Keep the instruments for registering and recording (3.2 ns a change, 0 bytes: the value is
added to one field); the sampler is handed N and takes one sample for each series at every N-th tick: a
counter's is what the N ticks added, a gauge's the last value. (b) Engine types of our own with a field
written directly: 0.8 ns a change, a second metrics API for every mod and a departure from the design. (c)
Observable instruments read every N ticks: each read allocated 103 bytes an instrument, so not on a tick
path. Numbers and sources in progress.md, T7.
**Chosen:** (a).
**To change it later:** (b) would replace `MetricSampler.CreateMeter` and every caller's instruments.

## A30 (T7, 2026-12-09): The call that closes a tick's statistics is renamed to say what it does
**Question:** With an interval, `Sample(tick)` no longer takes a sample on most calls; keep the name?
**Options:** (a) Rename it `EndTick(tick)`: the world calls it once a tick and the sampler decides whether
this tick publishes. It counts the calls and does not read the tick's number. (b) Keep `Sample` and have the
caller count ticks: N would then live in every caller and not in the sampler it was handed to. (c) Keep the
name with the new meaning: a method called `Sample` that usually does not.
**Chosen:** (a). Five tests were renamed with it; nothing outside this repo calls it (the game repo built
against the engine uses none of the diagnostics types).
**To change it later:** A rename.

## A31 (T8, 2026-12-09): A system gets the shared cores, the piece size and its random streams with each tick
**Question:** How does a system reach the scheduler, the chunk size and its chunks' random streams?
**Options:** (a) Plain members of the context the world hands it each tick (`Jobs`, `ChunkSize`,
`ChunkStream(chunk)`); the system calls the scheduler itself and its job keeps a copy of the context: 0 bytes
a tick. (b) Calls on the context that hide the scheduler and fix the chunk size: a second shape of every
scheduler call, and no way to pass a smaller size for heavy work. (c) Handed over when the module registers:
goal.md asks for the context, and a stream needs the tick. Sources in progress.md, T8.
**Chosen:** (a).
**To change it later:** Three members of `SystemContext` and every system written against them (the test
module, TestMod's inspection, later `core-load`).

## A32 (T8, 2026-12-09): Whoever builds a world must name its shared cores and piece size; there is no default
**Question:** Are the scheduler and the chunk size optional when a world is built?
**Options:** (a) Both required, as the seed and the clock are: the chunk size is part of what a world
computes (a chunk's random stream is keyed by its place), so a default inside the engine would be a hidden
number in every result; a world whose systems split nothing is handed a scheduler of one thread, which makes
no thread. (b) A default chunk size and a scheduler made by the world when none is given: a constant inside
(goal.md rules it out) and a pool nobody disposes.
**Chosen:** (a). A chunk size under 1 fails the world's load with a message. Every existing host was changed
to hand both in (the CLI's three worlds, the benchmark program, the tests).
**To change it later:** Two properties of `WorldBuilder`; hosts would drop two lines.

## A33 (T8, 2026-12-09): The stand-in mod's parallel work is now one of its world's systems, not a side object
**Question:** T4 gave TestMod an inspection that was handed a scheduler and a seed directly. What becomes of
it now that a world hands them to a system?
**Options:** (a) Rewrite it as a system that takes all of it from its context and writes its result to a
store of the mod's own, and remove the old form: one path, the one a real mod has. (b) Keep both forms: the
same loop and combine twice. Its combine was also changed, from "half the backlog plus this bench" to a
turn-and-stamp tally, because the old one forgot all but the last five benches and so could not show an
early bench folded out of place (progress.md, T8). Test data for a stand-in mod, not a rule of any game.
**Chosen:** (a).
**To change it later:** `WidgetInspection`, `InspectionModule` and their tests in TestMod only.

## A34 (T9, 2026-12-10): The big test world is built as its own thing, not by changing the entity one
**Question:** Should the big world reuse the existing entity test world or be built separately?
**Options:** (a) Its own: about a hundred lines that look like the entity world's four kinds of thing and its
comings and goings. (b) Widen the entity world until it does both: that world has recorded speeds and an
approved speed limit, so every number already recorded for it would have to be taken again, which is yours
to allow, not ours.
**Chosen:** (a). The two worlds measure different things: the entity one measures things coming and going on
one core, the big one measures ten pieces of work splitting across cores. The big world's comings and goings
are simpler on purpose, because the fiddly part of the entity one is already proven there.
**To change it later:** Four new files, and the speeds recorded for the entity world would have to be taken
again.

## A35 (T9, 2026-12-10): The ten pieces of work each split all the world's things in one go
**Question:** Does a piece of work split the world's things as one run, or one run per kind of thing?
**Options:** (a) One run over all of them: a piece of the run may span two kinds, so every thing gets its own
random numbers and no two pieces of one step share them. (b) One run per kind: no spanning, but the four
runs of one step hand the same random numbers to the first piece of each, so things of different kinds would
be driven by the same numbers. (c) A piece per kind's own block, as two other engines do: the same repeat as
(b), and the piece size would follow the kinds' sizes rather than the number whoever builds the world chose.
**Chosen:** (a). It is the only one where every thing gets numbers of its own, and it keeps the piece size
the one number handed in. The spanning costs four comparisons per piece and did not show in the timings.
**To change it later:** One file; the results of the big world would all change, so its recorded speeds and
its same-on-every-machine comparison would have to be taken again.

## A36 (T9, 2026-12-10): The combined total gets a one-row place of its own
**Question:** Where does the combined total of the big world's table go, so that a wrongly ordered combine
shows up?
**Options:** (a) A one-row place of its own beside the big table, as the smaller test world already has: one
more row to check each tick, so the size the plan sets is unchanged. (b) Into the first row of the big table,
which then no longer holds what the work put there. (c) Nowhere stored: kept inside the step, so it is
neither checked nor saved.
**Chosen:** (a).
**To change it later:** Two lines of one file, and the big world's results would change.

## A37 (T9, 2026-12-10): The many-core comparison runs a smaller world on the build server
**Question:** The comparison runs the big world four times over, on 1, 2, 8 and 32 cores. The three build
servers have four cores each. What size does it run there?
**Options:** (a) A tenth of the size when the build server's own marker is set, full size everywhere else: the
comparison is about getting the same answer, not about speed, and the answer does not depend on the size. It
needs no change to any of the scripts, because the marker is one the build server always sets. (b) Full size
everywhere: minutes of build-server time for nothing new. (c) Pick the size from the number of cores the
machine offers: it would quietly shrink on your PC too whenever the agents' core limit changed.
**Chosen:** (a). On your PC the comparison runs the full size and costs about four and a half seconds of the
slow gate.
**To change it later:** Two lines of one test.

## A38 (T10, 2026-12-10): What watching adds to a tick is reported and judged by nothing

**Question:** A scenario that says what its tick costs over another scenario's of the same pass needs the
other one to have run before it. A limit on a median fails the scenario when the scenario it names did not
run, so that a limit is never quietly left unchecked (`ScenarioJudgement.ReadItsMedianLimit`). Should an added
cost fail the same way?
**Options:** (a) No: report the difference where both passes are there, and nothing at all where they are not.
An added cost is information like the stored baseline's difference, not a verdict, so there is nothing to
leave unchecked; a verb handed a subset of a suite (a test, `econ bench --against` on part of one) then still
runs. (b) Yes, as a median limit does: a typo in the name a scenario points at would then be red rather than
a field quietly empty. It would also fail every run of a subset.
**Chosen:** (a). The three diagnostics variants have no budget at all (Q1), so there is nothing for a
difference to be judged against, and the pass that proves the wiring is
`CoreLoadWorldsTests.BenchJson_TheThreeDiagnosticsVariants_ReportTheirCostAndLeaveTheSameState`, which reads
the fields of a real run.
**To change it later:** Move the reading from `BenchCommand.AddedCostOf` into `ScenarioJudgement`, as the
median limit's is, and the tests of a subset would each need every scenario a subset names.

## A39 (T10, 2026-12-10): The watched runs carry the engine's own watching load, not a new one

**Question:** The measurement needs the same big world with and without the engine's diagnostics calls. A
world always sets its log's tick, opens a zone around each system and closes its tick on its metrics, so "no
call made" cannot mean a world that makes none of those. Where do the calls the variants switch come from?
**Options:** (a) The engine's own diagnostics load (`DiagModule`) registered beside `core-load` in each
world: a thousand zones, a thousand metric values and a hundred log lines a tick a world, the shape whose
cost per call T7 already measured alone (`diag-load`), reached through the public module API like any other
module. (b) Diagnostics calls added inside `core-load`'s own systems: it would make the world T9 settled
carry a second job and give the engine two shapes for the same question. (c) A world that can be built
without a log, metrics or a profiler: the three are `required` on `WorldBuilder`, so every call site on the
tick path would gain a branch - a design decision with a cost in the tick for every world, and the owner's
(workflow doc, *Stop for the owner*).
**Chosen:** (a). Nothing new was built for the measurement, the numbers are comparable with `diag-load`'s own
baseline, and the floor every variant shares (each world's 22 system zones, its log context and its metric
sample) is the same in all three, so the difference is the diagnostics load alone.
**To change it later:** One line of `CoreLoadWorlds.Modules()`; the three baselines would have to be removed
and recorded again.

## Q1 (T10, 2026-12-10): How much may the engine's own watching slow the game down?
**Decision:** How much may the engine's own logs, counters and timings add to a busy tick before that counts
as too much?
**Why it matters:** The engine watches itself so problems can be found without a human looking. Watching
costs time. A limit keeps that cost small; too tight a limit would fail runs on a machine that is merely busy.
**Choices:**
- **A fifth of the tick** (recommended): watching may add a fifth of what the same work costs unwatched.
  About five times what it costs today, so only a real change would break it.
- **A tenth of the tick**: tighter, and would have failed 1 of the 14 clean runs measured today, so you would
  see failures that are only the machine being busy.
- **No limit, keep the numbers**: the measured times are stored and compared run to run, so a slowdown still
  shows; nothing fails on its own.
**Recommendation:** Watching costs about a twentieth of the tick today, and the same work swings by about a
tenth from one run to the next here. A fifth sits above that swing and still catches a real slowdown.
**Question:** What budget, if any, should the three `core-load` 8-world diagnostics variants' added cost be
held to, and against which of the three times?
**Context:** The three scenarios are `engine:core-load-8-worlds-no-diagnostics`, `...-capture-off` and
`...-capture-on` (`src/Economicon.Cli/EngineSuite.CoreLoadWorlds.cs`). Each advances 8 full-size `core-load`
worlds, seeds 1 to 8, on one shared pool of 8 threads; the two with diagnostics report their added cost over
the first (`addedCost` in `econ bench --json`). They have no tick budget today
(`EngineSuite.Budgets.cs`, `NoTickBudget`), and each has a committed baseline in
`benchmarks/baselines.jsonl`. 20 Release passes on the owner's PC, processors 16-31, other lanes building
beside them; 14 of the 20 had a no-diagnostics median within a tenth of the quietest (progress.md, T10):

| over the 14 quiet passes | min | median | max |
|---|---:|---:|---:|
| no diagnostics, median tick | 18.14 ms | 18.46 ms | 19.87 ms |
| capture off, median tick | 18.57 ms | 18.85 ms | 20.85 ms |
| capture on, median tick | 19.06 ms | 19.24 ms | 20.62 ms |
| capture off adds, median | -0.07 ms | +0.36 ms | +1.89 ms |
| capture on adds, median | -0.38 ms | +0.80 ms | +1.77 ms |
| capture on adds, 99th percentile | -1.23 ms | +1.00 ms | +7.41 ms |

So the capture on adds 4.3 % of the tick at the median and 10.0 % in the worst of the 14; the 6 loaded passes
reached +40 % and -29 %, which is the machine and not the work.
**Options:**
- (a) *A fifth of the median tick, the recommended one.* 3.7 ms at this shape: 4.6x the measured median and
  above the worst quiet pass (10.0 %). It is the multiplier the suite's other budgets use (1.9x the slowest
  median measured, 2.5x the worst 99th percentile; `EngineSuite.Budgets.cs`), and it holds while the owner
  games beside the run. Judged on the median alone: the 99th percentile of a difference swung from -1.2 to
  +7.4 ms on quiet passes, so a budget on it would fail runs that are only the machine.
- (b) *A tenth of the median tick.* 1.8 ms: 2.3x the measured median, but one of the 14 quiet passes was at
  10.0 % and would have failed. It would catch a regression sooner at the cost of passes that mean nothing.
- (c) *No budget; the stored baseline is the check.* Each variant's baseline already flags a median more than
  10 % over it as a difference worth a reader's eye, and `econ bench --against` is what judges a slowdown
  between two builds. Nothing fails on its own, so a diagnostics change that doubled the cost would be a line
  in a report rather than a red gate.
**Answer:** (a) A fifth of the median tick. Owner, 2026-12-10, in conversation. Built in T12.

## A40 (T11, 2026-12-10): How long a measuring run may take is worked out from the work it was given

**Question:** The tests that run a whole measuring pass as a process of its own, and the comparison of two
builds in production, stopped it after a fixed two minutes if it had not come back. That number stopped
healthy passes of the engine's suite on build machines three pushes in a row, once this goal had taken the
suite from eleven scenarios to sixteen. What should the number be?
**Options:** (a) Work it out from the suite the pass was handed: every scenario already declares how many
ticks a pass of it runs and the most one tick may cost, so the sum is what the suite itself says a healthy
pass cannot exceed on the machine its limits were set for; allow it several times over for a slower machine,
and keep the two minutes the old number allowed for starting up and for the worlds a scenario builds before
any tick of it is timed. (b) Let the heaviest scenarios run at a smaller size on build machines, from the
same switch a thread-count sweep already reads: it would cut the time, but the same scenario name would then
measure different work on different machines, so a stored number, a comparison between two builds and a
report would quietly mean something else there. (c) Raise the fixed number again: the suite will keep
growing, and the next piece of work that adds a scenario pays for it again.
**Chosen:** (a). The engine's suite is now allowed 7.5 minutes against the 14.3 seconds a pass measures on
this PC, which covers a build machine measured at ten times this PC on the same work, with about three times
that again in hand. It is still a stuck-detector: a pass that never comes back is stopped and says so, and
nothing a run is judged by changed - no stored number re-recorded, no limit widened, no test skipped.
**To change it later:** one file holds the sum and the two numbers it needs (the starting-up allowance and
the multiple for a slower machine); production and the three tests all read it, so a different rule is a
change in that one place and the six tests that pin it.

## A41 (T12, 2026-12-10): A cost limit the engine could not check now fails, instead of quietly reading as held

**Question:** The two watched runs' added cost is now held to a limit (Q1). A limit on a median fails its
scenario when the scenario it names did not run earlier in the same pass
(`ScenarioJudgement.ReadItsMedianLimit`), so a limit is never quietly left unchecked. A38 chose the opposite
for an added cost: report it where both runs are there, nothing where they are not. Which rule does an added
cost follow now that it is a budget?
**Options:** (a) The median limit's: a cost allowance with nothing to be read against fails the scenario. A38
itself named this as the way to change it, and its reason for the other answer was that an added cost was
information rather than a verdict - which stopped being true when the owner set a number. (b) Keep A38:
nothing fails, so a verb handed part of a suite still runs. But a typo in the name a scenario points at, or a
suite that puts the pair in the wrong order, would then read as an allowance that held.
**Chosen:** (a). `econ bench` has no way to run part of a suite (`BenchOptions`), so the only callers that
hand over a subset are tests, and each of the three that does names both scenarios of the pair. The declared
allowance is also no longer optional: `AddedCostLimit` carries the percent, so a scenario cannot ask for the
difference without asking for it to be judged.
**To change it later:** Move `ScenarioJudgement.ReadItsAddedCost` back to `BenchCommand`, as A38 had it, and
make `AddedCostLimit.PercentOfItsMedian` optional again. Two tests pin the failure
(`BenchAddedCostTests.BenchJson_AScenarioWhoseCostNamesAScenarioThatDidNotRunBeforeIt_FailsSayingSo_AndExitsOne`
and the judgement's own).
