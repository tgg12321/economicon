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

**Follow-ups noticed (not tasks)**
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
