# Same-result math for decimal numbers

## For the owner
**What changed for you:**
- Sines, powers and logarithms that game and mod code can use
- The same answers on Windows, Linux and Mac, checked on every push
- The system versions blocked in game code, pointing at these instead

**Before you merge:**
- The speed report exits with an error from two older checks, not from this work
- Two choices below are marked for your review; you can reverse any of them

## Details

### What was built

A new tier A engine library, `Economicon.FloatMath`, whose public static class `FMath` gives eleven `double`
functions (`Sin`, `Cos`, `Tan`, `SinCos`, `Asin`, `Acos`, `Atan2`, `Exp`, `Log`, `Log10`, `Pow`) and seven
`float` ones (`Sin`, `Cos`, `Acos`, `Exp`, `Log`, `Log10`, `Pow`) - exactly the transcendentals the TradeGame
planet simulation calls, and nothing else. Every one is built from IEEE 754 +, -, *, /, `double.Sqrt`,
comparisons, exact conversions and bit reinterpretation alone, in source order: no fused multiply-add, no
`System.Math`, no vector or hardware intrinsics, no native call, no table built at run time. A source-reading
test enumerates every file of the library recursively and fails on any operation outside that set. Angles are
reduced by quarter turns with integer arithmetic against a 1,280-bit table of 2/pi, so trigonometry is exact
for every finite argument up to `double.MaxValue`. `Pow` carries its logarithm and exponential in
double-double pairs. The `float` functions run the proven `double` core and round once.

Every function is faithfully rounded (within 1 last place) against a test-only `BigInteger`-backed reference
that never touches `System.Math`; the seven `float` functions all came in at 0.5 last places, i.e. correctly
rounded on every input sampled. Each has a committed result-bits fingerprint over 1,000,000 inputs, an
allocation test showing 0 bytes, and special-value tests following IEEE 754-2019 section 9.2 and C Annex F,
with one NaN bit pattern (`FFF8000000000000`) whatever the input NaN and whatever the CPU. The engine trail
carries `engine:float-math` and `engine:kept-math` sections, so CI's three OS jobs and the NativeAOT job
compare the bits across machines with no workflow change.

**To see it working:**
- `pwsh -NoProfile -File scripts/check.ps1 -Full` - the whole gate, slow tier included.
- `dotnet run --project src/Economicon.Cli -- hash-trail engine --json` - the cross-machine bit comparison;
  `engine:float-math` and `engine:kept-math` are this goal's sections.
- `dotnet run --project src/Economicon.Cli -- bench engine --json` - the two scenarios
  `engine:decimal-math-double` (4.78 ms a tick, 0 bytes) and `engine:decimal-math-float` (2.91 ms, 0 bytes).
- `dotnet run --project src/Economicon.Cli -- run scenarios/single-machine/decimal-load.json --threads 1 --json`
  then `econ inspect` on its snapshot - the tier A module's eroded height grid, computed through all seven
  `float` functions.
- `git grep -i testmod -- src/` - empty: no engine file names the test mod.

**Accuracy, worst error found per function** (last places, against the test reference, slow sweeps of 100,000
inputs or pairs): `double` - `Exp` 0.8257, `Log` 0.6354, `Log10` 0.6045, `Pow` 0.7228, `Sin` 0.7401,
`Cos` 0.7418, `Tan` 0.8572, `Asin` 0.5000, `Acos` 0.5002, `Atan2` 0.6475. `float` - all seven at 0.5
(`Exp`, `Log`, `Log10`, `Pow`, `Sin`, `Cos`, `Acos`), which is correctly rounded.

**Speed, per call on the owner's PC in Release** (median of 21 batches of 100,000): `Exp` 44.5 ns, `Log`
56.6 ns, `Sin` 30.7 ns, `Cos` 27.5 ns, `Tan` 47.5 ns, `SinCos` 46.1 ns, `Asin` 58.0 ns, `Acos` 69.5 ns,
`Atan2` 50.4 ns, `Pow` 85.0 ns - averaging 51.6 ns against the goal's provisional 63 ns a call. Under
`econ bench`, per-function medians a tick (10,000 calls each) run from `exp` 91.2 us to `pow` 853.0 us
(`double`); both scenarios hold their budget at exactly 0 bytes a tick, with their first baseline for this PC
committed.

**The bans.** `quality/BannedSymbols.Sim.txt` now also refuses, in tier L and tier A, the transcendental and
estimate members of `System.Double`, `System.Single` and `System.Half`, the transcendental members of
`Vector64`, `Vector128`, `Vector256`, `Vector512` and `Vector<T>`, the `System.Numerics` members that use
system trigonometry, the generic-math interfaces that reach the same functions, and the whole
`System.Runtime.Intrinsics.X86` and `System.Runtime.Intrinsics.Arm` namespaces. Each family has a build test
proving a tier A assembly that calls it fails with a message naming `FMath`. The members tier A keeps
(`double.Sqrt`, `Abs`, `Min`, `Max`, `Clamp`, `Floor`, `Ceiling`, `Round`, `CopySign`, `IsFinite`, `IsNaN`,
bit conversion) are compared across machines by the `engine:kept-math` trail section. Tier L still cannot call
`FMath`, with a test.

### The final adversary verdict

**Round 2: SHIP, no findings.** Round 1 (commit `f9d66d04`) returned FIX FIRST on one blocking finding - the
"basic operations only" source guard enumerated only the library's top folder, so a file one folder down was
never scanned and a hardware fused multiply-add there went unnoticed. That became T11 and is fixed: the scan
is recursive, a probe test reaches a subfolder, and the two intrinsics namespaces are banned as a second line
of defence. Round 2 confirmed each half with a revert probe (reverting the recursion turns the probe test red
on all three assertions; removing the ban lines turns the tier A analyzer test red on four) and probed the
new `bin`/`obj` exclusion for holes, finding none - a nested `Kernels/obj/` file is compiled and is scanned,
and a folder merely containing `bin` or `obj` in its name is not excluded.

**Disagreements recorded, not acted on** (both from round 1): the adversary read status.md's
`**Updated:** 2026-12-17T00:02:00Z` as ahead of the date - it was not, the field is ISO 8601 UTC and UTC had
passed midnight while the local date was still 2026-12-16. And it noted that the kept `System.Math` members
are proved by trail rows in `src/Economicon.Cli/KeptMathRows.cs` rather than inside `FingerprintTests.cs` as
goal.md's letter asks; the trail is the stronger proof because it is what CI compares across the four
machines (decision record under T8). No change to either.

**Risks it logged, no action asked:** the seven `float` functions were checked against the repo's own oracle
and by construction from the proven `double` layer, not re-derived against the adversary's independent one;
tier A sameness is promised within a CPU family and proved on four CI runners, so a different x64
microarchitecture would surface only as a trail mismatch; the source guard is a text scan, so a route hidden
behind an alias or a `using static` would not be seen, with the analyzer ban as the backstop.

### Assumptions made (reverse any of them)

- **A1** (T9): the speed check's starting point is recorded once, after all the functions work, not per task.
- **A2** (T1, **owner review**): the number tables are worked out here, not taken from another library - no
  outside code or notice enters the repo.
- **A3** (T1): one rounding per operation is checked on every machine through the engine trail, rather than by
  a second mechanism.
- **A4** (T1): every function returns one single NaN value, written as a constant, so the CPU's own default
  NaN never escapes.
- **A5** (T2): the set of functions is called the float maths library (`Economicon.FloatMath`), with `FMath` as
  the short name beside the engine's `DMath`.
- **A6** (T2, **owner review**): the test reference holds its numbers as a wide floating point (a 256-bit
  significand) rather than the wide fixed point goal.md suggested, because fixed point cannot carry
  `double.MaxValue` and subnormals in one format.
- **A7** (T3): the number tables are the plain series, cut where the terms stop mattering, rather than a
  minimax fit.
- **A8** (T4): the power carries its own wider logarithm, so the plain `Log` stays fast.
- **A9** (T4): the power is accurate to within one last place, not to the nearest value (faithful, not
  correctly rounded).
- **A10** (T5): angles are reduced with whole-number arithmetic, which is exact on every machine.
- **A11** (T5): the tangent is the sine divided by the cosine, both carried wider than a result.
- **A12** (T7): the `float` functions share one file of their own, not one file each.
- **A13** (T9): each function's own time rides the per-system channel the speed report already has.
- **A14** (T10): each proof world's ending number is recorded, so a dropped function turns a test red.

### Decision records in progress.md

- T1: how each function is reduced, approximated and where its coefficients come from (fdlibm, musl,
  CORE-MATH and LLVM libc read for their error bounds; nothing copied).
- T1: proving the JIT neither contracts `a*b+c` nor widens `float`/`double`, on x64 and ARM64, JIT and
  NativeAOT, with a test that pins the unfused bits.
- T1: the members T8 bans and the members tier A keeps, listed from the .NET 10 reference assemblies.
- T1: which NaN the functions return (`FFF8000000000000`, since x64 and ARM64 default NaNs differ).
- T2: the reference's number format and precision (256-bit significand wide floating point).
- T2: how much the reference may be off by (its stated uncertainty, per function).
- T3: fitted coefficients or the exact series truncated - the series, for provability.
- T3: how `Log10` is computed (`Log` times a constant pair).
- T4: where the extra precision for `Pow` comes from (double-double logarithm and exponential steps).
- T4: faithful rounding for `Pow`, not correct rounding.
- T5: how the argument is reduced by quarter turns (integer arithmetic over a 2/pi bit table).
- T5: how sine and cosine are approximated inside a quarter turn.
- T6: how the arc tangent's argument is reduced.
- T6: how legs of very different sizes are divided in `Atan2`.
- T7: how the `float` functions are computed (the proven `double` core, narrowed once).
- T8: how to stop generic math reaching the same functions.
- T8: one trail row a width, not one a member.
- T8, in one line each: NaN is kept out of the kept-math rows; one fixture project per banned family; the
  failure assertions use distinct error codes; the fast list tests live in the analyzer test project; the kept
  list and the fixture that proves it cannot drift apart.
- T9: how each function's own time is reported (the existing per-system channel).
- T9: the two budgets.
- T11: the source guard scans every folder, leaving out only the build's own `bin` and `obj`; the hardware
  intrinsics are banned as whole namespaces, since every type in them is one CPU's instruction set.

### Notes for review in the full check (each with its reason)

- `tests : test removed or renamed: Run_OfTheShippedDecimalScenario_OnOneThreadAndOnEight_ReachesTheSameHashes`
  - renamed to `Run_OfTheShippedDecimalScenarioTwice_ReachesTheSameHashes` and widened with a second
  `[TestCase]`, so it now also covers the same seed run twice at one thread count. Nothing loosened; the old
  one-against-eight case is still there (T10).
- `.github/macos-gate.slnf : changed (CI)` - the new library and its test project had to be added to the
  macOS gate's solution filter, as every project is (T3).
- `quality/BannedSymbols.Sim.txt : changed (quality settings)` - the change itself; goal.md names the file
  under the files this goal may change. No ban was removed, and a test asserts all 18 earlier bans are still
  listed (T8, T11).
- `src/Economicon.FloatMath/PublicAPI.Shipped.txt : changed (the declared public API)` - a new project needs
  the file to exist for the public API analyzer (T3).
- `src/Economicon.FloatMath/PublicAPI.Unshipped.txt : changed (the declared public API)` - one line per new
  public overload; the analyzer fails the build until a new member is declared there (T3, T7).

### Questions still parked

None. The goal's one question (Q1, whether the owner's approval could be landed on `main` so the guard scan
goes green) was answered on 2026-12-15 and the approval commit is on `main`.

### Follow-ups (not this goal)

- `econ bench engine --json` exits 1 on this PC with `passed 43 failed 2`, from two pre-existing relative-cost
  allowances unrelated to this goal (`engine:core-load-invariants` and `engine:core-load-invariants-off`, both
  15-20% *faster* than their own baselines). This is the error code the owner will see; nothing this goal
  built fails.
- `econ bench` has no per-scenario filter, so measuring one scenario means running the whole suite. The
  adversary rates this higher than its one line suggests: a real regression in the two new scenarios could be
  mistaken for "the usual two failures". A `--only <scenario>` would fix both.
- The `Vector2`, `Vector3` and `Vector4` members sit outside the ban list goal.md enumerated; the namespaces
  and families that matter are closed, these are not.
- `tests/Economicon.Quality.Tests/EngineSources.cs` enumerates recursively without leaving out `bin` and
  `obj`; its callers filter by type declaration, so nothing is wrong today.
- The ban list is generated but not regenerated: nothing re-runs the documentation-id dumper when .NET adds a
  member. The list tests cover the `double`, `float`, `Half` and generic-math cases; the vector types have no
  equivalent test.
- The fast gate's 3-seconds-per-test duration guard is load-sensitive: under contention it goes red on
  different pre-existing CLI and save tests, none of them from this goal. Seen in both adversary rounds.
- A world-start probe for flush-to-zero, denormals-are-zero and the rounding mode (about 20 lines) is the only
  way managed code can notice native code having changed the FPU for its thread.
- The suite's hand-written baseline seeding list breaks CI about twenty-five minutes into a run whenever a
  goal adds a scenario; seeding it from `engine.Scenarios()` would end that.
- `float` `Tan`, `Asin` and `Atan2` are deliberately out of scope; each is one narrowing line plus its tests
  when a caller needs one.
- Smaller ones logged in progress.md: `Exp`'s loose guards stated as exact constants, the `pow` trail row
  dropping its left input's sign, `Acos` taking its half turn off before the kernel (worth about 2 ns), the
  two slow coverage tests walking the million angles twice, `SingleArguments` duplicating the shape of
  `Arguments`, `Quotient` moving beside `WideProduct` if `Atan2` wants it, `KnownValues`' 115 digits having no
  third automated source, `FixtureProject` depending on no stray `Directory.Build.*` under `tmp/`, and the
  mod world having no field picture of its ice.

### The checks

`pwsh -NoProfile -File scripts/check.ps1 -Full`: **GREEN in 831.0s** (build 40.1s, all tests 787.9s, guard
scan 3.0s), five notes for review, all listed above with their reasons. In `../tradegame-game` on `main` at
`89dfc51`, built against this worktree: **GREEN in 7.7s**, `git status --porcelain` empty before and after -
no file in that repo changed. CI on the branch head: green.
