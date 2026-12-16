# Progress

## 2026-12-15, planning: planned 10 tasks

Ten tasks rather than the usual six to eight, for the reason goal.md gives itself ("About 10 tasks", *Risks and
unknowns*: "Plan each function family, the bans, the reference and the bench as separate tasks"). The work is
four independent pieces of machinery (the spike and the fused-arithmetic test, the wide test reference, the
library with its source and fingerprint tests, the ban list) plus four function families, each of which is a
session's worth of method, coefficients, accuracy, special values, fingerprint and allocation tests. Grouping
any two families into one task would put two sets of approximations and two sets of accuracy runs in one
session, which is the context size the goal warns about.

Order and why:

- **T1 first, as a spike of its own.** Every function in the goal rests on plain `float` and `double`
  arithmetic being neither contracted into a fused multiply-add nor evaluated wider. If that were false no
  function here could keep its promise, so the risk is big enough to prove before any function is written
  (plan-goal step 3). The fused-arithmetic test ships with the spike so the record is backed by a test. T1 also
  produces the two lists the rest of the goal consumes: the members to ban (T8) and the planet simulation's
  input ranges (T3 to T7, T9).
- **T2 before every accuracy test.** The reference is test-only and independent of the library, so it can be
  built while the library does not exist yet, and nothing after it can claim an error bound without it.
- **T3 creates the library** (the owner has answered where it lives) together with the first function family,
  so no task is a layer with nothing working on top of it. `Exp`, `Log` and `Log10` are one task because they
  share the scaling by a power of two and the split of ln 2, and `Log10` is `Log` times a constant pair.
- **T4 to T7, one function family each,** hardest first after the shared machinery exists: `Pow` (T4) is the
  budget risk, trigonometry with exact reduction over the whole range (T5) is the accuracy risk, the inverse
  functions (T6) sit next to T5 in the same area, and the seven `float` functions (T7) come last because each
  mirrors a `double` function already proved.
- **T8 (the bans) after T3,** because the ban messages have to name the real class, and before T9 so the game
  repo is checked against the final ban list.
- **T9 (the bench) after every function exists,** so the baseline is recorded once for a finished scenario and
  never re-recorded, which would be the owner's call (questions.md, A1). "Measure early" is kept by taking the
  per-call time of every function in its own task, from T4 on.
- **T10 last**, the only task that waits on `m2-tier-a-stores` reaching `main`; everything else runs without it.

No task needs a process file. The owner files the plan expects to change are the ones goal.md grants:
`Economicon.slnx` and the new project file plus `PublicAPI.Unshipped.txt` (T3), `.github/workflows/ci.yml` if
the NativeAOT job does not already cover the fused-arithmetic check (T1), `quality/BannedSymbols.Sim.txt` (T8),
and `benchmarks/baselines.jsonl` with any affected `.verified.*` golden (T9).

Machinery the plan found and expects to be reused rather than rebuilt: `tests/Economicon.Core.Tests/
AccuracyReference*.cs` (a `BigInteger` fixed-point reference at 128 fraction bits with a stated uncertainty),
`tests/Economicon.Core.Tests/Fixed64FingerprintTests.cs` (a slow full fold with a fast-tier sample of the same
inputs), `tests/Economicon.Quality.Tests/NoFloatingPointInFixedMathTests.cs` (a test that reads sources),
`tests/Economicon.Quality.Tests/SimBannedCallTests.cs` (a fixture build that must fail with only RS0030), and
`src/Economicon.Cli/EngineTrail.cs` with `NumberRows.cs`, where a new section is compared by the three OS jobs,
the NativeAOT job and the compare-trails job with no workflow change.

## 2026-12-15 - planning: the gate is red for a reason outside the plan

The fast check is green on build and tests and red on the guard scan, for `work/m2-decimal-math/goal.md`:
the approval (`953f46de`, owner, 2026-12-15, `draft` to `approved`) was committed on this branch, while
`origin/main` still carries the draft. `check.ps1`'s `Test-OwnGoalStatement` only exempts a goal statement the
branch itself introduced, and `main` already has this file at the merge base, so any difference from `main`
counts as a change. No agent action fixes it (goal.md is the owner's, pushing to `main` is blocked), so it is
parked as Q1 and T1 and T2 carry `blocked_by: "Q1"`; every later task depends on one of them, so the goal
waits. The plan itself is unaffected - nothing in it touches goal.md.
