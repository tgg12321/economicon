# Progress

## Planned 20 tasks (plan, 2026-12-08)

`plan.json` holds the plan: the ten *Done when* items of goal.md as outcomes, and 20 tasks whose acceptance
criteria trace back to them.

Order and why:

1. **T1** is the spike goal.md's *Approach* asks for: a throwaway Release prototype times 1,000,000 checked
   Q32.32 multiply-and-adds against the provisional budget, and settles how the 128-bit intermediate is
   reached, before any of the type's surface is built on it. It also answers the risk that `Math.BigMul` sits
   on a banned type (`quality/BannedSymbols.Sim.txt`, which this goal does not grant): if no way that avoids
   it meets the budget, that is a question for the owner, with numbers.
2. **T2 to T4** build `Fixed64` from the exact operations to the rounded ones (multiply, then divide).
3. **T5** lands the fingerprint test as soon as multiply and divide exist, so the three CI machines are
   compared from the first operations on, and gives each operation a fingerprint of its own so that every
   later function adds a row instead of changing an expectation.
4. **T6** turns the spike into the `engine:fixed-math` scenario, measured on the owner's PC.
5. **T7 to T9** add the exact `DMath` functions and the money helpers with the economy-scale tests.
6. **T10** builds the accuracy reference before the approximated functions, because its cost per input
   decides what tier their 100,000-input tests run in; **T11 to T14** then add `Sqrt`, `Exp`, `Log` and
   `Pow`, each with its research record, its measured error bound and its accuracy test.
7. **T15 to T18** add the `engine:dmath` scenario, `ToString` with the JSON form `econ` prints, the test
   that keeps floating point out, and the mod's use of all three with its own scenario.
8. **T19 and T20** record the first baselines on the owner's PC and prove both gates, the sibling game repo
   and CI.

Seven assumptions are logged in questions.md (A1 to A7); no question is parked, so every task is workable.

Owner files: only `src/**/PublicAPI.*.txt`, which goal.md grants. No task touches `quality/`, `.github/`,
`scripts/` or `.claude/`.
