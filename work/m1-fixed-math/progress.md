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

## T1: the checked Q32.32 multiply spike (2026-12-08)

A throwaway prototype under git-ignored `tmp/t1/` (A2) timed 1,000,000 Q32.32 multiply-and-adds per pass,
25 measured passes after 5 warm-up passes, Release, `TieredCompilation` false as the engine sets it, on the
owner's PC (Ryzen 9 9950X3D, Windows 11 26200, x64, .NET 10.0.15). Every way was first checked against a
`BigInteger` reference on 80,018 input pairs, including exact halves either side of zero and the `MaxValue`
and `MinValue` edges, so no timing below is of a wrong answer. Every loop allocates zero bytes.

The loop generates both operands from one LCG step so it measures arithmetic and not memory: `x` spans 40
bits signed and `y` 32 bits positive, which makes the true product exceed 64 bits every iteration (so the
128-bit intermediate is always needed) while keeping a million accumulated results inside a `long`. The
discarded 32 bits are unbiased, so a rounding test on them is mispredicted about half the time, as it would
be in real use.

### Decision: how a checked Q32.32 multiply reaches 128 bits and rounds (T1, 2026-12-08)

**Options**

| Way to 128 bits | truncate, unchecked | truncate, checked | round + checked (best rounding) |
|---|---|---|---|
| `UInt128` multiply, signed by hand | 1.106 ms | 1.351 ms | **1.650 ms** |
| `Math.BigMul` (banned in tier L) | 1.105 ms | 1.354 ms | 1.650 ms |
| `Int128` multiply | 1.172 ms | 1.411 ms | 1.722 ms |
| 32-bit halves multiplied as `ulong` by hand | 1.803 ms | 2.046 ms | 2.309 ms |
| `Int128` arithmetic throughout (no halves) | 1.172 ms | - | 7.238 ms |
| plain `long`: `acc += x * y`, wraps | 0.761 ms | - | - |
| plain `long`: `acc += (x * y) >> 32`, wraps | 0.770 ms | 0.835 ms | - |

Medians of 25 passes. Median to fastest pass is under 1% on every row; fastest to slowest reaches 6.7% on
the noisiest row, because the owner games on this PC while agents work. Repeating the whole run moves the
chosen way between 1.650 and 1.701 ms, which leaves the verdict below unchanged (75% margin at the slowest).
Full table in the measurements below.

1. **`UInt128` multiply with the signed correction written by hand.** `(UInt128)(ulong)a * (ulong)b` for the
   unsigned product, then `high - ((a >> 63) & b) - ((b >> 63) & a)`, which is the correction
   `Math.BigMul(long, long, out long)` applies. Names no banned symbol. Generated code: one `mulx` for the
   64x64 product, then two `sar`, two `and` and two `sub` for the sign.
2. **`Math.BigMul`.** Identical to (1) within noise (1.650 vs 1.650 ms), and the generated code is the same
   shape, because `UInt128.operator *` is itself written on `Math.BigMul` in the runtime. It is banned in
   tier L by `quality/BannedSymbols.Sim.txt`, which this goal does not grant.
3. **`Int128` multiply.** 4% slower (1.722 ms): its unchecked `operator *` routes through
   `UInt128.operator *`, whose generic form adds the two cross terms of the upper halves. Sign-extended
   operands make those two `imul` instructions pure waste, visible in the generated code.
4. **The 32-bit halves by hand.** 40% slower (2.309 ms): four `imul` and the carry chain instead of one
   `mulx`. Its only argument would be a platform with no widening multiply, which neither x64 nor ARM64 is.
5. **`Int128` arithmetic throughout** (shift and compare the `Int128` rather than its halves) is 4.4x the
   cost (7.238 ms) and alone misses the budget. The 128-bit shift and the two 128-bit range comparisons are
   each several instructions; splitting into `high`/`low` at once avoids all of them.

**How the rounding is written, and what it costs.** Testing the discarded bits directly
(`rest > 2^31 || (rest == 2^31 && odd)`) costs **+2.84 ms** on top of the checked truncating multiply
(1.351 -> 4.193 ms): the test splits about half and half and is mispredicted, which alone would eat most of
the budget. Writing the same test branchlessly is worse (+3.94 ms, 5.292 ms): it serialises the accumulator's
dependency chain, which the branchy version lets the CPU speculate past. What works is adding 2^31 to the
128-bit product before the shift, which makes the shift round half **up**, and then correcting the one case
that leaves wrong - an exact half whose nearest even neighbour is below - behind a test that 1 input pair in
2^32 reaches and the CPU predicts not-taken: **+0.30 ms** (1.351 -> 1.650 ms), 9.5x cheaper than the direct
test and exactly as correct, confirmed against `BigInteger` on all 80,018 pairs including the hand-picked
halves. The carry out of the half-add is branchless in the generated code (`add`, `cmp`, `setb`, `movzx`,
`add`).

**How the check is written, and what it costs.** The 128-bit product shifted right 32 is
`high * 2^32 + (low >> 32)`, which fits in a `long` exactly when `high` fits in an `int`, so the whole range
check is `if (top != (int)top) throw` - three instructions (`movsxd`, `cmp`, `jne`), predicted not-taken.
It costs **+0.25 ms** over unchecked (1.106 -> 1.351 ms). Overflow is thrown explicitly, not by `checked`,
so Debug and Release behave the same (A5). The checked add is
`s = a + b; if (((a ^ s) & (b ^ s)) < 0) throw` - five instructions - and costs +0.065 ms on plain `long`
(0.770 -> 0.835 ms).

**Sources**
- `Math.BigMul` overloads and versions: https://learn.microsoft.com/en-us/dotnet/api/system.math.bigmul -
  the `out` overloads are .NET 5+, the `Int128`/`UInt128`-returning ones .NET 9+.
- `Math.cs` in the runtime:
  https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Math.cs -
  `BigMul(ulong, ulong, out ulong)` uses `X86Base.X64.BigMul` on x64 and `ArmBase.Arm64.MultiplyHigh(a, b)`
  plus `a * b` on ARM64; the `Int128`-returning overload delegates to the `out` overload. The source's own
  comment says `X86Base.X64.BigMul` is more performant than `Bmi2.X64.MultiplyNoFlags`.
- `UInt128.cs`:
  https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/UInt128.cs -
  `operator *` is `Math.BigMul` on the lower halves plus the two cross terms. This is why (1) and (2) are the
  same speed, and why (1) gets the ARM64 intrinsic path too without naming the banned type.
- `Int128.cs`:
  https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Int128.cs -
  unchecked `operator *` casts to `UInt128` and multiplies there, which is the source of (3)'s two extra
  `imul`.
- https://github.com/dotnet/runtime/issues/11782 ("Bmi2.MultiplyNoFlags issues", open, milestone Future) -
  the low half of the widening multiply is forced to memory. Still true in .NET 10.0.15: every variant's
  generated code here, `Math.BigMul` included, shows `lea`, a store of the `mulx` low result and a reload. It
  costs all the ways equally, so it does not change the choice, and it cannot be avoided from C#.
- The generated code itself, dumped with `DOTNET_JitDisasm` on .NET 10.0.15 in this session, is the evidence
  for the instruction selection above; no source found states whether the JIT folds these paths to one
  instruction, so it was read rather than assumed.

**Chosen:** (1), the `UInt128` multiply with the signed correction by hand, the half-add rounding with the
predicted tie fixup, and the `high != (int)high` range check. It is the fastest way measured, it ties the
banned `Math.BigMul` exactly, and because `UInt128.operator *` is written on `Math.BigMul` in the runtime it
inherits the ARM64 `MultiplyHigh` path as well, so no exception to `quality/BannedSymbols.Sim.txt` has to be
asked for. Whether the `out` parameter of a `(high, low)` helper is kept makes no difference (1.650 vs
1.648 ms), so T3 may shape the helper for readability.

**Against the budget:** goal.md *Performance* allows a median of **6.9 ms** for 1,000,000 overflow-checked
`Fixed64` multiply-and-adds. The chosen way measures **1.650 ms**: a margin of **76%** (the budget is 4.2x
the measured time). No question for the owner, and no banned symbol needed. Against the same loop on plain
`long` (0.761 ms, which wraps silently), the exact, rounded, overflow-checked version costs **2.2x**.
The whole multiply-and-add is about 28 instructions with one `mulx`, and allocates nothing.

**Measurements (full table).** Medians of 25 passes of 1,000,000 multiply-and-adds, Release, owner's PC:

| what | median ms | min ms | max ms | ns/op |
|------|-----------|--------|--------|-------|
| plain long: acc += x * y (wraps, no shift) | 0.761 | 0.757 | 0.770 | 0.76 |
| plain long: acc += (x * y) >> 32 (wraps) | 0.770 | 0.762 | 0.786 | 0.77 |
| plain long: checked add of (x * y) >> 32 (wraps) | 0.835 | 0.828 | 0.841 | 0.84 |
| Int128 multiply: truncate, unchecked | 1.172 | 1.169 | 1.175 | 1.17 |
| Int128 multiply: truncate, checked | 1.411 | 1.406 | 1.418 | 1.41 |
| Int128 multiply: test the discarded bits, unchecked | 4.448 | 4.378 | 4.566 | 4.45 |
| Int128 multiply: test the discarded bits, checked | 4.285 | 4.241 | 4.388 | 4.29 |
| Int128 multiply: test them without a branch, checked | 5.137 | 5.119 | 5.237 | 5.14 |
| Int128 multiply: add a half, unchecked | 1.488 | 1.483 | 1.495 | 1.49 |
| Int128 multiply: add a half, checked | 1.722 | 1.716 | 1.732 | 1.72 |
| 32-bit halves by hand: truncate, unchecked | 1.803 | 1.798 | 1.819 | 1.80 |
| 32-bit halves by hand: truncate, checked | 2.046 | 2.042 | 2.083 | 2.05 |
| 32-bit halves by hand: test the discarded bits, unchecked | 4.829 | 4.812 | 4.940 | 4.83 |
| 32-bit halves by hand: test the discarded bits, checked | 5.391 | 5.380 | 5.413 | 5.39 |
| 32-bit halves by hand: test them without a branch, checked | 5.839 | 5.818 | 5.877 | 5.84 |
| 32-bit halves by hand: add a half, unchecked | 2.089 | 2.084 | 2.095 | 2.09 |
| 32-bit halves by hand: add a half, checked | 2.309 | 2.281 | 2.434 | 2.31 |
| UInt128 multiply, signed by hand: truncate, unchecked | 1.106 | 1.102 | 1.111 | 1.11 |
| UInt128 multiply, signed by hand: truncate, checked | 1.351 | 1.345 | 1.418 | 1.35 |
| UInt128 multiply, signed by hand: test the discarded bits, unchecked | 3.961 | 3.950 | 4.076 | 3.96 |
| UInt128 multiply, signed by hand: test the discarded bits, checked | 4.193 | 4.182 | 4.306 | 4.19 |
| UInt128 multiply, signed by hand: test them without a branch, checked | 5.292 | 5.279 | 5.322 | 5.29 |
| UInt128 multiply, signed by hand: add a half, unchecked | 1.429 | 1.426 | 1.437 | 1.43 |
| **UInt128 multiply, signed by hand: add a half, checked (chosen)** | **1.650** | 1.644 | 1.693 | 1.65 |
| Math.BigMul (banned in tier L): truncate, unchecked | 1.105 | 1.102 | 1.115 | 1.11 |
| Math.BigMul (banned in tier L): truncate, checked | 1.354 | 1.350 | 1.372 | 1.35 |
| Math.BigMul (banned in tier L): test the discarded bits, unchecked | 3.975 | 3.953 | 4.014 | 3.97 |
| Math.BigMul (banned in tier L): test the discarded bits, checked | 4.200 | 4.192 | 4.236 | 4.20 |
| Math.BigMul (banned in tier L): test them without a branch, checked | 5.003 | 4.980 | 5.090 | 5.00 |
| Math.BigMul (banned in tier L): add a half, unchecked | 1.427 | 1.421 | 1.436 | 1.43 |
| Math.BigMul (banned in tier L): add a half, checked | 1.650 | 1.644 | 1.655 | 1.65 |
| the chosen way again, without the (high, low) out parameter | 1.648 | 1.642 | 1.679 | 1.65 |
| Int128 arithmetic throughout: truncate, unchecked | 1.172 | 1.167 | 1.181 | 1.17 |
| Int128 arithmetic throughout: round half to even, checked | 7.238 | 7.218 | 7.312 | 7.24 |

**What was looked at, beyond the tests.** The prototype prints its own cross-check and table (above), and
the generated x64 code for the chosen loop was read with `DOTNET_JitDisasm`: one `mulx`, the six-instruction
sign correction, the branchless half-add carry, and the two range tests as predicted-not-taken branches. No
engine code exists yet for `econ` to show, so there was nothing to query through the CLI; T6 puts this loop
behind `econ bench` where the owner can run it.

**Reviewer.** PASS on the first pass, with four nits, all taken: the measured-tick count's reason was off by
one (100 ticks already keep the 99th percentile off the slowest; 101 is the first *odd* count that does, and
an odd count is what puts the median on the middle tick, which is the better reason - the constant stands);
the tick's comment overstated its operands ("up to 2⁸ in either sign" for a left in [-128, 128), and "needs
more than 64 bits on every iteration" where a small left fits in 64); the new slow test's comment claimed
running the scenario beside `diag-load` would buy nothing, when the `diag-load` test hands the whole suite and
so runs it anyway - the comment now says what the test is really for, and the second run costs about a second
of the full gate; and this session's `status.md` time was earlier than T5's, which is the next note below.
The reviewer also recomputed all three sum constants from an independent model of the loop written in Python
and got the same three numbers, confirmed every one of the 106 million iterations stays inside a `long` so the
pass cannot throw, re-ran the full gate (`GREEN in 73.0s`) and reproduced the scenario's numbers
(median 1.328 ms, 0 bytes).

**Follow-ups noticed (not tasks)**
- T5's `status.md` carried `2026-12-08T09:58:00Z`, which was ahead of the clock: its commit is 09:23:53Z and
  this task's rewrite is the time below. The owner's board will show this update's time as close to T5's
  rather than clearly after it. Nothing to fix here; worth a glance if a later session's time looks to go
  backwards again.
- The low half of the widening multiply is stored to the stack and reloaded in every variant
  (dotnet/runtime#11782, open). It cannot be avoided from C#; if a future runtime fixes it, every `Fixed64`
  multiply gets faster for free and the baseline would improve, not regress.
- ARM64 could not be measured here (the owner's PC is x64). The runtime source shows `UInt128.operator *`
  reaching `ArmBase.Arm64.MultiplyHigh`, so the choice carries over, and T5's fingerprint on the macOS ARM64
  CI job is what proves the results are identical. If ARM64 ever needs its own number, that is a goal of its
  own with a machine to measure on.
- T4 should not write divide in `Int128` arithmetic: the same shape cost 4.4x here.
- The rejected "test the discarded bits" shape also checks the range one corner too strictly: it tests the
  truncated floor, so a true result of exactly `MinValue` reached by rounding up from one step below would
  throw. The chosen half-add shape has no such corner, because it checks the range after the half is added.
  Noted so T3 does not copy the rejected shape; there is nothing to fix in the discarded prototype.

## T2 done: `Fixed64`'s bits, constants and exact operations (2026-12-08)

`Economicon.Core` has a public `readonly partial struct Fixed64`, Q32.32, with the exact operations. Three
source files, 154 lines together: `Fixed64.cs` (the raw bits, the constants, equality and ordering),
`Fixed64.Conversions.cs` (in from `int` and `long`), `Fixed64.Arithmetic.cs` (add, subtract, negate and the
shared overflow throw). Five test files, 943 cases.

**What it holds.** `Raw` gives the raw count of 2⁻³² steps, `FromRaw` takes one; `Zero`, `One`, `Epsilon` (the
smallest step), `MinValue` and `MaxValue` are the constants (A8). `int` converts in implicitly - Q32.32 leaves
32 bits for the whole number, sign included, so the whole numbers it holds are exactly the `int`s, and that
conversion cannot fail - and `long` explicitly, throwing
`Fixed64 conversion from long overflowed: 2147483648 is outside -2147483648 to 2147483647, the whole numbers
it holds.` There is no conversion out to `long`: T8 adds the named calls.

**How it fails.** Each operation tests its own result and throws `OverflowException` naming the operation
(A5), never relying on a `checked` context, so Debug and Release take the same path:
`Fixed64 add overflowed: the exact result is outside the range a Fixed64 holds.` The add's check is T1's
`((left ^ sum) & (right ^ sum)) < 0`, three instructions predicted not-taken; subtract is its mirror on the
operands' signs; negate throws only at `MinValue`, which two's complement leaves without a negation.

**Evidence**
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 70.8s` (Release; build 9.7s, tests 60.5s, guard
  scan 0.5s). The fast Debug gate: `GREEN in 11.8s`. The same 943 `Fixed64` cases pass in both, which is what
  proves the overflow throws in a Debug and in a Release build - the checks are explicit, so there is no
  build-dependent path to differ.
- The reference is `Int128`, which holds every sum, difference and negation of two `long`s exactly, so it says
  both which result is right and whether there is one at all (`Fixed64Reference.TheResultOf`). Add and
  subtract run over all 225 pairs of a 15-value spread: both ends of the range and one step inside each, the
  steps around zero and around one in both signs, and two values with bits spread through the whole word.
  `Fixed64ArithmeticTests.Add_TwoValues_IsTheirExactSumOrThrowsNamingAdd`,
  `Subtract_TwoValues_IsTheirExactDifferenceOrThrowsNamingSubtract`,
  `Negate_AValue_IsItsExactNegationOrThrowsNamingNegate`. The comparisons run over the same pairs against the
  raw `long`s (`Fixed64ComparisonTests`). Three named tests assert the whole overflow message at the exact
  boundary.
- **The tests were watched failing.** Each overflow check was replaced in turn with one that fires on the
  wrong value: the add's gave 46 failures of 468, the subtract's 46, the negate's 3; the reviewer flipped all
  three at once and got 315 failures of 942. The allocation test was shown red by boxing one comparison inside
  the measured loop: 2,400,000 bytes against `Is.Zero`. `GetHashCode() => 0` fails
  `GetHashCode_ZeroAndOne_DiffersBetweenThem` (1 of 2).
- Zero bytes: `Fixed64AllocationTests.TheExactOperations_AfterWarmUp_AllocateNothing`, 100,000 measured runs
  after 1,000 warm-ups through every exact operation, with the accumulated value and the five comparison
  outcomes asserted afterwards so the loop cannot be elided.
- 24 members declared in `src/Economicon.Core/PublicAPI.Unshipped.txt`, the one owner file this goal grants;
  the build fails on any public member that is not there.
- No floating point inside: `git grep -nE "\b(float|double|decimal)\b|System\.Math|\bMath\." --
  src/Economicon.Core/Fixed64*.cs` finds nothing. T17 makes that a test.

**What was looked at, beyond the tests.** `dotnet run --project src/Economicon.Cli -- info --json` reports
`{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},...]}`, so the
new type sits in the tier L assembly and is under the determinism bans by the build, not by review alone.
`econ` has nothing that prints a number yet: T6 puts the multiply loop behind `econ bench` and T16 adds
`ToString` and the JSON form, which is where a `Fixed64` first shows up in the CLI's output.

**Decisions and assumptions.** A8 (the member names) and A9 (the file split) in questions.md. The overflow
mechanism was settled by A5 and the 128-bit path by T1's record above; nothing changed from the prototype,
and T3 still owes the multiply.

**Reviewer.** CHANGES REQUIRED on the first pass: the only `GetHashCode` test compared `Fixed64.One` with
`Fixed64.FromRaw(1L << 32)`, one value against itself, so `GetHashCode() => 0` kept the suite green. Fixed by
adding `GetHashCode_ZeroAndOne_DiffersBetweenThem`, which that constant fails; zero and one are picked
deliberately, because a `long` folds its two halves together and some pairs of different values do hash alike
(raw -1 and raw 0 both hash to 0). The second finding was a nit asking for this entry's A8 and A9.

**Follow-ups noticed (not tasks)**
- The previous status.md said `**Updated:** 2026-12-08T08:12:00Z`, an hour ahead of the commit that wrote it
  (00:55 -06:00 = 06:55 UTC). Corrected in this task's rewrite; nothing else to redo.
- `Fixed64Reference.Raws` is the spread every exact operation is checked over, and T3 to T5 will want the same
  values. If the rounded operations need more (products whose discarded bits are exactly 2⁻³³), they go in
  beside them rather than in a second list.

## T3 done: `Fixed64` multiply, rounded half to even, overflow throwing (2026-12-08)

`Fixed64` multiplies. One new source file, `Fixed64.Multiply.cs` (69 lines, A9's layout): the operator and the
private `WidenedProduct` that reaches 128 bits. One new test file, `Fixed64MultiplyTests.cs`, 266 cases, plus
an allocation test and a reference helper beside T2's.

**How it works.** T1's chosen way, unchanged in shape: the unsigned 64x64 product of the two bit patterns with
the signed correction written by hand (`high - ((a >> 63) & b) - ((b >> 63) & a)`), then half a step added to
the low half with its carry into the high half, then the range check `high != (int)high`, then the one tie that
rounding half up leaves wrong - a product exactly midway whose upper step is odd - stepped down. The shifted
product fits a `long` exactly when `high` fits an `int`, which is why that one comparison is the whole check.

**What changed from T1's prototype.** Nothing in the arithmetic. One thing in how it is compiled, found by
measuring the shipped type rather than trusting the prototype's number: see the decision below.

### Decision: the hot operators are marked for inlining (T3, 2026-12-08)

**Options**

| A million multiply-and-adds a tick, Release, owner's PC | median ms |
|---|---|
| neither operator marked (what T3 first shipped) | 4.998 |
| `operator +` marked `AggressiveInlining` | 3.479 |
| `operator *` marked | 2.156 |
| **both marked (chosen)** | **1.419** |
| T1's prototype, the same arithmetic written straight into the loop | 1.650 |
| plain `long` `acc += (x * y) >> 32`, wraps silently | 0.778 |

Medians of 25 passes of 1,000,000, 5 warm-up passes, Release, `TieredCompilation` false, same loop shape and
same LCG as T1, on the owner's PC. The plain-`long` row reproduces T1's 0.770 ms, so the machine is in the same
state and the rows are comparable with T1's table.

1. **Leave the operators as they are.** Both are a few instructions behind a call the JIT declines to inline at
   its default budget, and the call costs more than the arithmetic does: 4.998 ms, 3.0x T1's prototype, which
   had the same arithmetic written straight into the loop and so was inlined by construction. It still meets
   the 6.9 ms budget, with 28% margin.
2. **Mark the hot operators `[MethodImpl(MethodImplOptions.AggressiveInlining)]`** (chosen): multiply here, and
   add, subtract and negate, which T2 shipped. 1.419 ms, 79% under budget and 14% faster than the prototype,
   because the JIT now also folds the accumulate into the loop. The throw stays in its own `[DoesNotReturn]`
   method, so only the hot path is inlined and the message building is not.

**How the shapes of the carry and the rounding were checked, not assumed.** Two ways of carrying the added
half were timed as plain `long` methods: the explicit `if (rounded < low) high++` and adding the half to the
`UInt128` product itself so its own add carries. They are the same speed (2.342 and 2.336 ms inlined, 2.571 and
2.559 ms behind a delegate), so the explicit one is kept: adding the half before the signed correction is only
correct because the correction is a multiple of 2⁶⁴, which is a step a reader should not have to re-derive.
The cost of a call was isolated the same way: the same arithmetic as a `long`-to-`long` method costs 2.342 ms
inlined against 2.571 behind a delegate.

**Sources:** the measurements above, taken in this session with the engine's own `Fixed64` compiled into a
throwaway probe under git-ignored `tmp/t3/` (A2); and T1's decision record in this file for the arithmetic.

**Chosen:** (2). It is one attribute per operator, changes no behaviour (both gates green before and after),
and it is what T6 will record a baseline against - a baseline taken at 4.998 ms would have been 3.5x worse
than the type can do, and only the owner may re-record one (A6).

**Evidence**
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 74.3s` (Release; build 9.7s, tests 64.0s, guard
  scan 0.6s). The fast Debug gate: `GREEN in 13.5s`. T2's full gate was 70.8s, so this task costs 3.5s.
- The reference is `Int128`, which holds the product of two `long`s exactly (at most 2¹²⁶), so it gives the
  exact answer and not an approximation. `Fixed64Reference.ProductRoundedHalfToEven` is written as
  floor-then-test-the-remainder, deliberately not the shape the operator uses, so the two agreeing says
  something. `Multiply_TwoValues_IsTheirProductRoundedHalfToEvenOrThrowsNamingMultiply` runs it over all 225
  pairs of T2's spread.
- The halves are hand-picked, not left to the sweep: half a step times an odd number is a product whose
  discarded bits are exactly 2⁻³³, and `Multiply_AnExactHalfStep_IsTheEvenNeighbour` takes eight of them -
  four positive and four negative results, each pair of neighbours tried with the even one above and below -
  with the expected step written out rather than computed. `Multiply_AFractionNotMidway_IsTheNearestStep`
  takes one step either side of such a product in both signs, where the nearest step wins outright.
- The ends: `Multiply_TwoValuesNearTheEnds_ThrowsNamingMultiply` over seven pairs of `MaxValue`, `MinValue`
  and one step inside each, asserting the whole message; `Multiply_AValueAtAnEndByOne_IsThatValue`;
  `Multiply_AProductOneStepPastAnEnd_ThrowsNamingMultiply` and
  `Multiply_TheLargestProductsThatFit_AreExact`, which are two times 2⁶² steps and two times one step less,
  so the check is proven exact at the boundary rather than a step either side of it.
- `Multiply_AProductHalfAStepPastTheLowestValue_RoundsToTheLowestValue` is the corner T1's record warned
  about: a product exactly half a step below the lowest value, whose even neighbour is that value, so rounding
  reaches it and there is nothing to throw about. 2⁶⁴ + 1 factors into 274177 and 67280421310721, which is how
  the product is put there.
- **The tests were watched failing.** Five mutations of the operator, one at a time, against all 1,198
  `Fixed64` cases: the added half set to zero (truncate) gave 87 failures; the tie fixup fired on the wrong
  condition, 5 failures, and only the hand-picked halves caught it - the 225-pair sweep stayed green, which is
  why the task asked for deliberate halves; the range check made unreachable, 62 failures; the range check
  moved before the rounding carry, exactly 1 failure, the half-step-past-the-lowest-value corner; one of the
  two sign corrections dropped, 77 failures. The allocation test was shown red by boxing the product inside
  the measured loop: 2,400,000 bytes against `Is.Zero`.
- Zero bytes: `Fixed64AllocationTests.Multiply_AfterWarmUp_AllocatesNothing`, 100,000 measured runs after
  1,000 warm-ups, with the last product asserted afterwards (steps times a whole number is exact, so it is the
  square of the run's number) so the loop cannot be elided.
- One member added to `src/Economicon.Core/PublicAPI.Unshipped.txt`, the one owner file this goal grants.
- No floating point inside: `git grep -nE "\b(float|double|decimal)\b|System\.Math|\bMath\." --
  src/Economicon.Core/Fixed64*.cs` finds nothing. T17 makes that a test.

**What was looked at, beyond the tests.** The probe printed the shipped operator's own Release answers: half a
step times three is raw 6442450944 (3.0 exactly), half a step times one step is raw 0 and times three steps is
raw 2 (both ties, both landing on the even neighbour, one down and one up), `MaxValue` and `MinValue` times one
are themselves, and `MaxValue` times two and `MinValue` squared both print
`Fixed64 multiply overflowed: the exact result is outside the range a Fixed64 holds.` - the message a player or
a modder sees, in a Release build, from the engine's own assembly. `econ` still has nothing that prints a
number: T6 puts this loop behind `econ bench` and T16 adds the printed form.

**Reviewer.** PASS on the first pass, with three nits, all taken: the inlining comment in the multiply quoted
1.408 ms where the table above says 1.419 ms (two numbers for one measurement); this entry said 59 lines for a
69-line file, which is how A9 counts; and the inlining rationale in the exact operations sat above the add's
doc comment though it speaks for all three, so it moved onto the type. The reviewer re-ran the full gate
(`GREEN in 69.4s`), re-ran two of the five mutations and the probe (1.442 ms, the same measurement within
noise), and agreed the attribute on the exact operations belongs to this task rather than a follow-up: the
measurement only became possible once multiply shipped, and T6 records its baseline against the faster number.

**Follow-ups noticed (not tasks)**
- T4's divide and every `DMath` function on the per-tick path want the same attribute, for the same measured
  reason. T6 should report the `fixed-math` scenario's number against the 1.419 ms above.
- `[MethodImpl(MethodImplOptions.AggressiveInlining)]` is now on five operators and will be on more. If it
  spreads to every member, a note in the determinism or performance rules would be worth more than the comment
  repeated on each one; not worth a rule for five.

## T4 done: `Fixed64` divide, rounded half to even, overflow and division by zero throwing (2026-12-08)

`Fixed64` divides. One new source file, `Fixed64.Divide.cs` (74 lines, A9's layout): the operator, the private
`Magnitude` helper and the divide-by-zero throw. One new test file, `Fixed64DivideTests.cs`, 257 cases, plus a
divide allocation test and a second reference helper beside T3's. 1,456 `Fixed64` cases now, up from 1,198.

**How it works.** The two values' magnitudes are taken unsigned and the sign is put back at the end: rounding
to nearest with ties to even is symmetric about zero, so it gives the same answer on the magnitude as on the
signed value, and an unsigned numerator lets the whole 96-bit dividend sit in a `UInt128` with no sign to
carry. The left value's steps shifted up by 32 is the numerator (a quotient of two Q32.32 values has to put
the point back), and `UInt128.DivRem` returns the quotient and the remainder from one division. Twice the
remainder against the divisor decides the rounding, kept inside 64 bits because the remainder is below the
divisor so the subtraction cannot wrap. The step is then added **in 128 bits** and the range is tested on the
magnitude the result will really have, against `2⁶³` for a negative result and `2⁶³ - 1` for a positive one.

**What differs from multiply.** Multiply reaches 128 bits by widening a product; divide has to divide a
96-bit numerator by a 64-bit divisor, which is a different instruction and a different cost (about 8x a
multiply). T1's warning that divide should not be written in `Int128` arithmetic held: that shape is 35%
slower here. Like every other operator, the divide is marked for inlining; see the second decision below,
which corrects what this entry first claimed.

### Decision: how a checked, half-to-even Q32.32 divide reaches 128 bits and rounds (T4, 2026-12-08)

**Options.** Medians of 25 passes of 1,000,000 divides, 5 warm-up passes, Release, `TieredCompilation` false,
on the owner's PC (Ryzen 9 9950X3D, Windows 11 26200, x64, .NET 10.0.15). Two operand shapes, because the
runtime's own fast paths turn on the divisor's width: a divisor under one (in `[2⁻¹, 1)`, the shape of a rate)
and a divisor over one (in `[2, 512)`, the shape of a price). Every way was first checked against a
`BigInteger` reference on 600,694 input pairs - all pairs of a 23-value spread, hand-picked exact ties either
side of zero, and 600,000 generated pairs - so no timing below is of a wrong answer.

Every row of this table comes from one harness, which dispatches through a generic type parameter constrained
to a struct so the JIT compiles the loop once per way. That makes the ways comparable with each other, which
is what this decision needs, but it inlines each way into the loop by construction, so **none of these
numbers is what a caller of the shipped operator pays**. The second decision below measures that separately,
at a plain call site, and the chosen shape costs 11.70 ms there.

| Way to the 96-by-64 division | divisor under one | divisor over one |
|---|---|---|
| **`UInt128.DivRem`, 128-bit range check (chosen)** | **11.86** | **11.85** |
| `UInt128.DivRem`, range check on the 64-bit halves | 11.94 | 11.73 |
| `UInt128 /`, remainder by multiply-and-subtract | 11.98 | 11.90 |
| `UInt128 /` and `%` separately | 14.62 | 14.36 |
| two 64-bit divisions when the divisor is under one | 10.85 | 12.23 |
| `Int128` arithmetic throughout | 15.98 | 15.81 |
| the rounding fixup written without a branch | 12.23 | 12.53 |
| plain `long`: `(a << 32) / b`, truncates and can wrap | 1.32 | 1.33 |

Repeating the whole run moves each row by up to 0.3 ms and changes no verdict. Full table in the
measurements below.

1. **`UInt128.DivRem` with the sign and the rounding by hand** (chosen). One division, and the remainder comes
   out of it.
2. **`UInt128 /` and `%` separately** is 23% slower, and the runtime source says why: both operators are
   written on `DivRem` and each calls it, so asking for the quotient and the remainder separately does the
   division twice. Taking the remainder as `numerator - quotient * divisor` instead (row 3) is within noise of
   `DivRem`, but it is a multiply and a subtract to re-derive something the division already computed.
3. **`Int128` arithmetic throughout** is 35% slower. Its `operator /` negates both operands into `UInt128`,
   divides there and negates back, and `operator %` runs a *second* full division plus a multiply, because it
   is written as `left - (left / right) * right`. That is the same verdict T1 reached for multiply, for a
   different reason, and T1's follow-up asked for it to be checked here.
4. **Two 64-bit divisions when the divisor is under one.** `absA = q·absB + r` gives
   `(absA << 32) / absB == (q << 32) + ((r << 32) / absB)` exactly, and `r < absB` keeps `r << 32` inside 64
   bits whenever `absB < 2³²` - every divisor whose magnitude is under one. It is 8% faster on that half of the
   inputs and 3% slower on the other, for a second code path and a second set of edges to test. Rejected: no
   budget is under pressure, and the code-quality rule asks for a measurement that shows a need. Kept as a
   follow-up with its number, so it can be taken if a divide-heavy path ever appears.
5. **The rounding fixup without a branch** is 3-6% slower, as it was for multiply in T1: it lengthens the
   dependency chain the CPU would otherwise speculate past.

**Where the check goes, and a property that makes it free.** The range is tested after the rounding, as
multiply does it. For multiply that ordering is forced - T3 has a test for a product half a step past the
lowest value that rounds back into range - but for divide **no quotient lies within half a step of either end
except exactly on it**, so the two orderings cannot differ. Proof: a quotient within half a step of `2⁶³`
needs `absA·2³² ∈ [absB·2⁶³ - absB/2, absB·2⁶³)`; the interval's right end is a multiple of `2³²` and the
interval is `absB/2` long, so it holds a multiple of `2³²` only when `absB ≥ 2³³`, while `absA ≤ 2⁶³` forces
`absB ≤ 2³²`. The same argument rules out the other end. This is why one mutation below cannot be made to
fail, and it is recorded so that line is not read later as untested. The check is still written after the
rounding: it then reads as "the magnitude the result will have must fit", which needs no proof to follow, and
it costs nothing.

**Why the step is added in 128 bits.** The first version added it to the 64-bit low half and carried into the
high half by hand. A mutation that deleted the carry failed no test, and the reason is that the carry is
unreachable: it needs a quotient whose low 64 bits are all ones with a high half of zero, which by the same
counting argument no input produces. Rather than keep a line no test can defend, the step is added to the
`UInt128` quotient, where a value of at most `2⁹⁵` has all the room it needs and nothing can carry out of a
64-bit sum at all. The restructured operator is within noise of the first (11.86 against 11.94).

**Sources**
- `UInt128.cs` in the runtime:
  https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/UInt128.cs -
  `operator /` is `DivRem(left, right).Quotient` and `operator %` is `DivRem(left, right).Remainder`, so the
  two together divide twice; `DivRem` sends a divisor that fits in 64 bits to `Divide128BitsBy64Bits`, which
  on x64 is one `X86Base.X64.DivRem` (two when the dividend's high word is not below the divisor) and on other
  platforms a normalise-and-correct routine. This is the evidence for rows 1 and 2.
- `Int128.cs` in the runtime:
  https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Int128.cs -
  `operator /` negates into `UInt128` and divides there; `operator %` is `left - (left / right) * right`, a
  second full division. This is the evidence for row 3.
- The measurements above, taken in this session with a throwaway prototype under git-ignored `tmp/t4/` (A2),
  and the probe below, which times the shipped operator rather than a copy of it.

**Chosen:** (1). It is the fastest way measured on both operand shapes, it is one division where the obvious
spelling is two, and it needs no banned symbol: `System.Math` is banned in tier L, so `Math.DivRem` and
`Math.BigMul` are out, and `UInt128.DivRem` reaches the same hardware divide without naming them. No question
for the owner.

**Against a budget:** goal.md *Performance* sets no budget for divide - its two scenarios are the
multiply-and-add and the `DMath` calls - so there is nothing to meet or to tighten, and no scenario is added
here (that would grow the goal past its plan). The number is recorded for whoever needs it: **11.70 ms** per
1,000,000 divides at a plain call site through the shipped assembly, the figure the second decision below
settles. Against the same loop on plain `long` (1.32 ms, which truncates and wraps silently), the exact,
rounded, overflow-checked divide costs **9x**, and against T3's multiply-and-add (1.42 ms) about **8x** - a
division instruction, not a widening multiply.

### Decision: the divide is marked for inlining, like every other operator (T4, 2026-12-08)

**This record replaces a wrong one.** This entry first said the divide should carry no inlining attribute, on
the strength of the generic-struct harness above, and the reviewer could not reproduce it. The reviewer was
right. Two faults: that harness inlines every way into its loop by construction, so it cannot answer what an
attribute on the operator does for a caller; and the row this entry quoted for the attribute (11.94 | 11.73)
was not one measurement at all - the second number belonged to a different variant in the full table. The
decision was re-measured at a plain call site and came out the other way. The numbers below replace it.

**Options.** A million divides a tick, Release, `TieredCompilation` false, on the owner's PC. The loop calls
the shipped `Fixed64` operator through a `ProjectReference` to `Economicon.Core` - what a game or a mod gets -
and only the attribute on the operator changes between runs. Run A, B, A, B so drift cannot be mistaken for
an effect:

| A million divides a tick, at a plain call site | divisor under one | divisor over one |
|---|---|---|
| no attribute, the JIT decides | 13.102 | 12.911 |
| **`AggressiveInlining` (chosen)** | **11.701** | **11.708** |
| no attribute again | 13.121 | 12.891 |
| `AggressiveInlining` again | 11.679 | 11.674 |

1. **Leave the attribute off.** The JIT declines this body at its default budget, and the call costs about
   11% of the operation: 13.10 ms against 11.70 ms, on both operand shapes, in both repetitions. Nothing is
   breached - divide has no budget in goal.md - but it is 11% for one attribute.
2. **Mark it `[MethodImpl(MethodImplOptions.AggressiveInlining)]`** (chosen), as T3 did for multiply, add,
   subtract and negate. The body is larger than those, and ends in a call to `UInt128.DivRem` either way, so
   the gain is smaller than T3's 3.5x - but it is the same gain for the same reason, and it is consistent:
   every arithmetic operator on the type is now inlined, and a reader does not have to ask why one is not.

**Sources:** the A/B/A/B measurements above, taken in this session with the probe under git-ignored
`tmp/t4/probe/` (A2); the reviewer's independent A/B/A on the same machine, which found the same direction
and a similar size (about 15% in its loop shape, 8.82 ms against 10.42 ms); and T3's record in this file for
the multiply.

**Chosen:** (2). The spread between the two is larger than the noise and it reproduces in four runs here and
four more in the review. Repeating the whole probe later in the session gave 12.07 and 12.04 ms with the
attribute, so across runs it sits between 11.67 and 12.07 against 12.89 to 13.12 without - the owner games on
this PC while agents work, and the two bands still do not meet. Forcing the operator *out* of line was
measured in the harness above and is not on the table: `NoInlining` on a public operator is an instruction to
the JIT about callers we cannot see.

**What this cost, and the lesson.** One wrong decision record and one wrong comment in shipped source, both
caught by the review before the task passed. The harness that compares implementations of an operation is not
the harness that measures what calling it costs; when the question is about a call, the measurement has to go
through the call a caller makes.

**Evidence**
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 69.9s` (Release; build 5.4s, tests 60.3s, guard
  scan 0.6s), and `GREEN in 69.3s` on the reviewer's own run. The fast Debug gate: `GREEN in 13.1s`. T3's
  full gate was 74.3s, so this task costs nothing measurable. The same 1,456 `Fixed64` cases pass in both
  builds, which is what proves the overflow and the division by zero throw in a Debug and in a Release
  build - the checks are explicit (A5), so there is no build-dependent path to differ.
- The reference is `Int128`, which holds the 96-bit numerator exactly, so it gives the exact answer and not an
  approximation. `Fixed64Reference.QuotientRoundedHalfToEven` is written as floor-then-test-the-remainder, the
  same textbook shape as T3's product helper and deliberately not the shape the operator uses, so the two
  agreeing says something. `Divide_TwoValues_IsTheirQuotientRoundedHalfToEvenOrThrowsNamingDivide` runs it over
  all 210 pairs of T2's spread with the zero divisors left out (`RawPairsWithNonZeroRight`).
- The ties are hand-picked, not left to the sweep: an odd number of steps divided by two is a quotient exactly
  midway between two steps, and `Divide_AQuotientExactlyMidway_IsTheEvenNeighbour` takes eight of them - four
  positive and four negative results, each pair of neighbours tried with the even one above and below - with
  the expected step written out rather than computed. `Divide_AFractionNotMidway_IsTheNearestStep` divides by
  four instead, where a quarter and three quarters of a step are not ties and the nearest step wins outright;
  truncating would give zero for every one of those.
- Division by zero: `Divide_ByZero_ThrowsNamingDivide` over all 15 values of the spread, asserting the whole
  message, `Fixed64 divide by zero: the divisor is zero.` A `DivideByZeroException` rather than an
  `OverflowException`, which is the type goal.md names for this case, and the message names the operation as
  the goal asks.
- The ends: `Divide_AValueAtAnEndByOne_IsThatValue`; `Divide_AQuotientOfExactlyTheLowestValue_IsThatValue` and
  `Divide_AQuotientOneStepPastTheHighestValue_ThrowsNamingDivide`, which are the same magnitude of `2⁶³` with
  the sign the other way - exact at one end, one step too far at the other, which is the pair a check written
  on the magnitude alone gets wrong; `Divide_TheLargestQuotientThatFits_IsExact`;
  `Divide_AQuotientFarPastAnEnd_ThrowsNamingDivide` over five pairs at `MaxValue`, `MinValue` and one step
  inside, and `Divide_TheLowestValueByOneStep_ThrowsNamingDivide`, both asserting the whole message.
- `Divide_AQuotientRoundingUpToTheHighestValue_IsThatValue` is the strongest of them: the exact quotient is
  `2⁶³ - 1 - 1/(2³² - 1)`, whose floor is two steps below the highest value and whose fraction is all but a
  sliver of a whole step, so rounding carries it up to exactly the highest value. A range check made a step
  too tight throws on it; one made before the rounding holds a value a step too low.
- **The tests were watched failing.** Nine mutations of the operator, one at a time, against all 1,456
  `Fixed64` cases: truncating instead of rounding gave 39 failures; ties always up 4 and ties always down 4,
  and only the hand-picked ties caught either - the 210-pair sweep stayed green, which is why the task asked
  for deliberate ties; one limit for both signs 3; the limit a step too tight 4; the range compared in 64 bits
  instead of 128 gave 13; the sign taken from the left operand alone 77; the divide-by-zero test made
  unreachable 30. The ninth, moving the range check before the rounding, fails nothing, and the paragraph
  above proves that it cannot - the two orderings agree on every input a `Fixed64` can hold.
- Zero bytes: `Fixed64AllocationTests.Divide_AfterWarmUp_AllocatesNothing`, 100,000 measured runs after 1,000
  warm-ups, dividing by three so two runs in three carry a remainder and take the rounding path, with the last
  quotient asserted against the reference afterwards so the loop cannot be elided. `UInt128.DivRem` returns a
  tuple of two structs, by value, so nothing reaches the heap.
- One member added to `src/Economicon.Core/PublicAPI.Unshipped.txt`, the one owner file this goal grants.
- No floating point inside: `git grep -nE "\b(float|double|decimal)\b|System\.Math|\bMath\." --
  src/Economicon.Core/Fixed64*.cs` finds one hit, the comment in `Fixed64.Multiply.cs` that explains why
  `Math.BigMul` is written out by hand. No call, in divide or anywhere else. T17 makes that a test.

**What was looked at, beyond the tests.** A probe compiled against the shipped `Economicon.Core` printed the
operator's own Release answers: `3 / 2` is raw 6442450944 (1.5 exactly), `1 / 3` is raw 1431655765 (`2³²/3`
rounded down, as the nearest step), one step over two is raw 0 and three steps over two is raw 2 and five
steps over two is raw 2 - three ties, each landing on the even neighbour, one down, one up and one down -
`MaxValue` and `MinValue` over one are themselves, `-(2⁶² steps)` over a half is exactly `MinValue`, and the
same magnitude the other way, `MinValue` over one step, and anything over zero print
`Fixed64 divide overflowed: the exact result is outside the range a Fixed64 holds.` and
`Fixed64 divide by zero: the divisor is zero.` - the messages a player or a modder sees, in a Release build,
from the engine's own assembly. `dotnet run --project src/Economicon.Cli -- info --json` reports
`{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},...]}`, so the
divide sits in the tier L assembly and is under the determinism bans by the build, not by review alone.
`econ` still has nothing that prints a number: T6 puts the multiply loop behind `econ bench` and T16 adds the
printed form, which is where a `Fixed64` first shows up in the CLI's output.

**Measurements (full table).** Medians of 25 passes of 1,000,000 divides, Release, owner's PC. "under one" is
a divisor in `[2⁻¹, 1)`, "over one" a divisor in `[2, 512)`.

| what | under one, median ms | over one, median ms |
|------|---|---|
| plain long: (a << 32) / b, truncates and can wrap | 1.316 | 1.326 |
| magnitudes, UInt128 /, remainder by multiply-and-subtract | 11.981 | 11.902 |
| magnitudes, the rounding fixup without a branch | 12.226 | 12.525 |
| magnitudes, range check on the 64-bit halves | 11.817 | 11.727 |
| Int128 arithmetic throughout | 15.981 | 15.811 |
| magnitudes, a 64-bit division when the numerator fits in one | 11.850 | 11.854 |
| **UInt128.DivRem, 128-bit range check (chosen shape)** | **11.858** | **11.846** |
| UInt128.DivRem, range check on the 64-bit halves | 11.936 | 13.086 |
| UInt128 / and % separately (two divisions) | 14.618 | 14.358 |
| two 64-bit divisions when the divisor is under one | 10.850 | 12.225 |
| UInt128.DivRem built from the two 64-bit halves | 12.011 | 11.921 |
| the chosen shape, no inlining attribute (the JIT decides) | 11.623 | 11.067 |
| the chosen shape, forced out of line | 10.690 | 10.580 |

The last two rows are the ones the second decision record shows cannot be read as call-site costs: in this
harness every way is inlined into the loop whatever its attribute says, so the attribute has almost nothing
left to do and the spread between those two is noise. The call-site numbers are in that record's own table.

**Decisions and assumptions.** The two decision records above. No new entry in questions.md: the exception
types were settled by goal.md (`DivideByZeroException` "where it fits") and the failure mechanism by A5, the
member name is the operator itself, and the file split follows A9. Nothing here needed the owner.

**Follow-ups noticed (not tasks)**
- The two-64-bit-divisions path is 8% faster for a divisor whose magnitude is under one and 3% slower for the
  rest (10.85 against 11.86, 12.23 against 11.85). Measured and rejected above for want of a need; the
  numbers are here if a divide-heavy path ever earns it.
- T3's follow-up expected divide to want `AggressiveInlining` "for the same measured reason", and it does:
  11% here against T3's 3.5x for the multiply, because this body keeps a call either way. The same follow-up
  says every `DMath` function on the per-tick path wants it. That is still worth measuring per function in
  T11 to T14 rather than assumed, but it must be measured **at a plain call site**, not in a harness that
  compares implementations - which is the mistake this task made and the review caught.
- T3's other follow-up asked whether the attribute, now on six members, deserves a line in the performance
  rules rather than a comment on each. Six is still not a rule, but the next task that adds one should say so
  rather than repeat the comment a seventh time.
- `Fixed64Reference` now holds two expectation helpers and two pair sources. If T5's fingerprint wants a third
  spread it goes in beside them rather than in a new file.

**Reviewer.** CHANGES REQUIRED on the first pass, one required finding and one nit, both taken. The required
one was this entry's own inlining decision: the reviewer could not reproduce it, and was right not to. The
record now opens by saying it replaces a wrong one, and the two faults are named there - the harness that
compares ways to reach 128 bits inlines every way into its loop, so it cannot answer what an attribute on the
operator does for a caller, and the row quoted for the attribute had its second number spliced in from a
different variant of the full table. Re-measured A/B/A/B at a plain call site through the shipped assembly,
the attribute is 11% faster, so the divide now carries it like every other operator. The nit was a test
comment that said truncation would give zero for all seven of its cases when it gives zero for four. On the
second pass: PASS, with two further nits, both taken - a note under the full table said "the three rows
above" where two of them are inlining variants and the third is a shape variant, and one rewrapped evidence
line had run to 155 characters. The reviewer re-ran the full gate twice (`GREEN in 69.3s`, then
`GREEN in 71.2s` at the fix), re-verified the operator against an exact rational reference over 1,500,625
pairs with 0 mismatches, confirmed the range-check ordering makes no difference on those pairs plus 2,807,007
inputs built to sit at the limits, and reproduced three of the nine mutation counts.

## T5 done: the same-bits fingerprint, one constant an operation over a million inputs (2026-12-08)

**What changed.** One new file, `tests/Economicon.Core.Tests/Fixed64FingerprintTests.cs` (276 lines), in the
slow tier. Nothing in `src/` changed: this task only watches what T2 to T4 built. The fixture holds

- **the input set**: a million pairs of raw values, generated once for the whole fixture from a counter
  through SplitMix64, each half shaped into an edge from a table of sixteen, a fraction below 2⁻¹⁵, a value
  within 2⁻¹⁷ of one, or a magnitude drawn log-uniformly over the whole range (decision below, A10);
- **fifteen fingerprint rows**, one per public `Fixed64` operation that turns inputs into a value: add,
  subtract, negate, multiply, divide, the conversions in from `long` and from `int`, `CompareTo`, `Equals`,
  and the six operators `==`, `!=`, `<`, `<=`, `>`, `>=`. Each row folds two words an input - which of the
  three outcomes it was and its bits - into a 64-bit FNV-1a fingerprint and compares it with its own
  constant, so a later function adds a row and changes no existing expectation (A3, A11);
- **two tests on the set itself**, so the fifteen rows cannot pass vacuously: that every edge appears, that
  values around zero and around one appear, and that all 64 powers of two are reached as some input's
  distance from zero; and that multiply reaches both a value and an overflow while divide reaches a value, an
  overflow and a division by zero.

`GetHashCode` is deliberately not a row: `.claude/rules/determinism.md` bans hash codes in logic, and a
fingerprint over it would enshrine the one member whose value nothing may depend on.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 69.5s` (Release; build 9.7s, tests 59.2s, guard
  scan 0.6s), `GREEN in 72.1s` on the reviewer's own run, and `GREEN in 64.0s` after the review's fixes.
  T4's full gate ran between 69.3s and 71.2s across its passes, so this task's 17 tests cost nothing that can
  be read out of the gate's own spread. The fast Debug gate is unchanged at `GREEN in 6.0s`:
  the fixture is `[Category("Slow")]`, so the fast tier never runs it.
- **CI, the same 15 constants on three machines.** Run
  https://github.com/tgg12321/economicon/actions/runs/48028299988 on commit `feb4393`, the commit this task
  ends on: `success`, with `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and
  `native-aot` all green. Run 48025005333 on `2000c49` was green the same way before the review's fixes. The
  macOS job's log reports its image as `macos-26-arm64`, so the three are Windows x64, Linux x64 and macOS
  ARM64 as the outcome asks. CI runs `check.ps1 -Full`, which does not filter out the slow category, so the
  fixture really ran on all three and folded to the same constants on each - which is the whole point of the
  test.
- The fixture alone: 17 tests, **2 s in Debug, 1 s in Release**. Per row, Debug: 16 ms (`from int`) to 252 ms
  (`divide`), with `from long` the outlier at about 1 s. The spread is exception cost, not arithmetic -
  `from int` can never throw and `from long` throws on 56% of its inputs.
- **The test turns red on a one-step change.** Two mutations of `Fixed64.Multiply.cs`, each built and run
  against the committed constants. The multiply row's constant is `0x8FDAFD153C59C57C`
  (10365875759995274620):

  | mutation | what the test printed |
  |---|---|
  | `return FromRaw(raw)` → `return FromRaw(raw + 1)`: every product one step high | `Failed Operation_OverAMillionGeneratedInputs_FoldsToItsRecordedFingerprint(multiply)`, `Fixed64 multiply folded to 0x1562CF1633BE199A`, `Expected: 10365875759995274620 But was: 1541021716778457498`. 1 failed, 16 passed. |
  | the half-to-even fixup (`if ((uint)rounded == 0 && (raw & 1) != 0) raw--`) switched off, so only products that land exactly midway move, and only by one step | `Failed ...(multiply)`, `Fixed64 multiply folded to 0x41C71BA74D522493`, `Expected: 10365875759995274620 But was: 4739787538201453715`. 1 failed, 16 passed. |

  Both times exactly one row went red and its name said which operation moved, which is what A3 chose the
  per-operation constants for. The second mutation is the stronger of the two: it proves the million inputs
  actually contain products that land exactly midway between two steps, so the tie rule itself is under the
  fingerprint and not only the common path. `Fixed64.Multiply.cs` was reverted with
  `git checkout -- src/Economicon.Core/Fixed64.Multiply.cs` and the fixture is green again at the same
  constants.
- **What the set actually exercises**, counted over the million pairs in this session with a throwaway test
  (A2):

  | operation | values | overflows | divisions by zero |
  |---|---|---|---|
  | add | 941,235 | 58,765 | - |
  | subtract | 941,409 | 58,591 | - |
  | negate | 984,308 | 15,692 | - |
  | multiply | 947,804 | 52,196 | - |
  | divide | 895,698 | 84,694 | 19,608 |
  | from `long` | 438,086 | 561,914 | - |
  | from `int` | 1,000,000 | 0 | - |

  So no row but the conversion in from `long` is mostly fingerprinting its failure path, and every failure
  path that exists is reached. The `long` conversion's 56% is right and not a flaw: only the inputs inside
  `int`'s range can fit, and `from int` is the row that fingerprints a conversion that never fails. Of the
  two million values making up the pairs, 695,101 fall within 2⁻¹⁵ of zero and 687,164 within 2⁻¹⁷ of one;
  counted as pairs with at least one such half, which is what the fixture's own guard asserts, that is
  574,400 and 568,868.
- `Fixed64FingerprintTests` test names: the 15 rows render as
  `Operation_OverAMillionGeneratedInputs_FoldsToItsRecordedFingerprint(add)` and so on, so a CI log names the
  operation without opening the test.

**What I looked at.** The test output itself, which is this task's only surface: the 15 named rows and their
folded values on the first (red) run, the same 15 against the recorded constants, the two mutation runs above,
and the three throwaway counting runs behind the tables. `econ` still has nothing that prints a `Fixed64` -
T6 puts the multiply loop behind `econ bench` and T16 adds the printed form - so there is no CLI view of this
yet, and the visibility rule is met the way a test-only task can meet it: every number above came out of a
command, none out of reading the code.

### Decision: how the million inputs are generated (T5, 2026-12-08)

**The question.** goal.md leaves "how the fingerprint inputs are generated" to agents and asks for at least a
million inputs from a seed written in the test, with the edges, values around zero and one, and a spread over
the whole range. Which sequence, and which spread?

**Options, for the sequence.**

1. **SplitMix64 over a counter**: the golden-ratio stride times the counter, then two xor-shift-and-multiply
   rounds. The counter-th word is a pure function of the counter, so no state is carried, any one input can
   be reproduced without replaying the ones before it, and the 15 rows all walk the same stored array with
   nothing to reset between them. Integer multiply, xor and shift only, which is what tier L allows anyway.
2. **A stateful stream** (xorshift128+, an LCG, PCG). Equally reproducible, but the i-th value needs the
   i-1 before it, so a failure at input 500,000 cannot be reproduced on its own.
3. **`System.Random`**, which the plan's notes already rule out: banned in simulation assemblies, and its
   sequence is not promised to stay the same between runtimes, so a .NET upgrade would move all 15 constants.

**Options, for the spread.**

1. **Four shapes, uniformly chosen**, each half of a pair shaped independently so all 16 combinations appear:
   an edge from a table of 16 written out in the test; a fraction below 2⁻¹⁵; a value within 2⁻¹⁷ of one; a
   magnitude drawn log-uniformly (the payload shifted down by a shift the generator picks, so each power of
   two gets about as many values as every other).
2. **Raw bits uniformly over the whole 64-bit word.** Measured in this session, by making every shape the
   uniform one and counting: multiply then overflows on **1,000,000 of 1,000,000** inputs, and **not one**
   half of a pair lands within 2⁻¹⁵ of zero or 2⁻¹⁷ of one. Which is arithmetic, not bad luck - 15 of every
   16 uniform words have a magnitude above 2⁵⁹, and two such values multiply to about 2⁸⁶ once the point is
   put back. The multiply row would be a fingerprint of the throw path and of nothing else.

**Sources.**

- Vigna's reference `splitmix64.c` (https://prng.di.unimi.it/splitmix64.c), opened this session. It gives the
  stride `0x9e3779b97f4a7c15`, the multipliers `0xbf58476d1ce4e5b9` after `z ^ (z >> 30)` and
  `0x94d049bb133111eb` after `z ^ (z >> 27)`, and the final `z ^ (z >> 31)` - the four constants and three
  shifts the test now uses, checked against it line by line. It describes itself as "a fixed-increment
  version of Java 8's SplittableRandom generator" and credits http://dx.doi.org/10.1145/2714064.2660195.
  Its state advances by the stride a call, so the counter-th call from a zero seed sees the stride times the
  counter, which is how the test computes it - exactly, for every counter above zero. At counter zero the
  mixer is at its one fixed point and returns zero, which is not a word the stream emits; the sequence the
  test folds is therefore the stream with a zero word in front of it. It costs one word of four million (the
  first shape word of input 0, which then picks the first edge), and the doc comment on `Mixed` says so
  rather than claiming the streams are identical.
- The FNV reference parameters (http://www.isthe.com/chongo/tech/comp/fnv/), opened this session: 64-bit
  offset basis 14695981039346656037, 64-bit prime 2⁴⁰ + 2⁸ + 0xb3 = 1099511628211, and FNV-1a's step as "xor
  first, then multiply" (the page states that the order of the xor and the multiply is the only difference
  between FNV-1 and FNV-1a).
- The overflow and shape counts above: measured in this session over this set, both for the chosen shapes and
  for option (2).

**Chosen:** (1) and (1). The counter form is what lets one input be reproduced without the sequence, and it
needs no state reset between the 15 rows. The four shapes put the goal's three named regions in the set by
construction rather than by luck, and the log-uniform shape is what keeps the arithmetic, and not the
overflow check, under 95% of the multiply row - the measurement above shows what the obvious alternative
would have cost.

**Why the fold is FNV-1a a word at a time.** The property the fingerprint needs is not avalanche - the test
compares exactly, never a prefix - but that a single changed word can never be cancelled by the words after
it. FNV-1a's step is an xor then a multiply by an odd constant, and both are reversible, so two runs that
differ in one word fold to different fingerprints however many words follow. `System.IO.Hashing`'s xxHash3 is
what the design doc names for state hashes (§6, *Hashing*), but it is not a package this repo has and goal.md
grants none, and a two-line fold written out in the test needs nobody and keeps the test readable.

**A correction made during this task.** The generator first added the golden-ratio stride to the counter
rather than multiplying, which is not SplitMix64's sequence - the stride became a constant offset and did
nothing. The mixer would still have been sound, but the comment naming it would have been false. Reading
Vigna's source caught it; the generator now multiplies, and all 15 constants were recomputed from the
corrected sequence before anything was recorded as final.

**Follow-ups noticed (not tasks)**
- `equals` and `equal` fold to the same constant (`0x741F4FC1668147A5`), which is right: `Equals` and `==`
  are the same predicate on the same field. Nothing in the test says they must agree, so if a later task ever
  makes them differ, two rows meant to be equal would simply both be wrong. A one-line assertion that the
  two constants are equal would say it; not worth a task.
- The 16-entry edge table and `Fixed64Reference.Raws` (15 entries) overlap but are not the same list, and T4
  left a note that a third spread should go beside the others. They stayed separate here on purpose: the
  fingerprint's table is indexed by 4 bits, so its size is part of the generator, while `Raws` is a
  `TestCaseSource` whose size is free. Worth revisiting only if a third user appears.
- The fixture generates its pairs in a static field initializer, so 16 MB lives as long as the test host.
  Nothing else in the suite needs that much; if the slow tier ever gets memory-tight, the array can become a
  `[OneTimeSetUp]`/`[OneTimeTearDown]` pair.
- Every task from T7 on adds a row here, as the plan says. The rows are an ordinary `TestCaseSource`, so a
  `DMath` function is one `yield return` and one constant.

**Reviewer.** CHANGES REQUIRED on the first pass: two required findings and two nits, all four taken.

- The CI run link and the statement that the three OS jobs went green were missing, which left outcome 3
  unproven however green CI actually was. Both are in the evidence above now, with the macOS image name as
  the evidence that the third machine is ARM64.
- "695,101 pairs have a half within 2⁻¹⁵ of zero" counted values, not pairs: the throwaway test incremented
  once per half, so those two figures are out of the two million halves, and the per-pair figures are 574,400
  and 568,868. The reviewer recomputed both from the generator. Reworded, with both counts.
- Nit: the two shape guards asserted only "more than none" where the real counts are around 570,000, so a
  generator edit that left a shape reachable by a handful of inputs would still have passed. They now assert
  a floor of 100,000, with a comment saying where the number comes from.
- Nit: `Mixed(0)` is zero, the mixer's fixed point, which is not a word the reference stream emits, so the
  doc comment's claim that `Mixed` *is* that stream's counter-th word was true only above zero. The comment
  now says what the one-word difference is and what it costs; the constants are unchanged, since altering the
  generator to remove a single word of four million would have meant recomputing all 15 for nothing.

The reviewer reimplemented the generator, the four shapes, the edge table, every operation's semantics and
the FNV fold independently in Python and reproduced all 15 constants bit for bit, the whole outcome
distribution, both mutation fingerprints, and the uniform-raws measurement. It also checked the committed
multiply and divide against exact round-half-to-even in big integers over all 1,000,000 pairs (0 mismatches
each) and confirmed the fold's reversibility argument and that `Mixed` matches splitmix64.c constant by
constant. It agreed with leaving out `GetHashCode` and `Equals(object?)` - the latter only forwards, so its
row would fold the same words as `equals`.

**A flaky test on main's gate, not this task's.** The CI run on `abcced5` went red on `check
(windows-latest)` alone, in `ScratchFolderTests.Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing`
(`tests/Economicon.Quality.Tests/ScratchFolderTests.cs:14`), with
`IOException: The process cannot access the file 'held.txt' because it is being used by another process`.
Nothing in this task touches that test or anything it calls: the whole range `e5ee548..HEAD` changes one
`Economicon.Core.Tests` file and the goal folder. The same test was green on the Windows job of the previous
run on `2000c49`, and on every local full gate here (five of them this session).

The cause is a timing assumption, read in `ScratchFolderTests.cs:11` and
`tests/Economicon.Quality.Tests/FolderRemoval.cs:17`: the test hands the folder to a `Timer` that releases it
after 200 ms, and `FolderRemoval.Delete` spins for 1 second and then lets the next failure through. On a
runner whose thread pool is saturated by the rest of the suite, the 200 ms callback can be delayed past that
1-second window, and the final attempt throws. The Windows job took 227 s against about 70 s here, so the
runner was heavily contended. That is the shape of flake the workflow doc warns about: a check that only
holds on an idle machine.

It was left alone, deliberately. It is not T5's code, nothing in T5's scope reaches it, and changing a
timing expectation in a test this goal did not write would be loosening a check that is not this goal's to
loosen. Recorded as a follow-up instead:

- **Follow-up for the owner:** `Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` is flaky on a
  contended Windows runner, for the reason above. The fix is to make the release deterministic rather than
  timed - release the hold from the test's own thread after the delete has begun to wait, or widen
  `WhileAFolderIsLetGoOf` with the reasoning written down - not to widen it to whatever makes CI pass. T20
  proves goal-level CI green on the three OS jobs, so this will have to be settled by then; it is listed here
  so T20 does not meet it cold.

## T6 done: `engine:fixed-math`, a million checked multiply-and-adds a tick, measured on the owner's PC (2026-12-08)

**What changed.** Two new files and two touched, all in `src/Economicon.Cli` and its test project; nothing in
`src/Economicon.Core` and no owner file.

- `src/Economicon.Cli/FixedMathLoad.cs` (67 lines): the scenario's tick. `ProductsPerTick` is 1,000,000
  overflow-checked `Fixed64` multiply-and-adds; `Accumulated` is the sum they left, read after a pass so no
  part of the loop can be dropped. It reaches `Fixed64` only through Economicon.Core's public API, as a mod
  does.
- `src/Economicon.Cli/EngineSuite.cs`: declares `engine:fixed-math` beside `engine:diag-load`, 5 warm-up and
  101 measured ticks, with the tightened budget below, and exposes `FixedMathAccumulated` as
  `DiagLoadTicksRun` is exposed today.
- `tests/Economicon.Cli.Tests/FixedMathLoadTests.cs` (73 lines, fast tier): the sum of the first tick and of
  the first two, each an exact constant; that the sum starts at zero; and that the tick allocates 0 bytes
  after warm-up.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: a second row of scenario assertions (name, size, budget,
  and that a tick really is a million products) and a second slow test that runs the pass of this scenario
  alone through `econ bench engine` and checks its reported line, its 0 bytes and the exact sum of the 106
  ticks a pass runs. The existing `diag-load` test is unchanged except for recording the new scenario's
  baseline, which the pass it runs now needs.

An odd count of measured ticks puts the median on the middle tick rather than the lower of two, and 101 is
the first odd count whose 99th percentile is not the slowest tick, by the nearest rank `econ bench` takes
percentiles at. Five warm-up ticks: `TieredCompilation` is off engine-wide, so a method is compiled once and
for all on its first call and there is no tier to climb out of.

### Decision: how the scenario's operand pairs are generated (T6, 2026-12-08)

The first shape built took both operands from two steps of one generator, and the loop then measured the
**generator**, not `Fixed64`: the same loop on plain `long` cost 1.533 ms against the scenario's 1.613 ms, so
the exact, rounded, overflow-checked arithmetic would have read as 5% dearer than silent wrapping, against
T1's honest 2.2x. A 64-bit multiply has about 3 cycles of latency and a step waits for the step before it, so
two steps an iteration is a chain of 6 to 7 cycles - more than the products cost.

**Options** (medians of 25 passes of 1,000,000, 5 warm-up passes, Release, `TieredCompilation` false, owner's
PC, in one throwaway probe under git-ignored `tmp/t6/`, A2):

| How the pair is made | `Fixed64` | the same loop on plain `long` | ratio |
|---|---|---|---|
| **one stream, right from the step before (chosen)** | **1.338 ms** | **0.776 ms** | **1.72x** |
| two slices of one step (T1's and T3's shape) | 1.380 ms | - | - |
| two parallel streams, a step each | 1.624 ms | 0.792 ms | 2.05x |
| two steps of one stream | 1.613 ms | 1.533 ms | 1.05x |

1. **Two slices of one step**, which T1 and T3 timed, is the fastest and cannot be used here: the right would
   be the left's own high bits, so every product of a negative left is a large one and the sum drifts by about
   -2⁵⁵ a tick, which leaves the range within a few hundred ticks of one pass. T1 and T3 reset their
   accumulator every pass of a million and never met it; a scenario whose ticks accumulate does.
2. **Two steps of one stream** decorrelates the operands and makes the generator the thing being measured
   (above).
3. **Two parallel streams**, a state each, hides the two multiplies' latency but not their throughput: both
   want the same multiplier port as the product's own widening multiply, and the tick costs 0.29 ms more.
4. **One stream, the right taken from the step before** (chosen): one generator step an iteration, the
   shortest dependency chain of the four, and the two operands come from different states so they are
   uncorrelated. The plain-`long` loop beside it measures 0.776 ms, which reproduces T1's 0.770 ms, so this
   row is comparable with T1's and T3's tables.

**Sources:** the probe's own measurements above, taken in this session; T1's and T3's decision records in this
file for the arithmetic and the inlining.

**Chosen:** (4). The drift is gone - the mean product is 0.08 of a standard deviation from zero over the first
tick's million, so the pass's sum is a random walk whose standard deviation is 1.8e14 x sqrt(ticks) and would
need about 2.5e9 ticks of one pass to reach the range's end - and the scenario measures what it is named
after: the arithmetic is 1.72x the cost of the same loop on plain `long` that wraps silently.

### Decision: the budget tightened from the goal's provisional 6.9 ms (T6, 2026-12-08)

goal.md *Performance* sets a provisional median of 6.9 ms (the whole frame at 144 fps) and lets an agent
tighten it from a measurement, never loosen it. Four Release runs of `econ bench engine` measured medians of
1.322, 1.323, 1.326 and 1.341 ms, 99th percentiles to 1.385 ms and a slowest tick of 1.692 ms; a fifth run,
with the machine busier, took the 99th percentile to 2.091 ms and an earlier loaded run took it to 2.607 ms.

**Chosen:** median **2.5 ms** (1.9x the slowest median measured), 99th percentile **3.5 ms** (2.5x the worst
measured, so the owner's own game beside a run does not fail it), slowest tick **6.9 ms** - the frame itself:
a million products may not cost a whole frame however loaded the machine. Rejected: leaving all three at
6.9 ms (4.2x the measurement, which would hide a regression of 300%), and tightening the 99th percentile to
2x the quiet measurement (2.7 ms, which the loaded runs already pass through).

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 68.6s` (Release; build 7.3s, tests 60.6s, guard
  scan 0.7s). T5's was `GREEN in 69.5s` with tests at 59.2s, so this task's new slow test costs about a
  second of the gate within its own spread. The fast Debug gate is unchanged at `GREEN in 6.0s`: both new
  slow tests are `[Category("Slow")]`, and the four fast tests of the tick cost 0.3 s.
- **The measured numbers.** `dotnet run -c Release --project src/Economicon.Cli -- bench engine` on the
  owner's PC (AMD Ryzen 9 9950X3D, x64, windows, 16 logical processors inside the agent job):

  | run | median | 99th percentile | maximum | hitches | bytes |
  |---|---|---|---|---|---|
  | 1 | 1,341,400 ns | 1,366,200 ns | 1,415,900 ns | 0 | 0 |
  | 2 | 1,326,100 ns | 1,340,700 ns | 1,692,100 ns | 0 | 0 |
  | 3 | 1,323,300 ns | 1,347,500 ns | 1,367,700 ns | 0 | 0 |
  | 4 | 1,321,600 ns | 1,384,600 ns | 1,572,200 ns | 0 | 0 |

  Every run exits 1 on the baseline this machine has none of, printing the numbers first, which is what A7
  says happens until T19 records them. The same through `--json`: `"medianNanoseconds": 1331500`,
  `"percentile99Nanoseconds": 2091000`, `"maximumNanoseconds": 2134800`, `"allocatedBytes": 0`.
- **Against plain `long`.** 0.776 ms for the same loop with `acc += (x * y) >> 32` that wraps silently
  (probe, table above), so the exact, rounded, overflow-checked version costs **1.72x**. Against the
  budget: the median is **19% of 6.9 ms** and **53% of the 2.5 ms** it is now held to.
- **Zero bytes.** `FixedMathLoadTests.RunTick_AfterWarmUp_AllocatesNothing`, and
  `engine:fixed-math ... bytes 0` in every run above - `econ bench` reads the thread's byte counter itself,
  and reads it over a second pass before reporting anything but zero.
- **The tests were watched failing.** Seven mutations, one at a time: the accumulate dropped (4 of 9 tests
  red); one product fewer a tick (4 red); the step before never advancing, so every right is the same value
  (3 red); the accumulated sum boxed inside the measured loop (the allocation test red at 112,000,000 bytes
  against `Is.Zero`); a warm-up tick fewer (2 red); the budget loosened back to 6.9 ms (1 red). Dropping the
  scenario from the suite does not reach a test: the build fails first, on four members the analyzers find
  unused.

**What was looked at, beyond the tests.** `econ bench engine` and `econ bench engine --json` were both run in
Release on the owner's PC and their output read, which is the table above: the scenario is listed beside
`diag-load` with its five numbers, its missing baseline named as the one failure, and 0 bytes. This is the
first number `econ` prints for `Fixed64`: T1 to T5 had no engine code the CLI could show.

**Follow-ups noticed (not tasks)**
- `benchmarks/baselines.jsonl` holds a `diag-load` baseline recorded at **32** logical processors, and a run
  inside the agent job sees **16**, so that baseline does not match this machine any more and `diag-load`
  reports a missing baseline here too. T19 records baselines for this machine; whether the stored one should
  be re-recorded or the job's processor mask left out of a machine's identity is the owner's call, and worth
  raising when T19 runs.
- Renaming the suite's existing `diag-load` slow test to cover both scenarios is what the guard scan calls a
  removed test, and that needs the owner (`check.ps1` flagged it, so the rename was reverted and the new
  scenario got a test of its own). Nothing to fix; noted because the next scenario (T15) will meet the same
  wall.
- `work/m1-fixed-math` now has one scenario whose Debug pass is seconds in the slow tier, and T15 adds
  another. If the slow tier grows uncomfortable, the measured tick counts are the dial, not the tick's size.

## T7 done: `DMath`'s exact functions - `Abs`, `Sign`, `Min`, `Max` and `Clamp`, for `long` and `Fixed64` (2026-12-08)

**What changed.** One new file in `src/Economicon.Core`, two new test files, one owner file touched under the
grant, and the same-bits check extended.

- `src/Economicon.Core/DMath.cs` (135 lines): a public static `DMath` with ten methods - `Abs`, `Sign`, `Min`,
  `Max` and `Clamp`, once for `long` and once for `Fixed64`. `Abs` of the lowest value of either type throws
  `OverflowException` naming the function and the kind of number; `Clamp` with a minimum above its maximum
  throws `ArgumentOutOfRangeException` on `minimum`, naming both. Each throw lives in its own method, so the
  hot path carries no message building. No floating point and no `System.Math`; T17's test will prove it.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: eleven new lines, the type and its ten methods. The goal
  grants this file for exactly this.
- `tests/Economicon.Core.Tests/DMathTests.cs` (185 lines, fast tier): 85 cases over negative, zero and
  positive values and both ends of both types, the exact message of all four failures, and the bounds a whole
  range apart.
- `tests/Economicon.Core.Tests/DMathAllocationTests.cs` (73 lines, fast tier): every long function and every
  `Fixed64` function run 100,000 times after warm-up, 0 bytes, with the last run's five results asserted so
  no call can be dropped as dead.
- `tests/Economicon.Core.Tests/Fixed64FingerprintTests.cs`: ten new rows, one a function, each with its own
  constant (A3); a third stream of generated values for the one function that takes three arguments (A16);
  and two new structural tests - the new stream held to the spread the pairs are held to, and the rows held
  to every outcome they can give. No existing row, constant or generated pair changed: the fold now takes a
  three-argument delegate and the fifteen existing rows pass through one wrapping lambda each, folding
  exactly the two words an input they folded before.

### Decision: ten concrete methods rather than five generic ones (T7, 2026-12-08)

**Options:** (1) Two overloads a function, resolved at compile time, each able to name the kind of number in
its failure message, and nothing touching the shared generic tables the runtime grows for interface-generic
calls - the tables that make an exact allocation count unreliable
(`src/Economicon.Testing/Allocation.cs:66`). (2) One method a function over `INumber<T>`: five methods
instead of ten, but `Fixed64` would have to implement the .NET numeric interfaces, whose surface is parsing,
formatting and float conversions that goal.md puts *Out*; and the failure message could not name the kind of
number without reflection.

**Sources:** .NET's generic math surface, read in this session by reflecting on the running framework's
`System.Private.CoreLib` (.NET 9.0.10, the host this session's shell runs on; the contract is unchanged in
.NET 10): `INumber<T>` inherits **23** interfaces - among them `IParsable<T>`, `ISpanParsable<T>`,
`IUtf8SpanParsable<T>`, `IFormattable`, `ISpanFormattable`, `IUtf8SpanFormattable` and `INumberBase<T>` - and
declares **83** members across them, including `Parse`, `TryParse`, `TryFormat`, `CreateChecked`,
`CreateSaturating`, `CreateTruncating`, `Radix` and `op_Division`. And
`src/Economicon.Testing/Allocation.cs:66`, which records the measurement from `work/m1-measurement` that the
shared generic table's growth lands on whichever thread is calling.

**Chosen:** (1). Five of the ten methods are one line, and the goal's *Out* list rules out the interface
surface (2) would need. Recorded as A14.

### Decision: where the third generated value for `Clamp` comes from (T7, 2026-12-08)

**Options:** (1) A stream of its own, from counter words the pairs do not use (pairs 0 to 3,999,999, bounds
from 4,000,000), shaped by the same four shapes. Every pair stays bit for bit as it was, so none of T5's
fifteen constants moves. Measured over the million inputs: **49.8% cross the bounds** and throw, **16.6%** are
clamped up to the minimum, **16.7%** down to the maximum and **16.9%** left alone - all four outcomes, none of
them rare. (2) Widen the input from a pair to a triple: the counter words shift and all fifteen recorded
constants have to be recomputed, which is the re-recording A3 exists to avoid. (3) Derive the third from the
pair: no new stream, but the arguments stop being independent and the row reaches two outcomes of four.

**Sources:** the measurements above, taken in this session from an independent Python mirror of the generator
(`tmp/t7/reference.py`, throwaway under A2); A3 and A10 in questions.md for the one-constant-per-row rule and
the generator itself.

**Chosen:** (1). Recorded as A16.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 69.6s` (Release; build 8.3s, tests 60.5s, guard
  scan 0.8s; `GREEN in 67.1s` on the re-run after the review). T6's was `GREEN in 68.6s`, so this task costs about a second of the full gate - the ten new
  fingerprint rows over a million inputs each. The fast Debug gate is unchanged at `GREEN in 6.0s` warm
  (build 1.8s, tests 3.4s, guard scan 0.8s): the 79 new fast tests are too cheap to show.
- **The ten constants were reproduced independently.** A Python mirror of the generator, the four shapes, the
  edge table, the bounds stream, the five functions and the FNV fold, written from the goal's wording rather
  than from the C# (`tmp/t7/reference.py`), gives all ten constants bit for bit:

  | row | fingerprint | row | fingerprint |
  |---|---|---|---|
  | `Abs of long` | `0x818C3A4599563285` | `Abs of Fixed64` | `0x818C3A4599563285` |
  | `Sign of long` | `0x581B77ED43174902` | `Sign of Fixed64` | `0x581B77ED43174902` |
  | `Min of long` | `0xB3DFDB1B19179B39` | `Min of Fixed64` | `0xB3DFDB1B19179B39` |
  | `Max of long` | `0x3388518748C6AE4C` | `Max of Fixed64` | `0x3388518748C6AE4C` |
  | `Clamp of long` | `0x9373F32F983663E1` | `Clamp of Fixed64` | `0x9373F32F983663E1` |

  The same mirror reproduces two of T5's recorded constants (`add` `0x8FBFA2D542CFCC60`, `negate`
  `0x381404C7A60FE8DD`), which is what says it is the same generator and the same fold and not a second
  implementation of the same mistake.
- **Each function's two rows carry the same constant, and must.** Q32.32 puts the point in a fixed place, so
  a `Fixed64`'s sign and order are its raw count of steps', and the two rows are the same arithmetic over the
  same bits of the same inputs. They are still two rows: the mutation table below shows a change to one
  overload moving its row and leaving the other where it was.
- **The rows were watched failing.** Six mutations of `DMath`, one at a time, each run against the whole
  fingerprint fixture:

  | mutation | rows that moved | other tests red |
  |---|---|---|
  | `Abs(Fixed64)` one step high | `Abs of Fixed64` only | - |
  | `Abs(long)` one step high | `Abs of long` only | - |
  | `Max(Fixed64)` returns the lower | `Max of Fixed64` only | - |
  | `Clamp(long)` refuses bounds that meet | `Clamp of long` only | - |
  | `Abs(long)` wraps instead of throwing | `Abs of long` | the outcomes test |
  | `Min(Fixed64)` ties go to the right | none | none - the result is identical either way |

  The last row is the control: a change that cannot be seen in a result moves no fingerprint, which is what a
  fingerprint over results should do. The first four are the one-step change goal.md asks to be shown turning
  a row red, now for the functions as T5 showed it for the operations.
- **The behaviour tests were watched failing.** Nine mutations of `DMath`, one at a time, against
  `DMathTests` (77 cases at the time): `Abs(long)` range check dropped (1 red), `Abs(Fixed64)` range check dropped (1),
  `Sign(long)` treating zero as positive (2), `Min(long)` returning the higher (5), `Max(Fixed64)` returning
  the lower (5), `Clamp(long)` refusing bounds that meet (3), `Clamp(long)` checking a difference instead of
  a comparison (2), `Clamp(long)` dropping its lower bound (3), and `Clamp(Fixed64)` naming `long` in its
  message (1).
- **Zero bytes.** `DMathAllocationTests.TheLongFunctions_AfterWarmUp_AllocateNothing` and
  `TheFixed64Functions_AfterWarmUp_AllocateNothing`. Both were watched failing with a value boxed into a
  field inside the measured loop. A discarded box (`_ = (object)value;`) is dropped before it runs and proves
  nothing, which is why the probe assigns the box to a field the test reads.
- **Debug and Release both.** The four failures are explicit tests inside `DMath`, not `checked` arithmetic
  (A5), and `DMathTests` is fast tier, so the Debug gate and the Release `-Full` gate each run all 85 cases.
  Both are green above.
- **`engine:fixed-math` is unchanged.** `dotnet run -c Release --project src/Economicon.Cli -- bench engine`
  on the owner's PC: median 1,377,200 ns, 99th percentile 1,460,400 ns, maximum 1,496,900 ns, hitches 0,
  bytes 0, against T6's four medians of 1.322 to 1.341 ms on a quieter machine. Both scenarios still report
  their missing baseline as their one failure, which is A7's state until T19.

**What was looked at, beyond the tests.** `DMath` has no `econ` surface of its own yet - T15 adds
`engine:dmath` and T18 the mod's scenario - so it was exercised from outside the engine instead, the way a
mod reaches it: a throwaway console referencing only the built `Economicon.Core.dll` (`tmp/t7/modlike/`, A2)
printed every function's result and all three failure messages. `Abs` of -9,000,000,000 gave 9,000,000,000;
`Min` and `Max` of ±10¹⁸ gave the right ends; `Clamp` of 150 into 0 to 100 gave 100; `Abs` of -0.25 gave the
raw 1,073,741,824 that is 0.25; `Min` of 0.75 and 0.5 gave 0.5 and `Max` gave 0.75; `Clamp` of 0.75 into
-0.25 to 0.5 gave 0.5; and the three failures printed `DMath Abs of long overflowed: ...`,
`DMath Abs of Fixed64 overflowed: ...` and `DMath Clamp of Fixed64: the minimum is above the maximum, so no
value lies between them. (Parameter 'minimum')`. `econ bench engine` and `econ info --json` were both run and
read; `info` still reports `Economicon.Core` at tier L.

**Reviewer.** PASS on the first pass, with three nits. Two taken, one rejected with a reason.

- Nit taken: criterion 1 asks each function to be tested on negative, zero and positive values, and `Min` and
  `Max` had no case with a zero argument (the cases were 1/2, -1/1, 7/7 and both ends). Two cases each, for
  both overloads: zero against a positive and zero against a negative, eight cases in all, taking `DMathTests`
  from 77 to 85.
- Nit taken: A17's *To change it later* said T15's `engine:dmath` was where a number for inlining would come
  from. It is not: that scenario times 25,000 calls each of `Sqrt`, `Exp`, `Log` and `Pow`, whose bodies are
  nothing like a comparison and a select, and nothing the goal plans measures these ten. A17 now says so, and
  names T18's mod scenario or a new one as where a number would have to come from.
- Nit rejected: `ThrowClampBoundsCrossed(string parameter, string type)` takes the parameter name even though
  both call sites pass `nameof(minimum)`, which reads as a parameter with one value. Written as a literal
  inside the helper it does not build: `CA2208` and `MA0015` both require the name an
  `ArgumentOutOfRangeException` carries to be a parameter of the method that throws it, and the helper has no
  `minimum`. Tried, read the two errors, reverted, and the reason is now a comment above the helper.

The reviewer wrote its own Python mirror of the generator, the four shapes, the edge table, both streams, the
FNV fold and the five functions, and reproduced all ten new constants bit for bit - and, as a control, six of
T5's committed constants, which are taken over the pairs alone. Six matching constants over the pairs is
positive proof that the pairs stream is untouched, which an unchanged diff alone is not. It also reproduced
every number quoted in the test's comments (574,400 and 568,868 for the pairs, 347,792 and 344,877 for the
bounds, all 64 exponents and all 16 edges in both streams, the four clamp outcomes, and 15,692 inputs reaching
`Abs`'s overflow), confirmed both claims about the paired constants, and agreed with the two follow-ups
already logged.

One residual it noted and did not ask to be fixed: `EdgesMissingFrom(PairSides())` checks the sixteen edges
over both sides of the pairs combined, so an edge that only ever appeared as a right-hand value would not be
noticed by the one-argument rows. In fact `long.MinValue` appears 15,692 times as a left value, and the
`Abs` outcome test pins exactly that.

**Follow-ups noticed (not tasks)**
- `DMath` is one file. T8 (`Floor`, `Ceiling`, `Round`, `Truncate`) and T11 to T14 (`Sqrt`, `Exp`, `Log`,
  `Pow`, with their tables) should split it by purpose as `Fixed64` was split (A9). `partial` was left off
  here rather than added for files that do not exist yet.
- `Fixed64FingerprintTests` now folds `DMath` functions as well as `Fixed64` operations, so its name is
  narrower than its contents. Renaming the fixture is safe - the guard scan compares test method names, not
  fixture names - but was not done here: T8 and T11 to T14 all add rows to it, and one rename at the end
  costs less than one a task. The class summary says what it covers.
- The clamp rows' bounds stream crosses its bounds on 49.8% of inputs. That is the shape of the generated
  set, not a judgement that half of all clamps should fail; nothing outside the test depends on the share.

## 2026-12-08 - T8: out to a `long` through `Floor`, `Ceiling`, `Round` and `Truncate`, and no other way

`DMath` gained the four named calls that turn a `Fixed64` into a `long`, in a file of its own
(`src/Economicon.Core/DMath.ToLong.cs`, `DMath` now `partial`), which is the split A9 made for `Fixed64` and
the follow-up T7 left. All four are shifts and comparisons on the raw step count:

- `Floor`: `Raw >> 32`. An arithmetic shift is the floor for both signs, so there is nothing else to it.
- `Ceiling`: the floor, plus a step when anything was dropped. Written this way rather than as
  `-Floor(-value)` because negating `Fixed64.MinValue` is the one negation the type does not hold.
- `Truncate`: `Raw / 2³²`. Integer division truncates towards zero by definition.
- `Round`: the floor, then the fraction (the low 32 bits, measured up from the floor, so never negative)
  against half of 2³² - one comparison decides both signs. At exactly half, the even neighbour: an odd floor
  steps up, an even one stays.

**None of the four can overflow, and that is a property of the format, not a check.** Q32.32 leaves 32 bits
for the whole number, so every result lies in -2³¹ to 2³¹, which a `long` holds with 32 bits to spare. The top
end is the interesting one: `Ceiling` and `Round` of `Fixed64.MaxValue` both give 2,147,483,648, one above the
highest whole number a `Fixed64` itself holds. That is why these four return a `long` rather than a `Fixed64`,
and why none of them needs the range check every other operation in this goal carries. T8's criterion asks for
exactly this at both ends, and the test pins all four at `MinValue` and at `MaxValue`.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 72.1s` (Release; build 9.7s, tests 61.5s, guard
  scan 0.9s). T7's was `GREEN in 69.6s`, so this task costs about two seconds of the full gate - four new
  fingerprint rows over a million inputs each. The fast Debug gate is `GREEN in 12.0s` (build 7.8s, tests
  3.5s, guard scan 0.8s); warm it is the same 6s as before, the 55 new fast tests being too cheap to show.
- **The four fingerprint constants were derived independently before they were written down.** A Python mirror
  of the generator, the four shapes, the edge table, the FNV fold and the four functions - written from
  goal.md's wording, with each function formulated differently from the C# (Python floor division, a negated
  floor, a magnitude division, and `Fraction` with `round()`'s banker's rule) - produced them
  (`tmp/t8/reference.py`, throwaway under A2), and the C# agreed on its first run:

  | row | fingerprint | row | fingerprint |
  |---|---|---|---|
  | `Floor` | `0x56ED57A25FA71735` | `Ceiling` | `0xC1B11327BF5324E7` |
  | `Round` | `0x072FF4AF6F0C7C20` | `Truncate` | `0x71CFB97DFFDC8E68` |

  As the control that says it is the same generator and the same fold, the mirror also reproduces T5's
  `negate` (`0x381404C7A60FE8DD`) and T7's `Abs of long` (`0x818C3A4599563285`) bit for bit.
- **The rows fold the cases that matter.** Of the million inputs, 918,056 carry a fraction at all, 31,254 of
  those are exactly half a whole number (so the half-to-even rule is folded tens of thousands of times, not
  once), and 30,919 round up past the highest whole number a `Fixed64` holds. Each count is asserted with a
  floor far under it, as the existing spread checks are, in
  `GeneratedInputs_ForTheConversionsOutToLong_ReachAFractionAMidwayValueAndTheTop`. The four rows see 79,028
  to 79,100 distinct answers each, between -2,147,483,648 and 2,147,483,648.
- **The rows were watched failing.** Four mutations of `DMath.ToLong.cs`, one at a time, against the whole
  fingerprint fixture:

  | mutation | rows that moved |
  |---|---|
  | `Floor` one step high | `Floor`, `Ceiling`, `Round` |
  | `Truncate` rounds down instead of towards zero | `Truncate` only |
  | `Ceiling` drops its step up | `Ceiling` only |
  | `Round` ties go up instead of to even | `Round` only |

  No row recorded before this task moved in any of the four. `Floor`'s mutation moving three rows is right,
  not a flaw: `Ceiling` and `Round` are built on `Floor`, so a wrong floor is a wrong answer in all three, and
  the other three mutations show each function's row moves on its own.
- **The behaviour tests were watched failing.** Seven mutations against `DMathToLongTests` (54 cases):
  `Floor` rounding towards zero (11 red), `Ceiling` dropping its step up (7), `Round` ties going up (4), ties
  going down (4), `Truncate` rounding down (3), `Round` one step above a half going down (2), and one step
  below a half going up (2). Two further mutations are controls that changed no result and turned nothing
  red: writing `Round`'s below-half test as `<=`, and as `< Half + 1`. Both are unreachable at a half - the
  branch above has already returned - so they are the same function, and a test suite that failed on them
  would be testing the text and not the behaviour.
- **Zero bytes.** `DMathAllocationTests.TheConversionsOutToLong_AfterWarmUp_AllocateNothing`, 100,000 measured
  runs of all four after 1,000 warm-up runs. It asserts the four answers as well, so a loop the JIT hoisted
  away could not pass it.
- **Debug and Release both.** Nothing here throws and nothing relies on a `checked` context, so the two builds
  can only differ if a shift or an integer division does. `DMathToLongTests` is fast tier, so the Debug gate
  and the Release `-Full` gate each run all 54 cases; both are green above.
- **`engine:fixed-math` is unchanged.** `dotnet run -c Release --project src/Economicon.Cli -- bench engine`:
  median 1,324,600 ns, 99th percentile 1,346,700 ns, maximum 1,348,900 ns, hitches 0, bytes 0, against T6's
  medians of 1.322 to 1.341 ms. Both scenarios still report their missing baseline as their one failure,
  which is A7's state until T19.

**What was looked at, beyond the tests.** `DMath` has no `econ` surface of its own yet (T15 adds
`engine:dmath`), so the four were exercised from outside the engine the way a mod reaches them: a throwaway
console referencing only the built `Economicon.Core.dll`, with no project reference (`tmp/t8/modlike/`, A2).
It printed all four answers for sixteen values - zero, a step either side, ±0.5, ±1, ±1.5, ±2.5, ±3.5, the
price 19.99, and both ends. Half to even is visible in the printout as the owner's rule reads: 0.5 to 0, 1.5
to 2, 2.5 to 2, 3.5 to 4, and the same in the negatives; `MaxValue` gives 2,147,483,647 down and
2,147,483,648 up; `MinValue` gives -2,147,483,648 all four ways. Reflection from that console finds zero
conversion operators out of `Fixed64`, and uncommenting either `(long)Fixed64.One` or an assignment of a
`Fixed64` to a `long` fails to build (CS0030 and CS0029) - which is the half of "no other way out" a
reflection test cannot show, since the test can only see what exists. `econ info --json` and
`econ bench engine` were both run and read; `info` still reports `Economicon.Core` at tier L.

**Assumption recorded:** A18 - the four sit on `DMath` alone, `Fixed64` gains no conversion operator out, and
two reflection tests keep it that way.

**Reviewer.** PASS on the first pass, with five nits. Three taken, two kept as notes.

- Nit taken: `**Updated:**` in status.md said 14:40Z for a rewrite made at 10:50Z, and T7's line drifted the
  same way. It is the owner's freshness signal on his board, so it is now the real time of the rewrite, read
  from the clock rather than estimated.
- Nit taken: `Fixed64_HasNoConversionOperatorToAnInteger` forbade *every* conversion out, not only the ones to
  an integer, so T16's display-only conversion to a `double` - which goal.md explicitly allows - would have
  turned it red and had to be edited. It now matches a listed set of integer return types, so the allowed
  conversion is outside it by construction. **Both halves of the narrowing were watched**, by writing a
  conversion operator onto `Fixed64` and declaring it: an `explicit operator long` turns the test red, an
  `explicit operator double` leaves it green. Worth noting from that run: until the operator was *also*
  declared in `PublicAPI.Unshipped.txt`, the build itself failed with `RS0016`, so the owner-reviewed public
  API is the first gate on a new way out and the reflection test is the second.
- Nit taken: the gate paragraph above said 57 new fast tests; it is 55 (52 cases, two reflection tests and
  one allocation test), with five more in the slow tier.
- Note: the commit subject `feat: take a Fixed64 out to a long with DMath Floor, Ceiling, Round and Truncate`
  is 79 characters, over CLAUDE.md's 72. Already pushed, so not rewritten; the limit is kept from here.
- Note: narrowing the second reflection test to a single `Fixed64` argument lets a two-argument way out past
  (`Round(Fixed64, int)`, say), and any unary `Fixed64` to `int` or `ulong`. Those are caught by the declared
  public API, which only the owner changes. Logged as a follow-up below rather than widened now, because the
  widening that would catch them is the one that would have caught T9's money helper too.

The reviewer wrote its own Python mirror of the generator and the four functions, each formulated differently
from the C#, and reproduced all four constants bit for bit, plus T7's `Abs of long` as the control that says
it is the same stream. It also reproduced the three asserted counts and the distinct-answer counts, confirmed
the "cannot overflow" reasoning end to end (including that `long.MinValue / 2³²` is exact, the one
overflowing integer division needing a divisor of -1), and confirmed the diff over `src/` and `tests/` removes
exactly one line, so no constant recorded by T5 or T7 could have changed.

The reviewer verified all three fixes on a second pass and confirmed the recovery independently: lines 1 to
1,197 of this file are byte-identical to the commit before the slip (same md5 on both sides), the repeated
heading still occurs eight times and once per task, the T8 section reads once, and the only files touched
across the two commits are the four expected ones. It watched the narrowed reflection test go red on an
`explicit operator long` and stay green on an `explicit operator double` itself, rather than taking the run
recorded above. Its one new nit is taken: the type list claimed to be every integer type a conversion could
target but left out `char`, which C# counts as integral (an `explicit operator char` left the test green when
the reviewer tried it). `char` is in the list now, and the comment says plainly that a type outside it, such
as a `BigInteger`, is caught by the declared public API rather than by this test. Watched after the fix: an
`explicit operator char` now turns the test red, where it left it green before.

**Follow-ups noticed (not tasks)**
- `Fixed64FingerprintTests` is now 14 `DMath` rows and 15 `Fixed64` rows, so its name is narrower than its
  contents. T7 logged this and left the rename to the end of the goal; still the right call, with T11 to T14
  all adding rows.
- A fifth way out that takes a second argument, or a unary one returning an `int` or a `ulong`, is caught
  only by the declared public API and not by `DMath_TakesAFixed64OutToALong_ThroughFourNamedCallsOnly`. Worth
  widening once a later task adds another integer return type, which none planned does.
- Noted against this session, not the code: the first attempt at this entry replaced
  `**Follow-ups noticed (not tasks)**` over the whole file, which put T8's reviewer block into all eight task
  sections. It was committed, caught by reading the diff's line count, and undone by restoring the file and
  patching the T8 section alone. A heading that repeats per task needs the section cut out first.
- One was found and fixed rather than logged:
  `DMath_TakesAFixed64OutToALong_ThroughFourNamedCallsOnly` first matched any `DMath` call returning a `long`
  with a `Fixed64` anywhere in its parameters, which T9's money helper - a `long` amount times a `Fixed64`
  rate into a `long` - would have broken for no good reason. It now matches calls whose one and only argument
  is a `Fixed64`, which is what a way out is; a helper that takes an amount as well is a calculation, and T9
  is free to add it.

## 2026-12-08 - T9: the helpers for counts and money, and the economy-scale tests at a billion billion

`DMath` gained the four calls a simulation does its counting and its accounting with
(`src/Economicon.Core/DMath.Money.cs`), all over `long` units and minor units, because Q32.32 holds only
about ±2.1 billion and a treasury or an empire's output is far past that (design section 5):

- `Add` and `Subtract`: the exact sum and difference, with the same three-instruction sign test `Fixed64`'s
  add and subtract use (T1), over units rather than 2⁻³² steps.
- `Multiply`: the exact product of two counts - ten billion units at a million in minor units each - checked
  by taking the product in 128 bits and comparing it with its own low 64.
- `Scale`: an amount times a `Fixed64` rate or price, back to whole units, rounded to the nearest with a tie
  going to the even neighbour (goal.md, *Decisions already made*). Half a unit added before the shift, then
  the one fixup for a tie, which is `Fixed64` multiply's shape (T1) and deliberately not the shape the
  `Int128` reference in the tests uses.

`FractionBits`, `FractionMask` and `HalfAWholeNumber` moved from `DMath.ToLong.cs` to `DMath.cs`: both files
now read Q32.32's one scale, `DMath.ToLong.cs` as the fraction a value carries and `DMath.Money.cs` as the
steps a rate measures in. Nothing else in T7's or T8's code changed.

### Decision: how the money helpers check their own range (T9, 2026-12-08)
**Options:** A `long`'s own `+ - *` wrap silently, and turning on checked arithmetic for every `long` in tier L
is not this goal's to do (goal.md, *Out*), so each helper checks itself. Three ways, all three written out and
timed this session over a million operations a pass, the median of nine passes, each row through a
`Func<long, long, long>` so the delegate call is in every number (the plain wrapping multiply row is that
floor): (a) the full product in an `Int128`, compared with its own low 64 bits - 2.341, 2.346 and 2.352 ms
over three runs, and 2.392 ms with every operand at economy scale; no special cases, and the cost does not
depend on how big the operands are. (b) Multiply unchecked and divide the product back by one operand -
2.139, 2.146 and 2.141 ms, and 2.324 ms at economy scale; faster here because the division's result is only
compared and never added, so it sits off the loop's dependency chain, but it needs `left == -1` and
`long.MinValue` handled as their own case, which is exactly the corner that wraps. (c) A `checked` context -
2.147, 2.176 and 2.160 ms: the cheapest, and ruled out on behaviour rather than speed. It cannot name the
operation in its message, and what it does depends on a project-wide setting the goal may not change, so
Debug and Release could differ - the two reasons A5 already gave for testing every range in the code.
**Sources:** The measurements above (`tmp/t9/timing/`, a throwaway console referencing only the built
`Economicon.Core.dll`, A2), on the owner's PC under the agent job. The spread between the three is 0.2 ms a
million operations, about 0.2 ns an operation, against a delegate-call floor of 1.9 to 2.0 ms.
**Chosen:** (a). It is the only one of the three with no special case and no dependence on a setting, it names
the operation it belongs to, and the measurement says the choice costs about a fifth of a nanosecond an
operation - nothing this goal's budgets would notice. `Scale` needs the 128 bits anyway: an amount near 10¹⁸
times a Q32.32 rate is 127 bits before the shift puts the point back.

### Decision: the names and shape of the four helpers (T9, 2026-12-08)
**Options:** Recorded in full as A19 in questions.md: four calls on `DMath` named `Add`, `Subtract`,
`Multiply` and `Scale`, against a `Multiply(long, Fixed64)` overload for the rate and against a separate
`Money` class. The overload was written out and compiled: it makes `DMath.Multiply(amount, 2)` fail to build,
CS0121, because an `int` converts implicitly both to a `long` and to a `Fixed64` and neither conversion is
better. **Sources:** that build, and design section 5, which holds money as a `long` of minor units rather
than a type of its own. **Chosen:** the four names above, `Scale` for the rate.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 73.3s` (Release; build 5.4s, tests 63.4s, guard
  scan 0.9s), against T8's `GREEN in 72.1s`. The fast Debug gate is `GREEN in 13.5s` (build 8.3s, tests 4.3s,
  guard scan 0.9s). This task adds 967 fast cases and four slow fingerprint rows for about a second of the
  full gate.
- **The economy-scale sizes goal.md names, each against an `Int128`.** 10,000,000,000 units ×
  100,000,000 minor units = 1,000,000,000,000,000,000 exactly
  (`Multiply_TenBillionUnitsByAMillionInMinorUnits_IsABillionBillion`); ten instalments of a hundred thousand
  trillion added one at a time through `Add`, so every intermediate total is range-checked, reaching a billion
  billion (`Add_TenInstalmentsOfAHundredThousandTrillion_SumsToABillionBillion`); and a rate applied to
  999,999,999,999,999,999 - at about 7%, where the answer is a rounded one
  (`Scale_AnAmountNearABillionBillionBySevenPercent_IsTheProductRoundedHalfToEven`), and at exactly a half,
  where the amount lands precisely between two minor units and the even neighbour wins
  (`Scale_AnOddAmountNearABillionBillionByAHalf_IsTheEvenNeighbour`).
- **The whole reference set, four ways.** Every pair of the fifteen reference values - both ends of the range,
  one step inside each, the values around zero and around one, two spread bit patterns - run through each
  helper against an `Int128`, which holds every sum, difference and product of two `long`s exactly:
  `Add_TwoValues_IsTheirExactSumOrThrowsNamingAdd` and its three siblings, 900 cases. `Scale`'s sibling checks
  it against `Fixed64Reference.ProductRoundedHalfToEven`, the floor-then-test-the-remainder form T3 already
  uses, so the two shapes have to agree.
- **The ends, named.** Each helper has a case at `long.MaxValue`, at `long.MinValue`, one step inside each
  (which must not throw) and one step past (which must), with the whole message asserted:
  `Add_ASumThatDoesNotFitInALong_ThrowsNamingAdd` and its three siblings. The corners that catch a lazy check
  are in there: 2⁶² × 2 is one step past the top, `long.MinValue × -1` one step past it the other way, and
  `Scale(long.MaxValue, -1)` fits while `Scale(long.MinValue, -1)` does not, because the lowest value is one
  step further from zero than the highest
  (`Scale_TheEndsOfTheRangeByMinusOne_FitsAtOneEndAndThrowsAtTheOther`).
- **Four fingerprint rows, derived before they were written down.** A Python mirror of the generator, the four
  shapes, the edge table, the FNV fold and the four helpers - the rate one written with exact `Fraction`
  arithmetic and Python's own banker's rounding, nothing like the C# - produced all four constants
  (`tmp/t9/reference.py`, throwaway under A2), and the C# agreed on its first run.

  | row | fingerprint | also recorded as |
  |---|---|---|
  | `Add of long` | `0x8FBFA2D542CFCC60` | T5's `add` |
  | `Subtract of long` | `0x5E1A6B38E855F5D2` | T5's `subtract` |
  | `Multiply of long` | `0x2EC23F39312361BE` | new |
  | `Scale` | `0x8FDAFD153C59C57C` | T5's `multiply` |

  Three of the four coinciding is the point, not a coincidence: a checked sum or difference of two `long`s is
  the arithmetic `Fixed64`'s add and subtract do over the same bits, and scaling an amount by a rate is the
  arithmetic its multiply does, over units instead of 2⁻³² steps. The mirror reproduced T5's `add` and
  `multiply` constants from its own code as the control that says it is the same stream and the same fold.
  They are still rows of their own: each of the mutations below moved one of them and left T5's where it was.
- **Every row was watched failing, and only its own row.** Seven mutations of `DMath.Money.cs`, one at a time,
  against the money tests, the allocation test and the whole fingerprint fixture:

  | mutation | behaviour cases red | fingerprint row that moved |
  |---|---|---|
  | `Add` drops its range check | 49 | `Add of long` |
  | `Subtract` uses the add's sign test | 107 | `Subtract of long` |
  | `Multiply` drops its range check | 151 | `Multiply of long` |
  | `Multiply` tests only the product's high word | 45 | `Multiply of long` |
  | `Scale` ties go up instead of to even | 4 | `Scale` |
  | `Scale` floors instead of rounding | 88, the allocation test's own assertion among them | `Scale` |
  | `Scale` drops its range check | 60 | `Scale` |

  No row recorded by T5, T7 or T8 moved in any of the seven, and the ties-go-up mutation is the one-step
  change goal.md asks to see: it moves only `Scale`, and only through the inputs that land exactly midway.
- **Zero bytes.** `DMathAllocationTests.TheMoneyHelpers_AfterWarmUp_AllocateNothing`, 100,000 measured runs of
  all four after 1,000 warm-up runs. It asserts the four answers too - including a tie that rounds up to
  500,050,500 - so a loop the JIT hoisted away could not pass it. An `Int128` is a struct, so `Multiply` and
  `Scale` reach 128 bits without touching the heap.
- **Debug and Release both.** The money tests are fast tier, so the Debug gate and the Release `-Full` gate
  each run all 967 cases, and both are green above. Nothing here relies on a `checked` context, which is why
  the two builds cannot differ (the decision above).
- **`engine:fixed-math` is unchanged.** `dotnet run -c Release --project src/Economicon.Cli -- bench engine`:
  median 1,326,200 ns, 99th percentile 1,332,800 ns, maximum 1,335,400 ns, hitches 0, bytes 0, against T6's
  1.322 to 1.341 ms and T8's 1.324 ms. Both scenarios still report their missing baseline as their one
  failure, which is A7's state until T19.
- **What the helpers cost, for later.** From the timing console above, a million calls a pass through a
  delegate: `Add` 1.959 to 2.162 ms, `Multiply` 2.344 to 2.390 ms, `Scale` 2.742 to 2.830 ms, against a plain
  wrapping `long` multiply at 1.941 to 1.975 ms and `Fixed64`'s own multiply at 3.477 to 3.716 ms through the
  same delegate. No scenario in this goal times them; T18's mod scenario is where a real number comes from,
  and A17's rule holds until then - no inlining attribute without a measurement that asks for one.

**What was looked at, beyond the tests.** The four were used from outside the engine the way a mod reaches
them: a throwaway console referencing only the built `Economicon.Core.dll`, with no project reference
(`tmp/t9/modlike/`, A2). It printed ten billion units at a million in minor units each as
1,000,000,000,000,000,000; the two economy-scale sums; a treasury of 999,999,999,999,999,999 halved as
500,000,000,000,000,000 and taxed at about 7% as 69,999,999,832,361,936; ten billion units at a price of a
million as a billion billion; and the ties in both signs as the owner's rule reads them - 1 halved to 0, 3 to
2, 5 to 2, -5 to -2. The four failures printed their own messages: `DMath Add overflowed`,
`DMath Subtract overflowed`, `DMath Multiply overflowed` and `DMath Scale overflowed`, each saying which
result it could not hold. `econ info --json` and `econ bench engine` were both run and read; `info` still
reports `Economicon.Core` at tier L.

**Assumption recorded:** A19 - the four live on `DMath` as `Add`, `Subtract`, `Multiply` and `Scale`, the rate
one with a name of its own rather than a third `Multiply`.

**Follow-ups noticed (not tasks)**
- `DMath.Min(1, 2)` and `DMath.Max(1, 2)` do not compile: an `int` converts implicitly both to a `long` and to
  a `Fixed64`, so the two overloads T7 chose are ambiguous for a plain number. Watched this session in the
  same build that ruled out a `Multiply(long, Fixed64)` overload. Nothing in the repo calls them that way, and
  a caller writing `1L` or `(Fixed64)1` is unambiguous, so it is a sharp edge rather than a defect - worth the
  owner's view at the end of the goal, since the fix would be either a differently named pair or a `Fixed64`
  that implements the numeric interfaces A14 declined.
- `Fixed64FingerprintTests` now holds 18 `DMath` rows and 15 `Fixed64` ones, so its name is narrower still.
  T7 and T8 logged the rename and left it to the end of the goal; still the right call, with T11 to T14 all
  adding rows.

**Reviewer.** PASS on the first pass, with one nit, taken: the comment above
`Scale_AProductThatDoesNotFitInALong_ThrowsNamingScale` said the result was "a step and a half too far to
hold", which is wrong for all five of its cases - a rate one step above one overshoots by the amount's own
magnitude divided by 2³², about two billion units, and the last three cases overshoot by far more. The comment
now says that.

The reviewer re-derived all four fingerprint constants in its own Python mirror of the generator and the four
helpers, and confirmed the three coincidences with T5's rows are forced by the arithmetic rather than copied.
It also showed the rows can move, by folding a ties-go-up `Scale` (`0x41C71BA74D522493`), a flooring `Scale`
(`0xBB4EE393F631FBFF`) and an unchecked `Multiply` (`0xF5910973F68BEDCE`) in that mirror, and it reproduced
one row of the mutation table itself. Beyond that it checked `Scale`'s rounding against exact rational
banker's rounding over 400,586 cases with no mismatch, emulated the add's and subtract's sign tests over
839,056 pairs against the exact `Int128` answer, and confirmed that the tie fixup can never turn an in-range
even boundary into an out-of-range value, so the range check after it is exact. Its own run of the full gate
was `GREEN in 75.5s`, against the 73.3s recorded above - the owner's PC is shared with his game, so a gate
time moves by a second or two between runs.

One of its checks is worth keeping in writing: `Assert.That(() => DMath.Add(left, right), TheResultOf(...))`
binds the lambda to NUnit's `ActualValueDelegate<long>` rather than to the void `TestDelegate`, so the
`Is.EqualTo` branch really compares the returned `long` and not a delegate object. The 900-case sweep is
therefore as strong as it reads.

## 2026-12-08 - T10: the reference the accuracy tests are measured against

`DMath.Sqrt`, `Exp`, `Log` and `Pow` land in T11 to T14, and each needs something more precise than
`Fixed64` to be checked against. That reference now exists in the test project, where `BigInteger` and
`System.Math` are allowed and the ban stays on the engine's own types (A4): `AccuracyReference`, a partial
static class over three files - the four functions (`AccuracyReference.cs`), the series they are summed from
(`AccuracyReference.Series.cs`) and the comparison a result is held to (`AccuracyReference.LastPlace.cs`).

- Every function returns a `BigInteger` count of 2⁻¹²⁸ steps: 96 bits past `Fixed64`'s own last place of
  2⁻³².
- `Sqrt` is exact - one integer square root of the value shifted up by 2·128-32 bits, no series at all.
- `Exp`, `Log` and `Pow` are summed at 256 fraction bits and rounded to 128, so their own roundings stay far
  below the step the result carries.
- `ErrorInUlps(result, reference)` reports how far a `Fixed64` sits from the value nearest the reference, in
  units of the last place, as an `Int128` - the distance between two `Fixed64` values can be wider than a
  `long` holds. It refuses rather than guessing when the reference sits within its own uncertainty of the
  midway point between two values, and when the reference is outside the range a `Fixed64` holds.

### Decision: what the accuracy tests check the four functions against (T10, 2026-12-08)
**Options:** Four, of which one is ruled out by arithmetic before any measurement. (a) `double`: binary64
carries a 53-bit significand and a `Fixed64` counts 64 bits of value, so two `Fixed64` values 2³² steps apart
already collide in a `double` - it cannot hold a large value exactly, let alone decide its last bit. goal.md
rules it out too, and this is why. (b) **Binary fixed point on `BigInteger` with 96 extra fraction bits**:
every function returns a count of 2⁻¹²⁸ steps, summed at 256 fraction bits and rounded once at the end. The
error is then bounded by counting truncations, each at most one step of the working scale, which is how MPFR
bounds its own functions (section 2.1, Rules 1 to 9, and section 5.3, where a series summed exactly over
integers has its truncation bounded by the first neglected term). Measured cost below. (c) Exact rational
arithmetic (a numerator and denominator per value): exact for a square root's own decision, but `Exp`, `Log`
and `Pow` are irrational, so a rational implementation still truncates a series - it only moves where the
truncation happens, while every term multiplies the denominator by the term's own order and the numbers grow
without bound as the series runs. It would need the same error argument as (b) and more work per term.
(d) A correctly-rounded arbitrary-precision library in the MPFR style, with Ziv's strategy: it would answer
the last bit without an uncertainty band at all, and it is a new package, which design section 11 and
goal.md *Decisions already made* rule out without the owner.
**Sources:** *The MPFR Library: Algorithms and Proofs* (the MPFR team, https://www.mpfr.org/algorithms.pdf,
read this session): section 1 and 2.1 for ulp calculus and error in ulps of the working precision; section 2.8
for the exponential's error, `error(v) ≤ (c_v + c*_u·2^(exp(u)+1)·k_u)·ulp(v)` - an error in the argument comes
out multiplied by about the size of the result, which is what sizes the working scale here; section 4.4 for
exp as a Taylor series after argument reduction; section 4.5 for log by the arithmetic-geometric mean;
section 5.3 for the log 2 constant as an exactly summed series. `BigInteger` "Represents an arbitrarily large
signed integer", immutable, "whose value in theory has no upper or lower bounds"
(https://learn.microsoft.com/en-us/dotnet/api/system.numerics.biginteger, read this session). The published
digits the reference is held to: https://oeis.org/A002193 (√2), https://oeis.org/A001113 (e),
https://oeis.org/A002162 (the natural logarithm of 2), all read this session and quoted in the tests with
their links.
**Chosen:** (b). It needs no package, it is 150 lines of shifts, multiplications and divisions of exact
integers, and its error is bounded by counting them.

### Decision: how many bits the reference carries, and what its error bound is (T10, 2026-12-08)
**Options:** goal.md asks for 32 bits past `Fixed64`'s last place, so 64 fraction bits would meet it. Each
option below is a pair - the bits the result carries and the bits the series is summed at - and each has to be
judged against its *own* step, not against another option's. (a) 128 fraction bits, summed at 256: the series'
error lands about 2⁻²¹³ and `Pow`'s about 2⁻¹⁷⁹, so the half step at 2⁻¹²⁹ has about 50 bits of headroom even
on the worst function. (b) 96 fraction bits, summed at 192: this would work too. `Pow` is where the margin
goes - the logarithm's error comes out multiplied by the exponent, up to 2³¹, and then by the size of the
result, up to e²⁴ (MPFR, section 2.8), which is 66 bits of it - and at a 192-bit working scale that leaves
`Pow` at about 2⁻¹¹⁸, still 21 bits below the half step at 2⁻⁹⁷. It is cheaper and tighter: 96 bits is about
29 decimal places, so a published-digit test would pin 29 rather than 38. (c) Three scales, one per function:
`Sqrt` needs no working scale at all and `Pow` needs the most, so this is the tightest - and it is three error
arguments to write, three to review and three to redo when T14 settles what `Pow` accepts.
**Sources:** The term counts at the 256-bit working scale, computed exactly with Python's `Fraction`: the
exponential's series runs 176 terms at an argument of 24, 58 at 1 and 20 at a thousandth; the inverse
hyperbolic tangent behind the logarithm runs 81 terms at a third, 4 at a billionth. Each term costs at most
two truncations of one step of the working scale, and a truncation early in the exponential's series is
carried by the terms after it, so it comes out multiplied by up to e²⁴: the series' own error is therefore
about 2⁻²¹³ at the top of the range, not the 2⁻²⁴⁷ a plain count of truncations would say. The one rounding to
128 bits costs half a step, which is what the bound is made of. The published digits above measure the whole
claim: the reference's e, √2 and logarithm of 2 each sit within 2 steps of 2⁻¹²⁸ of 99 to 105 published
decimal digits - read in decimal, they follow the published expansion for 38 places before parting from it.
**Chosen:** (a). One scale for all four functions, with about 50 bits of headroom on the one whose error
compounds most, so a later task that widens what a function accepts - T14 deciding `Pow`'s bases and
exponents - does not have to re-argue the bound; and 38 decimal places pinned by the published digits rather
than 29. The cost of the extra bits is not what sent the accuracy tests to the slow tier: at a 192-bit scale
they would still be seconds (A20). `Uncertainty = 2` steps of 2⁻¹²⁸ is stated on the type and used by the
comparison. Two
rather than one because `Sqrt` is a floor, whose error is up to a whole step, and because a published-digit
comparison rounds the decimal expansion once itself. For a square root the band can never matter: the exact
product `v - m²` for a midway value `m` is a non-zero multiple of 2⁻⁶⁶, and `√v + m < 2¹⁶·⁵`, so a true square
root is never nearer than about 2⁻⁸²·⁵ to the midway point between two `Fixed64` values - 2⁴⁵ times the
reference's whole uncertainty. For `Exp`, `Log` and `Pow` no such bound exists, which is why the comparison
refuses instead of guessing there.

**Evidence.**

- **What 100,000 inputs cost, and the tier that follows.** `tmp/t10/timing/`, a throwaway console that
  compiles the three reference files against the built Release `Economicon.Core.dll` and times each function
  over 100,000 inputs - a magnitude drawn log-uniformly over the whole accepted range, from the same
  SplitMix64 counter T5's input set uses - as the median of seven passes after a warm-up pass, on the owner's
  PC under the agent job:

  | function | 100,000 inputs (median) | each | fastest to slowest pass |
  |---|---|---|---|
  | `Sqrt` | 198.3 ms | 2.0 µs | 196.7 to 198.7 ms |
  | `Log` | 1,125.1 ms | 11.3 µs | 1,121.5 to 1,136.0 ms |
  | `Exp` | 1,637.4 ms | 16.4 µs | 1,623.5 to 1,716.8 ms |
  | `Pow` | 3,127.6 ms | 31.3 µs | 3,121.0 to 3,161.7 ms |
  | `ErrorInUlps` | 27.6 ms | 0.3 µs | 27.0 to 33.3 ms |

  So the 100,000-input accuracy tests of T11 to T14 are slow tier (A20): three of the four are past a fast
  test's second on the reference alone, and the four together are about 6 seconds of the full gate. The
  reference's own 51 cases stay fast - 33 ms for all of them.
- **The reference held to values known exactly.** `AccuracyReferenceTests`, 51 cases in the fast tier.
  Exactly, with no tolerance at all: the root of five perfect squares, zero and one and four and 2¼ and
  46340² (the largest square a `Fixed64` holds); `Exp` of zero is one; `Log` of one is zero; `Log` of a half
  is the logarithm of two negated, which holds because both are a whole number of logarithms of two and
  nothing else; `Pow` with an exponent of zero is one.
- **The reference held to published digits.** Within 2 steps of 2⁻¹²⁸ of the decimal expansions read this
  session: √2 to 60 digits (`Sqrt_OfTwo_IsThePublishedDigits`), e to 105 digits
  (`Exp_OfOne_IsThePublishedDigitsOfE`), and the natural logarithm of 2 to 99 digits
  (`Log_OfTwo_IsThePublishedDigits`). The logarithm of two is not a constant copied into the source: it is
  summed as twice the inverse hyperbolic tangent of a third, so that test measures the series, not a
  transcription.
- **The reference reached another way.** Identities that run the series over different arguments and have to
  meet: a root squared again is the value it was taken of, at both ends of the range
  (`Sqrt_SquaredAgain_IsTheValueItWasTakenOf`); e to a sum is the product of e to each part
  (`Exp_OfASum_IsTheProductOfTheExponentialOfEachPart`); e to a value times e to its negation is one, which is
  the only check on the reciprocal branch (`Exp_TimesTheExponentialOfTheSameValueNegated_IsOne`); the
  logarithm of a product is the sum of the logarithms, over 3·5 and 7·9 so the mantissa's series carries the
  result (`Log_OfAProduct_IsTheSumOfTheLogarithmOfEachFactor`); a whole power is the repeated product, 2¹⁰ and
  3⁵ (`Pow_WithAWholeExponent_IsTheRepeatedProduct`); and a half power is the square root, which the reference
  reaches exactly and by a different route (`Pow_WithAnExponentOfAHalf_IsTheSquareRoot`).
- **The boundaries, each with its own test.** `Sqrt` of a negative value, `Log` and `Pow` of zero and of a
  negative value, `Exp` of an argument past 24 away from zero in both signs and at `int.MaxValue`, and `Pow`
  whose exponent times the logarithm is past that (2¹⁰⁰⁰). Each throws an `ArgumentOutOfRangeException` whose
  message names the reference function, so a later task that reaches past the range reads why rather than a
  wrong number.
- **Every test was watched failing.** Twelve mutations of the reference, one at a time, against its own 49
  cases (`tmp/t10/probe.py` and `probe2.py`, throwaway under A2):

  | mutation | cases red |
  |---|---|
  | the root comes back a step high | 4 |
  | the root is refined once and no more | 12 |
  | the exponential series loses a bit of scale a term | 7 |
  | a negative argument is not turned into a reciprocal | 4 |
  | the logarithm forgets the scale its mantissa came from | 10 |
  | the logarithm uses its argument instead of the series | 4 |
  | the power takes its exponent a whole number too high | 7 |
  | the nearest value is always the one below | 2 |
  | nothing is held back near the midway point | 3 |
  | the range a Fixed64 holds is not checked | 1 |

  Two more could not be run and say something either way. "The root is never refined" and "the power ignores
  its exponent" do not compile at all - CS0162 for unreachable code and IDE0060 for a parameter that stops
  being read - so the analyzers caught them before any test could; both were rewritten into the forms above,
  which do compile and are red. "The exponential stops a term early", dropping terms worth one step of
  2⁻²⁵⁶, leaves all 49 green, and that is the working scale doing its job rather than a gap: a change 128 bits
  below the step the result carries cannot show in the result, which is the whole reason for summing there.
  The one-step-high root is worth reading twice: it is caught by the five perfect squares, which assert
  exactly, and not by the published digits, whose 2-step band has to allow a floor's own step. Exactness and
  the digits each carry what the other cannot.
- **What was looked at, beyond the tests.** A throwaway console printed the reference's own numbers in decimal
  to 42 places beside the published digits (`tmp/t10/look/`, A2). Read by eye: its √2, e and logarithm of 2
  each follow the published expansion for 38 to 39 decimal places and then part from it, which is where
  2⁻¹²⁸ (about 2.9e-39) says they must. The same run printed the numbers T12 and T13 will need: the logarithm
  of the largest `Fixed64` is 21.487562597358304591825775547954923, the logarithm of the smallest step is
  -22.180709777918249901351427886661650, e²¹ is 1,318,815,734.48 and fits a `Fixed64` while e²² is
  3,584,912,846.13 and does not. It also printed the measure itself, over the nearest `Fixed64` to √2 (raw
  6,074,001,000) and the two steps either side: -2, -1, 0, 1, 2 units of the last place, as it reads.
  `econ info --json` still reports `Economicon.Core` at tier L; nothing under `src/` changed in this task, so
  the engine's own behaviour and the benchmark scenarios are untouched.

**Assumptions recorded:** A20 - the four 100,000-input accuracy tests of T11 to T14 run in the slow tier, with
the measured cost behind it. A21 - the comparison refuses rather than guessing when the reference sits within
its own uncertainty of the midway point between two `Fixed64` values.

**Follow-ups noticed (not tasks)**
- `AccuracyReference.Exp` accepts arguments to 24 away from zero, which is past where a result fits a
  `Fixed64` (21.4875... at the top, -22.1807... at the bottom). That is on purpose: T12 has to find those two
  boundaries and test the step either side of each, which means asking the reference for results just past
  the range. If T12 ends up wanting the exact boundary from the reference rather than from a walk, a member
  that returns it is additive.
- The reference has no `Pow` for a negative base. goal.md leaves what `Pow` accepts to T14; if T14 accepts a
  negative base with a whole exponent, the reference needs the sign put back on top of the magnitude's
  power - about six lines and a test, not a rewrite.
- **The gates.** `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 68.1s` (Release; build 3.8s,
  tests 63.3s, guard scan 1.0s), against T9's `GREEN in 73.3s` - the reference's 51 cases are 33 ms and the
  machine is shared, so the difference is noise either way. The fast Debug gate is `GREEN in 13.1s` (build
  7.9s, tests 4.2s, guard scan 0.9s). Nothing under `src/` changed, so no public API, fingerprint row or
  benchmark number moves in this task.

**Reviewer.** CHANGES REQUIRED on the first pass, one required finding and five optional, four of them taken.

- **Required, taken.** The second decision record rejected the 96-bit option with the wrong comparison: it
  weighed that option's `Pow` error against the step a 128-bit result carries rather than against its own.
  At 96 result bits and a 192-bit working scale `Pow` lands about 2⁻¹¹⁸, which is 21 bits below that option's
  own half step - so it would have worked, and "not enough for `Pow`" was false. The record now judges each
  option against its own step and gives the real reason for 128 over 96: one scale for all four functions with
  about 50 bits of headroom on the function whose error compounds most, so T14 settling what `Pow` accepts
  does not reopen the bound, and 38 decimal places pinned by the published digits instead of 29. The reviewer
  checked that the tier in A20 does not depend on it either way.
- **Taken.** The series' error bound was too strong by 34 bits: a truncation early in the exponential's series
  is carried by every term after it, so it comes out multiplied by up to e²⁴ and the bound is about 2⁻²¹³, not
  the 2⁻²⁴⁷ a plain count of truncations gives. The conclusion is unchanged - still about 84 bits below the
  half step - and the record now says the right number.
- **Taken.** `IdentityTolerance` was 2¹⁰ with a comment whose own reasoning did not cover its widest case: e⁷
  times e⁻⁷ bounds at about 2,200 steps against a 1,024-step tolerance, and it passed only because the real
  error is the half-step rounding rather than the declared band. Now 2¹² with the worst case written out.
- **Taken.** `Pow` had no case with a negative exponent, so its route into the exponential's reciprocal branch
  was only covered through `Exp` itself. `Pow_WithANegativeExponent_IsOneOverThePositivePower` covers 2⁻¹ and
  2⁻¹⁰.
- **Taken.** status.md's `**Now:**` line was in the past tense where the format asks for the present.
- **Left as it is.** The `nearest < long.MinValue` half of the range check is unreachable from all four
  functions today (`Exp` and `Pow` are positive, `Log` never goes below -22.19) and so is untested. It is a
  symmetric bound on a comparison that costs nothing, and T14 may yet give `Pow` a negative result; removing
  half of it to chase coverage would be the wrong trade.

The reviewer's own evidence is worth keeping: it reimplemented all three reference files in Python and
compared them against `decimal` at 180 digits over 700 inputs - 300 `Log` and `Sqrt` over the whole raw range,
200 `Exp` over ±24, 200 `Pow` with the exponent at the edge of the band - and found the reference correctly
rounded to 2⁻¹²⁸ on every one of them, 0 steps out, including `raw = 1`, `long.MaxValue`, `Exp(23.9)` and
`Pow(1+2⁻³², 2·10⁹)`. It proved termination for each loop over every accepted input (the square root's
estimate starts strictly above the root for both parities of the bit length; the exponential's terms shrink
once the order passes an argument the guard holds to 24; the atanh series is only ever called with an argument
under a third, because the mantissa is normalised first). It checked all three published constants against its
own 160-digit expansions - exact prefixes, no transcription error - and confirmed that the decimal conversion
in the test is low by less than 10⁻⁵⁹, far under the half step it rounds by. It re-measured the cost table
within 2%, and it ran two mutations of its own: a root a step high turns 4 cases red, and a truncating
`Rounded` turns 1 red, caught by `Log_OfAHalf_IsTheLogarithmOfTwoNegated`. Its own full gate was
`GREEN in 74.1s`.

PASS on the second pass, with one nit taken: three forward-looking mentions of the reference's case count
still said 49 after the new `Pow` case made it 51, and the gate line quoted the run before the fixes. Both are
current now. The reviewer re-derived every number that changed - option (b)'s `Pow` error at 2⁻¹¹⁸·⁴ against
its own half step of 2⁻⁹⁷, option (a)'s 2⁻²¹³ and 2⁻¹⁷⁹, the decimal places each scale pins (28.9 and 38.5),
and the widest identity case at about 2,200 steps - and confirmed that the new `Pow` case is the only test
that drives the power into the exponential's reciprocal branch: remove that branch and 2⁻¹ comes out as 2.

## 2026-12-08 - T11: `DMath.Sqrt` for `Fixed64`, correctly rounded

`DMath.Sqrt(Fixed64)` is in `src/Economicon.Core/DMath.Sqrt.cs`, 50 lines of 64-bit integer arithmetic. The
root of `raw`·2⁻³² in the same 2⁻³² steps is the integer square root of `raw`·2³², so the whole function is
one integer square root of a radicand up to 95 bits wide, and the part of the radicand the root leaves over
decides the rounding. Three facts fall out of that shape and are worth stating, because each removed work the
task looked like it needed:

- **Nothing can overflow.** A 95-bit radicand has a root of at most 48 bits. `Sqrt` is the only `DMath`
  function with no range check at all, and the only `Fixed64` operation so far that cannot throw on a value
  it accepts.
- **The even-neighbour rule is never reached.** A root exactly midway between two values would need the
  radicand to be `s² + s + ¼`, and the radicand counts whole steps. goal.md's rounding rule (nearest, ties to
  even) is met vacuously, and the implementation needs no tie branch.
- **The radicand's low 32 bits are zero**, so the bit feed is a `ulong` of the value's own raw bits and the
  16 pairs of zeros below them fall out of the same shift. No `UInt128` appears in the function.

### Decision: how `DMath.Sqrt` computes its integer square root (T11, 2026-12-08)
**Options:** Five, written out and measured against each other in `tmp/t11/spike/` (throwaway under A2),
each first checked for correctness against a `BigInteger` reference over the same 100,000 log-uniform inputs
plus 13 edges - all five were right on every one of them, so the choice is cost and code, not correctness.
(a) **Digit-by-digit in base four, branchless, 64-bit state**: one root bit a pair of radicand bits, the bit
set exactly when the remainder covers 4·root + 1. 39.2 ns a call, about 32 iterations on an average input and
48 on the widest. 15 lines, no division, the exact remainder for free, and the iteration count a function of
the value's bit length alone. (b) The same loop with an `if` instead of a borrow mask: 91.6 ns, 2.3x (a). The
comparison goes either way about half the time over real values, so it is mispredicted on about every other
pair - the measurement that decided the mask. (c) The same loop with a fixed 48 iterations and a `UInt128`
bit feed: 53.7 ns, 1.4x (a). Skipping the leading zeros is worth 27% and costs one `LeadingZeroCount`.
(d) **Newton's method over `UInt128`** from a seed a power of two above the root, iterating while the
sequence falls: 39.1 ns, the same as (a) within the noise, because `UInt128.DivRem` on a 96-bit dividend is
about 11 ns here (T4) and the seed is accurate to about one bit, so it takes six divisions. It also needs a
termination argument rather than a loop bound, and a separate 128-bit multiply afterwards to get the
remainder the rounding needs. (e) **Newton seeded by the root of the top 32 bits**, two steps and no loop
condition: 34.2 ns, 15% faster than (a) and the fastest of the five. It is (a)'s loop over 16 iterations, two
`UInt128` divisions, a walk-down fixup and a 128-bit multiply - about three times the code and three separate
correctness arguments (the seed sits strictly above the root; it is accurate to about 15 bits; two steps
therefore reach the floor). At a direct call site rather than through a delegate the three contenders measure
40.1, 39.0 and 33.9 ns, so the ordering is the body's and not the call's.
**Sources:** *Integer square root*, Wikipedia revision 1384424038
(https://en.wikipedia.org/wiki/Integer_square_root), read this session. It gives (a) in the iterative form it
credits to Guy (1985), "Fast integer square root by Mr. Woo's abacus algorithm", and the definition the
remainder is taken from, `isqrt(y) = max{x : x² ≤ y < (x+1)²}`. For (d) it gives the integer Heron iteration
`x(k+1) = floor((x_k + floor(n/x_k))/2)` with its convergence argument - every iterate is a positive integer,
the sequence decreases while `x_k ≥ r+1`, and it oscillates between `r` and `r+1` exactly when `n+1` is a
perfect square - and the warning that decided (e) over (d): "less than one bit precision per iteration is
gained at the beginning. This means that the choice of the initial estimate is critical". Its worked example
is `isqrt(2000000)`, 14 passes from a seed of 1,000,000 against 4 from 2,048. The page also states the
recursive Karatsuba-style `SqrtRem` of Zimmermann (1999) and its recurrence `T(n) = T(n/2) + O(n)`, and says
that method is "mainly used for arbitrary-precision arithmetic on very large integers"; at 96 bits the
recursion is two levels deep and its own base case is (a), which is why it was not written out. (The two
primary papers could not be read: https://gmplib.org/manual/Square-Root-Algorithm refused the connection and
the Zimmermann paper returned 404 at
https://members.loria.fr/PZimmermann/papers/sqrt.pdf and an access-denied page at
https://inria.hal.science/inria-00072854/document, so nothing is cited from either.)
`BitOperations.LeadingZeroCount`
(https://learn.microsoft.com/en-us/dotnet/api/system.numerics.bitoperations.leadingzerocount), read this
session: "This method is similar in behavior to the x86 instruction LZCNT". The page does **not** document
what it returns for zero, which is why the function returns zero's root before reaching it rather than
relying on an undocumented value - and why the shift below it is provably in 0 to 62.
**Chosen:** (a). It is the smallest of the five by a wide margin, has one correctness argument rather than
three, needs no division and no 128-bit value anywhere, and its iteration count is bounded by the value's bit
length rather than by a convergence proof. The 15% (e) would buy is 0.15 ms of the `dmath` scenario's 6.9 ms
budget for 100,000 calls, and the performance rule asks for a measurement showing the need before
optimising; T15 measures that scenario, and if the budget bites, (e)'s number and shape are recorded here.

**Evidence.**

- **Correctly rounded over the whole accepted range.** `DMathAccuracyTests`
  (`Sqrt_OverTheWholeAcceptedRange_IsTheNearestValueToTheTrueRoot`), slow tier per A20: 100,000 generated
  inputs with the 12 edges among them, every one measured against T10's reference with
  `AccuracyReference.ErrorInUlps`. The worst error over the set is **0 units of the last place** - not a
  bound, the nearest value every time. The set itself is held to its spread by
  `GeneratedInputs_AreTheSpreadTheFunctionsAreMeasuredOver`: every edge generated, 38,239 inputs in the last
  steps above zero, 31,215 around one, and all 63 powers of two a non-negative value can fall on. The
  reference cannot refuse on a square root, which is what lets this assert 0 rather than a band: a true root
  is never nearer than about 2⁻⁸²·⁵ to the midway point between two `Fixed64` values, 2⁴⁵ times the
  reference's own uncertainty (T10's record).
- **The cases a reader can check by hand.** `DMathSqrtTests`, 21 cases in the fast tier: the roots of five
  squares of whole numbers exactly (zero, one, four, nine and 46,340², the largest square a `Fixed64` holds);
  the roots of two even powers of two exactly, which reach both ends (the smallest step's root is 2⁻¹⁶,
  2³⁰'s is 2¹⁵); four irrational roots at the nearest step; both sides of the rounding boundary; the three
  largest values; and four negative values that throw.
- **The rounding boundary, both sides.** `Sqrt_OfAValueJustBelowTheMidwayPoint_IsTheStepBelow` takes the two
  values a step either side of one, for which the part of the radicand the floor leaves over is exactly the
  floor itself - one step short of passing the midway point, and as near as a root ever gets from below. A
  comparison written "at least" rather than "more than" rounds both up.
  `Sqrt_OfAValueJustAboveTheMidwayPoint_IsTheStepAbove` takes the tightest case on the other side that a
  value near one reaches, 110 steps of the radicand past the midway point.
- **The fingerprint.** `Fixed64FingerprintTests` gains the `Sqrt` row, `0xB33C_8CBC_253A_630F`, over the same
  million generated inputs as every other row, and the outcome-kinds test now asserts that the row folds both
  a result and a refusal (about half the inputs are negative). goal.md asks progress.md to show the
  fingerprint turning red on a one-step change: changing the rounding from `root + 1` to `root + 2` turns
  exactly one of the 39 rows red - `Sqrt`, folding to `0xE2B095447A319BB5` - and leaves the other 38 green
  (`tmp/t11/probe-fingerprint.py`, A2).
- **Zero bytes.** `DMathAllocationTests.Sqrt_AfterWarmUp_AllocatesNothing`: 1,000 warm-up and 100,000
  measured runs, 0 bytes. Every run takes the root of a whole number, which is irrational, so the rounding
  runs on every one of them and not only the loop; the asserted result is the last run's, the nearest step to
  the root of 100,999.
- **Every test was watched failing.** Twelve mutations of the function, one at a time, against T11's 24 tests
  (`tmp/t11/probe.py`, A2). None survived:

  | mutation | tests red |
  |---|---|
  | the boundary rounds up instead of down | 3 |
  | nothing is rounded, the floor comes back | 8 |
  | every root is rounded up | 11 |
  | one pair of trailing zeros too few | 18 |
  | one pair of trailing zeros too many | 18 |
  | the trial subtraction forgets its odd bit | 17 |
  | the root bit is set when the subtraction borrowed | 17 |
  | the remainder is not restored after a borrow | 16 |
  | a negative value is accepted | 4 |
  | the bits are fed one at a time | 12 |
  | an odd bit length is not rounded up to a whole pair | 11 |
  | the pair taken is the second from the top | 17 |

  The boundary mutation is the thin one, and deliberately so: only the two midway-point cases and the
  100,000-input measurement can see it, which is why those cases are written out by hand rather than left to
  the generated set. One guard has no mutation of its own and should be read as what it is: returning zero's
  root before the loop is not load-bearing for the answer - with it removed, `LeadingZeroCount(0)` gives 64
  on this runtime, the shift count masks to zero and 16 iterations over zeros still give zero - but the
  documentation does not promise that return, and the guard is what keeps the function off it.
- **What was looked at, beyond the tests.** A throwaway console printed `DMath.Sqrt` beside the reference in
  decimal to 30 places over 16 values (`tmp/t11/look/`, A2). Read by eye: √0.5 comes out
  0.707106781192123889 against a true 0.707106781186547524, √2 as 1.414213562384247779 against
  1.414213562373095048, √3 as 1.732050807680934667 against 1.732050807568877293 - each agreeing to about the
  10th decimal place, which is where 2⁻³² (2.3e-10) says they must part - while 100, 2,147,395,600 and 2³⁰
  come out at exactly 10, 46,340 and 32,768. The largest value a `Fixed64` holds roots to
  46,340.950011841487139, and the two highest values come out on the same root, which is what the scales say
  must happen: at that size the root grows about one step for every 92,700 the value grows, and walking down
  from the largest value it takes 82,731 steps before the root changes at all. The
  same run squared each root back: the difference from the value it came from is always well inside one step
  of the root, which is what a correctly placed floor means. `econ info --json` still reports
  `Economicon.Core` at tier L, and the function compiles inside it, so the ban on `System.Math` and floating
  point is holding by construction rather than by review.
- **What the function itself costs.** The same console timed the shipped method over 100,000 log-uniform
  inputs on the owner's PC under the agent job, Release, median of nine passes after a warm-up pass:
  **3.970 ms, 39.7 ns a call** (3.943 to 3.993 ms). That is 0.99 ms of the `dmath` scenario's 6.9 ms budget
  for its 25,000 `Sqrt` calls, leaving 5.9 ms for the 75,000 calls of `Exp`, `Log` and `Pow` that T12 to T14
  add - about 79 ns each. T15 is where that is settled.
- **The gates.** `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 67.5s` (Release; build 3.9s,
  tests 62.5s, guard scan 1.1s), against T10's `GREEN in 68.1s` - the 100,000-input measurement is 0.3 s of
  that and the new `Sqrt` fingerprint row about 0.9 s, which is most of the difference. The fast Debug gate is
  `GREEN in 9.3s` (build 3.9s, tests 4.4s, guard scan 1.1s), against T10's `GREEN in 13.1s`: the new fast
  tests are 21 cases of integer arithmetic and the 100,000-input measurement is slow tier, so the developer
  loop is where it was.

**Assumptions recorded:** A22 - `Sqrt` refuses a negative value with an `ArgumentOutOfRangeException` naming
the function, rather than returning zero or a not-a-number. A23 - each approximated function gets its own
file beside `DMath`'s, and the accuracy measurements share one fixture.

**Follow-ups noticed (not tasks)**
- Option (e) above is 15% faster than what shipped, measured. If T15 finds the `dmath` scenario over its
  budget, that is where the first 0.15 ms is, and this record has its shape.
- `Fixed64` has no `ToString` until T16, so an NUnit equality failure on a `Fixed64` prints the type name on
  both sides and says nothing about which value was wrong. It cost a minute in this task. T16 fixes it for
  every test that compares a `Fixed64`; nothing to do here.
- `Sqrt` is the one function whose result can never leave the range, so it is also the one that could take a
  `Fixed64` and return one without a check in a hot loop. Nothing needs that today.

**Reviewer.** CHANGES REQUIRED on the first pass: one required finding and five nits, five of the six taken.

- **Required, taken, after two attempts.** The justification written on the two-highest-values case was
  false, and contradicted the test's own data: it said "the two highest values differing in the result is
  what shows the last bits are real", while the test asserts the same root for `MaxValue` and `MaxValue - 1`
  and the throwaway console prints one value for both. The reviewer re-ran the console to confirm it. The
  first replacement was wrong in the same way - it put the ratio of the two scales at 2³² - and was caught
  here rather than by the reviewer. What both files say now, and what is true: the two highest values
  collapse onto one root, because at that size a root grows about one step for every 92,700 raw steps of the
  value (twice the root itself, 92,681.90), and walking down from the largest value it takes 82,731 steps
  before the root changes at all. Both numbers are measured over exact integers, not derived, and 82,731 is
  the first drop of the value `Sqrt` returns rather than of the floor underneath it, which is the quantity
  the test asserts. What the case really shows is that the result sits nowhere near the top of the range.
- **Taken.** The A23 heading, which the owner reads, used the word "fixture". The same file's A20 avoids test
  jargon; A23 now says "under one set of accuracy checks".
- **Taken.** The allocation test's comment quoted 317.8033983455971 as the root of 100,999, which is the
  rounded result and not the root (317.80339834558094...), and said every run's root is irrational when 318
  of the 101,000 runs are perfect squares. Both corrected; the last run's is irrational, which is all the
  assertion needs.
- **Taken.** The comment on the borrow mask paired the branchy variant's delegate-harness number (91.6 ns)
  with the shipped form's direct-call-site number (40.1 ns). Both now come from the same harness, 91.6
  against 39.2.
- **Taken.** The public doc comment said "the goal's even-neighbour rule", which means nothing to a modder
  reading it in an editor. It now names the rule itself.
- **Left as it is.** The SplitMix64 mixer is now a second verbatim copy in the test project, beside the
  fingerprint test's. The reviewer called it defensible - both input streams are meant to be pinned by the
  test that uses them rather than by a shared helper - and six lines. If T12 to T14 want a third copy, that
  is when it moves.

The reviewer's own evidence is worth keeping. It reproduced in exact integers: all of `DMathSqrtTests`'
expectations; the accuracy generator and its spread (12 edges present, 38,239 near zero, 31,215 near one, all
63 magnitude bits, worst error 0 units of the last place); the fingerprint row `0xB33C8CBC253A630F` **and**
the mutated `0xE2B095447A319BB5` quoted for the one-step change; the allocation test's asserted raw; and every
decimal quoted above. It re-derived the three arguments the implementation leans on - that no tie is possible,
that `remainder > root` is right at both boundaries and that strict `>` is required, and that the 64-bit
remainder is in range (inside the loop the shifted remainder is below 2⁴⁹·⁵ and the trial below 2⁴⁸·⁵, both
far under 2⁶³, so the borrow shift is sound) - and confirmed the alignment shift is in 0 to 62, loses no bits,
and gives an iteration count of exactly `ceil((bitlen + 32)/2)`. On the options comparison it found the only
harness asymmetry favouring the *chosen* option and no option rejected by a wrong comparison. Its own full
gate was `GREEN in 74.8s`.

PASS on the second pass, with two nits taken. The parenthesis glossing the 92,700 said "the value's own root
over 2¹⁵", which is right only if "the value" means its raw count of steps and is off by 2¹⁶·⁵ under the
reading the same comment gives two sentences earlier; it now says "twice the root itself". And this Reviewer
section's first bullet still presented the superseded 2³² explanation as what the files say; it now states the
measured one as current and the 2³² attempt as superseded. The reviewer re-derived both headline figures
(2·root = 92,681.90 at the top, and 82,731 steps to the first change), and confirmed that 82,731 is the first
drop of the value `Sqrt` returns rather than of the floor underneath it - 36,391 - so it is the quantity the
test actually asserts. Its own full gate on a clean tree was `GREEN in 75.3s`.

## 2026-12-08 - T12: `DMath.Exp` for `Fixed64`, with its error bound measured and stated

`DMath.Exp(Fixed64)` is in `src/Economicon.Core/DMath.Exp.cs`: 64-bit integer arithmetic with one widening
product a step, a 45-entry table and an eight-term series, **within one unit of the last place (2⁻³²) over
the whole range it answers** and **20.6 ns a call** on the owner's PC. Three things the task's shape turned
out to hinge on are worth stating first, because each decided part of the design:

- **Both ends had to be found, not assumed.** goal.md put them at "about 21.4" and "about -22.2". The first
  is near: the largest argument whose result a `Fixed64` holds is 21.487562597263604 (raw 92,288,378,626),
  whose answer is 9,223,372,035,981,320,729 against a `MaxValue` of 9,223,372,036,854,775,807 - 873 million
  steps of headroom, so no implementation error of a step or two can move where the refusal begins. The
  second is not: -22.2 is where the true result falls below one whole step, but the goal rounds to nearest,
  so the answer stays at one step all the way down to -22.873856958467513 (raw -98,242,467,570), where it
  drops below half a step. Both were found by bisecting the reference, and both are literals in the tests.
- **The small end answers rather than refuses** (A24). Zero is a value a `Fixed64` holds and the nearest one
  to the true result, so returning it is the rounding rule every other result follows. The large end has no
  nearest value at all, which is what "does not fit" means, and it throws.
- **Nothing inside can overflow.** Taking out whole logarithms of two leaves a remainder in [0, ln 2), so the
  mantissa is a value in [1, 2) and the only question is whether it can reach two and wrap. It cannot: of the
  64 whole logarithms the range reaches, one - the tenth - is where the remainder comes nearest to ln 2, and
  there it still falls 0.0153 steps of 2⁻³² short (raw 32,747,489,190; the next nearest is 0.0306 short).
  That leaves the mantissa at most 2⁶⁴ less 65,682,018 steps of 2⁻⁶³,
  so `Exp`, like `Sqrt`, needs no range check in its body - only the two guards on its argument.

### Decision: how `DMath.Exp` is computed, and the error it states (T12, 2026-12-08)
**Options:** Five, written out and measured against each other in `tmp/t12/spike/` (throwaway under A2). All
five share the same first step, reducing the argument to whole logarithms of two and a remainder, and differ
in how they turn the remainder into a mantissa. Each was measured against a `BigInteger` reference over
100,000 inputs spread across the whole range plus the 200,000 arguments below the top of it, through a
delegate; the three contenders were timed again at a direct call site, which left the ordering unchanged
(2.413, 3.860 and 2.711 ms against 2.458, 3.954 and 2.635 ms).
(a) **A 45-entry table of e^(j/64) and a nine-term Horner series, 64-bit mantissa**: worst error 1 unit of
the last place, 24.6 ns a call, 92,736 of the 100,000 exactly the nearest value. The table costs 360 bytes
and the series eight widening products. (b) **The same with no table**, Horner over the whole remainder in
[0, ln 2), which needs 20 terms for the same accuracy: worst error 1 unit, 39.5 ns, 1.6x (a). The table buys
12 of the 20 terms for 360 bytes. (c) **Brent's method as MPFR describes it**, halving the remainder four
times, ten terms, then four squarings: worst error **21 units**, 30.6 ns. Each squaring doubles the relative
error before it adds its own, so four of them turn a half-step rounding into eight, and no term count fixes
that - the method is for arbitrary precision, where the working precision simply grows. (d) **Bit
decomposition**, a 20-entry table of e^(2⁻ⁱ) multiplied in for each set bit and a shift-add tail for the
rest: worst error **19 units** and 128.6 ns, the slowest and nearly the least accurate. Its first form was
far worse (1.4 million units) because 1 + 2⁻ⁱ is only good to 2⁻²ⁱ; adding the square term brought it to 19,
and the 40-odd shift-adds a call are what the time goes on. (e) **(a) with a 2⁻¹²⁷ mantissa**, the table
holding 128-bit entries and two products instead of one in the combining step: worst error 1 unit, 26.4 ns,
and 99,753 of the 100,000 exactly nearest - 30 times fewer off-by-ones than (a), for 7% more time and a
table of 720 bytes.
**Sources:** fdlibm's `__ieee754_exp` (https://www.netlib.org/fdlibm/e_exp.c, Sun Microsystems 2004, read
this session) is the shape (a), (b) and (e) take. It states the reduction as "Reduce x to an r so that
|r| <= 0.5*ln2 ~ 0.34658" and "x = k*ln2 + r", the reconstruction as "exp(x) = 2^k * exp(r)", and it reaches
r by rounding k to nearest (`k = (int)(invln2*x+halF[xsb])`) where the table here floors instead, which is
what makes the remainder non-negative and the table one-sided. It holds ln2 in two parts, ln2HI and ln2LO,
with the comment "t*ln2HI is exact here" and, on `r = hi-lo`, "Here r will be represented as r = hi-lo for
better accuracy" - the same problem the 96-bit constant here solves by being wider than the argument rather
than by splitting. For the remainder it uses a degree-5 Remez polynomial in r² whose "maximum error of this
polynomial approximation is bounded by 2**-59", claiming "the error is always less than 1 ulp (unit in the
last place)" overall: a Remez fit is the one thing not copied here, because 2⁻⁵⁹ is far short of what a
63-bit mantissa needs and a fit tight enough would have to be generated and then trusted, where a Taylor
series' error is a term that can be bounded by reading it. Its thresholds are the same two-ended shape:
"if x > 7.09782712893383973096e+02 then exp(x) overflow" and "if x < -7.45133219101941108420e+02 then exp(x)
underflow". MPFR's *The MPFR Library: Algorithms and Proofs*
(https://www.mpfr.org/algorithms.pdf, section 4.4, read this session) gives (c): "if r = (x - n log 2)/2^k
where 0 <= r < log 2, then exp(x) = 2^n * exp(r)^(2^k)", with "As r < 2^-k, if the target precision is n
bits, then only about l = n/k terms of the Taylor expansion are needed" and the optimal k "about n^(1/2)"
for a naive sum - at 64 bits that is k = 8, close to the four that measured best here. Its section 2.8 is
the error analysis both the reference (T10) and the bound below rest on: "error(v) = |v - e^x| <= |v - e^u|
+ |e^u - e^x| <= c_v ulp(v) + e^t|u - x| with Rolle's theorem", so an error in the argument comes out
multiplied by the result.
**Chosen:** (a), with eight terms rather than nine. It is the fastest of the five and the smallest, its
bound is the same one unit (e) reaches, and the bound is not merely measured but adds up: the table entry is
within half a step of 2⁻⁶³, the series' own roundings leave the mantissa within 0.05 of a step more, the
combining step's rounding is another half, and the series argument's truncation from 2⁻⁹⁶ to 2⁻⁶⁸ is 0.06 -
1.13 steps of 2⁻⁶³ in all. The final shift is by at least one bit, so that is at most 0.57 of the result's
last place, and the rounding there adds half: 1.07, and against a result that counts whole steps, at most
one. (e)'s extra accuracy buys nothing the stated bound can show, and the one place it would matter is
`Pow`, which multiplies up whatever `Log` rounds - T14 should take the mantissa and power of two from inside
`Exp` rather than its rounded result, and (e)'s numbers are here if that is not enough.

**Evidence.**

- **Within one unit of the last place over the whole range.** `DMathAccuracyTests`
  (`Exp_OverTheWholeAcceptedRange_IsWithinOneUnitOfTheLastPlace`), slow tier per A20: 100,000 generated
  arguments with the 12 edges among them, each measured against T10's reference with
  `AccuracyReference.ErrorInUlps`. **95,773 are exactly the nearest value, 4,227 are one step off, and none
  is further.** goal.md asks `Exp` for a stated bound rather than for correct rounding, and one unit is
  what the method gives: at the top of the range one unit of the last place *is* the mantissa's 63rd bit, so
  no 64-bit mantissa can promise the nearest value there. The set has its own spread check
  (`GeneratedExponents_AreTheSpreadExpIsMeasuredOver`): every edge generated, 14,564 arguments within a
  million steps of the top and 14,503 of the bottom, 47,961 negative, all 37 powers of two the range
  reaches, and answers that reach both a single step (15,480) and the top quarter of the range (15,662).
  Exp draws this set rather than narrowing `Sqrt`'s (A25): `Sqrt`'s spans the whole of `Fixed64` and holds no
  negative value, so narrowed it would measure the refusal and never see half of `Exp`'s range.
- **The cases a reader can check by hand.** `DMathExpTests`, 21 cases in the fast tier: zero exactly one;
  nine whole-number arguments against the reference's nearest step, taken in Python over exact integers,
  from -22 (one step) up to 20 (two million billion steps); the rounded logarithm of two, which comes out
  exactly two and is the argument that drives the reduction hardest; the top of the range; the two arguments
  a step either side of each end; and the 45 arguments where the table is the whole answer, each held to the
  reference at no units off. That last one is what holds the table itself: an entry mistyped or generated at
  the wrong scale shows up nowhere else, which the probe below confirms.
- **The one case the bound is spent on, written out.** `Exp_OfAWholeNumberWhoseResultFillsTheRange_...` takes
  the argument 21, where the true nearest step is 5,664,270,449,055,626,585 and the function gives the step
  above it. It is in the fixture by name so a reader can see what one unit of the last place means here
  rather than taking it from a measurement: the answer is still exact to 18 of its 19 digits.
- **The fingerprint.** `Fixed64FingerprintTests` gains the `Exp` row, `0x2F45_963E_9F9C_3952`, over the same
  million generated inputs as every other row, and the outcome-kinds test now asserts the row folds both an
  answer and an overflow - and only those two, because everything below the small end is an answer of zero
  rather than a refusal. goal.md asks progress.md to show the fingerprint turning red on a one-step change:
  adding one step to every result turns exactly one of the 40 rows red, `Exp`, folding to
  `0x86D9D570B153A23E`, and leaves the other 39 green.
- **Zero bytes.** `DMathAllocationTests.Exp_AfterWarmUp_AllocatesNothing`: 1,000 warm-up and 100,000
  measured runs walking the whole range in steps of 1,886,000, so every table entry and every shift the
  scaling takes is reached; 0 bytes. This test earned its place immediately. The two tables were written
  first as `ReadOnlySpan<ulong>` properties over collection literals, which read better than fields - and
  allocate **144 bytes a call**, because the compiler only lays a span of constants out in the assembly for
  single-byte types and hands out a fresh array for anything wider (confirmed on its own in
  `tmp/t12/alloc/`: 72 bytes a call for a five-element `ReadOnlySpan<ulong>`, 0 for a `ReadOnlySpan<byte>`).
  They are private `static readonly` fields, read and never written.
- **Every test was watched failing.** Fourteen mutations of the function, one at a time, against T12's
  tests (`tmp/t12/probe.py`, `probe2.py`, `probe3.py`, A2):

  | mutation | tests red |
  |---|---|
  | the table is read one entry too low | 15 |
  | the series argument is taken at the wrong scale | 14 |
  | the table and the series are added instead of multiplied | 14 |
  | the last step floors instead of rounding | 6 |
  | the tie at the one shift a ulong cannot take goes the other way | 4 |
  | a negative remainder is not corrected | 3 |
  | a remainder past the logarithm of two is not corrected | 3 |
  | every product floors instead of rounding | 2 |
  | the series drops its last term | 1 |
  | a tie rounds up instead of to the even neighbour | 1 |
  | the largest exponent is one step too high | 1 |
  | the smallest exponent is one step too high | 1 |
  | the binary logarithm of e is one step out | 0 |
  | the logarithm of two is one step out | 0 |

  **The probe changed the shipped code.** The series had nine terms, and dropping the ninth turned no test
  red - not a gap in the tests but dead work in the function: a ninth term is under 2⁻⁷²·⁵ of the answer, a
  thousandth of its last place. It was removed, and the `Exp` fingerprint over a million inputs did not
  move, which says the term changed no result at all. With eight, dropping the last one *is* caught, and
  dropping the eighth would put 0.8 of a last place back and break the bound. Every term now carries.

  The two survivors are the last steps of the two constants, and both survive by design rather than by
  oversight. `BinaryLogarithmOfE` only has to pick the whole number of logarithms of two to within one,
  which the remainder's own two comparisons then correct - that is what those comparisons are for, and the
  mutation that removes either of them is caught three times over. The logarithm of two is held at 2⁻⁹⁶,
  which is 33 bits finer than anything a result can show, so its last step is not meant to be observable;
  what is observable is the constant being wrong by more, which the hand-checked cases and the 100,000-input
  measurement would both catch. A test that pinned either constant's bits would be testing the source
  against itself.
- **What was looked at, beyond the tests.** A throwaway console printed `DMath.Exp` beside the reference in
  decimal to 30 places over 16 arguments (`tmp/t12/look/`, A2). Read by eye: e comes out
  2.718281828565523028 against a true 2.718281828459045235, e⁻¹ as 0.367879441240802407 against
  0.367879441171442321, and e¹⁰ as 22026.465794806601479 against 22026.465794806716516 - each agreeing to
  about the 10th significant figure past the point, which is where 2⁻³² (2.3e-10) says they must part -
  while e⁰ is exactly one and e to the rounded logarithm of two is exactly two. At the top, the largest
  argument gives 2147483647.796632891 against a true 2147483647.796632891, just under the 2³¹ the format
  holds. The same run walked the million arguments below the top of the range and found **no argument whose
  answer steps backwards** as the argument steps forward, so the one-unit bound does not cost monotonicity
  where it is loosest. `econ info --json` still reports `Economicon.Core` at tier L, and the function
  compiles inside it, so the ban on `System.Math` and floating point holds by construction and not by
  review.
- **What the function itself costs.** The same console timed the shipped method over the accuracy fixture's
  own 100,000 arguments on the owner's PC under the agent job, Release, median of nine passes after a warm-up
  pass: **2.057 ms, 20.6 ns a call** (2.052 to 2.085). Over 100,000 log-uniform arguments, which lean small,
  it is 1.977 ms, 19.8 ns a call. That is 0.51 ms of the `dmath` scenario's 6.9 ms budget for its 25,000
  `Exp` calls; with `Sqrt`'s 0.99 ms, 5.4 ms is left for the 50,000 calls of `Log` and `Pow`, about 108 ns
  each. T15 is where that is settled.
- **The gates.** `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 71.2s` (Release; build 5.4s,
  tests 64.7s, guard scan 1.2s), against T11's `GREEN in 67.5s` - the new 100,000-input measurement is about
  1 s of that and the new `Exp` fingerprint row about 0.5 s; the rest is the build, which was 3.9s for T11
  on an idle machine. The fast Debug gate is `GREEN in 15.1s` (build 9.7s, tests 4.3s, guard scan 1.1s)
  against T11's `GREEN in 9.3s`, all of it build: the fast tests gained 21 cases of integer arithmetic and
  held at 4.3s.

**Assumptions recorded:** A24 - the small end answers zero and only the large end throws. A25 - `Exp` is
measured over a set drawn from its own range rather than over `Sqrt`'s narrowed down.

**Follow-ups noticed (not tasks)**

- `Pow` (T14) wants the mantissa and power of two from inside `Exp`, not its rounded result: an exponent
  multiplies up whatever the logarithm rounded, so composing the two public functions would lose far more
  than a unit of the last place. The seam is already there in `ReducedByLogarithmsOfTwo` and
  `StepsOfTheMantissa`; option (e)'s numbers above say what a 128-bit mantissa would cost if the eight-term
  series in 64 bits is not enough for it.
- The doc comment on `Exp` used to carry the count of results that are exactly the nearest value. Nothing
  asserts that count, so it would have gone stale silently if the generated set ever changed; it now says
  "most" and points here, where the number is measured. A count in a public doc comment wants an assertion
  behind it or no number at all.
- A span of constants wider than a byte allocates a fresh array on every call. Any later table in a
  per-tick path wants a `static readonly` field, as these two do, and an allocation test to prove it.
- Monotonicity is measured over the million arguments below the top of the range, not proved. A function
  within one unit of the last place may in principle step backwards somewhere; nothing in M1 depends on it,
  and a proof would need the error's sign, not only its size.

## 2026-12-08 - T13: `DMath.Log` for `Fixed64`, with its error bound measured and stated

`DMath.Log(Fixed64)` is in `src/Economicon.Core/DMath.Log.cs`: 64-bit integer arithmetic with one widening
product a step, two 64-entry tables and a ten-term series, **the nearest `Fixed64` on every one of the
1,100,000 inputs measured**, with a stated bound of **one unit of the last place (2⁻³²)** and **27.5 ns a
call** on the owner's PC. Three things shaped it:

- **Nothing here can overflow.** The logarithms a `Fixed64` can have run from -22.180709777918 (the smallest
  value, 2⁻³²) to 21.487562597358 (the largest), and both sit well inside the range, so `Log` is the one
  approximated function in this goal with no result to refuse. The only input it refuses is one with no real
  logarithm: zero and below, which throws an `ArgumentOutOfRangeException` naming the function, as `Sqrt`
  does (A22). That makes `Log` the first function here whose fingerprint row folds answers and refusals and
  no overflow at all.
- **The logarithm of the largest value *is* the largest argument `Exp` answers.** `Log(MaxValue)` comes out
  92,288,378,626, which is `Exp`'s `LargestExponent` to the step - it must be, since above that argument the
  exponential's result passes the value this is the logarithm of. The two functions were written from
  different series and neither reads the other's constant, so the test that asserts it
  (`Log_OfTheLargestValue_IsTheLargestArgumentExpAnswers`) holds both at once. `Log(2)` and `Log(a half)`
  land on ±2,977,044,472, the argument `Exp` takes back to exactly two, for the same reason.
- **The error that matters is absolute, not relative.** A logarithm is at most 22, so its last place is
  never the mantissa's last bit the way `Exp`'s is at the top of its range - which is why `Log` reaches the
  nearest value everywhere and `Exp` cannot. What `Log` has instead is cancellation: just either side of
  one, the whole logarithms of two taken out and added back cancel to nothing and the answer is a single
  step. `Log(one step above one)` is 1 and `Log(one step below one)` is -1, both exact, and the input set is
  spread over magnitudes so that 15,672 of its 100,000 inputs land in that region.

### Decision: how `DMath.Log` is computed, and the error it states (T13, 2026-12-08)
**Options:** Four, written out and measured against each other in `tmp/t13/spike/` (throwaway under A2). All
four share the same first step - the value split into a mantissa in [1, 2) and a power of two, so that
ln v = ln m + (e - 32)·ln 2 - and differ in how they turn the mantissa into a logarithm. Each was measured
against a `BigInteger` reference over 100,000 inputs spread over the whole domain, plus the 200,001 values
either side of one where the answer is smallest, and timed as the median of nine passes through a delegate;
the ordering was confirmed at a direct call site. **All four reach the nearest value on every input**, so
the choice is cost, and the second measurement below is what separates their bounds.

| method | worst error | worst near one | a call |
|---|---|---|---|
| (a) 64-entry tables of 1/a and ln a, ten-term series | 0 ulp | 0 ulp | **27.5 ns** |
| (a2) the same over 128-entry tables, nine-term series | 0 ulp | 0 ulp | 26.0 ns |
| (b) fdlibm's shape: reduce to [√2/2, √2), s = f/(2+f), thirteen-term series | 0 ulp | 0 ulp | 46.6 ns |
| (c) the binary logarithm by 62 squarings, times ln 2 | 0 ulp | 0 ulp | 186.4 ns |
| (d) shift-add: multiply up by (1 + 2⁻ⁱ) from a 63-entry table of their logarithms | 0 ulp | 0 ulp | 135.9 ns |

Because every method rounds to the nearest value, the number that decides between them is how far the value
each rounds sits from the true logarithm *before* that rounding - the internal error, which is what the
stated bound rests on and what T14's `Pow` will multiply by its exponent. Measured over the same 100,000
inputs, in steps of the reference's own 2⁻¹²⁸:

| variant | internal error |
|---|---|
| (a) with eight terms | 2⁻⁵⁷·² |
| (a) with nine terms | 2⁻⁶³·³ |
| **(a) with ten terms** | **2⁻⁶⁴·⁹** |
| (a) with twelve terms | 2⁻⁶⁴·⁹ - unchanged, so the table is the floor and not the series |
| (a2) 128 entries, nine terms | 2⁻⁶⁴·⁹ |
| (b) fdlibm's shape, thirteen terms | 2⁻⁶⁰·⁸ |

**Sources:** fdlibm's `__ieee754_log` (https://www.netlib.org/fdlibm/e_log.c, read this session) is (b). It
states the reduction as "find k and f such that x = 2^k * (1+f), where sqrt(2)/2 < 1+f < sqrt(2) ." and the
substitution as "Let s = f/(2+f) ; based on log(1+f) = log(1+s) - log(1-s)", with `s = f/(2.0+f);` in the
code - a division this implementation does not have to make, which is most of the 19 ns between (a) and (b).
It uses no table at all: "We use a special Reme algorithm on [0,0.1716] to generate a polynomial of degree 14
to approximate R", whose "maximum error of this polynomial approximation is bounded by 2**-58.45", and claims
overall that "according to an error analysis, the error is always less than 1 ulp (unit in the last place)".
As in T12, the Remez fit is the one thing not copied: 2⁻⁵⁸·⁴⁵ is short of what the table here reaches, and a
fit tight enough would have to be generated and then trusted, where a Taylor series' error is a term that can
be bounded by reading it. Its special cases are the two-sided shape this one has on one side only: "log(x) is
NaN with signal if x < 0 (including -INF) ;" and "log(+INF) is +INF; log(0) is -INF with signal;" - a
`Fixed64` has no infinity, so both become the one refusal. (a) is the shape glibc's double-precision
logarithm takes, read in its table file `e_log_data.c`
(https://raw.githubusercontent.com/bminor/glibc/master/sysdeps/ieee754/dbl-64/e_log_data.c, read this
session; `log.c` itself is behind bot protection on sourceware and absent from the mirror's tree, so the
algorithm comment quoted here is the one in the table file). It states the identity as "x = 2^k z",
"log(x) = k ln2 + log(c) + log(z/c)", "log(z/c) = poly(z/c - 1)", holds per entry "tab[i].invc = 1/c" and
"tab[i].logc = (double)log(c)" - the two tables here, a rounded reciprocal and a logarithm - and picks each
`c` "near the center of the subinterval", choosing among candidates so that, among other conditions,
"2) ensures that z/c - 1 can be computed as (z - chi - clo)*invc with close to" "a single rounding error when
there is no fast fma for z*invc - 1". Its table has 128 entries in the branch the build selects and its
polynomial is degree 6 with a stated "relative error: 0x1.926199e8p-56"; (a2) above is that size measured
here. MPFR's *The MPFR Library: Algorithms and Proofs* (https://www.mpfr.org/algorithms.pdf, fetched this
session; the fetch returns the PDF but its text is compressed, so sections 4.5 and 2.9 were read from a local
text extraction of that same file) gives a fifth family this implementation does not use: section 4.5 defines
`mpfr_log` by "log x ≈ π / (2 AG(1, 4/s)) - m log 2" from the arithmetic-geometric mean, "with s = x · 2^m >
2^(p/2)", and warns that "the subtraction may be a cancellation: a maximum of log(p log 2 / |x-1|) bits can
be lost" - the cancellation near one that the measurements above take 200,001 inputs to cover. Its section
2.9, the generic error of the logarithm, is the rule the bound below is argued by: "Assume x and u are
positive values, with |u - x| ≤ k_u ulp(u)... error(v) = |v - log x| ≤ |v - log u| + |log u - log x|", so an
error in the argument reaches the result divided by the argument, not multiplied by the result as it is for
the exponential.
**Chosen:** (a), with 64-entry tables and ten terms. It is within 1.5 ns of the fastest measured and its
tables are half the size; (b) costs 19 ns more for a worse internal error; (c) and (d) cost five to seven
times as much, which is the same answer T12 got for the same two families. Ten terms is where the series
stops being the largest term of the error: the eleventh term is under 2⁻⁶⁹·⁴ - an absolute error, not a
share of the answer - below the table's own rounding at 2⁻⁶⁵, and twelve terms were measured to move the
internal error not at all, while nine would put the series back on top of the table at 2⁻⁶³·³ (measured, not
only computed). The bound is not merely measured but adds up: the logarithm table's rounding is half a step
of 2⁻⁶⁴, the reciprocal's rounding and the leftover's truncation together are under 2⁻⁶⁸, the series' own
roundings are damped by the leftover's own size to under 2⁻⁶⁸·⁹, the series' truncation is 2⁻⁶⁹·⁴ and the
constant's share is 2⁻⁹² - 2⁻⁶⁴·⁷ in all, which the measurement puts at 2⁻⁶⁴·⁹. **So the answer is the nearest `Fixed64` unless the true logarithm lies within 2⁻⁶⁴ of exactly
midway between two of them, where it may be the other neighbour: one unit of the last place at worst.** No
input among the 1,100,000 measured is such a case, and the doc comment states both halves of that.

**Evidence.**

- **The nearest value over the whole range.** `DMathAccuracyTests`
  (`Log_OverTheWholeAcceptedRange_IsTheNearestValueToTheTrueLogarithm`), slow tier per A20: 100,000
  generated inputs with the 12 edges among them, each measured against T10's reference with
  `AccuracyReference.ErrorInUlps`. **All 100,000 are exactly the nearest value.** The test holds the function
  to that rather than to the stated one unit, which is strictly stronger and cannot flake: the input set is
  fixed, so an input that is a near-tie either is in the set or never will be. goal.md asks `Log` for a
  stated bound and the bound stays one unit, because the margin above cannot decide a logarithm nearer than
  2⁻⁶⁴ to a midway point and no proof says none of the 2⁶³ values in the domain is one.
- **The spread the inputs are drawn over.** `GeneratedLogarithms_AreTheSpreadLogIsMeasuredOver`. `Log`'s
  domain is the whole of `Fixed64` above zero, so `Sqrt`'s set is almost the right one - but it holds zero,
  which `Log` refuses, so the set would have measured the refusal and come in under the 100,000 inputs
  goal.md asks for. `Log` draws its own, shaped as `Exp`'s is (A25) from counter words past both existing
  streams, so neither of the other two sets moves a bit. Measured over it: every edge generated, no input
  at or below zero, 15,672 within 2⁻¹⁷ of one (where the answer is smallest and the reduction cancels),
  29,833 in the last steps above zero (where it is most negative), all 63 powers of two the domain reaches,
  50,084 answers negative, 48,903 positive and 1,013 exactly zero. The inputs are spread over magnitudes and
  not uniformly: drawn uniformly, every one would sit above 2²¹ of the range and the answer would never come
  out small at all, which is the half of the domain the whole logarithms of two have to cancel in.
- **The cases a reader can check by hand.** `DMathLogTests`, 21 cases in the fast tier: one, which is
  exactly zero; seven values whose logarithm was taken in Python over exact integers (two, three, ten, a
  hundred, a thousand, a half, 2³⁰); a step either side of one, where the answer is a single step either
  side of zero; both ends of the range and a step inside each; the two cross-checks against `Exp` above;
  four refusals, including zero and the lowest value; and the 64 arguments where the table is the whole
  answer, each held to the reference at no units off. That last one is what holds the table itself: an entry
  mistyped or generated at the wrong scale shows up nowhere else, which the probe below confirms twice over.
- **The fingerprint.** `Fixed64FingerprintTests` gains the `Log` row, `0xB456_E5F3_7105_A95F`, over the same
  million generated inputs as every other row, and the outcome-kinds test now asserts the row folds an
  answer and a refusal and only those two - no overflow, because nothing `Log` answers can leave the range.
  goal.md asks progress.md to show the fingerprint turning red on a one-step change: adding one step to
  every result turns exactly one of the 41 rows red, `Log`, folding to `0x1598D811BC1FEE0A`, and leaves the
  other 40 green.
- **Zero bytes.** `DMathAllocationTests.Log_AfterWarmUp_AllocatesNothing`: 1,000 warm-up and 100,000
  measured runs whose values walk the whole domain, each shifted down by a shift the run number picks, so
  all 63 leading-bit positions and all 64 table entries are reached - every shift the mantissa can take and
  every entry it can land on. 0 bytes. The three tables are private `static readonly` fields for the reason
  T12 found with an allocation test: the compiler lays a span of constants out in the assembly only for
  single-byte types and hands out a fresh array per call for anything wider.
- **Every test was watched failing.** Sixteen mutations of the function, one at a time, against T13's tests
  (`tmp/t13/probe.py`, `probe2.py`, A2; the count is of the 75 tests in the four fixtures the probe runs):

  | mutation | tests red |
  |---|---|
  | the mantissa is shifted one bit too far | 22 |
  | the whole number of logarithms of two is one too many | 20 |
  | every result is one step higher | 20 |
  | the last step floors instead of rounding | 14 |
  | the logarithm table is read one entry too low | 12 |
  | the leftover is taken at the wrong scale | 8 |
  | the table entry and the series are multiplied instead of added | 8 |
  | the series' terms stop alternating in sign | 7 |
  | the guard lets zero through | 3 |
  | the reciprocal table is read one entry too high | 2 |
  | the series drops its last term | 0 |
  | the series drops its last two terms | 0 |
  | the series' Horner step floors instead of rounding | 0 |
  | the leftover's own product floors instead of rounding | 0 |
  | a tie rounds up instead of to the even neighbour | 0 |
  | the logarithm of two is one step out | 0 |

  **The probe did not change the shipped code, and the six survivors are not one fact but three.** The
  reviewer's finding on this paragraph was taken: the first draft bundled them all as "the precision the
  bound is made of", and a measurement says that is true of only two of them.

  *The two series terms are the bound.* The function carries about 32 bits more precision than any *answer*
  needs, so the ninth and tenth terms cannot be observed in a result - but they are what T14's `Pow` will
  consume. `Pow(x, y)` is the exponential of y times the logarithm of x, so an error in the logarithm comes
  out multiplied by the exponent, and an exponent of 2³¹ is reachable whenever the logarithm is small, which
  is exactly where the inputs crowd. At 2⁻⁶⁴·⁹ that product is 2⁻³³·⁹ and `Pow` has room; at the 2⁻⁵⁷·² eight
  terms give, which no test here would notice, it would be 2⁻²⁶·², and `Pow` could not be built on it. The
  round trip measured below shows the same thing from the other side. Eight terms measured 24.2 ns a call
  against ten at 27.5, so those 7.7 bits cost 3.3 ns.

  *The two internal roundings are not.* Flooring both of them instead - the survivors the probe found at the
  Horner step and at the leftover's own product - leaves the internal error at **2⁻⁶⁴·⁹**, measured over the
  same 100,000 inputs: 9,835,255,225,669,706,330 steps of 2⁻¹²⁸ against the shipped code's
  9,885,683,720,637,362,732, which is no difference the bound can see. The budget above says why: each is
  worth at most half a step of its own scale, 2⁻⁶⁸·⁹ and 2⁻⁹⁷, against the table's 2⁻⁶⁵ floor. They stay
  because each is one add with no measurable cost and they leave the error unbiased, where flooring would
  lean it the same way on every call - not because they buy the bound.

  *The last two survivors are by design:*
  the logarithm of two is held 33 bits finer than a result can show, so its last step is not meant to be
  observable (T12's probe found the same, for the same constant); and a tie exactly midway between two
  values cannot be reached by any input tried - a true logarithm is irrational except at one, where the
  answer is exactly zero and no rounding happens - so the half-to-even branch the owner's rounding rule asks
  for (goal.md, *Decisions already made*) is there for the rule and not for an input. Unlike `Sqrt`, where
  the exact arithmetic forbids a tie outright, nothing here proves one impossible, which is why the branch
  stays.
- **What was looked at, beyond the tests.** A throwaway console printed `DMath.Log` beside the reference in
  decimal to 30 places over 13 values (`tmp/t13/look/`, A2). Read by eye: the logarithm of two comes out
  0.693147180601954460 against a true 0.693147180559945309, of ten 2.302585093071684241 against
  2.302585092994045684, of a millionth -13.815735799493268132 against -13.815735799479523563, and of the
  largest value 21.487562597263604402 against 21.487562597358304591 - each agreeing to about the 10th
  significant figure past the point, which is where 2⁻³² (2.3e-10) says they must part - while one is exactly
  zero and a step either side of one is a step either side of zero. The same run walked 3,000,000 values, a
  million around one and a million at each end of the range, and found **no value whose answer steps
  backwards** as the value steps forward. It also took the round trip a game would: the exponential of the
  logarithm is exactly the value again for one, two, a thousand and a half, three steps out for ten, and
  443,281,272 steps out for 2³⁰ - which is 2⁻³³ of it, and is not a fault in either function but the
  composition itself: half a step of the logarithm is e^x times that in the exponential, 5·10⁸ steps at a
  result of 4.6·10¹⁸. That is the measurement behind the `Pow` follow-up below. `econ info --json` still
  reports `Economicon.Core` at tier L, and the function compiles inside it, so the ban on `System.Math` and
  floating point holds by construction and not by review.
- **What the function itself costs.** The same console timed the shipped method over the accuracy fixture's
  own 100,000 values on the owner's PC under the agent job, Release, median of nine passes after a warm-up
  pass: **2.747 ms, 27.5 ns a call**; over 100,000 values drawn log-uniformly it is 2.740 ms, 27.4 ns a
  call, so the spread the inputs are drawn over does not move the cost. That is 0.69 ms of the `dmath`
  scenario's 6.9 ms budget for its 25,000 `Log` calls; with `Sqrt`'s 0.99 ms and `Exp`'s 0.51 ms, 4.7 ms is
  left for `Pow`'s 25,000 calls, about 188 ns each. T15 is where that is settled.
- **The gates.** `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 71.4s` (Release; build 3.7s, tests 66.5s, guard scan 1.2s), against T12's
  `GREEN in 71.2s` - the new 100,000-input measurement is about 1.2 s of that and the new `Log` fingerprint
  row about 0.5 s. The fast Debug gate is `GREEN in 15.5s` (build 9.9s, tests 4.4s, guard scan 1.1s) against T12's `GREEN in 15.1s`.

**Assumptions recorded:** A26 - the logarithm keeps about 32 bits more precision than its own answers need,
because powers will multiply it up.

**Follow-ups noticed (not tasks)**

- `Pow` (T14) must take the logarithm at its internal 2⁻⁹⁶ scale, not the rounded `Fixed64` the public
  function returns. The round trip above measures why: half a step of the logarithm becomes e^x times that
  in the exponential, which is 4·10⁸ steps at the top of the range, and `Pow` multiplies by the exponent
  before that. The seam is already there - the two table reads, `LogarithmOfOnePlus` and the power of two
  are the three terms of the 2⁻⁹⁶ sum, and T12 left the matching seam inside `Exp`.
- The three DMath tables now come to about 1.5 kB (`Exp` 424 bytes, `Log` 1,104). Nothing measured says that
  is a problem - both functions are at or under 28 ns a call with the tables cold in the timing loop's first
  pass and warm after - but if a later function wants its own table, the total is worth a look against the
  data cache rather than adding one more by habit.
- `Log` and `Exp` now share the logarithm of two, the mantissa's scale, the 64ths each divides by and the
  rounded product, which moved from `DMath.Exp.cs` into `DMath.cs` where the goal's other shared scales
  already live. `Exp`'s own fingerprint row and its 21 hand-checked cases are unchanged by the move, which
  is what says the move changed nothing.
- A tie exactly midway between two values is unreachable by any input tried but not proved impossible, so
  the half-to-even branch in `StepsOfTheLogarithm` is the one line of this function no test covers. If a
  later goal ever needs every branch covered, the way to cover it is a test on the private rounding rather
  than on `Log`, which is why it was not written here.

**Review.** The `reviewer` agent returned CHANGES REQUIRED on the first pass with three findings, all taken
in `a3d58eb`. The one that mattered: the record and A26 had bundled the two internal roundings with the two
series terms as "the precision the bound is made of", and a measurement says that is true only of the terms.
Flooring both roundings was measured here (the spike's `(aF)` variants) and independently by the reviewer,
and leaves the internal error at 2⁻⁶⁴·⁹ either way; the record now attributes each survivor to what its own
measurement shows, and A26's option (b) is the term count alone, at its measured 24.2 ns. The other two were
wording and naming: two bounds had been rounded the optimistic way (the eleventh term is under 2⁻⁶⁹·⁴, not
2⁻⁶⁹·⁵, and the budget sums to 2⁻⁶⁴·⁷, not 2⁻⁶⁴·⁸), and the signed rounded product is now
`SignedRoundedProduct` rather than a second overload of `RoundedProduct` - the two differed only in the
second argument's signedness, so which one ran was decided silently by a local's type, and reading a
negative term as unsigned would have been a vast error with no compiler word. The second pass returned PASS
with no new findings.

## 2026-12-08 - T14: `DMath.Pow` for `Fixed64`, what it accepts, and its error bound measured and stated

`DMath.Pow(Fixed64, Fixed64)` is in `src/Economicon.Core/DMath.Pow.cs`: e to the power of the exponent times
the logarithm, taken at the 2⁻⁹⁶ scale `Exp` and `Log` already work in so that nothing is rounded between
them, with a stated bound of **`Exp`'s own one unit of the last place (2⁻³²) plus the result's own size
times the exponent's over 2⁶⁴** - at most **2⁻³³ of the result** - and **58.6 ns a call** on the owner's PC.
Four things shaped it:

- **The error grows with the exponent, not only with the result.** The logarithm's own error is multiplied by
  the exponent before e is raised to it, and a `Fixed64` exponent reaches 2³¹, so the widest the bound ever
  gets is 2³¹ times the logarithm's 2⁻⁶⁴: 2⁻³³ of the result. That is why the bound is a formula in both
  sizes rather than a flat number of units, and why the accuracy test computes its allowance per pair. The
  worst the 100,000 pairs reach is **142,444,144 steps on a result of 5,664,270,449,055,626,566**, which is
  2⁻³⁵·² of it. The 2⁻⁶⁴ is T13's budget for the logarithm's internal error, under 2⁻⁶⁴·⁷, rounded up to a
  whole bit, and the first unit is the one `Exp` already states - **2⁻⁶⁵ was tried first and is too tight**,
  by two pairs in a million and a half, which is the one thing this task got wrong and had to measure its
  way out of.
- **Bases below one pay seven powers of ten more of it.** Above one the error is the logarithm's *relative*
  error multiplied by the exponent, so it only becomes a whole step once the exponent can push the result
  near the top of the range - and for a base within about 36 steps of one it cannot, because the exponent
  saturates at 2³¹ first and the result stays under 3% of the range. Measured over the bases either side of
  that, each at the largest exponent it answers, sampled at 1, 2, 4, 8, 16, 24, 32, 33, 36, 40, 41, 42, 43
  and then 48 to 1,000 (`tmp/t14/abovestairs.py`, A2): **exact at every step up to 36** (a result of
  2.8e17), and the reviewer's own contiguous run puts the first step of error at 38; then a few steps from
  40 (-3 at 2.08e18, -2 at 3.44e18, 0 at 5.66e18), and **8 steps** at the band edge the accuracy set's
  mirror pairs use (a result of 5.66e18, which is 2⁻⁵⁹·³ of it) or 12 to 14 pushed further, to 8.45e18. Below one the
  same base 64 steps out is off by
  **142,444,144**: there the value lands in the mantissa's top table entry with one whole logarithm of two
  taken out, and both of those carry *absolute* roundings that do not cancel. Two corrections the reviewer
  made to this bullet are worth keeping beside it: the first draft said the mirrors above one came out
  exact, where the measurement had always said 8, and the second blamed the table entry, which does not
  change at all until the base is more than a 64th above one - 67,108,864 steps, not 64. What ends the
  exactness is the size of the result, not the base's distance from one. The four worst pairs found this way
  are in the accuracy set by name, so the bound is measured where it is widest and not only where the
  generator happens to look.
- **Both ends of the exponential are now decided by the arithmetic, not by a constant.** The first version
  guarded `Pow` with two 128-bit constants found by walking the function - and the mutation probe showed that
  moving either by one step turned no test red, because the argument is a product and no test can be aimed at
  a particular 2⁻⁹⁶ step. A constant one step wrong would have let a result wrap, which is exactly what the
  goal forbids. So the decision moved into `StepsOfTheMantissa`, where it is exact: a shift of zero or less
  means the result is at least 2³¹, a shift of 65 or more means it is under half a step, and the rounded
  count is compared with `long.MaxValue`. `Exp`'s own two constants went with them - its ends now come from
  the same arithmetic - and six magic numbers left the engine.
- **The two sizes are looked at before the product is formed.** All 96 fraction bits of the logarithm times
  the exponent's 63 would be past what an `Int128` holds, so `Pow` adds the bit lengths of the logarithm's
  whole 2⁻⁶⁴ steps and the exponent first: past 70 between them the product is past both ends whatever its
  low bits hold, and the sign alone decides between a refusal and zero. Inside 70 the product is formed a
  word at a time and fits.

### Decision: how `DMath.Pow` is computed, what it accepts, and the error it states (T14, 2026-12-08)
**Options:** Four. All of them answer the same question - how to reach x^y without a floating-point
operation - and (a), (b) and (c) share the structure every library found uses, x^y = e^(y ln x), differing
only in how much precision the logarithm carries into the exponent's multiplication.

- **(a) the exponential of the exponent times the logarithm, on the seams `Exp` and `Log` already have.**
  The logarithm comes out of `LogarithmOf` at 2⁻⁹⁶ with an absolute error T13 measured at 2⁻⁶⁴·⁹; the
  exponent multiplies it, one rounding at 2⁻⁹⁶ puts it back on scale, and `ExponentialOf` takes it from
  there. Measured here: **58.6 ns a call**, worst error **142,444,144 steps** (2⁻³⁵·² of the result) over the
  100,000-pair set, and **no pair of the 1,600,256 measured past the bound**
  `1 + result·|exponent|/2⁶⁴`.
- **(b) the same, with the logarithm's table of 64ths carried as two words.** The absolute rounding that the
  exponent multiplies up is the table's, half a step of 2⁻⁶⁴; giving each of its 64 entries a second word at
  2⁻¹²⁸ removes that term and leaves the reciprocal's and the leftover's, which are 2⁻⁶⁸ or finer. Written
  out and measured in `tmp/t14/variants.py` (throwaway under A2): over the directed worst pairs the error
  falls from 142,444,144 steps to **7,709,206** - 2⁻³⁹·⁴ of the result instead of 2⁻³⁵·², about **3.5 bits**
  - for 512 bytes more table, one more 128-bit multiply, a shift and an add.
- **(c) a logarithm computed in 128-bit arithmetic throughout.** The only way past (b)'s remaining terms,
  since the leftover's own word is already full at 2⁻⁶⁹. T13 measured this family - its options (c) and (d) -
  at **five to seven times** the logarithm's cost, which would put `Pow` past 150 ns a call.
- **(d) binary exponentiation over the 2⁻⁶³ mantissa, for a whole number of powers only.** A second
  algorithm beside (a), chosen when the exponent's fraction bits are zero. Modelled and measured in
  `tmp/t14/variants.py`: over the 3,960 whole-exponent pairs of a 20,000-pair trial set its worst error is
  **1 step** against (a)'s **1 step** on the same pairs, with up to **31 multiplications** a call. The gain
  it promises is at the extremes (31 roundings of 2⁻⁶⁴ is 2⁻⁵⁸·⁹ relative, against (a)'s 2⁻³³ at an exponent
  of 2³¹), but only for whole exponents, and only there.

**Sources:**

- MPFR's *The MPFR Library: Algorithms and Proofs* (https://www.mpfr.org/algorithms.pdf; read this session
  from the local text extraction `tmp/t12/mpfr.txt` of that same file, as T12 and T13 read it, because the
  PDF's text is compressed) is the prior art for (a) and (d) both, and for the shape of the bound. Section
  4.21, *The power function*, is (a) exactly: "pow(x, y) = e^y log(x). The algorithm used for this
  calculation is as follows: u ← (log(x)) v ← (yu) w ← (e^v)", and its error analysis is the one this
  record's bound follows - "error(v) ... ≤ ulp(v) + y|u - log(x)|", so the logarithm's error reaches the
  result multiplied by y, and "the rounding error on the calculation of x^y can be bounded by 1 + 3 ·
  2^exp(v)+1 ulps on the result". Section 4.22, *The integer power*, is (d): "The integer power mpfr pow ui
  is computed as follows. We compute an approximation of x^n by binary exponentiation. The error analysis
  for binary exponentiation is the same as if we did naive exponentiation, computing x², x³, ..., x^n-1, x^n
  with n - 1 successive multiplications, and Lemma 1 gives the error bound" - and Lemma 1 is "If a value is
  computed by k successive multiplications or divisions, each with rounding away from zero, and precision p,
  then the final error is bounded by 2k ulps", which is where (d)'s 31 roundings come from.
- glibc's `__pow` (https://raw.githubusercontent.com/bminor/glibc/master/sysdeps/ieee754/dbl-64/e_pow.c,
  read this session) is (b) in a working library, and its header is the measurement that says why: "Worst-case
  error: 0.54 ULP (~= ulperr_exp + 1024*Ln2*relerr_log*2^53)" with "relerr_log: 1.3 * 2^-68 (Relative error
  of log, 1.5 * 2^-68 without fma)". The 1024 in that formula is the largest |y log2 x| a double reaches - the
  same amplification by the argument this function has - and the extra precision is what keeps the product
  small: its `log_inline` is commented "Compute y+TAIL = log(x) where the rounded result is y and TAIL has
  about additional 15 bits precision", and the multiplication by the exponent keeps both halves, "ehi = y *
  hi; elo = y * lo + __builtin_fma (y, hi, -ehi);" with "elo: |elo| < |ehi| * 2^-25". Its table is 128
  entries of four doubles each - `POW_LOG_TABLE_BITS 7` and `struct {double invc, pad, logc, logctail;}
  tab[1 << POW_LOG_TABLE_BITS]` in
  https://raw.githubusercontent.com/bminor/glibc/master/sysdeps/ieee754/dbl-64/math_config.h (read this
  session) - with `POW_LOG_POLY_ORDER 8`, so seven polynomial coefficients. It has no integer-exponent path:
  its only integer logic is `checkint`, "Returns 0 if not int, 1 if odd int, 2 if even int", used to decide
  the sign of a negative base.
- fdlibm's `__ieee754_pow` (https://www.netlib.org/fdlibm/e_pow.c, read this session) is the older form of
  the same idea, splitting the logarithm into two pieces by hand rather than by table: "1. Compute and return
  log2(x) in two pieces: log2(x) = w1 + w2, where w1 has 53-24 = 29 bit trailing zeros. 2. Perform
  y*log2(x) = n+y' by simulating muti-precision arithmetic, where |y'|<=0.5. 3. Return x**y = 2**n*exp(y'*log2)".
  It claims no ulp figure - "pow(x,y) returns x**y nearly rounded. In particular pow(integer,integer) always
  returns the correct integer provided it is representable" - and it is the source for what a power function
  conventionally accepts: its listed special cases include "18. (-anything) ** (integer) is
  (-1)**(integer)*(+anything**integer)" and "19. (-anything except 0 and inf) ** (non-integer) is NAN", with
  `yisint` deciding between them.
- musl's `pow` could not be read: `git.musl-libc.org` timed out over both IPv4 and IPv6, and the GitHub
  mirror path tried returned 404, so nothing is cited from it.

**Chosen:** (a), with the bound stated as a formula in the result and the exponent rather than a flat number
of units, and the domain taken as a base at or above zero.

(b) is the one that was close. It buys 3.5 bits for about 3 ns and 512 bytes, and nothing in this goal needs
them: 2⁻³³ of the result is one part in 8.6 billion, and it is only reached by an exponent of 2³¹ against a
base within a few steps of one - a question a game asks when it compounds a rate of 1.0000000002 over two
billion periods. At any exponent a game plausibly uses the bound is far tighter: at an exponent of 1,000 it
is 2⁻⁵⁵ of the result, and the measured error over the whole 100,000-pair set is 1 step or less on every pair
whose exponent is under 32. The second word would also have to be generated, checked and carried for a
precision no test here could see except through `Pow` itself, which is what the code-quality rule warns
against. It is written down as a follow-up with its numbers, so the owner can have it if a later goal wants a
tighter power.

(c) is out on cost alone: five to seven times the logarithm would not fit the `dmath` scenario's budget
alongside the other three functions.

(d) is out for three reasons the measurements give. Its accuracy gain is real only at the extremes, and at
the extremes it is unreachable: an exponent of 2³¹ would need 2³¹ as a *whole* number of powers, and a base
over one raised to that power overflows long before, while a base under one underflows - so the pairs where
(a) is worst are exactly the pairs (d) would refuse to answer anyway. Over the whole-exponent pairs that are
reachable, both are within 1 step, so there is nothing to choose between them where it matters. And it would
make the function's accuracy depend on whether the exponent's fraction bits happen to be zero, so x^2 would
be more accurate than x^2.0000000002 - a discontinuity a caller cannot see coming, for no measured gain.
fdlibm and glibc both reach the same answer: neither has an integer-exponent path, and glibc's only use of
integrality is the sign of a negative base.

**What it accepts.** A base at or above zero, any exponent, and any result the range holds. The three edges:

- **A negative base is refused**, with an `ArgumentOutOfRangeException` naming the function, as `Log` and
  `Sqrt` refuse theirs (A22). fdlibm's cases 18 and 19 are the alternative - a negative base with an integer
  exponent gives ±|x|^y and a non-integer one gives NaN - and it is out for the same reason (d) is, plus one
  more: a `Fixed64` exponent is a count of 2⁻³² steps, so "an integer exponent" is a property of the low 32
  bits of the argument, and a caller computing an exponent from anything but a literal would get a refusal or
  an answer depending on bits it is not thinking about. There is no NaN here to return, so the choice would
  be between refusing and a sign rule nobody asked for. Refusing the whole half-line is one rule a caller can
  hold in mind.
- **Zero to the zeroth is one**, which is the convention fdlibm's "y==zero: x**0 = 1" keeps and IEEE 754
  keeps; zero to a positive power is zero; zero to a negative power throws a `DivideByZeroException` naming
  the function, because it asks for one over zero and no value stands for it. Zero is the one base handled
  apart, because it is the one with no logarithm.
- **A base of one needs no case at all**: its logarithm is exactly zero and the exponential of zero is
  exactly one, so `Pow(one, anything)` comes out exactly one through the ordinary path. The same is true of
  an exponent of zero against any base above zero.

**Evidence.**

- **The bound over the whole range.** `DMathAccuracyTests`
  (`Pow_OverTheWholeAcceptedRange_IsWithinItsStatedBound`), slow tier per A20: 100,000 generated pairs with
  the 19 pairs of the edge table among them, each measured against T10's reference with
  `AccuracyReference.ErrorInUlps` and compared with an allowance computed from that pair's own result and
  exponent. **No pair is past the bound**, and the worst error over the set is **142,444,144 steps**, which
  the test asserts as well, because that number is the one the doc comment quotes. The allowance is tight
  rather than generous, and was measured to be so twice over.

  First, outside the fixture: 256 directed pairs - every base within 65,536 steps either side of one against
  the largest exponent it answers, at four argument sizes - and then 1,500,000 more from two independent
  streams, the fixture's shapes and a plain one with no edges and no clustering near one. Those run over the
  integer model of the function in `tmp/t14/powmodel.py` and `tmp/t14/tighten.py` (A2), not over the engine:
  the model reproduces the shipped bits exactly, which is how it was built and what 26 hand-checked pairs
  and both breaching pairs confirm, but the sweep's numbers are the model's and only the fixture's 100,000
  are the engine's. **That is where the bound was corrected.** The first
  version charged 2⁻⁶⁵ for the logarithm's error instead of 2⁻⁶⁴, and the fixture's 100,000 pairs passed it -
  but **two pairs in the 1,500,000 are past it**, both an ordinary base of 15.4 to the power of 7.573, where
  the amplified term rounds away to nothing and the whole error is the exponential's own last place: 2 units
  off where 1 was allowed. Both are now in the edge table by name, so the fixture holds the function to the
  bound it states and not to a tighter one: putting 2⁻⁶⁵ back turns the test red at exactly those two pairs.
  Over the corrected bound, **3,000,256 pairs, 0 past it** (the sweep was widened again after the review),
  the tightest using exactly all of its allowance of 1, and 0 where the function and the reference disagree
  about whether there is an answer at all.
- **The spread the pairs are drawn over.** `GeneratedPowers_AreTheSpreadPowIsMeasuredOver`. Every pair in the
  set is one `Pow` answers, which is what makes 100,000 of them a measurement of the function rather than of
  its refusal: the exponent of each is capped by an *upper* bound on the logarithm's own size, taken from the
  base's leading bit and its distance from one and needing no series, so the argument it allows is always at
  most 21 and always inside the 21.4875 the exponential takes. Measured over it: all 19 edge pairs
  generated, no base at or below zero, 16,635 bases within 2⁻¹⁷ of one and 9,079 within 64 steps of it
  (where the bound is widest), 28,027 in the last steps above zero, 13,833 just under the top of the range,
  all 63 powers of two on both the bases and the exponents, 37,220 negative exponents, 35,002 exponents that
  are a whole number of powers, and answers that span the range: 5,697 in its top quarter, 1,289 a single
  step, 657 zero, 34,370 below one and 39,320 above it.
- **The cases a reader can check by hand.** `DMathPowTests`, 66 cases in the fast tier: eleven pairs whose
  power was taken over exact decimals in Python (two squared, cubed and to the tenth, ten cubed, a half
  squared, the roots of two and ten, a quarter to the minus half, a third, and two compounding rates a game
  would use - 1.05 over 20 periods and 0.99 over 100); five bases to the zeroth power and five exponents
  against a base of one, all exactly one; nine bases to the first power, each exactly itself, which is the
  round trip through both halves a caller is most likely to notice; five perfect squares to the half power,
  each exactly what `DMath.Sqrt` gives, which is correctly rounded and shares no code with this; eight
  refusals, in both kinds; the top of the range reached a step of the exponent at a time, with two to the
  thirty-first past it; the small end, where two to the minus thirty-third is exactly half a step and ties to
  the even neighbour, zero; and the three bases a step from one against the largest power there is, where the
  amplification is hardest.
- **Where the three functions meet.** `Pow_OfTheLargestValueToTheFirstPower_IsTheTopOfTheRangeAndAStepMoreIsPastIt`
  asserts all three at once: the largest value to the first power is the top of the range, one step more of
  the exponent is past it, and `Log(MaxValue)` is 92,288,378,626 - which T13 showed is the largest argument
  `Exp` answers. None of the three reads another's constants, and after this task none of them holds a
  constant for the end of the range at all.
- **The fingerprint.** `Fixed64FingerprintTests` gains the `Pow` row, `0x2E0F_9525_CAE9_8449`, over the same
  million generated pairs as every other row, with the base from the left of each pair and the exponent from
  the right. It is the only row that folds all four outcomes - a result, an overflow, a divide by zero and a
  refusal - and the outcome-kinds test now asserts exactly that; no other row folds more than two. goal.md
  asks progress.md to show the fingerprint turning red on a one-step change: adding one step to every result
  turns exactly one of the 42 rows red, `Pow`, folding to `0x8852EE1FCB64E3EA`, and leaves the other 41
  green.
- **Zero bytes.** `DMathAllocationTests.Pow_AfterWarmUp_AllocatesNothing`: 1,000 warm-up and 100,000 measured
  runs. The even runs take a base over the whole of what `Pow` answers to the first power, which reproduces
  the base and so drives the exponential over the whole range as well, reaching every entry of all five
  tables; the odd ones take the branch that answers from the sizes of the logarithm and the exponent alone,
  without forming their product - a base of a half, whose logarithm needs 32 bits for its whole 2⁻⁶⁴ steps,
  against the largest exponent there is, which needs 63, past the 70 the branch allows. Both answers are
  kept and asserted, so a run shape that stopped reaching its branch would fail rather than quietly leave
  the branch unmeasured; the reviewer's first pass found exactly that, a base a step over one that never
  reached the branch its comment claimed. **0 bytes.** The 128-bit arithmetic the product reaches is
  `UInt128`, a struct, so it stays on the stack.
- **Every test was watched failing.** Twenty-three mutations of the function and the halves it shares, one
  at a time, against T14's tests (`tmp/t14/probe.py`, A2; the count is of the 88 tests in the six fixtures
  the probe runs). The twenty-third is not in the table because it is a mutation of the allocation test's
  coverage rather than of an answer: making the branch that decides from the two sizes alone allocate an
  array turns `Pow_AfterWarmUp_AllocatesNothing` red, which is what says its odd runs reach that branch.

  | mutation | tests red |
  |---|---|
  | every power is one step higher | 49 |
  | the two words of the product are added one bit apart | 36 |
  | the product drops the logarithm's low word | 32 |
  | the exponential's reduction drops the logarithm's low bits | 31 |
  | the logarithm comes rounded to a `Fixed64` rather than at its own scale | 27 |
  | the sign is taken from the exponent alone | 16 |
  | the sign is taken from the logarithm alone | 12 |
  | the two sizes are allowed one bit less | 12 |
  | the early answer takes the sign the other way | 9 |
  | the small end gives up one shift too early | 6 |
  | only the lowest base is refused, not every negative one | 5 |
  | the small end holds on one shift too long | 5 |
  | zero to a negative power answers zero instead of failing | 3 |
  | zero to the zeroth is zero | 2 |
  | the coarse guard is wide enough to overflow the power of two | 2 |
  | the coarse guard at the small end is wide enough to overflow it | 2 |
  | the coarse guard lets the reduction leave the shifts' range | 0 |
  | the coarse guard lets the small end leave the shifts' range | 0 |
  | the two sizes are allowed one bit more before the early answer | 0 |
  | a result at or past the top of the range is let through | 0 |
  | the product of the two floors instead of rounding | 0 |
  | the rounding is allowed to carry the count past the top | 0 |

  **The probe did not change the shipped code, and it is why the two 128-bit guard constants are gone.** In
  the first version two mutations that moved either constant by one step turned no test red, and so did
  moving the largest-logarithm end either way - because no test can aim a product at a particular 2⁻⁹⁶ step.
  That is a latent wrap, not a gap in the tests, and the fix was to move the decision into the arithmetic;
  the table above is the probe re-run against the version that does. **The six survivors are four facts:**

  *Two are deliberately loose.* The two coarse guards inside `ExponentialOf` only have to keep the
  reduction's whole number of logarithms of two inside an `int` and its product with the logarithm of two
  inside an `Int128`; the ends of the answer are decided after them, by the shifts. Moving either from 23 to
  33, or from -24 to -34, changes nothing, and the comment says so - but widening them to two billion, where
  an argument `Exp` accepts makes the power of two itself overflow, turns two tests red each, so they are
  not decoration. The same is true of the bit count before the early answer:
  71 is as safe as 70 and only does more work, while 69 turns 12 tests red by refusing pairs the function
  answers, which is what says 70 is the tightest value and not a loose one.

  *One is an equivalent mutant.* Letting a shift of exactly zero through instead of refusing it changes no
  answer: at that shift the rounding leaves the mantissa itself, which is at least 2⁶³, and the count check
  below catches it. The `<= 0` form stays because without it a reader has to work out that a shift count is
  read modulo 64 before they can see the function is still right.

  *One is reachable but cannot be aimed at.* The check that the rounding has not carried the count past the
  top fires only at a shift of one with a mantissa of exactly 2⁶⁴-1 - one of 2⁶³ mantissas, the reviewer
  having pointed out that 2⁶⁴-2 drops a zero bit and so stops one step short - and no input can be aimed at
  it through the public surface, because the mantissa comes out of a table, a series and a reduction. It is
  the one line of this function no test covers, and it stays because "never wraps" is a promise the goal
  makes about every result, not about the ones a test can construct. As with T13's
  half-to-even branch, the way to cover it would be a test on the private rounding rather than on `Pow`.

  *And one is below the answer.* Flooring the product of the exponent and the logarithm instead of rounding
  it leaves every answer the same: that rounding is at 2⁻⁹⁶, 33 bits below anything a result can show, which
  is the same thing T13 measured about its own two internal roundings. It stays because it is one add and it
  leaves the error unbiased.
- **What was looked at, beyond the tests.** A throwaway console printed `DMath.Pow` beside the reference in
  decimal to 26 places over 12 pairs (`tmp/t14/look/`, A2). Read by eye: two squared and two to the tenth
  come out exactly 4 and 1024; the root of two is 1.41421356238424777 against a true 1.41421356237309504 and
  the root of ten 3.16227766009978950 against 3.16227766016837933, each parting at about the tenth
  significant figure past the point, which is where 2⁻³² (2.3e-10) says they must; 1.05 over 20 periods is
  2.65329769579693675 against 2.65329769573079710; the largest value to the first power prints the same
  2147483647.99999999976716935 as the truth, digit for digit; and the widest case, a base 64 steps under one
  at its band edge, is 1318815734.45004933 against 1318815734.48321469 - 0.033 apart on 1.3 billion, which is
  the 142,444,144 steps the bound allows there. The same run walked **4,000,000 steps of the exponent** -
  a million from zero up, a million from the thirtieth power up, a million below the largest exponent there
  is, and a million around a negative exponent - and found **no answer that steps backwards** as the exponent
  steps forward. It also took the round trip a game would: a value squared and then raised to a half comes
  back **exactly itself** on all six values tried, from a rate of 1.05 to 46,340. `econ info --json` still
  reports `Economicon.Core` at tier L, so the ban on `System.Math` and floating point holds by construction
  and not by review, and `econ bench engine --json` still runs both scenarios at 0 bytes
  (`engine:fixed-math` median 1.357 ms), so nothing this task changed in `Exp` moved them.
- **What the function itself costs.** The same console timed the shipped method over 100,000 pairs on the
  owner's PC under the agent job, Release, median of nine passes after a warm-up pass: **5.86 ms, 58.6 ns a
  call**, repeated at 59.0 and 58.5 ns across three runs. On the same pairs `DMath.Log` alone is 24.2 ns and
  `DMath.Exp` alone 26.6 ns, so the product, the two bit lengths and the sign cost about **8 ns** between
  them. That is 1.47 ms of the `dmath` scenario's 6.9 ms budget for its 25,000 `Pow` calls; with `Sqrt`'s
  0.99 ms, `Exp`'s 0.51 ms and `Log`'s 0.69 ms from T11 to T13, the four come to about 3.7 ms of 6.9 ms.
  T15 is where that is settled.
- **The gates.** `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 84.1s` (Release; build 10.8s,
  tests 71.9s, guard scan 1.4s), against T13's `GREEN in 71.4s`. About 3 s of that is this task: the
  100,000-pair accuracy measurement is 2 s, because the reference runs two `BigInteger` series a pair, and
  the new million-pair fingerprint row is about 1 s; the rest is the run-to-run spread of a 70 s gate on a
  machine the owner also games on, which is why the two figures are quoted as a pair rather than as a
  difference. The fast Debug gate is `GREEN in 8.8s` warm (build 2.3s,
  tests 4.9s, guard scan 1.6s), against T13's `GREEN in 15.5s`, whose build was cold at 9.9s; the fast tests
  themselves went from 4.4s to 4.9s.

**Assumptions recorded:** A27 - powers are the exponential of the exponent times the logarithm, with the
error stated as a formula in the result and the exponent; A28 - a power is defined for a base at or above
zero, and zero to a negative power stops the run.

**Follow-ups noticed (not tasks)**

- **A two-word logarithm table would make `Pow` about 3.5 bits more accurate.** Option (b) above, measured:
  the worst error at the extremes falls from 142,444,144 steps to 7,709,206, for 512 bytes of table, one more
  128-bit multiply, a shift and an add. Nothing in this goal needs it and the numbers are in the record, so
  it is the owner's to want. It would not change `Log`'s own answers - the second word would be read only on
  the way into `Pow` - so it could be added without re-recording anything T13 measured.
- **The one line no test covers** is the count check in `StepsOfTheMantissa`, for the reason above. A test on
  the private rounding would cover it and three other branches of the same method at once, if a later goal
  ever wants every branch covered.
- **`Exp` no longer states its own ends as constants**, so the two literals `DMathExpTests` and
  `DMathAccuracyTests` restate (92,288,378,626 and -98,242,467,570) are now the only place in the repo those
  two numbers appear. That is what T12 asked for - the tests fix them, not the function - but it means a
  reader of `DMath.Exp.cs` now finds them only in the doc comment and the remark.
- **`Pow`'s exception message** says the range "runs to just under 2.147483648 billion" where `Exp`'s old
  message named the largest exponent it takes. The exponent is no longer the thing a `Pow` caller passes, so
  the message names the result's range instead; `Exp`'s callers lose that detail from the message and keep it
  in the doc comment.

**Review.** The `reviewer` agent took five passes, and four of them found something. The one that mattered
most it found by not believing the comment beside a test: the allocation test's odd runs were meant to
measure the branch that answers from the two sizes alone, and the pair they used never reached it - the
asserted answer proved it - so that branch had no zero-byte coverage and the record claimed a measurement
nobody had taken. It is now split in two, with both answers asserted, and mutating the branch to allocate
turns the test red. The second was the bound itself, which I found while waiting on the review and brought
back to it: `1 + result·|exponent|/2⁶⁵` passed the fixture's 100,000 pairs and is **breached by two pairs in
a million**, because the exponential's own unit is a full step at a large result and the formula charged the
logarithm less than T13 measured; the bound is now `1 + result·|exponent|/2⁶⁴`, both pairs are in the edge
table, and putting the old form back turns the test red at exactly them. The third and fourth were claims
in this record that the measurements did not support - that the mirror pairs above one came out exact when
the measurement had always said 8 steps, and then that the logarithm's table entry was what ended the
exactness when the entry does not move until a 64th above one - both now replaced by what was measured, with
no mechanism offered in place of the wrong one. The reviewer also caught a floor I had dropped from 500 to
250 when a count moved, which is the habit the tests rule warns against, and that the three-million-pair
sweep runs an integer model of the function rather than the engine, which the record now says. The fifth
pass returned PASS; its one nit, an error exponent written 2⁻⁵⁹·⁶ where the arithmetic gives 2⁻⁵⁹·³, is
fixed.

## 2026-12-08 - T15: `engine:dmath`, 100,000 `DMath` calls a tick, measured on the owner's PC

**What changed.** Two new files and three touched, all in `src/Economicon.Cli` and its test project; nothing
in `src/Economicon.Core` and no owner file.

- `src/Economicon.Cli/DMathLoad.cs` (82 lines): the scenario's tick. `CallsPerFunctionPerTick` is 25,000
  calls each of `Sqrt`, `Exp`, `Log` and `Pow`, 100,000 in all; `Accumulated` is the sum of the raw bits
  every result returned, read after a pass so no part of the loop can be dropped. It reaches `DMath` only
  through Economicon.Core's public API, as a mod does.
- `src/Economicon.Cli/LoadGenerator.cs` (17 lines): the linear congruential generator both engine loads draw
  arguments from, holding the two MMIX constants `FixedMathLoad` had privately and a `Next`. `FixedMathLoad`
  now names them from here and still steps the generator inline, because that loop's shape is the one T6
  measured.
- `src/Economicon.Cli/EngineSuite.cs`: declares `engine:dmath` beside `engine:fixed-math`, 5 warm-up and 101
  measured ticks for fixed-math's reasons, with the budget below, and exposes `DMathAccumulated`.
- `tests/Economicon.Cli.Tests/DMathLoadTests.cs` (72 lines, fast tier): the sum of the first tick and of the
  first two, each an exact constant; that the sum starts at zero; and that the tick allocates 0 bytes after
  warm-up.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`: a third row of scenario assertions (name, size, budget,
  and that a tick really is 25,000 calls of each) and a third slow test that runs a pass of this scenario
  alone through `econ bench engine` and checks its reported line, its 0 bytes and the exact sum of the 106
  ticks a pass runs. The whole-suite test gained the new scenario's name in the list it asserts and a
  baseline record for it, which the pass it runs now needs.

### Decision: how the scenario's arguments are generated, and that they cannot leave the four ranges (T15, 2026-12-08)

A tick that throws measures nothing, so every argument has to be inside its function's accepted range by
construction, not by luck. One generator step per argument, each argument taken from the step's **high**
bits: this generator's low bits have periods of 2, 4, 8 and so on, so an argument built from them would
cycle through a handful of values over a tick. Five steps a group of four calls, measured at 0.098 ms a tick
against the tick's 4.315 ms - 2% - so the generator is not what the scenario measures (T6's shape had to be
chosen far more carefully, its products costing a thousandth of these calls).

| function | argument | why it cannot leave the range | measured over one tick |
|---|---|---|---|
| `Sqrt` | the state shifted down one bit | the top bit is then clear, so it is never negative, which is the only thing `Sqrt` refuses | [0.000006, 2147289343.95], the whole positive range |
| `Log` | the same, with the low bit set | above zero always, which is all `Log` accepts, and no logarithm of a `Fixed64` can leave the range | [10927.9, 2147315340.15] |
| `Exp` | the state shifted down to 37 signed bits | ±16 against the 21.487562597 above which the result leaves the range | [-15.999117, 15.996705] |
| `Pow` | base one half plus 33 bits, exponent 34 bits | base in [0.5, 2.5) is above zero, so no logarithm is refused and nothing asks for one over zero; exponent in [0, 4) makes 2.5⁴, about 39, the largest result either end reaches | base [0.500064, 2.499980], exponent [0.000213, 3.999883], results [0.065849, 38.657818] |

The shapes are the ones an economy asks for: a ratio of prices raised to an elasticity, a root and a
logarithm of any value a price can hold.

**Options:** (a) the whole accepted range for every function, which `Exp` and `Pow` cannot have - above
21.49 `Exp` has no answer at all, and a base of 2 at an exponent of 100 has none either, so a tick would
throw rather than measure; (b) the shapes above (chosen); (c) log-uniform arguments, which T12 and T13
measured for `Exp` and `Log` and found 4% cheaper than uniform ones - a distribution that leans small and so
reports a kinder number.

**Sources:** the ranges each function states in its own doc comment (`DMath.Exp`, `DMath.Log`,
`DMath.Pow`, `DMath.Sqrt`); the measured ranges above, from a throwaway probe under git-ignored `tmp/t15/`
that walks a tick's arguments and reports the least and greatest of each, and `Pow`'s least and greatest
result; T12's and T13's own uniform-against-log-uniform numbers in this file.

**Chosen:** (b). Where a function accepts everything, it gets everything; where it does not, it gets the
widest shape its own callers will have, and the measurement is of uniform arguments, which is the dearer of
the two distributions measured. The probe also re-sums a tick the long way round and reaches
-3,658,404,585,180,065,870, the same number the tests record, and the four functions' own shares of that sum
add up to it exactly, so the constants the tests pin are not a reading of whatever the loop happened to do.

### Decision: the budget stays at the goal's provisional frame (T15, 2026-12-08)

goal.md *Performance* sets a provisional median of 6.9 ms - the whole frame at 144 fps, about 69 ns a call -
set under the owner's delegation without a measurement, and lets an agent tighten it from a measurement,
never loosen it. Eight Release runs of `econ bench engine` on the owner's PC measured medians of 4.252 to
4.435 ms, 99th percentiles to 5.034 ms and a slowest tick of 5.489 ms: **42.5 to 44.4 ns a call**, and the
median is **1.56x** under the provisional.

T6 could tighten `fixed-math` to 1.9x its slowest median because that scenario came in 5x under its budget.
1.9x here would be 8.3 ms, past the provisional, which is not a tightening. The room left is 56%, and the
same machine runs the owner's game beside an agent: T6's own loaded runs took its 99th percentile to 1.9x
its quiet one.

**Chosen:** median **6.9 ms**, where the owner set it; 99th percentile **6.9 ms**, the same frame, which the
measurement clears by 37%; slowest tick **13.8 ms**, two frames - the most any frame may cost during play
(docs/design, section 9) - which the loaded runs clear by 2.5x. Rejected: tightening the median to 5.5 ms
(1.24x the worst median measured, which a busier machine would cross), and leaving the slowest tick at 6.9 ms
(1.26x the worst measured, tight enough to fail on a scheduling spike for no regression).

**What each function costs**, so a later goal can budget them separately (the scenario's own arguments,
medians of 25 passes of 25,000 after 5 warm-up passes, Release, `TieredCompilation` false, owner's PC, the
same probe under `tmp/t15/`):

| function | 25,000 calls | a call | share of the tick |
|---|---|---|---|
| `Sqrt` | 1.437 ms | 57.5 ns | 34% |
| `Pow` | 1.426 ms | 57.0 ns | 34% |
| `Log` | 0.731 ms | 29.2 ns | 17% |
| `Exp` | 0.623 ms | 24.9 ns | 15% |
| the generator alone | 0.098 ms | 3.9 ns a group of four | 2% |
| all four, as the tick runs them | 4.315 ms | 43.2 ns a call | |

Each row above carries its own generator steps, and together they carry the five a group of four does, so
they sum to the tick: 4.217 ms against the tick's 4.315, 2.3% apart. `Sqrt` is the dearest of the four here
and T11 measured it at 39.7 ns: its loop is one iteration per pair of bits in the argument, and this
scenario hands it the whole positive range where T11's own arguments leaned small. `Pow` at 57.0 ns against
T14's 58.6 ns, `Log` at 29.2 against 27.5 and `Exp` at 24.9 against 20.6 are all within their own spread.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 82.7s` (Release; build 6.1s, tests 75.0s,
  guard scan 1.6s). T6's was `GREEN in 68.6s` with tests at 60.6s, so this task's two new Debug passes of
  106 ticks cost about 14 s of the full gate. The fast Debug gate is `GREEN in 14.6s` against T6's 6.0s on a
  quieter machine; the four new fast tests cost 0.29 s of it.
- **The measured numbers.** `dotnet run -c Release --project src/Economicon.Cli -- bench engine` on the
  owner's PC (AMD Ryzen 9 9950X3D, x64, windows, 16 logical processors inside the agent job):

  | run | median | 99th percentile | maximum | hitches | bytes |
  |---|---|---|---|---|---|
  | 1 | 4,336,500 ns | 4,614,200 ns | 5,256,500 ns | 0 | 0 |
  | 2 | 4,252,400 ns | 4,322,800 ns | 4,323,900 ns | 0 | 0 |
  | 3 | 4,268,700 ns | 4,367,200 ns | 4,544,800 ns | 0 | 0 |
  | 4 | 4,364,100 ns | 4,429,400 ns | 4,457,500 ns | 0 | 0 |
  | 5 to 8, four passes at once | 4,313,500 to 4,435,000 ns | to 5,034,200 ns | to 5,489,200 ns | 0 | 0 |

  Four at once is how the machine looks with other work on it: the median moved 2% and the slowest tick 24%.
  Every run exits 1 on the baseline this machine has none of, printing the numbers first, which is what A7
  says happens until T19 records them. The same through `--json`: `"medianNanoseconds": 4252200`,
  `"percentile99Nanoseconds": 4341200`, `"maximumNanoseconds": 4378900`, `"allocatedBytes": 0`, and
  `"failures"` naming the missing baseline and nothing about the budget.
- **Zero bytes.** `DMathLoadTests.RunTick_AfterWarmUp_AllocatesNothing`, and `engine:dmath ... bytes 0` in
  every run above.
- **The tests were watched failing.** Five mutations, one at a time: one call fewer of each function a tick
  (4 of 11 tests red); the slowest tick loosened from two frames to 20 ms (1 red); a string allocated once a
  group inside the measured loop (the allocation test red at 1,200,000 bytes against `Is.Zero`); `Exp`
  handed 40 signed bits instead of 37, so arguments reach ±128 (5 red, the pass reporting
  `Scenario 'engine:dmath' threw OverflowException: 'DMath Exp overflowed: ...'. Nothing was measured for
  it.` - the range table above is what that mutation breaks). Two mutations never reach a test because the
  build refuses them first: dropping one function's result from the accumulate (the analyzers find the
  result unused) and seeding the generator without the tick number (they find the parameter unused).

**What was looked at, beyond the tests.** `econ bench engine` and `econ bench engine --json` were both run
in Release on the owner's PC and their output read, which is the table above: `engine:dmath` is listed beside
the other two scenarios with its five numbers, its missing baseline named as the one failure, and 0 bytes.
The probe's own report of what a tick hands each function, and of its sum the long way round, is the range
table and the cross-check in the first decision above.

**Follow-ups noticed (not tasks)**
- The full gate grew 14 s on two Debug passes of 106 ticks each (the whole suite's test, and this
  scenario's own). If the slow tier grows uncomfortable, the measured tick counts are the dial, as T6 said;
  nothing about the ticks themselves would change.
- `Sqrt` costs 57.5 ns on arguments spread over the whole positive range and 39.7 ns on T11's smaller ones,
  a 45% spread on the distribution alone. A later goal budgeting the four separately wants to state the
  argument's size beside the number, not just the function.
- `diag-load` and `fixed-math` still report a missing baseline on this machine, as T6 noted; T19 records all
  three.

## 2026-12-08 - T16: `Fixed64.ToString()`, the display-only `double`, and the form `econ`'s JSON uses

**What changed.** `Fixed64` gained the two ways a value leaves for a person to read, in a file of its own
(`src/Economicon.Core/Fixed64.Display.cs`, as A9 splits the type by what each file does):

- `ToString()`: the value in decimal to ten places, culture-invariant, zero-padded, the places below the
  tenth rounded into it nearest and an exact half to the even place. `-267242409.5288888889`,
  `0.0000000000`, `-2147483648.0000000000`, `2147483647.9999999998`.
- `explicit operator double`: the one place floating point touches `Fixed64`, marked display-only in its doc
  comment. `(double)Fixed64.MaxValue` is 2,147,483,648 - the whole number above the largest value, which no
  `Fixed64` can hold - which is the conversion saying for itself why it is for labels and not for arithmetic.

`econ bench` gained a line any scenario may fill: `BenchmarkScenario.Produced`, a `Func<string>?` the verb
reads once after the pass, carried as `produced` in `--json` and printed under the scenario's line in the
text report. The `engine:fixed-math` scenario fills it with the sum of its million products a tick, as its
decimal text, so a `Fixed64` reaches the JSON in exactly the form `ToString` gives (A31).

**Decision: how many decimal places, and how the rest are folded in.** A30. Ten places, always: the step
between two values is 2⁻³² ≈ 2.33·10⁻¹⁰, so a ten-place grid (10⁻¹⁰) cannot print two values alike while a
nine-place one (10⁻⁹) does. The digits are reached over whole numbers alone: 10¹⁰/2³² is 5¹⁰/2²², so the ten
places of a fraction are `fraction · 9,765,625 >> 22`, which stays inside a `ulong` where `fraction · 10¹⁰`
would be four times past it. Rounding up can never carry into the whole number: the largest fraction is
1 - 2⁻³², whose ten places are 9,999,999,997.67.

**Decision: the carrier for a `Fixed64` in `econ`'s JSON.** A31. A line of its own that any scenario may
fill, rather than a field for this one scenario's sum: the verb stays ignorant of which suite it is running,
and a mod's scenario reports what its pass made through the same public API (`.claude/rules/moddability.md`).

**The command and the JSON it printed.** `dotnet run -c Release --project src/Economicon.Cli -- bench engine
--json` on the owner's PC (AMD Ryzen 9 9950X3D, x64, windows, 16 logical processors inside the agent job),
the `engine:fixed-math` object of the one object it prints:

```json
{"scenario":"engine:fixed-math","passes":false,"medianNanoseconds":1373800,"percentile99Nanoseconds":1387600,
"maximumNanoseconds":1424300,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:fixed-math:
the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet
machine."],"againstTheBaseline":[],"recorded":null,"produced":"192056.1716371523"}
```

`diag-load` and `dmath` carry `"produced":null` in the same run. The text report of the same suite
(`... -- bench engine`) prints the line under the scenario's own:

```
FAILED  engine:fixed-math: median 1377600 ns, 99th percentile 1423200 ns, maximum 1425000 ns, hitches 0, bytes 0
        engine:fixed-math: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine.
        produced 192056.1716371523
```

`192056.1716371523` is raw 824,874,976,176,532, the sum `EngineSuiteTests` has pinned for a 106-tick pass
since T6: the same number through the type's own text, which is the point of the field.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 89.0s` (Release; build 11.1s, tests 76.1s,
  guard scan 1.7s). T15's was `GREEN in 82.7s`; the two new fingerprint rows over a million inputs each are
  most of the difference. The fast gate is `GREEN in 13.4s`.
- **The tests.** `Fixed64DisplayTests` (24 fast tests): the eleven pinned texts and the four exact halves;
  the exact-value sweep, which checks every text against the value worked out as `|raw|·10¹⁰/2³²` over
  `BigInteger`, rounded the same way as one division rather than a whole part and a fraction; the ten-place
  width of every text; that no two neighbouring values print alike; the same text under a culture that
  writes a decimal comma, groups with a dot and marks a negative with `!`; and the five conversions to
  `double`. The sweeps run over the edge table every `Fixed64` test uses, the two exact halves, and 20,000
  counter values - 10,000 whole words and each shifted down a place, so every magnitude from the whole range
  to a single step is reached.
- `Fixed64FingerprintTests` gained two rows, `text` (0xC0182A7BF173EBC8) and `to double`
  (0x5C16553B4DE741D2), each over the same million generated inputs as every other row (A3). The text row
  folds each character of the text with the fingerprint's own step; the double row folds the bits of the
  converted value. CI's three machines check both.
- `EngineSuiteTests`: `Scenarios_FixedMathBeforeAPass_ProducesTheSumSoFarAsDecimalText`,
  `Scenarios_TheOtherTwo_ProduceNothing`, and the existing slow pass test now also asserts the report prints
  `produced 192056.1716371523`.
- `BenchJsonReportTests`: `BenchJson_AScenarioThatSaysWhatItsPassProduced_CarriesThatTextAndSoDoesTheTextReport`
  parses `produced` out of the verb's `--json` output and finds the same text in the text report;
  `BenchJson_AScenarioThatSaysNothingAboutItsPass_CarriesNoProducedValue` holds the empty case to a `null`
  field and no line, as a scenario with no baseline is held to a `null` baseline.
- **The tests were watched failing.** Six mutations, one at a time: the rounding inverted (18 of 24 display
  tests red); ties away from the even place instead of to it (6 red - the four exact halves and the two
  sweeps); nine places instead of ten (20 red, the neighbour test among them, reporting
  `raw -9223372036854775807 and -9223372036854775806 both printed -2147483647.1000000000`); the text
  formatted through the current culture (1 red, the culture test alone, `-267242409,5288888889`); the
  `double` conversion dropping the fraction (3 red); the verb no longer reading what a pass produced (the
  JSON test red at `null`); and the `fixed-math` scenario reporting `dmath`'s raw sum instead (2 red). Two
  mutations the build refuses before a test sees them: a rounding branch whose arms are the same, and a
  `ToString` that leaves the ten-place helper unused.
- **Where the fingerprint cannot see.** The ties-away mutation left both new rows exactly where they were:
  an exact half needs `fraction · 5¹⁰ ≡ 2²¹ (mod 2²²)`, which 1,024 of 2³² fractions satisfy, so 1,000,000
  inputs are expected to hold 0.24 of them and held none. The tie rule is proved by the four pinned halves
  instead, and the rows are live all the same - a one-place change to any text moved `text` to
  0x50038A9C81B2AE40 and turned it red on its own.

**What was looked at, beyond the tests.** `econ bench engine` and `econ bench engine --json` were both run
in Release on the owner's PC and their output read: the JSON object and the text lines above. The field is
the one carrier of a `Fixed64` in `econ`'s JSON today, and it reads as the type prints.

**Follow-ups noticed (not tasks)**
- `econ bench --against <commit>` reports through `ComparisonReport` and carries no `produced` field: that
  mode compares two builds' times and nothing a pass made. A goal that wants what each build produced - to
  prove both ran the same work - would add it there too.
- Nothing in the engine parses text back into a `Fixed64`; goal.md leaves parsing to M3's content work. The
  ten-place text is exactly as precise as a value, so a parser can be exact, which is worth knowing when M3
  writes one.

## 2026-12-08 - T17: a test that keeps floating point out of `Fixed64`, `DMath` and the money helpers

`pwsh scripts/check.ps1 -Full`: `build 10.0s`, `tests (all) 67.3s`, `guard scan 1.5s`, `GREEN in 78.9s`.
The seven new tests are fast-tier: 33 ms for the five over made-up sources, 39 ms for the two over the real
ones.

**What the rule is.** goal.md, *Done when*, "No floating point inside": no `float`, `double`, `decimal` or
`System.Math` call in `Fixed64`, `DMath` or the money helpers, with one exception, the explicit conversion
to `double` for display. Until `m1-determinism-analyzers` lands, nothing in the build enforces it: the tier
L ban in `quality/BannedSymbols.Sim.txt` covers `System.Math` but not the three types.

### Decision: how is floating point kept out of those sources until the analyzers exist? (T17, 2026-12-08)
**Options:** (a) Add `T:System.Double`, `T:System.Single` and `T:System.Decimal` to
`quality/BannedSymbols.Sim.txt` and let `Microsoft.CodeAnalysis.BannedApiAnalyzers` fail the build, as
`SimBannedCallTests` shows it already does for `DateTime.Now` (RS0030, naming the symbol). The cleanest
enforcement by far - it is the compiler, and it covers every tier L assembly, not only these files. But the
ban would also have to carry the one allowed hit as an exception, and both files sit under `quality/`:
`quality/protected-paths.txt` marks that path *grantable*, and goal.md's *Owner files this goal may change*
grants only `src/**/PublicAPI.*.txt`. `quality/approved-exceptions.txt` can never be granted at all. So this
option is the owner's to take, not this goal's, and T17's own notes say so. (b) Parse the sources with
Roslyn in the test and look for `PredefinedTypeSyntax` of the three types: exact, no hand-written reader.
`quality/Packages.props` has no `Microsoft.CodeAnalysis.CSharp`, only the two analyzer packages, and adding
a package is an owner decision (goal.md, *Owner decides*). Also the owner's to take. (c) A test that reads
the files as text, blanks what is prose, and compares every remaining hit with the one that is allowed. No
package, no owner-controlled file, and it reads the sources that are actually committed rather than a
fixture.
**Sources:** `tests/Economicon.Quality.Tests/SimBannedCallTests.cs` (how a tier L ban fails a build today);
`quality/BannedSymbols.Sim.txt` and `quality/protected-paths.txt` (the ban's file and its grantability);
`quality/Packages.props` (the approved package list, no Roslyn); `work/m1-fixed-math/goal.md`, *Owner files
this goal may change* and *Owner decides*; T17's notes in `plan.json`.
**Chosen:** (c), with (a) left as the follow-up below. It is the only one of the three this goal may build.
It is also the one that reads the committed sources, so it cannot pass on a fixture while the real files
drift; against that, it is a word search rather than a compiler, so its boundary is written down in A32.

**How it reads a source.** `CSharpCode.WithoutCommentsOrLiteralText` walks the file and blanks every comment
and the text of every literal, a space for a character and newlines left alone, so the result's lines still
line up with the source's. What is left is code. Two details earn their place:
- These files talk about floating point constantly in prose - `Fixed64.Display.cs` alone explains why a
  `double` carries 53 significant bits where a `Fixed64` carries 64 - so a scan that did not blank comments
  would report 4 of 4 comment lines in the made-up fixture and dozens in the real sources.
- An interpolated string's *holes* are code and are kept; only its text is blanked. That is not theoretical:
  the mutation below hid a `(double)` cast inside the hole of a `$"..."` message, which is exactly where a
  value would be turned into a `double` for a person to read, and the scan found it.
Verbatim (`@"`) and raw (`"""`) string literals are the boundary: no scanned source holds one, and rather
than read one wrongly the reader throws naming the file and the line (A32).

**What is scanned.** `FixedMathSources` finds every `.cs` under `src/Economicon.Core` that declares
`partial struct Fixed64` or `partial class DMath` - 13 files today, the six of `Fixed64`, the seven of
`DMath`, the money helpers among them in `DMath.Money.cs`. Found by its declaration rather than listed, so a
new part of either type is scanned the day it is written, and `obj/`'s generated sources are left out
because they declare neither.

**The tests.**
- `FloatingPointUseTests` (5 fast tests) holds the reader to made-up sources: a `double` declared on line 5
  is reported as `Rate.cs:5: public static double Share => 1;`; four lines of comments about `Math`,
  `double`, `float` and `decimal` (line, doc and block) report nothing; four lines of literal text saying
  the same, including `'"'`, `"a \" double \""` and `{{Math}}`, report nothing; `Math.Abs` inside an
  interpolated hole whose own argument is a nested string reports its line; and `@"C:\economicon"` throws
  `Folder.cs:1 holds a verbatim or raw string literal, which this scan does not read.`
- `NoFloatingPointInFixedMathTests` (2 fast tests) holds the real sources: every hit in the 13 files is
  exactly the one allowed, and the found set holds `Fixed64.cs`, `DMath.cs` and `DMath.Money.cs` so a
  discovery that found nothing cannot pass quietly.

**The tests were watched failing.** Each of the seven was seen red before the code that makes it green:
- The `double` on line 5: against a reader that searched for `float` only, `Missing: < "Rate.cs:5: public
  static double Share => 1;", ... >`.
- Comments: against a reader that blanked nothing, 4 of 4 fixture lines reported, the block comment among
  them.
- Literal text: against a reader that blanked comments only, 3 lines reported, `"a double, a float, a
  decimal and Math"`, `"a \" double \" between quotes"` and `$"a double of {steps} {{Math}}"`.
- The interpolated hole: against a reader that blanked the hole along with the text, the `Math.Abs` line
  went unreported.
- The verbatim literal: against a reader with no boundary, it threw nothing and the scan read on.
- The real sources: `$"rounded product {(double)scaled} of the amount and the rate"` was put in place of the
  plain message `DMath.Scale` throws, one line of `DMath.Money.cs`, nowhere near the display conversion. The
  test went red naming the file and the line, and left the allowed hit alone:

  ```
  Floating point in Fixed64, DMath or the money helpers:
  src/Economicon.Core/DMath.Money.cs:99: ThrowMoneyOverflowed("Scale", $"rounded product {(double)scaled} of the amount and the rate");
  src/Economicon.Core/Fixed64.Display.cs:44: public static explicit operator double(Fixed64 value) => value.Raw / (double)RawOne;
  ```

  `git checkout -- src/Economicon.Core/DMath.Money.cs` put it back and the test went green; `git diff` over
  `src/` is empty.
- The found set: with the discovery pointed at `src/Economicon.Cli` instead, which declares neither type,
  `Expected: superset of < "Fixed64.cs", "DMath.cs", "DMath.Money.cs" > But was: <empty>`. That is the red
  a discovery which quietly found nothing would show.

**The `git grep` the goal's summary will show.** The pattern is the test's own word list, with the lines that
are comments taken out, over the 13 files:

```
$ git grep -n -E "\b(float|double|decimal|Single|Double|Decimal|Math|MathF)\b" -- src/Economicon.Core/Fixed64*.cs src/Economicon.Core/DMath*.cs
src/Economicon.Core/Fixed64.Display.cs:44:    public static explicit operator double(Fixed64 value) => value.Raw / (double)RawOne;
```

**What was looked at, beyond the tests.** The `git grep` above, run by hand over the committed sources, and
the red run's own message, which is what an agent or the owner would read when the rule is broken: it names
the file, the line and the code, and it lists the allowed hit beside the breach rather than hiding it. No
file under `quality/` was touched: `git status` over the task shows two new files under
`tests/Economicon.Quality.Tests/` and nothing else.

**Follow-ups noticed (not tasks)**
- **The real ban is the owner's to turn on.** Adding `T:System.Double`, `T:System.Single` and
  `T:System.Decimal` to `quality/BannedSymbols.Sim.txt`, with the display conversion listed in
  `quality/approved-exceptions.txt`, would make the compiler enforce this in every tier L assembly instead
  of one test over 13 files. `m1-determinism-analyzers` is the goal that owns that decision; this test is
  what holds the line until then, and should be deleted when the analyzer lands rather than left beside it.
- The reader is a word search, not a compiler: `Convert.ToDouble` and a `var` would slip past it, and
  `Single` would be reported if a sim source ever called LINQ's `Single()`. Both are listed in A32; neither
  is reachable from anything in the repo today.

## 2026-12-08, T18: a mod uses `Fixed64`, `DMath` and a money helper, and brings its own scenario

**What changed.** `testmods/TestMod` now does arithmetic with the engine's exact numbers, through
`Economicon.Core`'s public API alone and with no `InternalsVisibleTo` (`TestModTests` already held that line
and still does).

- `WidgetPricing` (new) is what the mod does with the numbers: `PriceOf(widgets)` is
  `UnitPrice * DMath.Sqrt((Fixed64)widgets)` - a `Fixed64` multiply and a `DMath` function - and
  `Sell(widgets)` turns that into money with `DMath.Scale(widgets, PriceOf(widgets))` and
  `DMath.Add(Earned, money)`, two of the money helpers. `UnitPrice` is `(Fixed64)25 / 2`: a mod builds an
  exact 12.50 out of whole numbers and the exact operations, because `Fixed64` takes no fraction from text or
  from a `double`. `RunTick` prices 10,000 batches, their sizes running up a ring of 1,024 from the one the
  tick starts at.
- `Workshop.RunTick` sells the batch it built: `_earnings.Add(_pricing.Sell(widgets))`, so the money goes
  through the same metric path the widget count already used and shows up in a run's `metrics.json`.
- `PricingBenchmark` (new) declares `testmod:pricing`, the mod's second scenario, with its own size
  (5 + 101 ticks, as the engine's two have) and its own budget, and reports what a pass earned through
  `Produced` (A31).

**Evidence.** `pwsh scripts/check.ps1 -Full`: `GREEN in 80.0s` (build 2.1s, tests (all) 75.7s, guard scan
2.1s). The fast gate is `GREEN in 14.1s`.

- Criterion 1, the public API alone: `TestModTests.TestMod_ReferencesEconomiconCoreAndNoOtherEngineAssembly`,
  `TestMod_DeclaresAReferenceToEconomiconCoreAlone` and `EconomiconCore_ShowsTestModNoInternals`, all
  unchanged and still green over the new code. TestMod is `<EconomiconSimTier>L</EconomiconSimTier>`, so the
  determinism bans applied to the pricing as it was written - which is itself part of the proof, since
  `System.Math` is banned there and `DMath.Sqrt` is what a mod has instead.
- Criterion 2, one result of each of the three: `WidgetPricingTests`, nine tests.
  `PriceOf_ABatchOfFour_IsTheUnitPriceTimesTheWholeRootOfItsSize` pins the `Fixed64` multiply
  (`25.0000000000`, exact); `PriceOf_ABatchWhoseRootIsNotWhole_TakesTheNearestRootTheTypeHolds` pins
  `DMath.Sqrt` (`17.6776695298`, where any other root differs in the last places printed);
  `Sell_ABatchWhoseMoneyFallsExactlyHalfway_RoundsItToTheEvenMinorUnit` pins the money helpers at both ties
  (12.5 down to 12, 337.5 up to 338) and `Sell_ASecondBatch_AddsWhatItEarnedToTheTotal` the sum.
- Criterion 3, the scenario: `TestModBenchTests.Scenario_TheModsPricing_IsTestmodPricingAtItsOwnSizeWithItsOwnBudget`,
  `Scenario_AfterTwoOfItsTicksRan_SaysWhatTheyEarned`, `Scenario_StartedASecondTime_EarnsThatPassesMoneyAlone`,
  and `Bench_TheModsSuite_ReportsBothItsScenariosWithTheirOwnNumbers_AndExitsZero` (`[Category("Slow")]`, A34),
  which hands both of the mod's scenarios to `econ bench` in-process with a baseline file of its own and
  checks the report lists each with its own numbers, its own baseline and the pricing's `produced` line.
  Zero bytes: `WidgetPricingTests.RunTick_AfterWarmUp_AllocatesNothing`, and
  `WorkshopTests.RunTick_AfterWarmUp_AllocatesNothing` still reads zero over the tick that now sells too.
- **Every constant in these tests was computed outside the engine first.** A Python mirror of Q32.32 -
  `isqrt` for the correctly rounded root, half-to-even for the multiply, the scale and the ten printed places -
  produced `25.0000000000`, `17.6776695298`, the two ties, each tick's earnings, the 1,100-tick total
  (200,883,876), the first ten ticks of a diag run and the 106-tick pass (171,001,579,522) before any of it
  ran here. All of them matched first time, so the numbers are not a recording of whatever the code happened
  to do.

**The mod's scenario on the owner's PC, in Release.** There is no `econ bench` verb a mod's scenario reaches
yet - the verb runs the engine's suite, and a mod's is handed in in-process until the mod loader exists (M6) -
so it was run through the real verb from a throwaway referencing only the built `econ.dll`, `TestMod.dll` and
`Economicon.Core.dll`, with no project reference (`tmp/t18/bench/`, A2). It passes
`BenchmarkHost.UnoptimisedAmong(typeof(BenchmarkHost), typeof(EngineInfo), typeof(PricingBenchmark))` so the
mod's own assembly is in the optimizer check too, and that reported `none`. The run was inside the agent job
(cores 16-31, mask 0xFFFF0000); nothing else of mine was running, and the owner's game was not.

```
econ bench testmod on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors
FAILED  testmod:pricing: median 551900 ns, 99th percentile 558100 ns, maximum 591800 ns, hitches 0, bytes 0
        testmod:pricing: the baseline for this machine is missing, so nothing says whether it got slower.
        produced 171001579522
FAILED  testmod:workshop: median 200 ns, 99th percentile 300 ns, maximum 4000 ns, hitches 0, bytes 0
```

Eight runs in all, four of them four at a time: medians 551,900 / 552,600 / 553,100 / 554,100 ns quiet and
561,600 / 569,400 / 570,000 / 575,000 ns loaded; 99th percentiles to 701,700 ns; slowest tick 811,400 ns;
hitches 0 and **bytes 0** in every one. `produced 171001579522` every time, which is the constant the Python
mirror gives for 1,060,000 priced batches. The one failure in each run is the missing baseline, which is A7's
state until T19 - that task records it.

### Decision: whether the mod's use of these numbers is timed in the scenario it has or in one of its own (T18, 2026-12-08)
**Options:** *Inside `testmod:workshop`.* Nothing new to declare. Measured against it, though: that tick's
zone, counter and log line come to a median of 200 ns on this PC, against 553,300 ns for ten thousand priced
batches, so a scenario holding both would report a number the arithmetic is 99.96 % of and the logging 0.04 %
of - which sounds fine until the other direction is read: the workshop's own cost would vanish into it, and
its 100 µs budget, which exists to catch the logging path getting slow, would never fire again.
*A second scenario.* `testmod:pricing` beside it, with its own budget and its own baseline, and each of the
two numbers says one thing. It also exercises a mod with two scenarios for real, where `TestModBenchTests`
had been standing the second one in with `testmod:other` on a fake clock.
**Sources:** the eight Release runs above, through the real `econ bench`, which are both numbers side by side
in one report; `src/Economicon.Cli/EngineSuite.cs`, where the engine itself declares three scenarios of
different sizes rather than one that does everything; `work/m1-fixed-math/progress.md`, T9, which named T18's
mod scenario as where a real number for the money helpers' cost comes from.
**Chosen:** A second scenario (A33). A number for the money helpers was the point of asking for the mod's
scenario at all, and a median that is under four parts in ten thousand logging is that number; a median that
is mostly a log line is not.

### Decision: the batch sizes a pricing tick runs over (T18, 2026-12-08)
**Options:** *One size, repeated.* The cheapest loop, and the wrong measurement: `DMath.Sqrt` walks the bits
of its radicand, so one size means one path through it, taken ten thousand times, with every branch perfectly
predicted. *An array of generated sizes*, as the engine's fingerprint test draws its inputs. A million longs
is 8 MB the tick would stream past the arithmetic, which is the mistake T1 recorded for `fixed-math`'s pairs.
*A ring of sizes stepped inline.* A counter that wraps, 1..1,024: no memory beyond a register, 1,024
different radicands and so 1,024 different root paths, and the sizes stay small enough that nothing overflows
across a pass.
**Sources:** `src/Economicon.Core/DMath.Sqrt.cs`, whose loop runs `(bits of the radicand) / 2 + 16` times, so
the work really does depend on the size; `work/m1-fixed-math/progress.md`, T1, on why the inputs are stepped
inline rather than read from an array; the measured runs above, whose 99th percentile is within 27 % of the
median, i.e. a tick that costs the same every time.
**Chosen:** The ring of 1,024, stepped inline with a mask, starting at the size the tick's own number gives.
Starting from the tick means no two ticks of a pass price the same batches in the same order and a tick that
was skipped shows in the money, which is what `RunTick_ASecondTick_PricesThatTicksBatchesAndNotTheFirstsAgain`
checks.

**What was looked at, beyond the tests.** Both of the mod's surfaces, in Release, from outside the engine:

- `econ bench`, above: the two scenarios in one report, each with its own numbers and its own missing-baseline
  line, and the pricing's `produced 171001579522`.
- `econ diag --json`, with the workshop handed in as a mod's workload the way `Program.Run` takes one
  (`tmp/t18/diag/`): exit 0, and the run's `metrics.json` holds `testmod:earnings`
  `[12, 35, 65, 100, 140, 184, 232, 283, 338, 395]` beside `testmod:widgets` `[1 .. 10]`, among 102 series.
  Those ten numbers are the Python mirror's, so what the mod earned with `Fixed64`, `DMath.Sqrt` and the money
  helpers is readable from a run's own files without a window (.claude/rules/visibility.md).

**Follow-ups noticed (not tasks).**

- `BenchmarkHost.OfThisProcess` reads `econ` and the engine for the optimizer mark and not the assembly the
  measured scenario lives in, so a mod or a game running its own scenario through the verb gets no optimizer
  check on its own code unless it builds the host itself with `UnoptimisedAmong`, as the throwaway above had
  to. The doc comment says so; nothing in the engine makes it the default. Worth a small change when the mod
  loader lands and the verb starts taking a mod's scenarios for real.
- A17's open question - whether `DMath`'s ten basic functions want an inlining attribute - still has no
  number. `testmod:pricing` does not answer it either: it calls `Sqrt`, `Scale` and `Add`, none of the ten.

## 2026-12-08, T19: the scenarios' first baselines on the owner's PC, and the numbers for the owner to read

**What changed.** `benchmarks/baselines.jsonl` gains five entries, every one of them a first record where no
baseline existed: `engine:fixed-math`, `engine:dmath` and `testmod:pricing` - the three this goal added - and
`engine:diag-load` and `testmod:workshop`, the two earlier scenarios, which had no baseline for the machine
identity an agent run reads (see the decision record below). No source file changed; the engine's own
`engine:diag-load` entry for `..., 32 logical processors` is untouched, byte for byte.

```
{"scenario":"engine:diag-load","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16,"medianNanoseconds":59400,"percentile99Nanoseconds":66500,"maximumNanoseconds":186000}
{"scenario":"engine:dmath","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16,"medianNanoseconds":4235800,"percentile99Nanoseconds":4347100,"maximumNanoseconds":4366800}
{"scenario":"engine:fixed-math","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16,"medianNanoseconds":1355100,"percentile99Nanoseconds":1382100,"maximumNanoseconds":1403800}
{"scenario":"testmod:pricing","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16,"medianNanoseconds":553500,"percentile99Nanoseconds":584100,"maximumNanoseconds":664400}
{"scenario":"testmod:workshop","cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":4900}
```

Each is the median of five runs, each run its own process, which is what `--record` takes and what the store
was built for (`src/Economicon.Cli/BaselineRecording.cs`; work/m1-measurement/progress.md, T1).

**The machine, and what else was running.** AMD Ryzen 9 9950X3D, x64, windows, inside the agent job: cores
16-31, mask `0xFFFF0000`, BelowNormal (`pwsh scripts/agent-job.ps1 -Show`, and every report line below says
the same). Nothing else of mine ran during the recording runs - no build, no test host - and the owner's game
was not running. Every run below was taken one at a time, in its own process, nothing else measuring beside
it; the few wider 99th percentiles and maxima in the tables are the machine's own background, not a second
pass of mine.

### The engine suite

Built with `dotnet build -c Release Economicon.slnx`, then, from the repository root, five times:

```
src\Economicon.Cli\bin\Release\net10.0\econ.exe bench engine --record --json
```

| run | `diag-load` median / 99th / max | `fixed-math` median / 99th / max | `dmath` median / 99th / max | bytes | hitches |
|---|---|---|---|---|---|
| 1 | 59,400 / 66,500 / 186,000 | 1,355,100 / 1,382,100 / 1,393,300 | 4,234,800 / 4,347,100 / 4,364,200 | 0 | 0 |
| 2 | 59,300 / 62,500 / 116,100 | 1,354,800 / 1,377,800 / 1,403,800 | 4,236,200 / 4,457,400 / 4,646,900 | 0 | 0 |
| 3 | 59,400 / 64,000 / 109,600 | 1,354,200 / 1,373,600 / 1,373,800 | 4,233,000 / 4,278,800 / 4,279,200 | 0 | 0 |
| 4 | 59,400 / 115,500 / 445,700 | 1,356,100 / 1,412,700 / 1,441,000 | 4,235,800 / 4,334,700 / 4,501,300 | 0 | 0 |
| 5 | 59,500 / 67,600 / 305,500 | 1,364,200 / 1,457,600 / 1,514,900 | 4,257,000 / 4,363,200 / 4,366,800 | 0 | 0 |

All times in nanoseconds. Every run of every scenario is inside its budget (`diag-load` 200 / 400 / 2,000 µs;
`fixed-math` 2.5 / 3.5 / 6.9 ms; `dmath` 6.9 / 6.9 / 13.8 ms) and allocated **exactly 0 bytes**, which is what
`--record` requires before it will store a run at all (`BenchCommand.MeasureSuite`: only a run whose sole
complaint is the missing baseline becomes one). Each of the five exits 1 on that missing baseline while
printing its numbers, as A7 says, and the fifth wrote the three baselines. The `--json` report of each run,
one per line:

```
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-fixed-math\\benchmarks\\baselines.jsonl","passed":0,"failed":3,"scenarios":[{"scenario":"engine:diag-load","passes":false,"medianNanoseconds":59400,"percentile99Nanoseconds":66500,"maximumNanoseconds":186000,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:diag-load: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":1,"ofRuns":5,"baseline":null},"produced":null},{"scenario":"engine:fixed-math","passes":false,"medianNanoseconds":1355100,"percentile99Nanoseconds":1382100,"maximumNanoseconds":1393300,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:fixed-math: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":1,"ofRuns":5,"baseline":null},"produced":"192056.1716371523"},{"scenario":"engine:dmath","passes":false,"medianNanoseconds":4234800,"percentile99Nanoseconds":4347100,"maximumNanoseconds":4364200,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:dmath: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":1,"ofRuns":5,"baseline":null},"produced":null}]}
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-fixed-math\\benchmarks\\baselines.jsonl","passed":0,"failed":3,"scenarios":[{"scenario":"engine:diag-load","passes":false,"medianNanoseconds":59300,"percentile99Nanoseconds":62500,"maximumNanoseconds":116100,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:diag-load: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":2,"ofRuns":5,"baseline":null},"produced":null},{"scenario":"engine:fixed-math","passes":false,"medianNanoseconds":1354800,"percentile99Nanoseconds":1377800,"maximumNanoseconds":1403800,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:fixed-math: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":2,"ofRuns":5,"baseline":null},"produced":"192056.1716371523"},{"scenario":"engine:dmath","passes":false,"medianNanoseconds":4236200,"percentile99Nanoseconds":4457400,"maximumNanoseconds":4646900,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:dmath: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":2,"ofRuns":5,"baseline":null},"produced":null}]}
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-fixed-math\\benchmarks\\baselines.jsonl","passed":0,"failed":3,"scenarios":[{"scenario":"engine:diag-load","passes":false,"medianNanoseconds":59400,"percentile99Nanoseconds":64000,"maximumNanoseconds":109600,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:diag-load: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":3,"ofRuns":5,"baseline":null},"produced":null},{"scenario":"engine:fixed-math","passes":false,"medianNanoseconds":1354200,"percentile99Nanoseconds":1373600,"maximumNanoseconds":1373800,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:fixed-math: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":3,"ofRuns":5,"baseline":null},"produced":"192056.1716371523"},{"scenario":"engine:dmath","passes":false,"medianNanoseconds":4233000,"percentile99Nanoseconds":4278800,"maximumNanoseconds":4279200,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:dmath: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":3,"ofRuns":5,"baseline":null},"produced":null}]}
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-fixed-math\\benchmarks\\baselines.jsonl","passed":0,"failed":3,"scenarios":[{"scenario":"engine:diag-load","passes":false,"medianNanoseconds":59400,"percentile99Nanoseconds":115500,"maximumNanoseconds":445700,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:diag-load: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":4,"ofRuns":5,"baseline":null},"produced":null},{"scenario":"engine:fixed-math","passes":false,"medianNanoseconds":1356100,"percentile99Nanoseconds":1412700,"maximumNanoseconds":1441000,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:fixed-math: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":4,"ofRuns":5,"baseline":null},"produced":"192056.1716371523"},{"scenario":"engine:dmath","passes":false,"medianNanoseconds":4235800,"percentile99Nanoseconds":4334700,"maximumNanoseconds":4501300,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:dmath: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":4,"ofRuns":5,"baseline":null},"produced":null}]}
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-fixed-math\\benchmarks\\baselines.jsonl","passed":0,"failed":3,"scenarios":[{"scenario":"engine:diag-load","passes":false,"medianNanoseconds":59500,"percentile99Nanoseconds":67600,"maximumNanoseconds":305500,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:diag-load: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":5,"ofRuns":5,"baseline":{"medianNanoseconds":59400,"percentile99Nanoseconds":66500,"maximumNanoseconds":186000}},"produced":null},{"scenario":"engine:fixed-math","passes":false,"medianNanoseconds":1364200,"percentile99Nanoseconds":1457600,"maximumNanoseconds":1514900,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:fixed-math: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":5,"ofRuns":5,"baseline":{"medianNanoseconds":1355100,"percentile99Nanoseconds":1382100,"maximumNanoseconds":1403800}},"produced":"192056.1716371523"},{"scenario":"engine:dmath","passes":false,"medianNanoseconds":4257000,"percentile99Nanoseconds":4363200,"maximumNanoseconds":4366800,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["engine:dmath: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":5,"ofRuns":5,"baseline":{"medianNanoseconds":4235800,"percentile99Nanoseconds":4347100,"maximumNanoseconds":4366800}},"produced":null}]}
```

### The mod's scenario

`econ bench` runs the engine's suite; a mod's scenarios are handed in in-process until the mod loader exists
(M6), so the mod's suite was run through the real verb from a throwaway under git-ignored `tmp/t19/bench/`
(A2) that references only the built `econ.dll`, `Economicon.Core.dll` and `TestMod.dll` with no project
reference, hands in `PricingBenchmark.Scenario()` and `WorkshopBenchmark.Scenario()`, and leaves the baseline
file at the verb's default - so, run from the repository root, it records into `benchmarks/baselines.jsonl`
itself. It passes `BenchmarkHost.UnoptimisedAmong(typeof(BenchmarkHost), typeof(EngineInfo),
typeof(PricingBenchmark))`, which answered `none`: the mod's own assembly is in the optimizer check too.

```
tmp\t19\bench\bin\Release\net10.0\modbench.exe --record --json
```

| run | `pricing` median / 99th / max | `workshop` median / 99th / max | bytes | hitches | produced |
|---|---|---|---|---|---|
| 1 | 557,400 / 679,800 / 680,700 | 200 / 300 / 4,900 | 0 | 0 | 171,001,579,522 |
| 2 | 551,600 / 563,100 / 572,100 | 200 / 300 / 5,900 | 0 | 0 | 171,001,579,522 |
| 3 | 555,300 / 645,300 / 782,100 | 200 / 300 / 3,800 | 0 | 0 | 171,001,579,522 |
| 4 | 552,600 / 584,100 / 590,900 | 200 / 300 / 4,200 | 0 | 0 | 171,001,579,522 |
| 5 | 553,500 / 568,200 / 664,400 | 200 / 300 / 11,100 | 0 | 0 | 171,001,579,522 |

Nanoseconds again; both inside their budgets (`pricing` 2 / 3 / 6.9 ms, `workshop` 100 / 200 µs and 1 ms)
and **0 bytes** in all five. `produced` is the same 171,001,579,522 every run - the constant the Python mirror
of Q32.32 gives for a pass's 1,060,000 priced batches (T18) - so what the mod earned with `Fixed64`,
`DMath.Sqrt` and the money helpers is identical in each of the five runs the baseline is the median of. The
fifth wrote both baselines. The `--json` report of each run:

```
{"suite":"testmod","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-fixed-math\\benchmarks\\baselines.jsonl","passed":0,"failed":2,"scenarios":[{"scenario":"testmod:pricing","passes":false,"medianNanoseconds":557400,"percentile99Nanoseconds":679800,"maximumNanoseconds":680700,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:pricing: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":1,"ofRuns":5,"baseline":null},"produced":"171001579522"},{"scenario":"testmod:workshop","passes":false,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":4900,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:workshop: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":1,"ofRuns":5,"baseline":null},"produced":null}]}
{"suite":"testmod","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-fixed-math\\benchmarks\\baselines.jsonl","passed":0,"failed":2,"scenarios":[{"scenario":"testmod:pricing","passes":false,"medianNanoseconds":551600,"percentile99Nanoseconds":563100,"maximumNanoseconds":572100,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:pricing: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":2,"ofRuns":5,"baseline":null},"produced":"171001579522"},{"scenario":"testmod:workshop","passes":false,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":5900,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:workshop: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":2,"ofRuns":5,"baseline":null},"produced":null}]}
{"suite":"testmod","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-fixed-math\\benchmarks\\baselines.jsonl","passed":0,"failed":2,"scenarios":[{"scenario":"testmod:pricing","passes":false,"medianNanoseconds":555300,"percentile99Nanoseconds":645300,"maximumNanoseconds":782100,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:pricing: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":3,"ofRuns":5,"baseline":null},"produced":"171001579522"},{"scenario":"testmod:workshop","passes":false,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":3800,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:workshop: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":3,"ofRuns":5,"baseline":null},"produced":null}]}
{"suite":"testmod","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-fixed-math\\benchmarks\\baselines.jsonl","passed":0,"failed":2,"scenarios":[{"scenario":"testmod:pricing","passes":false,"medianNanoseconds":552600,"percentile99Nanoseconds":584100,"maximumNanoseconds":590900,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:pricing: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":4,"ofRuns":5,"baseline":null},"produced":"171001579522"},{"scenario":"testmod:workshop","passes":false,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":4200,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:workshop: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":4,"ofRuns":5,"baseline":null},"produced":null}]}
{"suite":"testmod","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-fixed-math\\benchmarks\\baselines.jsonl","passed":0,"failed":2,"scenarios":[{"scenario":"testmod:pricing","passes":false,"medianNanoseconds":553500,"percentile99Nanoseconds":568200,"maximumNanoseconds":664400,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:pricing: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":5,"ofRuns":5,"baseline":{"medianNanoseconds":553500,"percentile99Nanoseconds":584100,"maximumNanoseconds":664400}},"produced":"171001579522"},{"scenario":"testmod:workshop","passes":false,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":11100,"hitches":0,"allocatedBytes":0,"baseline":null,"failures":["testmod:workshop: the baseline for this machine is missing, so nothing says whether it got slower. Record it on a quiet machine."],"againstTheBaseline":[],"recorded":{"run":5,"ofRuns":5,"baseline":{"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":4900}},"produced":null}]}
```

### Both suites after the recording: exit 0

The owner's own check (goal.md, *How the owner will check it*, step 2), exactly as written there:

```
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
```

**exit 0**, three scenarios passed, every one inside its budget at 0 bytes, each with its baseline and the
difference from it:

```
{"suite":"engine","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-fixed-math\\benchmarks\\baselines.jsonl","passed":3,"failed":0,"scenarios":[{"scenario":"engine:diag-load","passes":true,"medianNanoseconds":59000,"percentile99Nanoseconds":63000,"maximumNanoseconds":128100,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":59400,"percentile99Nanoseconds":66500,"maximumNanoseconds":186000},"failures":[],"againstTheBaseline":["engine:diag-load: the median of 59000 ns is -0.7 % against its baseline of 59400 ns.","engine:diag-load: the 99th percentile of 63000 ns is -5.3 % against its baseline of 66500 ns."],"recorded":null,"produced":null},{"scenario":"engine:fixed-math","passes":true,"medianNanoseconds":1352600,"percentile99Nanoseconds":1717100,"maximumNanoseconds":2093600,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":1355100,"percentile99Nanoseconds":1382100,"maximumNanoseconds":1403800},"failures":[],"againstTheBaseline":["engine:fixed-math: the median of 1352600 ns is -0.2 % against its baseline of 1355100 ns.","engine:fixed-math: the 99th percentile of 1717100 ns is \u002B24.2 % against its baseline of 1382100 ns."],"recorded":null,"produced":"192056.1716371523"},{"scenario":"engine:dmath","passes":true,"medianNanoseconds":4360800,"percentile99Nanoseconds":4556900,"maximumNanoseconds":4915700,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":4235800,"percentile99Nanoseconds":4347100,"maximumNanoseconds":4366800},"failures":[],"againstTheBaseline":["engine:dmath: the median of 4360800 ns is \u002B3.0 % against its baseline of 4235800 ns.","engine:dmath: the 99th percentile of 4556900 ns is \u002B4.8 % against its baseline of 4347100 ns."],"recorded":null,"produced":null}]}
```

And the mod's suite through the throwaway, `modbench.exe --json`: **exit 0**, both scenarios passed:

```
{"suite":"testmod","machine":{"cpu":"AMD Ryzen 9 9950X3D 16-Core Processor","architecture":"x64","os":"windows","logicalProcessors":16},"allowedProcessors":"16-31 (mask 0xFFFF0000)","baselineFile":"C:\\Users\\Trenton\\source\\repos\\economicon--m1-fixed-math\\benchmarks\\baselines.jsonl","passed":2,"failed":0,"scenarios":[{"scenario":"testmod:pricing","passes":true,"medianNanoseconds":551900,"percentile99Nanoseconds":570600,"maximumNanoseconds":591000,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":553500,"percentile99Nanoseconds":584100,"maximumNanoseconds":664400},"failures":[],"againstTheBaseline":["testmod:pricing: the median of 551900 ns is -0.3 % against its baseline of 553500 ns.","testmod:pricing: the 99th percentile of 570600 ns is -2.3 % against its baseline of 584100 ns."],"recorded":null,"produced":"171001579522"},{"scenario":"testmod:workshop","passes":true,"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":3600,"hitches":0,"allocatedBytes":0,"baseline":{"medianNanoseconds":200,"percentile99Nanoseconds":300,"maximumNanoseconds":4900},"failures":[],"againstTheBaseline":["testmod:workshop: the median of 200 ns is \u002B0.0 % against its baseline of 200 ns.","testmod:workshop: the 99th percentile of 300 ns is \u002B0.0 % against its baseline of 300 ns."],"recorded":null,"produced":null}]}
```

In text, the engine suite reads:

```
econ bench engine on AMD Ryzen 9 9950X3D 16-Core Processor, x64, windows, 16 logical processors
processors this run may use: 16-31 (mask 0xFFFF0000)
baselines: C:\Users\Trenton\source\repos\economicon--m1-fixed-math\benchmarks\baselines.jsonl (the default, 'benchmarks\baselines.jsonl' under the folder econ was run in)
the stored baseline is information: a difference from it does not fail the run, and --against <commit> is how a slowdown is judged.

ok      engine:diag-load: median 59200 ns, 99th percentile 72700 ns, maximum 180100 ns, hitches 0, bytes 0
        engine:diag-load: the median of 59200 ns is -0.3 % against its baseline of 59400 ns.
        engine:diag-load: the 99th percentile of 72700 ns is +9.3 % against its baseline of 66500 ns.
ok      engine:fixed-math: median 1358600 ns, 99th percentile 1394300 ns, maximum 1420700 ns, hitches 0, bytes 0
        engine:fixed-math: the median of 1358600 ns is +0.3 % against its baseline of 1355100 ns.
        engine:fixed-math: the 99th percentile of 1394300 ns is +0.9 % against its baseline of 1382100 ns.
        produced 192056.1716371523
ok      engine:dmath: median 4241500 ns, 99th percentile 4293300 ns, maximum 4674200 ns, hitches 0, bytes 0
        engine:dmath: the median of 4241500 ns is +0.1 % against its baseline of 4235800 ns.
        engine:dmath: the 99th percentile of 4293300 ns is -1.2 % against its baseline of 4347100 ns.

3 scenarios: 3 passed, 0 failed.
```

`produced 192056.1716371523` is the pass's accumulated sum of a million products a tick, printed through
`Fixed64.ToString()` - the form econ's JSON uses everywhere (T16).

### The final time of 1,000,000 multiplies, against the same loop on plain `long`

The same comparison T1 and T6 made, remeasured on the code as it now stands, in a throwaway under
git-ignored `tmp/t19/probe/` (A2) that calls the real `FixedMathLoad.RunTick` - the engine:fixed-math tick
itself - and beside it the same loop written on plain `long` (`acc += (x * y) >> 32`, wrapping silently, one
generator step an iteration with the right operand from the step before). Medians of 25 passes of 1,000,000
after 5 warm-up passes, Release, `TieredCompilation` off, in the agent job; three runs of the probe:

| run | `Fixed64` multiply-and-add | the same loop on plain `long` | ratio |
|---|---|---|---|
| 1 | 1.351 ms | 0.787 ms | 1.72x |
| 2 | 1.344 ms | 0.781 ms | 1.72x |
| 3 | 1.343 ms | 0.780 ms | 1.72x |

So the exact, round-to-nearest-ties-to-even, overflow-checked arithmetic costs **1.72x** what silent wrapping
costs, which reproduces T6's 1.338 / 0.776 ms exactly and T1's 0.770 ms for the plain loop. Against the
budget: the recorded median of 1.3551 ms is **54 % of the 2.5 ms** the scenario is held to and **20 % of the
6.9 ms frame** the owner's provisional budget set. Both loops accumulate into a sum that leaves the method, so
neither can be dropped: the probe prints `sink -394200423591032`, identical in all three runs.

### Decision: which machine the baselines are recorded under, and which scenarios get one (T19, 2026-12-08)

**The question.** A baseline is stored under four facts, one of them the count of logical processors
(`src/Economicon.Cli/Machine.cs`). Agent sessions run inside the Windows job `scripts/agent-job.ps1` sets up,
which confines them to the 16 cores that do not share the game's L3 cache, so `Environment.ProcessorCount`
reads **16** in every process an agent starts and the identity is `..., windows, 16 logical processors`. The
one baseline committed before this task, `engine:diag-load`, was recorded outside that job and reads **32**.
The job's affinity limit is one a process cannot undo (that is the point of it), so an agent cannot measure
the 32-processor identity at all.

**Options.**
1. *Record under the identity an agent can measure (16), chosen.* Every measurement this goal took - T1, T3,
   T6, T15, T18 and the runs above - was taken there, so the baselines are the median of five runs of the same
   kind of run they will be compared against. Every later agent session gets `exit 0` and a real comparison
   from `econ bench engine`. The cost: the owner running the verb from his ordinary shell, with all 32
   processors, is a different machine to the store and sees "the baseline for this machine is missing" for the
   new scenarios - which is what every agent run has seen for `diag-load` since `m1-measurement`
   (work/build-modes/progress.md notes it), only the other way round.
2. *Leave the new scenarios without a baseline and let the owner record them.* `econ bench engine` then exits
   1 here and in every agent session, the goal's own *Done when* item is unmet, and nothing compares a future
   change against today's numbers.
3. *Measure the 32-processor identity.* Not available: it needs breaking out of the job, which the job forbids
   and the workflow doc forbids ("the owner games on this PC while agents work").

**Sources.** `scripts/agent-job.ps1`'s header and its measurement (a cache-hungry thread slows ~7x when
lowest-priority work shares its CCD, ~1 % when it does not); `src/Economicon.Cli/Machine.cs:26`, where the
count comes from `Environment.ProcessorCount`; this session's own reading - affinity `0xFFFF0000`,
`[Environment]::ProcessorCount` 16, priority BelowNormal; the committed `engine:diag-load` entry at 32, from
commit eba39b2; `work/build-modes/progress.md`, which recorded the same 16-versus-32 mismatch as pre-existing.

**Chosen:** (1), and with it every scenario of the two suites that had no baseline for this identity, not only
the three this goal added: a suite exits 0 only when all of its scenarios pass, and a missing baseline fails a
scenario, so `engine:diag-load` and `testmod:workshop` had to be recorded here too for the *Done when* item
("each exits 0 within its budget") to be true. Each is a first record, which `--record` allows and performs
without anybody's decision; nothing stored was written over, and the 32-processor `diag-load` entry is
unchanged. Written up for the owner as A35 and A36. **To change it later:** the owner removes the entries he
does not want and records them again from a shell of his own; the numbers are five runs and about a minute.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 78.1s` (build 2.1s, tests (all)
73.8s, guard scan 2.1s). The fast gate before the task: `GREEN in 9.2s`. No source file changed in this task,
so no test changed; the tests that read the real store with a real `econ` - `PassBaselinesTests`,
`BenchPassTests` - are green over the five new entries, which is the one way this task could have broken
something.

**What was looked at, beyond the tests.** The runs above are the looking: `econ bench engine` and the mod's
suite in Release, in text and as `--json`, before the recording (3 and 2 scenarios failing on a missing
baseline, every number inside budget at 0 bytes), five recording runs of each, and after it both suites at
`exit 0` with each scenario's difference from its own baseline printed. `benchmarks/baselines.recording.jsonl`,
the transient file the runs accumulate in, is gone after each fifth run, as it should be. And
`benchmarks/baselines.jsonl` itself, read back above: six lines, sorted by machine and then scenario, the
32-processor entry still last.

**Follow-ups noticed (not tasks).**

- **The missing-baseline message does not say how to record one.** "the baseline for this machine is missing,
  so nothing says whether it got slower. Record it on a quiet machine." never names `--record` or says that
  five runs make a baseline. Everyone who meets it has had to read `BaselineRecording` or this file. One
  sentence in `ScenarioJudgement` would fix it; pre-existing from `m1-measurement`, nothing this goal touched.
- **Nothing warns that a baseline was recorded inside the agent job.** The machine line prints the processor
  count and the mask, so the facts are there, but a reader has to know what 16 versus 32 means on this PC. A
  baseline carrying the mask it was measured under, or the report saying "this is not the identity your
  unconfined shell reads", would make the asymmetry above read itself.

## 2026-12-08 - T20: both gates, the game repo, CI, and what the gates cost

The goal's last task: prove the work green here, green in the sibling game repo built against this worktree,
and green on all three operating systems in CI, and write down what the gates cost.

**One red had to be fixed first.** CI on the branch's last code commit (`b6a2ce9`) was **not** green:
<https://github.com/tgg12321/economicon/actions/runs/48143335790>, `check (ubuntu-latest)` failed while
`windows-latest`, `macos-latest` and `native-aot` passed. The same failure had taken runs
[48138556343](https://github.com/tgg12321/economicon/actions/runs/48138556343) and
[48138289984](https://github.com/tgg12321/economicon/actions/runs/48138289984) red earlier in the goal and
passed by chance in between. Not a wrong answer anywhere: two of this goal's **fast tests were too slow on a
slow, busy machine**.

```
[FAIL] tests (all)     173.1s
  Check_WithAPublicApiChangeAndTheDeclaredApiUntouched_IsRedNamingTheSymbolUntilItIsReverted(SimTier.A removed):
  [ok ] build 5.8s
  [FAIL] tests (fast) 16.6s
    RunTick_AfterWarmUp_AllocatesNothing: took 1.2s; fast tests must take <= 1s.
    Speed it up or mark it [Category("Slow")].
```

`PublicApiGateTests` runs the whole fast gate in a nested copy of the repo while the outer full gate is
running, so every fast test in that nested run competes with the outer one for the runner's cores. The three
sightings were 1.0 s, 1.2 s and 1.3 s. On the owner's PC the same tests were the two slowest in the whole fast
tier, measured from the gate's own TRX files:

| fast test (Debug, this PC) | before | after |
|---|---|---|
| `FixedMathLoadTests.RunTick_AfterWarmUp_AllocatesNothing` | 0.137 s | 0.023 s |
| `DMathLoadTests.RunTick_AfterWarmUp_AllocatesNothing` | 0.128 s | 0.006 s |
| `DMathLoadTests.RunTick_ASecondTick_...` | 0.098 s | 0.011 s |
| `FixedMathLoadTests.RunTick_ASecondTick_...` | 0.092 s | 0.005 s |
| the next slowest fast test anywhere (`DiagJson_ExitsZero_...`, pre-existing) | 0.065 s | 0.053 s |

The *before* column is the whole fast tier in one run, where those four were the only tests above 0.07 s; the
*after* column is each fixture run on its own, because five fast tests share the name
`RunTick_AfterWarmUp_AllocatesNothing` and a whole-tier run cannot say which row is which (a follow-up below).
In a whole-tier run after the change, no test of either fixture passes 0.037 s and the slowest test anywhere is
a pre-existing one.

The four were the four that ran a benchmark scenario's own tick: a million `Fixed64` products or a hundred
thousand `DMath` calls, in a Debug build with nothing inlined. At the 8 to 9x a contended ubuntu runner costs,
0.14 s is the 1.2 s that failed.

### Decision: how the load fixtures stay inside the fast tier's second (T20, 2026-12-08)

**The question.** A fast test must finish in under a second on any machine the gate runs on
(`.claude/rules/tests.md`), and an allocation test must live in the fast tier, because that is the tier the
Stop hook and every TDD step run (`.claude/rules/performance.md`, `.claude/rules/tests.md`). The two scenario
ticks cannot be both.

**Options.**
1. *Give each load the size of the tick it runs, defaulting to the scenario's own, and let the tests run a
   thousand of them. Chosen.* What the test proves - that the loop puts nothing on the heap, draws each
   tick's arguments from the tick's own number, and rounds each product the same way on every machine - is a
   property of the loop body, which is the same code at any size. Cost: the loop bound is now read from a
   field rather than a compile-time constant, which the measurement below puts at **2.9 %** of
   `engine:fixed-math`.
2. *Mark the four tests `[Category("Slow")]`.* No production change and no benchmark cost, and the message
   the gate prints offers it. But it takes the only allocation test of the two new hot paths out of the tier
   the Stop hook runs, against two written rules, so a tick that starts allocating would be caught at the
   end of a task instead of at the green step that caused it.
3. *Run fewer ticks (one warm-up, one measured instead of one and two).* Two thirds of the cost: the three
   sightings become about 0.7 to 0.9 s, still inside but with nothing to spare on a slower machine, and a
   byte allocated every other tick could hide.
4. *Raise the fast tier's one-second limit.* `scripts/check.ps1` is the owner's file and this would weaken
   the check for every test in the repo, not only these.

**Sources and measurements.** The three CI logs above; the per-test durations from the gate's own TRX files,
before and after, in the table above; and `econ bench engine --against b6a2ce9` on this PC, which builds the
commit before the change and judges this build against it over interleaved pairs:

```
ok  engine:diag-load:  ratio 0.998, interval 0.996 to 1.000 at 961 per mille, base median 53100 ns,   head median 53000 ns,   12 pairs
ok  engine:dmath:      ratio 0.999, interval 0.997 to 1.003 at 961 per mille, base median 4217200 ns, head median 4214700 ns, 12 pairs
ok  engine:fixed-math: ratio 1.029, interval 1.017 to 1.038 at 961 per mille, base median 1364700 ns, head median 1404300 ns, 12 pairs
```

`dmath`, whose tick is four function calls deep, cannot tell the difference (0.999). `fixed-math`, whose tick
is nothing but the multiply, pays 2.9 % - the JIT no longer knows the trip count is a million. It is inside
the 5 % the comparison tolerates, and the scenario's own arithmetic is untouched: `produced` is still
`192056.1716371523`, the same sum as T19 recorded, and the tick is still 0 bytes.

**Chosen:** (1). The budget has the room - 1.404 ms is **56 % of the scenario's 2.5 ms median budget** and
20 % of the 6.9 ms frame - and nothing a game feels changes, while (2) and (4) would both take a check away
from where it catches things. Logged for the owner as A37. **To change it later:** the four tests go back to
the parameterless constructor and the two constructors become one; the baseline would read 2.9 % faster.

**What moved, and what did not.** The sums the two fixtures pinned at the scenarios' own sizes are not lost:
each fixture gained a `[Category("Slow")]` test that runs the parameterless constructor - the scenario's own
million products and 25,000 calls of each function - and asserts exactly the numbers the fast tests used to.
The `fixed-math` sums were not read off the loop at all this time: a Q32.32 mirror written in Python from
`Fixed64`'s own rules (round to nearest, ties to even, checked) reproduced both committed million-product
constants exactly,

```
1000     one tick: 12529956206331      two ticks: 27974595675332
1000000  one tick: 14751858847584      two ticks: 134078033894251
```

so the two it gives for a thousand products are an independent expectation rather than a record of what the
code did. Each load also gained the one boundary its new parameter needs: a tick of no calls throws naming it
(`Constructor_ATickOfNoProducts_ThrowsNamingTheProductsATickDoes`,
`Constructor_ATickOfNoCalls_ThrowsNamingTheCallsATickMakes`).

Commit `f7a0bef`. After it, `econ bench engine --against b6a2ce9` is the measurement above and the final
1,000,000-multiply comparison, remeasured on the same probe T19 used (`tmp/t19/probe/`, A2), reads:

| run | `Fixed64` multiply-and-add | the same loop on plain `long` | ratio |
|---|---|---|---|
| 1 | 1.412 ms | 0.793 ms | 1.78x |
| 2 | 1.377 ms | 0.779 ms | 1.77x |
| 3 | 1.417 ms | 0.780 ms | 1.82x |

**about 1.8x** the cost of silent wrapping, where T19 measured 1.72x before the loop bound moved to a field.
`sink -394200423591032` in all three, the same value T19 printed, so both loops still compute what they did.

### 1. Both gates here

Measured in interleaved pairs against a detached worktree at this branch's base on `main` (`9a5f11a`), because
the owner games on this PC while agents work and an hour's drift is worth more than the goal costs: one run of
the base, one of the branch, three times over, for each tier.

| gate | base (`main`) | this branch | what the goal costs |
|---|---|---|---|
| fast (`check.ps1`) | 6.4 s (build 2.4, tests 3.5, guard 0.4) | **10.3 s** (build 2.4, tests 5.8, guard 2.2) | +3.9 s |
| full (`check.ps1 -Full`) | 76.0 s (build 2.5, tests 73.0, guard 0.4) | **88.4 s** (build 2.4, tests 83.7, guard 2.2) | +12.4 s |

Medians of the three pairs. Of the full gate's 12.4 s, **10.7 s is tests** - the million-input fingerprint
rows, the 100,000-input accuracy runs for `Sqrt`, `Exp`, `Log` and `Pow`, the economy-scale money tests and
the two new full-size load tests - and **1.8 s is the guard scan**, which is not the goal's tests at all: the
scan diffs the branch against `main` and greps every test name at both ends, so it grows with how much a
branch changed and drops back to 0.4 s once this is merged. The fast tier's share of the tests is 2.3 s.

Both tiers green on the final tree:

```
[ok  ] build             2.4s          [ok  ] build             2.4s
[ok  ] tests (fast)      5.8s          [ok  ] tests (all)      84.5s
[ok  ] guard scan        2.2s          [ok  ] guard scan        2.1s
GREEN in 10.3s                         GREEN in 89.1s
```

One full-gate run of the ten taken today went red on `ScratchFolderTests.Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing`,
a test that exists unchanged on `main` and whose subject is a Windows timing race (a folder still held for a
moment after the process in it has gone). It passed on the run before and after it and in every CI job.
Pre-existing and nothing this goal touched; written up as a follow-up below rather than a task.

### 2. `../tradegame-game` built against this worktree

That repo on `main` at `89dfc51`, `git status --porcelain` empty before the run. With the environment variable
`EngineRoot` set to this worktree's path **with its trailing slash** (without it the game's
`Directory.Build.props` import of `$(EngineRoot)quality/Economicon.props` fails restore with `MSB4181`) and
the working directory in that repo, `pwsh -NoProfile -File scripts/check.ps1 -Full`:

```
[ok  ] build             4.9s
[ok  ] tests (all)       2.2s
[ok  ] guard scan        0.2s
GREEN in 7.4s
```

**exit 0**, and `git -C ../tradegame-game status --porcelain` printed nothing afterwards - **no file in that
repo changed and no commit was made there**. That it was *this* worktree's engine and not another checkout's:

| `Economicon.Core.dll` | MD5 | bytes |
|---|---|---|
| `tradegame-game/src/Game/bin/Release/net10.0/` | `0DF6BD4BA0CEE17CA74F3AA97CA1EF58` | 39,936 |
| this worktree's `src/Economicon.Core/bin/Release/net10.0/` | `0DF6BD4BA0CEE17CA74F3AA97CA1EF58` | 39,936 |
| the main checkout's `src/Economicon.Core/bin/Release/net10.0/` | `4458C9F7287F1377E9B7B54B9AD92617` | 25,600 |

Byte for byte this worktree's, and plainly not the main checkout's - whose engine is 14 KB smaller because it
has no `Fixed64`, no `DMath` and no money helpers in it. The side effect `build-modes` recorded still holds:
that repo's git-ignored `src/Game/bin/Release` now holds an engine compiled from this worktree, and any
rebuild there puts it back.

### 3. CI on the goal branch

Run <https://github.com/tgg12321/economicon/actions/runs/48148388971>, on `f7a0bef`, conclusion **success**,
all four jobs green:

| job | conclusion |
|---|---|
| `check (windows-latest)` | success |
| `check (ubuntu-latest)` | success |
| `check (macos-latest)` | success |
| `native-aot` | success |

So the million-input fingerprint test (T5) agrees on Windows x64, Linux x64 and macOS ARM64 with the one
constant per operation committed in it, which is the *Done when* item "Same bits everywhere". The full gate's
own time on each runner: ubuntu 151.7 s, windows 168.2 s, macos 280.4 s.

`f7a0bef` is the branch's last code commit; everything after it is this file, questions.md, status.md and
plan.json. Those commits have their own runs, and GitHub's macOS pool was backed up while they went out: the
`check (macos-latest)` job sat queued for about forty minutes on two of them and GitHub **cancelled** it, which
makes the run's conclusion `failure` without a test having run at all. `gh run rerun` is not a verb an agent
may use here, so the way to get another macOS job is another push.

| run | commit | windows | ubuntu | macos | native-aot |
|---|---|---|---|---|---|
| [48148388971](https://github.com/tgg12321/economicon/actions/runs/48148388971) | `f7a0bef`, all the code | success | success | success | success |
| [48152626349](https://github.com/tgg12321/economicon/actions/runs/48152626349) | `4cd1f5a`, docs | success | success | cancelled in the queue | success |
| [48154999336](https://github.com/tgg12321/economicon/actions/runs/48154999336) | `4b1ab1a`, docs | success | success | success | success |
| [48155169269](https://github.com/tgg12321/economicon/actions/runs/48155169269) | `a92db75`, docs | success | success | cancelled in the queue | success |
| [48158259231](https://github.com/tgg12321/economicon/actions/runs/48158259231) | `706e4d3`, docs | success | success | cancelled in the queue | success |
| [48161715881](https://github.com/tgg12321/economicon/actions/runs/48161715881) | `4f78778`, docs | success | success | success | success |

Three runs over the same tests give all four jobs green - 48148388971 over every line of code the goal added,
and 48161715881 once the pool freed up; the three cancellations are all the same thing and none of them ran a step. The last one is the
clearest: the job was created at 20:50:03Z and cancelled at 21:05:03Z, fifteen minutes later to the second,
with an empty step list. That is GitHub cancelling a job its hosted macOS pool never picked up, and it happened
on three of the four pushes in the half hour after `f7a0bef` while passing on the fourth. The engine's own
macOS evidence is unaffected: the tests cannot differ between `f7a0bef` and the four commits after it, which
only add text to this file, questions.md, status.md and the one `passes` flag in plan.json. The pull request
`finish-goal` opens will run the whole matrix again on a branch whose code has not moved.

### 4. What was looked at, beyond the tests

The owner's own check (goal.md, *How the owner will check it*, step 2) on the final build:

```
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
```

**exit 0**, three scenarios passed, each inside its budget at **0 bytes**, each against its baseline, and
`engine:fixed-math` still producing `192056.1716371523`. The medians read 8 to 9 % above their baselines on
this run across all three scenarios, `engine:diag-load` included, which this goal never touched - the owner
was using the PC. The clean figure for the change is the interleaved `--against` run above, not this one.

And the mod's suite through its throwaway (`tmp/t18/bench`, A2), rebuilt against the final engine:

```
ok      testmod:pricing: median 562500 ns, 99th percentile 695500 ns, maximum 1008600 ns, hitches 0, bytes 0
        testmod:pricing: the median of 562500 ns is +1.6 % against its baseline of 553500 ns.
        produced 171001579522
ok      testmod:workshop: median 200 ns, 99th percentile 300 ns, maximum 4100 ns, hitches 0, bytes 0

2 scenarios: 2 passed, 0 failed.
exit 0; pricing earned 171001579522
```

**exit 0**, both scenarios passed at 0 bytes, and `produced 171001579522` - the same amount the stand-in mod
earned in T18 and T19 from `Fixed64`, `DMath.Sqrt` and the money helpers, which is the *Done when* item "A mod
can use it" still holding on the final engine.

### 5. The assumptions, for the owner to read

Thirty-seven assumptions are logged in `work/m1-fixed-math/questions.md` as A1 to A37, each with the question,
the options, what was chosen and what it would cost to change. **No question was ever parked for the owner**:
nothing in this goal reached the bar for one, so no task was ever blocked. The ones with the most behind them,
if he reads only a few: A5 (a number too big to hold stops the run), A19 (the four money calls and the word
for a rate), A24, A27 and A28 (what the powers and the exponential accept and refuse), A30 (ten places after
the point, always), A35 and A36 (which part of his PC the speed figures were taken on) and A37 (this task's
2.9 %).

### Follow-ups noticed (not tasks)

New in this task:

- **`ScratchFolderTests.Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` is flaky on a loaded
  Windows machine.** One full gate in ten today went red on it with
  `IOException: ... 'held.txt' ... used by another process`. It exists unchanged on `main` (from
  `m0-build-guarantees`) and its subject is the race itself, so the retry it needs belongs in `ScratchFolder`,
  not in the test. Nothing this goal touched.
- **The fast tier has no way to see which fixture a slow test belongs to.** The gate prints the TRX's
  `testName`, which is the method name alone, so `RunTick_AfterWarmUp_AllocatesNothing: took 1.2s` named one
  of five tests with that name and cost this task a measurement to tell them apart. The TRX holds the class;
  printing it would have saved that.
- **Three `DMath` allocation tests are the next closest to the limit** (`Pow` 0.064 s, `Log` 0.048 s, `Exp`
  0.044 s on this PC). They have never failed, and at the factor measured above they have room, but they are
  the ones to look at first if the fast tier ever breaches again.

Carried from earlier tasks, in the order they were found: the `--record` the missing-baseline message never
names (T19); nothing warning that a baseline was recorded inside the agent job (T19); and the earlier entries'
own follow-up lists above.

## Adversary round 1 (finish, 2026-12-08)

**Verdict: SHIP.** No blocking finding. The review ran in its own detached worktree at `b6fa85e`, wrote its
own probes and its own high-precision reference, and reported that it could not break a *Done when* item, the
arithmetic, the bounds, the budgets, the mod's reach, the agent-visible JSON or a guardrail. Its own gate run
in that worktree: `[ok] build 13.6s  [ok] tests (all) 83.9s  [ok] guard scan 2.1s  GREEN in 99.6s`, and the
fast tier `GREEN in 17.5s`. The finishing session's own run on `b6fa85e` is `GREEN in 89.7s`
(build 2.4s, tests 85.1s, guard scan 2.2s).

**What it proved held** (its own numbers, from its own references, not ours):

- Multiply, divide and `DMath.Scale` against an independent `Int128` reference over about 2.4 million
  generated pairs plus a 36-value boundary matrix (both ends, one step inside each, ±1, ±2³¹, ±2⁶², the
  2⁶⁴+1 factorisation): no mismatch, including every throw and no-throw decision.
- `DMath.Sqrt` against a `BigInteger` integer square root over 120,000 inputs including both ends:
  correctly rounded every time.
- `Exp` and `Log` held to a *stricter* reading of their stated bound - within 1 unit of the last place of the
  true value rather than of the nearest `Fixed64` - over about 74,000 inputs, with 2,000-step dense sweeps at
  both ends of `Exp`'s range, against a 128-bit-fraction `BigInteger` reference of its own: no violation.
- `Pow` within its stated bound over about 60,000 adversarial pairs (bases within 2,048 steps of one against
  ±2⁶³ exponents, and general bases): no violation.
- `Exp`'s two range ends reproduced exactly from an independent Python `decimal` computation: raw
  92,288,378,626 is the last argument that fits and 92,288,378,627 throws; raw -98,242,467,571 is
  0.49999999989 of a step and returns 0 where -98,242,467,570 is 0.50000000001 and returns 1. Those are the
  two literals T12 fixed in the tests.
- `ToString()` injective over 607,008 sampled values (1,001-step neighbourhoods around eight anchors, both
  ends, 600,000 mixed values): no collision; equal to the exact half-to-even ten-place decimal of raw/2³²
  over 50,000 values; unchanged under `de-DE`.
- Economy scale: `Multiply(10^10, 10^8)` exactly 10¹⁸, ten `Add`s of 10¹⁷ reaching 10¹⁸,
  `Scale(999999999999999999, 1.0625) = 1062499999999999999` (an exact half to the even neighbour), and
  `Add(long.MaxValue, 1)`, `Multiply(4e9, 4e9)`, `Scale(long.MaxValue, 2)`, `Scale(long.MinValue, -1)` each
  throwing and naming the helper.
- Thread-count independence: the same 200,000-input `Sqrt`/`Log`/`Exp`/`Pow` fold gives `8491144244926520575`
  on one thread and on eight.
- Beyond the sizes we built for: `engine:fixed-math` at 1M/4M/16M products is 1.582/6.710/26.157 ms median
  (linear, maximum over median at most 1.34x) and `engine:dmath` at 100k/400k/1.6M calls is
  3.958/16.644/70.223 ms (linear, at most 1.81x); `econ bench engine --json` reports `allocatedBytes 0` for
  all three scenarios.
- Sixteen deliberate mutations, each killed by a named test: the tie-to-even in multiply, `Scale` and
  `Round`; `Sqrt`'s final rounding; `Exp`'s underflow shift; `Pow`'s 70-bit early-out; `DMath.Add`'s overflow
  check; one `Exp` table entry by one step; `Exp`'s eighth series term; multiply's range check loosened by
  one; divide's asymmetric range check made symmetric; the `long`-to-`Fixed64` range check; `ToString`'s last
  decimal place; `Exp`'s final rounding turned half-up; and `Log`'s answer by one step, which turned ten
  `Log` tests **and** the fingerprint row red - the *Done when* item "the fingerprint turns red on a one-step
  change", reproduced by someone else.
- Guardrails: the only owner-controlled file in the diff is the granted
  `src/Economicon.Core/PublicAPI.Unshipped.txt`; nothing under `scripts/`, `quality/`, `.claude/`,
  `.github/`; no goal.md edit; no `.verified.*` change; no `[Ignore]`, `[Explicit]`,
  `#pragma warning disable` or `SuppressMessage` added; no baseline line replaced; and the two load fixtures
  kept their full-size assertions in a `[Category("Slow")]` test when A37 shrank the fast ones.

**Its ten notes, and what was done with each.** None blocks (workflow doc, *Review once per goal*). None is a
*Done when* item unmet, so none became a task; none reaches the bar for the owner, so none was parked.

1. *`engine:dmath` kept the owner's provisional 6.9 ms where goal.md said agents tighten it from the spike;
   a loaded run measured 4.75 to 5.77 ms, less headroom than `fixed-math` has.* Agreed and already recorded as
   **A29**, with its reasoning: the four functions' cost moves with the arguments they are given (`Sqrt` alone
   spans 45% on the distribution, T15), and a budget tightened onto one generated set would fail the first
   time a later goal changed it. The owner may tighten it; nothing may loosen it. Follow-up, not a task.
2. *`engine:dmath` is the one new scenario with no `Produced`, so its accumulated sum appears in no report.*
   True, and a fair agent-visibility point. The fold is asserted by two tests of the scenario's own tick and
   by the fingerprint rows for all four functions, so nothing is unseen; the report line is the convenience
   A31 made optional. Follow-up.
3. *`econ bench testmod` prints `Unknown suite 'testmod'` while `benchmarks/baselines.jsonl` carries
   `testmod:pricing` and `testmod:workshop`.* Pre-existing: until the mod loader (M6) there is no route from
   the verb to a mod's assembly, which is why T18's proof runs the suite in process through a throwaway host
   (A2, A33). The review says so itself. Follow-up.
4. *`DMathAccuracyTests.AllowedUlps` floors the amplified term, so a pair amplified by 0.509 of a step is
   allowed 1 where `Pow`'s doc allows 1.509 - the test is stricter than the stated bound.* Agreed, and left
   as it is: a test stricter than the documented bound cannot pass a wrong answer, and loosening it is the one
   direction that would weaken a check. The pair it found (base raw 1358418958551528416, exponent raw
   4699457522) passes. Follow-up for the owner if a later goal wants the bound and the test to read alike.
5. *The floating-point ban is a 190-line hand-rolled reader in the test project rather than a compiler ban.*
   Exactly what T17's decision record says, with both alternatives priced and both needing the owner
   (`quality/BannedSymbols.Sim.txt`, or a Roslyn package). Named in the summary for the owner; the test is to
   be deleted when `m1-determinism-analyzers` lands, not left beside the analyzer.
6. *The new `engine:diag-load` baseline is for the 16-processor machine key, leaving the pre-existing
   32-processor entry unreachable from an agent run.* Recorded as **A35** and **A36**; nothing was replaced.
7. *`b6fa85e` was unpushed and had no CI run.* Pushed in this session; the pull request runs the whole matrix
   on a code tree that has not moved since `f7a0bef`, whose run was green on all four jobs.
8. *summary.md did not exist yet, so the `git grep` the *Done when* item asks for could not be checked.*
   Written in this session, with the grep and its one hit in it.
9. *`Fixed64.GetHashCode()` forwards to `long.GetHashCode()`, which .NET does not promise to keep stable
   across runtime versions.* True and worth knowing: nothing in the goal depends on it, and no simulation
   ordering may ever depend on a hash code (`.claude/rules/determinism.md`). Follow-up.
10. *Its scratch probe folder was left outside the repo.* Removed in this session after listing it and
    confirming it held only its own probe sources and build output.

**Disagreements:** none. Every note is either already recorded as an assumption, a follow-up listed in the
summary, or something this session did.

### Follow-ups from the review (not tasks)

- `engine:dmath` could carry a `Produced` line like `engine:fixed-math` does (note 2).
- `DMathAccuracyTests.AllowedUlps` could round its allowance the way `Pow`'s doc states it rather than
  flooring it (note 4).
- `Fixed64.GetHashCode()` could fold the raw bits itself, so a `Dictionary<Fixed64, …>` cannot change layout
  with a runtime version (note 9).
- The owner-level ban on `double`, `float` and `decimal` in simulation assemblies, which replaces T17's test,
  belongs to `m1-determinism-analyzers` (note 5).
