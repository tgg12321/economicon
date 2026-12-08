# Progress

## Planned 18 tasks (plan, 2026-12-08)

`plan.json` holds the plan: the nine *Done when* items of goal.md as outcomes, and 18 tasks whose acceptance
criteria trace back to them.

Order and why:

1. **T1** is the spike goal.md's *Approach* step 1 asks for: a throwaway Release prototype times at least two
   real counter-based candidates on the `rng-draws` shape (a fresh stream derived for every draw) and screens
   each for correlation between neighbouring keys, before any public surface is built on one. The keying
   scheme is settled in the same task because the neighbour screens measure the function and the keying
   together, not apart.
2. **T2 to T4** build the namespaced ID before the streams, because a stream is keyed by a system's ID: the
   rule and parsing, then ordinal order and the 64-bit key, then the engine's existing `pack:name` checks
   move onto the same rule.
3. **T5 to T7** build the stream and its three draw kinds, the 64-bit draw first because the range draw and
   the `Fixed64` draw both sit on it.
4. **T8** lands the fingerprint as soon as all three draw kinds exist, so the three CI machines are compared
   from the first draws on, with a row per draw kind so a later piece adds a row instead of changing an
   expectation (questions.md, A3). **T9** adds the quality tests beside it.
5. **T10** measures the entity ID layout and the allocator's reuse order before either is written, because
   later children read that layout (goal.md, *Risks and unknowns*); **T11 and T12** then build the type, the
   allocator, its limits and its soak.
6. **T13** adds the allocator's fingerprint row and the test that keeps floating point, `System.Math` and
   `System.Random` out of all three.
7. **T14 to T16** add the two engine scenarios and the mod's use of all three with its own scenario;
   **T17** records the first baselines on the owner's PC and **T18** proves both gates, the sibling game
   repo and CI.

Five assumptions are logged in questions.md (A1 to A5); no question is parked, so every task is workable.

### Two risks goal.md lists are already retired, before any task runs

- ***Approach* step 0 is done.** This branch already carries the merge of `main` that brought
  `m1-fixed-math`: `Fixed64` is in `Economicon.Core` as a Q32.32 `readonly struct` with `Zero`, `One`,
  `MinValue`, `MaxValue`, `Epsilon`, the comparisons, `Raw` and `FromRaw(long)`. No task waits on it, and
  goal.md's grant to declare a raw-bits constructor is not needed, because `FromRaw` is the shipped way in.
  T7 records that in its own decision record, where the `[0, 1)` draw uses it.
- **The 64x64->128-bit product does not need the banned `System.Math`.** `Fixed64.WidenedProduct`
  (`src/Economicon.Core/Fixed64.Multiply.cs`) already takes it with `(UInt128)(ulong)left * (ulong)right`
  plus two sign corrections, and `m1-fixed-math`'s T1 measured that reaching the same single widening
  instruction on x64 and ARM64. So a candidate that needs a wide multiply is buildable in tier L, and
  `quality/approved-exceptions.txt` (which no goal can grant) is not in the way. T1 states this in its
  record.
