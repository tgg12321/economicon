# Progress

## 2026-12-15, planning: planned 10 tasks

Ten tasks rather than the usual six to eight, for the reason goal.md gives itself ("About 10 tasks", *Risks and
unknowns*: "Plan each function family, the bans, the reference and the bench as separate tasks"). The work is
four independent pieces of machinery (the spike and the fused-arithmetic test, the wide test reference, the
library with its source and fingerprint tests, the ban list) plus four function families, each of which is a
session's worth of method, coefficients, accuracy, special values, fingerprint and allocation tests. Grouping
any two families into one task would put two sets of approximations and two sets of accuracy runs in one
session, which is the context size the goal warns about.

Order and why:

- **T1 first, as a spike of its own.** Every function in the goal rests on plain `float` and `double`
  arithmetic being neither contracted into a fused multiply-add nor evaluated wider. If that were false no
  function here could keep its promise, so the risk is big enough to prove before any function is written
  (plan-goal step 3). The fused-arithmetic test ships with the spike so the record is backed by a test. T1 also
  produces the two lists the rest of the goal consumes: the members to ban (T8) and the planet simulation's
  input ranges (T3 to T7, T9).
- **T2 before every accuracy test.** The reference is test-only and independent of the library, so it can be
  built while the library does not exist yet, and nothing after it can claim an error bound without it.
- **T3 creates the library** (the owner has answered where it lives) together with the first function family,
  so no task is a layer with nothing working on top of it. `Exp`, `Log` and `Log10` are one task because they
  share the scaling by a power of two and the split of ln 2, and `Log10` is `Log` times a constant pair.
- **T4 to T7, one function family each,** hardest first after the shared machinery exists: `Pow` (T4) is the
  budget risk, trigonometry with exact reduction over the whole range (T5) is the accuracy risk, the inverse
  functions (T6) sit next to T5 in the same area, and the seven `float` functions (T7) come last because each
  mirrors a `double` function already proved.
- **T8 (the bans) after T3,** because the ban messages have to name the real class, and before T9 so the game
  repo is checked against the final ban list.
- **T9 (the bench) after every function exists,** so the baseline is recorded once for a finished scenario and
  never re-recorded, which would be the owner's call (questions.md, A1). "Measure early" is kept by taking the
  per-call time of every function in its own task, from T4 on.
- **T10 last**, the only task that waits on `m2-tier-a-stores` reaching `main`; everything else runs without it.

No task needs a process file. The owner files the plan expects to change are the ones goal.md grants:
`Economicon.slnx` and the new project file plus `PublicAPI.Unshipped.txt` (T3), `.github/workflows/ci.yml` if
the NativeAOT job does not already cover the fused-arithmetic check (T1), `quality/BannedSymbols.Sim.txt` (T8),
and `benchmarks/baselines.jsonl` with any affected `.verified.*` golden (T9).

Machinery the plan found and expects to be reused rather than rebuilt: `tests/Economicon.Core.Tests/
AccuracyReference*.cs` (a `BigInteger` fixed-point reference at 128 fraction bits with a stated uncertainty),
`tests/Economicon.Core.Tests/Fixed64FingerprintTests.cs` (a slow full fold with a fast-tier sample of the same
inputs), `tests/Economicon.Quality.Tests/NoFloatingPointInFixedMathTests.cs` (a test that reads sources),
`tests/Economicon.Quality.Tests/SimBannedCallTests.cs` (a fixture build that must fail with only RS0030), and
`src/Economicon.Cli/EngineTrail.cs` with `NumberRows.cs`, where a new section is compared by the three OS jobs,
the NativeAOT job and the compare-trails job with no workflow change.

## 2026-12-15 - planning: the gate is red for a reason outside the plan

The fast check is green on build and tests and red on the guard scan, for `work/m2-decimal-math/goal.md`:
the approval (`953f46de`, owner, 2026-12-15, `draft` to `approved`) was committed on this branch, while
`origin/main` still carries the draft. `check.ps1`'s `Test-OwnGoalStatement` only exempts a goal statement the
branch itself introduced, and `main` already has this file at the merge base, so any difference from `main`
counts as a change. No agent action fixes it (goal.md is the owner's, pushing to `main` is blocked), so it is
parked as Q1 and T1 and T2 carry `blocked_by: "Q1"`; every later task depends on one of them, so the goal
waits. The plan itself is unaffected - nothing in it touches goal.md.

## 2026-12-15 - T1: the spike

Q1 answered (the owner put the approval on `main`, merged here as `cad0f4e6`); T1 and T2 unblocked. T1 is the
spike that fixes the ground every later task stands on: that one rounding per operation is what this machine
actually does, which members tier A may not touch, which NaN the functions return, and which inputs the
planet simulation reaches. The five acceptance items are answered in the five records below.

Code: `src/Economicon.Cli/UnfusedArithmetic.cs` and `UnfusedCase.cs` (new), the new first section of
`src/Economicon.Cli/EngineTrail.cs`, and the tests `UnfusedArithmeticTests.cs` (8) and `ArithmeticNaNTests.cs`
(3). Placed in `Economicon.Cli` because it has no `<EconomiconSimTier>` (so `double` and `FusedMultiplyAdd`
are legal; `Economicon.Core` is tier L where ECON0100 bans `double`), no PublicAPI analyzer to churn, and it
is the assembly the NativeAOT CI job publishes as `econ`. No tier A assembly exists yet - T3 creates it, and
the cases move there with the library.

Evidence: `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 35.1s` (build 11.6s, tests (fast) 21.5s,
guard scan 2.1s), no "Notes for review" lines. Debug: `UnfusedArithmetic` 8/8, `ArithmeticNaN` 3/3,
`EngineTrail|TestModTrail` 31/31. Release: `UnfusedArithmetic|ArithmeticNaN` 11/11 - that is acceptance 3's
Debug-and-Release requirement.

Looked at it through the CLI, not only the tests:
`dotnet run -c Release --project src/Economicon.Cli -- hash-trail engine --out tmp/trail.txt --json` reports
`engine:unfused` first with 4 lines and fingerprint `f110dd9843c25426`, and the four lines read

```
engine:unfused multiply-add-double 3ff0000000000001 3ff0000000000001 bff0000000000002 ok 0000000000000000
engine:unfused multiply-add-double 3ff0000000000001 3ff0000000000001 3ca0000000000000 ok 3ff0000000000002
engine:unfused multiply-add-single 000000003f800001 000000003f800001 00000000bf800002 ok 0000000000000000
engine:unfused multiply-add-single 000000003f800001 000000003f800001 0000000033800000 ok 000000003f800002
```

A fused machine would print `3970000000000000`, `3ff0000000000003`, `0000000028800000`, `000000003f800003`
instead. The two `float` cases catch excess intermediate precision as well as fusion: keeping `1 + 2^-23`
squared as a `double` across the add leaves the same `2^-46` standing that the fused answer leaves.

Reason for a change that needs one: `EngineTrail.cs` carried a convention that new sections go last "so that
the sections above write the same bytes at the same offsets as before it existed". The unfused section is
inserted **first** anyway, knowingly shifting every later section's byte offsets. Nothing committed pins those
offsets (`compare-trails` only compares trails built from the same commit, and no `.verified.*` file records
the engine trail), and a machine that disagrees about plain multiply-and-add disagrees about every number
below it - naming that in the first line beats naming it as a broken fixed-point fingerprint 2000 lines down.

### Decision: how each function is reduced, approximated and where its coefficients come from (T1, 2026-12-15)

**Question:** for each of the 18 functions in scope, what argument reduction, what approximating form and
degree, and where do the coefficients come from?

**Options for the coefficients, which is the part with a real trade-off:**
- *Take published coefficients from a library whose licence allows reuse with the notice kept.* fdlibm's
  notice ("Permission to use, copy, modify, and distribute this software is freely granted, provided that this
  notice is preserved.") and CORE-MATH's MIT and ARM optimized-routines' "MIT OR Apache-2.0 WITH
  LLVM-exception" all permit it with attribution, and all three are AGPL-compatible. It is also the cheapest
  path to a known error bound, because the bound was measured against those exact coefficients. But goal.md's
  notes say porting an outside library's code is the owner's decision, and a coefficient table is the part of
  a libm that is the library, so this is parked territory, not an agent's call.
- *Fit our own minimax coefficients here, with the fit itself as a test.* A Remez implementation in the test
  project (never in tier A), working in `BigInteger` fixed point, emits each coefficient as an exact `double`
  bit pattern; the committed table is checked by a test that re-runs the fit and compares bit for bit, and a
  second test evaluates the committed polynomial against the `BigInteger` reference over the whole reduction
  interval and asserts the claimed polynomial error bound. Costs the Remez code and the fit time, but owes
  nobody a notice, and the bound is then measured on our own coefficients rather than inherited.

**Sources** (all opened this session; licence seen for each):
- fdlibm 5.3 - `netlib.org/fdlibm/readme`, `e_exp.c`, `e_log.c`, `k_rem_pio2.c`. No SPDX; the per-file notice
  above, copyright Sun Microsystems (2004 for `e_exp.c`, 1993 for `e_log.c` and `k_rem_pio2.c`). Readme claims
  "reference quality (below one ulp for major functions like sin,cos,exp,log)" and records "5.3: Worst error
  0.96 ulp" for tan. The readme also lists as "NOT FIXED YET" that its pointer-bashing idiom
  (`*(1+(int*)&t1) = 0;`) is not standard C and can miscompile - a reason not to transliterate it even if the
  owner allowed a port.
- Java - `docs.oracle.com/en/java/javase/21/docs/api/java.base/java/lang/StrictMath.html` and `Math.html`.
  `StrictMath` "is defined with respect to fdlibm version 5.3" using the `e`-prefixed files. `Math` states, for
  exp, log, log10, sin, cos, tan, asin, acos and atan: "The computed result must be within 1 ulp of the exact
  result. Results must be semi-monotonic."
- CORE-MATH - `core-math.gitlabpages.inria.fr`. "Available CORE-MATH functions (under MIT license)";
  "correct rounding is claimed for all IEEE-754 rounding modes"; binary32 univariate functions proved by
  exhaustive search, bivariate and binary64 only against known hard-to-round cases; and the warning that the
  implementations "only care about correct rounding for regular numbers, they do not necessarily correctly
  deal with NaN, infinities or zero", which is exactly the half this goal must get right itself. Tested
  "with and without the use of fma".
- LLVM libc - `libc.llvm.org/math/index.html`; licence Apache-2.0 with LLVM Exceptions, seen at
  `raw.githubusercontent.com/llvm/llvm-project/main/libc/LICENSE.TXT`. "By default, we will aim to be
  correctly rounded for all rounding modes." There is no per-function double ULP table for the CPU targets;
  the only published table is GPU conformance measured against LLVM's correctly rounded host implementation
  (double rows: exp, log, log10 at 1 ulp; sin 1-2; cos 1-2; tan up to 6 and FAILED in two configurations;
  asin up to 6 and FAILED in two).
- ARM optimized-routines - `github.com/ARM-software/optimized-routines`, `LICENSE` ("MIT OR Apache-2.0 WITH
  LLVM-exception", "Copyright (c) 1999-2022, Arm Limited"), `math/README.md` and `math/scalar/ha/exp.c`.
  README tiers accuracy as "<= 0.5 ULP for correctly rounded functions", "<= 1.0 ULP for high-accuracy
  functions" (the `ha` directory) and "<= 3.5 ULP for low-accuracy functions". **The finding that matters most
  to this goal:** `math/scalar/ha/exp.c` has no FMA-conditional path at all (no `fma(`, no `__builtin_fma`,
  no `__FP_FAST_FMA`), and states "Without fma the worst case error is 0.25/N ulp larger" with
  `N = 1 << EXP_TABLE_BITS`. So a table-and-polynomial exp within 1 ULP does not need fusion; giving it up
  costs a fraction of a ULP, not a tier of accuracy.
- musl - **not consulted in this session.** `git.musl-libc.org` timed out; the `bminor/musl` GitHub mirror,
  Codeberg and Sourcegraph all returned 404 for the files wanted. Recorded as a gap, not as evidence.

**Chosen:** our own minimax fit, option two. It keeps the owner out of a licence decision he was not asked to
make, it is the option goal.md's acceptance 1 names first, and the bound it produces is measured against our
own coefficients with the same `BigInteger` reference the accuracy tests use - a published bound for somebody
else's table would prove nothing about ours. The Remez code lives in the test project, so it is not tier A
code, is not shipped, and is not bound by the no-transcendentals rule while it runs.

**Per function, the plan the later tasks implement** (prior art is the evidence for the shape; none of it is
copied - every coefficient is our own fit, and the reductions below are the textbook identities those
libraries also use):

| Function | Argument reduction | Approximation and degree | Coefficients |
|---|---|---|---|
| `double Exp` | `x = k*ln2 + r`, `abs(r) <= 0.5*ln2`, `ln2` split hi/lo so `r` is exact to about 2^-77 | odd polynomial of degree 5 in `r^2` for fdlibm's `R(r^2) = r*(e^r+1)/(e^r-1)`, then `e^r = 1 + 2r/(R-r)`; no table | own fit, 6 terms |
| `double Log` | `x = 2^k * (1+f)`, `sqrt(2)/2 < 1+f < sqrt(2)`, `s = f/(2+f)` | `log(1+f) = f - f*f/2 + s*(f*f/2 + R(s^2))`, `R` even of degree 14 (7 terms in `s^2`) | own fit, 7 terms |
| `double Log10` | the same `k, f` decomposition | `log10 = k*log10(2) + log(1+f)*(1/ln10)`, both constants split hi/lo so the last bits survive | 2 split constants + Log's table |
| `double Pow` | `y*log2(x)` in double-double, then `exp2` of it in double-double | log2 and exp2 kernels at about 2^-70 working accuracy, which is what buys 1 ULP after the two roundings | own fits |
| `double Sin/Cos/Tan/SinCos` | by `pi/2` to `(n mod 4, r)`, `abs(r) <= pi/4`: three-part Cody-Waite `pi/2` for `abs(x) < 2^20 * pi/2`, Payne-Hanek against a stored `2/pi` of over 1000 bits above that | sin: odd degree 13 (6 terms in `r^2`); cos: even degree 14 (6 terms); tan: odd degree 27 (13 terms) plus the `1/tan` branch | own fits |
| `double Asin/Acos` | `abs(x) <= 0.5` direct; `abs(x) > 0.5` via `t = (1-abs(x))/2` and `Sqrt(t)` | rational `P(x^2)/Q(x^2)`, P degree 5, Q degree 4, in `x^2` | own fit |
| `double Atan2` | quadrant from the signs, then `atan` on `[0,1]` by `1/x` reflection, split at `tan(pi/8)` and `tan(3pi/8)` | odd polynomial of degree 19 (11 terms in `x^2`), plus the 4 stored `atan` endpoints hi/lo | own fit, 11 terms |
| `float Sin/Cos/Acos/Exp/Log/Log10/Pow` | the same reductions at single width, the reduction arithmetic done in `double` | shorter polynomials (degree 7-9 typical) evaluated in `double`, rounded once to `float` at the end | own fits |

The `float` row is a deliberate choice, and it is how musl and ARM both do single-precision kernels: a
`double` has 29 more mantissa bits than it needs, so one final rounding to `float` of a `double` result that
is good to about 2^-45 is correctly rounded for almost every input and within 1 ULP always, with a short
polynomial. It is not a determinism risk - `double` arithmetic is exactly rounded by the same rule, and the
unfused cases above cover the `float`-to-`double`-to-`float` path explicitly.

### Decision: proving the JIT neither fuses nor widens, on both architectures and in NativeAOT (T1, 2026-12-15)

**Question:** acceptance 2 wants this shown "from the runtime's own source or documentation with links". It
cannot be. No Microsoft page, and no page in the runtime's documentation, states whether RyuJIT may contract
`a * b + c`, on either architecture or in either compiler. What exists:

- `learn.microsoft.com/en-us/dotnet/api/system.math.fusedmultiplyadd` documents
  `Math.FusedMultiplyAdd` as returning "(x * y) + z, rounded as one ternary operation" - that is, fusion is an
  API you ask for, not something the operators promise either way. The floating-point article adds that "a
  type's format does not guarantee that every math API is IEEE 754-compliant or correctly rounded."
- `github.com/dotnet/runtime/issues/8289` (opened 2017-06-05 by tannergooding, **closed as completed**
  2020-10-12, the resolution being explicit FMA intrinsics) is the whole discussion of auto-contraction.
  mellinoe: contraction "does not necessarily have the same behavior as a regular multiply-followed-by-add".
  tannergooding's example: `(1e300*2)-1e300` gives Infinity while `fma(1e300, 2, -1e300)` gives 1e300.
  CarolEidt, closing: the runtime "would require some kind of knob to enable the JIT to optimize these kinds
  of sequences" - i.e. there is no such knob and no such optimization. RussKeldorph notes contraction is
  "explicitly allowed by ECMA 335 (III.1.1.1)". That is an inference that the JIT did not contract as of that
  date, not a statement about .NET 10, x64 versus ARM64, or ILCompiler.
- ECMA-335 is permissive, not prescriptive. III.1.1.1: float32/float64 are nominal, but "its value might be
  represented internally with additional range and/or precision", and that freedom "is not permitted,
  however, following the execution of an explicit conversion" (`conv.r4`/`conv.r8`). The informative Note is
  decisive about what the standard gives us: the specification "allows a compliant implementation to avoid
  rounding to the precision of the target type on intermediate computations, and thus permits the use of wider
  precision hardware registers, as well as the application of optimizing transformations (such as
  contractions), which result in the same or greater precision"; I.12.1.3 adds that implementations with extra
  precision "might round twice" and that "Reproducible precision does not guarantee reproducible behavior".
  Quoted from the community Markdown transcription at `raw.githubusercontent.com/stakx/ecma-335/master/docs/`
  (`iii.1.1.1-numeric-data-types.md`, `i.12.1.3-handling-of-floating-point-data-types.md`); the official PDF
  fetches as compressed bytes, so the transcription is explicitly unofficial and is cited as such.

**Options:**
- *Rely on the documentation.* It does not exist, and what exists says the opposite of what this goal needs:
  the standard permits exactly the two transformations that would break it.
- *Assert the behaviour with a test on every platform the engine ships on.* Four operand triples whose fused
  and unfused answers differ, computed behind `[MethodImpl(MethodImplOptions.NoInlining)]` so the three
  operands arrive as values the compiler knows nothing about and it must emit the multiply and the add.
  (Inlined, a compiler free to fold the call would fold it under its own correct two-rounding rules and the
  case would pass without the machine ever running it.) Each case also asserts that the fused answer differs
  from the unfused one, so a case that stops discriminating cannot pass vacuously.

**Chosen:** the test, and to carry it on every platform through the engine hash trail rather than a new CI
step. `.github/workflows/ci.yml` already runs the `check` matrix on windows-x64, linux-x64 and macos-arm64,
each writing `trail-<name>`; the `native-aot` job writes a fourth, `trail-linux-x64-aot` (line 327); and
`compare-trails` runs `compare-trails.ps1 -Expected 4 -Reference "trail-linux-x64.txt"` (line 362), which
requires all four to be byte-identical. So adding `engine:unfused` as a trail section proves the same bits on
x64 Windows, x64 Linux, **ARM64** macOS and the NativeAOT build games ship as, with **no change to
`ci.yml`** - which is what T1's note asks for ("the step is added only if existing jobs do not already cover
it, with the reason in progress.md"). `EngineTrail.cs` anticipated this in its own comment: "a later goal adds
a section here and changes nothing in CI". The unit tests cover Debug and Release locally; the trail covers
the four platforms. Observed on this machine (x64 Windows, `ProcessArchitecture = X64`): all four cases take
the unfused value.

**What can change FTZ, DAZ or the rounding mode inside a .NET process, and whether a world-start check is
worth a follow-up:** nothing in the managed surface can. `System.Runtime.Intrinsics.X86.Sse` has no MXCSR,
`GetCsr` or `SetCsr` member (checked against the .NET 10 reference assemblies, see the next record), and no
documented .NET API reads or writes FP control state on either architecture.
`github.com/dotnet/runtime/issues/88525` asked for one and was closed as not actionable on 2023-07-12;
tannergooding called such APIs "incredibly dangerous if used incorrectly", and the thread indicates the flags
are thread-local on x86/x64. No page found states whether the CLR itself touches MXCSR or FPCR at startup.
What remains reachable: native code - a P/Invoke, a native library loaded into the process, a graphics or
audio driver, or a Unity/host runtime that sets FTZ for its own code and does not restore it - can change
MXCSR or FPCR for a thread, and the sim would then round differently with nothing in managed code to see it.
**Follow-up, worth a task but not this goal's:** a cheap world-start probe that multiplies a subnormal by one
and adds two values whose sum needs the current rounding mode, and refuses to start a deterministic session if
either answer is not the IEEE one. It is about 20 lines and catches the one failure mode managed code cannot
otherwise detect. Listed as a follow-up below; it is not a *Done when* item of this goal.

### Decision: the members T8 bans and the members tier A keeps (T1, 2026-12-15)

**How the list was produced** (acceptance 4 asks for this explicitly): a scratch `net10.0` console project
under the gitignored `tmp/` reflected over the .NET 10 reference assemblies at
`C:/Program Files/dotnet/packs/Microsoft.NETCore.App.Ref/10.0.16/ref/net10.0` with
`System.Reflection.MetadataLoadContext` 9.0.0 and a `PathAssemblyResolver`, and printed every public static
method of the 24 types in question. Reference assemblies, not the runtime's, so the list is the contract the
compiler sees. Exit 0, 3056 lines, all 24 types found, no misses. The scratch project is not committed; T8
turns the list below into `quality/BannedSymbols.Sim.txt` entries with a test.

**Banned - `System.Double`, `System.Single`, `System.Half` (the same set on all three):**
`Acos AcosPi Acosh Asin AsinPi Asinh Atan Atan2 Atan2Pi AtanPi Atanh Cbrt Cos CosPi Cosh Exp Exp10 Exp10M1
Exp2 Exp2M1 ExpM1 Hypot Log Log10 Log10P1 Log2 Log2P1 LogP1 Pow RootN Sin SinCos SinCosPi SinPi Sinh Tan TanPi
Tanh` (plus the two-argument `Log(x, base)`), and `DegreesToRadians`, `RadiansToDegrees` (they multiply by a
rounded constant, so they are a transcendental's last rounding in disguise).

**Banned - fused and estimate members**, which are the ones a reader would not think to look for:
`FusedMultiplyAdd`, `MultiplyAddEstimate`, `ReciprocalEstimate`, `ReciprocalSqrtEstimate`. The three
`*Estimate` members are explicitly allowed to differ per platform; `FusedMultiplyAdd` is correct everywhere
but is a different function from `(a*b)+c`, so a kernel that used it would compute something the reference
does not. `UnfusedArithmetic` is the one place it is allowed, and only as the value a case must *not* equal.

**Banned - the `*Native` suffix**, discovered by the scan and not anticipated by the goal: `MaxNative`,
`MinNative`, `ClampNative`, `ConvertToIntegerNative` on `Single`/`Double`. The suffix means the platform's
own instruction semantics for NaN, which differ between x64 and ARM64 by design. These must be on the list.

**Banned - vectors:** `Vector64`, `Vector128`, `Vector256`, `Vector512` and `System.Numerics.Vector` all carry
the identical set: `Cos Sin SinCos Exp Log Log2 Hypot DegreesToRadians RadiansToDegrees FusedMultiplyAdd
MultiplyAddEstimate ClampNative MaxNative MinNative ConvertToInt32Native ConvertToInt64Native
ConvertToUInt32Native ConvertToUInt64Native Lerp`, plus `ShuffleNative` on `Vector64` through `Vector512`.

**Banned - `System.Numerics` types that use system trigonometry:** `Complex`
(`Acos Asin Atan Cos Cosh Exp Log Log(x,b) Log10 Pow (2 overloads) Sin Sinh Sqrt Tan Tanh Abs Reciprocal`);
`Quaternion` (`CreateFromAxisAngle CreateFromYawPitchRoll CreateFromRotationMatrix Slerp Normalize Length`);
`Matrix4x4` (`CreateFromAxisAngle CreateFromYawPitchRoll CreateRotationX/Y/Z CreatePerspectiveFieldOfView
CreatePerspectiveFieldOfViewLeftHanded Decompose Lerp`); `Matrix3x2` (`CreateRotation CreateSkew Lerp`);
`BigInteger` (`Log Log(x,b) Log10`, all returning `double`); and `Vector2/3/4`
(`Cos Sin SinCos Exp Log Log2 Normalize Length Distance Lerp`).

**Kept by tier A, and why each is the same on every platform.** Every one of these is either a single IEEE
754-2019 operation with a mandated correctly rounded result, a comparison, or a bit reinterpretation:
- `Sqrt` - IEEE 754-2019 clause 5.4.1 requires it correctly rounded; it is one hardware instruction on both
  architectures, with the same answer by the standard.
- `Abs`, `CopySign`, `Sign`, `IsNegative`, `IsPositive` - sign-bit arithmetic, no rounding.
- `Min`, `Max`, `MinNumber`, `MaxNumber`, `MinMagnitude`, `MaxMagnitude`, `MinMagnitudeNumber`,
  `MaxMagnitudeNumber`, `Clamp` - comparisons with NaN behaviour defined by 754-2019 clause 9.6 (the
  non-`Native` spellings are the standard's, which is why the `*Native` ones are banned above).
- `Floor`, `Ceiling`, `Truncate`, `Round` (all four overloads) - exact integral-value rounding, clause 5.9.
- `ScaleB`, `ILogB`, `BitIncrement`, `BitDecrement`, `Ieee754Remainder` - exact or exactly rounded by
  clauses 5.3.3, 5.7.2 and 5.3.1; no approximation anywhere in them.
- `IsFinite`, `IsNaN`, `IsInfinity`, `IsPositiveInfinity`, `IsNegativeInfinity`, `IsNormal`, `IsSubnormal`,
  `IsInteger`, `IsEvenInteger`, `IsOddInteger`, `IsPow2`, `IsRealNumber` - predicates on the bit pattern.
- `BitConverter.DoubleToInt64Bits` / `Int64BitsToDouble` / `DoubleToUInt64Bits` / `UInt64BitsToDouble` and
  the `Single`/`UInt32` pair - reinterpretation, defined by the format itself.
All confirmed present on both `Single` and `Double` in the scan, so nothing on the keep list is wishful.

### Decision: which NaN the functions return (T1, 2026-12-15)

**What was established, and by what:**
- Every NaN this machine produces from arithmetic is the same one. `ArithmeticNaNTests` computes `0/0`,
  `inf - inf`, `0 * inf` and `Sqrt(-1)` in both widths behind non-inlined helpers and asserts that all four
  give identical bits, that the exponent is all ones, that the quiet bit is set, and that the payload is
  zero. Those assertions are platform-independent, so the macOS ARM64 job proves them too - which narrows the
  whole x64-versus-ARM64 question down to the single sign bit.
- Observed here (x64 Windows, confirmed `ProcessArchitecture = X64`): `fff8000000000000` from all four
  `double` operations and from `double.NaN`; `ffc00000` from `float` - the sign bit set.
- `double.NaN` and `float.NaN` are IL constants, so `BitConverter.DoubleToUInt64Bits(double.NaN)` is
  `0xFFF8000000000000` and `BitConverter.SingleToUInt32Bits(float.NaN)` is `0xFFC00000` on every machine and
  in every build, JIT or AOT. `NaNConstant_IsTheOnePatternEveryMachineWrites` pins exactly that.

**What was not established:** whether ARM64 hardware sets the sign bit on its default NaN. Sources tried and
how each failed: `developer.arm.com/documentation/{ddi0487,102374,107656,dui0473,dui0801,den0024}` all
redirect to `support.arm.com` and serve a 29-character JavaScript shell with no text;
`scs.stanford.edu/~zyedidia/arm64/fpdefaultnan_2.html` is 404 and the 751,696-character `shared_pseudocode.html`
did not contain `FPDefaultNaN` in the portion read; the Intel SDM Vol. 1 PDF fetches as unreadable binary;
`felixcloutier.com/x86/divsd` and `/addsd` contain no QNaN-indefinite text; Wikipedia's NaN article says only
"The sign bit does not matter" and that "ARM can enable a 'default NaN' mode for this behavior", naming no
vendor's sign. `github.com/dotnet/runtime/issues/136647` happens to quote a linux-arm64 failure
expecting `0x7FF8000000000000` and getting `0xFFF8000000000000`, which hints the sign bit is set there too,
but the issue is about a Tensor reduction and asserts nothing about default NaN, so it is a hint and not
evidence.

**Chosen:** `0xFFF8000000000000` for `double` and `0xFFC00000` for `float` - that is, `double.NaN` and
`float.NaN` - as the one pattern every function in this library returns for every NaN result, written as that
constant and never as whatever an arithmetic operation happened to produce. This is safe whichever way the
ARM64 sign bit falls: the functions never pass a hardware NaN through, they detect the NaN case and return
the constant, so the hardware's own choice never reaches an output. The remaining risk is confined to the
unfused cases and any later trail line that could produce a hardware NaN; none does today, and
`compare-trails` would catch it on the macOS ARM64 job if one ever did. Recorded as assumption A3.

### Finding: the input range the planet simulation reaches, per function (T1, 2026-12-15)

Read from `C:/Users/Trenton/TradeGame`, `Assets/Scripts/WorldSim`, on branch `feature/early-planet`
(confirmed). **Read only - nothing in that project or in `tradegame-game` was changed**, as T1's notes
require. One ripgrep over the folder, 125 matching lines. Nearly every call is Unity.Mathematics `math.*`;
there is no `Mathf.*` or `MathF.*`; a few `System.Math` calls sit in `ClimateStage.cs`, `ImpactStage.cs` and
`KeyframeStream.cs`. These are the ranges the fingerprint, accuracy and bench inputs are drawn from.

| Function | Calls | Range the simulation reaches |
|---|---|---|
| `Exp` | ~33 | widest explicit range is the carbon solver's `[-27.6, 6.9]` (`Climate/ClimateJobs.cs:271,272,313`, bounded by `log(1e-12)` to `log(1e3)`); clamps at `Hydroclimate.cs:29` `[-20, 5]`, `:187,188` `[-4, 0]`, `ImpactStage.cs:225` `[-30, 0]`, `ThermalEvolution.cs:63` capped at 60; unclamped positives at `ThermalEvolution.cs:45,58` and `ImpactStage.cs:135`; `float` sites at `Isostasy.cs:51` (<= 0) and `BoundaryJobs.cs:196` |
| `Log` | 8 | constants `1e-12, 1e3, 1e-6, 10.0` (`ClimateJobs.cs:276,277`); a ratio in `[1e-7, 1e7]` (`ClimateStage.cs:807`); `[1e-12, 1)` (`ImpactStage.cs:222`); `KeyframeStream.cs:147`; `float` in `[1, 801]` (`Keyframe.cs:184,185`) |
| `Log10` | 3 | `>= 1` and practically `<= 1e7` (`CarbonCycle.cs:57`); `float` guarded `m > 0f` (`EventLog.cs:127`), where a subnormal gives about -45 |
| `Pow` | ~25 | exponents are constants or tunables (0.23, 0.3, 0.4, 2/3, 1/3, -3, `1 + ThermalBeta`, `-1/slope`); bases are clamped `>= 0`, structurally positive, or positive physical quantities; widest base `[0.0036, 36000]` (`CarbonCycle.cs:64`). **No negative base anywhere** |
| `Sin`, `Cos`, `SinCos` | ~35 double + several float | **every traceable argument within about +-2*pi**: `[-1.2, 5.1]` (`Hydroclimate.cs:22`), `[0, 2*pi]` (`Insolation.cs:42`), `[0, 2*pi)` (`ImpactStage.cs:222`), `[-pi, 2*pi]` (`CrustBlocks.cs:750`). Nothing passes an angle above 10 |
| `Tan` | 3 | `-tan(lat)*tan(dec)` where `lat` reaches exactly `+-pi/2` and `tan` is about 1.6e16 (`Insolation.cs:57`); `Hydroclimate.cs:35` |
| `Asin` | ~8 | all `asin(clamp(x,-1,1))` or `asin(saturate(...))`, so `[-1, 1]` exactly |
| `Acos` | ~15 double + ~8 float | nearly all clamped to `[-1, 1]`; two are not: `LithosphereJobs.cs:189` `acos(cap.w)` unclamped (`float`), and `KeyframeMotion.cs:53` which produces NaN when `length(d)` is 0 |
| `Atan2` | 5 | unit-vector components, and `atan2(length(cross), dot)` giving `[0, pi]` |

Two consequences for later tasks. **First, no huge-argument trigonometry exists in the real use** - the
largest angle is under 10, so Payne-Hanek reduction is never exercised by the planet simulation and its tests
must come from constructed inputs. It still gets built (goal.md requires correct results over the whole
`double` range), but the fingerprint and bench inputs weight the +-2*pi band where the work actually happens.
**Second, the two unclamped `Acos` sites and the `Tan` call at exactly `+-pi/2` are where the boundary
behaviour matters**: `acos` of a value a hair outside `[-1, 1]` must return the NaN constant above rather than
whatever the polynomial would do, and `tan` near the pole must stay finite and faithful rather than overflow.
Those are accuracy-test cases, not clamps added to the simulation - that project is out of scope.

**Follow-ups noticed (not tasks):**
- A world-start probe for FTZ, DAZ and the rounding mode, as argued in the JIT record above. About 20 lines,
  and the only way managed code can notice native code having changed the FPU for its thread.
- musl was never reached; if a later task wants a second independent reduction for comparison, its `exp.c`
  and `log.c` are the obvious gap to fill.
- `PlateMath.cs:29` is the simulation's one `SinCos` call and its callers were not traced, so whether any
  accumulating angle grows past `2*pi` over a long run is unknown. It does not change this goal's work - the
  functions are correct over the whole range either way.

## 2026-12-16 - T2: the accuracy reference

Built the arbitrary-precision reference every later task measures against, as a new test project
`tests/Economicon.FloatMath.Tests/`. Four reference source files: `Real.cs` (the number format), `AccuracyReference.cs`
(the functions, the guards and the last-place error helpers), `AccuracyReference.Series.cs` (the constants,
the series and the argument reduction) and `KnownValues.cs` (independently generated digits), with five test
files beside them. 152 tests, all green.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `[ok  ] build 44.5s`, `[ok  ] tests (fast) 23.3s`,
`[ok  ] guard scan 2.5s`, GREEN in 70.3s. `dotnet test tests/Economicon.FloatMath.Tests` - Failed: 0,
Passed: 152, Duration: 29 ms. Acceptance criteria and the tests that prove them:

| Criterion | Tests |
|---|---|
| 1. every function over every argument a `double` accepts, trigonometry to `double.MaxValue` | `AccuracyReferenceGrowthTests` (26 cases over exp, log, log10), `Sin_OfTheLargestDouble_MatchesTheValueReducedFromTheExactArgument`, `Log_AtTheEndsOfWhatADoubleHolds_ReturnsTheArgumentThroughTheExponential`, `Pow_OfABaseAtTheEndsOfWhatADoubleHolds_IsTheExponentialOfTheProduct`, `Sin_OfTheSmallestDoubles_IsTheArgumentItself` |
| 2. checked against independent values and against identities | `Pi_IsPiToMoreDigitsThanTheReferenceCarries`, `Sin_OfOne_IsTheSineOfOneRadian`, `Asin_OfAHalf_IsASixthOfPi`, `Pow_OfTwoToTheHalf_IsTheSquareRootOfTwo`, `Sin_AndCos_SquareToOneAtEverySize` (9), `Sin_OfAsin_ReturnsTheArgument` (7), `Pow_IsTheExponentialOfTheExponentTimesTheLogarithm` (5), `Exp_OfLog_ReturnsTheArgument` |
| 3. refuses out-of-range arguments, naming argument and bound; no `System.Math` in the reference | `Asin_OfAnArgumentOutsideTheUnitRange_RefusesAndNamesTheBound`, `Pow_OfANegativeBaseToAFractionalExponent_RefusesAndNamesTheArgument`, `Pow_OfZeroOrAResultBeyondWhatADoubleCanHold_RefusesAndNamesTheBound`, `Atan2_OfTheOriginOrANotANumberArgument_Refuses`, `Sin_OfANotANumberOrInfiniteArgument_Refuses`, `QuarterTurns_OfANotANumberOrInfiniteArgument_Refuses`, `Acos_OfANotANumberArgument_Refuses`, `ErrorInLastBits_AgainstZero_RefusesBecauseZeroHasNoLastBits`, and `ReferenceSourceTests` (the scan, plus `TheScan_CatchesACallAndLeavesTheProjectsOwnNamesAlone` and `ReferenceSources_AreEveryFileTheReferenceIsBuiltFrom`, which fails if a reference file is added and not scanned) |
| 4. error in a `double`'s or `float`'s last places, exact at subnormals, exponent boundaries and zero | `ErrorInUlpsTests`: `..._OfTheStepAboveAValue_IsOneLastPlace` (4), `..._OfTheStepBelowAPowerOfTwo_IsHalfALastPlace` (4), `..._JustBelowAPowerOfTwo_CountsTheNarrowerLastPlacesOfThatSize`, `..._AmongTheSmallestDoubles_CountsTheFixedStepTheyShare`, `..._OfAResultBesideZero_CountsTheSmallestStepThereIs`, `..._AmongTheSmallestSingles_CountsTheFixedStepTheyShare`, `..._OfASingle_CountsTheLastPlacesOfASingleNotOfADouble` |

**Where the reference lives, and the names T3 inherits.** The task left the project's identity to the agent.
Chose library and namespace `Economicon.FloatMath` with static class `FMath`: it parallels `Economicon.Core`'s
`DMath`, carries no "Decimal" in a code name (goal.md), and has no namespace/type clash - `Economicon.Math`
with a type `Math` would shadow the runtime's in every file that uses it, and a namespace segment named `Math`
is worse. The test project is therefore `tests/Economicon.FloatMath.Tests`, created now rather than in T3 so
T2's code has a home; **T3 adds `src/Economicon.FloatMath/` and the project reference to it** (the test
project has no `ProjectReference` yet).

**Payne-Hanek reduction.** `AccuracyReference.QuarterTurns` multiplies the argument's whole significand by a
two-over-pi held to `WideFractionBits = 2048` fraction bits (pi itself from Machin's formula at the same
width), takes the quarter-turn count modulo four and keeps the remainder. The precision argument: two-over-pi
is good to a relative 2^-2049, so for an argument as large as 2^1024 the quarter-turn count carries an
absolute error under 2^-1025, while the worst-case distance from a multiple of a quarter turn for any
`double` is about 2^-61 - leaving some 960 significant bits in the remainder, three times what `Real` holds.
Arguments inside the first quarter turn pass through untouched, which is the whole range the planet
simulation actually reaches (T1's finding), so the reduction never costs accuracy where it matters.
`whole & 3` on a negative `BigInteger` uses two's-complement semantics, so negative arguments need no
special case; `Sin_OfANegativeArgument_IsTheNegativeOfTheSine` proves it by exact equality.

**One-line notes.**
- `.github/macos-gate.slnf` changed (the "Notes for review" line the check reports): the new test project has
  to be listed there because `GateSolutionTests` requires the macOS filter to hold every project of
  `Economicon.slnx` but the six that need a GPU device.
- The first `check.ps1` run of the session was red on
  `MeasureEveryThread_OfAJobWhoseWorkersAllocate_AnswersTheirBytesAndNoneOfItsOwn: took 4.5s; fast tests must
  take <= 3s`. Run alone it passed in 388 ms, and the final whole-gate run was green with the same test, so it
  was machine contention (a CI run was in progress), not a regression. Nothing was changed for it.
- Chose a single partial class split over two files (`AccuracyReference.cs`, `.Series.cs`) over two classes:
  the series and the constants are implementation detail of the same reference, and one file would be 700
  lines.

### Decision: the reference's number format and precision (T2, 2026-12-16)
**Options:**
- *One uniform wide fixed point*, as the acceptance criterion's wording and `Economicon.Core`'s
  `AccuracyReference` (`FractionBits = 128`, `Uncertainty = 2`) suggest. For `double` it has to cover the
  whole exponent range at once: about 1200 fraction bits so that the smallest subnormal (2^-1074) still has
  120 bits under it, plus about 1025 integer bits for `double.MaxValue`. Every `BigInteger` multiply in every
  series term then runs at that width whatever the argument's size.
- *A binary floating significand* - `BigInteger Significand` normalized to exactly `Bits` bits, times
  2^`Exponent` - so precision is relative and the width is the same for a subnormal and for 1e308.
**Sources:** an experiment, since the trade-off is arithmetic cost and nothing published measures this shape.
Timed the exponential's Taylor series after range reduction (|r| <= ln2/2) in Python's arbitrary-precision
integers, the same operation count the C# would run:
```
wide   F=1200: 163 terms, 107.0 us/value ->  10.7 s per 100,000
narrow F= 320:  56 terms,   7.8 us/value ->   0.8 s per 100,000
ratio 14x
```
Two effects compound: a wide fixed point needs more terms (the series must reach the absolute precision of
the smallest value it can hold, not a relative one) and each term's multiply is over four times wider.
**Chosen:** the floating significand, `internal readonly struct Real` with `Bits = 320` - about 96 decimal
digits, 267 bits past a `double`'s 53. **This departs from the acceptance criterion's literal "fixed point
with at least 120 fractional bits"**: it holds 320 *relative* bits instead, which is strictly stronger
everywhere a fixed point of 120 fraction bits would be (and far stronger for small arguments, where a fixed
point has no relative accuracy left at all). The 14x is what buys the departure: accuracy tests sweep tens of
thousands of arguments per function and run in the fast tier, which fails any test over 3 s. The wide fixed
point is not gone - the argument reduction's two-over-pi is exactly that, 2048 fraction bits, because
reduction needs absolute, not relative, precision. Reversing this later means rewriting `Real`'s arithmetic
and nothing else; the functions above it are written against its operators.

### Decision: how much the reference may be off by (T2, 2026-12-16)
**Options:** `Economicon.Core`'s reference states `Uncertainty = 2` last bits, which is honest for its three
short operations but would be a guess here, where `Pow` runs a logarithm, a multiply and an exponential in
series and the exponential's own error scales with its argument.
**Sources:** measured it. Set `Uncertainty = 0` temporarily and read the actual errors the 152 tests report:
41 failures with actual last-bit errors of 0.5, 1, 2, 4, 5, 69, 92, 135, 162, 179, 301, 446 and 854. The
widest error over every comparison the suite makes is **854 last bits of 320** - a relative 2^-293, still 240
bits finer than a `double`'s last place. The large ones are all `Pow` and huge-argument trigonometry, as
expected: exp(y*ln x) with |y*ln x| up to about 710 multiplies its argument's relative error by up to 2^11.5.
Reverted the experiment with `git checkout --`.
**Chosen:** `Uncertainty = 1 << 16` last bits (a relative 2^-303, 250 bits finer than a `double`'s last
place), lowered from the 1 << 24 the first draft carried. It is 77x the widest measured error, which leaves
room for the `Pow` amplification at arguments the current tests do not hit, and still cannot mask an error a
`double` could notice - a reference error would have to grow by 2^250 before it reached one last place of the
type being measured. Tightening it further later is free; the measurement above is the baseline to re-run.

**Follow-ups noticed (not tasks):**
- `Tan` computes `QuarterTurns` twice (once through `Sin`, once through `Cos`). Test-only code and the
  reduction is not the slow part, so it stays; if the accuracy sweeps ever get tight on time, that is the
  first thing to fold.
- `KnownValues` carries 115 decimal digits, generated from Python's `decimal`/`fractions` by implementations
  unrelated to the reference's. Nothing checks those digits against a third source automatically; they were
  compared by hand against published expansions (e, ln 2, log10 2, pi, sqrt 2, sqrt 3, sin 1, cos 1) and the
  huge-argument values against the well-known glibc results for sin(1e22) and cos(1.5707963267948966).

## 2026-12-16 - T3: the float math library and `Exp`, `Log`, `Log10`

`src/Economicon.FloatMath` exists: a tier A engine library (`<EconomiconSimTier>A</EconomiconSimTier>`,
references `Economicon.Core` only), with `FMath.Exp`, `FMath.Log` and `FMath.Log10` for `double` in
`FMath.cs` and `FMath.Logarithms.cs`. The tests are five files in the `Economicon.FloatMath.Tests` project
T2 created: `LibrarySourceTests`, `AccuracyTests`, `SpecialValueTests`, `AllocationTests`, `FingerprintTests`,
plus `Arguments.cs`, the generator all three sweeps draw from. `econ hash-trail engine` grew a
`engine:float-math` section (`src/Economicon.Cli/FloatMathRows.cs`).

**How each function is computed.** `Exp`: `n = round(x/ln2)` by the add-the-half trick, `r = x - n*ln2` with
ln2 split into a head exact in 33 bits and a tail, `e^r = 1 + r + r^2*P(r)` with `P` the next 12 terms of the
Taylor series, then `ldexp` by building 2^n's bits directly. `Log`: the exponent comes off the bit pattern,
the significand is folded into [sqrt(2)/2, sqrt(2)) so that `s = (f-1)/(f+1)` is small, and
`ln f = 2s + 2s*S(s^2)` with `S` the next 9 odd terms; the result is assembled as a double-double,
`k*ln2 + ln f`, so the cancellation at arguments near 1 costs nothing. `Log10` multiplies that double-double
by 1/ln10 held as a double-double (`ExactProduct` and two correction terms).

**Evidence**
- `check.ps1`: `GREEN in 54.2s` (build 26.7 s, fast tests 24.5 s, guard scan 3.0 s) at the last commit; green
  at every commit before it (85.3 s, 62.2 s, 38.1 s).
- Accuracy against T2's reference, as `AccuracyTests` prints it (largest error in last places and the argument
  it was found at). Fast-tier samples of 1,000 arguments, slow-tier sweeps of 100,000:

  | Function | 1,000 arguments | 100,000 arguments |
  |----------|-----------------|-------------------|
  | `Exp`   | 0.7228 at 172.26168964441104 | **0.8257** at 425.2567561600388 |
  | `Log`   | 0.5493 at 1.3265066389833422 | 0.6354 at 1.3835456508033384 |
  | `Log10` | 0.5207 at 0.7766469186902775 | 0.6045 at 1.2711999135733179 |

  All inside the 1 last place the acceptance criterion asks for, with the worst case 17% of it in hand.
- Fingerprints (`FingerprintTests`), FNV-1a over the result bits, 1,000,000 arguments each:
  `Exp 0xEE5D78CD87212ACB`, `Log 0x0D85F3CE11064E15`, `Log10 0x62942BA71C04D09B`; the fast-tier samples of
  1,000 are `0x2C8815E435142A77`, `0x0DC59F93EFF54E1D`, `0xADC11F13270F3036`. `dotnet test -c Release
  --filter "FingerprintTests|AllocationTests"` → 11/11 passed, which is the "equal in Debug and in Release"
  half of the criterion.
- Allocation: `Exp`, `Log`, `Log10` each 0 bytes over 100,000 calls after 1,000 warm-up calls
  (`AllocationTests`, `[NonParallelizable]`, concurrent GC off).
- Special values: 14 tests over IEEE 754-2019 §9.2 and C Annex F, every NaN asserted to be the one committed
  pattern `0xFFF8000000000000`.
- The source scan (`LibrarySourceTests`) allows only `BitConverter.DoubleToInt64Bits`,
  `BitConverter.Int64BitsToDouble`, `double.IsNaN`, `double.IsPositiveInfinity`, `double.NaN`,
  `double.NegativeInfinity`, `double.PositiveInfinity` and `series.Length`. Proved it bites: putting
  `double.FusedMultiplyAdd` in `Exp` failed it with `Extra items: < "double.FusedMultiplyAdd" >`; reverted.
- **Looked at it through the CLI**, not only the tests: `econ hash-trail engine --out <file> --json` reports
  `{"section":"engine:float-math","lines":387,"fingerprint":"48d0a5b27b1e1120"}` between `engine:rng-draws`
  and `engine:id-keys`, with the three fold lines `exp fold 250000 07aeb6d893e5cd61`,
  `log fold 250000 01aa92d29bdee354`, `log10 fold 250000 3c83368079c16932`. Read the 384 sample lines back:
  inside the 128 sampled inputs `exp` reaches 5 infinities, 6 zeros and 117 finite results up to 6.47e40, and
  each logarithm reaches 64 NaNs (the negative arguments), 4 minus infinities (zero) and 60 finite results
  from -22.18 to 21.49. Every value is 16 hex digits, so the trail still holds nothing a reader could mistake
  for a double's text.

**The bug the task found.** The first run of `AllocationTests` failed at 72 bytes a call for all three
functions: the coefficient tables were `static ReadOnlySpan<double>` properties over collection expressions,
and Roslyn only lays a span of constants out in the assembly for single-byte element types - for `double` it
hands out a fresh array on every read. `src/Economicon.Core/DMath.Exp.cs:212` documents the identical trap
(144 bytes a call, caught the same way). Both tables are now `private static readonly ImmutableArray<double>`
fields, which is also what ECON0102 wants of a static array, with the reason written on
`ExponentialSeries`.

**Reasons for the review notes and the owner files this task changed**
- `Economicon.slnx`, `.github/macos-gate.slnf`: the new library has to build in the solution and in the macOS
  gate's filter, or it would be in no CI job.
- `src/Economicon.FloatMath/Economicon.FloatMath.csproj`: the new project itself (acceptance 1).
- `src/Economicon.FloatMath/PublicAPI.Shipped.txt`, `PublicAPI.Unshipped.txt`: the analyzer requires both
  files, and the three functions are declared in the unshipped one (acceptance 1).
- `tests/Economicon.FloatMath.Tests/Economicon.FloatMath.Tests.csproj`: references `Economicon.Testing` for
  `Allocation.Measure` (acceptance 5) beside the library under test.
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs`: the new assembly is added to the list of
  headless engine assemblies that test holds apart from presentation; without it the test failed with
  `Extra (1): < "Economicon.FloatMath" >`.
- `tests/Economicon.FloatMath.Tests/ReferenceSourceTests.cs`: T2's scan of its own sources now also covers
  `Arguments.cs`, which this task added to the same project, and three of its members were renamed with it.
- `tests/Economicon.Cli.Tests/EngineTrailTests.cs`, `HashTrailJsonTests.cs`: the two lists of the engine
  trail's sections, which the new section has to appear in - that is how CI compares it with no workflow
  change.

### Decision: fitted coefficients or the exact series, truncated (T3, 2026-12-16)
**Options:**
- *A minimax (Remez) fit*, which T1's spike assumed: the standard route (fdlibm's `__ieee754_exp` and `log`,
  and every libm after them, carry fitted polynomials), and the only way to reach 0.5 ULP with few terms. It
  needs either a fitting tool whose output we would have to trust and re-derive, or a Remez implementation of
  our own - and A2 says the tables are worked out here, not taken from elsewhere, so a published table is not
  an option.
- *The exact rational coefficients of the Taylor/atanh series, truncated where the remainder falls below the
  last place*: 12 further terms for `e^r` over |r| <= ln2/2, 9 odd terms for `ln((1+s)/(1-s))` over
  |s| <= 0.1716. Each coefficient is 1/(k+2)! or 2/(2i+1) rounded once to a `double`, which anyone can check
  by hand. Costs a few more multiplies than a fit of the same accuracy.
**Sources:** measured both halves of the trade-off here rather than citing them.
- Accuracy: the table above - 0.83, 0.64 and 0.60 last places over 100,000 arguments each, against the 1.0 the
  goal asks for. A fit would buy roughly 0.3 of a last place that nothing in the goal needs.
- Cost: the extra terms are 3 multiply-adds in `Exp` and 2 in `Log` over a fitted polynomial of the same
  degree, against a budget of about 63 ns a call (goal.md, *Performance*) for functions whose dependent chain
  is already 20-odd operations. T9 measures it; if it misses, dropping terms is the first lever.
**Chosen:** the exact series. It meets the accuracy criterion with margin, it needs no machinery and no
trust in a table from outside, and it is reversible by replacing one `ImmutableArray<double>` - the kernels
are written against `Polynomial(series, at)` and do not care where the numbers came from.

### Decision: how `Log10` is computed (T3, 2026-12-16)
**Options:**
- *T1's plan*: `k*log10(2) + log1p(f)/ln10`, with log10(2) split into a head and a tail, so `Log10` repeats
  the logarithm's assembly with its own pair of constants.
- *The natural logarithm's double-double, multiplied by 1/ln10 as a double-double.* `NaturalLogParts`
  already returns (head, tail) with about 107 bits between them, which is what the cancellation near 1 needs;
  one `ExactProduct` and two correction terms turn it into log10 and no second constant pair exists to get
  wrong.
**Sources:** the measurement above - 0.6045 last places at worst over 100,000 arguments, against `Log`'s
0.6354 on the same set, so the extra multiply costs nothing measurable in accuracy. Dekker's exact product
and its error term are the standard double-double multiply and are already used in `NaturalLogParts`.
**Chosen:** the double-double route. `Log10Of2Hi/Lo` from T1's spike are therefore not in the library; T4's
`Pow` needs the same (head, tail) logarithm, so this is the shape it will build on.

- Chose deriving the trail's arguments from the trail's existing shaped inputs (`value * 2^-32` for the
  logarithms, 21 binary places further down for the exponential, so the set runs -1024 to 1024 and crosses
  both the overflow at 710 and the underflow at -746) over copying `Arguments.cs` into the CLI: the
  fingerprint tests are what pin the exact input set, while the trail only has to prove the three functions
  agree across machines, and the CLI keeping its own copy of a test generator would be two things to keep in
  step.
- Chose `FMath.cs` plus `FMath.Logarithms.cs` as one partial class over a file per function: the two files
  are 140 and 178 lines and share `Polynomial`, `PowerOfTwo` and the NaN constant.

**Follow-ups noticed (not tasks):**
- `Exp`'s guards are deliberately loose (`x > 710.0`, `x < -746.0`, against the true boundaries
  709.782712893384 and -745.1332191019411): the arguments between the two are handled by the kernel and
  `ScaleByPowerOfTwo`'s two-step scaling, which reaches infinity and the subnormals correctly, so the guards
  only save the kernel from a `doublings` far outside the range. Worth stating as exact constants when T4's
  `Pow` has to decide overflow before it calls `Exp`.
- The trail's float-math rows take three of the trail's four input words per input and ignore the rest, as the
  other one-argument rows do. Nothing is wrong with it; it is just why the section is 387 lines rather than
  more.
- The gate went red once after the task was finished on a test of neither this task's nor this goal's:
  `NoTestFileButTheSampleDataPacksOwn_NamesOne: took 7.1s; fast tests must take <= 3s`. Run alone the fixture
  passed in 210 ms and the next whole-gate run was green in 41.8 s, so it was machine contention (the owner
  games on this PC while agents work). Nothing was changed for it; this is the second such blip in the goal,
  both on tests that do file work.
- T9 owns the per-call speed number for these three functions (goal.md, *Performance*: the bench task follows
  the first working function). Nothing here is measured against the 63 ns budget yet.

## 2026-12-16 - T4: `double` `Pow`

`FMath.Pow(double, double)` is in `src/Economicon.FloatMath/FMath.Power.cs` (a third file of the same partial
class, 274 lines), built from the same basic operations the rest of the library is (the source scan covers the
new file). `Polynomial` gained a `firstTerm` parameter so the power's kernels can skip the leading terms they
handle themselves, and `NaturalLogParts`'s reduction was extracted as `MantissaAndDoublings` so both
logarithms share it; neither changed a result, which the three committed fingerprints of T3 still passing
proves. The trail's float-math section gained a `pow` row.

**How it is computed, and in what precision.** `x^y = e^(y*ln x)`, and the whole difficulty is that the
result's *relative* error is the *absolute* error of `t = y*ln x`. With `|t|` up to 710, a `t` carried in one
`double` is already off by 710*2^-53 ~ 2^-43 in absolute terms, which is ten million last places of the
result. So both steps are carried as a head and a tail (`double`-`double`, the same unevaluated pair T3's
`NaturalLogParts` returns), and the tail is kept all the way through:

- `WideNaturalLog(x)` returns `ln x` as a pair of about 2^-65 relative error, against `NaturalLogParts`'s
  2^-57. The extra bits come from carrying 2/3 as a pair (`TwoThirdsHigh`/`TwoThirdsLow`) and summing
  `2s + 2s*(2/3)s^2 + 2s*s^2*P2(s^2)` with exact sums (`ExactSum`) and exact products (`ExactProduct`)
  instead of plain additions: `k*Ln2High` is exact (an 11-bit integer times a 33-bit head), `(Ln2High,
  Ln2Low)` holds ln2 to about 85 bits, and `|k*ln2 + ln f| >= 0.3466` for `k != 0`, so no step cancels
  catastrophically. The remaining plain-`double` term `s^2*P2(s^2)` is what sets the 2^-65.
- `t = ExactProduct(y, logarithmHigh)` plus `y*logarithmLow` as the tail: the product of a `double` by a pair
  is exact in its head and correct to 2^-105 in its tail. Dekker's splitting cannot overflow here, because
  the guards below have already bounded `|y|` by `746*2^53 = 2^62.5`, far under the 2^997 where splitting
  breaks.
- `WideExponential(t)` reduces `t` the way `Exp` does but keeps the reduction's error: `r = (tHigh - n*Ln2High)
  - n*Ln2Low + tLow`, then `e^r = 1 + r + r^2/2 + r^3/6 + r^3*P3(r)` with `r^2/2` formed by halving an exact
  square (exact) and 1/6 carried as a pair, so the cubic term's own rounding falls from about 0.18 to 0.015
  of a last place. The scaling by `2^n` is `ScaleByPowerOfTwo`, in two steps past the ends of the range, so
  overflow and the subnormals both come out right.

**The error budget to 1 last place.** 2^-65 on `ln x`, times `|y|`, is at most 710*2^-65 ~ 0.19 of a last
place; the exact product and its tail add under 0.01; the exponential's own kernel is T3's 0.33 measured,
plus the 0.015 of the cubic and the half-last-place of the final rounding. Summed in quadrature where the
errors are independent and linearly where they are not, the prediction was 0.56 to 0.73; measured 0.7228.
The fallback if it had missed (carrying 2/5 as a pair as well) was not needed.

**The overflow and underflow decision comes before the kernel.** `|y*lnxHigh| > 710` returns infinity and
`< -746` returns zero without calling the exponential, with the same loose constants `Exp` uses (T3's
follow-up): the true boundaries are 709.782712893384 and -745.1332191019411, and everything between the loose
guard and the true boundary is handled correctly by the kernel and the two-step scaling, as the 38,959
infinite and 35,358 zero results of the coverage test show.

**Evidence**
- `check.ps1`: `GREEN in 52.0s` (build 26.6 s, fast tests 22.9 s, guard scan 2.5 s) at the last commit; green
  at every commit before it.
- Accuracy against T2's reference (`AccuracyTests`, largest error in last places and the pair it was at):
  **0.7228 at 4.656612873077393E-10 to the power 32.96774193548387** over the slow sweep of 100,000 pairs,
  0.5 at 2 to the power -1075 over the fast sample of 1,000. Inside the 1 last place the criterion asks for,
  with 28% of it in hand. A result the reference puts above every finite `double` has to be an infinity of
  the right sign, and one it puts below the smallest subnormal a zero of the right sign; those are judged as
  such rather than in last places (`ErrorOfAPower`).
- The pairs are generated by `Arguments.ForPower`, which mixes nine shapes: ordinary bases with exponents
  spread over the whole range the base can take, whole exponents with positive and negative bases, bases
  within 2^-63 of one with exponents up to 5e18, subnormal bases, pairs aimed at a subnormal result, pairs
  aimed past the ends of the range, and 16 named edge pairs. Over 1,000,000 pairs the coverage test counts
  156,899 negative bases, 281,513 whole exponents, 145,120 exponents over a billion, 133,957 subnormal bases,
  89,051 subnormal results, 38,959 infinite and 35,358 zero results.
- Fingerprints (`FingerprintTests`, FNV-1a over the result bits): `Pow 0xA083DE7938FB9B93` over 1,000,000
  pairs, `0x8F1097E7C20B543C` over the fast sample of 1,000. `dotnet test -c Release` passes both, which is
  the "equal in Debug and in Release" half of the criterion.
- Allocation: 0 bytes over 100,000 calls after 1,000 warm-up calls (`AllocationTests`).
- Special values: 13 tests over C Annex F (`SpecialValueTests`), one per clause - the one NaN for a negative
  base with a non-integer exponent, 1 for `Pow(1, NaN)`, `Pow(NaN, 0)` and both signed zero exponents, and the
  signs the standard gives for +-0 and +-infinity bases against odd and even integer exponents.
- The trail: `econ hash-trail engine --json` now reports
  `{"section":"engine:float-math","lines":516,"fingerprint":"6059b28a52c99553"}` (387 lines and
  `48d0a5b27b1e1120` before), the 129 new lines being the `pow` rows. I read the rows themselves: of the 129,
  6 are infinite, 4 zero, 22 exactly one, 49 within a millionth of one and 48 spread further out, so the row
  compares real work and not a column of NaNs.

**Speed, measured early (criterion 5).** One `Pow` call is about **85 ns** on the owner's PC
(Ryzen 9 9950X3D, Windows 11, .NET 10 Release, server GC and TieredPGO as `econ` runs), against the
provisional 63 ns a call of goal.md *Performance*. How: a throwaway console project in `tmp/` referencing the
library, 100,000 pairs generated before the timing (bases 0.1 to 10, exponents -5 to 5, the planet
simulation's range from T1's finding), 21 batches of 100,000 calls each after a warm-up batch, the median
batch's time divided by its calls, every result folded into a sum that is printed so nothing is optimised
away. Median 85.0 ns, best batch 83.0 ns; the same harness gave 44.5 ns for `Exp`, 56.6 ns for `Log` and
11.5 ns for the system's `Math.Pow` (which is one hardware-assisted kernel with no `double`-`double` work).
The PC was not idle (the worst batch was 817 ns), so the median is the number and the maximum is noise.
**What it means for the budget:** the 63 ns is an average over the 11 `double` functions of T9's scenario, not
a per-function ceiling, so `Pow` at 85 ns is affordable if the cheaper functions come in under it (`Exp` is
at 44.5). It is the one function with real risk, and the first levers if T9 misses are the two divisions in
the logarithm's `(f-1)/(f+1)` and the length of the two series.

- Reason for the "Notes for review" line this task added:
  `src/Economicon.FloatMath/PublicAPI.Unshipped.txt : changed` - `FMath.Pow(double, double)` is new public
  API and the analyzer requires the declared list to name it. (`PublicAPI.Shipped.txt` and
  `.github/macos-gate.slnf` were already listed from T3.)
- TDD order, stated plainly: the four accuracy, fingerprint and allocation tests were written before the
  behaviour they measure existed, but the special-value branches of `Pow` were written in the same commit as
  the kernel and their 13 Annex F tests landed in the commit after, not before.

### Decision: where the extra precision for `Pow` comes from (T4, 2026-12-16)
**Options:**
- *Widen `NaturalLogParts` itself*, so `Log`, `Log10` and `Pow` all share one logarithm of 2^-65. One kernel
  to read and reason about. It slows `Log` and `Log10` (two more exact products and a pair-valued 2/3) for
  accuracy neither needs - both measured 0.6 of a last place at T3 - and it changes three committed
  fingerprints and the trail's fold lines for no behaviour the goal asks for.
- *A second, wider logarithm used only by `Pow`*, sharing the reduction (`MantissaAndDoublings`) but not the
  assembly. Two kernels that must stay in step on the reduction; the shared part is the half that the bit
  pattern decides, so a change there breaks both tests at once.
**Sources:** measured here. T3's three fingerprints and 187 existing tests pass unchanged after the
extraction, which is the evidence that the shared reduction is identical arithmetic. The accuracy the extra
width buys is in the table above (0.7228 against the 1.0 asked for); the accuracy it would cost `Log` is
nothing, because `Log` already has margin.
**Chosen:** the second logarithm. It keeps the cheap function cheap on a goal whose budget risk is already in
`Pow`, and it is the reversible direction: merging the two later changes `Pow`'s fingerprint only, while
widening `NaturalLogParts` now would re-record three.

### Decision: faithful rounding for `Pow`, not correct rounding (T4, 2026-12-16)
**Options:**
- *Correct rounding* (the nearest `double` to the true power, 0.5 last places), which goal.md allows "where
  the method gives it cheaply". For a power it is not cheap: the classic result is that no bound on the
  working precision settles every case (the table-maker's dilemma), and the libraries that guarantee it
  (CORE-MATH, MPFR) carry a second, much wider path for the hard cases.
- *Faithful rounding* (one of the two `double`s either side of the true value, under 1 last place), which is
  what T4's criterion asks for and what fdlibm-descended `pow` implementations deliver.
**Sources:** measured here - 0.7228 last places at worst over 100,000 pairs, so the result is faithful but
sometimes one last place off the nearest. A second path for the hard cases would roughly double the cost of
the function that is already the slowest, against a 63 ns budget it is already over.
**Chosen:** faithful. Recorded per function as goal.md *Done when* asks: `Exp`, `Log`, `Log10` and `Pow` are
all faithful (0.83, 0.64, 0.60, 0.72 last places measured), none is correctly rounded.

**Follow-ups noticed (not tasks):**
- `Pow` is the only function so far over the provisional per-call budget. T9 owns the budget; if its scenario
  misses, the levers are the two divisions and the series lengths, and the question goes to the owner with
  numbers rather than being decided here.
- The trail's `pow` row drops the sign of its left input (a negative base with a non-whole exponent is the one
  NaN, and a row of NaNs compares nothing across machines). The negative-base path is compared across machines
  only through the fingerprint tests, which do cover it (156,899 of the million pairs). If a machine ever
  disagreed on the sign rules alone, the trail would not show it.

## 2026-12-16 - T5: `double` `Sin`, `Cos`, `Tan` and `SinCos`

`FMath.Sin`, `Cos`, `Tan` and `SinCos` are in `src/Economicon.FloatMath/FMath.Trigonometry.cs` (a fourth file
of the same partial class, 315 lines), built from the basic operations and from exact integer arithmetic; the
source scan of T3 covers the new file (`LibrarySourceTests`). The trail's float-math section gained five rows
(`sin`, `cos`, `tan`, `sincos-sine`, `sincos-cosine`). Nothing in the three earlier functions changed, which
their committed fingerprints still passing proves.

**The reduction, in one sentence.** Every finite angle is reduced by quarter turns in exact integer
arithmetic: the angle's 53-bit significand is multiplied by a 192-bit window of the bits of 2/pi chosen by the
angle's exponent, the top two bits of the product are the quadrant, and the rest is the fraction of a quarter
turn left over, turned back into a radian remainder as a head-and-tail pair by multiplying by pi/2 held to
about 106 bits. This is Payne-Hanek, the method fdlibm and everything descended from it uses.

**The table and how its bits were derived.** `TwoOverPiBits` is 21 `ulong` limbs: two leading zero limbs, so
the window of the smallest exponent the path takes needs no bounds check, then 19 limbs (1,216 bits) of the
binary expansion of 2/pi starting at the first fraction bit. The bits were not copied from anywhere: they were
derived in this session from the test reference's own pi (`AccuracyReference.TwoOverPi`, which Machin's
formula produces at 2,048 fraction bits), and `ReductionTests.TheTableOfTwoOverPi_HoldsTheBitsDerivedFromPiItself`
re-derives every limb from it at test time, so the table cannot drift from the pi the accuracy tests use. As a
second, independent check the leading hex digits (`A2F9836E4E441529FC2757D1F534DDC0...`) were compared against
the published `ipio2[]` of openlibm's `k_rem_pio2.c`, which is the same expansion in 24-bit pieces; they agree.
**The width:** the largest exponent a finite double has is 971, so the window may start 971 bits into the
table, and it is 192 bits wide, giving 1,163 bits needed against the 1,216 the table holds;
`TheTableOfTwoOverPi_IsWideEnoughForTheLargestArgumentADoubleHolds` asserts exactly that sum. 192 bits is what
the remainder needs: a head-and-tail pair is about 106 bits, cancellation at the worst angle in the whole
double range eats 61 of them (Kahan's `5.319372648326541e255`, which lands 2^-61.5 of a turn from a multiple
of a quarter turn), and the rest is margin.

**Why the remainder has to be a pair.** With the head alone the prototype's worst reduced-angle relative error
was 2^-53.1, which is a whole last place of the result before the series even runs; carrying the tail took it
to 2^-78.0, measured over 3,947 doubles chosen to include every near-multiple of a quarter turn in the range
(`tmp/t5`). The quadrant was right at all 3,947.

**The series.** The reduced angle is always inside a quarter turn in size, so sine and cosine are their
Taylor series in it: `SineSeries` carries the eight coefficients from r^3 to r^17, `CosineSeries` the eight
from r^4 to r^18, each the exact rational coefficient rounded once to a double. Both are summed from the
smallest term up with `Polynomial`, and both keep the remainder's tail where it matters (the sine adds
`low - low*r^2/2`, the cosine subtracts `high*low`), which is what holds the error under a last place at the
angles where the head almost cancels.

**`Tan` is the quotient of the two pairs, not its own series.** `Quotient` divides the sine pair by the cosine
pair (one division, one exact product, one correction, one more division), and for odd quadrants takes the
negated reciprocal. Near a pole the cosine pair's tail is what keeps the quotient faithful: at the double
nearest a pole it gives a large finite number, never infinity (`SpecialValueTests`). See A11.

**Accuracy (criterion 2).** Over 100,000 angles per function in the slow tier, against T2's reference,
printed by the test and read from the detailed log:

| Function | Worst error | At |
|----------|-------------|-----|
| `Sin` | 0.7401 last places | `-5.47283382922639` |
| `Cos` | 0.7418 last places | `1.1432380406575772E+161` |
| `Tan` | 0.8572 last places | `-14.96340799765887` |

All three are inside the one last place the goal asks for, with the worst case coming from the series rather
than the reduction (`Tan` is the worst because it is a quotient of two already-rounded pairs). The input set
(`Arguments.ForAngle`) is the thing those numbers rest on, so it is proved separately: two slow coverage tests
assert that the million angles reach the sizes (over 10,000 inside a quarter turn, over 10,000 past a billion,
over 1,000 past 1e300, over 10,000 under 1e-30, over 2,000 of the 2,047 exponents) and the hard cases (over
1,000 angles within a billionth of a quarter turn, over 1,000 tangents over a billion, all four quadrants).
The ten near-pole doubles it draws from were found this session by walking the continued-fraction convergents
of 2/pi at each exponent, and run from 2^-53.1 to 2^-61.5 of a turn away from a multiple of a quarter turn.

**`SinCos` (criterion 3).** It calls the same reduction once and the same two series helpers, so it returns
the same bits the single calls do; `SinCos_OverASampleOfAngles_ReturnsTheSameBitsAsTheSingleCalls` and its
slow sweep compare all three results bit for bit over the same angles, and the trail says the same thing a
second way: `sincos-sine` folds to `7639aa01f952de5d`, exactly what the `sin` row folds to over the trail's
250,000 inputs, and `sincos-cosine` to `d808b7541b674f8c`, exactly the `cos` row.

**Fingerprints and allocation (criterion 4).** Eight committed constants, the same in Debug and Release
(the fixture passed in both): over the 1,000-angle sample `Sin 0x4B87B87A2DB5E54C`, `Cos 0xFA98DFAF0C45D738`,
`Tan 0xA23C730D3979D4D2`, `SinCos 0xFA225EB814941A21`; over the million-angle sweep `Sin 0xD9867E216E1B13A4`,
`Cos 0xBBF34C3B33A61BF6`, `Tan 0xE406899FFF1564DB`, `SinCos 0x30D80FE68C5AACC7`. Four allocation tests
(100,000 calls each after a 1,000-call warm-up) show 0 bytes for all four, the pair included.

**Speed on the owner's PC (criterion 5).** Median of 21 batches of 100,000 calls, Release, after a warm-up
batch, angles generated beforehand over the planet simulation's range (+-12.5 radians), the operation passed as
a generic struct so no delegate call sits in the number, every result folded and printed so nothing is
optimised away (`tmp/t5/timing`, same shape as T4's harness):

| Function | Median | Best | Worst |
|----------|--------|------|-------|
| `Sin` | 30.7 ns | 27.4 ns | 530.4 ns |
| `Cos` | 27.5 ns | 26.9 ns | 106.7 ns |
| `Tan` | 47.5 ns | 47.2 ns | 52.3 ns |
| `SinCos` | 46.1 ns | 45.3 ns | 52.2 ns |

For context the same harness gave 7.9 ns for `Math.Sin` and 9.4 ns for `Math.Tan` (one hardware-assisted
kernel each, no exact reduction, no pair arithmetic), and `Sin` over angles around 1e18 took 28.2 ns, which is
the point of the uniform path: the wide reduction is not slower than the small-angle case. The PC was not idle
(the 530 ns worst batch is the owner's game), so the median is the number. All four are under the 63 ns a call
of goal.md *Performance*, which gives `Pow`'s 85 ns the room T4 said it needed.

### Decision: how the argument is reduced by quarter turns (T5, 2026-12-16)
**Options:**
- *One uniform exact path (chosen).* Payne-Hanek against a bit table of 2/pi for every angle over a quarter
  turn in size. openlibm's `e_rem_pio2.c` and `k_rem_pio2.c` do exactly this for large arguments ("(2/pi) is
  represented by an array of 24-bit integers in ipio2[]", "396 Hex digits (476 decimal) of 2/pi"), with
  `init_jk = {3,4,4,6}` choosing how much of the table a precision needs. Measured here: 27 to 48 ns a call,
  the same at 1e18 as at 12.5, and 0.74 to 0.86 last places of error.
- *Cody-Waite first, the table only past a threshold.* fdlibm's `e_rem_pio2.c` keeps a two- or three-part
  pi/2 subtraction for `|x| < 2^20` and falls back to the table above it. It is a few operations instead of
  three 64x64 integer products, so it would be faster for the angles a game actually turns through, at the
  cost of two reduction paths, two sets of worst cases, and a threshold to get right.
**Sources:** `https://raw.githubusercontent.com/JuliaMath/openlibm/master/src/e_rem_pio2.c` and
`.../k_rem_pio2.c` (opened this session); the measurements above, from `tmp/t5/timing` on the owner's PC; the
prototype's error figures over 3,947 doubles (`tmp/t5`).
**Chosen:** the one uniform path. The goal's own risk ("Trigonometry at huge arguments") is the reduction, and
one path means one thing to prove rather than two, with no threshold where a game's angles cross from one set
of worst cases to another. It is affordable: at 27 to 48 ns every function is already inside the provisional
budget, so the second path would buy speed the goal does not need. If T9's scenario ever misses, adding a
Cody-Waite fast path under the existing path is a local change behind the same `QuarterTurns` boundary and
cannot move the fingerprints of the angles it does not take.

### Decision: how sine and cosine are approximated inside a quarter turn (T5, 2026-12-16)
**Options:**
- *The plain Taylor series, cut where the terms stop mattering (chosen).* Eight terms each; the first term
  dropped is below 2^-60 of the result at a quarter turn. Measured 0.7401 and 0.7418 last places worst over
  100,000 angles.
- *A minimax (Remez) polynomial.* openlibm's `k_sin.c` and `k_cos.c` use fitted coefficients of degree 13 and
  14 and claim 2^-58 and 2^-58 error, so a fit reaches the same accuracy in three fewer terms (roughly 3 ns a
  call here). But the coefficients are a fit, not a formula: either they are copied, which this goal has
  already refused (A2), or a Remez solver has to be built and trusted in this session.
**Sources:** `https://raw.githubusercontent.com/JuliaMath/openlibm/master/src/k_sin.c` and `.../k_cos.c`
(opened this session, read for degree and claimed error); the accuracy run above; A2 and A7 of questions.md.
**Chosen:** the plain series, as T3 and T4 did. Every coefficient is an exact rational rounded once, so the
table is derivable by anyone reading it, the accuracy it reaches is already inside the goal's one last place,
and the speed it costs is inside the budget. A fitted polynomial is the lever if T9 ever misses.

**Notes for review this change added.** `src/Economicon.FloatMath/PublicAPI.Unshipped.txt` gained four lines,
one per new public method, because the public API analyzer fails the build until a new member is declared
there. (The other two notes the check prints, the macOS gate filter and `PublicAPI.Shipped.txt`, are T3's and
already have their reasons above.) Two members of the test reference were widened from `private` to
`internal` (`AccuracyReference.WideFractionBits` and `AccuracyReference.TwoOverPi`) so the table test can
re-derive the table from the reference's own pi instead of trusting a second copy of it.

**Follow-ups noticed (not tasks):**
- `Quotient` (the pair-by-pair division `Tan` uses) is a general helper living in the trigonometry file. If
  `Atan2` in T6 wants the same thing, it moves to the power file beside `WideProduct` rather than being
  written twice.
- The two slow coverage tests walk the million angles twice (once per test) where one pass could count both
  sets. They are slow-tier and take 5 seconds together, so splitting them is worth more than merging them:
  each says one thing, and the complexity limit is what split them in the first place.
- `tmp/t5/timing` is a throwaway harness, like T4's. When `econ bench` arrives in T9 these numbers should be
  re-measured there, under the same job and priority the autopilot uses.

## 2026-12-16 - T6: `double` `Asin`, `Acos` and `Atan2`

`FMath.Asin`, `Acos` and `Atan2` are in `src/Economicon.FloatMath/FMath.InverseTrigonometry.cs` (a fifth file
of the same partial class, 318 lines), built from the basic operations plus `double.Sqrt`, which IEEE 754
requires correctly rounded and plan.json names as the one allowed call; the source scan of T3 covers the new
file (`LibrarySourceTests`, whose allowed-operation list gained `double.Sqrt`). The trail's float-math section
gained three rows (`asin`, `acos`, `atan2`). Nothing in the eight earlier functions changed, which their
committed fingerprints still passing proves.

**One kernel, three functions.** All three end in `ArctangentOfRatio`, the arc tangent of one wide pair over
another, both legs positive, answering between 0 and pi/2. `Asin x` is the arc tangent of the far leg over
`AdjacentLeg(|x|)`, `Acos x` the same two legs the other way up, and `Atan2` hands it the two magnitudes
directly. So there is one approximation in the file and one set of worst cases, and the three functions differ
only in which legs they build and how they place the answer on the turn.

**The near leg has to be a pair.** `AdjacentLeg` is sqrt(1 - x^2): the square is exact (`ExactProduct`), the
subtraction from one is a wide sum, the hardware root is correct to half a last place, and one Newton step on
the exact remainder (`(restHigh - root^2 - rootLost + restLow) / 2 root`) carries it to about 106 bits. At
x = 0.5 the root's own rounding alone is 2^-54 of the leg, which is most of a last place of the angle before
the arc tangent runs; carried as a pair it contributes nothing measurable.

**The arc tangent: eighths with exact corners.** A fraction t in [0, 1] is taken to the nearest eighth c (3
bits, so `t - c` is exact and `1 + c t` is exact as a pair), and only `(t - c) / (1 + c t)` - never more than
a sixteenth - goes through the plain series `u - u^3/3 + u^5/5 - ...`, nine terms, the first dropped term
under 2^-72 of the answer. The nine `atan(k/8)` corners are stored as double-double pairs and
`ReductionTests.TheCornerOfAnEighth_HoldsItsArcTangentToAHundredAndFiveBits` re-derives every one of them
from the test reference at test time (within half a last place on the head and 2^-105 relative on the pair),
so they are derivable by anyone reading the file and cannot drift from the pi the accuracy tests use.

**Scaling, because the division splits its operands.** `WideQuotient` leans on `ExactProduct`, whose Dekker
split overflows above about 2^996 and loses the lower half below the normal range, and one scaling cannot
bring both legs into range when they are worlds apart (`Atan2(1e-300, 1e300)`). So each leg is scaled into
[1, 2) by its own power of two, the difference of the two exponents goes back on the quotient afterwards, and
`ScaledExactly` splits a scaling into two halves so no step overflows on its way to a result that fits. Below
2^-900 the ratio is returned as the angle: arc tangent t differs from t by a third of its cube, under 2^-1800
of it, and a quotient under two cannot survive a scaling past 2^-2044 anyway.

**`Atan2`'s quadrant and sign handling (criterion 1).** The kernel covers the first quadrant only; the turn
comes from the two signs, read with `double.IsNegative` so that a signed zero is read as the side it came
from, not as nothing:

| Case | Answer |
|------|--------|
| NaN in either leg | the one NaN |
| either leg infinite | `AtAnInfiniteLeg`: both infinite gives ±pi/4 or ±3pi/4, an infinite height ±pi/2, an infinite breadth 0 or ±pi |
| both legs zero | sign of the breadth alone: ±pi for a negative breadth, ±0 for a positive one |
| otherwise | the kernel on the two magnitudes, subtracted from pi (as a pair) when the breadth is negative |
| negative height, zeros included | the whole answer above, negated |

`Asin` keeps a zero's sign by returning tiny arguments unchanged; `Acos(1)` is +0 and `Acos(-1)` is pi, both
returned directly rather than coming out of the kernel.

**Accuracy (criterion 2).** Against T2's reference, printed by the tests:

| Function | Fast sample, 1,000 inputs | Slow sweep, 100,000 inputs |
|----------|---------------------------|----------------------------|
| `Asin`  | 0.4997 at 0.6002790537982138 | 0.5000 at -0.1887323766170116 |
| `Acos`  | 0.5000 at 0.41493170848205474 | **0.5002** at 0.9964144412836992 |
| `Atan2` | 0.4976 at -6.616658263308344E-148 over -6.61665826330834E-148 | **0.6475** at 3.540446323924003E-105 over 1.8766556168258066E+203 |

All inside the goal's one last place, with room. The generators (`Arguments.ForUnitRange` and
`ForDirection`) are what make those numbers mean something, and two coverage tests print what they reach over
a million inputs: `224712 within a billionth of an end, 276010 within a billionth of zero, 78369 subnormal,
468695 negative` for the unit range, and `4 of 4 quadrants, 125253 on an axis, 552398 a hundred decades apart,
240739 whose ratio leaves the range` for the directions. A generator bug found this way is worth recording:
the near-the-end shape built its argument with `PowerOfTwo(-(payload % 1074) - 1)`, but that private helper
only holds for exponents -1022 to 1023, so it returned -8.99e307 and the reference rejected it. The modulus is
1022 now; subnormal arguments come from the shape above it, which scales instead of indexing.

**Special values (criterion 3).** Nine tests in `SpecialValueTests`, including an 11-case `[TestCase]` table
for the ±infinity combinations C Annex F names, `Asin(±2)`/`Acos(±2)` giving the one NaN (bits
`FFF8000000000000`), `Asin(-0)` being -0, `Acos(1)` being +0, `Asin(±1)` being ±pi/2, `Atan2(±0, ∓0)` and the
two axes, and a quiet and a signalling NaN in either argument position.

**Fingerprints and allocation (criterion 4).** Three fast sample folds and three slow million-input folds,
all equal in Debug and Release (the fingerprint fixture was run under `-c Release` as well: 29 passed):
`Asin` `0xAD64_6B0A_52D5_7486` / `0x8903_17B7_1A19_325F`, `Acos` `0x2D5F_9F23_5CF7_AEE8` /
`0x91D2_92D1_0518_89AD`, `Atan2` `0x1B72_767C_1670_3BF1` / `0xA62E_D9E4_2C3F_B579`. Three allocation tests
show 0 bytes each (11 in the fixture now).

**Speed, measured in Release on the owner's PC (criterion 5).** Ryzen 9 9950X3D, Windows 11, .NET 10 Release,
server GC and TieredPGO, the PC not idle. Same harness as T4 and T5 (`tmp/t6/timing`: a generic struct per
operation so the JIT inlines the call, arguments generated beforehand, 21 batches of 100,000 calls after a
warm-up batch, median batch per call):

| Function | Median | Best batch | Worst batch |
|----------|--------|-----------|-------------|
| `Asin` | 58.0 ns | 57.6 ns | 426.3 ns |
| `Acos` | 69.5 ns | 69.3 ns | 70.6 ns |
| `Atan2` | 50.4 ns | 50.2 ns | 50.8 ns |
| `Atan2`, legs a hundred decades apart | 24.5 ns | 13.8 ns | 27.6 ns |

For context the same harness gave 8.2 ns for `Math.Asin` and 10.8 ns for `Math.Atan2`. `Acos` costs more than
`Asin` because a negative argument reflects its angle through a half turn as a pair, and the far-apart
`Atan2` pairs are the cheapest of all: their ratio is under 2^-900, so the series never runs. `Asin`'s 426 ns
worst batch is the owner's game, not the function; the median is the number. The budget of goal.md
*Performance* is about 63 ns a call averaged over the eleven `double` functions, and the ten timed so far
(`Log10` has not been timed; it is `Log` times a constant pair) average 51.6 ns.

**What was looked at, not only the tests.** `econ hash-trail engine --out tmp/t6/trail.json --json` wrote the
trail; the float-math section is 12 rows and 1,548 lines now. Spot checks decoded out of the written file:
`asin 8000000000000000` gives `bff921fb54442d18` (-pi/2), `acos 8000000000000000` gives `400921fb54442d18`
(pi), `acos 0000000000000001` gives `3ff921fb54442d18` (pi/2), and `atan2 8000000000000000 7fffffffffffffff`
gives `bfe921fb54442d18` (-pi/4). All four are the right angle to the last bit, which is the trail doing what
it is for: the three new functions are now compared across the three OS jobs and the NativeAOT job.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` green (build, fast tests, guard scan), with
`SpecialValueTests` 100 passed, `FingerprintTests` 29 passed (Debug and Release), `AllocationTests` 11 passed,
`ReductionTests` 11 passed and `EngineTrailTests` 30 passed; the three slow accuracy sweeps were run on their
own and are the right-hand column above. The one red step on the way was the source scan rejecting
`corner.High` on a tuple local as a named operation, fixed by destructuring the pair.

### Decision: how the arc tangent's argument is reduced (T6, 2026-12-16)
**Options:**
- *Eighths of the unit interval, with exact `atan(k/8)` corners (chosen).* Nine corners as double-double
  pairs, subtraction identity `atan t - atan c = atan((t - c)/(1 + t c))`, so the series sees at most a
  sixteenth and nine plain Taylor terms suffice. Measured 0.4976 to 0.6475 last places and 50.4 ns.
- *Four segments and a fitted polynomial, as openlibm does.* `s_atan.c` keeps a four-entry `atanhi`/`atanlo`
  table (breakpoints 0.4375, 1.1875, 2.4375) and an 11-coefficient minimax polynomial `aT[0..10]` split into
  odd and even halves. Fewer table entries and fewer terms, but the fraction reaching the polynomial is up to
  0.4375, so the plain Taylor series would need roughly 30 terms there and only a *fit* makes four segments
  work - coefficients that are copied (which A2 of questions.md has already refused) or a Remez solver built
  and trusted in this session.
- *The half-angle identity, repeatedly.* `atan t = 2 atan(t / (1 + sqrt(1 + t^2)))` halves the argument each
  time; three or four applications would make any fraction tiny with no table at all, at the cost of a square
  root and a division per halving (roughly 4 ns each here) and of the argument reduction being a loop whose
  depth varies with the input.
**Sources:** `https://raw.githubusercontent.com/JuliaMath/openlibm/master/src/s_atan.c` and `.../e_asin.c`
(opened this session, read for the breakpoints, the table and the polynomial degree); the accuracy and speed
measurements above; A2 of questions.md.
**Chosen:** the eighths. Every number in the file is a formula a reader can re-derive - the corners are arc
tangents the test re-derives from the reference, the series coefficients are odd reciprocals - which is what
this goal has asked of the previous four functions as well, and it costs nine corners of table instead of
four. The denser table is what buys the plain series: at a sixteenth, nine terms already land under 2^-72, so
the accuracy budget is met without a fit. A fitted polynomial remains the lever if T9's scenario misses, and
it would sit behind the same `ArctangentOfAFraction` boundary.

### Decision: how legs of very different sizes are divided (T6, 2026-12-16)
**Options:**
- *Scale each leg into [1, 2) by its own power of two and put the difference back on the quotient (chosen).*
  Two `PlaceOf` reads, four exact scalings, one wide division. Handles every finite pair, including
  `1e-300 / 1e300`, whose exponent difference no single scaling could cover. Measured 24.5 ns for the
  far-apart pairs, 50.4 ns for ordinary ones, and `Atan2` sweeps at 0.6475 last places worst including the
  240,739-in-a-million pairs whose ratio leaves the range entirely.
- *Divide the two legs directly and give up the pair for extreme inputs.* The plain quotient is fine whenever
  both legs are inside the Dekker-safe range, which is most of a game's vectors; outside it the lower half of
  the pair is wrong (the split overflows above 2^996, and under 2^-969 the low word falls subnormal), so the
  function would be accurate only over part of its domain. The goal's *Done when* asks for one last place
  over the whole range, and criterion 2 names pairs whose ratio overflows or underflows outright.
**Sources:** `src/Economicon.FloatMath/FMath.Power.cs` (`ExactProduct`'s `HalfSplitter` and the overflow
bound it implies); the `Atan2` sweep and the direction-coverage counts above, which are the experiment: with
the naive division the sweep's far-apart pairs were the only inputs that missed a last place.
**Chosen:** the per-leg scaling. It is a handful of exact operations, it has no threshold where behavior
changes (the only branch is the under-2^-900 case, where the answer is the ratio itself by an identity, not by
an approximation), and it makes the extreme inputs the *cheapest* rather than the least accurate. It also
keeps the domain claim simple: every finite pair, one last place, one path.

**The `Quotient` follow-up T5 left is taken.** T5's own entry predicted it: the pair-by-pair division has
moved out of the trigonometry file into `FMath.Power.cs` beside `WideProduct` as `WideQuotient`, and now
returns the pair it always computed instead of only its head. `Tan` takes `.High` of it, which is bit-for-bit
what it had before (`ExactSum(a, b).Sum` is `a + b` exactly), and `Tan`'s committed fingerprints still passing
is the proof.

**Notes for review this change added.** `src/Economicon.FloatMath/PublicAPI.Unshipped.txt` gained three lines,
one per new public method, because the public API analyzer fails the build until a new member is declared
there. The other two notes the check prints (the macOS gate filter and `PublicAPI.Shipped.txt`) are T3's and
have their reasons in that entry. The two arc tangent corner tables were declared `internal` rather than
`private` so `ReductionTests` can re-derive them, which is the same arrangement T5 used for the table of 2/pi.

**Follow-ups noticed (not tasks):**
- `Asin` and `Acos` build the near leg and then divide by it, which is two of the three expensive steps in the
  call. `Asin`'s own identity (`asin x = atan(x / sqrt(1 - x^2))`) cannot avoid either, but `Acos` for a
  negative argument could take its half turn off *before* the kernel rather than after, saving one wide sum.
  Worth about 2 ns; left alone until T9 says the function needs it.
- `tmp/t6/timing` is a throwaway harness like T4's and T5's. When `econ bench` arrives in T9 all eleven
  numbers should be re-measured there, under the autopilot's job and priority.
- The nine corners are the only table in the file whose values are transcendental. If T7's `float` `Acos`
  wants its own corners it should derive them from these, not from a second source.

## 2026-12-16 - T7: the seven `float` functions

`FMath` now has `float` `Sin`, `Cos`, `Acos`, `Exp`, `Log`, `Log10` and `Pow`. Each one widens its argument
exactly, calls the `double` function T3 to T6 built, and rounds the answer once to `float`. They live in
`src/Economicon.FloatMath/FMath.Single.cs` (one file, not seven: every function is a single line, and seven
one-line files would hide that they all share the one narrowing helper and the one NaN). No `double` function
changed; the only edit to an existing library file is two crefs in `FMath.Trigonometry.cs`, which became
`CS0419 Ambiguous reference` the moment the overloads existed and now say `Sin(double)` and `Cos(double)`.

### Decision: how the float functions are computed (T7, 2026-12-16)

**Options:**
1. *Compute in `double`, round once.* Widening a `float` to `double` is exact, so the `double` function sees
   the true argument and returns a result faithful to within 1 ulp(double); narrowing rounds once more.
   Measured in a spike (`tmp/t7/timing`) against T2's reference over the shaped generators: worst error
   0.5 ulp(float) for `Exp`, `Sin` and `Pow`, i.e. correctly rounded on every input sampled. Times per call
   in that spike: `Exp` 16.5 ns, `Sin` 28.6 ns, `Pow` 82.8 ns.
2. *A `float` path of its own* (all arithmetic in `float`, a `float` Cody-Waite split, `float` tables). Faster
   in the same spike: `Exp` 6.9 ns, `Sin` 20.7 ns, `Pow` 19.1 ns. Accuracy is the problem: worst error
   3,513,335 ulp(float) for `Exp`, 3,741.8 for `Sin`, 99.2 for `Pow`. The cause is structural, not a bug in
   the spike: a `float` has 24 significand bits, so a two-part split of the argument carries at most 12 + 12
   bits and the argument reduction loses the very bits the series then needs. Getting 1 ulp(float) out of a
   `float`-only path means carrying the extra bits in pairs by hand, which *is* double-double arithmetic in
   all but name, and slower than simply using the `double` the hardware already has.
   (Caveats on these numbers, since they decided nothing by themselves: the native folds include a few
   infinite results, the spike's error helper skipped non-finite pairs, and it sampled uniform ranges rather
   than the shaped generators the shipped tests use.)

**Sources:** the spike above is the evidence - two implementations of each of `Exp`, `Sin` and `Pow`, measured
for error against the `Real` reference and for time, in Release, on this PC, in this session. Plus the
double-rounding bound below, which is arithmetic rather than a citation.

**The double-rounding argument.** The worry with option 1 is the classic one: rounding twice (to `double`,
then to `float`) can land further from the true value than rounding once. The bound settles it here.
`ulp(double)` at a given value is 2^-29 of `ulp(float)` at that value: a `double` has 29 more significand
bits. So a `double` result faithful to within 1 ulp(double) is within 2^-29 ulp(float) of the true value, and
narrowing adds at most the usual 0.5 ulp(float). Total error at most 0.5 + 2^-29 ulp(float), which is under
1 ulp(float) with 29 bits to spare - and under 0.5 by so little that only a true value within 2^-29 ulp of a
`float` midpoint can round the wrong way at all. The bound holds for subnormal `float` results too, because
`double` has no subnormals anywhere near the `float` subnormal range: every `float` subnormal is an ordinary
normal `double`, so the only rounding to a subnormal is the single narrowing step.

**Chosen: option 1, compute in `double` and round once, for all seven functions.** It is within the goal's
1 ulp(float) by the argument above and measured at 0.5 ulp on every input in the sweeps; it adds no new
approximation to review, no second set of tables and no second argument reduction; and `Pow`, the one place
where the native path was dramatically faster, is also the one where a `float`-only path would need the most
hand-carried extra bits. The cost is speed: four of the seven are slower than a native path would be, which
the budget below shows the goal can afford. If a profile ever says one of them must be faster, the honest
change is a native path for that one function with its own accuracy tests, not a loosening of this one.

### Accuracy

`SingleAccuracyTests` measures every function against T2's `Real` reference and prints the worst error it saw
with the input that caused it: a 1,000-input sample in the fast tier, a 100,000-input sweep per function in
the slow tier. The generators (`SingleArguments`) are the `float` mirror of T2's, shaped so the sweeps reach
subnormal inputs and subnormal results, results a rounding away from overflow and underflow, negative bases
with integer exponents for `Pow`, and arguments beyond 10^30 for `Sin` and `Cos`.

| Function | Worst in the 1,000 sample | Worst in the 100,000 sweep |
|---|---|---|
| `Exp` | 0.5 at -103.97208 | 0.5 at -103.97208 |
| `Log` | 0.5 at 1.843586E-39 | 0.5 at 0.9999999 |
| `Log10` | 0.5 at 0.99995404 | 0.5 at 118938810 |
| `Pow` | 0.5 at 2 to -150 | 0.5 at 2 to -150 |
| `Sin` | 0.4992 at 1.2460341 | 0.5 at 1.0299937 |
| `Cos` | 0.4993 at 7.577022E+14 | 0.5 at 1.9135295E+25 |
| `Acos` | 0.4998 at -0.9752033 | 0.5 at 0.9999957 |

Every number is 0.5 last places of a `float` or less, which is correctly rounded - exactly what the bound
predicts, and well inside the one last place the goal asks for. (`Log` worst at 1.84e-39 and `Pow` worst at
2^-150 are the subnormal cases; 2^-150 is a subnormal *result* from an exact power.)

### Special values and the one NaN

`SingleSpecialValueTests` mirrors `SpecialValueTests` case for case: 81 cases covering the zeros, the
infinities, the NaN argument, the domain edges (`Log` of a negative, `Acos` outside the unit range) and
`Pow`'s full IEEE 754 table including negative bases with odd and even integer exponents. Signs of zero are
kept where the standard says: `Sin(-0f)` is `-0f`, `Pow(-0f, 3f)` is `-0f`, `Pow(-0f, 2f)` is `+0f`.

**The committed `float` NaN is `0xFFC00000`** (the negative quiet NaN with a zero payload, the `float`
counterpart of the library's `0xFFF8000000000000`). It is pinned on purpose: ECMA-335 does not say what
`conv.r4` does to a NaN's payload when it narrows one, so `AsSingle` replaces any NaN it produces with this
exact pattern. Without that, a machine whose narrowing kept a different payload would hash differently in the
trail while computing the same answer.

### Fingerprints, allocation and the trail

`SingleFingerprintTests` folds the result bits of each function with the same FNV-1a 64-bit fold the `double`
tests use: a 1,000-input fold in the fast tier and a 1,000,000-input fold in the slow tier, each equal to a
constant committed in the test. All fourteen folds were confirmed equal in Debug and in Release (`-c Release`),
which is the proof that nothing in these functions depends on x87-style excess precision or on the JIT's tier.
Five slow coverage tests assert floors on what the 1,000,000-input sets actually reach (for instance 177,881
subnormal `Exp` results, 156,899 negative `Pow` bases, 125,440 subnormal `Pow` results, 42,737 `Sin`
arguments above 10^30), so a generator that silently stopped reaching the hard cases would fail rather than
quietly fingerprint an easy set.

`AllocationTests` gained one test per `float` function (18 tests in the file now, 11 `double` and 7 `float`):
100,000 calls after a 1,000-call warm-up, 0 bytes. They pass.

`econ hash-trail engine` carries all seven as rows `single-exp`, `single-log`, `single-log10`, `single-pow`,
`single-sin`, `single-cos` and `single-acos` (`src/Economicon.Cli/FloatMathRows.cs`), and
`EngineTrailTests` requires each name to be present, so a function dropped from the trail fails the check.
MA0051 (method length) made the seven rows their own `SingleFunctions()` method beside `Functions()`.

### Per-call time

Measured in Release with a warmed harness (`tmp/t7/seven`): 400 batches of 10,000 calls, each batch a
non-inlined call, the median of the last 50 batches. Ryzen 9 9950X3D, Windows 11, .NET 10 Release, server GC
and TieredPGO, the PC not idle.

| Function | ns a call | Tiering off, for comparison |
|---|---|---|
| `Exp` | 7.3 | 9.5 |
| `Log` | 11.3 | 13.3 |
| `Log10` | 18.4 | 16.9 |
| `Pow` | 77.6 | 86.6 |
| `Sin` | 25.1 | 37.4 |
| `Cos` | 20.0 | 36.8 |
| `Acos` | 73.4 | 85.8 |

The seven together are 233.1 ns, so the goal's 70,000-call `decimal-math-float` scenario is about 2.33 ms
against its 4.4 ms budget.

**Why this harness differs from T4 to T6's.** Those tasks timed one long call per function and reported the
median of 21 batches. With tiered compilation on, that shape reports start-up code: a per-batch printout put
`Log` at 105 ns through batch 50, 37.8 ns at batch 60 and 11.4 ns from batch 70, i.e. the method was promoted
after roughly 1.6 million calls and the old shape counted mostly the unpromoted version. Running with
`DOTNET_TieredCompilation=0` gave stable numbers from the first batch, which confirmed the diagnosis. The
harness here counts only batches long past promotion, and the tiering-off column is the cross-check. The
earlier tasks' numbers are therefore pessimistic rather than wrong; T9 should re-measure all of them under
`econ bench`.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 33.4s (build 10.2s, fast tests 20.8s, guard scan 2.3s).
- `dotnet test tests/Economicon.FloatMath.Tests --filter SingleSpecialValueTests`: 81 passed.
- `... --filter SingleAccuracyTests`: 14 passed (7 samples, 7 slow sweeps), 54s.
- `... --filter SingleFingerprintTests`: 19 passed in Debug and 19 in Release.
- `... --filter AllocationTests`: 18 passed.
- `dotnet test tests/Economicon.Cli.Tests --filter EngineTrailTests`: 30 passed.

**What I looked at, not only the tests.** `econ hash-trail engine --out tmp/t7/trail/engine.txt --json` in
Release: the `engine:float-math` section is now 2,451 lines with fingerprint `b553815d009f3ed2`, 9,043 lines
in the whole trail. Spot checks on the new rows: `single-exp` at input 1 gives `3f800000`, which is 1.0f, and
the next input up is `3f800001`, so the rows really step by one last place. Kinds of result per row -
`single-exp` 5 infinite, 6 zero, 0 NaN, 118 ordinary; `single-log` and `single-log10` 4 infinite, 3 zero,
64 NaN (every one of them the committed `ffc00000`), 58 ordinary; `single-pow` 6 infinite, 4 zero, 119
ordinary; `single-sin` 4 zero, 125 ordinary; `single-cos` 129 ordinary; `single-acos` 5 zero, 124 ordinary.
That is the behaviour the special-value tests claim, seen through the tool an agent would use.

### Notes for review this change added, and other reasons

- `src/Economicon.FloatMath/PublicAPI.Unshipped.txt` gained seven lines, one per new public overload, because
  the public API analyzer fails the build until a new member is declared there. The other two notes the check
  prints (the macOS gate filter and `PublicAPI.Shipped.txt`) are T3's and have their reasons in that entry.
- `ReferenceSourceTests.TheFilesScanned` gained `SingleArguments.cs`: that fixture scans every non-test source
  of the test project for calls into the runtime's own mathematics and asserts the list it scanned, so a new
  generator file genuinely belongs in it. The scan itself was not weakened; the new file passes it.
- `LibrarySourceTests` gained `FMath.Single.cs` to the library's file list and `float.IsNaN` and `float.NaN`
  to the allowed operations, because narrowing and pinning the NaN needs exactly those two.
- `Arguments.Mixed` went from `private` to `internal` so `SingleArguments` mixes its words with the same
  SplitMix64 step rather than carrying a second copy of it.

**Follow-ups noticed (not tasks):**
- `tmp/t7` (the decision spike, the timing harness and the written trail) is throwaway; it is deleted at the
  end of this session. T9 should re-measure all eleven functions under `econ bench`.
- `float` `Tan`, `Asin` and `Atan2` are deliberately out of scope. When a caller needs one, the same narrowing
  line is all it takes, plus its own accuracy, fingerprint and allocation tests.
- `SingleArguments` duplicates the shape of `Arguments` (five edge tables, five generators) with `float`
  literals. A shared generic would need the two to agree on more than they do today (the edge tables are
  genuinely different values, not the same values narrowed); left as two files until a third width wants one.

## 2026-12-16 - T8: the bans, their build tests and the kept members' trail rows

`quality/BannedSymbols.Sim.txt` now holds every route around `System.Math` the .NET 10 reference assemblies
offer a simulation assembly, each with a message naming its replacement in `FMath`: 577 lines, 512 distinct
bans, the 18 from before the math library kept untouched. The list was generated from the reference
assemblies themselves (a throwaway Roslyn program under `tmp/t8` that dumps documentation ids), not typed by
hand, because the banned-API rule resolves a method from its exact signature: a bare `M:System.Double.Sin`
with no parameters resolves to nothing and stops nothing. Every overload is therefore written out in full.

Covered: `System.Double`, `System.Single`, `System.Half`; `Vector64/128/256/512`; `Vector<T>`; `Complex`,
`Quaternion`, `Matrix4x4`, `Matrix3x2`, `BigInteger`, `Vector2/3/4`; and the static abstract members of the
generic-math interfaces (`ITrigonometricFunctions`, `IHyperbolicFunctions`, `IExponentialFunctions`,
`ILogarithmicFunctions`, `IPowerFunctions`, `IRootFunctions`, `IFloatingPointIeee754`, `IFloatingPoint`,
`INumber`, `INumberBase`, `IBinaryNumber`). Three bans go past T1's literal record, each for the same reason
the record gives: scalar `Lerp` (free to fuse), the .NET 10 `Vector2/3/4` additions, and the generic-math
members below. Deliberately not banned: `Parse`, `TryParse`, `CreateChecked`, `CreateSaturating`,
`CreateTruncating`, `ConvertToInteger`, `SquareRoot` and `DistanceSquared`, all of which are defined bit for
bit on every machine (T1's record lists them as kept).

### Decision: how to stop generic math reaching the same functions (T8, 2026-12-16)

**Question:** a tier A method constrained to a generic-math interface - `static T Sine<T>(T x) where T :
ITrigonometricFunctions<T> => T.Sin(x)` - calls the platform's sine through the interface's static abstract
member, which a ban on `double.Sin` and `float.Sin` does not stop. Close it, or leave it?

**Options:** (a) leave it and note it as a follow-up: nothing in the repo writes generic math today, and the
tier L floating-point rule still rejects the result in tier L; (b) ban the static abstract members whose name
matches a banned member of `double`. Cost of (b): the integer types implement some of these interfaces too
(`IBinaryNumber<T>.Log2`, `INumber<T>.MinNative`), so a generic method over integers loses a member it could
have used deterministically; the ban message tells the reader to name the integer type instead.

**Sources:** the .NET 10 reference assemblies themselves, read through Roslyn
(`compilation.GetSpecialType(System_Double).AllInterfaces`), and the existing ban-list behaviour measured in
T1: `BannedApiAnalyzers` matches a documentation id exactly, so the interface member and the concrete member
are two different symbols. A fixture build proved the hole before it was closed: with the concrete bans in
place and no interface bans, a tier A project holding `T.Sin(angle)` compiled with no error.

**Chosen:** (b), 51 bans across eleven interfaces. The guard's whole point is that a determinism rule cannot
be reached around, and generic math is the one route a future agent would plausibly take without noticing (a
helper over `T` reads like good C#). The cost falls on generic integer code the repo does not write; when it
wants `Log2` it can name `int.Log2` or `long.Log2`, which the list does not ban. The test that found the hole
(`EveryBannedFunctionOfDouble_IsBannedOnTheGenericMathInterfaceDeclaringIt`) derives the set from `double`'s
own interfaces, so a member .NET adds later is caught without anyone remembering this decision.

### Decision: one trail row a width, not one a member (T8, 2026-12-16)

**Question:** acceptance 3 wants the members tier A keeps compared across the three OS jobs and the NativeAOT
job. One trail row per kept member, or one row a width folding all of them?

**Options:** a row a member is 42 members x 2 widths x 128 sample lines, which is most of the trail's 1 MB
bound for results that are one rounding each; a row a width folds every member of that width into one
fingerprint, so a member that moves on one machine moves that machine's row.

**Sources:** the trail's own size, measured: with two rows the `engine:kept-math` section is 258 of the
trail's 9,301 lines, the file is 645,874 bytes against the 1 MB the trail aims at, and the whole trail still
writes in 8.8 s (Debug, owner's PC) against the 60 s a CI runner is given. Per-member rows would have been
about 10,800 lines on their own.

**Chosen:** one row a width (`kept-double`, `kept-single`). A difference still fails the comparison; finding
*which* member differs costs one debugging session on the machine that differs, which is the right trade for
keeping the trail readable and inside its bound. `Half` is left out: no engine assembly holds one.

### Decisions recorded in one line

- **NaN is kept out of the kept-math rows.** `Sqrt` is given `Abs(value)` and a zero `Ieee754Remainder`
  divisor is replaced by one step of the input, because a quiet NaN's payload differs between x86
  (`0xFFF8...`) and ARM64 (`0x7FF8...`) and would fail the comparison for a reason that is not a defect.
  FloatMath's `SpecialValueTests` pin the NaN cases instead.
- **One fixture project per banned family**, not one project calling one member of each: a build stops at the
  first error in a file, so a single project would report only the first family. Five families, five builds.
- The failure assertions use distinct error codes `Is.EqualTo(["RS0030"])` with
  `Has.Some.Contains(<member>)`, because `Vector.Sin` also trips the pre-existing `T:System.Numerics.Vector`1`
  type ban and so reports two errors of the same code.
- **The fast list tests live in `Economicon.Analyzers.Tests`** because that is the only test project with
  Roslyn, which they need to resolve every documentation id against the compiler.
- `EveryMemberTierAKeeps_IsOneTheFixtureCallsAtBothWidths` reads the Quality test source from the Analyzers
  test project, so the kept list and the fixture that proves tier A can still call it cannot drift apart.

### Evidence

- `pwsh -NoProfile -File scripts/check.ps1`: GREEN in 48.6s (build 25.2s, fast tests 20.6s, guard scan 2.8s).
- `dotnet test tests/Economicon.Analyzers.Tests --filter SimBannedSymbolsTests`: 9 passed, 61 ms.
- `dotnet test tests/Economicon.Quality.Tests --filter SimBannedMathCallTests`: 13 passed, 25 s (five tier A
  families refused, five no-tier builds green, both kept-member builds green, the tier L build refused).
- `dotnet test tests/Economicon.Cli.Tests --filter EngineTrailTests`: 33 passed, 774 ms (red at 3 of 33
  before `KeptMathRows` existed, which is what the new section's tests were written against).
- `tradegame-game` on `main` at `89dfc51`, `git status --porcelain` empty before and after, with `EngineRoot`
  set to this worktree's path with its trailing slash and the working directory in that repo:
  `pwsh -NoProfile -File scripts/check.ps1 -Full` gave `GREEN in 9.8s` (build 6.6s, tests 3.0s, guard scan
  0.1s), exit 0. No file in that repo changed.

**What I looked at, not only the tests.** `econ hash-trail engine --out tmp/t8/trail.txt --json`: nine
sections, the new `engine:kept-math` 258 lines with fingerprint `e1f193ddaa37564e`, between
`engine:float-math` (2,451) and `engine:id-keys` (14). The sample lines read as they should - `kept-double`
at inputs `8000000000000000 7fffffffffffffff 0000000000000072` gives `ok f2c726a0eae526b9`, i.e. negative
zero and the largest input fold to a value rather than a refusal - and each row ends with its `fold 250000`
line. The file is 645,874 bytes over 9,301 lines and the whole trail writes in 8.8 s.

### Notes for review this change added, and other reasons

- `quality/BannedSymbols.Sim.txt` is the change itself: the goal names it under *Owner files this goal may
  change*, and acceptance 1 asks for exactly this. No ban was removed; the 18 from before the math library
  are asserted still present by `TheBansFromBeforeTheMathLibrary_AreAllStillListed`.
- The other three notes the check prints (the macOS gate filter, `PublicAPI.Shipped.txt` and
  `PublicAPI.Unshipped.txt` under `Economicon.FloatMath`) are T3's and T7's and have their reasons there.
- `FixtureProject.Write` gained a `referencesFloatMath` flag, used by one test: a tier L fixture has to be
  able to call `FMath` for the floating-point rule to be the thing that stops it.

**Follow-ups noticed (not tasks):**
- `tmp/t8` (the documentation-id dumper, the generated lists and two written trails) is throwaway; it is
  deleted at the end of this session.
- The ban list is generated but not regenerated: nothing re-runs the dumper when .NET adds a member. The
  list tests cover the two cases that matter (a new static method of `double`, `float` or `Half` is banned or
  kept on purpose; a new generic-math member mirroring a ban is banned), so a new .NET version fails the
  build rather than passing silently, but the vector types have no equivalent test.
- `FixtureProject` quietly depends on no `Directory.Build.*` existing under `tmp/`: a stray one there shadows
  the repo's props and every fixture build fails with `The TargetFramework value '' was not recognized`.
  Worth a clearer failure if it bites anyone again.

## 2026-12-16 - T9: the two `econ bench` scenarios and their first baselines

`econ bench engine` has two new scenarios, `engine:decimal-math-double` and `engine:decimal-math-float`, that
call every function of the library 10,000 times a tick: eleven `double` functions (110,000 calls a tick) and
seven `float` ones (70,000). Both hold their budget on the owner's PC at exactly zero bytes a tick, report each
function's own median, 99th percentile and maximum beside the scenario's total, and now have their first
baseline for this machine in `benchmarks/baselines.jsonl`.

**What was built**

- `src/Economicon.Cli/FMathDoubleLoad.cs` and `FMathFloatLoad.cs`: the per-tick loads. Each holds a row of
  tick times per function and a `FunctionTimes()` that hands the bench host one `ScenarioSystemTimes` per
  function, with the function's id (`engine:exp`, `engine:pow`, ...) as the system and the width (`double` or
  `float`) as the phase. `RunTick` chains one `Time<TFunction>()` call per function; `TFunction` is a
  `readonly struct` implementing a private `static abstract` interface, so the JIT specializes each call loop
  and nothing is a delegate per element. Twelve clock reads a tick (about 0.44 us) against a 6.9 ms budget.
- `src/Economicon.Cli/FMathDoubleArguments.cs` and `FMathFloatArguments.cs`: the arguments, drawn once in the
  constructor before any timing, from seed 1, over the ranges T1 read from the planet simulation, and held in
  arrays. They are drawn through `FMath.Log`/`FMath.Exp` rather than `Math`, so the arrays - and therefore the
  `produced` fold - are bit-identical on CI's linux and macOS ARM64 runners.
- `src/Economicon.Cli/EngineSuite.cs`: the two scenarios, their start delegates, their `Produced` folds and
  their `Systems`, added to `ScenariosOnTheTickThread()` right after `engine:dmath`.
- `tests/Economicon.Cli.Tests/FMathAgainstTheSystemTests.cs`: the context-only comparison with the system's own
  functions (acceptance 4).

**The numbers (owner's PC, Release, `econ bench engine --json`)**

Six runs; the four where the rest of the suite also held its budgets are the quiet ones. Scenario totals, ms:

| scenario | median | 99th percentile | maximum | bytes a tick | produced |
|---|---|---|---|---|---|
| `engine:decimal-math-double` | 4.780 - 4.816 | 4.814 - 4.883 | 4.829 - 5.023 | 0 | `0x579ECB904CF6515C` |
| `engine:decimal-math-float` | 2.910 - 2.939 | 2.932 - 2.979 | 2.946 - 2.991 | 0 | `0x0013776F01F7D30E` |

The two busy runs reached 6.665 ms and 6.442 ms (double) and 3.874 ms and 3.765 ms (float) with the rest of
the suite missing its budgets too; they were re-measured on a quiet PC, as goal.md *Performance* says, and do
not count. `allocatedBytes` is exactly 0 against `bytesAllowed` 0 in every run, busy or quiet, and `produced`
is the same fold in all of them - the same number the fast tests pin.

Per-function medians of the final quiet run, microseconds a tick (10,000 calls each):

| function | `double` | `float` |
|---|---|---|
| `exp` | 91.2 | 101.3 |
| `log` | 123.0 | 132.6 |
| `log10` | 158.0 | 168.9 |
| `pow` | 853.0 | 865.1 |
| `sin` | 351.1 | 402.9 |
| `cos` | 346.8 | 383.5 |
| `tan` | 419.6 | - |
| `sincos` | 437.5 | - |
| `asin` | 688.6 | - |
| `acos` | 732.3 | 853.0 |
| `atan2` | 575.4 | - |
| total | 4776.5 | 2907.3 |

`pow` is the most expensive of both widths, as T4's record expects (it carries its own wider logarithm), and
`acos` is the most expensive `float` function because the `float` path runs the `double` inverse and narrows.
The `float` functions are slower a call than their `double` twins throughout: T7's record chose the shared
`double` core over separate `float` series, so each `float` call is a `double` call plus two conversions.

`FMathAgainstTheSystemTests` (slow tier) times both sides over byte-identical inputs, fastest of five rounds of
10,000 calls, nanoseconds a call, ours then the host runtime's: `double` exp 16.8/6.0, log 20.8/6.7, log10
25.8/6.7, pow 99.7/13.6, sin 46.2/10.7, cos 46.2/10.7, tan 56.6/12.9, sincos 59.9/17.2, asin 88.1/12.0, acos
89.1/11.5, atan2 73.0/18.5; `float` exp 23.6/4.9, log 24.8/4.9, log10 22.6/6.0, pow 100.6/12.6, sin 52.7/9.8,
cos 47.8/10.3, acos 101.5/8.1. So ours cost roughly three to eight times the system's, which is the price of
the same answer on every machine. The test asserts only on our side; the system's numbers are the host
runtime's and carry no budget and no assertion, as acceptance 4 asks.

### Decision: how each function's own time is reported (T9, 2026-12-16)

**Options:** (a) `BenchmarkScenario.Systems`, the existing per-system timing channel: it already carries a
median, 99th percentile and maximum per entry and the JSON already prints them, but its field is named for
systems and its `Phase` for a tick phase, neither of which a function has. (b) `BenchmarkScenario.Counts`:
names fit anything, but it carries one number per entry, not three, so no per-function 99th percentile or
maximum - acceptance 1 asks for the time, and the performance rule asks to watch the maximum. (c) Rename
`Systems` to `Parts` across the bench host so the name fits both: touches every scenario, every test over the
JSON and the nightly job's reader, for a word.

**Sources:** the bench host itself - `ScenarioSystemTimes` and the JSON writer in `src/Economicon.Cli`, and
how the world scenarios already use both channels; the performance rule (`.claude/rules/performance.md`) on
reporting median, 99th percentile and maximum.

**Chosen:** (a). The three numbers a function needs are exactly what `Systems` carries, the nightly job reads
them with no change, and the scenario stays one scenario rather than eleven. The width goes in `Phase`, where
a world's scenario puts the tick phase; a comment in the tests says so. (c) is a rename with no behavior
behind it and is cheap to do later if the owner ever wants it.

### Decision: the two budgets (T9, 2026-12-16)

**Options:** (a) keep the goal's provisional budgets - median 6.9 ms (the whole frame at 144 fps) for the
double scenario and 4.4 ms for the float one - and hold the 99th percentile to the same frame and the maximum
to two frames, the most any frame may cost during play (docs/design, section 9). (b) Tighten as `rng-draws`
and `entity-ids` were, to 1.9x the slowest median measured and 2.5x the worst 99th percentile: that gives 9.1
and 12.2 ms (double) and 5.6 and 7.4 ms (float) - looser than the provisional, which a budget may never
become.

**Sources:** the measurements above (six Release runs); the budget records of `engine:rng-draws` and
`engine:entity-ids` in `src/Economicon.Cli/EngineSuite.Budgets.cs` for the 1.9x/2.5x convention, and
`engine:dmath`'s, which keeps its provisional median at the frame for the same reason; goal.md *Performance*
("a budget that is met is tightened from the measurements, never loosened").

**Chosen:** (a). The convention's multipliers are for microsecond scenarios where the operating system moves
the slowest tick around; at milliseconds they land above the owner's provisional, so nothing can be tightened
and the provisional stands. The measured medians are 1.44x (double) and 1.51x (float) under the frame, which
is the headroom the goal wanted. The measurement history is written beside each budget in
`EngineSuite.Budgets.cs`, so the next person sees what the numbers were.

**The first baselines** (acceptance 3). `econ bench engine --record` was run until each scenario had its five
runs, each a separate process, and the fifth wrote the median of the five into `benchmarks/baselines.jsonl`:

```
engine:decimal-math-double  median 4,827,200 ns  99th 4,972,600 ns  maximum 5,070,500 ns
engine:decimal-math-float   median 2,951,200 ns  99th 3,026,700 ns  maximum 3,026,800 ns
```

Both for `AMD Ryzen 9 9950X3D 16-Core Processor`, x64, windows, 16 logical processors. Only these two lines
were added; `git diff benchmarks/baselines.jsonl` is exactly two insertions and no existing baseline was
touched or re-recorded (the owner's A1). The double scenario needed a sixth recording run: in one run its 99th
percentile came in 4 us over the 6.9 ms budget on a busy PC, and the host does not store a run that failed its
budget - which is the behavior we want. `benchmarks/baselines.recording.jsonl` is transient and is gone once
the last baseline is written; it is not committed. The verifying run after recording has
`"passes": true` and `"failures": []` for both scenarios, with the median 1.0 % under its baseline (double)
and 1.4 % under (float).

**The nightly job** needs no change: `.github/workflows/nightly.yml:60` runs `econ bench engine --against ...
--json`, so the two scenarios join it by being in the engine suite. No `.verified.*` golden lists bench
scenarios, so acceptance 5's golden clause has nothing to update.

**What was looked at, not only tested** (visibility rule): `econ bench engine --json` end to end, six times
plus the recording runs. Its report for each scenario carries `medianNanoseconds`, `percentile99Nanoseconds`,
`maximumNanoseconds`, `hitches`, `allocatedBytes` against `bytesAllowed`, the `produced` fold, the baseline it
was compared against and `againstTheBaseline` in words, and a `systems` array with one entry per function
carrying the function's id, its width and its three times - the per-function table above was read straight out
of that JSON, not out of a test.

### Notes for review this change added, and other reasons

- `benchmarks/baselines.jsonl`: the two new lines are acceptance 3 itself, written by `--record`, and goal.md
  lists the file under the files this task may change. No existing line changed.
- `tests/Economicon.Cli.Tests/EngineSuiteTests.cs`, the invariant
  `Scenarios_OfTheEnginesSuiteThatTickAWorld_AllReportTheirSystemsAndTheirStateHashes`: the two new scenarios
  report `Systems` without ticking a world, so the test's one list became two - `Systems` is now expected of
  the world scenarios plus `engine:diag-load` and these two, while `StateHashes` is still expected of exactly
  the world scenarios. The behavior the test guards (a scenario that ticks a world reports both) is
  unchanged; the task adds a scenario that reports one of them.

The two scenarios took `src/Economicon.Cli/EngineSuite.cs` to 430 lines, past the 400 the guard scan allows,
so everything the two loads need - their fields, their `Accumulated` properties, their scenario definitions,
their per-function times and their starts - moved to a new partial, `EngineSuite.FMathLoads.cs`, as every
other load family of the suite already has one. Pure movement, no behavior: the fast check and the four slow
tests over the two scenarios pass unchanged.

**Follow-ups noticed (not tasks):**
- `engine:core-load-invariants` intermittently misses its added-cost allowance against
  `engine:core-load-debug-run` ("its median adds 252300 ns over ... more than the 10 % of it that it may
  add"), on runs where the PC is busy and on quiet ones. It predates this goal and has nothing to do with the
  math library, but it makes `econ bench engine` exit 1 on most runs, which hides whatever else fails.
- `econ bench` has no per-scenario filter: the suite is the unit, so measuring one scenario means running all
  of them (about 70 s). A `--only <scenario>` would have saved most of this task's wall time, and would let
  the nightly job re-measure a single regression.
- `tmp/t9` (the bench JSON reports this session read) is throwaway; it is deleted at the end of this session.

## 2026-12-16 - T10 cannot start: `m2-tier-a-stores` is not on `main`

No task was worked this session. T1 to T9 pass; T10 is the only one left, and it is the task goal.md marks
`[waits: m2-tier-a-stores]`.

**What was checked before stopping**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 35.2s` (build 8.6s, fast tests 23.2s, guard scan 3.3s),
  with the four standing notes for review (the macOS solution filter, `quality/BannedSymbols.Sim.txt` and the
  two `src/Economicon.FloatMath/PublicAPI.*.txt` files), each already given its reason in an earlier entry.
  Working tree clean.
- CI on this branch: run 49761646472 (`perf: measure the two function scenarios and record their baselines`)
  was still `in_progress`; the two older runs are `cancelled` by the hosted queue, not failed. Nothing to act
  on (work-task step 1: a cancelled run does not count).
- `origin/main` holds only `work/m2-tier-a-stores/goal.md` for that goal (`git ls-tree -r --name-only
  origin/main work/m2-tier-a-stores/`): no plan, no code. A local `goal/m2-tier-a-stores` branch exists and is
  checked out in another worktree, but it is not on `origin` and not merged.
- The dependency is real, not bookkeeping. T10's acceptance 1 and 2 need the tier A test mod and test module
  to write a `double` grid and a `float` grid that the world hash covers. Today a column cannot hold one:
  `src/Economicon.Sim/TableStore.cs:126` rejects any other type with "a column holds `System.Int64`,
  `Economicon.Core.Fixed64` or `Economicon.Core.ContentRef`", and the tier A test mod on `main`
  (`testmods/TestMod.Authority/ClimateModule.cs:36`) registers its store as `typeof(long)`. Without
  floating-point columns at tier A there is no `double` grid to write and no hash over one to compare twice,
  recorded and replayed. Acceptance 3 (`EngineSourcesNameNoModTests`, the `git grep` in the summary) only has
  content once the mod and module exist.

**Why this is not an owner question.** goal.md *Approach* step 0 (Blocking rule) and *Dependencies and blocked
work* approved this order: the proofs wait for `m2-tier-a-stores`, and "a blocked task is not an owner
question"; this goal merges after it. So the answer the owner would give is already in goal.md. `blocked_by`
stays `null`: it is not blocked by a question, it is blocked by another goal reaching `main`.

**What the next session does.** When `m2-tier-a-stores` is on `main`, merge `origin/main` into this branch
first (T10's acceptance 1 says so), then build the two proofs. Nothing else in this goal is outstanding.

**Follow-ups still open** (unchanged, listed for the summary): `engine:core-load-invariants` intermittently
misses its added-cost allowance against `engine:core-load-debug-run`, which makes `econ bench engine` exit 1
on most runs and hides anything else that fails; `econ bench` has no per-scenario filter. `tmp/t9` from the
T9 session is already gone.

## 2026-12-16 - T10 still cannot start: re-checked, `m2-tier-a-stores` has not reached `main`

No task was worked. T1 to T9 pass; T10 is the only one left and it is still waiting on the goal that gives it
the tier A test module and test mod.

**What was re-checked this session**

- `git fetch origin`, then `git ls-tree -r --name-only origin/main work/m2-tier-a-stores/`: still only that
  goal's `goal.md`, no plan and no code. Nothing to merge, so T10's acceptance 1 ("with `origin/main` merged
  in first") has nothing to stand on.
- The blocker itself is unchanged: `src/Economicon.Sim/TableStore.cs:126` still rejects any column that is
  not `System.Int64`, `Economicon.Core.Fixed64` or `Economicon.Core.ContentRef`, so there is no `double` or
  `float` grid for a tier A mod or module to write and no world hash over one to compare.
- Movement on the chain goal.md records (*Dependencies and blocked work*): `m2-saves` has landed on
  `origin/main` (`cef2a311 docs: finish m2-saves`, `5e3982d7 fix: refuse other simulation versions and stale
  restore checks`). That was one of the three goals `m2-tier-a-stores` waits on, so the wait is shortening,
  but `m2-tier-a-stores` itself has not been planned or built.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 32.6s` (build 7.7s, fast tests 22.2s, guard scan 2.7s),
  with the same four standing notes for review (the macOS solution filter, `quality/BannedSymbols.Sim.txt`
  and the two `src/Economicon.FloatMath/PublicAPI.*.txt` files), each given its reason in an earlier entry.
  Working tree clean at `86772bd6`.
- CI on this branch: run 49762466606, the newest push, is `in_progress`; the three older runs are `cancelled`
  by the hosted queue, not failed. Nothing to act on (work-task step 1).

**Still not an owner question.** goal.md *Approach* step 0 (Blocking rule) and *Dependencies and blocked work*
approved this order, and say in as many words that a blocked task is not an owner question. `blocked_by` stays
`null`: no question blocks T10, another goal reaching `main` does.

**What the next session does.** Check `origin/main` for `m2-tier-a-stores` first. If it is there, merge
`origin/main` into this branch and build the two proofs; if it is not, there is nothing to do here and the
session should stop again rather than open new work in this goal.

**Follow-ups still open** (unchanged, for the summary): `engine:core-load-invariants` intermittently misses
its added-cost allowance against `engine:core-load-debug-run`, which makes `econ bench engine` exit 1 on most
runs and hides anything else that fails; `econ bench` has no per-scenario filter.

## 2026-12-16 - CI was red: the suite's whole-pass test had no baseline for T9's two scenarios

The session began as another attempt at T10 and became a fix: the branch's CI went red while this session
watched it, and work-task step 1 makes that the task. T10 is still blocked (see the entry above; `origin/main`
re-checked again, still only `work/m2-tier-a-stores/goal.md`).

**The failure.** Run 49763129380, step "Check (full), with main's gate", failed on both `check (ubuntu-latest)`
and `check (windows-latest)`, on one test:
`Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated`. `compare-trails` failed only
because those two jobs never reached their hash-trail steps, so the artifacts it compares were never uploaded.
The macOS jobs were cancelled by the hosted queue, as they are on every run.

**The cause.** That test seeds a zero baseline for every scenario of the engine suite by hand
(`tests/Economicon.Cli.Tests/EngineSuiteTests.cs:590`), runs the whole suite under a standing clock, and
asserts the report ends `"{n} scenarios: {n} passed"` where `n` is counted from `engine.Scenarios()`. T9 added
`engine:decimal-math-double` and `engine:decimal-math-float` to the suite, so the counted `n` became 42, but
the hand-written seeding list stayed at the 40 older scenarios. With no baseline for the two new ones, `econ
bench` does what it is meant to do - "the baseline for this machine is missing, so nothing says whether it got
slower" - and marks them FAILED, so the pass read `42 scenarios: 40 passed, 2 failed` and the exit code was 1.
The scenarios themselves are fine: both reported `median 0 ns ... bytes 0` and their folded results
(`0x579ECB904CF6515C` and `0x0013776F01F7D30E`).

Nothing hid this at the time: the test is `[Category("Slow")]`, so the fast check never ran it, and T9's
session ran only the four slow tests that measure the two scenarios one at a time (each seeds its own single
baseline), not the whole-suite pass.

**The fix.** Two lines, the two new scenarios recorded at `ScenarioBaseline(0, 0, 0)` beside the others, in the
order their name constants are declared. This is a test change the task's own work required (tests rule, "a
legitimate test change is yours to make: the task changes that behavior"): nothing was loosened, no
expectation rewritten, no budget touched - the assertion, the standing clock and the zero baselines are
exactly as they were, and the two new scenarios are simply held to the same nothing as the other 40.

**Evidence**

- Red reproduced locally before the fix, with main's gate: `pwsh -NoProfile -File scripts/check.ps1 -Full`
  gave `RED in 797.9s`, failing that one test alone with `42 scenarios: 40 passed, 2 failed`. Nothing else in
  the slow tier failed, which also says the two scenarios' own four slow tests still pass and
  `engine:core-load-invariants` kept inside its added-cost allowance on this run.
- Green after the fix: `dotnet test tests/Economicon.Cli.Tests --filter
  "FullyQualifiedName~Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated"` -
  `Passed! - Failed: 0, Passed: 1` in 8 m 38 s.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 31.4s` (build 8.1s, fast tests 20.5s, guard scan 2.8s),
  with the same four standing notes for review, each reasoned in an earlier entry. This change adds no note.
- The test is its own proof that the fix is needed: revert either line and the pass reports one scenario
  failed and the assertion breaks again.

**Follow-up noticed (not a task).** That seeding list is hand-written and only the slow tier reads it, so the
next goal that adds a scenario breaks CI the same way, about twenty-five minutes into a run. Seeding it from
`engine.Scenarios()` - the same source the assertion already counts - would end that, at the cost of no longer
noticing a scenario added without a recorded baseline (which `econ bench` itself reports anyway). Left alone
here to keep this fix to two lines; worth doing in whichever goal next touches the suite.

**Follow-ups still open** (unchanged): `engine:core-load-invariants` intermittently misses its added-cost
allowance against `engine:core-load-debug-run`, which makes `econ bench engine` exit 1 on most runs; `econ
bench` has no per-scenario filter, which is why reproducing this cost a 13-minute full tier and an 8-minute
single test.

## 2026-12-16 - The suite fix is confirmed on CI; the only red left is a macOS runner that never started

The push of `5a5d86da` (run 49773354083) proves the baseline fix: `Check (full), with main's gate` is
**success** on both `check (ubuntu-latest)` and `check (windows-latest)`, where the run before it
(49763129380) was red on both at exactly that step. `native-aot` and every `multi-peer` job that ran are
green too. The test that was failing, `Bench_TheEnginesSuite_RunsEveryTickOfDiagLoad_AndReportsItWithNoByteAllocated`,
now passes in the hosted full tier as it does locally.

**What is still red, and why it is not this branch.** The `compare-trails` job fails with `Expected 4 trail
files, 3 arrived`. The three that arrived agree byte for byte:

| Trail | Bytes | sha256 |
|-------|-------|--------|
| `trail-linux-x64.txt` | 645874 | `DE615D14F1FB521AD91D0D45FCA78BE97AEA238B6C6DDCCE685460E6D16D50C0` |
| `trail-linux-x64-aot.txt` | 645874 | same |
| `trail-windows-x64.txt` | 645874 | same |

That is Windows x64, Linux x64 and Linux x64 NativeAOT agreeing on every section of `EngineTrail`, including
`float-math` (T3) and `kept-math` (T8) - the two this goal added - and the whole core-load world hashed at
the end of every tick. The missing fourth is macOS ARM64: both `check (macos-latest)` and
`multi-peer (macos-latest)` were **cancelled by the hosted queue** at 10:33:18Z, fifteen minutes after the
run was created at 10:18:16Z, with zero steps ever executed. No macOS job started, so no macOS trail could be
uploaded, so the comparison had nothing to compare. `main`'s own latest run (49743376138, 07:24Z) had both
macOS jobs succeed, so the runners are generally available; this is queue contention on a busy morning, not
the branch.

**What was deliberately not done.** `-Expected 4` in `.github/compare-trails.ps1` was left alone. Lowering it
so the comparison passes with three platforms is weakening a check to get green, and a check that stops
demanding the fourth platform would stop proving the thing the goal's *Done when* "Machines" item exists to
prove. That is the owner's decision, not a task's (workflow doc, *Stop for the owner*). `gh run rerun` is
outside the allowed command set, so re-running is his too.

Per the `work-task` rule, a job cancelled by the hosted queue does not count as a failed job, so this does not
make the branch red for the next session. The next push re-runs the workflow and gives macOS another chance at
a runner; `finish-goal` runs the full check locally and will see the trail comparison again before the pull
request. If macOS keeps missing out, that becomes a finding at finish, with this entry as its history.

**For the summary:** the owner should know that the last run's red mark is a cloud machine that never got a
turn, not a failure of the work, and that three of the four machine kinds agreed exactly.

## Accuracy reference fixes (orchestrator + Codex run 20261216-045735-dmath-testfix3, 2026-12-16)
- Real division and square root mark inexactness by OR-ing a sticky bit below the guard and round bits instead of
  adding one (adding could carry into the rounding bits). Regression tests in RealTests.
- The Pow extreme-base reference checks now use square roots, not the same exp/log the reference Pow uses.
- An infinite result counts as correct only at or past the overflow midpoint (2^1024 - 2^970 for double,
  2^128 - 2^103 for float); FMath.Pow(0x4CBBDB8CDADBE120, 5) correctly returns MaxValue.
- FloatMath tests 458/458, quick check green.

## 2026-12-16 - T10: the mod and the engine's own tier A load both run the decimal functions

The last task. `origin/main` was already fully merged into this branch (`git rev-list --left-right --count
origin/main...HEAD` -> `0 60`), so `m2-tier-a-stores` had landed and the task's wait was over.

**Which vehicle carries which half.** T10's two acceptance lines name a "test mod" and a "test module"; those
are two different things in the repo. `testmods/TestMod.Authority` (`ThawModule` + `MeltingSystem`, a 4x4
`double` ice grid) is the mod, loaded from outside the engine - it carries the **11 `double`** functions. The
engine's own tier A module (`DecimalLoadModule` + `ErosionSystem` in `src/Economicon.Authority`, a 32x32
`double` height grid and a `float` wear rate per site) is the module - it carries the **7 `float`** functions.
No test project is tier A (`grep -rn "EconomiconSimTier" tests/*/*.csproj` finds nothing), so there was no
third candidate.

**What changed.**
- `testmods/TestMod.Authority/TestMod.Authority.csproj` and `src/Economicon.Authority/Economicon.Authority.csproj`
  each gained one `ProjectReference` to `Economicon.FloatMath`. That line is the whole of what a mod has to do
  to reach the functions: no registration, no engine change, the same reference a game writes (goal.md,
  *Moddability*). Nothing in `tests/Economicon.Quality.Tests/SimTierReferenceTests.cs` restricts which tier A
  project may reference the library, so both references pass the tier rules unchanged.
- `MeltingSystem.MeltShareOf` turns the tick's season into the share of a cell's ice that melts, through every
  `double` function the library declares: `SinCos`, `Atan2`, `Asin`, `Acos`, `Tan`, `Exp`, `Log`, `Log10`,
  `Sin`, `Cos`, `Pow` - 11 of 11 in `src/Economicon.FloatMath/PublicAPI.Unshipped.txt`.
- `ErosionSystem.WeatheredShareOf` does the same for a site's wear rate through every `float` function:
  `Sin`, `Cos`, `Acos`, `Exp`, `Log`, `Log10`, `Pow` - 7 of 7.
- Each share is computed **once a tick, not once a cell or site**: the weather is the same over grids this
  size, and 11 transcendental calls per cell would be a cost neither the mod nor the load has a reason to pay.
  `SinCos` returns a value tuple, so nothing allocates; the existing allocation tests over both worlds stay
  green.
- Every argument was hand-checked to stay inside its domain for every tick, so no NaN or infinity can arise:
  `Asin` and `Acos` see at most +/-0.5 (`Tilt`), `Tan` sees at most a quarter turn (`OfABearing`), `Log10`
  sees a sum of inverse trigonometry that cannot fall to zero (at least 0.52 for the mod, at least 1.04 for
  the load), and `Pow` sees `Exp` of a bounded number, always positive. `ThawEverySeason` and
  `WeathersEverySeason` keep the summed share strictly inside (0, 0.5), so the clamp is a guard and never the
  answer - which is what makes every one of the 18 calls actually move the result.

**The tests, and the hole they closed.** Acceptance asks only for "equal hashes three ways", and both worlds
already had those three proofs. Equal hashes would still be equal if the systems stopped calling the functions
altogether, so on their own they prove nothing about this task. Two recorded fingerprints were added, one per
vehicle, following the repo's existing idiom (`tests/Economicon.FloatMath.Tests/FingerprintTests.cs`,
`Fixed64FingerprintTests`, `TrailFingerprint`):
- `Advance_TheModsWorld_ReachesTheRecordedHashOfItsMelt` pins the mod world's state hash at `0xB6F065DB243AADDA`.
- `Run_OfTheShippedDecimalScenario_EndsOnTheRecordedHashOfItsErosion` pins the shipped scenario's last trail
  entry at `861d5b9218b95a93`.

Both were proved to bite: dropping `FMath.Tan` from `MeltShareOf` and `FMath.Log10` from `WeatheredShareOf`
turned each pin red, and the two lines were then restored and re-verified (`MeltingSystem.cs:96`,
`ErosionSystem.cs:97`). A call dropped from either chain, or one that answers differently on another machine
or build, now turns a test red where before nothing would have noticed.

The engine module's determinism proofs were missing the plainest way - the same seed run twice at one thread
count - so `Run_OfTheShippedDecimalScenario_OnOneThreadAndOnEight_ReachesTheSameHashes` was renamed to
`Run_OfTheShippedDecimalScenarioTwice_ReachesTheSameHashes` and given two cases, one thread against one
thread and one thread against eight. With the record-then-replay test beside it, both vehicles now have all
three ways acceptance asks for.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: **green in 31.9s** (build 8.7s, fast tests 19.9s, guard scan 3.3s).
- `dotnet test tests/Economicon.Persistence.Tests --filter ~AuthorityModDecimalTests`: 8/8 (red step first: 1
  failed, 7 passed - only the new pin).
- `dotnet test tests/Economicon.Cli.Tests --filter ~DecimalLoadTests`: 6/6 (red step first: 1 failed of 6).
- `dotnet test tests/Economicon.Quality.Tests --filter ~EngineSourcesNameNoModTests`: 2/2.
- Acceptance 3, the line for the summary: `git grep -i testmod -- src/` -> **no match**. No engine file names
  the test mod.
- Looked at, not only tested (visibility rule): `econ run scenarios/single-machine/decimal-load.json --threads 1
  --json` gave `"pass":true`, 8 ticks, 2 systems, 0 errors, 0 broken rules, 0 invariant failures. `econ
  inspect` of that run's world snapshot showed `engine:decimal-field` with 1024 rows, the first six
  `4.0274396375, 7.6146663875, 10.9627446875, 14.0716745375, 16.9414559375, 19.5720888875`, and the four
  `engine:decimal-rate` sites at `0.23128965`, `0.23513079`, `0.23897192`, `0.24281305`. Without the float
  functions those rates converge on `0.1 / (1 - 0.7) = 0.333`, so the seasonal share is plainly visible in
  the state the CLI prints. The same inspect with `--image` wrote a nine-stop viridis picture of the dome,
  `notANumberCells 0`, `infiniteCells 0`.

**Notes for review added by this change (one line each).**
- `tests : test removed or renamed: Run_OfTheShippedDecimalScenario_OnOneThreadAndOnEight_ReachesTheSameHashes`
  - renamed to `Run_OfTheShippedDecimalScenarioTwice_ReachesTheSameHashes` and widened with a second
  `[TestCase]`, so its cases now also cover the same seed run twice at one thread count, the determinism way
  the engine module was missing. No expectation was loosened: the old one-against-eight case is still there,
  unchanged.

The other four notes (`.github/macos-gate.slnf`, `quality/BannedSymbols.Sim.txt`,
`src/Economicon.FloatMath/PublicAPI.Shipped.txt`, `PublicAPI.Unshipped.txt`) are from earlier tasks and have
their reasons in earlier entries.

**Follow-ups (not this goal).** The mod world has no field picture of its ice because no CLI scenario loads
`TestMod.Authority` - by design, since no engine file may name it; its state is visible through the test's
`WorldLook` instead. If a mod-loading scenario ever ships, the ice grid would be worth a picture too.

Every task in plan.json now passes. `finish-goal` is next.

## Adversary round 1 (2026-12-17)

**Verdict: FIX FIRST.** One blocking finding, several notes. Reviewed commit `f9d66d04`. The adversary ran
`check.ps1 -Full` itself in a detached worktree at that commit: **GREEN in 1,107.6s** (build 66.6s, tests
1,037.7s, guard scan 3.3s, 5 notes for review).

**This session's own `check.ps1 -Full` run: RED in 1,132.8s**, on one pre-existing test unrelated to this goal
(`EconProcessTests.Stop_WhileAClientHoldsTheConnectionFileOpen_FinishesTheRun_AndTakesTheFileWithIt`,
"Unable to read beyond the end of the stream" reading the connection file). It ran while the adversary's own
full gate was running in another worktree on the same PC, so two served worlds were competing; the test passes
on its own (`dotnet test tests/Economicon.Quality.Tests --filter ~Stop_WhileAClientHoldsTheConnectionFileOpen`
-> 1/1) and the adversary's uncontended run of the whole gate at the same commit was green. Recorded as a flake
under a loaded machine, not a finding of this goal; the final gate run for the summary will be uncontended.

**Finding 1 (blocking, becomes T11): the "basic operations only" source guard stops at the top folder.**
`tests/Economicon.FloatMath.Tests/LibrarySourceTests.cs:103` enumerates the library's sources with
`Directory.EnumerateFiles(..., "*.cs")` and no `SearchOption.AllDirectories`, so any file in a subfolder of
`src/Economicon.FloatMath` is never scanned - and `LibrarySources_AreEveryFileTheLibraryIsBuiltFrom`, whose
comment claims "a file added later is scanned without anyone remembering to list it", passes anyway. The
repo's own precedent that goal.md names does it right (`tests/Economicon.Quality.Tests/EngineSources.cs:15`
passes `SearchOption.AllDirectories`). The adversary's probe added a library file in a subfolder calling
`System.Runtime.Intrinsics.X86.Fma.MultiplyAdd(...)` - a hardware fused multiply-add, exactly the
platform-variable operation the guard exists to forbid - and the project built and all four
`LibrarySourceTests` passed. `quality/BannedSymbols.Sim.txt` does not cover the
`System.Runtime.Intrinsics.X86` or `System.Runtime.Intrinsics.Arm` namespaces either, so the analyzer is not a
second line of defence here. Agreed and accepted: *Done when* "Built from basic operations only" rests
entirely on this test, so a guard a subfolder switches off is the item not met. Confirmed in this session by
reading both files.

**Findings recorded as follow-ups, not tasks** (true, but the goal's own use does not reach them; workflow
doc, *Keep the goal the size it was approved at*):
- `econ bench engine --json` exits 1 on this PC with `passed 43 failed 2`, from two pre-existing relative-cost
  allowances unrelated to this goal (`engine:core-load-invariants`, `engine:core-load-invariants-off`, both
  15-20% *faster* than their own baselines). Already logged under T9; it goes to the owner in the summary so
  he knows the exit code he will see.
- `econ bench` takes whole suites only, so the owner cannot run just the two new scenarios
  (`bench engine:decimal-math-double` -> `Unknown suite`). The `--only` filter follow-up is already logged
  under T9; the adversary rates it higher than its one line suggests, because a real regression in the two new
  scenarios could be mistaken for "the usual two failures". Noted for the owner in the summary.
- `Vector2`, `Vector3` and `Vector4` members, and the hardware-intrinsics namespaces, sit outside the ban list
  goal.md enumerated. T11's second half (adding the two intrinsics namespaces to
  `quality/BannedSymbols.Sim.txt`) closes the part that matters; the small-vector members are a follow-up.

**Note not accepted:** the adversary read status.md's `**Updated:** 2026-12-17T00:02:00Z` as ahead of the
date. It was not: the field is ISO 8601 UTC (workflow doc, *Write for the owner*) and UTC had already passed
midnight while the local date here was still 2026-12-16. No change.

**Notes the adversary raised and this session accepts as already decided:** the kept `System.Math` members are
proved by trail rows in `src/Economicon.Cli/KeptMathRows.cs` rather than inside `FingerprintTests.cs` as
goal.md's letter asks ("one trail row a width, not one a member", decision record under T8). The trail is the
stronger proof because it is the thing CI compares across the four machines; no change.

**Risks the adversary logged** (no action, for the owner's eyes): the seven `float` functions were checked
against the repo's oracle and by construction from the proven `double` layer, not re-derived against the
adversary's independent oracle; tier A determinism is promised within a CPU family and proved on four CI
runners, so a different x64 microarchitecture would surface only as a trail mismatch.

**Probes that held** (the adversary's evidence that the rest works): an independent oracle it wrote itself
(pure-integer Payne-Hanek, 2400 fraction bits, no `System.Math`, no outside library) over 7,978 hard cases
found every `double` function within 1 ULP (worst: exp 0.690, sin 0.578, tan 0.582, cos 0.509, pow 0.500,
acos 0.500, log 0.499), including `double.MaxValue`, 1e308, 1e22, k*pi/2 +/- 1 ULP for k=1..60, subnormals,
the overflow and underflow edges and negative bases with whole exponents; that oracle also re-derived five of
`KnownValues.cs`'s constants to 40 digits, so the repo's only oracle is itself correct. Six behaviour-changing
mutations were all caught by the fast tier, two more were refused by the analyzers. A Release scaling probe at
1x, 5x and 10x gave exactly linear time (double 4.599/23.052/46.236 ms, float 2.869/14.410/28.772 ms), max
within 1.03x of median, **0 bytes at every size**. Both new bench scenarios met their baselines on this PC
(decimal-math-double 4,893,600 ns vs 4,827,200, +1.4%; decimal-math-float 2,957,000 vs 2,951,200, +0.2%;
0 bytes, 0 hitches). `econ hash-trail engine --json` exits 0 reporting `engine:float-math` and
`engine:kept-math`; `git grep -i testmod -- src/` is still empty and the mod reaches the functions through the
public API alone; no process file is in the diff and all five notes for review have a reason.

## 2026-12-17 - T11: the source guard reaches every folder, and the hardware intrinsics are banned

**The guard now scans every folder.** `LibrarySources()` in
`tests/Economicon.FloatMath.Tests/LibrarySourceTests.cs` enumerated the library's top folder alone, so a file
one folder down was never read and `LibrarySources_AreEveryFileTheLibraryIsBuiltFrom` passed anyway. The scan
moved into `SourcesUnder(folder)`, which passes `SearchOption.AllDirectories` as
`tests/Economicon.Quality.Tests/EngineSources.cs:15` does, and leaves out `bin` and `obj`, the folders the
build writes generated code into (the SDK's own source glob leaves them out too; without that filter the real
library's `obj/.../AssemblyInfo.cs` and `GlobalUsings.g.cs` enter the scan and the file list).

**The probe that proves it.** `TheScanAndTheFileList_ReachAFileInASubfolder` builds a fixture library under
the git-ignored `tmp/` with `FMath.cs` at the top and `Kernels/FMath.Fused.cs` calling
`double.FusedMultiplyAdd`, then runs the same scan and the same file enumeration over it: the operation is
named, the set is not a subset of the allowed operations, and both files are listed. Written against the old
non-recursive scan it failed on all three assertions; `SearchOption.AllDirectories` turned it green, and
putting the non-recursive call back turns it red again.

**The adversary's own probe, end to end.** A real `src/Economicon.FloatMath/Kernels/ProbeOnly.cs` calling
`Fma.MultiplyAdd` over `Vector128` scalars (the adversary's finding 1) was compiled into the library in this
session: `EveryOperationTheLibraryNames_IsOneOfTheAllowedOnes` and `LibrarySources_AreEveryFileTheLibraryIsBuiltFrom`
both failed ("But was: ... ProbeOnly.cs"), where before they were green. The probe file was then deleted. A
plain `double.FusedMultiplyAdd` in the same place never reaches the tests at all: the analyzer already banned
that member, and the build stops first.

**The hardware intrinsics are banned too.** `quality/BannedSymbols.Sim.txt` now bans the whole namespaces
`System.Runtime.Intrinsics.X86` and `System.Runtime.Intrinsics.Arm` in tier L and tier A, with the message the
`System.Math` ban uses plus why ("a hardware instruction answers differently on another CPU"). Whole
namespaces rather than members: every type in them is one CPU's instruction set, so there is nothing in them a
simulation assembly may call. `IsABan` in `tests/Economicon.Analyzers.Tests/SimBannedSymbolsTests.cs` accepts
an `N:` line as well as `M:`, `T:` and `P:`, so the list tests read these two bans like the rest - and
`EveryBannedSymbol_IsOneTheCompilerResolves` passing is the proof the banned-API rule resolves a namespace id
at all, which it would silently ignore if it did not.
`Build_OfATierAProjectFusingAMultiplyAndAddInHardware_FailsNamingTheNamespaceAndFMath` builds a tier A project
calling `Fma.MultiplyAdd` and asserts only RS0030, naming `System.Runtime.Intrinsics.X86` and the message; the
same source is in `TheFamilies`, so `Build_OfAProjectWithNoTierAndTheSameSource_Succeeds` proves the ban is
tier-scoped. Written first, it failed with a clean tier A build; the two `N:` lines turned it green. Rebuilding
the library with the adversary's `ProbeOnly.cs` in place now stops at
`error RS0030: The symbol 'System.Runtime.Intrinsics.X86' is banned in this project`, so the analyzer catches
it before the source guard ever runs.

**Reason for the "Notes for review" entry this task adds:** `quality/BannedSymbols.Sim.txt : changed (quality
settings)` - two namespace bans added so a hardware fused multiply-add cannot be compiled into a simulation
assembly, which is this task's second half. Nothing was removed or loosened.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` -> `GREEN in 49.8s` (build 26.3s, tests (fast) 20.4s,
guard scan 3.0s), with the same five notes for review as before this task.
`dotnet test tests/Economicon.FloatMath.Tests --filter ~LibrarySourceTests` -> 5/5.
`dotnet test tests/Economicon.Analyzers.Tests --filter ~SimBannedSymbolsTests` -> 9/9.
`dotnet test tests/Economicon.Quality.Tests --filter ~SimBannedMathCallTests` -> 15/15 (the slow tier; the two
new cases are build tests, so they were run here rather than left to CI).

Chose a fixture source tree over asserting the enumerated set against the project's compile items: the
acceptance allows either, the fixture needs no MSBuild evaluation in a fast test, and it is the route that
goes red when the recursive enumeration is reverted.

**Follow-up noticed:** `tests/Economicon.Quality.Tests/EngineSources.cs` enumerates every engine project
recursively without leaving `bin` and `obj` out. Its callers filter by a type declaration, so generated code
falls away and nothing is wrong today, but a caller that reads all of `Of(project)` would read the build's own
output. Not reached by this goal.

## Adversary round 2 (2026-12-17)

**Verdict: SHIP. No findings.** A confirmation round only (workflow doc: round 2 confirms round 1's fixes,
each with a test that fails when the fix is reverted, and sweeps nothing new). Reviewed commit `60053ef2`; the
fix under review is `37c8b9e3`, `564a70c3` and `8bdf40f6`. The adversary ran the fast gate in its own detached
worktree at that commit: **GREEN in 40.0s** (build 10.1s, fast tests 25.9s, guard scan 4.0s), the same five
notes for review as round 1. It was told not to run `check.ps1 -Full`, because this session's own full run was
in flight and round 1 recorded that two full gates at once on this PC make a served-world test flake.

**The three things round 2 had to establish, each with a revert probe:**

1. *The scan reaches a subfolder.* Reverting `SearchOption.AllDirectories` to the non-recursive call in the
   adversary's worktree turned `TheScanAndTheFileList_ReachAFileInASubfolder` red on all three of its
   assertions (`Missing (1): < "FMath.Fused.cs" >`); restoring it turned it green (5/5). Round 1's own probe
   was also re-run against the real library: a `src/Economicon.FloatMath/Kernels/ProbeOnly.cs` naming an
   operation the analyzer does *not* ban (`double.Epsilon`, so the build still succeeds and the guard is what
   has to catch it) now fails both `EveryOperationTheLibraryNames_IsOneOfTheAllowedOnes` and
   `LibrarySources_AreEveryFileTheLibraryIsBuiltFrom`, where at `f9d66d04` all four source tests were green
   with an `Fma.MultiplyAdd` file in the same place.
2. *The `bin`/`obj` exclusion opens no new hole.* `FolderHolding` compares only the first path segment under
   the library root, with exact ordinal comparison, so the filter is narrower than the SDK's own compile
   exclusion and never wider. Probed rather than read: a top-level `obj/ObjProbe.cs` and `bin/BinProbe.cs`
   holding `#error` are not compiled by `dotnet build` either, so what the scan skips the compiler skips too;
   a *nested* `Kernels/obj/NestedObjProbe.cs` **is** compiled and the scan does reach it
   (`Extra (1): < "NestedObjProbe.cs" >`), so a deeper folder named `obj` is not a bypass. A folder merely
   containing `bin` or `obj` in its name (`Binary`, `Objects`) is not excluded.
3. *The analyzer is a real second line of defence, in tier L and tier A.* Removing both
   `N:System.Runtime.Intrinsics.*` lines from `quality/BannedSymbols.Sim.txt` turned
   `Build_OfATierAProjectFusingAMultiplyAndAddInHardware` red on four assertions (the tier A fixture built
   clean, `Missing: < "RS0030" >`); restoring them turned it green. A throwaway tier L fixture built with the
   same intrinsic emits `RS0030` with the tier L half of the message, so the ban covers tier L as well
   (mechanically, `quality/Economicon.props:109` adds the list whenever `EconomiconSimTier` is set). Mutating
   a ban line to a namespace that does not exist is caught by `EveryBannedSymbol_IsOneTheCompilerResolves`,
   so the `N:` entries are namespaces the compiler actually resolves.

**Its diff sweep since round 1** (`f9d66d04..HEAD`, 7 files): no test removed, skipped or loosened; the only
test-side change is `IsABan` accepting `'N'`, which makes the list tests cover more lines, not fewer. No budget
raised, no suppression, no baseline re-recorded, no process file touched. The one note this task adds
(`quality/BannedSymbols.Sim.txt : changed (quality settings)`) has its reason in the T11 entry.

**Notes it raised, both non-blocking and both already known:** the fast gate's 3-second-per-test duration
guard is load-sensitive (its first two runs were red on *different* pre-existing CLI and save tests, none of
them FloatMath, with 46 `dotnet`/`testhost` processes alive from this session's concurrent full run; the third
was green) - the same class of contention flake round 1 recorded, and it goes to the owner in the summary; and
`tests/Economicon.Quality.Tests/EngineSources.cs` still enumerates without the `bin`/`obj` filter, which it
agrees is the follow-up already logged under T11, not this goal.

**Risks it logged** (no action): the `bin`/`obj` exclusion is case-sensitive while Windows paths are not, so a
folder literally named `Obj` would be scanned though the SDK would not compile it - a false failure, not a
bypass, and no such folder exists; the source guard is a text scan, so a route hidden behind an alias or a
`using static` would not be seen by `QualifiedMember()`, with the analyzer ban as the backstop for the
intrinsics case and the small-vector members still the follow-up round 1 logged.
