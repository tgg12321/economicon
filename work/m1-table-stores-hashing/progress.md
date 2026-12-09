# Progress

## Planned 9 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the eight *Done when* items of goal.md as outcomes, and 9 tasks whose acceptance
criteria trace back to them.

Order and why:

1. **T1** is the spike goal.md's *Approach* step 1 and *Risks* ask for, as its own task: the package from
   tier L `Economicon.Sim`, reached by `econ` through a first `hash-load`, so the NativeAOT job and the three
   OS jobs judge it on day one (item 8's NativeAOT clause); and the byte-form decision record, measured on
   `hash-load`'s shape, before any public surface is built on it (item 2's record). The record also settles
   the column type list, the seed and how a store's own write calls mark it written (items 1 and 3).
2. **T2** builds the store interface and the table store (item 1). **T3** adds the byte form and the hash to
   the interface with the fixed-input constants, so CI compares the three machines from the first hash on
   (item 2).
3. **T4** holds items 3 and 4 together: the hash count and the skip are a few lines whose proof at size is
   `hash-load`'s unwritten store, so the scenario's final shape, its budget and its first baseline land with
   them.
4. **T5 to T9** need `m1-world-schedule` on `main` and are planned last, in goal.md's order. They start out
   blocked with "waits on `m1-world-schedule` reaching main" (it is not on `main` today; questions.md, A4).
   **T5** registers stores and **T6** adds declared reads and writes, the access check, written marks and
   the guard against a write outside a system's run (item 5). **T7** builds the trail and **T8** the final
   state hash, the `econ bench --json` fields and the `schedule-load` check (item 6). **T9** is the mod
   (item 7) and carries the sibling-repo gate and the gate times (item 8).

**Why 9 tasks and not 8.** Items 5 and 6 are each too large for one session of five criteria: item 5 is
registration plus a mechanism choice with three parts (declaring, switching the check, writes outside a
run), and item 6 is the trail with six test groups plus the report fields and a budget check. Each is split
in two. Items 3 and 4 share a task to pay for it.

**Item 8 has no task of its own** (plan-goal: no task that only re-runs gates). Its parts: the NativeAOT
proof is T1's; CI on the three machines is T1's and T3's and is confirmed once more by `finish-goal`, as is
`check.ps1 -Full` here; the `../tradegame-game` gate, the gate times and the `m1-determinism-analyzers`
clause are T9's. Whichever session's merge of `origin/main` first brings `m1-determinism-analyzers` in fixes
what its rules find (goal.md, *Waiting on other lanes*).

**Settings and declared files the tasks change, each with a reason in its own entry:**
`quality/Packages.props` (the granted package, T1), `src/Economicon.Sim/Economicon.Sim.csproj` and
`src/Economicon.Cli/Economicon.Cli.csproj` (references, T1), `src/Economicon.Sim/PublicAPI.Unshipped.txt`
(T2 to T8), and whatever public API, JSON context or golden file the new report fields touch (T4, T8).
No task needs a process file.

Lanes at planning time: `origin/main` has the empty `Economicon.Sim` (d06abd0), so T1 can start.
`origin/goal/m1-world-schedule` holds only its goal.md so far.
