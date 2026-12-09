# Progress

## Planned 9 tasks (plan, 2026-12-09)

`plan.json` holds the plan: the 11 *Done when* items of goal.md copied verbatim as outcomes, and 9 tasks whose
acceptance criteria trace back to them. Four tasks can be worked now (T1 to T4); five wait on other children
reaching `main` and carry that reason in `blocked_by` (goal.md, *Approach*, step 0: this is not an owner
question).

**Why 9 and not 8** (`plan-goal` allows up to 10 with a reason). goal.md's *Approach* asks for four tasks that
need nothing new (step 1 research, step 2 registration and checking, step 3 overflow) plus five [waits] tasks
(step 4), which is 8 if steps 2 and 3 are one task each. Step 2's own *Done when* item, "Registering and
checking invariants", carries seven checkable sub-items (registering, listing, the interval, when checks run,
the cost of a passing check, a failed check, checks off), well past the five-criteria limit for one task, so it
is two: **T2** registers and lists them and takes the interval, **T3** runs them and reports a failure. Nothing
else was split.

Order and why:

1. **T1** is *Approach* step 1, the spike, and it is first because every later task is built on what it
   decides: the registration call, the invariant's shape, where in the tick a check runs, the failure
   exception's fields, and the engine's overflow ID. It also measures what catching overflow round the tick's
   system loop costs on `engine:schedule-load` before that handler is built, which is goal.md's *Risks and
   unknowns* item "Catching overflow in the tick". The prototype is throwaway, in git-ignored `tmp/t1/`.
2. **T2** is the registration surface and what can be read back off a built world (the list in check order,
   the interval), with the duplicate-ID load error. It leaves the repo green and useful on its own: a module
   can state its invariants and an agent can read them off `World`, before any of them runs.
3. **T3** turns checking on: the interval's tick arithmetic, the one point in the tick, the public failure
   exception over every invariant that failed in that check, the engine-error path for anything that is not an
   overflow, and the 0-byte proof of a passing check.
4. **T4** is *Approach* step 3: overflow reported through the same exception, with a test per source
   (`Fixed64`, a `DMath` money helper, `checked long`, an invariant), the checks-off behavior, TestMod's
   invariant and overflow in-process (the whole "A mod can use it (in-process)" item, which the mod reaches
   through the public API alone), and the `--against` bench judgement that proves the handler cost nothing.
   The game repo's full check runs here too, because this is the last task whose public API additions are not
   waiting on another child.
5. **T5 to T9** are *Approach* step 4's five tasks in its order: the shared debug switch with read-only
   invariants and overflow in a job chunk (`m1-table-stores-hashing`, `m1-jobs`); the budget scenario and its
   first baseline (`m1-acceptance`); the report fields, scenario settings and exit codes (`m2-run-reports`);
   the bundles themselves (`m2-replays`, `m2-run-reports`); and the bundle form of `econ replay` with fuzzed
   reading and TestMod's failure through the CLI (`m2-replays`, `m2-run-reports`).

**Outcome coverage.** Item 1 → T2, T3. Item 2 → T4. Item 3 (a mod in-process) → T4. Item 4 (gates) → the game
repo's full check in T4 and again in T9; the full check here and CI on the branch are confirmed once by
`finish-goal`, which is why there is no gate-only task. Item 5 → T5. Item 6 → T5. Item 7 → T6. Item 8 → T7.
Item 9 → T8. Item 10 → T9. Item 11 → T9.

**Owner files the tasks will change** (goal.md, *Owner files this goal may change*; each with a one-line reason
in this file when it happens):

- `src/Economicon.Sim/PublicAPI.Unshipped.txt` in T2 (the registration call, the invariant's shape, the world's
  list, the interval) and T3 (the failure exception), and in the [waits] tasks for the bundle reader and writer.
- `benchmarks/baselines.jsonl` in T6, for the first baseline of this goal's bench scenario on the owner's PC
  only. No existing baseline is re-recorded.

No process file is needed by any task.

**Nothing parked for the owner.** goal.md's header says no choice here clears the owner's bar, and every
[waits] task is blocked by upstream work rather than by a question. questions.md holds one assumption (A1) from
planning; the rest come out of T1's decision records.
