# Progress

## Planned 9 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the thirteen *Done when* items of goal.md (items 1 to 12 and Gates) as outcomes,
and 9 tasks whose acceptance criteria trace back to them. The tasks follow goal.md's *Approach* steps 1 to 8.

Why 9 and not 8: *Approach* step 6 holds two pieces that are each a session's work. The non-throwing forms in
`Economicon.Core` touch every operator and function the rules use and must match the throwing forms bit for
bit (T6); the cross-machine and NativeAOT fingerprint, the CI change, the 8-thread test and the bench with its
baseline are a second piece (T7). Every other step is one task.

Order and why:

1. **T1** chooses the syntax (item 1). It needs nothing in the repo, and it is the part modders see, so it
   comes first with evidence and goes to the owner as an assumption under the 2026-12-09 delegation.
2. **T2** is the speed spike goal.md asks for before the compiler: about 1.5 ns a node with every operation
   overflow-checked and no runtime code generation is the risk that could stop the goal. It also measures a
   failure reported without an exception, the second risk. Throwaway code; the record carries what T5 to T7
   build from (questions.md, A2).
3. **T3** parser with limits and the fuzz test (item 2). **T4** type checker and the value catalogue (item 3).
4. **T5** compiler, evaluator and printer (items 4 and 8); the fingerprint lands with it and grows.
5. **T6** failures and the Core addition (item 5). **T7** same bits everywhere, 8 threads, `rules-load` and its
   first baseline (items 4, 6, 7).
6. **T8** rules in def files and stage (d) errors (items 9, 10). **T9** the mod's rule, the CLI print and the
   gates (items 11, 12, Gates).

Where each outcome is proved: 1 in T1; 2 in T3; 3 in T4; 4 in T5 (bit-identical, 0 bytes), T6 (failing
expressions compared) and T7 (8 threads); 5 in T6 and T7; 6 in T5, T6 and T7; 7 in T2 (spike) and T7; 8 in T5;
9 and 10 in T8; 11 and 12 in T9; Gates in T7 (CI with the NativeAOT check) and T9.

Waiting on other goals (not owner questions): T8 and T9 need `m3-content-packs` and `m3-defs-binding` on
`main`. Neither is there today (`origin/main` is at `cb2ec8b`, both exist only as goal branches). The task that
reaches them merges `origin/main`, and if they are still missing sets `blocked_by` to goal.md's reason text and
stops; the orchestrating session restarts the autopilot when they land. T1 to T7 need only what is on `main`
now: the empty `Economicon.Content` project, `m1-fixed-math`, `m1-measurement` and `m1-determinism-analyzers`.

Open files the tasks change, each with its reason when it happens: `src/Economicon.Content/PublicAPI.Unshipped.txt`
(T3 to T5, T8), `src/Economicon.Core/PublicAPI.Unshipped.txt` (T6, the non-throwing forms only),
`.github/workflows/ci.yml` (T7, the rules fingerprint in the NativeAOT job), `benchmarks/baselines.jsonl` (T7,
a first entry for `rules-load`, nothing re-recorded). No task needs a process file or a package.

Assumptions made while planning are in questions.md (A1 to A3). No question is parked for the owner.

Before the first code lands, T3 records the fast and the full gate's wall time, so the summary can state the
gate's time before and after the goal (goal.md *Performance*).
