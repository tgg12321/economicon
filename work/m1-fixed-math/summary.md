# Exact numbers and money on every PC

## For the owner
**What changed for you:**
- The engine has its own exact numbers, money and math
- Every PC gets the same answer, checked on three kinds of machine
- Money that would not fit stops with a clear error

**Before you merge:**
- The math speed limit is still the provisional one you set; you can tighten it later
- You can reverse any choice agents made; each is listed with what changing it would cost

## Details

### What was built

Three public things in the engine's core, all integer-only and usable by a mod through the same public API
the engine itself uses:

- **`Fixed64`**, a Q32.32 fixed-point number (32 bits before the point, 32 after). Add, subtract, negate and
  compare are exact; multiply and divide round to the nearest value with an exact half going to the even
  neighbour, checked against an `Int128` reference. `int` and `long` convert in exactly and out only through
  named calls. Constants `Zero`, `One`, `MinValue`, `MaxValue`, `Epsilon`; the raw bits are reachable;
  `ToString()` prints ten decimal places, culture-invariant, injective. Files: `src/Economicon.Core/Fixed64*.cs`.
- **`DMath`**: `Abs`, `Sign`, `Min`, `Max`, `Clamp` for `long` and for `Fixed64`; `Floor`, `Ceiling`, `Round`
  (half to even) and `Truncate` as the only four ways out to a `long`; `Sqrt` (correctly rounded, proved
  against a `BigInteger` integer square root), `Exp` and `Log` (each within **one unit of the last place**,
  2⁻³², of the true value) and `Pow` (`Exp`'s one unit plus the result's size times the exponent's over 2⁶⁴,
  at most 2⁻³³ of the result; the worst measured over 100,000 pairs was 142,444,144 steps on a result of
  5.66·10¹⁸, which is 2⁻³⁵ of it). Files: `src/Economicon.Core/DMath*.cs`.
- **The money helpers** for `long` minor units: `DMath.Add`, `DMath.Subtract`, `DMath.Multiply` and
  `DMath.Scale(long amount, Fixed64 rate)`, which applies a rate or price and rounds half to even. Exact at
  economy scale: 10¹⁰ units × 10⁸ minor units = 10¹⁸, a sum reaching 10¹⁸, and a rate applied to an amount
  near 10¹⁸. File: `src/Economicon.Core/DMath.Money.cs`.

Nothing wraps. Every operation and function whose true result does not fit throws an `OverflowException`
naming the operation (`Fixed64 multiply`, `DMath.Scale`, …) in Debug and in Release, with
`DivideByZeroException` and `ArgumentOutOfRangeException` where those fit; `Abs` of `MinValue` throws rather
than wrapping. A test per operation pins it at `MaxValue`, `MinValue` and one step inside each.

**Same bits everywhere.** `Fixed64FingerprintTests` runs every operation and function over a generated set
of more than a million inputs per row (edges included), folds the result bits of each row into one constant
and compares it with a constant in the test: 15 `Fixed64` rows and 18 `DMath` rows. CI runs it on Windows
x64, Linux x64 and macOS ARM64 with the same constants. progress.md (T5) shows it turning red on a one-step
change, and the adversarial review reproduced that independently by mutating `Log` by one step.

**No floating point inside.** `NoFloatingPointInFixedMathTests` reads the 13 sources and fails on any
`float`, `double`, `decimal` or `System.Math` use outside the one marked display conversion:

```
$ git grep -nE '\b(float|double|decimal|System\.Math|Math\.[A-Z])' -- \
    src/Economicon.Core/Fixed64*.cs src/Economicon.Core/DMath*.cs | grep -vE ':[0-9]+: *(//|///|\*)'
src/Economicon.Core/Fixed64.Display.cs:44:    public static explicit operator double(Fixed64 value) => value.Raw / (double)RawOne;
```

One hit, and it is the explicit `double` conversion marked "for display only: a label, a chart, a log line a
person reads".

**How to see it working**

```
pwsh -NoProfile -File scripts/check.ps1 -Full
dotnet run -c Release --project src/Economicon.Cli -- bench engine --json
dotnet run --project src/Economicon.Cli -- info --json
```

`bench engine` exits 0 with three scenarios inside their budgets at **0 bytes**, each against its committed
baseline for this PC:

| scenario (one tick) | median | budget | baseline |
|---|---|---|---|
| `engine:fixed-math`: 1,000,000 checked `Fixed64` multiply-and-adds | 1.404 ms | 2.5 ms (tightened from the goal's provisional 6.9 ms) | committed |
| `engine:dmath`: 25,000 calls each of `Sqrt`, `Exp`, `Log`, `Pow` | 4.215 ms | 6.9 ms (the provisional frame, kept; A29) | committed |
| `testmod:pricing` (the mod's own, in-process until the mod loader) | 0.5625 ms | its own | committed |

`engine:fixed-math` reports `produced 192056.1716371523` in `Fixed64.ToString()`'s own form, in the text and
in the JSON. A million checked multiply-and-adds cost **about 1.8x** the same loop on plain wrapping `long`
(1.412 / 0.793 ms, three runs), measured on the owner's PC.

**A mod can use it.** `testmods/TestMod` prices widgets through `Fixed64`, `DMath.Sqrt` and the money
helpers using the public API alone, `WidgetPricingTests` checks one result of each, and the mod brings its
own bench scenario with its own baseline; it earns `171001579522` on the final engine.

### The adversarial review

**Round 1: SHIP**, no blocking finding (progress.md, *Adversary round 1*). It built its own `Int128`,
`BigInteger` and Python `decimal` references and could not break an arithmetic result, a bound, a budget, the
mod's reach, the agent-visible JSON or a guardrail: 2.4 million multiply/divide/`Scale` pairs, 120,000
`Sqrt`, about 134,000 `Exp`/`Log`/`Pow` inputs (holding `Exp` and `Log` to a *stricter* reading of their
bound than the doc states), 607,008 `ToString()` values with no collision, the same fold on 1 thread and on
8, and 16 deliberate mutations each killed by a named test. Its ten notes are non-blocking; each is recorded
in progress.md with what was done. **No disagreements** and **no finding was parked for the owner.**

### Assumptions (reversible; each is in questions.md with its options and what changing it would cost)

- **A1** (plan): Proof that needs your PC or the build server is recorded output, not a test
- **A2** (plan): Research prototypes keep their notes and numbers; the throwaway code is not kept
- **A3** (plan): The same-bits check keeps one fingerprint per operation, so a new one adds a row
- **A4** (plan): The very precise comparison the math functions are checked against does not ship
- **A5** (plan): A number too big to hold stops the run, naming what was being done
- **A6** (plan): Each new scenario's baseline is recorded once, at the end, so none is re-recorded
- **A7** (plan): Until its baseline exists, the speed check reports a scenario as missing one
- **A8** (T2): The number keeps its bits under short, familiar names
- **A9** (T2): The number is split across files by what each file does
- **A10** (T5): The same-bits check draws its million inputs from a counter, in four shapes
- **A11** (T5): The check folds what each input did, not only the number that came out
- **A12** (T6): The speed check's numbers come from a counter, each paired with the one before it
- **A13** (T6): The speed limit for a million sums a tick is pulled in to what the PC measured
- **A14** (T7): Each function is written twice, once per kind of number, not once for both
- **A15** (T7): Asking to keep a number between limits that cross each other stops the run
- **A16** (T7): The same-bits check gets a third stream of numbers, for the one function that takes three
- **A17** (T7): The basic functions are left for the compiler to decide about, unlike the sums
- **A18** (T8): A price becomes a whole count only by asking for it, never by accident
- **A19** (T9): Money and counts get four plainly named calls, and a rate has its own word
- **A20** (T10): The very precise accuracy checks run with the slower set, not on every save
- **A21** (T10): When the comparison cannot tell which value is nearer, it stops instead of guessing
- **A22** (T11): A square root of a negative number stops the run and says so
- **A23** (T11): Each of the four functions gets its own file, under one set of accuracy checks
- **A24** (T12): A power too small to show stops at zero; one too large stops the run
- **A25** (T12): The very precise check of powers uses numbers drawn from the range powers accept
- **A26** (T13): The logarithm keeps far more precision than its own answers need, for powers' sake
- **A27** (T14): A power's accuracy is stated as a rule in the answer's size and the power asked for
- **A28** (T14): A power is defined from zero upwards, and zero to a negative power stops the run
- **A29** (T15): The speed limit for the math functions stays where it was set, at one frame
- **A30** (T16): A price is written with ten places after the point, always
- **A31** (T16): A speed check may report one line about what its run made, as text
- **A32** (T17): Floating point is kept out of the new numbers by a test that reads the sources
- **A33** (T18): The sample mod gets a second speed check, for the numbers on their own
- **A34** (T18): The check that the speed report lists both of the mod's runs goes in the slower set
- **A35** (T19): The speed figures were taken on the part of your PC agents are allowed to use
- **A36** (T19): Two older checks got their first stored figures too, so a run can pass as a whole
- **A37** (T20): Two speed checks now run a small batch, so they finish fast on any machine

### Decision records (progress.md, one line each)

- **T1:** how a checked Q32.32 multiply reaches 128 bits and rounds - `UInt128` multiply with the halves
  recombined by hand, the half added before the range check, measured against three alternatives and
  `Math.BigMul`, which is banned in tier L and was not granted.
- **T3:** the hot operators are marked for aggressive inlining - 3.5x on the multiply, measured.
- **T4:** how a checked, half-to-even divide reaches 128 bits and rounds; and the divide is marked for
  inlining too (11%, measured).
- **T5:** how the million fingerprint inputs are generated - from a counter in four shapes, so no state and
  no file is needed.
- **T6:** how `engine:fixed-math`'s operand pairs are generated; and its budget tightened from the goal's
  provisional 6.9 ms to 2.5 ms on the measurement.
- **T7:** ten concrete methods rather than five generic ones; and where `Clamp`'s third generated value
  comes from.
- **T9:** how the money helpers check their own range; and the names and shape of the four helpers.
- **T10:** what the accuracy tests check the four functions against - a `BigInteger` reference of this
  repo's own, not `double`; and how many bits it carries (a 128-bit fraction) with its own error bound.
- **T11:** how `Sqrt` computes its integer square root, correctly rounded.
- **T12:** how `Exp` is computed (range reduction by logarithms of two, a table, an eight-term series) and
  the error it states.
- **T13:** how `Log` is computed, and that it keeps 2⁻⁹⁶ internally for `Pow`'s sake.
- **T14:** how `Pow` is computed, what it accepts (zero and positive bases; zero to a negative power
  throws), and the error it states as a rule in the result's size and the exponent.
- **T15:** how `engine:dmath`'s arguments are generated and that they cannot leave the four ranges; and that
  its budget stays at the provisional frame (A29).
- **T16:** ten decimal places, always, with the rest folded in half to even; and the carrier for a `Fixed64`
  in `econ`'s JSON.
- **T17:** how floating point is kept out of those sources until the determinism analyzers exist - a test
  that reads them, the two compiler-enforced alternatives priced and left to the owner.
- **T18:** whether the mod's use of these numbers is timed in the scenario it had or one of its own; and the
  batch sizes a pricing tick runs over.
- **T19:** which machine the baselines are recorded under (the processor set the agent job may use) and which
  scenarios get one.
- **T20:** how the two load fixtures stay inside the fast tier's one second - each load takes the size of the
  tick it runs, at 2.9% of `engine:fixed-math`, with the full-size assertions kept in a slow-tier test.

### Owner-controlled files changed, under the goal's grant

- `src/Economicon.Core/PublicAPI.Unshipped.txt`: +53 lines, no line removed or changed. They declare
  `Fixed64` and its operators, conversions, constants and `ToString`; `DMath` and its functions; and the four
  money helpers. This is the only owner-controlled file in the whole diff, which the adversarial review
  checked independently.

### Questions still parked

None. No question in this goal reached the bar for the owner, so no task was ever blocked.

### Follow-ups (not tasks)

From the review:

- `engine:dmath` could report a `produced` line the way `engine:fixed-math` does; its fold is asserted by
  tests and by the fingerprint, but no report prints it.
- `DMathAccuracyTests.AllowedUlps` floors `Pow`'s amplified allowance, so the test is slightly stricter than
  the bound the doc comment states. Safe in that direction; worth making them read alike.
- `Fixed64.GetHashCode()` forwards to `long.GetHashCode()`, which .NET does not promise across runtime
  versions. Nothing depends on it, and no simulation ordering may; folding the raw bits here would close it.
- The compiler-enforced ban on `double`, `float` and `decimal` in simulation assemblies belongs to
  `m1-determinism-analyzers`; T17's test should be deleted when that lands, not left beside it.

From the goal's own tasks, the ones worth the owner's eye:

- **Overflow-checked `long` arithmetic for all tier L projects** (`quality/Economicon.props`) is out of this
  goal's scope by its own *Out* list; the measured cost of the explicit checks is in T1 and T9 if he wants it.
- **A two-word logarithm table would make `Pow` about 3.5 bits more accurate** (worst error from 142,444,144
  steps to 7,709,206) for 512 bytes of table and one more multiply. Nothing here needs it; it would not
  change `Log`'s own answers (T13).
- `DMath.Min(1, 2)` and `DMath.Max(1, 2)` do not compile with a bare `int` literal, because it converts
  implicitly to both `long` and `Fixed64`. `1L` or `(Fixed64)1` is unambiguous (T7).
- `ScratchFolderTests.Dispose_OfAFolderReleasedWhileItWaits_RemovesItWithoutThrowing` is flaky on a loaded
  Windows machine (one full gate in ten today). It is unchanged from `m0-build-guarantees`; the retry belongs
  in `ScratchFolder`.
- `econ bench testmod` still prints `Unknown suite 'testmod'`: there is no route from the verb to a mod's
  assembly until the mod loader (M6), which is why the mod's proof runs in process.
- The missing-baseline message never names `--record`; nothing warns that a baseline was recorded inside the
  agent job; the fast tier's slow-test message prints no fixture name; `Fixed64FingerprintTests` is now
  33 rows wide and its name is narrower than its contents.

### The check

```
pwsh -NoProfile -File scripts/check.ps1        [ok] build 2.4s  [ok] tests (fast) 5.8s  [ok] guard scan 2.2s  GREEN in 10.3s
pwsh -NoProfile -File scripts/check.ps1 -Full  [ok] build 2.4s  [ok] tests (all) 85.1s  [ok] guard scan 2.2s  GREEN in 89.7s
```

The goal costs the full gate **+12.4 s** and the fast gate **+3.9 s** against its base on `main`, measured in
interleaved pairs; 1.8 s of the full gate's growth is the guard scan diffing the branch and drops back once
this merges (T20). `../tradegame-game` built against this worktree is `GREEN in 7.4s` with no file in that
repo changed. CI on the branch's code commit `f7a0bef` is green on all four jobs -
`check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot`
(<https://github.com/tgg12321/economicon/actions/runs/48148388971>); three docs-only pushes after it had
their macOS job cancelled in GitHub's hosted queue with no step run, and one of them
(<https://github.com/tgg12321/economicon/actions/runs/48161715881>) is green on all four again. This pull
request runs the whole matrix once more on a code tree that has not moved since `f7a0bef`.
