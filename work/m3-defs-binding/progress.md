# Progress

## 2026-12-09 - Planned 9 tasks

Planned `work/m3-defs-binding/plan.json` from goal.md: 10 outcomes, copied verbatim from *Done when*, and
nine tasks.

**Why nine rather than the six to eight the planning skill asks for.** goal.md *Approach* names eight steps,
and two of them hold two deliverables each that no single session finishes: step 6 carries both the five
stage-(b) fault kinds with the stage pipeline and the boundary errors with the binder's limits, and step 8
carries both TestMod's def type and the `content-read` scenario with its baseline. Splitting those along the
line the work already falls on (T6/T7 and T8/T9) keeps every task inside five acceptance criteria and keeps
each one a vertical slice: the stage pipeline is useless without the errors that flow through it, and the
limits belong with the fuzz tests that prove them. goal.md *Risks* ("Context size") also asks for the spikes
and their implementations as separate tasks, which is why T3 stands apart from T4.

**What is blocked and why.** The empty `Economicon.Content` project is already on `main`, so the registry is
not blocked: T1 to T4 (the number parser, its fuzz and cross-machine constant, the binding spike, the registry
with the sample def types and files) can all run now. `m3-content-packs` is not on `main` - its folder holds
only goal.md - so T5 to T9 are marked `blocked_by` "waits on `m3-content-packs` reaching main", which goal.md
says is not an owner question. The orchestrating session restarts the autopilot when it lands; each of those
tasks merges `origin/main` first.

**Risks planned first.** The two risks that could change the shape of the work are proved before anything
stands on them: exact rounding over long digit strings and its cost on the `content-read` shape is T1's first
acceptance criterion (a measured number, so a method that would sink the 300 ms budget is caught before the
parser ships), and positions through System.Text.Json's source generation is T3, a spike of its own, before
the registry's public surface is fixed in T4. T3's notes carry the one escape to the owner: if no way of using
System.Text.Json's source generation keeps every position, a binder generator of our own departs from the
design (goal.md *Rejected*, *Owner decides*), so that becomes a parked question and T4 to T9 wait on it.

**Owner files the tasks expect to change.** `src/Economicon.Core/PublicAPI.Unshipped.txt` (T1, the parser if
it is public), `src/Economicon.Content/PublicAPI.Unshipped.txt` (T4, the registry and the types the loader
returns; T5 and T6 for the bound-def and error types), and `src/**/PublicAPI.*.txt` in T9 for anything the
benchmark scenario needs - all granted by goal.md *Owner files this goal may change*, each with a one-line
reason here when it happens. `Economicon.slnx` is not a protected path, so T4 adding the `samples/` project
needs nobody. No task needs a process file.

**Assumption recorded at planning time.** A1 in questions.md: the exact decimal parser lives in
`Economicon.Core` beside `Fixed64`, which is goal.md's own default under *Agents decide* and the only choice
that lets T1 and T2 start before anything reaches `main`. Every other open choice goal.md leaves to agents
(the number grammar, the def file layout and reserved names, the limits, the fault-kind names, how the verb is
handed non-engine def types) is decided inside the task that needs it, with its decision record here.

## 2026-12-09 - T1: reading decimal text into `Fixed64` and `long` exactly

`NumberText.TryParseFixed64` and `NumberText.TryParseWhole` in `Economicon.Core`, with `NumberTextFault` for
the reason a text is refused. The whole part accumulates in a `ulong`; the fraction is doubled limb by limb so
that each carry out is the next binary place; the nearest step with an exact half to the even one comes from
the place past the 32nd plus whether anything is left past it. No `float`, `double`, `decimal` or
`System.Math` anywhere in it.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 10.7s` (build 3.5s, tests (fast) 6.0s,
guard scan 0.6s). All 58 `NumberText` tests pass in Release, slow tier included (`dotnet test
tests/Economicon.Core.Tests --filter "FullyQualifiedName~NumberText" -c Release`: `Passed! - Failed: 0,
Passed: 58`). The tests that carry the acceptance criteria:

- `TryParseFixed64_ADecimalText_IsTheNearestStepWithAnExactHalfToTheEvenOne`: `0.1` is raw 429,496,730 and no
  error; the four ties (1/2^33, 3/2^33, 201/2^33, 203/2^33, each written as its exact 33-place decimal) go to
  the even step in both signs, two with the lower neighbour even and two with the upper.
- `TryParseFixed64_ATieWrittenToAHundredPlaces_IsStillTheEvenStep` and
  `TryParseFixed64_AHundredPlacesWhoseOnlyDigitPastTheTieIsTheLast_IsTheStepAboveTheTie`: a hundred digits
  read exactly, and the second is the sticky case the goal names - the only nonzero digit past the halfway
  point is the hundredth, and the value goes to the step above rather than to the even one.
- `TryParseFixed64_TextWhoseNearestStepIsOutsideTheRange_IsOutOfRange`: the first whole number past each end,
  and two texts inside the range whose *nearest step* is not (`2147483647.99999999999` rounds up past the
  highest step, `-2147483648.0000000003` rounds down past the lowest).
- `TryParseFixed64_OverTheGeneratedTexts_IsTheExactValueRoundedToTheNearestStep`: 5,000 generated texts of
  both signs, one to ten whole digits and none to forty places, each compared with a `BigInteger` reference
  that works the exact value out as one division and rounds it half-to-even itself - it shares no code with
  the parser, and it also says when there is no step to arrive at.
- `TryParseFixed64_TheTextOfAnEdgeValue_IsThatValueAgain` (fast) over `Fixed64Reference.Raws`, which holds
  `MinValue`, `MaxValue` and the smallest step, and
  `TryParseFixed64_TheTextOfAHundredThousandValues_IsEveryOneOfThoseValuesAgain` (slow) over 100,000 generated
  values plus those edges, under the invariant, `en-US`, `de-DE` and `tr-TR` cultures.
- `TryParseWhole_ADecimalText_IsThatWholeNumber` accepts `long.MinValue` and `long.MaxValue`;
  `TryParseWhole_TextOutsideTheRange_IsOutOfRange` refuses one past each;
  `TryParseWhole_TextWithAPoint_IsAPointInAWholeNumber` refuses `1.5` and `5.0`.
- `NumberTextAllocationTests`: reading a step and reading a count both allocate zero bytes after warm-up, the
  refusal path included.

`git grep -nE "\b(float|double|decimal|Single|Double|Decimal|Math|MathF)\b" -- src/Economicon.Core/NumberText.cs
src/Economicon.Core/NumberTextFault.cs | grep -vE ":[0-9]+: *(//|///)"` gives no line: every hit in the two
files is the word "decimal" in prose or the local `doubled`.

**Note for review.** `src/Economicon.Core/PublicAPI.Unshipped.txt` changed: it declares `NumberText`,
`NumberText.MaxDigits`, the two `TryParse` methods and `NumberTextFault` with its members. The parser has to
be public because the binder that calls it lives in `Economicon.Content`, another assembly, and because a game
or a mod reading a `Fixed64` wants the same inverse of its `ToString` (goal.md *Owner files this goal may
change* grants `src/**/PublicAPI.*.txt`).

**Gate time.** Fast gate before this task: `GREEN in 11.0s`, tests (fast) 7.1s. After, over three runs:
`GREEN in 10.7s / 10.6s / 11.4s`, tests (fast) 6.0s / 6.0s / 6.6s. No measurable change; the 100,000-value
round trips are in the slow tier for that reason (four cultures over a hundred thousand values each was about
1.3 s of the fast gate between two TDD steps, and what the fast tier needs of the trip - that it is exact, and
under the invariant culture - the edge cases and the 5,000 generated texts already carry).

### Decision: how decimal text becomes an exact Q32.32 step (T1, 2026-12-09)
**Options:**
- *Exact scaling with wide integers.* Form the digits as one integer `D` and the scale as `10^k`, shift `D`
  left by the 32 places wanted, divide once, and round from the remainder: below half down, above half up,
  exactly half to the even quotient. Rick Regan sets it out this way for `double` ("if r is less than half the
  denominator, we round q down; if r is more than half the denominator, we round q up; if r equals half the
  denominator, we round q down if q is even, and round q up if q is odd"), and it is what .NET itself does on
  its slow path: `NumberToFloatingPointBitsSlow` accumulates the digits into a `BigInteger`, builds
  `BigInteger.Pow10(fractionalDenominatorExponent, ...)` as the denominator, calls `BigInteger.DivRem`, and
  decides with `ShouldRoundUp` - `return roundBit && (hasTailBits || lsbBit);` over
  `hasZeroTail = !number.HasNonZeroTail && fractionalRemainder.IsZero();`. Needs an integer as wide as the
  input: for a hundred digits the numerator and the denominator are both hundred-digit numbers, and .NET pays
  for that with a `BigInteger` whose `MultiplyPow10` rescales the whole growing number per 19-digit block, so
  the cost is superlinear in the digit count. In this repo it would mean `System.Numerics.BigInteger` (heap
  allocation per number, against a 300 ms read of 200,000 numbers) or a wide-integer buffer of our own.
- *Repeated doubling of the decimal fraction.* Keep the fraction as its decimal digits and double it over and
  over: each doubling carries at most one out of the digits, and that carry is the next binary place, because
  "The product 2F is the sum of [the bit] and a proper fraction. If 2F >= 1 then [the bit] = 1. Otherwise
  [the bit] = 0" (UAF CS 301, *Conversion of Fractions*), and "After [the first bit] is determined, the
  process may be repeated on the resulting proper fraction to determine the other bits." Thirty-three
  doublings give the 32 places of a Q32.32 fraction plus the place that decides the rounding, and whatever is
  left in the digits afterwards is exactly the "anything past the halfway point" the tie rule needs. The work
  is 33 passes over the digits, linear in the digit count, with the digits held in nine-digit limbs in a
  fixed-size `Span<uint>` on the stack: no allocation, one path for every length, and the digit limit bounds
  it outright.
**Sources:**
- Rick Regan, *Correct Decimal To Floating-Point Using Big Integers*, Exploring Binary, 3 August 2011:
  https://www.exploringbinary.com/correct-decimal-to-floating-point-using-big-integers/
- dotnet/runtime, `src/libraries/System.Private.CoreLib/src/System/Number.NumberToFloatingPointBits.cs`
  (`main`), read in full: the 19-digit fast-path gate, `NumberToFloatingPointBitsSlow`,
  `AccumulateDecimalDigitsIntoBigInteger`, `ShouldRoundUp`, `RightShiftWithRounding`:
  https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Number.NumberToFloatingPointBits.cs
- University of Alaska Fairbanks, CS 301 course notes, *Conversion of Fractions*:
  https://www.cs.uaf.edu/2004/fall/cs301/notes/notes/node27.html
- Daniel Lemire, *Fast float parsing in practice*, 10 March 2020, for why production parsers keep an exact
  path at all ("we can attempt to compute the answer, optimistically using a fast algorithm, and fall back on
  something else (like the standard library) as needed"; a fast-only parser "can be off by one ULP"):
  https://lemire.me/blog/2020/03/10/fast-float-parsing-in-practice/
**Chosen:** repeated doubling, with .NET's rounding rule on top of it. The two agree on every answer - both
are exact, and the rule `roundBit && (hasTailBits || lsbBit)` is the same decision whether the tail comes from
a division's remainder or from digits left in the limbs - so the choice is about cost and shape, and doubling
wins on both of this project's constraints: it allocates nothing (an allocation test proves it), it is linear
rather than superlinear in the digit count, and it is one path for a two-digit price and for a 256-digit
attack alike, so there is no fast/slow split to get wrong. Measured on the owner's PC (Ryzen 9 9950X3D,
Release, the machine busy with other lanes), 200,000 numbers of the `content-read` shape read in 27.7, 27.8
and 28.8 ms - under a tenth of the 300 ms the whole read has, so the exactness is not what will threaten the
budget. The alternative was rejected on the `BigInteger` allocation per number, which that budget cannot
carry, and on its own package-free replacement being more code than the doubling loop.

### Decision: the number grammar, the digit limit and where the parser lives (T1, 2026-12-09)
**Options:** JSON's number grammar as written (exponent forms accepted, evaluated exactly); JSON's grammar
with exponents refused by name; a looser grammar accepting a leading `+`, leading zeros and a trailing point.
**Sources:** the grammar itself is RFC 8259 section 6, which `System.Text.Json` already enforces on the token
before the tree hands the text on; the measurement above; no outside source settles what a content file should
accept, so the choice is argued from this repo's constraints.
**Chosen:** JSON's grammar without the exponent form, which is recorded as assumption A2 in questions.md with
what it costs to change. An exponent would have to be evaluated exactly to keep the rounding ours, which means
shifting a digit string by up to a few hundred places and so interacts with the digit limit for a form no
hand-written content file needs; refusing it by name costs a modder one clear message. A whole-number field
takes no point at all, so `5.0` in a count is refused rather than silently accepted, which keeps one rule
("a count is digits") instead of two. The digit limit is `NumberText.MaxDigits`, 256 digits, sign and point
aside: the goal asks for at least 100, a tie is at most 33 places long and ten places already tell two steps
apart, so nothing a correct file holds comes near it, while 256 keeps the fraction's limb buffer at 29 `uint`s
on the stack and bounds what an untrusted file can ask the parser to work through. T2 adds the test that names
the limit in its rejection. The parser is public, in `Economicon.Core` beside `Fixed64` (assumption A1):
`Economicon.Content`'s binder is another assembly and has to reach it, and a game or a mod reading a
`Fixed64` wants the same inverse of its `ToString`.

**Followed up later.** Nothing new found. The task adds no `econ` surface of its own: the parser is reached
through `econ content validate`, which is T6's, so what I looked at beyond the tests is the Release run's own
output - the 200,000-number timing above, printed by the load test - and the `BigInteger` reference sweep,
which is the one check that does not take the parser's word for the answer.
