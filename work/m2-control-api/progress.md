# Progress

## 2026-12-15 - Planned 9 tasks
Planned `work/m2-control-api/plan.json` from goal.md: 8 outcomes copied verbatim from *Done when*, 9 tasks.

Nine rather than the usual six to eight because the goal's headline item is one end-to-end drive of a served
world through `econ call` alone, which needs every method in scope; it is a session of its own (T9) rather than
folded into the task that finishes last. Two of its methods (query, watch) and its `econ inspect` cross-check
wait on `m2-queries-watches` reaching `main`, so they are their own task (T8) instead of being spread through
T5 and T6 where a block would stall unrelated work.

**Order** follows goal.md's *Approach* (parser and security first, then the methods, then `econ call`, then the
speed checks), with one change: `econ call` comes before the methods (T4 before T5-T8), because every method's
acceptance is written as an `econ call` request and the client is what proves it without a bespoke test harness.

**Risks first.** *Risks and unknowns* names per-OS access limits, constant-time token checks and fuzzing. T1
researches and proves the access limits (its first criterion is the decision record), and T2 covers the token
comparison and the fuzz run; both come before any method exists. The 5 ms round trip is measured in T7 under
the agent job, with the epic's quieter-PC rule available if it misses.

**What already exists on `main`**, so no task rebuilds it: `ScenarioRun` (`src/Economicon.Cli/ScenarioRun.cs:20`)
hosts a world with `AdvanceTick`, `World` and `PlaySession`; `RunFolder` makes the per-run folder the connection
file goes in; `PlaySession.Submit` is the one mutation path for commands and `engine:set-tunable`
(`src/Economicon.Sim/SetTunable.cs`, keyed by `new NamespacedId(id).Key`); `GridStoreImage` and
`FieldRasterizer` draw a grid store's column to a PNG with its scale; `WorldSnapshot` and `econ replay` are
there; `Economicon.Net` sets no sim tier, so the listener's threads and sockets are legal there, while
`Economicon.Session` is tier L (`Stopwatch` and `Console` banned), so the round-trip clock in T7 lives outside
it. The fuzz tests in `tests/Economicon.Content.Tests/*FuzzTests.cs` are the in-repo pattern T2 follows, so no
new package.

**Parked:** Q1 (T8, T9) - `m2-queries-watches` is not on `main`, so state queries, watches and `econ inspect`
are not available to this branch. T1-T7 are unblocked and cover the other six *Done when* items.

**Files tasks will change that `check.ps1` notes for review:** `PublicAPI.Unshipped.txt` in `Economicon.Net`
(T1) and `Economicon.Session` (T2) for the listener and parser surfaces, and the bench baselines file in T7 for
the new `core-load` under `econ serve` scenario's first baseline. Each gets its one-line reason in progress.md.
