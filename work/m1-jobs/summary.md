# Many cores, same result

## For the owner
**What changed for you:**
- The same result on 1 core or 32, and with several worlds at once
- Work on 8 cores finishes in a seventh of the time one core takes
- Mods can split their own work across cores the way the engine does

**Before you merge:**
- Decide how much the engine's own watching may slow a busy tick down
- One check the final review asked for is missing; the details below say which

## Details

**Status: needs owner.** The final review's second round found one real problem and `finish-goal`
adds no task after a second round, so it is listed under *Before you merge* for the owner to settle.

### What was built

A job scheduler in the engine core (`Economicon.Core.Jobs`, design §4.5): a fixed pool of worker threads
created at construction, work cut into chunks of a constant size that never depends on the thread count,
partial results folded in chunk order on one thread, and a random stream per chunk. The thread count is handed
in by the host (`Economicon.Core` reads no core count; `econ` passes cores − 1, at least 1, from
`Economicon.Cli`). Many callers share one pool without waiting on each other, and a world reaches the pool,
the chunk size and its chunk streams through its `SystemContext`.

The M0 thread follow-ups came with it: worker thread numbers in the Chrome trace, a log context per job,
per-thread zone rings in `Profiler`, whole-line interleaving in `JsonLinesLog`, and the log's file write moved
onto a writer thread of its own with 1 MB of room and no line ever dropped silently.

The diagnostics cost model (design §9) is in: zones recorded only while a capture is switched on, metrics in
plain fields published every N ticks, rate-limited logging on tick paths, and one budget for the whole process.
Its cost is measured by three new scenarios that advance 8 full-size `core-load` worlds on one shared 8-thread
pool (no diagnostics, capture off, capture on) and reported as `addedCost`.

The engine suite grew from 11 scenarios to 16: `jobs-load` at 1 and 8 threads with its 8-to-1 ratio check, and
the three 8-world diagnostics variants. T11 then replaced the flat two-minute stuck-detector on a whole pass
with `PassTimeLimit.OfAPassOf(scenarios)`, which derives the limit from the suite handed in.

**How to see it working**

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
dotnet run --project src/Economicon.Cli -- info --json          # "jobThreads": cores - 1
dotnet run --project src/Economicon.Cli -- diag                 # byte-identical run to run
dotnet test tests/Economicon.Sim.Tests --filter "FullyQualifiedName~CoreLoadThreadSweep"
```

### The final adversary verdict

**Round 2: FIX FIRST, on one finding** (round 1: SHIP, no finding). Round 2 ran because T11 was built after
round 1's SHIP — T11 came from red CI, not from a review finding — so round 1 never saw it.

The finding, which I agree with: T11's production half is pinned by no test. `BenchComparison.Against` hands
`PassTimeLimit.OfAPassOf(scenarios)` to each pass (`src/Economicon.Cli/BenchComparison.cs:85`), and reverting
that one line to the pre-fix `TimeSpan.FromMinutes(2)` leaves the whole suite green (575 passed, 0 failed).
`BenchComparisonTests` (lines 39-50) exists for exactly this link and asserts everything about the comparison
except `PassTimeout`; the two Quality fixtures read `EngineSuitePass.Limit` directly and the end-to-end
fixtures build their own comparison. The path that would pay for it is the nightly `econ bench engine --against
<commit>` (12 pairs, 24 passes on a hosted ubuntu runner) — the machine class where the flat two minutes cost
three red CI runs. The fix is one assertion:
`Assert.That(comparison.PassTimeout, Is.EqualTo(PassTimeLimit.OfAPassOf(TheSuite)))`.

`finish-goal` step 4 allows two rounds at most and adds no task after a second round that still finds a real
problem, so the goal comes to the owner with this one assertion missing rather than with a twelfth task.

**Disagreement recorded (round 1).** goal.md's *Visible* asks `econ bench --json` for "bytes per tick" per
`jobs-load` run and the JSON names the field `allocatedBytes`, the bytes the measured ticks allocated, beside
`bytesAllowed`. Every scenario has carried that field and that meaning since M0, the budget on it is zero and
both runs read 0, so per-tick and total are the same number. Renaming it for one scenario would make the
report's one rule two. Not changed.

### Parked question (the owner's to answer)

**Q1 (T10): how much may the engine's own watching slow the game down?** Measured over 20 Release passes on
the owner's PC, 14 of them quiet: the capture on adds 4.3 % of the tick at the median and 10.0 % in the worst
quiet pass. Recommended: a fifth of the median tick (4.6x the measured median, above the worst quiet pass, the
multiplier the suite's other budgets use). Alternatives: a tenth (would have failed 1 of the 14 quiet passes),
or no budget with the stored baseline as the only check. Nothing fails on these three scenarios' cost until
this is answered.

### Assumptions made (any can be reversed)

- **A1** (plan): Proof that needs your PC or the build server is recorded output, not a test
- **A2** (plan): The spike keeps its notes and numbers; its throwaway code is not kept
- **A3** (plan): Tasks waiting on other lanes are planned unblocked and check main when they start
- **A4** (plan): The final gate is confirmed at finish; only its two extra parts sit in a task
- **A5** (T1): One thread means the calling thread does all the work; more threads add helpers
- **A6** (T1): Idle helper threads wait briefly, then sleep, so an idle pool uses no processor time
- **A7** (T1): A piece of parallel work is written as a small reusable object, not an inline function
- **A8** (T1): Each piece of work keeps its own partial results, combined in a fixed order at the end
- **A9** (T1): The speed test splits a million items into pieces of 1,024, the fastest size measured
- **A10** (T1): Memory use on helper threads is checked by each thread counting its own
- **A11** (T2): When a piece of parallel work fails, the caller always gets the same error
- **A12** (T2): Parallel work cannot start more parallel work on the same pool; it is refused
- **A13** (T2): The "no new threads" check watches which threads do the work, not the process
- **A14** (T3): Worlds sharing the cores never wait for each other; helpers are dealt out in turn
- **A15** (T3): A combined result is written as a small reusable object with two steps
- **A16** (T4): The half-time rule is a limit one speed test declares against another in the same run
- **A17** (T4): A speed test that uses helper threads counts their memory itself; the report adds it
- **A18** (T4): The parallel speed test's own time limit is one frame; the half-time rule is what binds
- **A19** (T4): The engine's info report now includes the default thread count, which varies by machine
- **A20** (T5): Each piece of parallel work says which thread it is on; the engine's timings use that
- **A21** (T5): Each thread keeps its own list of timings, so recording one never waits for another
- **A22** (T5): Log lines from several threads take turns, one whole line at a time
- **A23** (T5): The diagnostics run gained a parallel part and a way to say how many threads it uses
- **A24** (T6): The log is written to disk by a helper thread, with 1 MB of room to run ahead of it
- **A25** (T6): If the disk cannot keep up, the game waits for it and no log line is lost
- **A26** (T6): A log must now be closed when its owner is done, which writes out what is left
- **A27** (T7): The engine's fine-grained timings are off until someone switches a capture on
- **A28** (T7): The log's limit is a number of lines per tick; the first lines are kept
- **A29** (T7): Game statistics keep the standard counters; a reading is stored every few ticks
- **A30** (T7): The call that closes a tick's statistics is renamed to say what it does
- **A31** (T8): A system gets the shared cores, the piece size and its random streams with each tick
- **A32** (T8): Whoever builds a world must name its shared cores and piece size; there is no default
- **A33** (T8): The stand-in mod's parallel work is now one of its world's systems, not a side object
- **A34** (T9): The big test world is built as its own thing, not by changing the entity one
- **A35** (T9): The ten pieces of work each split all the world's things in one go
- **A36** (T9): The combined total gets a one-row place of its own
- **A37** (T9): The many-core comparison runs a smaller world on the build server
- **A38** (T10): What watching adds to a tick is reported and judged by nothing
- **A39** (T10): The watched runs carry the engine's own watching load, not a new one
- **A40** (T11): How long a measuring run may take is worked out from the work it was given

### Decision records (progress.md has the sources and measurements for each)

- how workers wait and wake (T1)
- whether the calling thread runs chunks, and what "thread count" counts (T1)
- how a chunk's work is passed without allocating (T1)
- how the reduction holds its partials (T1)
- the chunk size `jobs-load` uses (T1)
- how zero allocation is checked on workers (T1)
- how the no-new-thread test counts threads (T2)
- how a chunk is claimed (T2)
- what a failing chunk does to the call (T2)
- how a call from inside a chunk is recognised (T2)
- how the pool shares its workers between callers (T3)
- how `econ bench` expresses the 8-to-1 check (T4)
- how the workers' bytes reach `econ bench` (T4)
- how a worker's thread number and a job's log context reach zone and log calls (T5)
- how `Profiler` takes zones from several threads (T5)
- how `JsonLinesLog` takes lines from several threads (T5)
- how the log's bytes reach the writer thread (T6)
- what happens when the writer falls behind by more than the buffers hold (T6)
- the form of the zone capture switch (T7)
- the unit of the log's limit, and what is kept (T7)
- the shape of published metrics, and whether they keep the `Meter` instruments (T7)
- how a system reaches the scheduler, the chunk size and its chunk streams (T8)
- a spawn or removal recorded from inside a chunk fails (merge)
- the chunk size `core-load` uses (T9)
- how the ten visit systems split their pass over the entities (T9)
- where the ordered reduction's result is kept (T9)
- the `core-load` world is its own module, not a growth of `entity-load` (T9)
- how the three diagnostics variants are built (T10)
- how "what a variant adds" reaches the report (T10)
- how long one pass may run before it is called stuck (T11)

### Notes for review in the `check.ps1 -Full` output (8, each with its reason)

- Five `MetricSamplerTests` tests renamed `Sample_*` → `EndTick_*`: T7 renamed the call that closes a tick's
  metrics (`Sample` → `EndTick`) to say what it does (A30); the tests kept their bodies and expectations.
- `Scenarios_TheOtherNine_CountNothing` → `Scenarios_TheOthers_CountNothing`: the suite grew past nine other
  scenarios, so the name counted wrong; same body, same expectation.
- `src/Economicon.Core/PublicAPI.Unshipped.txt` changed: the scheduler, the job types and the diagnostics
  switches are the public surface this goal was approved to add.
- `src/Economicon.Sim/PublicAPI.Unshipped.txt` changed: the system context's scheduler, chunk size and chunk
  streams, likewise approved by goal.md.

Nothing was loosened anywhere in the goal: no baseline re-recorded, no budget widened, no test skipped or
suppressed, no analyzer lowered, no CI step changed (the diff against `main` touches no workflow file and no
process file).

### Follow-ups (none is a task; each stays in progress.md)

From the two review rounds:
- `ChunkReduction` refuses a second concurrent call, `ChunkJob` does not: one job object shared by two worlds
  on two threads would interleave its chunks silently. `econ sweep` (M2) is the first caller that could.
- `JobScheduler.Run` hands every caller `threadNumber: 0`, so two callers on one pool share slot 0.
- Nothing pairs a world's profiler ring count with its pool's thread count at build time, so a mismatch throws
  from a chunk zone at runtime instead of at load. No shipped host mismatches.
- `SystemContext` hands out no per-job log context and no profiler, so a mod that logs or zones from chunks
  reaches them at registration and keeps its tick in step itself.
- `ChromeTrace.Write` is O(records × threads): fine at 10,740 records over 15 rings, worth knowing before a
  large capture.
- A tick's dropped-line count reaches the stream only when the log's tick moves on or the log is disposed.
  Every shipped host disposes.
- `ChunkCall.Finish` resets `_failure` but not `_failedChunk`; harmless only because the null check comes first.
- `JobScheduler`'s `_calls` array grows to the peak number of simultaneous callers and is never trimmed.
- A negative `TickBudget.Maximum` makes `PassTimeLimit.OfAPassOf` return a negative `TimeSpan`, and the pass
  then throws instead of saying "did not finish its pass". Nothing in the repo reaches it; one
  `double.Max(allowed, ColdStartAndSetUp.TotalSeconds)` would close the low end.
- `PassTimeLimit.TimesOverForASlowerMachine` can go from 3 to 1 with every `PassTimeLimitTests` still green:
  the margin is a tuning number, and CI is its only proof.
- `BuildTimeout` (a flat two minutes in both fixtures) is the next constant of this shape on the same path;
  the runners build in 64.9 s and 67.2 s.
- Nothing in `econ bench --json` or the comparison header says what limit a pass is held to.
- A comparison derives the limit from this build's suite while each pair also runs the base build's suite
  behind it: a surprise only if a base commit's suite were heavier.
- The derivation counts a no-tick-budget scenario as 13.8 ms a tick while the three 8-world variants measure
  26-28 ms at the median, so it under-counts the heaviest scenarios. Today's margin absorbs it (450 s allowed
  against a 22-33 s pass), but the next heavy no-budget scenario buys about 0.36 s of limit per second of pass.

Each task's own follow-ups are in its `progress.md` block.

### The checks

- `pwsh -NoProfile -File scripts/check.ps1 -Full` on `goal/m1-jobs`: **GREEN in 368.2s** (build 22.1s, tests
  (all) 340.9s, guard scan 5.2s), exit 0, with the eight notes above. The adversary re-ran it in its own
  worktree at the same head: GREEN in 330.6s.
- CI on the branch head `e1ae479`: run 48483226496 **green on all five jobs** (windows, ubuntu, macos,
  native-aot, compare-trails).
- `econ bench engine --json` on a quiet PC: 16 of 16 scenarios passed, exit 0; the 8-to-1 median ratio for
  `jobs-load` measured 0.142, 0.141 and 0.134 against the 0.5 limit, with 0 bytes allocated on both runs, and
  every scenario's hash byte-identical across three runs.
