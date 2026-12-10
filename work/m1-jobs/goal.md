# Many cores, same result: the job scheduler with fixed chunks and ordered reductions, the M0 thread follow-ups and the diagnostics cost model

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-09, drafted by Claude from the approved epic's Breakdown (item 8) under the owner's delegation: children that follow the approved epic are approved (2026-12-05, reconfirmed 2026-12-08: "work through the rest of m1 and we will reconvene"); the children run as parallel lanes (2026-12-09: "go ahead with your recommendations", "just proceed and i will review your decisions after the fact"). The epic reserves one choice for this child, the diagnostics budget's number; it is measured and proposed here, and the owner sets it
- **Parent:** m1-core-sim-runtime
- **Repo:** economicon

## For the owner
**Name:** Many cores, same result
**Summary:** Lets the engine split large pieces of work across many processor cores and still get exactly the same result as on one core. Several worlds can share the same cores. The engine's own logs and timings stay cheap while it runs, and you get a proposed limit for their cost.
**You'll get:**
- The same result whether the work runs on 1 core or 32
- Work on 8 cores done in at most half the time it takes on 1 core
- Several worlds sharing the same cores without mixing up their results
- Mods can split their own work across cores the same way the engine does

## Why
Design §4.5 puts all parallelism inside a system, on the engine's own scheduler: a fixed pool of worker
threads, work cut into chunks of constant size that never depends on the core count, partial results combined
in chunk order on one thread, and a random stream per chunk instead of a shared generator. That is what lets a
world give the same hash trail with 1, 2, 8 or 32 threads (epic, *Threads*), and what lets many worlds share one
pool (design §4.5, "a sweep of 32 worlds is a normal workload"). Nothing in `Economicon.Core` runs on more than
one thread today: `Profiler`, `JsonLinesLog` and `MetricSampler` are each "written by one thread",
`ChromeTrace.Write` fixes every zone's `tid` at 1, the log's context is one mutable `Tick`/`System` pair, and the
log's file write runs on the tick's thread (476 to 630 µs maxima, unbounded on a slow disk;
`work/m0-diagnostics/summary.md`, follow-ups). The owner chose the diagnostics cost model on 2026-12-06 (design
§9, *Diagnostics cost*): zones only while a capture is on, metrics in plain fields published every N ticks,
rate-limited logging on tick paths, and one budget for the whole process, never per world.

## Done when
World-independent items first; the items and clauses marked *(lane wait)* need other children on `main` (see
*Waiting on other lanes*).

- [ ] **Fixed pool.** A public job scheduler in `Economicon.Core` (namespace `Economicon.Core.Jobs`, design
      §4.5) is constructed with a thread count handed in by the host; `Economicon.Core` reads no core count
      (`Environment.ProcessorCount` stays banned there). Every worker thread is created when the scheduler is
      constructed, and a test shows 1,000 later calls create no thread. The test counts only threads the
      scheduler could create, so threads the runtime itself starts and stops (compiler, garbage collector,
      finalizer) cannot make it flake; the method is the agents' and is recorded in progress.md. A thread
      count below 1 throws `ArgumentOutOfRangeException`. Disposing stops and joins every worker, and a call
      after that throws `ObjectDisposedException`. An exception thrown in a chunk reaches the caller (the
      lowest-numbered failing chunk's, whichever thread ran it), and the scheduler still works on the next
      call; a test of each. A parallel call made from inside a chunk fails with a message that says so, with a
      test (a boundary, not a feature). `econ` hands in cores − 1 by default (design §4.5), at least 1,
      computed in `Economicon.Cli`.
- [ ] **Fixed chunks, ordered reduction.** A parallel loop and an ordered reduction (`ParallelReduce` in the
      design; final names are the agents') split `n` elements into chunks of a size the caller hands in.
      Tests show: the chunk boundaries depend only on `n` and the chunk size, identical with 1, 2, 8 and 32
      threads, and the last chunk is the remainder; the reduction combines the partials in chunk order on one
      thread, so a combine that is neither associative nor commutative (an order-sensitive fold over
      `Fixed64` or `long`) gives the same bits with 1, 2, 8 and 32 threads as a sequential fold over the same
      chunks; overflow in the combine throws as `DMath` does. No public call combines partials in completion
      order (the declared public API file shows the surface). After warm-up, a loop call and a reduction call
      allocate exactly 0 bytes on the calling thread and on every worker that runs a chunk, with 1 and with
      8 threads (`Economicon.Testing` helper, or a process-wide exact count where a worker's own count cannot
      be read; the method is in progress.md).
- [ ] **Per-chunk random streams.** Each chunk's work is handed its chunk index, and draws from
      `RandomSource.ForChunk(seed, system, chunk, tick)`. A test shows the draws each chunk makes are identical
      with 1, 2, 8 and 32 threads and equal to calling `RandomSource.ForChunk` directly for that chunk index.
- [ ] **Callers sharing one pool.** Two and eight callers on their own threads submit loops and reductions to
      one scheduler at the same time; each gets exactly the result it gets alone, and none waits forever while
      the others keep submitting (a test with a bounded wait). How the pool shares its workers between
      callers is decided with a decision record that addresses design §4.5's "per-world fairness" explicitly:
      what share of the workers each caller gets, what this goal promises (no caller waits forever) and what it
      leaves for later, so the departure from a fuller fairness is visible, not silent.
- [ ] **Worker threads in the trace.** A zone opened inside a chunk on a worker is recorded with that worker's
      thread number, and `ChromeTrace.Write` writes it as the zone's `tid`; zones on the calling thread keep one
      number of their own. The worker's number reaches the zone call explicitly, through the chunk's arguments
      or the context it is handed; it is never held in a static of any kind (`[ThreadStatic]` included) or a
      `ThreadLocal<T>`. A test parses the written trace: valid JSON, every zone present once, each with the
      `tid` of the thread that ran it, and no two threads sharing a `tid`. Recording a zone on a worker
      allocates 0 bytes after warm-up.
- [ ] **Log context per thread.** A line logged inside a chunk carries the world, tick and system of the job
      that chunk belongs to, not a context another thread set. The job's context reaches the log call
      explicitly, through the chunk's arguments or the context it is handed, never through a static of any
      kind (`[ThreadStatic]` included) or a `ThreadLocal<T>`. A test logs from every chunk of a loop on 8
      threads while the calling thread logs too: every line is a whole JSON line (none torn or interleaved),
      each with the right world, tick and system. The order of lines between threads is not part of any result
      and nothing hashes logs (recorded in progress.md). 0 bytes per call on a worker after warm-up.
- [ ] **Log file writes off the tick thread.** The log's stream is written by a thread of its own. A test with a
      stream whose `Write` blocks until released shows the tick thread's log calls return while the stream is
      blocked, and after release every line reaches the stream once, in the order each thread wrote them;
      `Flush` returns only when the lines written before it are in the stream. What happens when the writer
      falls behind by more than its buffers hold (wait, or drop and count) is chosen with a decision record,
      and a test reaches that case. The tick thread's log call allocates 0 bytes after warm-up.
- [ ] **Diagnostics cost model.** (a) **Zones:** a profiler has a capture switch; with capture off, opening and
      closing a zone records nothing, reads no time (a test with a counting `TimeProvider`) and allocates
      0 bytes; with it on, zones are recorded as today. (b) **Logging on tick paths** is rate-limited: past a
      limit per world per tick, handed in by whoever builds the log (and later the world), lines are not
      written but counted, and the count reaches the log as one line per tick that dropped any; a test at,
      below and above the limit. (c) **Metrics** accumulate in plain fields and are published to the sampler
      every N ticks, N handed in to the metrics publisher or sampler by whoever builds it (no world exists yet;
      the world hands it in under *Worlds on one pool*); a test with N = 10 over 30 ticks sees exactly 3
      samples, each with the right values, and none between; 0 bytes per tick. `econ diag` still writes a log,
      metrics and a trace. `diag-load` runs with capture on and its log lines below the rate limit, so it
      records the same zones and writes the same lines as when its baseline was stored (a test or the report
      shows the zone and line counts and zero dropped lines), and exits 0 within its budget against that
      stored baseline, not re-recorded.
- [ ] **Benchmark: `jobs-load`.** `econ bench` runs `jobs-load` (an ordered reduction over 1,000,000 elements)
      with 1 and with 8 threads and reports both. It exits 1 when the 8-thread median is over half the 1-thread
      median, and a test shows that exit with stub measurements. On the owner's PC in Release it exits 0 at
      exactly 0 bytes per tick, with a committed baseline for each thread count (a baseline recorded while
      other lanes run is allowed for now, epic amendment 2026-12-09). The numbers are in progress.md.
- [ ] **Visible.** `econ bench --json` reports, for each `jobs-load` run, the thread count, chunk size, chunk
      count, median, 99th percentile, maximum, bytes per tick, and the 8-to-1 median ratio against its limit.
      `econ info --json` reports the worker thread count `econ` would hand in by default. The trace `econ diag`
      writes holds zones from more than one worker thread, each with its own `tid`.
- [ ] **Worlds on one pool.** *(lane wait)* A system reaches the scheduler, its chunk size and its chunk streams
      through the context the world hands it, and the pool, chunk size, metrics interval and log rate limit are
      handed to the world by whoever builds it (no static pool). Two worlds with different seeds, advanced
      together for at least 100 ticks on one shared pool from two threads, each give the same hash trail as the
      same seed run alone on its own, and the two trails differ. The metrics of (c) are published from the
      world's tick every N ticks.
- [ ] **Thread-count sweep.** *(lane wait)* (a) A test runs a world whose systems write table stores from a
      parallel loop, with `Fixed64` arithmetic, one chunk-stream draw per element and an ordered reduction, for
      at least 100 ticks with 1, 2, 8 and 32 threads, and gets the same hash trail each time. (b) Once
      `m1-entities` is on `main`, the same sweep runs the `core-load` world at the epic's full shape (100,000
      entities in 4 archetypes, 10 systems, a table store of 65,536 rows, 1,000 spawns and 1,000 removals per
      tick, every store hashed every tick) for at least 100 ticks with 1, 2, 8 and 32 threads, and gets the same
      hash trail each time: the epic's *Threads* item. Both run in `check.ps1 -Full` (slow tier). On the
      owner's PC the `core-load` sweep runs at full shape; in CI on Windows x64, Linux x64 and macOS ARM64 it
      may run at a smaller size, with the reason stated in the test and in progress.md (epic risk: small CI
      runners; equality, not speed, is what CI proves). How the test picks the CI size is the agents' and
      changes no file under `scripts/`. progress.md shows the sweep turning red when one chunk's partial is
      combined out of order on a throwaway change.
- [ ] **Diagnostics budget measured and proposed.** *(lane wait)* The `core-load` world of the epic's
      *Performance* section can be built at any size by a test or a scenario. An `econ bench` scenario advances
      8 full-size `core-load` worlds, seeds 1 to 8, on one shared pool of 8 threads, in three variants: no zone,
      metric or log call made; capture off; capture on. It reports the whole process's tick time (median, 99th
      percentile, maximum) for each, and the cost each diagnostics variant adds over the first, for the whole
      process and not per world. Each variant has a committed baseline (a baseline recorded while other lanes
      run is allowed for now), so the epic's *Benchmarks* item covers this row. From those numbers a budget is
      proposed as a question in questions.md (see *Agents decide / owner decides*); no budget number is set in
      code until the owner answers it.
- [ ] **Visible, 8 worlds.** *(lane wait)* `econ bench --json` reports the three diagnostics variants, each with
      its median, 99th percentile, maximum and its added cost over the variant with no diagnostics calls.
- [ ] **A mod can use it.** `testmods/TestMod`, through the public API alone, runs an ordered reduction with its
      own combine and its own chunk-stream draws on the scheduler, and a test of TestMod's code shows the same
      result with 1 and 8 threads. *(lane wait)* Once the world exists, TestMod's system does the same through
      the context its world hands it, and its result is in that world's hash trail.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs and
      the NativeAOT job. *(lane wait)* `Economicon.Core` and TestMod build clean under the six determinism rules
      once `m1-determinism-analyzers` is on `main`.

## Waiting on other lanes
This child starts now (epic, *Parallel lanes*). Its World-independent items come first; these come last:

| Done-when item | Needs on `main` |
|----------------|-----------------|
| Worlds on one pool; metrics published from the world's tick | `m1-world-schedule` and `m1-table-stores-hashing` |
| Thread-count sweep (a), stores world | `m1-world-schedule` and `m1-table-stores-hashing` |
| Thread-count sweep (b), full-size `core-load` | the above and `m1-entities` |
| Diagnostics budget measured and proposed; Visible, 8 worlds | the above and `m1-entities` |
| TestMod's system on the world's context | `m1-world-schedule` (and `m1-table-stores-hashing` for the trail) |
| Gates: clean under the six rules | `m1-determinism-analyzers` |

The blocking rule: a task that needs another child's work merges `origin/main` first. If that work is not on
`main` yet, the task is marked blocked with the reason "waits on `<child>` reaching main" (not an owner
question), and the session works another task; the orchestrating session restarts the autopilot when it lands.
`plan-goal` plans these tasks last. Use the names the other children shipped (`World`, the system context, the
store and hash-trail types), not names guessed here, and build no stand-in for them (no stand-in world or
`core-load` to fill a lane-wait item early).

## Scope
**In:**
- The job scheduler in `Economicon.Core`: fixed worker pool, constant-size chunks, the parallel loop, the
  ordered reduction, per-chunk streams, several callers sharing one pool, failures and disposal, its declared
  public API.
- The default thread count (cores − 1) computed by `econ`, and handed in.
- The M0 thread follow-ups: worker thread numbers in the trace, log context per thread, the log's file write on
  a thread of its own.
- The diagnostics cost model: the zone capture switch, rate-limited tick-path logging, metrics in plain fields
  published every N ticks.
- Wiring the scheduler, chunk size, metrics interval and log rate limit into the world and the system context
  (lane wait).
- The `core-load` world at a size the caller chooses; the thread-count sweep, including `core-load` at the
  epic's full shape on the owner's PC (smaller in CI); two worlds on one pool; the 8-world diagnostics
  measurement with its baselines, and the budget proposal.
- The `jobs-load` scenario at 1 and 8 threads with its ratio check and baselines; the diagnostics scenario.
- TestMod's reduction; the `econ` output above.
- Decision records for: how workers wait and wake (no `Thread.Sleep`, banned), how the pool is shared between
  callers (including what "per-world fairness" means here), how a chunk's work is passed without allocating, how
  the reduction holds its partials, how the worker's thread number and the job's context reach zone and log
  calls, the log writer thread's buffering and what happens when it falls behind, how zero allocation is checked
  on workers, how the no-new-thread test counts threads, and the chunk size `jobs-load` and `core-load` use
  (measured).

**Out:**
- Running two systems at the same time (epic Out; design §4.4).
- The world, schedule, stores, hash trail and entities themselves (`m1-world-schedule`,
  `m1-table-stores-hashing`, `m1-entities`).
- `core-load`'s full-size baseline and 8-thread tick budget, the 8-world seeds 1-to-8 equality test and the
  zero-allocation run at full size (`m1-acceptance`); the cross-machine hash comparison (`m1-ci-hash-compare`).
  The full-size thread-count sweep is this goal's, not `m1-acceptance`'s.
- A speed target for many worlds (owner, 2026-12-06: none until `econ sweep`, M2); `econ sweep` itself.
- Setting the diagnostics budget's number (owner decides).
- Background jobs for heavy one-off work (world generation, autosaves, loading; design §4.2), job priorities,
  work stealing between worlds or any fairness beyond what the pool-sharing decision record promises, thread
  affinity or pinning, SIMD.
- Compiling zones out of retail builds: no retail build kind exists yet (a follow-up line).
- Hitch capture, a human-readable console log, downsampling of old metric data (epic Out).
- The other M0 follow-ups not named here (`econ diag`'s error path, quadratic series registration, writers
  that hold the whole file in memory, `default(Zone).Dispose()`); any found in the way is a follow-up line.
- The typed log generator (`m1-determinism-analyzers`).
- Any change to `tradegame-game`.

## Decisions already made
- **Our own scheduler** (design §4.5, §11): a fixed worker pool, chunks of constant size never sized by core
  count, partials combined in chunk order on one thread, no shared random generator. The ordered path is the
  easy one and an unordered one does not exist in the public API.
- **Tier L** (epic): the scheduler lives in `Economicon.Core`, which reads no core count, no wall clock (the
  host hands in a `TimeProvider`) and uses none of `Parallel`, `Task.Run`, `ThreadLocal<T>` or `Thread.Sleep`
  (banned lists). The host owns the thread count; `econ`'s default is cores − 1 (design §4.5).
- **Engine numbers a game or mod would tune are handed in** (epic, *Moddability*): thread count, chunk size,
  metrics interval and log rate limit come from whoever builds the world or log, never constants inside.
- **No static mutable state** (principle 4; design §5 rule "statics with mutable state"; determinism rules: no
  `[ThreadStatic]`): no process-wide pool, and no per-thread state in a static of any kind. Many worlds share
  one pool because the host hands them the same one; a worker's number and a job's context are passed
  explicitly.
- **Random draws come from `RandomSource.ForChunk`** as shipped by `m1-rng-ids`; this goal does not change the
  generator.
- **Diagnostics** (owner, 2026-12-06): budgeted for the whole process per tick, never per world; zones record
  only while a capture is on (one flag check otherwise); metrics accumulate in plain fields and are published
  every N ticks; tick-path logging is rate-limited. The budget's number is the owner's.
- **Logs and traces are not results**: they are never hashed, so line and zone order between threads may vary;
  the hash trail is what must match.
- **No new package** (design §11).
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art is evidence for
  trade-offs, never copied.

## Approach
1. Spike first: a minimal pool and ordered reduction, timed on the `jobs-load` shape with 1 and 8 threads, with
   at least two ways for workers to wait and wake and two chunk sizes, plus a zero-allocation check on the
   workers. The 8-to-1 ratio is known on day one, before the public surface is built.
2. The public scheduler: pool, chunks, loop, reduction, chunk streams, failures, disposal, callers sharing the
   pool; `jobs-load` and its ratio check; TestMod's reduction.
3. The thread follow-ups: trace thread numbers, log context per thread (both passed explicitly), the log writer
   thread.
4. The diagnostics cost model in `Economicon.Core`: capture switch, rate limit, metrics in plain fields
   published every N ticks; the early *Visible* item.
5. Lane wait, last: the world and system context wiring, two worlds on one pool, the stores sweep; then, with
   entities, `core-load`, its full-size sweep, the 8-world diagnostics measurement with its baselines and
   report, and the budget question.

Rejected: `System.Threading.Tasks.Parallel` or the .NET thread pool (banned in tier L; partitioning follows the
core count and partials arrive in completion order); a scheduler package (design §11); sizing chunks from the
thread count (results would differ by core count); `[ThreadStatic]` or `ThreadLocal<T>` for a worker's number or
a job's context (banned; static mutable state).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build, exactly 0 bytes per tick after
warm-up on every thread that runs the work.

| Scenario (one tick) | Budget | Where the number comes from |
|---------------------|--------|-----------------------------|
| `jobs-load`: an ordered reduction over 1,000,000 elements | median with 8 threads ≤ half the median with 1 thread | provisional (owner, 2026-12-06) |
| diagnostics with 8 `core-load` worlds on one pool, zone capture off and on | the cost added to the whole process's tick, not per world, inside one budget the child measures and proposes; a stored baseline per variant | owner, 2026-12-06 |
| `diag-load`, after the profiler and log changes, capture on and below the rate limit | median ≤ 200 µs, 99th percentile ≤ 400 µs, maximum ≤ 2 ms; exits 0 against its stored baseline, not re-recorded | approved M0 goal |

Provisional budgets follow the epic's rule: agents may tighten one from measurements, never loosen it. One that
cannot be met is parked as a question with the measurements, and tasks that do not depend on it go on. A
budget measured while other lanes run is judged as measured: a pass stands; a miss is re-measured once the PC
is quieter before it counts (epic, *Parallel lanes*). Agents run in a job confined to the processors away from
the game's cache (`scripts/agent-job.ps1`), 16 logical processors on this PC, so 8 threads fit; the report
prints the processors a run was allowed. The 8-world scenario has no tick budget (owner, 2026-12-06). Developer
loop: no new limit; each fast test stays within the gate's 1 s (the 32-thread sweep, the full-size `core-load`
sweep and million-element runs go in the slow tier). The summary states the full gate's time before and after.

## Moddability
No content until M3, no mod loader until M6. A C# mod's system reaches the scheduler, its chunk streams and its
chunk size through the same public calls and the same system context as engine systems, and runs ordered
reductions with its own combine. Its draws are keyed by its own system ID, so adding a mod changes no existing
system's draws. Thread count, chunk size, metrics interval and log rate limit are handed in by whoever builds
the world, so they can move into content in M3 without a rewrite. A mod's zones, metrics and log lines follow
the same capture switch, publishing interval and rate limit as the engine's. No hooks, callbacks or options for
modders. Proof: the *Done when* item "A mod can use it".

## Agents decide / owner decides
**Agents decide (record the choice in progress.md, assumptions in questions.md):** public type and member
names; how workers wait and wake; how the pool is shared between callers and worlds, and what fairness it
promises (within *Callers sharing one pool*); whether the calling thread runs chunks too, and what "thread
count" counts (stated so the sweep's "1 thread" means one thread runs every chunk); how a chunk's work and the
reduction's partials are passed without allocating; the chunk sizes the scenarios use; how a worker's thread
number and a job's log context are passed to zone and log calls (explicitly, never a static of any kind,
`[ThreadStatic]` included, nor `ThreadLocal<T>`); the log writer thread's buffers and what happens when it falls
behind; the form of the capture switch, the rate limit's unit and the published metrics' shape; whether metrics
keep the `Meter` instruments for registration; how `econ bench` expresses the ratio check; how zero allocation
is checked on workers; how the no-new-thread test counts threads; how the `core-load` sweep picks its smaller CI
size; internal naming and file layout.
**Owner decides (park in questions.md):** loosening any budget, provisional or not; re-recording a baseline
(beyond the busy-PC recording the epic allows for now); any package; any owner-controlled file not granted
below; anything that weakens a check; any departure from the design doc; the diagnostics budget's number; a
design decision with a significant trade-off that is costly to change later (workflow doc, *Stop for the
owner*). The owner is unavailable overnight on 2026-12-09: by his instruction that day, the orchestrating
session decides the other questions above with the recommended option and logs them for his review after the
fact. Four stay his even then: the diagnostics budget's number, loosening any budget, re-recording a baseline
(beyond the busy-PC recording) and anything that weakens a check. An overnight pick on one of these is logged
as a proposal only: no budget number is set in code, nothing is loosened, re-recorded or weakened, and the task
stays parked until he answers. Agents still park each question in questions.md in the normal format (plain
heading, **Decision:**, **Why it matters:**, **Choices:** with the recommended one first,
**Recommendation:**) and keep working on other tasks.

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare the scheduler and its calls, the capture switch, the rate limit, the
  metrics publishing, and any new public member the tests, scenarios or TestMod need

## Risks and unknowns
- **The 8-to-1 ratio on a busy PC.** Tonight the 8 threads share the same 16 agent processors with four other
  lanes, besides the owner's games, and a reduction over 1,000,000 elements is short, so waking 8 workers may
  cost a visible share of it. A miss measured tonight is expected: it is parked with its measurements and
  re-measured in a quieter window before it counts, not tuned around (no chunk size, scenario shape or check
  changed only to pass under load). The spike measures the ratio first.
- **Zero bytes on workers.** The `Economicon.Testing` helper counts the calling thread only. Closures, boxed
  callbacks and per-call arrays allocate unseen on workers; the check method must see them.
- **Waiting without sleeping.** `Thread.Sleep` is banned; spinning wastes the owner's cores while he games;
  blocking waits cost wake-up time. Measure both.
- **Many callers on one pool.** A caller that holds every worker can stall the others; found late if only the
  last task tries it, so the shared-pool test lands with the scheduler, before any world exists.
- **Per-thread state.** The obvious way to give each worker its own number and log context is a thread-local
  static, which the determinism rules ban and `m1-determinism-analyzers` (running in parallel) will flag. Built
  that way, the trace and log work would fail late at the *Gates* item; it is passed explicitly from the start.
- **The log writer thread.** Moving the file write off the tick thread adds a buffer handoff on every flush and
  a policy for a slow disk (wait or drop); either choice must keep the tick thread's call at 0 bytes.
- **Changing `Profiler` and `JsonLinesLog` touches `diag-load`** and its stored baseline, which must not be
  re-recorded. The capture switch and rate limit must not let it pass by measuring less: it runs with capture
  on and below the limit.
- **Lane waits.** The world-dependent items wait on three other children; the goal may sit blocked for a while
  after its first tasks. That is expected, not a reason to build stand-ins for their types.
- **32 threads on a small CI runner** will be slow; the `core-load` sweep's world size in CI is smaller than on
  the owner's PC, with the reason stated (equality, not speed, is what CI proves). The full-size sweep in the
  slow tier also lengthens the owner's full gate; the summary states by how much.
- **Context size.** Plan the spike and each implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green, including the full-size thread-count sweep.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the suite):
   exit 0, `jobs-load` listed at 1 and 8 threads with the ratio, `diag-load` within budget, and the three
   diagnostics variants with their added cost.
3. `dotnet run --project src/Economicon.Cli -- info --json`: the default worker thread count.
4. Read in `work/m1-jobs/questions.md` the proposed diagnostics budget with its measurements, and in
   `progress.md` the spike's numbers, the decision records and the sweep turning red on an out-of-order combine.
5. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
