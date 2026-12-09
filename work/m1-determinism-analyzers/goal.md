# Build checks that keep simulation code the same on every machine: the six determinism analyzers and the typed log generator

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-08 by Claude from the approved epic's Breakdown, approved under the owner's delegation of children that follow the epic (2026-12-05, reconfirmed 2026-12-08: "work through the rest of m1 and we will reconvene"). The epic reserves no choice for this child beyond its guardrails, and no choice here clears the owner's bar (workflow doc, *Stop for the owner*), so *Owner decides* holds only the guardrails
- **Parent:** m1-core-sim-runtime
- **Repo:** economicon

## For the owner
**Name:** Build checks for same-everywhere code
**Summary:** Adds checks to the build that reject code which could give different results on different PCs, before it ever runs. Mods get the same checks. It also writes the engine's log messages for you, so logging while the game runs takes no new memory.
**You'll get:**
- The build stops on code that could differ between PCs, and says which rule
- Checks for six known causes, from inexact fractions to unordered lists
- Mods built the same way get the same checks automatically
- Log messages written for you that take no new memory while playing

## Why
Design §5 lists six ways simulation code can give different results on different machines that the banned-symbol
list cannot see: `float`/`double` in tier L state and arithmetic, enumeration of `Dictionary`/`HashSet`, statics
with mutable state, `async` in sim code, `GetHashCode()` of strings or objects in logic, and culture-dependent
parsing or formatting. Today they are enforced by review only (`.claude/rules/determinism.md`). The epic puts the
analyzers before `Economicon.Sim` exists, so the sim code is written under them from day one. The same project
carries the generator for typed log calls (design §9; M0 follow-up Q1 of `work/m0-diagnostics`): a log method
with parameters written by the logging package's generator allocates on every call, so the engine offers a
typed call that does not, and from M1 a generator writes those typed calls from attributed partial methods, so
authors see one way to log (owner, 2026-12-06).

## Done when
- [ ] **Six rules.** A new `Economicon.Analyzers` project reports each rule design §5 lists under "Custom
      analyzers, due in M1" as a build error with its own stable ID, and a message that names the rule and says
      what to use instead. For each rule, a test compiles tier L code that breaks it and gets that ID, and the
      same intent written the allowed way, which gets none. Every rule applies in tier L and tier A projects
      except the `float`/`double` rule, which applies in tier L only (tier A allows floats, design §5); a test
      shows a project with no tier gets none of the six.
- [ ] **In every tier build.** The shared build settings run the six rules in every project that sets a tier,
      in this repo and in any repo that imports those settings. For each rule, a test (slow tier allowed) builds
      a tier L project through the shared build settings that breaks the rule, and the build fails with that
      rule's ID; one project may break all six if the build output shows all six IDs.
- [ ] **Clean, without suppression.** `Economicon.Core` and `testmods/TestMod` build clean under all six. No
      `#pragma`, `SuppressMessage`, `NoWarn`, lowered severity or new approved exception is added for any of them.
      `Fixed64`'s existing conversion to `double` for display is the presentation-boundary case the `float`/
      `double` rule allows by its own design, not by a suppression.
- [ ] **Typed log generator.** An attributed partial log method, with parameters and without, is written by a
      generator in `Economicon.Analyzers` that calls the engine's typed log call. A test shows its line is
      byte-identical to the line the hand-written typed call gives for the same level, template and values. A
      parameter of a type the typed call cannot write fails the build with a diagnostic naming the parameter and
      its type, with a test.
- [ ] **Zero bytes.** With its level enabled, after warm-up, a generated call with parameters of every type the
      typed call accepts allocates exactly 0 bytes per call on the calling thread (`Economicon.Testing` helper).
      `econ bench` runs `diag-load` in Release on the owner's PC and exits 0 within its budget against its stored
      baseline, not re-recorded.
- [ ] **A mod can use it.** `testmods/TestMod` (tier L) declares and calls a generated log method through the
      public API alone; a test of TestMod's code checks the line it writes.
- [ ] **Gates.** `pwsh scripts/check.ps1 -Full` is green here. It is green in `../tradegame-game` built against
      this worktree, with no file in that repo changed. CI on the goal branch is green: the three OS jobs and
      the NativeAOT job.

## Scope
**In:**
- The new `Economicon.Analyzers` project (design §3, tooling) and its test project.
- The six rules of design §5, as build errors, scoped by tier as above.
- Running them in every tier build through `quality/Economicon.props`.
- The typed log generator, its attribute, its boundary diagnostic, its allocation test.
- Making `Economicon.Core` and TestMod clean under the six rules; TestMod's generated log method.
- Decision records for: how the analyzer project builds under the shared settings and reaches every tier
  build, how a rule learns a project's tier, what each rule catches and where its boundary is (the constructs
  the repo uses, with a clear error on each), how the presentation boundary is recognised, the rule IDs, and
  how the generator's attribute and output are shaped.

**Out:**
- Rules beyond the six, and design §5's "review and tests only" items (approximate intrinsics, SIMD).
- Changes to the banned-symbol lists; the analyzers add to them, they replace nothing.
- Code fixes (editor quick-fixes) for the rules.
- Source-generated module registration tables (design §4.6; epic Out).
- Publishing the analyzers as a package for mods (the mod SDK, M6).
- `Economicon.Sim` (`m1-world-schedule` creates it under these rules).
- New value types for the typed log call beyond those it accepts today, and the M0 logging follow-ups the epic
  gives `m1-jobs` (log context per thread, file writes off the tick thread, rate-limited tick-path logging).
- Updating `.claude/rules/determinism.md` to say the rules are now checked by the build (agents cannot edit it;
  a follow-up for the owner).
- Any change to `tradegame-game`.

## Decisions already made
- **Exactly the six rules of design §5**, each a build error in every build (design §12: `Economicon.Analyzers`
  "ships with the engine and runs in every build").
- **Scope by tier** (design §5): the rules apply to assemblies that set `<EconomiconSimTier>`; the
  `float`/`double` rule to tier L only. A `float`/`double` is allowed in tier L only in an explicit conversion at
  the presentation boundary (design §5).
- **Errors by their own default severity.** `quality/Economicon.globalconfig` is not granted; no rule is
  lowered or suppressed anywhere.
- **The generator lives in `Economicon.Analyzers`** and writes typed calls from attributed partial methods, so
  authors see one way to log (design §9; owner, 2026-12-06). The calls it writes go through the engine's typed
  log call from M0, which allocates nothing (M0 Q1).
- **`Economicon.Analyzers` is created by this child** (epic, Scope).
- **We build these ourselves** (design §11). The only packages are the compiler packages granted below.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*). Prior art is evidence for
  trade-offs, never copied.

## Approach
1. Spike first (epic risk): an empty analyzer project that builds under the shared settings, reaches a tier L
   project through `quality/Economicon.props`, here and in `tradegame-game`, with one trivial rule seen failing a
   real build on all three CI machines. Everything else stands on this wiring.
2. The rules one at a time, each test first, roughly from the clearest to the subtlest: `float`/`double`,
   `async`, `GetHashCode()`, culture-dependent calls, unordered enumeration, mutable statics. As each rule
   lands, `Economicon.Core` and TestMod are made clean under it.
3. The generator: the attribute, the generated call compared with the hand-written one, the boundary
   diagnostic, the allocation test, TestMod's log method.
4. `diag-load` and the gates last.

Rejected: banned-symbol entries for these rules (they cannot see a type in state, an enumeration, or whether a
static is mutable); adopting an analyzer package (design §11, and a package is an owner decision).

## Performance
Measured on the owner's PC (Ryzen 9 9950X3D), Release build.

| Scenario | Budget | Where the number comes from |
|----------|--------|-----------------------------|
| A generated typed log call with parameters, level enabled, after warm-up | exactly 0 bytes per call on the calling thread | design §9; epic, row 4 |
| `diag-load`, run by `econ bench` | median ≤ 200 µs, 99th percentile ≤ 400 µs, maximum ≤ 2 ms; exits 0 against its stored baseline, not re-recorded | approved M0 goal; epic, row 4 |

The analyzers run at build time, never per tick. Developer loop: no new limit; each fast test stays within the
gate's 1 s (real builds of fixture projects go in the slow tier). The summary states the full gate's time before
and after, so the analyzers' cost to every build is visible.

## Moddability
No content until M3, no mod loader until M6. A C# mod that sets a tier builds under the same six rules through
the same shared build settings as the engine (design §5, §7.1), and declares its log methods the same way, with
the same generator. A rule's ID is the same in a mod's build as in the engine's. Nothing here is a number a game
or mod would tune. No hooks, callbacks or options for modders. Proof: the *Done when* items "In every tier
build" and "A mod can use it".

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** the analyzer project's target framework (default
`netstandard2.0`, the target editors and the compiler load analyzers from) and how it builds under the shared
settings; how the shared settings reference it and keep it out of its own build; how a rule learns the tier
(a build property made visible to the compiler, or the tier stamp); the rule IDs (stable, not reusing an
existing ID such as `ECON0001`) and messages; which constructs each rule catches beyond the design's words, by
the workflow doc's boundary rule; how the presentation-boundary conversion is recognised (it must allow
`Fixed64`'s existing conversion without a suppression); what counts as mutable static state (for example a
`static readonly` array, whose elements can change); the log attribute (our own, or `[LoggerMessage]` if the
package's own generator can be kept from also writing those methods), where it lives, and the generated code's
shape; whether the engine's existing `[LoggerMessage]` methods move to the generator (if `DiagLoad`'s does,
`diag-load` still meets its budget against the existing baseline); how the tests compile and build fixture
projects; internal naming and file layout.
**Owner decides (park in questions.md):** loosening any budget; re-recording a baseline; any package beyond the
grant; any owner-controlled file not granted below; anything that weakens a check, including suppressing one of
the six rules or any existing analyzer rule anywhere; any departure from the design doc.

## Owner files this goal may change
- `quality/Packages.props`: add the compiler packages the analyzers and the generator are written against
  (`Microsoft.CodeAnalysis.CSharp`, and Microsoft's rules for analyzer authors, `Microsoft.CodeAnalysis.Analyzers`,
  if needed beside it), at a version the compiler of the SDK that `global.json` pins can load; no other package
- `quality/Economicon.props`: reference `Economicon.Analyzers` so the six rules run in every build that sets a
  tier, here and in every repo that imports these settings, and the log generator reaches projects that declare
  log methods
- `src/**/PublicAPI.*.txt`: declare any public type the rules or the generator need (for example the log
  attribute) and any new public member the tests or TestMod need

## Risks and unknowns
- **A new kind of project under the shared settings** (epic risk). The shared settings set `net10.0` and
  `IsAotCompatible` for every project; an analyzer usually targets `netstandard2.0`. A granted file is still held
  to the build guards: any added line that names an analysis setting (`IsAotCompatible`, `NoWarn`,
  `EconomiconQualityDir`, `<Import`, ...) is flagged by `check.ps1` even in `quality/Economicon.props`. The spike
  finds a form that passes; if none does, park it as a question with the exact lines needed.
- **The compiler version.** An analyzer built against a newer compiler package than the SDK's compiler fails
  to load. Pick the version from the pinned SDK and see it load on all three CI machines.
- **Generated code and the guard.** `check.ps1` flags any `.cs` line containing `<auto-generated` or
  `GeneratedCode`, including inside the generator's own string literals. How the compiler then treats the
  generated source (analysed like hand-written code, or not) is to be checked, not assumed.
- **Two generators on one attribute.** The logging package ships its own generator for `[LoggerMessage]`; reusing
  that attribute must not leave both writing the same method.
- **False positives in existing code.** `Fixed64`'s display conversion does `double` arithmetic inside it;
  `GetHashCode()` overrides on `long`-backed types; lookup tables. Each must be clean without suppression, so
  the boundaries are designed against the code that exists.
- **`m1-rng-ids` is being built in parallel.** When it reaches `main`, the next session merges `main` in and its
  code must build clean under the six rules too.
- **Build time.** The rules run in every build; minutes would matter, seconds do not.
- **Context size.** Plan the spike and each rule's research and implementation as separate pieces of work.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. Add `double x = 1.5;` to a method in `Economicon.Core` and build: an error with the `float`/`double` rule's
   ID. Revert.
3. `dotnet run -c Release --project src/Economicon.Cli -- bench <suite> --json` (the summary names the suite):
   exit 0, `diag-load` listed with its numbers and baseline.
4. Read in `work/m1-determinism-analyzers/progress.md`: the spike's result, the six rule IDs with what each
   catches, and the decision records.
5. GitHub Actions on the goal branch: the three OS jobs and the NativeAOT job, all green.
