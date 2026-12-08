# Questions for the owner

## A1 (plan, 2026-12-08): Proof that needs your PC or the build server is recorded output, not a test
**Question:** Several *Done when* items cannot be proven by a test in the suite: the speed numbers and the
committed baselines on the owner's PC, the gate in `../tradegame-game`, and CI green on the goal branch.
What counts as proof?
**Options:** (a) Run the command and record its output, the machine and the CI run link in progress.md
(T1, T6, T15, T19, T20), as both M0 goals and `m1-measurement` did (its A2). (b) Tests that reach into the
sibling repo, call GitHub or assert a real time: they fail on CI runners and for anyone without that
checkout, and the epic says CI never judges a time on a shared runner.
**Chosen:** (a). The owner can repeat each step from goal.md, *How the owner will check it*.
**To change it later:** Nothing to redo.

## A2 (plan, 2026-12-08): Research prototypes keep their notes and numbers; the throwaway code is not kept
**Question:** goal.md asks for each research spike and its implementation as separate tasks. What does a
spike leave in the repo?
**Options:** (a) Its decision record and measurements in progress.md; the prototype is throwaway code under
git-ignored `tmp/t<n>/` and is not committed, as in M0 and `m1-measurement` (their A3). (b) Commit the
prototypes: code nobody asked for, kept green from then on, and replaced within a task or two by the real
type's own tests.
**Chosen:** (a), for T1 and for any prototype T10 to T14 needs while choosing a method.
**To change it later:** Nothing to redo; a prototype can be rebuilt from its record.

## A3 (plan, 2026-12-08): The same-bits check keeps one fingerprint per operation, so a new one adds a row
**Question:** goal.md asks for one fingerprint over every operation and function, compared with a constant in
the test. The test lands after the first two rounded operations and then grows with each function. One
constant over everything would have to be changed by every later task, which is re-recording an expectation.
**Options:** (a) One fingerprint per operation, each with its own constant, over the same generated input
set: a later function adds a row and changes no existing expectation, and a failure names the operation that
moved. (b) One constant over all operations: smaller, but every task from T7 on rewrites it, and a failure
says only that something moved.
**Chosen:** (a), in T5, extended by T7 to T14. The goal's wording is met: every operation and function is run
over the same fixed set of at least 1,000,000 inputs and its result bits are folded into a fingerprint
compared with a constant in the test.
**To change it later:** The rows would be folded into one constant computed once; the input generation and
the test's shape stay.

## A4 (plan, 2026-12-08): The very precise comparison the math functions are checked against does not ship
**Question:** goal.md asks the accuracy tests to use a reference more precise than `Fixed64` and not
`double`. `BigInteger` and `System.Math` are banned in simulation assemblies. Where does the reference live?
**Options:** (a) In the test project, which sets no determinism tier, so `BigInteger`, `System.Math` and
`double` are all allowed there; the ban stays on `Fixed64`, `DMath` and the money helpers, which T17's test
also proves. (b) In `Economicon.Core` beside `DMath`: it would have to be integer-only and would ship in the
engine for nobody's use.
**Chosen:** (a), in T10.
**To change it later:** Moving the reference into a shipping assembly would mean rewriting it integer-only.

## A5 (plan, 2026-12-08): A number too big to hold stops the run, naming what was being done
**Question:** goal.md's default is `OverflowException`, with `DivideByZeroException` and
`ArgumentOutOfRangeException` where they fit, and the message naming the operation. How is the failure
produced, so that Debug and Release behave the same?
**Options:** (a) Each operation checks its own result and throws explicitly, so one implementation serves
both builds and the message can name the operation. (b) Rely on `checked` arithmetic: the message is the
runtime's and names nothing, and the project-wide setting that would make it the default lives in
`quality/Economicon.props`, which this goal does not grant.
**Chosen:** (a), from T2 on.
**To change it later:** The checks stay even if the project-wide setting is ever turned on; that setting is a
follow-up for the owner with its measured cost (goal.md *Out*).

## A6 (plan, 2026-12-08): Each new scenario's baseline is recorded once, at the end, so none is re-recorded
**Question:** Two engine scenarios and the mod's are added while the implementation is still changing. When
is each baseline recorded?
**Options:** (a) Once, in T19, after every function is final: `econ bench --record` writes a baseline only
where none exists and refuses an existing entry, so a first record needs nobody and a second would need the
owner. (b) Record early and re-record at the end: re-recording a baseline is the owner's decision.
**Chosen:** (a). T6 and T15 report their measured numbers in progress.md; T19 commits the baselines.
**To change it later:** Nothing to redo.

## A7 (plan, 2026-12-08): Until its baseline exists, the speed check reports a scenario as missing one
**Question:** A scenario with no baseline for this machine makes `econ bench` report it as missing one and
exit 1 while still printing its numbers. T6 and T15 add scenarios; T19 records the baselines. Is that
acceptable in between?
**Options:** (a) Yes: the gate (`scripts/check.ps1`) does not run the verb, the numbers each task needs are
printed either way, and it is the behaviour `m1-measurement` built on purpose. (b) Record a baseline with
each scenario as it lands, which is (b) of A6 and means re-recording later.
**Chosen:** (a). T6 and T15 check that the tests which run a real `econ` (`PassBaselinesTests`,
`BenchPassTests`) still pass with the new scenarios in the suite.
**To change it later:** Nothing to redo.

## A8 (T2, 2026-12-08): The number keeps its bits under short, familiar names
**Question:** goal.md names the constants and says the raw bits must come in and out "through named members",
and leaves public member names beyond the ones it lists to agents. Which names?
**Options:** (a) `Raw` for the bits out and `FromRaw` for the bits in, and `Epsilon` for the smallest step,
beside `Zero`, `One`, `MinValue` and `MaxValue` as goal.md names them. `Epsilon` is the name .NET already uses
on `double` and `float` for the smallest step, so nobody has to learn a new word, and here it is literally
exact (2⁻³², not a denormal). (b) `Bits`/`FromBits`, which reads as a bit pattern rather than a count of
steps, and `SmallestStep`, longer at every call site for nothing.
**Chosen:** (a). The conversion in from `int` is implicit (every `int` fits, so it cannot fail) and the one
from `long` is explicit (it can throw), which is the rule the .NET numeric types follow themselves.
**To change it later:** A rename of public members, so every caller and `PublicAPI.Unshipped.txt` change with
it. Cheap while nothing outside the engine uses the type; the declared public API is what makes it visible.

## A9 (T2, 2026-12-08): The number is split across files by what each file does
**Question:** goal.md leaves file layout to agents, and the guard fails any source file over 400 lines, so the
type cannot grow into one file as multiply, divide, the named conversions out and formatting land.
**Options:** (a) One partial struct split by responsibility: `Fixed64.cs` (the bits, the constants, equality
and ordering), `Fixed64.Conversions.cs` (in from `int` and `long`), `Fixed64.Arithmetic.cs` (add, subtract,
negate and the shared overflow throw). Later tasks add `Fixed64.Multiply.cs` and the rest beside them without
touching what is there. (b) One file until it nears the limit, then split under pressure: the split would then
be driven by line count rather than by what belongs together, and every later task would move code.
**Chosen:** (a). 55, 36 and 63 lines so far.
**To change it later:** Moving members between files of the same type; no caller sees it.

## A10 (T5, 2026-12-08): The same-bits check draws its million inputs from a counter, in four shapes
**Question:** goal.md leaves how the fingerprint inputs are generated to agents, and asks for the edges,
values around zero and one, and a spread over the whole range, from a seed written in the test. Which
generator, and which spread?
**Options:** (a) SplitMix64 over a plain counter - the golden-ratio stride times the counter, then its two
mixing rounds, so the counter-th word is the counter-th word of Vigna's reference generator from a zero seed,
and nothing but `ulong` multiply, xor and shift is used. Four words an input, each half of a pair shaped into
one of four shapes: an edge from a table of sixteen written out in the test, a fraction below 2⁻¹⁵, a value
within 2⁻¹⁷ of one, or a magnitude drawn log-uniformly over the whole range. No state is carried between
inputs, so one input can be reproduced without replaying the ones before it, and the log-uniform shape
reaches every power of two instead of crowding the largest. (b) A linear congruential or xorshift stream,
which carries state and whose i-th value cannot be had without running the first i. (c) Raw bits uniformly
over the whole word: a spread, but measured on this set every one of the million multiplies overflows and
not one value lands near zero or near one, so the multiply row would fingerprint the failure path and
nothing else. `System.Random` is out either way: its sequence is not promised to stay the same between
runtimes.
**Chosen:** (a). A second test checks the set is what that claims - every edge appears, values around zero
and around one appear, and all 64 powers of two are reached - so the fingerprints cannot pass over a set
that quietly collapsed.
**To change it later:** Every fingerprint constant would be recomputed once and the rows replaced together.
Nothing outside this test depends on the inputs.

## A11 (T5, 2026-12-08): The check folds what each input did, not only the number that came out
**Question:** Between 2% and 56% of the million inputs make an operation throw, depending on the operation.
What does the fingerprint record for an input that has no result?
**Options:** (a) Two words an input: which of the three outcomes it was (a value, an overflow, a division by
zero) and then its bits, zero where there is none. Which exception came out is part of what every machine has
to agree on, and keeping the kind in its own word means a result that happens to equal a marker cannot pass
for a throw. (b) One word, a reserved sentinel for a throw: shorter, but any raw value is a legal result, so
the sentinel is also a legal result and a change from throwing to returning exactly that value would pass.
(c) Leave the throwing inputs out: the failures are then fingerprinted on no machine, and the edges goal.md
asks for are exactly the inputs that throw.
**Chosen:** (a). The cost is one extra multiply an input, under a tenth of the row's time.
**To change it later:** Every fingerprint constant would be recomputed once.

## A12 (T6, 2026-12-08): The speed check's numbers come from a counter, each paired with the one before it
**Question:** `engine:fixed-math`'s tick multiplies and adds a million pairs of `Fixed64` values. Where do
the operands come from, so that the tick measures the arithmetic rather than their generation, and so that a
pass whose ticks accumulate stays inside the range?
**Options:** All four timed in one throwaway probe under git-ignored `tmp/t6/`, 25 passes of 1,000,000 after
5 warm-up passes, Release, `TieredCompilation` false, owner's PC (progress.md, T6). (a) Two slices of one
step of the MMIX 64-bit LCG, the shape T1 and T3 timed: 1.380 ms, the fastest, and unusable here - the right
operand is the left's own high bits, so every product of a negative left is a large one and the sum drifts by
about -2⁵⁵ a tick, leaving the range within a few hundred ticks of one pass. T1 and T3 reset their accumulator
each pass of a million and never met it. (b) Two steps of one stream: 1.613 ms for `Fixed64` against 1.533 ms
for the same loop on plain wrapping `long`, because a 64-bit multiply is about 3 cycles of latency and each
step waits for the one before it - the generator, not `Fixed64`, is what the tick would measure, and the
report would read as 5% over plain `long` instead of the true 1.7x. (c) Two parallel streams, a state each:
1.624 ms; the latency is hidden but both multiplies want the same port as the product's own widening
multiply. (d) One stream, the right operand taken from the step before: 1.338 ms against 0.776 ms on plain
`long`, one step an iteration, the shortest dependency chain of the four, and the two operands from different
states so they are uncorrelated.
**Chosen:** (d). The drift is gone - the first tick's mean product sits 0.08 of a standard deviation from
zero, so the pass's sum is a random walk of 1.8e14 x sqrt(ticks) and would need about 2.5e9 ticks of one pass
to reach the range's end - and the plain-`long` row reproduces T1's 0.770 ms, so this scenario's numbers can
be read beside T1's and T3's tables.
**To change it later:** Eleven lines of `FixedMathLoad.RunTick`, and the three recorded sums in
`FixedMathLoadTests` and `EngineSuiteTests` recomputed once. No baseline exists yet (A6), so nothing recorded
would be re-recorded.

## A13 (T6, 2026-12-08): The speed limit for a million sums a tick is pulled in to what the PC measured
**Question:** goal.md *Performance* gives `engine:fixed-math` a provisional median of 6.9 ms and lets an
agent tighten it from a measurement, never loosen it. `TickBudget` needs three numbers; the goal states one.
What are the three?
**Options:** Measured by `econ bench engine` in Release on the owner's PC: medians 1.322 to 1.341 ms over
four runs, 99th percentiles to 1.385 ms quiet and 2.091 to 2.607 ms with the machine busy, slowest tick
1.692 ms quiet. (a) Leave all three at 6.9 ms: 4.2x the measurement, so a regression of 300% passes.
(b) Median 2.5 ms (1.9x the slowest median measured), `Percentile99` 3.5 ms (2.5x the worst quiet
measurement, above every loaded run seen), `Maximum` 6.9 ms - the frame at 144 fps, so a hitch is a tick of a
million products that cost a whole frame. (c) All three near the quiet measurement, e.g. 1.6 / 2.0 / 2.5 ms:
the owner games on this PC while agents work, and the loaded runs above already pass through 2.0 ms.
**Chosen:** (b). It fails long before a slowdown would reach a player and does not fail on the owner's own
game beside a run. `diag-load`'s budget has the same shape (median, 2x, 10x) but is the owner's own M0
number; this one is measured.
**To change it later:** Three numbers in `EngineSuite.FixedMathBudget` and the same three in
`EngineSuiteTests`. Loosening any of them is the owner's decision, so a budget that proves too tight comes
back to him as a question rather than being widened.

## A14 (T7, 2026-12-08): Each function is written twice, once per kind of number, not once for both
**Question:** `Abs`, `Sign`, `Min`, `Max` and `Clamp` are asked for both `long` and `Fixed64`. One generic
method over `System.Numerics.INumber<T>` would serve both. Two overloads each, or one generic?
**Options:** (a) Two concrete overloads a function, ten methods: every call resolves at compile time, the
message a failure carries can name the kind of number the caller used (`DMath Abs of long`, `DMath Abs of
Fixed64`), and nothing depends on the shared interface tables the runtime grows for generic calls - the same
tables that make an exact allocation count unreliable (`src/Economicon.Testing/Allocation.cs:66`). (b) One
generic method a function: five methods instead of ten, but `Fixed64` would have to implement
`System.Numerics.INumber<T>`, which inherits 23 interfaces and declares 83 members across them (read by
reflection this session) - among them `Parse`, `TryParse`, `TryFormat` and the float conversions goal.md puts
*Out* - the failure message could not name the kind without reflection, and generic math over an interface
needs the JIT or the AOT compiler to specialise each instantiation before the call costs nothing.
**Chosen:** (a). Ten small methods, five of which are one line, against a dependency on numeric interfaces
`Fixed64` does not implement and this goal is not building.
**To change it later:** `Fixed64` would implement the numeric interfaces and the ten methods would collapse
to five, with the failure messages losing the kind of number. Callers would not change.

## A15 (T7, 2026-12-08): Asking to keep a number between limits that cross each other stops the run
**Question:** `Clamp` with a minimum above its maximum has no answer. goal.md requires it to throw naming the
operation and leaves the exception type to agents (default `OverflowException`, with
`ArgumentOutOfRangeException` where it fits). Which, and what does the check look like?
**Options:** (a) `ArgumentOutOfRangeException` on `minimum`, with a message naming the function and the kind
of number: the bounds are arguments, one of them is outside the values that are valid for it, and the type
says that to a modder's debugger without reading the message. (b) `OverflowException`: the goal's default, but
nothing overflowed. (c) `ArgumentException`, which is what `System.Math.Clamp` throws: correct but less
specific, and the goal names the derived type. The check is `minimum > maximum`, a comparison and not a
difference: bounds a whole range apart would overflow a subtraction and let the call through.
**Chosen:** (a), with the comparison. `Clamp_WithTheBoundsTheWholeRangeApart_ThrowsRatherThanOverflowingItsOwnCheck`
is the test for the comparison, and a probe that replaced it with a difference turned it red.
**To change it later:** Two throw sites and the four tests that assert the type and the message.

## A16 (T7, 2026-12-08): The same-bits check gets a third stream of numbers, for the one function that takes three
**Question:** The same-bits check folds one fingerprint per operation over a fixed set of a million generated
pairs (A10). `Clamp` takes three numbers, not two. Where does the third come from, without disturbing the
pairs the fifteen constants already recorded are taken over?
**Options:** (a) A stream of its own, drawn from counter words the pairs do not use (the pairs use 0 to
3,999,999; the bounds start at 4,000,000) and shaped by the same four shapes: every pair stays bit for bit as
it was, so no recorded constant moves, and a bound is as likely to be an edge or a value near one as either
side of a pair. Measured over it, 49.8% of the million inputs cross the bounds, 16.6% are clamped up to the
minimum, 16.7% down to the maximum and 16.9% left alone, so the row folds all four outcomes.
(b) Widen the generated input from a pair to a triple: the counter words would shift and all fifteen
constants would have to be recomputed, which is re-recording expectations A3 exists to avoid.
(c) Derive the third from the pair (the left value again, say): no new stream, but then the three arguments
are not independent and the row reaches only two of the four outcomes.
**Chosen:** (a). `GeneratedBounds_AreTheSameSpreadAsThePairs` holds the new stream to the check the pairs get
(every edge reached, 347,792 bounds around zero, 344,877 around one, all 64 powers of two), and
`GeneratedInputs_ForTheDMathFunctions_ReachEveryOutcomeTheyGive` holds the row to all four outcomes.
**To change it later:** Only the two `Clamp` constants are taken over the new stream; changing it recomputes
those two and nothing else.

## A17 (T7, 2026-12-08): The basic functions are left for the compiler to decide about, unlike the sums
**Question:** Every `Fixed64` operator carries `[MethodImpl(AggressiveInlining)]`, because the JIT declined
its body and the call cost more than the arithmetic (T1, T3, T4 - a million multiply-and-adds went from
4.998 ms to 1.419 ms). Should these ten functions carry it too?
**Options:** (a) Leave it off until a measurement asks for it. Each body is a comparison and a select, well
inside the budget the JIT inlines at by default, and the throw sites are separate methods so the hot path
stays small. Adding the attribute with no number behind it is the micro-optimisation
`.claude/rules/performance.md` asks not to make. (b) Add it to all ten now, by analogy with the operators:
the operators' bodies are 128-bit multiplies and divides with rounding, nothing like these, so the analogy
is the only evidence there would be.
**Chosen:** (a). Nothing the goal plans measures these ten: `engine:dmath` (T15) times 25,000 calls each of
`Sqrt`, `Exp`, `Log` and `Pow`, whose bodies are nothing like a comparison and a select. So no number is
coming, and the attribute stays off until a caller gives a reason for one.
**To change it later:** One attribute a method. The number would have to come from a scenario written for
these functions - either the mod's own scenario in T18, which already uses one of them, or a new one - and
would go in progress.md beside the attribute, as T3's and T4's did.

## A18 (T8, 2026-12-08): A price becomes a whole count only by asking for it, never by accident
**Question:** goal.md asks that converting out to a `long` happen "only through named calls". The four calls
could sit on `DMath`, on `Fixed64`, or on both, and a conversion operator could sit beside them. Which?
**Options:** (a) The four on `DMath` alone (`Floor`, `Ceiling`, `Round`, `Truncate`), no conversion operator
in either direction out, and two reflection tests that fail the moment one is written: one way out, one
rounding rule a caller has to name. plan.json's T8 note asks for `DMath` unless there is a reason not to, and
`DMath` is where goal.md lists them. (b) The same four as members on `Fixed64` as well: a second spelling of
the same four results for callers to disagree over in review, with nothing a mod could not already reach.
(c) An `explicit operator long`: the compiler would apply it wherever a `long` is wanted, so a cast written
for its width would silently pick a rounding rule - exactly the accident this goal exists to stop. Watched:
both `(long)Fixed64.One` and an assignment to a `long` fail to build, CS0030 and CS0029.
**Chosen:** (a). `Fixed64.Raw` stays, and is not a second way out: it is the count of 2⁻³² steps, not a whole
number, and goal.md puts access to the raw bits in scope.
**To change it later:** Adding the four to `Fixed64` is additive and would need the declared public API
changed; the reflection test that pins `DMath`'s four would have to be widened to cover both. Adding a
conversion operator would reverse the decision above and change what existing calling code means.

## A19 (T9, 2026-12-08): Money and counts get four plainly named calls, and a rate has its own word
**Question:** goal.md leaves the names and shape of the money helpers to agents. Where do they live, what are
they called, and is the one that applies a rate a second `Multiply` or a name of its own?
**Options:** (a) Four calls on `DMath` - `Add`, `Subtract`, `Multiply` for two `long`s and `Scale` for an
amount times a `Fixed64` rate: `DMath` already says in its own summary that it is the math for the numbers a
simulation holds, both the `long` counts and money and the `Fixed64` prices and rates, and design section 5
names `DMath` as what tier L uses instead of the banned `System.Math`. `Scale` reads as the domain does - an
amount scaled by a rate or a price - and it cannot be confused with the exact product of two counts.
(b) The rate helper as a third `Multiply` overload, `Multiply(long, Fixed64)`: written out and compiled this
session, it makes `DMath.Multiply(amount, 2)` fail to build at all, CS0121, because an `int` converts
implicitly both to a `long` and to a `Fixed64` and neither conversion is the better one. Every caller who
wrote a plain number for the rate or the count would hit it. (c) A separate `Money` class: money and counts
are the same `long` arithmetic, and design section 5 is explicit that money is a `long` of minor units rather
than a type of its own, so a second class would split one idea over two places.
**Chosen:** (a). The ambiguity in (b) was watched, not reasoned about: the same build also showed that the
`Min` and `Max` pairs T7 chose already have it for two plain numbers, which is a reason not to add a third
pair of that kind rather than a reason to add one.
**To change it later:** Renaming any of the four changes the declared public API, which the owner reviews, and
every call site. Nothing stored or saved carries these names.

## A20 (T10, 2026-12-08): The very precise accuracy checks run with the slower set, not on every save
**Question:** goal.md asks each of `Sqrt`, `Exp`, `Log` and `Pow` to be checked over at least 100,000 inputs
against a reference more precise than `Fixed64`. A fast test has to finish inside a second. Which tier do the
four accuracy tests use?
**Options:** Measured on the owner's PC, Release, 100,000 inputs through the reference, median of seven
passes after a warm-up pass (`tmp/t10/timing/`, throwaway under A2): `Sqrt` 198 ms, `Log` 1,125 ms,
`Exp` 1,637 ms, `Pow` 3,128 ms, and the comparison itself 28 ms. (a) All four `[Category("Slow")]`, as T5's
fingerprint rows are: three of the four are already past a second on their own, before `DMath`'s own time, and
the four together are about 6 seconds - seconds of gate time, which the workflow doc says are not worth a
decision, but six seconds on every save would be. The fast tier keeps the reference's own 49 cases, which run
in 32 ms. (b) `Sqrt` fast and the other three slow: `Sqrt` would fit, and the fast suite is 4.2 seconds today,
so it is a 6% tax on every red-green step for one function's coverage that the full gate runs anyway.
(c) Fewer inputs so they all fit: that is weakening the check goal.md asks for.
**Chosen:** (a). The full gate and CI run all four; the developer loop runs the reference's own tests.
**To change it later:** One attribute per test. Making the reference faster is the other direction: the
exponential sums 176 terms at the top of its range, and the argument reduction MPFR uses (section 4.4) would
cut that, at the cost of needing its own error argument.

## A21 (T10, 2026-12-08): When the comparison cannot tell which value is nearer, it stops instead of guessing
**Question:** The reference carries 2 steps of 2⁻¹²⁸ of uncertainty. A true result that sits within that of
the midway point between two `Fixed64` values leaves no way to say which of them a correctly rounded function
should give. What does the comparison do there?
**Options:** (a) Throw, naming the midway point, so the accuracy test fails loudly and the reference's
precision is raised rather than a wrong expectation being asserted. For a square root it can never happen - a
true square root is never nearer than about 2⁻⁸²·⁵ to a midway point (the record in progress.md) - and for the
other three it is possible and cannot be ruled out. (b) Pick one side: the test then passes or fails on a
coin flip, and a failure would be read as the function's fault. (c) Treat it as a tie and apply the
even-neighbour rule: that rule is about an *exact* half, which the reference cannot establish; this is an
uncertain half, and the two are not the same thing.
**Chosen:** (a), with its own tests at the midway point and a step either side of the uncertainty.
**To change it later:** Raising the reference's fraction bits narrows the band it refuses in; the refusal
itself is three lines and one test.

## A22 (T11, 2026-12-08): A square root of a negative number stops the run and says so
**Question:** goal.md puts `Sqrt` of a value it does not accept among the failures that throw naming the
operation, and leaves the exception type to agents. What does `DMath.Sqrt` do with a negative value?
**Options:** (a) Throw an `ArgumentOutOfRangeException` whose message names `DMath Sqrt` and whose parameter
name is the argument: the value is outside the function's domain rather than a result too big to hold, which
is what that type says, and it is the type `DMath.Clamp` already uses for an argument it cannot work with.
(b) `OverflowException`, goal.md's default: nothing overflowed - a 95-bit radicand's root is at most 48 bits,
so `Sqrt` is the one function here that cannot overflow at all - so the type would be saying something
untrue. (c) Return zero, or the root of the magnitude: both invent an answer, and a negative price or
quantity reaching `Sqrt` is a bug in the caller that should stop the tick where it happened rather than
travel on as a number.
**Chosen:** (a), with four cases covering a single step below zero, minus one, and both ends of the negative
range.
**To change it later:** The type is caught by name in the fingerprint test's outcome folding, so changing it
would move the `Sqrt` row's constant as well as the four tests.

## A23 (T11, 2026-12-08): Each of the four functions gets its own file, under one set of accuracy checks
**Question:** `DMath` is a partial class split by subject - the exact picks, the four ways out to a `long`,
the money helpers. Where do `Sqrt`, `Exp`, `Log` and `Pow` go, and where do their 100,000-input measurements?
**Options:** (a) One file a function (`DMath.Sqrt.cs`, and `DMath.Exp.cs` and the rest to come), as
`Fixed64.Multiply.cs` and `Fixed64.Divide.cs` already are: each carries one method, one algorithm and one
comment explaining it, and the four tasks that write them never touch the same file. Their measurements share
one `DMathAccuracyTests` fixture, because the input set, the error helper and the spread check are the same
for all four and the fixture's slow-tier attribute is one decision rather than four. (b) One
`DMath.Functions.cs` for all four: four unrelated algorithms and their tables in one file, and T12 to T14
editing the same lines. (c) A fixture a function: the input generator and the error helper copied four times.
**Chosen:** (a). The hand-checkable cases stay in a fixture a function (`DMathSqrtTests`), because those are
about one function's edges and read better next to it.
**To change it later:** Moving a method between partial files changes nothing a caller sees; splitting the
accuracy fixture would copy its generator and its spread check.

## A24 (T12, 2026-12-08): A power too small to show stops at zero; one too large stops the run
**Question:** The exponential leaves the range a `Fixed64` holds at both ends: above 21.487562597 the result
is past `MaxValue`, and below -22.873856958 it is under half a step. goal.md says an operation whose true
result does not fit throws naming it. Does the small end throw too?
**Options:** (a) The small end answers zero and only the large end throws. Zero is a value the type holds and
the nearest one to the true result, so rounding to it is the same rule every other result follows; the large
end has no nearest value at all, which is what "does not fit" means. (b) Both ends throw: a caller
compounding a decay would have to guard every call against an argument that is merely very negative, and a
rate that decays to nothing is ordinary in an economy. (c) The small end returns zero but the function also
reports that it underflowed, which needs an out parameter or a second method nobody has asked for.
**Chosen:** (a). The two ends are tested a step either side (`DMathExpTests`), and the doc comment states the
small end's behaviour and the exact argument where it begins.
**To change it later:** Four test cases, the doc comment, and the `Exp` row of the same-bits check, whose
constant folds a zero today where it would fold a refusal.

## A25 (T12, 2026-12-08): The very precise check of powers uses numbers drawn from the range powers accept
**Question:** T11 measured `Sqrt` over one set of 100,000 generated values spread across the whole of
`Fixed64`, and the plan was for `Exp`, `Log` and `Pow` to narrow that same set to the range each accepts.
`Exp` accepts about 21.5 either side of zero, a hundred-millionth of that range, and the set holds no
negative values at all.
**Options:** (a) `Exp` draws its own set over its own range, shaped the same way (both ends, the last steps
either side of zero, a thousand steps inside each end, and every magnitude in between in both signs), from
counter words past the ones the first set uses so neither set moves when the other changes. (b) Narrow the
first set: almost every input lands outside the range, so the measurement folds the refusal rather than the
function, and the whole negative half of `Exp`'s range is never reached. (c) Scale the first set into the
range: the values around one, where a rate sits, would land somewhere arbitrary, and the two sets would stop
being comparable anyway.
**Chosen:** (a). The new set has its own spread check, which holds it to both ends, both signs, every power
of two the range reaches, and answers that reach both a single step and the top quarter of the range.
**To change it later:** One generator and one spread check in the accuracy fixture; the first set and `Sqrt`'s
measurement are untouched either way.

## A26 (T13, 2026-12-08): The logarithm keeps far more precision than its own answers need, for powers' sake
**Question:** `DMath.Log` sums its answer at a scale 64 bits finer than a `Fixed64` and only then rounds.
Measured, the value it rounds sits within 2⁻⁶⁴·⁹ of the true logarithm, where half a step of the answer is
2⁻³³ - about 32 bits of margin. The last two of its ten series terms change no answer at all over the
1,100,000 inputs the tests measure, so an eight-term series would pass every test here. How long should the
series be?
**Options:** (a) Ten terms, keeping the margin at 2⁻⁶⁴·⁹, measured at 27.5 ns a call. (b) Eight terms,
which no test here distinguishes, measured at 24.2 ns a call and two table entries smaller, with the margin
at 2⁻⁵⁷·². (c) Twelve terms: measured to move the margin not at all, because the table of logarithms is the
floor at 2⁻⁶⁵, so this is pure cost.
**Chosen:** (a). `Pow` (T14) is the exponential of the exponent times the logarithm, so an error in the
logarithm reaches the result multiplied by the exponent, and an exponent of 2³¹ is reachable whenever the
logarithm is small - which is where the inputs crowd. At 2⁻⁶⁴·⁹ that product is 2⁻³³·⁹ and `Pow` has room to
be built; at (b)'s 2⁻⁵⁷·² it is 2⁻²⁶·², which no rounding could recover. The margin is also what the stated
bound is made of: the answer is the nearest value unless the true logarithm lies within 2⁻⁶⁴ of midway
between two, and (b) would widen that band by 2⁷·⁷, about 200 times. The two internal roundings the mutation
probe also could not distinguish are *not* part of this: flooring both was measured to leave the margin at
2⁻⁶⁴·⁹, and they stay only because each is one add that costs nothing and keeps the error unbiased.
**To change it later:** Two entries off the end of one table in `DMath.Log.cs`, plus the measurements and
the bound in the doc comment and the record. `Pow` would have to be re-measured against the looser
logarithm, and if it could not meet its own bound the terms would have to come back.

## A27 (T14, 2026-12-08): A power's accuracy is stated as a rule in the answer's size and the power asked for
**Question:** `Pow` is the exponential of the exponent times the logarithm, which is how every library found
computes it. The logarithm's own error is multiplied by the exponent before e is raised to it, and a
`Fixed64` exponent reaches 2³¹, so the error cannot be stated as a flat number of units of the last place
the way `Exp`'s and `Log`'s are. What does it state, and is the amplification worth spending more work on?
**Options:** (a) State the bound as a formula - the exponential's own one unit of the last place, plus the
result's own size times the exponent's over 2⁶⁴, which is at most 2⁻³³ of the result - and compute the
allowance per pair in the accuracy test. Measured: no pair of 3,000,256 past it, worst 142,444,144 steps on a
result of 5,664,270,449,055,626,566, at 58.6 ns a call. MPFR's section 4.21 derives the same shape of bound for the
same algorithm, and glibc's `pow` carries the same amplification in its own header figure. (b) Carry the
logarithm's table of 64ths as two words, which is what glibc does, removing the one absolute rounding the
exponent multiplies up: measured 3.5 bits better (7,709,206 steps instead of 142,444,144) for 512 bytes more
table, one more 128-bit multiply, a shift and an add. (c) Compute the logarithm in 128-bit arithmetic
throughout, which T13 measured at five to seven times the cost - past what the speed check leaves for this
function. (d) Add a second algorithm, repeated squaring, for a whole number of powers: measured within 1 step
of (a) on every whole-exponent pair tried, with up to 31 multiplications a call, and it would make x² more
accurate than x raised to a hair over two, a difference a caller cannot see coming. Neither fdlibm nor glibc
has such a path.
**Chosen:** (a). 2⁻³³ of the answer is one part in 8.6 billion, and that worst case needs an exponent of two
billion against a base within a few steps of one; at an exponent of a thousand the bound is 2⁻⁵⁵ of the
answer, and every pair measured with an exponent under 32 is within one step. (b) is written up as a
follow-up with its numbers, so it can be had later without redoing anything.
**To change it later:** (b) is additive: 64 more table words read only on the way into `Pow`, so `Log`'s own
answers and everything measured about them stay as they are. What would move is `Pow`'s doc comment, the
number its accuracy test asserts, and its row of the same-bits check.

## A28 (T14, 2026-12-08): A power is defined from zero upwards, and zero to a negative power stops the run
**Question:** goal.md leaves what `Pow` accepts to agents, naming negative bases and integer exponents. A
negative base has a real power only at a whole-number exponent, and the exponent here is a `Fixed64`, so
whether it is a whole number is a property of the low 32 bits of the argument.
**Options:** (a) Take a base at or above zero and refuse the rest, as `Log` and `Sqrt` refuse theirs: one
rule a caller can hold in mind. Zero to the zeroth is one, as every power function has it; zero to a positive
power is zero; zero to a negative power asks for one over zero, so it stops the run naming the function. (b)
Follow fdlibm, which answers a negative base at a whole-number exponent with the sign the exponent's parity
gives and returns NaN otherwise: there is no NaN here to return, so the half-line would still have to be
refused somewhere, and a caller computing an exponent rather than writing a literal would get an answer or a
refusal depending on bits it is not thinking about. (c) Refuse zero as well, as `Log` does: a stock or a
price of zero is ordinary in an economy, and the three answers above are the ones every other power function
gives.
**Chosen:** (a). Eight test cases cover the refusals in both kinds, and the same-bits check folds both of
them over the million generated pairs - the only row of the check that folds all four outcomes.
**To change it later:** Two guards and eight test cases, plus `Pow`'s row of the same-bits check, whose
constant folds a refusal today where it would fold an answer.

## A29 (T15, 2026-12-08): The speed limit for the math functions stays where it was set, at one frame
**Question:** goal.md sets the `dmath` scenario a provisional median of 6.9 ms for its 100,000 calls, set
without a measurement, and asks an agent to tighten it from the measurement. Eight Release runs on the
owner's PC measure 4.252 to 4.435 ms - 1.56x under it. Does the budget tighten, and by how much?
**Options:** (a) Leave the median at 6.9 ms and hold the 99th percentile to the same frame and the slowest
tick to two frames, which is the most any frame may cost during play (docs/design, section 9). (b) Tighten
the median to 5.5 ms, 1.24x the worst median measured: a regression of a quarter would then fail, and so
would a quiet-machine median on a busier day - T6's loaded runs took its 99th percentile to 1.9x its quiet
one. (c) Tighten the median to 1.9x the worst measured, which is what T6 did for `fixed-math`: 8.3 ms, past
the provisional, so not a tightening at all.
**Chosen:** (a). `fixed-math` came in 5x under its budget and had room to be held to 1.9x; this scenario
comes in 1.56x under, on the machine the owner also games on, so the frame he set is the number the
measurement supports. The 99th percentile and the slowest tick, which the goal left open, are set from the
measurement: 6.9 ms clears the worst 99th measured by 37%, and 13.8 ms clears the worst slowest tick by
2.5x.
**To change it later:** one budget in `EngineSuite` and the row of `EngineSuiteTests` that asserts it. A
tighter median would want the first baseline (T19) recorded on a quiet machine first, so there is a number
to tighten against.

## A30 (T16, 2026-12-08): A price is written with ten places after the point, always
**Question:** goal.md leaves how many decimal places `Fixed64.ToString()` prints to the agents, and asks
only that two different values never print the same text. The smallest step is 2⁻³², about 2.33·10⁻¹⁰. How
many places, and are trailing zeros trimmed?
**Options:** (a) Ten places, always, zero-padded: the fewest that can tell neighbours apart, since a
ten-place grid is 10⁻¹⁰ and the step is 2.3 times that, while nine places (10⁻⁹) print neighbouring values
alike - `0.0000000002` and `0.0000000005` would both be `0.000000000`. One printed and one exact value. (b)
All 32 places, the exact decimal expansion of every value (2⁻³² is 5³²/10³²): exact, and `1` prints as
`1.00000000000000000000000000000000`, which no log line or label wants. (c) Ten places with trailing zeros
trimmed, so one prints as `1`: shorter to read, two code paths, and numbers in a column no longer line up.
**Chosen:** (a). Ten places is the fewest that keeps every value's text its own, which is what the goal
asks; the width is then the same for every value, which a log line, a report column and a JSON field all
read the same way. The places below the tenth are rounded into it, nearest and an exact half to the even
place, as every rounded `Fixed64` result is (goal.md, *Decisions already made*) - a value an odd number of
2048ths from zero is such a half, and `Fixed64DisplayTests` pins four of them in both signs. The exact
expansion is still reachable: `Raw` is the value's whole truth, and a caller that needs all 32 places can
work them out from it.
**To change it later:** three constants and one line of `Fixed64.Display.cs`, the expected texts in
`Fixed64DisplayTests`, the recorded text of the `fixed-math` pass in `EngineSuiteTests`, and the `text` row
of `Fixed64FingerprintTests`, whose constant would have to be recorded again.

## A31 (T16, 2026-12-08): A speed check may report one line about what its run made, as text
**Question:** the JSON `econ bench` writes had nowhere to carry a `Fixed64`, and goal.md asks that the form
`ToString` gives be the form the JSON uses. Which carrier?
**Options:** (a) A line of its own that any scenario may fill, `Produced`, read once after the pass and
carried as `produced` in the JSON and under the scenario's line in the text report. The `fixed-math`
scenario fills it with the sum of its products; a mod's scenario can fill it with whatever its own pass
made, through the same public API. (b) A field for this one scenario's sum in the bench report: shorter, and
the verb would then know about one scenario of one suite, which is what every other number in the report
avoids. (c) A new verb or a new JSON shape of its own: a second path to the same numbers, for one value.
**Chosen:** (a). It costs one property on `BenchmarkScenario` and one field in the report, gives the number
the owner can use to tell which pass really ran, and reaches a mod's scenario on the same terms as the
engine's. `diag-load` and `dmath` leave it empty: the first counts its ticks through its profiler already,
and the second's sum is raw bits rather than a value a person reads.
**To change it later:** one property, one report field, the line `BenchCommand` reads it on, and the tests
that assert the field and the line. The field is in `econ bench --json`, so anything already reading that
JSON would have to be looked at.

## A32 (T17, 2026-12-08): Floating point is kept out of the new numbers by a test that reads the sources
**Question:** goal.md asks that no `float`, `double`, `decimal` or `System.Math` call appear in `Fixed64`,
`DMath` or the money helpers, with the display conversion as the only exception. The compiler cannot be told
to enforce it here: the ban list and the exception list both sit under `quality/`, which this goal does not
grant, and a Roslyn package is not on the approved list. So the test reads the sources as text. Which words
does it look for, and what does it do with a construct it cannot read?
**Options:** (a) The three keywords (`float`, `double`, `decimal`), their framework names (`Single`,
`Double`, `Decimal`) and `Math`/`MathF`, matched as whole words in code after comments and literal text are
blanked out; a verbatim (`@"`) or raw (`"""`) string literal, which no scanned source holds, throws naming
the file and the line rather than being read wrongly. (b) The three keywords alone: shorter, and
`System.Double` spelled out or a `Math` call written through the framework name would pass. (c) Every word
that could reach floating point, `Half`, `Convert.ToDouble`, `BitConverter` and the rest: `Half` is already
the name of a constant in `Fixed64.Display.cs`, so the list would report code that is right, and the test
that cries wolf is the test that gets deleted.
**Chosen:** (a). It covers every way these sources could name floating point today and reports exactly one
hit, the display conversion, against the 13 files. Two holes are left open deliberately: `Convert.ToDouble`
assigned to a `var` names no banned word, and `Single` would be reported if a sim source ever called LINQ's
`Single()` - LINQ is already out in per-tick code, and neither case is reachable from anything in the repo.
The boundary is the point: this is a word search, not a compiler, and the day it meets a literal it cannot
read it stops and says so instead of guessing.
**To change it later:** one regex and one list in `tests/Economicon.Quality.Tests/`. If the owner takes the
follow-up and the ban goes into `quality/BannedSymbols.Sim.txt` with the conversion listed as an approved
exception, the compiler enforces it in every tier L assembly and these tests are deleted outright, not kept
beside it.

## A33 (T18, 2026-12-08): The sample mod gets a second speed check, for the numbers on their own
**Question:** Should the sample mod's use of the new numbers be timed inside the speed check it already has,
or in a second one of its own?
**Options:**
- *Inside the one it has.* Nothing new to declare: that check's tick already opens a timing zone, counts a
  value and writes a log line, and the pricing would just join them. But those three cost about 200 ns a tick
  together, which is a third of what ten thousand priced batches cost, so the number the check reports would
  be mostly the logging and the arithmetic's own cost could change a long way without the number moving.
- *A second one of its own.* The mod declares `testmod:pricing` beside `testmod:workshop`, ten thousand priced
  batches a tick and nothing else. Measured on the owner's PC in Release it reports a median of 0.553 ms
  against the workshop's 0.0002 ms, so the two numbers say different things and a change in either is visible.
  It also means a mod with two checks is now really exercised end to end, where the suite's tests had been
  standing one in with a fake.
**Chosen:** A second one, `testmod:pricing`. The goal asks for a number for what a mod's use of these numbers
costs (progress.md, T9: "T18's mod scenario is where a real number comes from"), and a number dominated by a
log line is not that number. Its budget - a median of 2 ms, a 99th percentile of 3 ms and a slowest tick of
one frame - is test data for a stand-in mod, set well above the eight runs measured so a loaded machine never
fails it, as the workshop's budget is.
**To change it later:** Folding the two back into one is deleting `PricingBenchmark`, moving the loop into the
workshop's tick and dropping the scenario's baseline once it is recorded; the pricing itself
(`WidgetPricing`) would not move.

## A34 (T18, 2026-12-08): The check that the speed report lists both of the mod's runs goes in the slower set
**Question:** Should the test that hands both of the mod's speed checks to the report run on every save, or
with the slower set?
**Options:**
- *On every save.* The fastest feedback, and it is the one test that proves a mod's check reaches the report
  with its own numbers and its own stored figure. A full pass of the pricing check is 106 ticks of ten
  thousand priced batches, which took 232 ms unoptimised on a quiet machine.
- *With the slower set.* 232 ms is a quarter of the limit a single quick test is held to, and the owner games
  on this PC while agents work, so four times the contention would fail it for the machine's sake rather than
  for the code. The slower set is built the way a game ships, where the same pass is a fifteenth of that.
**Chosen:** The slower set. The quick set still checks the mod's check declares the right name, size and
budget, and that a run says what it earned, both in milliseconds; only the pass through the report moved.
**To change it later:** Removing one line from the test. Nothing else depends on where it runs.

## A35 (T19, 2026-12-08): The speed figures were taken on the part of your PC agents are allowed to use
**Question:** The speed figures a run is compared against are stored per machine, and the count of processors
is part of what names a machine. Agents are confined to the half of this PC that does not share the game's
cache, so a run of theirs reads a different machine from a run you start yourself. Which one are the figures
stored for?
**Options:**
- *The confined half, where every figure in this goal was measured.* The stored figures are then the median of
  five runs of exactly the kind of run they will be compared against, and every later session gets a real
  comparison and a clean pass. What it costs: when you run the speed check yourself, from your own window, it
  reports the three new ones as having no stored figure yet, and says so rather than failing quietly. The one
  figure stored before this goal, for the older check, has the opposite problem today and always has: it was
  taken on the whole PC, so no agent run has ever been compared against it.
- *The whole PC.* Not something an agent can measure: the confinement is enforced by Windows and cannot be
  undone from inside, and your games are the reason it is there.
**Chosen:** The confined half. Both speed checks now pass here with every number well inside its limit.
**To change it later:** You run the check five times with the recording switch from your own window and it
stores figures for the whole PC too; it takes about a minute and nothing stored is written over.

## A36 (T19, 2026-12-08): Two older checks got their first stored figures too, so a run can pass as a whole
**Question:** A speed check with no stored figure for the machine it ran on counts as a failure, and a run
reports a failure if any one of its checks has one. Two checks from earlier goals had no figure for the
machine agents measure on. Record them, or leave the run reporting a failure?
**Options:**
- *Record them.* Five first figures in all: the three this goal adds and the two older ones. Both runs then
  report a clean pass, which is what this goal promised you, and each of the five is a first figure, written
  where none existed - nothing stored was replaced, and the older figure for the whole PC is untouched.
- *Leave them.* The two runs would keep reporting a failure for a reason that has nothing to do with this
  goal's work, and the promise that each one passes could not be kept.
**Chosen:** Record them. Five figures, each the median of five separate runs, none of them a replacement.
**To change it later:** Remove any line you do not want from the stored figures and record it again.

## A37 (T20, 2026-12-08): Two speed checks now run a small batch, so they finish fast on any machine
**Question:** Four of the goal's tests ran a whole speed-check tick - a million multiplications, or a hundred
thousand function calls - and took over a second on the slower machines the automatic checks use, which failed
the rule that those tests finish in under a second. How should they be made to fit?
**Options:**
- *Let each speed check be asked for a smaller batch, and have the tests ask for a thousand.* What those tests
  prove - that a tick asks nothing of memory, that it uses its own numbers, and that every result rounds the
  same way - holds at any batch size. Costs the multiplication check 2.9 %: 1.40 ms where it was 1.36 ms,
  against a limit of 2.5 ms, measured in alternating pairs against the version before the change.
- *Move those four tests to the slower set that runs at the end of a task.* Nothing costs anything, but the
  only check that a tick asks nothing of memory would stop running at every save, which is where it catches a
  mistake the same hour it is made.
- *Run fewer rounds of the tick.* Two thirds of the time, so about 0.7 to 0.9 seconds on those machines: inside
  the second with nothing to spare, and a tick that asks for memory every other round could hide.
- *Raise the one-second rule.* Your file, and it would loosen the rule for every test in the repo.
**Chosen:** The first. The limit has the room (the check now uses 56 % of it, and a fifth of a frame), the
numbers it produces are unchanged to the last digit, and the other two would each take a check away from where
it works. The automatic checks on all three kinds of machine went green on the first run after it.
**To change it later:** the four tests go back to asking for the full batch and the two ways of asking become
one; the stored figure for that check would read 2.9 % faster.
