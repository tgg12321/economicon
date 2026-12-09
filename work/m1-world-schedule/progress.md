# Progress

## Planned 10 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the nine *Done when* items of goal.md copied verbatim as outcomes, and 10 tasks
whose acceptance criteria trace back to them.

**Why 10 and not 6 to 8** (`plan-goal` allows up to 10 with a reason): goal.md's *Risks and unknowns* ends with
"Context size. Plan the spike, the sort, the path for later kinds of parts and the bench report as separate
tasks", which names four of them outright, and its *Approach* lists ten steps. Three *Done when* items carry
five or more checkable criteria each on their own ("Systems, phases and one order", "The world", "Room for the
next kinds of parts"), so folding any two of them into one task would pass the five-criteria limit. The split
below keeps every task a vertical slice that leaves the repo green.

Order and why:

1. **T1** is *Approach* step 1, the spike, and it is first because three sibling lanes build against what it
   decides: the registration surface, how `Register` reaches the world's services, and the public path for
   later kinds of parts (goal.md, *Risks and unknowns*, "Parallel lanes build against this surface"). It also
   measures per-system timing on the 200-system shape before any public shape is fixed, because 200 systems in
   a 50 us median leave about 250 ns each and two timestamps per system are a real share of that.
2. **T2** builds modules, their dependency order and their three load errors; **T3** adds systems, the six
   phases, the constraint sort and its four load errors, with a tick that runs them, so the hand-written
   12-system fixture is proved as soon as the order exists. The sort is its own task because goal.md asks for
   it to be, and because it carries a decision record of its own.
3. **T4** fills in what the world owns and hands out (the seed, the clock, the allocator, the services
   `Register` gets, `SystemContext`); **T5** adds the per-tick instruments (metric sampling in `Publish`,
   per-system timing, the interleaved-worlds check and the 0-byte allocation test). T4 before T5 because the
   timing needs the host `TimeProvider` the world is handed, and the interleaving check needs the samples.
4. **T6** is the public path for later kinds of parts and its throwaway test-only kind, placed after the world
   runs so the engine step can be proved in its order against a phase's systems.
5. **T7** moves `DiagLoad` and `econ diag` onto a `World` (the M0 follow-up) and judges `diag-load` against
   the main commit this branch merged; **T8** adds `engine:schedule-load` and the per-system run order and
   times in `econ bench --json`. T8 follows T7 because the report path must carry both world scenarios.
6. **T9** gives TestMod a module of its own placed between two engine systems, which needs T7's engine module,
   and lists `Economicon.Sim` in `econ info`.
7. **T10** is last and starts blocked with the reason "waits on `m1-determinism-analyzers` reaching main"
   (goal.md, *Waits on other lanes*; not an owner question). It merges that lane once it is on `main`, cleans
   up what the six rules report, and proves both gates, the sibling game repo and CI. The other nine tasks run
   meanwhile; until then the code is written as `.claude/rules/determinism.md` asks, so the merge finds little.

The empty `Economicon.Sim` project and its test project are already on `origin/main` (commit `d06abd0`), which
this branch is built on, so *Approach* step 0 needs no merge of `origin/goal/m1-sim-scaffold`.

Settings, golden and declared-API files the plan expects to change, each the agent's to make with a one-line
reason here (goal.md, *Owner files this goal may change*): `src/Economicon.Sim/PublicAPI.Unshipped.txt` and
`src/Economicon.Core/PublicAPI.Unshipped.txt` for the new public members (T2 to T9), and the tests the world
changes a value, order or API of - `TestModTests`, `DiagCommandTests`, `DiagLoadTests`, `EngineSuiteTests` and
`InfoCommandTests` (T7 to T9). No process file is touched.

The plan-level assumptions are in questions.md (A1 to A4). No question is parked for the owner.
