# Numbers that give the same bits on every machine: `Fixed64`, `DMath` and money that never wraps

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-07 by Claude from the approved epic's Breakdown, approved under the owner's delegation of children that follow the epic. The two choices the epic reserved for the owner were made by him on 2026-12-07: `Fixed64` rounds to nearest, ties to even; `DMath` ships the basics, `Sqrt`, `Exp`, `Log` and `Pow`
- **Amended:** 2026-12-07 by the owner: a plain-language *For the owner* section is added for him to read, and agents ask him only about choices that clear the new bar (workflow doc, *Stop for the owner*); his two decisions (rounding to nearest, ties to even; the `DMath` list, other functions out) stay recorded and leave *Owner decides*
- **Parent:** m1-core-sim-runtime
- **Repo:** economicon

## For the owner
**Name:** Exact numbers and money on every PC
**Summary:** Gives the engine its own numbers for prices, rates and money, so every PC and every player gets exactly the same result. Money can never silently overflow; it stops with a clear error. Speed is measured first, before anything is built on it.
**You'll get:**
- Same results on Windows, Linux and Mac, checked automatically
- Exact money totals up to a billion billion, with no silent overflow
- Square roots, powers and similar math, checked for accuracy
- Mods can use the same numbers and math as the engine

## Why
Every tier L number must come out bit for bit the same on Windows, Linux and macOS, on x64 and ARM64, JIT
and NativeAOT (design §5). `float` and `double` do not promise that, and `System.Math` is already banned in
simulation assemblies, so today tier L code has no fractions and no math functions at all. Design §5 gives
the answer: counts and money as `long`, prices, rates and ratios as `Fixed64` (Q32.32: 32 bits before the
point, 32 after), and `DMath` for the functions. Design risk 8 says fixed point may be too slow, too small or
too awkward for game logic; this goal measures that before anything is built on it, as design §5 asks.

## Done when
- [ ] **`Fixed64` arithmetic.** A public `Fixed64` struct in `Economicon.Core` holds a Q32.32 value. Tests
      show: add, subtract, negate and compare are exact; multiply and divide round to the nearest value, an
      exact half going to the even neighbour, checked by tests at exact halves both ways, for positive and
      negative results, against a reference computed with `Int128` or `BigInteger`; a `long` or `int`
      converts in exactly; converting out to `long` happens only through named calls (floor, ceiling,
      round half to even, truncate).
- [ ] **Never wraps.** Every `Fixed64` operation and every `DMath` function whose true result does not fit
      throws an exception whose message names the operation (for example `Fixed64 multiply`), in Debug and
      in Release. Division by zero and `Sqrt` or `Log` of a value they do not accept throw the same way. A
      test per operation proves it at the edges: `MaxValue`, `MinValue`, and one step inside each.
- [ ] **Money helpers.** Public helpers add, subtract and multiply `long` counts and money, and multiply a
      `long` amount by a `Fixed64` rate or price into a `long` (rounded half to even). Tests at the
      economy-scale sizes get exact results: 10,000,000,000 units × 100,000,000 minor units (1,000,000.00)
      = 10¹⁸; a sum of values reaching 10¹⁸; and a `Fixed64` rate applied to an amount near 10¹⁸. Every
      helper whose result does not fit in a `long` throws naming the operation, in every build.
- [ ] **`DMath`.** A public `DMath` class gives, for `long` and for `Fixed64`: `Abs`, `Sign`, `Min`, `Max`,
      `Clamp`; for `Fixed64` also `Floor`, `Ceiling`, `Round` (half to even), `Truncate`, `Sqrt` (correctly
      rounded), `Exp`, `Log` and `Pow`. Each of `Exp`, `Log` and `Pow` states its largest error in units of
      the last place (2⁻³²) in its doc comment, and a test checks at least 100,000 inputs spread over its
      whole accepted range against a reference more precise than `Fixed64` (not `double`), and fails above
      that error. `Abs` of the smallest value throws instead of wrapping.
- [ ] **Same bits everywhere.** A test runs every `Fixed64` operation and `DMath` function over a fixed set
      of at least 1,000,000 generated inputs (edges included), folds the result bits into one fingerprint
      and compares it with a constant in the test. CI runs it on Windows x64, Linux x64 and macOS ARM64,
      all green with the same constant. progress.md shows the test turning red when one function's result
      is changed by one step.
- [ ] **No floating point inside.** No `float`, `double`, `decimal` or `System.Math` call in `Fixed64`,
      `DMath` or the money helpers (`git grep` in the summary shows it). The one exception: an explicit
      conversion to `double` for display, marked as such.
- [ ] **Benchmarks.** `econ bench` has the scenarios in *Performance*; on the owner's PC in Release each
      exits 0 within its budget at exactly 0 bytes, and each has a committed baseline for that PC. The
      numbers, and the 1,000,000-multiply time against the same loop on plain `long`, are in progress.md.
- [ ] **A mod can use it.** `testmods/TestMod` uses `Fixed64`, `DMath` and a money helper through the public
      API alone; a test of TestMod's code checks one result of each, and TestMod adds its own bench scenario
      that uses them, reported by `econ bench` with its own baseline.
- [ ] **Visible.** `Fixed64.ToString()` prints the value in decimal, culture-invariant, with enough digits
      that two different values never print the same; the JSON `econ` writes uses that form. A test checks
      both, under a culture that writes a decimal comma.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built
      against this worktree, with no file in that repo changed. CI on the goal branch is green: the three
      OS jobs and the NativeAOT job.

## Scope
**In:**
- `Fixed64` (Q32.32) with operators, comparisons, conversions from `int`/`long` and out through named
  calls, constants (`Zero`, `One`, `MinValue`, `MaxValue`, and the smallest step), access to its raw bits,
  `ToString`, and its declared public API.
- The money helpers for `long`.
- `DMath` with the functions listed in *Done when*, for the types listed there.
- The economy-scale tests, the cross-machine fingerprint test, the accuracy tests.
- The `econ bench` scenarios in *Performance* and their baselines for the owner's PC.
- TestMod's use of all three and its scenario.
- Decision records for: how multiply and divide get their 128-bit intermediate and round, how `Exp`, `Log`
  and `Pow` are computed (method, table sizes, error bound), the reference used to check them, and where the
  types live.

**Out:**
- `Sin`, `Cos`, `Atan2` and any other function not listed (owner, 2026-12-07: added by a later goal that
  needs them).
- `DMath` for `double` (tier A transcendentals, design §5). Nothing in M1 is tier A.
- Converting from `float` or `double` into `Fixed64`, and parsing text into `Fixed64` (content in M3 will
  need parsing; it is built there).
- Turning on overflow checks for all `long` arithmetic in tier L projects. That is a setting in
  `quality/Economicon.props`, not granted; if agents find it worth it, it is a follow-up for the owner with
  its measured cost.
- The JIT-versus-NativeAOT comparison of the fingerprint. `m1-acceptance` wires every cross-build check
  into CI. The arithmetic here is integer-only, which both compilers must treat the same.
- The custom analyzers (`m1-determinism-analyzers`). Until then the rules in `.claude/rules/determinism.md`
  apply by review.
- The random generator and IDs (`m1-rng-ids`).
- Any change to `tradegame-game`.

## Decisions already made
- **Q32.32 for prices, rates and ratios; `long` for counts and money in minor units** (design §5).
- **Rounding:** to nearest, ties to even, for every `Fixed64` result that is not exact: multiply, divide,
  the money helper that applies a rate, `Round`, `Sqrt`, `Exp`, `Log`, `Pow` (owner, 2026-12-07).
- **`DMath` ships** `Abs`, `Sign`, `Min`, `Max`, `Clamp`, `Floor`, `Ceiling`, `Round`, `Truncate`, `Sqrt`,
  `Exp`, `Log`, `Pow` (owner, 2026-12-07).
- **Overflow always fails, never wraps, in every build** (epic, *Done when*). The failure is an exception
  naming the operation.
- **Economy-scale sizes:** sums and products up to 10¹⁸ minor units (owner, 2026-12-06).
- **Tier L, integer-only, no static mutable state** (design §5, principle 4). Lookup tables, if any, are
  read-only and their contents fixed in source.
- **No new package** (design §11). We build these ourselves.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art is evidence
  for trade-offs, never copied.

## Approach
Measure first: a spike times 1,000,000 checked Q32.32 multiply-and-add against the budget before the type's
whole surface is built, so a fixed-point design that cannot meet it is found on day one. Then the exact
operations, then the money helpers and the economy-scale tests, then `DMath` from the exact functions to
the approximated ones, each with its accuracy test before its implementation. The fingerprint test lands
early and grows with each function, so CI checks the three machines from the first operation on.
Rejected: adopting a fixed-point library (design §11; and the ones found differ in format or rounding);
`decimal` (not fixed-point, slower, and its rounding is not ours to choose).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D) by `econ bench`, Release build, one thread, exactly 0 bytes
per tick after warm-up.

| Scenario (one tick) | Budget | Where the number comes from |
|---------------------|--------|-----------------------------|
| `fixed-math`: 1,000,000 overflow-checked `Fixed64` multiply-and-add | median ≤ 6.9 ms | epic, provisional (owner, 2026-12-06) |
| `dmath`: 25,000 calls each of `Sqrt`, `Exp`, `Log` and `Pow` (100,000 calls) | median ≤ 6.9 ms | provisional, set under the owner's delegation without a measurement (about 69 ns a call); agents tighten it from the spike |

Provisional budgets follow the epic's rule: agents may tighten one from their measurements, never loosen
it. One that cannot be met is parked as a question with the measurements, and tasks that do not depend on
it go on. Developer loop: no new limit; each fast test stays within the gate's 1 s (the 100,000-input
accuracy runs and the 1,000,000-input fingerprint go in the slow tier if they need to). The summary states
the full gate's time before and after.

## Moddability
No content until M3, no mod loader until M6. A C# mod reaches exactly what the engine's own code reaches:
`Fixed64`, `DMath` and the money helpers are public types in `Economicon.Core`, with the same overflow
failures and rounding. A mod adds its own bench scenario that uses them, with its own budget and baseline.
Nothing here is a number a game or mod would tune. No hooks, callbacks or options for modders. Proof: the
*Done when* item "A mod can use it".

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** internal naming, namespaces and file layout; public
member names beyond those listed; the exception type (default: `OverflowException`, plus
`DivideByZeroException` and `ArgumentOutOfRangeException` where they fit); how multiply and divide reach
128 bits; the algorithms and any tables for `Sqrt`, `Exp`, `Log`, `Pow`, and the error bound each states
(as tight as the method gives, within the budget); what `Pow` accepts (negative bases, integer exponents);
the reference used in accuracy tests; how the fingerprint inputs are generated; how many digits
`ToString` prints; the names and shape of the money helpers; whether the `fixed-math` scenario reports
extra numbers.
**Owner decides (park in questions.md):** loosening any budget; re-recording a baseline; any package; any
owner-controlled file not granted below; anything that weakens a check; any departure from the design doc.

## Owner files this goal may change
- `src/**/PublicAPI.*.txt`: declare `Fixed64`, `DMath`, the money helpers and any new public member the
  scenarios need

## Risks and unknowns
- **Speed of a checked 128-bit multiply.** `Math.BigMul` and `Int128` should compile to one instruction pair
  on x64 and ARM64, but the overflow check and rounding add branches. The first task measures it.
- **Accuracy of `Exp`, `Log`, `Pow` near the ends of the range.** `Exp` overflows above about 21.4 and
  underflows to 0 below about -22.2; `Pow` combines two approximations and its error grows with the result.
  The error bound must be measured, not assumed.
- **The reference for accuracy tests.** `double` has 53 bits, `Fixed64` 64, so `double` cannot check the
  last bits of a large value. `BigInteger`-based series are slow; the test tier matters.
- **`System.Math` is banned in tier L.** `Math.BigMul` sits on the banned type; using it needs a way past
  the ban that `quality/approved-exceptions.txt` grants, which only the owner can change. Check early;
  `Int128` or `UInt128` multiply may avoid it.
- **The fingerprint constant** must be computed once and checked on all three CI machines; a wrong constant
  on the first push fails all three the same way, which is the right failure.
- **Context size.** Plan each research spike and its implementation as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the
   suite): exit 0, `fixed-math`, `dmath` and TestMod's scenario listed with their numbers and baselines.
3. Read in `work/m1-fixed-math/progress.md`: the multiply spike, each function's error bound, the
   fingerprint turning red on a one-step change, and the decision records.
4. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
