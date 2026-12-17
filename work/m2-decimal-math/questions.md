# Questions for the owner

## A1 (T9, 2026-12-15): The speed check's starting point is recorded once, after all the functions work
**Question:** The goal's plan says the bench task follows the first working function, but the two scenarios
call every function, so a scenario built early would have its recorded starting point rewritten by each later
function. Which comes first?
**Options:** (a) Build the scenarios early and re-record their starting point as functions are added: matches
the plan's order literally, but re-recording a recorded baseline is the owner's decision, so every later task
would have to ask him. (b) Measure each function's own time in its own task, in Release on the owner's PC, and
build the scenarios and record their starting point once, when all 18 functions exist: the measurements still
arrive as early as (a) - from the fourth task on, including `Pow`, the one the budget risk is about - and
nothing is ever re-recorded.
**Chosen:** (b). Every function task from T4 on reports its per-call time in progress.md against the
provisional 63 ns a call, so a function that presses the budget shows up as soon as it is written; T9 then
builds both scenarios and commits their first baselines. This keeps "measure early" and leaves
`benchmarks/baselines.jsonl` with exactly the one write goal.md grants ("the first baselines of the two
scenarios for the owner's PC only").
**To change it later:** nothing built is thrown away; the scenarios would simply be written earlier and their
baseline committed again at the end, which needs the owner.

## Q1 (T1, 2026-12-15): Can you mark this goal approved on the shared copy of the plan?
**Decision:** Will you set this goal to approved on the shared copy, so the checks stop flagging it?
**Why it matters:** Until you do, every session of this goal ends with a failed check that nobody can fix
from the work branch, so a real failure could hide behind it.
**Choices:**
- **You approve it on the shared copy** (recommended): a one-line change on your side; the checks go quiet
  and this goal can be worked unattended again.
- **Leave it and let the warning stand**: work can go on, but every session finishes on a red check and the
  real failures get harder to see.
**Recommendation:** The checks exist so an unattended agent can tell working code from broken code; a
permanent red check on this branch takes that away for the whole goal.
**Question:** The goal statement was approved by a commit on the goal branch instead of on `main`, so the
guard scan reports it as an owner-controlled file changed on the branch. Can that approval be landed on
`main` (the branch then takes it by merging), or should the goal run with a red guard scan?
**Context:** `scripts/check.ps1` reports `[FAIL] guard scan` with
`work/m2-decimal-math/goal.md : owner-controlled file changed (the owner's goal statement)`. The branch is
clean and the plan commit does not touch goal.md; the only change is `953f46de docs: approve goal
m2-decimal-math` (owner, 2026-12-15), whose whole diff is `- **Status:** draft` to `+ **Status:** approved`.
`check.ps1:243-256` (`Test-OwnGoalStatement`) exempts a goal statement the branch itself introduced, but
`origin/main` already has `goal.md` at the merge base (`7fe5d625`), and its copy still says `draft`, so "any
difference from main is a change" applies and the scan is red. The hook's own comment states the intended
flow: "the owner amends a goal on main; the branch takes that copy by merging". Nothing an agent may do fixes
this: editing goal.md needs the owner and would un-approve the goal, and pushing to `main` is blocked.
**Options:** (a) The owner commits the one-line approval on `main` and pushes; this branch merges `main` and
the scan goes green, with no history rewritten and the approval preserved. (b) The owner approves a line in
`quality/approved-exceptions.txt` for this path; the scan goes quiet but so does the guard for the goal
statement for the rest of the goal. (c) Run the goal with a red guard scan; the stop gate lets a repeatedly
red state through, but a genuine guardrail failure would be indistinguishable from this one.
**Answer:** (a), done by the orchestrator 2026-12-15: the owner approved this goal in session; the approval commit is now on main (2cd2d022) and merged here.

## A2 (T1, 2026-12-15): Owner review: the number tables are worked out here, not taken from elsewhere

**Question:** should the polynomial coefficients behind each function be fitted here, or taken from a
published library whose licence allows reuse with its notice kept?

**Options:**
- *Fitted here.* A minimax (Remez) fit runs in the test project in exact fixed-point arithmetic and emits each
  coefficient as a `double` bit pattern. A test re-runs the fit and compares bit for bit; a second test
  measures the committed polynomial against the exact reference over the whole reduction interval and asserts
  the error bound. Costs the Remez code and the fit time. Owes nobody a notice.
- *Taken from fdlibm, CORE-MATH or ARM optimized-routines.* All three licences permit reuse with attribution
  and are AGPL-compatible (fdlibm's "Permission to use, copy, modify, and distribute this software is freely
  granted, provided that this notice is preserved."; CORE-MATH MIT; ARM "MIT OR Apache-2.0 WITH
  LLVM-exception"). Cheapest path to a known bound. But a coefficient table is the part of a libm that *is*
  the library, and goal.md's T1 notes say porting an outside library's code is the owner's decision.

**Chosen:** fitted here. It is the option acceptance 1 names first, it keeps the owner out of a licence
decision he was not asked for, and a published bound proves nothing about coefficients that are not the ones
published - the bound has to be measured against our own table with our own reference either way. Prior art
was read for the shape of each reduction and for what accuracy is achievable; no code and no number was
copied from it.

**To change it later:** the fitter and the coefficient tests would come out and the tables would be replaced
with attributed ones, plus a notice file. The function bodies, reductions and special-value handling do not
change - the coefficients are data. Reversible for one function at a time.

## A3 (T1, 2026-12-15): One rounding per operation is checked on every machine through the engine trail

**Question:** how is "this machine does not fuse a multiply and an add, and does not compute in a wider type"
proved on both chip families and on the build games ship as?

**Options:**
- *A trail section.* Four cases, whose fused and unfused answers differ, written as lines of the engine hash
  trail. The existing jobs already build that trail on Windows x64, Linux x64 and macOS ARM64 and on the
  NativeAOT build, and already require all four to be byte-identical, so the cases are checked on every
  platform with no change to the build pipeline. `EngineTrail.cs` was written expecting exactly this.
- *A new build-pipeline step.* Would duplicate what the four existing trail jobs do, and T1's notes say to add
  one only if the existing jobs do not already cover it.

**Chosen:** the trail section, plus unit tests that run in both local build configurations. The section goes
first in the trail rather than last, against that file's stated convention, because a machine that disagrees
about plain multiply-and-add disagrees about every number computed below it, and naming it on the first line
is worth more than keeping the later sections at their old byte offsets (nothing pins those offsets).

**To change it later:** moving the cases out of the trail means adding a build-pipeline step that runs them on
four platforms, which is strictly more work than what is there now. The section's position can be changed
freely at any time.

## A4 (T1, 2026-12-15): Every function returns one single not-a-number value, written as a constant

**Question:** which not-a-number bit pattern do the functions return, given that the two chip families may
produce different ones from the same division?

**Options:**
- *Return the language's own constant.* It is the same value in every build on every machine, because the
  compiler writes it rather than the chip, and the functions detect the bad-input case and return it instead
  of letting the chip's own answer out.
- *Return whatever the arithmetic produced.* Every such value observed on this machine is the same one, and
  the tests prove the shape of it is identical on both chip families, but the one bit they differ in could not
  be confirmed from any manufacturer's documentation - every page tried either refused the fetch or did not
  say.

**Chosen:** the language constant, for both widths. It is safe whichever way that one bit falls on the other
chip family, because no chip-produced value ever reaches an output. Tests pin the constant, pin that all four
operations which produce such a value agree on this machine, and pin the parts of the pattern that are the
same everywhere - and the cross-machine comparison would catch any line that ever let a chip-produced one
through.

**To change it later:** one constant in one place, and the tests that pin it. Trivially reversible.

## A5 (T2, 2026-12-16): The new set of functions is called the float maths library, with a short name beside the engine's

**Question:** what are the library, assembly, namespace and class called, given that goal.md rules out
`Economicon.Core.DMath` and any code name containing "Decimal"?

**Options:**
- *`Economicon.FloatMath`, static class `FMath`.* Parallels `Economicon.Core`'s existing `DMath` (deterministic
  maths over `long` and `Fixed64`): same shape of name, one letter saying which number type it serves. No
  clash with anything in the runtime or the repo.
- *`Economicon.Math`, static class `Math`.* Shortest, but `Math` shadows `System.Math` in every file that uses
  it, which is exactly the type the whole goal exists to replace and which the banned-symbol list names. A
  namespace segment called `Math` has the same problem one level up.
- *`Economicon.RealMath` / `RealMath`.* No clash, but "real" is the name the test reference already uses for
  its arbitrary-precision number, so the same word would mean two different things in the same goal.

**Chosen:** `Economicon.FloatMath` with `FMath`. The test project `tests/Economicon.FloatMath.Tests` was
created under that name in T2, so T3 adds `src/Economicon.FloatMath/` and the reference to it.

**To change it later:** a rename of one project folder, one namespace and one class; the public API file and
the solution entries follow. Cheap while the goal is open, awkward once a game repo has shipped against it.

## A6 (T2, 2026-12-16): Owner review: the test reference holds its numbers as a wide floating point, not a wide fixed point

**Question:** the task's acceptance criterion asks the reference to compute "as a `BigInteger` fixed point with
at least 120 fractional bits", following `Economicon.Core`'s reference for `Fixed64`. Does that shape work for
`double`, whose exponent range is 2000 times wider than `Fixed64`'s?

**Options:**
- *A uniform wide fixed point.* To cover `double` it needs about 1200 fraction bits (so the smallest subnormal
  still has 120 bits under it) and about 1025 integer bits. Measured: the exponential's series then takes 163
  terms at that width against 56 at 320 bits, 107 us per value against 7.8 us - **14x slower**, on every value
  whatever its size. It also has no relative accuracy at all near the bottom of the range.
- *A floating significand* - a `BigInteger` normalized to exactly 320 bits times a power of two - so the
  precision is relative and the same for a subnormal as for 1e308.

**Chosen:** the floating significand, 320 bits (96 decimal digits, 267 past a `double`'s 53), measured
uncertainty 854 last bits and a stated bound of 65536. It is strictly more accurate than a 120-fraction-bit
fixed point everywhere that fixed point would be, and far more accurate below 1. The wide fixed point is still
used where absolute precision is what matters: the trigonometric argument reduction's two-over-pi carries 2048
fraction bits. Flagged for review because it is a deliberate departure from the written acceptance wording,
decided on the measurement rather than parked.

**To change it later:** `Real`'s arithmetic would be rewritten; the functions above it are written against its
operators and would not change. All of it is test-only code, so no shipped behaviour depends on the choice.

## A7 (T3, 2026-12-16): The number tables are the plain series, cut where they stop mattering

**Question:** the spike planned fitted (minimax) coefficients for the exponential and the logarithm, the way
system maths libraries carry them. Should the library fit its own, or use the exact series coefficients and
take more terms?

**Options:**
- *Fit them here.* Reaches the best accuracy a given number of terms can, which is why every libm does it. It
  needs a fitting procedure written and trusted inside this repo, because A2 rules out taking a published
  table, and the accuracy it buys is accuracy the goal does not ask for.
- *The exact series, truncated where the next term falls under the last place.* Every coefficient is a simple
  fraction (1/(k+2)! for the exponential, 2/(2i+1) for the logarithm) rounded once, so a reader can check any
  of them by hand. Costs 12 terms instead of about 9, and 9 odd terms instead of about 7.

**Chosen:** the exact series. Measured over 100,000 arguments a function, the largest errors are 0.83, 0.64
and 0.60 of a last place against the one last place the goal asks for, with nothing fitted and nothing taken
from outside. The extra terms are three multiply-adds in the exponential and two in the logarithm; the speed
check for these functions is T9's, and shortening the tables is the first thing to try if it misses.

**To change it later:** replace one table per function and re-record the three fingerprints. The kernels read
their coefficients through one helper and do not care where the numbers came from, so nothing else moves.

## A8 (T4, 2026-12-16): The power carries its own wider logarithm, so the plain logarithm stays fast

**Question:** the power needs its logarithm about ten bits wider than a `double` to land within one last
place. Should `NaturalLogParts` be widened for every caller, or should the power carry a wider logarithm of
its own?

**Options:**
- *Widen the shared one.* One kernel to read, and `Log`, `Log10` and `Pow` all get the extra precision. It
  costs `Log` and `Log10` two more exact products and a pair-valued constant per call for accuracy they do not
  need - both measured 0.6 of a last place against the 1.0 asked for - and it re-records three fingerprints
  that record no changed behaviour.
- *A second logarithm used only by the power*, sharing the part the bit pattern decides (the reduction) but
  not the assembly. Two kernels that must agree on the reduction; the shared half is extracted so a change
  there fails both sets of tests at once.

**Chosen:** the second logarithm. The goal's speed risk is in the power, not in the logarithm, so the cheap
functions stay cheap; the power measured 0.7228 last places at worst over 100,000 pairs with it. The
extraction changed no result, which T3's three fingerprints and the existing tests passing unchanged show.

**To change it later:** merging the two means one wider kernel and re-recording the power's two fingerprints
and the trail's fold; widening the shared one now would have re-recorded three fingerprints instead.

## A9 (T4, 2026-12-16): The power is accurate to within one last place, not to the nearest value

**Question:** the goal allows the nearest representable result "where the method gives it cheaply", recorded
per function. Does the power give it?

**Options:**
- *The nearest value (correct rounding).* For a power no bound on the working precision settles every case,
  so the libraries that guarantee it carry a second, far wider path for the hard cases - roughly doubling the
  cost of the slowest function in the library, which is already over the provisional per-call budget.
- *Within one last place (faithful).* What this task's criterion asks for and what the system libraries
  descended from fdlibm deliver.

**Chosen:** within one last place. Measured 0.7228 at worst over 100,000 pairs. All four functions so far are
in this class - 0.83, 0.64, 0.60 and 0.72 last places - and none returns the nearest value always.

**To change it later:** a second wide path for the hard cases, its own tests, and both of the power's
fingerprints re-recorded.

## A10 (T5, 2026-12-16): Angles are reduced with whole-number arithmetic, which is exact on every machine

**Question:** May the trigonometry use 128-bit whole-number multiplication inside a part of the engine whose
rule is "basic floating point operations in source order"?
**Options:**
- Use `UInt128` products of the angle's significand against the table of 2/pi. Whole-number arithmetic has no
  rounding at all, so there is nothing for a machine to differ on; the ban list of tier A names the floating
  point routes (`System.Math`, fused multiply-add, vector types, native calls), not integer arithmetic, and
  the rest of the library already reads and writes the bits of a double as a `long`. The .NET runtime
  implements `UInt128` multiplication in software on every platform it supports, so the result is the same
  128 bits everywhere.
- Carry the reduction in doubles instead, splitting the table into 24-bit pieces so each product is exact in
  a double, as fdlibm does for C compilers of 1993 that had no 128-bit integer. Same answer, more steps, and
  the exactness then depends on every product staying inside 53 bits, which is a property to prove rather
  than one the type gives.
**Chosen:** `UInt128`, with the three products and the shifts written out in `QuarterTurns`. The source scan
of T3 passes unchanged because a cast and an indexer are not operations it bans, and the fingerprint tests
pin the result in Debug and Release on this machine, with the engine trail comparing it across the three
operating systems and the native build.
**To change it later:** the reduction is behind one private function (`QuarterTurns`), so rewriting it in
24-bit double pieces would touch nothing else, but it would have to reproduce the committed fingerprints of
all four functions exactly, since the reduction decides every result.

## A11 (T5, 2026-12-16): The tangent is the sine divided by the cosine, both carried wider than a result

**Question:** Should `Tan` have its own series, or be computed from the sine and cosine of the reduced angle?
**Options:**
- Divide the sine pair by the cosine pair. Both are already there (one reduction, two series), the division
  is done on head-and-tail pairs so the quotient keeps about 100 bits before it is rounded once, and the
  measured worst error over 100,000 angles is 0.8572 last places, inside the goal's one last place. Near a
  pole it is the cosine's tail that decides the answer, and because that tail is carried, the double nearest a
  pole gives a large finite number rather than infinity.
- Its own odd polynomial in the reduced angle, as openlibm's `k_tan.c` has (odd degree 27, claimed 2^-59.2),
  with a reciprocal correction for the odd quadrants. It is one series instead of two plus a division, so it
  would be faster, but it is a second fitted table to derive and a second set of worst cases to prove, and its
  accuracy near the poles rests on the same kind of correction the division already does.
**Chosen:** the quotient. It reuses what sine and cosine already compute, it is 47.5 ns a call against a 63 ns
budget, and the accuracy is proved by the same run that proves the other two functions.
**To change it later:** `Tan`'s body and the `Quotient` helper, plus its own fingerprint constants; `Sin`,
`Cos` and `SinCos` would not move.

## A12 (T7, 2026-12-16): The float functions share one file of their own, not one file each

**Question:** The task asks for the `float` functions "with their own files". One file per function or family,
or one `FMath.Single.cs` holding all seven?
**Options:**
- One file, `src/Economicon.FloatMath/FMath.Single.cs`. Every function is a single line (widen, call the
  `double` function, narrow), and all seven share one narrowing helper and one committed NaN pattern. Seven
  files of three lines each would scatter that shared helper or duplicate it, and a reader comparing the seven
  would have to open seven files to see they are identical in shape.
- One file per family, mirroring the `double` side (`FMath.Single.Exponential.cs`, `.Logarithms.cs`,
  `.Trigonometry.cs`, `.Power.cs`). It matches the existing layout, but the `double` files are each 100 to 400
  lines of real approximation and the `float` ones would be two to four lines, so the mirror is cosmetic.
**Chosen:** one file. The criterion's intent is that the `float` functions are new files rather than additions
to the `double` ones, which is met: nothing in the `double` files changed except two doc-comment references
the new overloads made ambiguous. The source test of T3 scans it like any other library file.
**To change it later:** splitting it is a pure file move; the tests name functions, not files, so only
`LibrarySourceTests.TheLibrarysFiles` would change with it.

## A13 (T9, 2026-12-16): Each function's own time rides the per-system channel the report already has

**Question:** The task asks for "each function's own time reported beside the total". The bench report has two
per-entry channels, one for per-system times and one for named counts. Which carries the functions, and does
either need renaming to fit?
**Options:**
- `BenchmarkScenario.Systems`, as is. It already carries a median, 99th percentile and maximum per entry and
  the JSON already prints all three, so the nightly job reads the new numbers with no change. The cost is a
  name: in the report a function appears under `system`, and the width (`double` or `float`) under `phase`,
  where a world's scenario names the tick phase its system ran in.
- `BenchmarkScenario.Counts`. The names fit anything, but an entry is one number, so there would be no
  per-function 99th percentile or maximum - and the performance rule asks for the maximum, not just the
  median, because that is what counts a hitch.
- Rename `Systems` to `Parts` through the bench host so the name covers both. It touches every scenario, every
  test over the report and the nightly job's reader, for a word, with no behavior behind it.
**Chosen:** `Systems` as is. The three numbers a function needs are exactly what it carries, the scenario stays
one scenario rather than eleven, and the tests say in a comment why a function stands where a system does.
**To change it later:** a rename is mechanical and touches no behavior; the reports the nightly job has
already stored would keep the old key, so it would want to read both for a while.

## A14 (T10, 2026-12-16): Each proof world's ending number is recorded, so a dropped function turns it red
**Question:** The task's acceptance asks only that each world give equal results three ways (twice from one
seed, on one thread and on eight, and recorded then replayed). Those three stay equal whether or not the
systems call the new functions at all, so what proves the functions are really being used, and keeps being
true on another machine?
**Options:** (a) The three equality proofs alone: exactly what acceptance asks for, nothing more to maintain,
but a later edit could quietly drop a function from either chain and every test would stay green. (b) Record
the one number each world ends on, beside the equality proofs: a dropped call, or a call that answers
differently on another machine or build, moves that number and turns the test red there. This is already how
the rest of the repo pins computed results, and the shared build runs the same recorded numbers on three
machine kinds. (c) Assert each function is called, by counting calls or by a test double: proves the call
happened but nothing about the answer, and needs a seam in code that should not have one.
**Chosen:** (b), one recorded number per world. Both were checked by deliberately removing one function from
each chain, which turned both red, and then putting them back. The numbers the two chains are built from were
chosen so that every function always moves the result, which is what makes the check bite.
**To change it later:** a task that means to change either world's melt or wear records the number again, the
same way the rest of the repo does; nothing else depends on the values.
