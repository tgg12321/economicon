# Deterministic decimal math: `double` and `float` sine, cosine, tangent, arcsine, arccosine, atan2, exp, log, log10 and pow for tier A code, built from basic IEEE operations so every OS and CPU gives the same bits

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-14, drafted by Claude after the owner's answer that day to `m2-tier-a-stores`' scope question:
  the math functions for decimal numbers are a goal of their own. The function list comes from the TradeGame
  Unity project's planet simulation (`C:\Users\Trenton\TradeGame`, `Assets/Scripts/WorldSim`, branch
  `feature/early-planet`), the reference implementation for the planet port. The method was researched and chosen
  here (see *Approach*); two questions are left for the owner (see *Agents decide / owner decides*)
- **Repo:** economicon

## For the owner
**Name:** Same-result math for decimal numbers
**Summary:** The planet simulation needs sines, powers, logarithms and roots of decimal numbers. This adds the engine's own versions, which give the same answer on every machine and every run, so game and mod code can use them where the system versions are blocked.
**You'll get:**
- Sines, cosines, powers and logarithms that game and mod code can use
- The same answers on Windows, Linux and Mac, checked on every push
- Each function checked for accuracy against exact sums on many inputs
- The system versions blocked in game code, with a pointer to these

## Why
Design §5 lets tier A (float-heavy simulation such as world generation and climate) use `float` and `double` with
"basic operations and DMath transcendentals only". The engine has `DMath` for `long` and `Fixed64` only
(`m1-fixed-math`, which put "DMath for `double`" out of scope), and the banned-symbol list already bans
`System.Math` and `System.MathF` in tier L and tier A code. So tier A code today has no sine, exponential or
power at all. The TradeGame planet port (design §13, tier A) cannot be written without them; `m2-tier-a-stores`
gives it the state to hold its maps and this goal gives it the math to compute them.

The system versions are banned for a reason Microsoft states in the `Math.Sin` documentation (opened
2026-12-14): "This method calls into the underlying C runtime, and the exact result or valid input range may
differ between different operating systems or architectures." A function built only from IEEE 754 basic
operations (+, −, ×, ÷, square root, exact conversions and bit operations), evaluated in a fixed order with no
fused or extended-precision steps, gives the same bits on every conforming platform. That is how this goal makes
the functions identical across Windows x64, Linux x64 and macOS ARM64, in the JIT and in the NativeAOT build,
which is stronger than tier A promises (design §5: identical on the same binary and CPU family) and helps the
§5 cross-platform report come out equal for single-machine games.

## Done when
Everything the functions themselves need is on `main` (all of M1). Items marked [waits: `m2-tier-a-stores`] need
its tier A test module and test mod; the goal merges after that goal.
- [ ] **The functions.** A public static class in the new tier A library (see *Agents decide / owner decides*)
      gives, for `double`: `Sin`, `Cos`, `Tan`, `SinCos` (both of one angle in one call), `Asin`, `Acos`,
      `Atan2`, `Exp`, `Log`, `Log10` and `Pow`; and for `float`: `Sin`, `Cos`, `Acos`, `Exp`, `Log`, `Log10` and
      `Pow`. These are the transcendental functions the planet simulation calls (from its sources: `exp`, `log`,
      `log10`, `pow`, `sin`, `cos`, `tan`, `asin`, `acos`, `atan2`, `sincos` in `double`; `exp`, `log`, `log10`,
      `pow`, `sin`, `cos`, `acos` in `float`). No other function is added.
      - **Built from basic operations only:** IEEE 754 +, −, ×, ÷, square root (`double.Sqrt` / `float.Sqrt`,
        correctly rounded by IEEE 754), comparisons, exact conversions and bit reinterpretation, in source order.
        No fused multiply-add, no `System.Math`, no vector intrinsics, no native call, no table built at run time
        from a system function. A test reads the library's sources and fails on any of them, as
        `NoFloatingPointInFixedMathTests` does for `Fixed64`.
      - **No allocation, no static mutable state:** each call allocates 0 bytes (an allocation test per
        function); constant tables are `static readonly` spans of literals or `ReadOnlySpan<T>` over data.
- [ ] **Same bits everywhere.** A fingerprint test per function folds the result bits of at least 1,000,000
      inputs (spread over the whole input range, the ranges the planet simulation uses, and the hard cases below)
      and compares the fold with a constant committed in the test. It is equal in Debug and Release, and CI runs
      it on Windows x64, Linux x64 and macOS ARM64 and in the NativeAOT job. A changed constant is a changed
      result: it is updated only by the task that intends the change, with the reason in progress.md.
- [ ] **Accurate.** An accuracy test per function compares at least 100,000 inputs (slow tier; a sample in the
      fast tier) with a reference computed in the test project to well past `double` precision (for example
      `BigInteger` fixed point with at least 120 fractional bits), never with `System.Math`:
      - every `double` and `float` function is within 1 ULP of the true value (faithfully rounded); `Sqrt` is the
        hardware's correctly rounded result; agents may make a function correctly rounded where the method
        gives it cheaply, and record which;
      - the largest error found per function is reported in progress.md and the summary;
      - the inputs include the whole range: trigonometry at very large arguments (up to `double.MaxValue`, which
        needs exact argument reduction), arguments near multiples of π/2, `Pow` with negative bases and integer
        exponents, results near overflow and underflow, subnormal inputs and results.
- [ ] **Special values.** Each function follows IEEE 754-2019 §9.2 and C Annex F for NaN, ±0, ±∞, subnormals and
      out-of-domain inputs (`Log` of a negative number, `Asin(2)`, `Pow(-8, 1/3)`), one test each.
      - Every NaN a function returns has one fixed bit pattern, whatever the input NaN and whatever the CPU (x64
        and ARM64 make different default NaNs; the spike records the two patterns it observed).
      - Signs of zero are kept where the standard says (`Sin(-0) = -0`, `Atan2(±0, -0) = ±π`).
- [ ] **No fused or wider arithmetic sneaks in.** A test computes `a * b + c` for inputs where a fused
      multiply-add would round differently and checks the unfused bits, in the JIT and NativeAOT builds on all
      three CI jobs. The spike's decision record shows from the runtime's own source or documentation that the
      JIT does not contract or widen `float` and `double` arithmetic, and the test proves it where we run.
- [ ] **The checks know about it.** The analyzers and banned-symbol list:
      - still ban `System.Math` and `System.MathF` in tier L and tier A, with the message now pointing tier A
        code at the new class;
      - also ban, in tier L and tier A, the routes around that ban that exist today: the transcendental and
        estimate members of `System.Double`, `System.Single` and `System.Half` (`double.Sin`, `float.Exp`,
        `double.FusedMultiplyAdd`, `float.ReciprocalSqrtEstimate` and the like), the transcendental members of
        `Vector64`, `Vector128`, `Vector256`, `Vector512` and `Vector` (`Vector128.Sin`, `Vector256.Exp` and the
        like), and the `System.Numerics` members that use system trigonometry (`Quaternion.CreateFromAxisAngle`,
        `Matrix4x4.CreateRotationX` and the like); the spike lists every member it bans from the .NET 10
        reference assemblies, so nothing is banned by guess;
      - keep allowing the exact members tier A code needs (`double.Sqrt`, `Abs`, `Min`, `Max`, `Clamp`,
        `Floor`, `Ceiling`, `Round`, `CopySign`, `IsFinite`, `IsNaN`, bit conversion), each named in the
        decision record with why it is the same on every platform, and each in the fingerprint test;
      - tier L code still cannot call the new class (ECON0100 already rejects its `double` and `float`
        parameters), with a test;
      - an analyzer test per newly banned member family shows a tier A assembly that calls it fails to build with
        the message naming the replacement.
- [ ] **The speed budget.** `econ bench` has the scenarios in *Performance*. On the owner's PC in Release each
      exits 0 within its budget at exactly 0 bytes, with a newly committed baseline for that PC; the numbers per
      function are in progress.md. They join the nightly CI benchmark job.
- [ ] **A mod can use it.** [waits: `m2-tier-a-stores`] The tier A test mod calls the functions through the public
      API alone in a system that writes a `double` grid, and its run gives equal hashes twice and recorded then
      replayed. A tier A test module system does the same with `float`. No engine file names the test mod
      (`git grep` in the summary).
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs, the
      NativeAOT job and the hash comparison job.

## Scope
**In:**
- A new tier A engine library holding the functions (where it lives is the owner's first question below).
- The functions in *Done when*, their fingerprint, accuracy, special-value, allocation and source tests, and the
  test reference arithmetic in the test project.
- The fused-arithmetic test and its decision record.
- The banned-symbol additions, the updated ban message and their analyzer tests.
- The bench scenarios, their baselines and their place in the nightly job.
- The mod and module proofs [waits: `m2-tier-a-stores`].
- Decision records for every choice under *Agents decide*.

**Out:**
- Any function the planet simulation does not call: `atan`, `sinh` and the other hyperbolics, `exp2`, `log2`,
  `cbrt`, `hypot`, `float` `tan`, `asin` and `atan2`, and the rest. Each is added by the goal that first needs it.
- Vector, matrix and quaternion types and helpers (`dot`, `cross`, `normalize`, `lerp`, `smoothstep`): these are
  basic operations, and the port writes or picks them itself.
- Exact helpers the system already gives the same everywhere (`Abs`, `Min`, `Max`, `Floor`, `Round` and the
  like): tier A code keeps using them where they are (see *The checks know about it*).
- `Sin`, `Cos`, `Atan2` for `Fixed64` (tier L): added by a later goal that needs them (`m1-fixed-math`, *Out*).
- Making tier A worlds a gate in the CI hash comparison, or the §5 tier A cross-platform report (out of
  `m2-tier-a-stores` and `m1-ci-hash-compare` too). This goal gates the functions themselves, not worlds.
- Matching the Unity project's numbers bit for bit; the port's own goal decides what "the same planet" means.
- Any change to `tradegame-game` or to the Unity project.

## Decisions already made
- **Tier A uses "basic operations and DMath transcendentals only"** (design §5, `.claude/rules/determinism.md`).
- **Tier is per assembly, stamped from `<EconomiconSimTier>`**; ECON0100 bans `float` and `double` in tier L;
  the banned-symbol list applies to tier L and tier A (`m1-determinism-analyzers`, `quality/Economicon.props`).
- **We build the math ourselves** (design §3: Core holds "fixed-point & deterministic math"; §11 "Our own:
  fixed-point and deterministic math"; principle 9: an outside library only for particularly complex work, with
  a permissive licence, behind an interface, as the owner's decision). `m1-fixed-math` set the precedent:
  prior art is evidence about methods, never copied.
- **Accuracy is tested against a reference wider than the type**, never against `System.Math`; results are
  fingerprinted over at least 1,000,000 inputs on all CI jobs (`m1-fixed-math`).
- **Replays are valid only on the engine version that recorded them**, so improving a function's accuracy later is
  a changed fingerprint and a new engine version, not a broken promise (design §6).
- **Performance is measured on the owner's PC** (Ryzen 9 9950X3D) in Release by `econ bench`; budgets start
  provisional; agents may tighten one, never loosen it.
- **No new package.**
- **Implementation choices are researched** (workflow doc, *Decide with evidence*).

## Approach
0. **Blocking rule.** The functions need only M1 (on `main`) and the owner's answer on where the library lives;
   the spike and the test reference can start before that answer. The mod and module proofs wait for
   `m2-tier-a-stores`: once it is on `main`, the task merges `origin/main` first. A blocked task is not an
   owner question.
1. **Spike and decision record.** Read how established libraries compute each function (fdlibm and its Java
   `StrictMath` use, musl, CORE-MATH, LLVM libc), with their published error bounds, and record: the method per
   function (argument reduction, polynomial or rational approximation and how its coefficients are found, the
   extra-precision steps `Pow` needs), the licences seen, what the JIT does with `float` and `double` arithmetic
   (no contraction, no widening, on x64 and ARM64, JIT and NativeAOT), the two CPUs' NaN patterns, and the exact
   members to ban. Coefficients are derived by the agents (with the derivation in the record, e.g. a Remez fit
   run in a test or a script) or taken from a source whose licence allows it, with its notice kept.
2. **The library, the source test, the bans** and their analyzer tests; the fused-arithmetic test.
3. **The test reference**: wide fixed-point arithmetic in the test project, checked against known values.
4. **`Exp`, `Log`, `Log10`.**
5. **`Pow`**, on top of the extra-precision `Log` and `Exp` steps.
6. **`Sin`, `Cos`, `Tan`, `SinCos`** with exact argument reduction over the whole range.
7. **`Asin`, `Acos`, `Atan2`.**
8. **The `float` functions**, from the `double` ones or their own, whichever the measurements favour.
9. **The bench scenarios** and baselines (right after the first function works, then extended).
10. **The mod and module proofs** [waits: `m2-tier-a-stores`].

About 10 tasks.

**Rejected:**
- **Porting CORE-MATH.** Its page (opened 2026-12-14) says it is MIT licensed, gives correctly rounded `float` and
  `double` versions of every function in scope, and was "tested on x86_64-linux, with and without the use of
  fma". Correct rounding would make our results the mathematically defined ones. But it is C, a port of it is an
  outside library under principle 9 (the owner's decision, with its licence notice), and its tables and code are
  far larger than faithful rounding needs. Its outputs are still useful as test values where an agent can get
  them without adding a package.
- **Calling a native maths library** (the system's, or one we build per platform): the system's differs by OS,
  which is the whole problem; one we build is native code per platform, a second toolchain, and a C compiler's
  own contraction settings to police.
- **`Fixed64` math converted to and from `double`**: Q32.32 holds about nine and a half significant digits in a
  range of ±2³¹, too little for the planet simulation's values.
- **Correct rounding for every function** as a requirement: much harder for `Pow` and for trigonometry, and not
  needed for the same result everywhere. Allowed per function where cheap.
- **Fused multiply-add inside the functions**: where the CPU lacks it, .NET falls back to a software path we would
  depend on; plain operations are the same everywhere by construction.

## Performance
Measured on the owner's PC by `econ bench`, Release build, one thread, exactly 0 bytes allocated.

| Scenario (one tick) | Budget | Where the number comes from |
|---------------------|--------|-----------------------------|
| `decimal-math-double`: 10,000 calls each of the 11 `double` functions over the planet simulation's ranges (110,000 calls) | median ≤ 6.9 ms | provisional, about 63 ns a call, a little under `engine:dmath`'s 69 ns so the scenario fits one 144 fps frame; owner's question below |
| `decimal-math-float`: 10,000 calls each of the 7 `float` functions (70,000 calls) | median ≤ 4.4 ms | provisional, the same 63 ns a call; owner's question below |

**How it is measured.** Arguments are generated before the timing from a fixed seed, in the ranges the planet
simulation uses (the spike lists them from its sources), and stored in arrays; the timed loop calls each function
over its array and folds the result bits into a value reported as `produced`, so the work cannot be skipped and a
fast but wrong result changes the report. Each function's time is reported beside the total, with
`Math.Sin`-style system timings measured in a test-only comparison for context (never a budget).

**Provisional budgets** follow the rule:
- measure early (the bench task follows the first working function);
- a budget that is met stands, and agents tighten it from the measurements;
- agents never loosen one;
- one that cannot be met is parked as a question with the measurements, and tasks that do not depend on it go
  on.

Speed measured while other lanes run is judged as measured: a pass stands; a miss is re-measured once the PC is
quieter before it counts.

**Developer loop.** No new limit. Each fast test stays within the gate's 3 s; the 1,000,000-input fingerprints and
100,000-input accuracy runs go in the slow tier with samples in the fast tier. The summary states the full
gate's time before and after.

## Moddability
- The functions are public, in an engine library any tier A assembly references; a mod calls exactly what the
  game calls, with no registration.
- The banned-symbol list and its new message ship with the engine's analyzers to game repos and mods (design
  §7.1), so a mod gets the same block and the same pointer.
- No hooks, callbacks or options are added for modders; a mod that needs another function writes it from basic
  operations under the same rules, or asks for it in a later goal.

Proof: the *Done when* item "A mod can use it".

## Visibility
- `econ bench --json` reports each function's time, allocation and `produced` fold.
- The fingerprint tests print the fold per function; the accuracy tests print the largest error found per
  function in ULPs and the input it was found at.
- The analyzer's message names the replacement for every banned member.

Agents quote the bench JSON, the folds from the three CI jobs and the NativeAOT job, and the largest errors in
progress.md and the summary. No new verb.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):**
- the class's name and namespace (it cannot be `Economicon.Core.DMath`, which a tier A assembly also sees through
  its reference to Core; avoid "Decimal" in code names, since `System.Decimal` is a different type), and the
  library's name;
- the method per function, its coefficients and how they are derived, the argument reduction, and whether a
  function is correctly rounded;
- the one NaN pattern returned, and special-value behaviour where the standards leave a choice;
- whether the `float` functions compute in `double` and round once, or have their own;
- the input sets of the fingerprints and accuracy tests, the bench ranges, internal naming and file layout;
- the exact list of members newly banned, within *The checks know about it*.

**Owner decides (park in questions.md):**
- **Asked when this goal was drafted, where the new math lives.** The engine's core library forbids decimal
  numbers in its own code (that is how it keeps whole-number results the same on every machine), so these
  functions cannot sit beside the whole-number ones. A small new engine library of their own is recommended: the
  existing check stays as strict as it is, and only code allowed decimal numbers can reach it. The other way is
  putting them in the core library with that check switched off for those files: no new library, but a weaker
  check in the place it matters most. The design's list of engine libraries does not have a new one, so either
  way needs your word. Until answered, the research and the accuracy checker go ahead; the functions wait.
  **Answer:** owner, 2026-12-14: a small new engine library of their own; the core library's check stays as is.
- **Asked when this goal was drafted, the speed limit.** The starting limit gives each call a little less time
  than the whole-number math functions got: 110,000 calls fit in one frame at 144 frames a second. Agents
  tighten it once they measure. Keep this starting limit, or set your own? Work goes on under it until you
  answer.
  **Answer:** owner, 2026-12-14: keep the starting limit.
- loosening any budget, provisional or not; re-recording an existing baseline;
- any package;
- anything that weakens a check, including any suppression of the float rule or the banned-symbol list;
- porting an outside library's code (principle 9);
- any other departure from the design.

## Owner files this goal may change
These are marked open in `quality/protected-paths.txt`. Each change is as narrow as the work needs, with a
one-line reason in progress.md.
- `quality/BannedSymbols.Sim.txt`: the new bans and the updated `System.Math` and `System.MathF` messages. No
  existing ban is removed.
- `src/**/PublicAPI.*.txt`: declare the new class and its functions.
- `Economicon.slnx` and the new project's file, once the owner has answered where the library lives.
- `benchmarks/baselines.jsonl`: the first baselines of the two scenarios for the owner's PC only. Re-recording any
  existing baseline is the owner's.
- `.verified.*` golden files, if an analyzer test or the `econ help --json` listing records the change.
- `.github/workflows/ci.yml` and `.github/workflows/nightly.yml`: the fingerprint tests in the three OS jobs and
  the NativeAOT job if they are not there already, and the scenarios in the nightly job. No existing step is
  removed or allowed to fail.

## Dependencies and blocked work
- **On `main` now:** all of M1 (`DMath` and `Fixed64`, the determinism analyzers and banned-symbol list, the
  three-OS and NativeAOT CI jobs, `econ bench` and its baselines).
- **Not on `main`:** `m2-tier-a-stores` (approved; it waits on `m2-multi-peer-checks`, `m2-queries-watches` and
  `m2-saves`). It gives the tier A test module and test mod the proofs use; only the item marked [waits] needs
  it. So everything except the proofs can start now, in parallel with it, and this goal merges after it.
- **Waiting on this goal:** the TradeGame planet port (design §13, tier A), which needs both this goal and
  `m2-tier-a-stores`.

## Risks and unknowns
- **`Pow` within 1 ULP everywhere** needs precision beyond `double` inside its `Log` and `Exp` steps, done with
  pairs of `double`s; it is the hardest and slowest function and the likeliest to press the budget.
- **Trigonometry at huge arguments** needs reduction by π/2 against over a thousand bits of 2/π for `double`; the planet
  simulation never gets there, but the accuracy bound covers every input, so it is in.
- **Floating-point mode changes.** A native library loaded in the process that switches the CPU's
  flush-to-zero, denormals-are-zero or rounding mode on the sim thread would change results everywhere,
  basic arithmetic included. .NET does not change them; the spike records what does and whether a cheap check
  at world start is worth a follow-up.
- **NaN bits from plain arithmetic** in game code differ between x64 and ARM64. The functions return one NaN,
  but `0.0 / 0.0` in the port does not; it shows in a cross-platform hash of a world holding NaN. Tier A does not
  promise cross-platform, so this is a note for the port and for the §5 report, not a gate here.
- **The port's numbers will differ from the Unity project's in their last bits**, since Unity's math library is
  not this one. The port's own goal decides how it compares planets.
- **The JIT's behaviour is evidence, not a promise.** A future runtime that contracted `a * b + c` would change
  results; the fused-arithmetic test catches it on the first CI run after a runtime update.
- **Context size.** Plan each function family, the bans, the reference and the bench as separate tasks.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run -c Release --project src/Economicon.Cli -- bench <the suite named in the summary> --json`: exit
   code 0, with the two decimal-math scenarios listed with their times (within budget), 0 bytes allocated and
   their baselines.
3. GitHub Actions on the goal branch: the three OS jobs, the NativeAOT job and the hash comparison, all green,
   with the same function fingerprints in each.
