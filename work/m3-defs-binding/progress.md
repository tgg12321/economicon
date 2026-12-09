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

## 2026-12-09 - T2: every refusal named, the fuzz half, and the cross-machine constant

The reader built in T1 is now proved from the outside: one table of the texts it refuses with the reason for
each, a hundred thousand generated and mutated texts it must survive, and one number that pins what it reads
so that no machine can disagree about it. No production code changed - T2 found nothing in the reader to fix,
which is itself the result - so the task is four test files and a package reference.

**What changed.**
- `tests/Economicon.Core.Tests/NumberTextRefusalTests.cs`: the one table of refusals. Every reason the reader
  has, one case per reason, run through both parsers, plus `EveryReasonTheParserHas_HasARefusedTextInThisTable`,
  which fails if a reason is ever added to the reader with no text that reaches it. The range and point
  refusals moved here out of `NumberTextFixed64Tests` and `NumberTextWholeTests`, with their texts and
  comments, so that the completeness test can see the whole list in one place.
- `tests/Economicon.Core.Tests/ExactlyWhatTheTextNames.cs`: what a text names, worked out a second way - the
  grammar as a regular expression instead of as a scan, the value over `BigInteger` instead of over a doubled
  fraction. `NumberTextFixed64Tests`' own nearest-step reference moved here, so the three sweeps that need a
  second opinion share one.
- `tests/Economicon.Core.Tests/NumberTextConstantTests.cs`: the fixed text set, the fold and the constant,
  plus two slow-tier sweeps that check the whole set against `ExactlyWhatTheTextNames`.
- `tests/Economicon.Core.Tests/NumberTextFuzzTests.cs`: the CsCheck fuzz half.
- `tests/Economicon.Core.Tests/Economicon.Core.Tests.csproj`: `<PackageReference Include="CsCheck" />`. No new
  package - CsCheck is already the repo's property-test tool in `quality/Packages.props` (goal.md *Decisions
  already made*), and this is the first test project to use it. The reference carries no version, so central
  package management keeps setting it.

**The reasons a number is refused, against A2's grammar.** The grammar is: an optional minus sign, then a
whole part that is a single `0` or digits not starting with one, then at most one point with at least one
digit after it; a whole-number field takes no point; at most 256 digits. Each clause of that rule has a
refusal, and each refusal has a case in the table:

| Reason | A text refused for it | Which clause of the grammar |
|--------|-----------------------|-----------------------------|
| `Empty` | `` | there is a number at all |
| `SignWithoutDigits` | `-` | the sign is followed by digits |
| `UnexpectedCharacter` | ` 1`, `1 `, `+1`, `1-2`, `1,5`, `1'000`, `NaN`, `١` | only digits, one point and a leading minus |
| `MoreThanOnePoint` | `1.2.3` | at most one point |
| `NoDigitBeforeThePoint` | `.5` | the whole part is there |
| `NoDigitAfterThePoint` | `1.` | at least one digit after the point |
| `LeadingZero` | `01` | a whole part of several digits does not start with a zero |
| `ExponentNotAccepted` | `1e5`, and `1E5` under `tr-TR` | no power-of-ten shorthand |
| `PointInAWholeNumber` | `1.5`, `5.0` | a whole-number field takes no point |
| `TooManyDigits` | 257 digits | at most 256 digits |
| `OutOfRange` | `2147483648`, `-2147483649`, `2147483647.99999999999`, `-2147483648.0000000003`, `9223372036854775808`, `-9223372036854775809` | the nearest value is one the field's type holds |

That is every name in `NumberTextFault` but `None`, which is what a text that was read carries, and the
completeness test is what keeps the table and the enum equal from here on.

**The digit limit.** 256 digits, sign and point aside, chosen in T1's grammar decision record and enforced in
`Scan`. T2 adds the tests that it is a limit and not a guess: a text of exactly 256 digits is read
(`TryParseFixed64_AsManyDigitsAsTheLimitAllows_IsRead`: `0.` and 255 nines, whose nearest step is one
itself), 257 is refused naming `TooManyDigits`, and
`MaxDigits_AgainstTheHundredDigitsAContentFileMayHold_IsAtLeastThatMany` fails if the limit is ever lowered
below the hundred digits goal.md asks for. The number itself: a tie is at most 33 places long and ten places
already tell two steps apart, so nothing a correct file holds comes near 256, while 256 keeps the fraction's
limb buffer at 29 `uint`s on the stack and bounds what an untrusted file can ask the reader to work through.
The fuzz run below shows what the limit is for: with it removed, a 400-digit fraction asks for more limbs
than the buffer has.

**Evidence.**
- Fast gate: `GREEN in 16.0s` / `18.8s` / `34.0s` over three runs, tests (fast) `10.9s` / `10.8s` / `7.4s`.
- Full gate: `GREEN in 195.8s`, tests (all) `180.7s`.
- The refusal table bites. Three mutations of the reader at once - the exponent letter returning
  `UnexpectedCharacter`, the digit-limit check removed, the no-digit-after-the-point check removed - took
  seven of the table's 44 cases red (`"1."`, `"1e5"` and the 257-digit text through both parsers, and the
  Turkish-culture exponent case). The completeness test bites on its own: dropping the `1e5` case gave
  `Missing (1): < ExponentNotAccepted >`.
- The constant: `8699905869311167563`, over 100,038 texts, in `TryParse_OverTheFixedSetOfTexts_FoldsToTheConstantEveryMachineMustReach`
  (97 to 260 ms over the session's runs, depending on how busy the PC was; the slowest test in the fast tier). Seen failing first against a placeholder of zero: `Expected: 0
  / But was: 8699905869311167563`.
- The constant is right and not merely agreed with itself: `TryParseFixed64_OverTheFixedSetOfTexts_IsWhatBigIntegerSaysTheTextNames`
  (214 ms) and `TryParseWhole_OverTheFixedSetOfTexts_IsWhatBigIntegerSaysTheTextNames` (73 ms) read the same
  set the second way and agree on every one of the 100,038 texts, broken ones included.
- The fuzz: `TryParse_OverGeneratedAndMutatedTexts_EitherReadsTheTextOrRefusesItNamingTheReason`, `Passed
  100,000 iterations` in 1 s. Seen failing by removing the digit limit: `Set seed: "dP0MNd09JVJ1" or -e
  CsCheck_Seed=dP0MNd09JVJ1 to reproduce (14 shrinks, 97,566 skipped, 100,000 total)` - so a failure names the
  seed that reproduces it, and the shrinker gets to a small text.
- CI on the goal branch, the run that carries the constant (commit `605f057`,
  https://github.com/tgg12321/economicon/actions/runs/48319598362): `success`, all four jobs green -
  `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` (ARM64) and `native-aot`. Each of
  the three operating-system jobs runs the full gate, so each of them reached `8699905869311167563` from the
  same texts on a different operating system and processor. That is the criterion the constant exists for.
- The run that also carries the fuzz half (commit `cf8db2f`,
  https://github.com/tgg12321/economicon/actions/runs/48320267068): `check (windows-latest)`,
  `check (ubuntu-latest)` and `native-aot` green, so the hundred thousand fuzzed texts pass on two operating
  systems and the AOT build. Its macOS job was still waiting in the hosted queue when this entry was written,
  over an hour after the push - the queue was running the branch's four pushes one at a time. Nothing is
  waiting on it: the criterion is the constant, and the run above has all four jobs green with it.
- One later run on the branch, the docs-only commit `a7b2f19`
  (https://github.com/tgg12321/economicon/actions/runs/48322565391), went red on the Windows job alone, with
  Ubuntu, macOS and NativeAOT green. Neither failure is this goal's and neither reproduces: they are
  `ScratchFolderTests.Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` (Windows still holding
  `held.txt` when the folder is removed) and
  `ReleaseBuild_WithTheEngineRootGivenFromOutside_ShipsTheEngineBesideTheGame` (`git add --all` stopped after
  60 s), both in `Economicon.Quality.Tests` and both about the runner rather than the engine. The same tree of
  code was green on all four jobs one run earlier; locally the dispose test passes four times out of four and
  the release-build test passes, and the full gate here is green. The workflow already documents this class of
  failure ("Tests that spawn `dotnet build` can starve the next test host on a two-core hosted runner past
  vstest's default 90 s connection limit (four of six Windows runs on m1-determinism-analyzers)"), and
  `dbd9eae` raised the connection limit to 300 s for it; main's gate itself took 351 s on that runner. Left as
  a follow-up below rather than fixed here: it is main's code, not this goal's.
- Gate time. The fast tier gained exactly one test, measured between 97 and 260 ms over the session's runs,
  and 44 cases measured together at 44 ms; everything else T2 adds is in the slow tier. That is below this machine's run-to-run noise: the same
  fast tier of `Economicon.Core.Tests` ran in 2.56 / 1.59 / 1.76 s with T2's tests and 1.92 / 2.94 / 2.39 s
  with them filtered out, and the gate's build step swung from 14 s to 34 s between runs of the same tree
  while the owner's PC was busy. The full tier gained about 1.3 s (1 s of fuzz, 214 ms and 73 ms of sweeps).

**Notes for review.** T2 added none. The one note the gate lists,
`src/Economicon.Core/PublicAPI.Unshipped.txt : changed`, is T1's and has its reason in T1's entry above. The
refusal tests that moved out of two fixtures were written in T1 on this branch, so the guard scan - which
compares against where the branch left `main` - sees new files, not removed tests.

### Decision: what pins the reader against a machine disagreeing (T2, 2026-12-09)
**Options:**
- *A fold over a fixed text set, compared with a committed constant.* One number for the whole set. Every
  operating system, processor and framework version CI runs has to reach it, and a reader that reached a value
  through a `float`, a `double` or the current culture would not. Cheap: a tenth to a quarter of a second of parsing in the fast tier, no
  file and no clock, so the test runs the same everywhere and needs nothing committed but the number.
  Reports only that something differs, not which text - but the slow-tier sweeps against `BigInteger` and the
  fuzz half name the text when they run.
- *A golden file of every text and what it read.* Names the text that differs at once. But it is a committed
  file of 100,000 lines, and `.verified.*` files are the owner's to re-record (workflow doc, *Settings and
  test changes are yours*), so every intended change in the set would need him. It also has to be read from
  disk, which the acceptance criterion rules out ("the test needs no file or clock so it runs the same
  everywhere").
- *Comparing the JIT and NativeAOT builds' answers.* goal.md *Out* puts this outside the goal: the reader is
  integer-only, as `Fixed64` is, and cross-build checks belong to `m1-acceptance` and `m3-fingerprint`.
**Sources:** the fingerprint tests already in this repo, read in this session:
`tests/Economicon.Core.Tests/Fixed64FingerprintTests.cs:8-26` does exactly this for every `Fixed64` operation
and `DMath` function - "one fixed set of a million generated inputs, the outcome of each input folded into one
64-bit fingerprint, and that fingerprint compared with a constant. CI runs this on Windows x64, Linux x64 and
macOS ARM64" - down to the same fold, FNV-1a's 64-bit offset basis and prime (`14695981039346656037` and
`1099511628211`, its lines 23-26), and `RandomFingerprintTests` does it for the RNG. So this is the shape the
repo already uses for "the same answer on every machine", with the same two constants, and not a new idea.
The fold is integer multiplication and exclusive-or and nothing else, with no `GetHashCode` of a string or an
object, whose value differs per process.
**Chosen:** the fold and the constant, which is what the acceptance criterion asks for and what the repo
already does elsewhere. The fold takes each text's own characters as well as both parsers' outcomes, so a
generator that produced different characters somewhere - because it asked a culture, say - shows up as a
different constant rather than as a silent change in what was read. The set is 38 named edge texts (both ends
of both ranges and the first text outside each, `0.1`, the ties, the ties written to a hundred places, the
digit limit either side of itself, and a text for every refusal) and 100,000 generated ones, built a character
at a time rather than through any number's own `ToString`, with every seventh broken on purpose so the
refusals are folded in too. The constant was not pasted back from the failure: the same set is read a second
way by `ExactlyWhatTheTextNames` and the two agree on every text, so the fold is of the outcomes a correct
reader has to produce.

### Decision: how the fuzz half is generated and what it asserts (T2, 2026-12-09)
**Options:**
- *Random strings alone* (`Gen.String`). Finds a crash on a character nobody thought of, but almost never
  reaches a well-formed number, so the refusals a modder's typo actually hits - a stray point, a leading zero,
  a space inside the digits - go untested: a random 20-character string is refused on its first character.
- *Well-formed numbers alone, generated from the grammar.* Covers reading, but never the refusals, which is
  half of what an untrusted file needs.
- *Both, with mutation between them.* Well-formed numbers; well-formed numbers with one character added,
  replaced or cut; strings of the characters a number is nearly made of (the exponent letters, the signs, the
  separators other writings use, a space, an apostrophe); digit strings well past the limit; and strings of
  anything at all, weighted 4/4/3/2/1.
**Sources:**
- CsCheck 5.0.2's own API, read from its documentation XML in this session
  (`Check.Sample(gen, assert, writeLine, seed, iter, time, threads, print, logger)`, `Gen.Frequency`,
  `Gen.Char[from, to]`, `Gen.String[chars]`, the `Array` extension property).
- libFuzzer's documentation, https://llvm.org/docs/LibFuzzer.html, opened in this session (the Corpus,
  Running and Options sections read verbatim). On what to fuzz with: a corpus "should ideally be seeded with a
  varied collection of valid and invalid inputs for the code under test", and "the fuzzer generates random
  mutations based around the sample inputs in the current corpus"; without seeds it "will work without any
  initial seeds, but will be less efficient" where "the library under test accepts complex, structured
  inputs". Worth being exact about what it does *not* say: it does not compare mutating valid inputs against
  generating inputs from scratch, and it does not claim valid-only seeds beat a mix. What it does support is
  the mix - valid *and* invalid, mutated - which is what the five arms are. On a slow input: its `-timeout`
  flag, "If an input takes longer than this timeout, the process is treated as a failure case", which is why
  a text over the limit here fails the test rather than warning. Its default of 1200 s is a whole fuzzing
  process's budget, not a guide to one input, so the second below is this project's own number and not
  libFuzzer's.
- The measurement that settled the weights: with the digit limit removed, the run found the fault inside
  100,000 iterations and shrank it 14 times, having skipped 97,566 - the arms that reach long digit strings
  are what found it, and a run of random strings alone would have spent those iterations being refused on its
  first character.
**Chosen:** all five arms, one thread, 100,000 iterations. One thread so that the time one text took is the
time it took and not the time it waited, and so a seed replays the run it came from. What it asserts, beyond
not throwing and not running out of stack (which is the run completing at all): a text is read with no reason
or refused with one, never the other way round; one text takes under a second; and the outcome agrees with
the grammar read a second way as a regular expression - a text the pattern calls a number is read unless no
value of the field's type is near enough to hold it, and a text the pattern refuses is never read. That last
one is what turns the fuzz from a crash hunt into a check of the rule, and it is what caught the missing digit
limit.

**What I looked at, beyond the tests passing.** T2 adds no `econ` surface of its own - the reader is reached
through `econ content validate`, which is T6's - so what I looked at is the runs' own output: the fuzz's
`Passed 100,000 iterations`, the fold's `But was: 8699905869311167563` against the placeholder and its 260 ms,
the seed line and shrink count from the deliberate failure, the seven red cases from the three mutations of
the reader, and `Missing (1): < ExponentNotAccepted >` from the dropped case. The per-test durations came from
`dotnet test --logger "console;verbosity=detailed"`, which is how the fast and slow tiers were decided rather
than guessed.

**Follow-ups noticed (not tasks).**
- `ExactlyWhatTheTextNames` is the second opinion three sweeps now share. When T6 reports faults with a pack,
  file and line, the same regular expression is the natural reference for the grammar half of those errors;
  worth reusing rather than writing a third reading of the rule.
- The Windows gate on hosted runners is flaky in two pre-existing tests, both about the runner and not the
  engine: a folder still locked by Windows when `ScratchFolder.Dispose` removes it, and a 60 s timeout on
  `git add --all` inside `ReleaseBuild_WithTheEngineRootGivenFromOutside_ShipsTheEngineBesideTheGame`. Neither
  is this goal's code and neither reproduces locally, but both will keep turning the branch's Windows job red
  at random, which is the goal's *Gates* item. Worth a retry or a longer timeout in those two tests - main's
  code, so a change the owner's own branch should carry rather than this one.
- The fuzz half asserts the outcome agrees with the grammar, but not the exact value an accepted text reads
  as - that is the fixed set's slow-tier sweeps, which are 100,038 texts rather than generated ones. A fuzz
  arm that also checked the value over `BigInteger` would be stronger; it was left out because 100,000
  `BigInteger` divisions over 400-digit numbers is minutes, not the 1 s the run takes now.
