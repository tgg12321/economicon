# Progress

## Planned 10 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the sixteen *Done when* items of goal.md as outcomes, and 10 tasks whose acceptance
criteria trace back to them.

**Why 10 and not 6 to 8.** Sixteen *Done when* items; goal.md asks for the spike and each implementation as
separate tasks (*Risks and unknowns*, context size); and the lane-wait work unblocks in three stages (world and
stores, then entities, then the analyzers), which cannot share a task without one stage holding back another.

Order and why (goal.md, *Approach*):

1. **T1** is the spike: a throwaway pool and ordered reduction timed on the `jobs-load` shape with 1 and 8
   threads, two ways to wait and wake, two chunk sizes, and a worker zero-allocation check that is shown to
   catch a closure. It retires three risks before any public surface exists: the 8-to-1 ratio on a busy PC,
   waiting without sleeping, and zero bytes on workers. Its decision records (wait and wake, passing a chunk's
   work, holding partials, what "thread count" counts, the `jobs-load` chunk size, the worker allocation
   check) are what T2 and T3 build on.
2. **T2 and T3** build the public scheduler: the pool, the loop, chunk streams, failures and disposal first;
   then the ordered reduction and many callers on one pool, so the shared-pool test lands with the scheduler
   and not with the first world (*Risks*, many callers).
3. **T4** puts the scheduler to use from outside `Economicon.Core`: `jobs-load` with its ratio check and
   baselines, `econ`'s default thread count and `info --json`, and TestMod's reduction through the public API.
4. **T5 and T6** are the M0 thread follow-ups: the worker's number and the job's log context passed explicitly
   from the start (*Risks*, per-thread state), then the log's writer thread. **T7** is the diagnostics cost
   model. T5, T6 and T7 each re-run `diag-load` against its stored baseline, so a slowdown from the profiler
   or log changes is seen in the task that caused it, not at the end.
5. **T8, T9 and T10** are the lane-wait work, last: the world wiring, two worlds on one pool, the stores sweep
   and TestMod's system (needs `m1-world-schedule` and `m1-table-stores-hashing`); `core-load` at any size and
   its full-size sweep (needs `m1-entities`); the 8-world diagnostics measurement, the budget question, the
   six-rules build (needs `m1-determinism-analyzers`) and the sibling game repo's gate.

**Lane waits.** On 2026-12-09 `origin/main` is at `d06abd0` (the empty `Economicon.Sim` project); none of
`m1-world-schedule`, `m1-table-stores-hashing`, `m1-entities` or `m1-determinism-analyzers` is on it. T8 to
T10 are planned unblocked and each starts by merging `origin/main`: if the child it needs is not there, the
session sets `blocked_by` to "waits on `<child>` reaching main" and stops or works another task (goal.md,
*Waiting on other lanes*). A later session that finds such a `blocked_by` fetches, checks whether the child
has landed, and clears it if so. No stand-in world, store or `core-load` is built to fill a wait.

**Owner's questions.** None is parked at planning. One is known to come: the diagnostics budget's number,
proposed by T10 from its measurements (goal.md, *Owner decides*); no number goes into code before the answer.
A missed 8-to-1 ratio (T1, T4) or a `diag-load` miss (T5 to T7) would be parked with measurements, not tuned
around, re-recorded or loosened.

**Files the plan expects to change outside `src/` and `tests/` code:** `src/**/PublicAPI.Unshipped.txt`
(granted by goal.md), `benchmarks/baselines.jsonl` (new rows only: `jobs-load` at 1 and 8 threads, the three
8-world variants; no existing row is re-recorded). No process file is needed by any task.

Four assumptions are logged in questions.md (A1 to A4).
