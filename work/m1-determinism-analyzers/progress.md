# Progress

## Planned 7 tasks (plan, 2026-12-08)

`plan.json` holds the plan: the seven *Done when* items of goal.md as outcomes, and 7 tasks whose acceptance
criteria trace back to them.

Order and why:

1. **T1** is the spike goal.md's *Approach* asks for, and everything else stands on it: the analyzer project
   building under the shared settings, reaching every project that sets a tier through
   `quality/Economicon.props` here and in `../tradegame-game`, the compiler package version read from the
   pinned SDK and seen loading on all three CI machines, how a rule learns the tier, and the IDs for all six
   rules at once so each later rule lands without renumbering. It carries a real rule rather than a throwaway
   one: `async` in sim code is the only one of the six with no boundary to design. If no form of the two
   granted build files passes the build guards, that is a question for the owner with the exact lines needed
   (goal.md *Risks*), and every other task waits on it.
2. **T2 to T5** add the other five rules, from the subtlest boundary to the one most likely to touch existing
   code, and make `Economicon.Core` and `testmods/TestMod` clean under each as it lands: `float`/`double` with
   the presentation boundary (T2), the two call-site rules, `GetHashCode()` and culture-dependent parsing and
   formatting, which share their plumbing (T3), unordered enumeration, which needs the enumerated
   expression's type (T4), and mutable statics (T5). T5 also carries the one build that shows all six IDs,
   which can only exist once all six rules do.
3. **T6** is the typed log generator, which needs only T1's wiring, so it can be worked ahead of the later
   rules if one of them is ever blocked: the attribute, the generated call compared byte for byte with the
   hand-written typed call, the boundary diagnostic, and the zero-byte allocation test.
4. **T7** is the mod-facing proof and the measured numbers: TestMod's own generated log method through the
   public API, `diag-load` in Release on the owner's PC against its stored baseline, the gate's time before
   and after the analyzers, and the gate in `../tradegame-game`.

The spike is a task of its own because its risk can stop the goal (a new kind of project under owner-controlled
build settings whose guards flag analysis settings); every other piece of research sits inside the task that
uses its answer, as the first acceptance criterion of that task.

The only owner files any task touches are the three goal.md grants: `quality/Packages.props` (the compiler
packages, T1), `quality/Economicon.props` (the reference that reaches every tier build, T1) and
`src/**/PublicAPI.Unshipped.txt` (the log attribute and any public member the tests or TestMod need, T6).

## 2026-12-08: T1 — the analyzer project reaches every tier build; the rules themselves are parked on Q1

**What changed.** Nothing in the end: the branch is back where it started, with this record and two parked
questions. The spike was built, measured, found wanting by CI, and reverted (commit "revert the analyzer
wiring: CI shows a consumer must not build it"). What it settled is below, and it settles most of T1's
research; what it did not settle is the one acceptance criterion the next session has to design against.

The form that was tried: `src/Economicon.Analyzers` (netstandard2.0) and `tests/Economicon.Analyzers.Tests`
in `Economicon.slnx`; `quality/Packages.props` plus `Microsoft.CodeAnalysis.CSharp` 5.0.0 and nothing else;
`quality/Economicon.props` plus one `ItemGroup` giving every project a `ProjectReference` to the analyzer
project with `OutputItemType="Analyzer"` and `ReferenceOutputAssembly="false"`. Locally that was green
everywhere, including the full gate in `../tradegame-game`. On CI it is not sound, and the record below says
why.

**What is not done.** Two things, one of them for the owner.

**1. The wiring itself needs a different shape (an agent decision, for the next session).** A
`ProjectReference` from every project makes every build of every project build the analyzer project into the
engine's own `src/Economicon.Analyzers/bin` and `obj`. The test suite builds scratch projects from several
NUnit fixtures at once, in separate `dotnet build` processes, and the gate's own tests copy the repo into
throwaway worktrees and build there. CI run 48234041176 shows both consequences:
- `check (windows-latest)`: `BannedCallTests` failed because the fixture build hit
  `error MSB4018: The "GenerateDepsFile" task failed unexpectedly. System.IO.IOException: The process cannot
  access the file '...\src\Economicon.Analyzers\bin\Debug\netstandard2.0\Economicon.Analyzers.deps.json'
  because it is being used by another process.` Two parallel fixture builds built the analyzer project at the
  same time. It is cold for them because the full gate builds Release while a fixture build defaults to Debug.
- `check (windows-latest)`: two `PassBaselinesTests` fixtures failed in setup, unable to remove their
  throwaway worktree: `git exited 255 ... error: failed to delete '...\building-<32 hex>': Filename too
  long`. `src/Economicon.Analyzers/obj/Debug/netstandard2.0/...` inside a temp worktree path crosses the
  Windows path limit.
- `check (ubuntu-latest)`: `PublicApiGateTests`, which runs a nested `check.ps1` inside a repo copy, failed
  because in that copy `Of_ACompilationStampedWithATier("L")` took 1.7 s against the 1 s fast-tier limit. On
  this PC the same test is 201 ms after the warm-up fixture. The warm-up is not enough on a cold or loaded
  machine, which is the machine the workflow doc says to design for.
- `native-aot` and `check (macos-latest)` passed. Reproduced locally: clearing the analyzer's Debug output and
  running four fixture-building fixtures in parallel passed here (8 tests, 7 s), so the race is
  timing-dependent, which makes it a flaky gate rather than a safe one.

So a consumer must not build the analyzer project; it has to be handed a built assembly, the way
`FixtureProject` already hands scratch projects `Economicon.Core.dll` rather than a project reference. What
that costs is build ordering: nothing then guarantees the assembly exists before the first project that needs
it, and a missing file given to `-analyzer:` is a hard compile error rather than a silent skip. Shapes for the
next session to measure, none of them tried yet: an `<Analyzer Include="...">` pointing at a
configuration-independent output path that the solution build fills, with the ordering problem solved
explicitly; a `ProjectReference` whose output path is configuration-independent so one warm build serves every
consumer; or per-consumer `AdditionalProperties` so no two consumers share an output folder (which lengthens
paths and compiles the analyzer once per project, so it has to be measured against the gate's time). Whichever
is chosen, the three CI failures above are its acceptance test, and `-Full` has to be run on CI, not only here.

**2. The `async` rule itself. It was written, measured working, and then taken back out: the
guard scan rejects the one call Roslyn requires of every analyzer. See Q1 in questions.md. T1 keeps
`passes: false` with `blocked_by: Q1`, and every other task depends on T1, so the goal is stuck until Q1 is
answered.

The rule to rebuild once Q1 is answered, so the next session does not re-derive it: `AsyncInSimCodeAnalyzer`,
`ECON0103`, category `Determinism`, `DiagnosticSeverity.Error`, enabled by default. `Initialize` calls
`EnableConcurrentExecution`, the generated-code configuration Q1 is about (analyse and report, so source a
tool wrote is held to the rule too), and `RegisterCompilationStartAction`; the start action reads the tier
once with `SimTierOfAssembly.Of` and returns when it is null, then registers a syntax-node action for
`MethodDeclaration`, `LocalFunctionStatement`, `SimpleLambdaExpression`, `ParenthesizedLambdaExpression` and
`AnonymousMethodExpression` — every place the `async` modifier can be written, which is the whole rule,
because nothing can be awaited outside one of them. The action reports at the `async` token's location when
the node's modifiers hold `SyntaxKind.AsyncKeyword`, naming the declaration (its identifier, or "a lambda" /
"an anonymous method") and the tier. The message is the one quoted below; RS1032 requires it to be one
sentence without a trailing period, or several with one.

**Evidence from this session (the rule working, before it was taken out).**
- `dotnet build` of a fixture tier L project written the way `FixtureProject` writes one, with one `async`
  method: `error ECON0103: 'Settle' is declared async, which a tier L simulation assembly must not be: which
  thread resumes a continuation, and when, is not the same on every machine. Do the work in the tick, or hand
  it to a background job and apply its result at a tick boundary.` — one error, no other.
- The same source in a project with no tier: build succeeded, 0 errors.
- Tier L and tier A both report it, the same work written synchronously reports nothing, no tier reports
  nothing: 6 fast tests over an in-memory compilation (A2's harness), all passing.
- `dotnet build Economicon.slnx` with the rule in place: 0 errors, so `Economicon.Core` (tier L) and
  `testmods/TestMod` (tier L) are clean under it with no `#pragma`, `SuppressMessage`, `NoWarn`, lowered
  severity or new approved exception anywhere.
- Mutation check: with the `tier is null` early return replaced by a default of `"L"`, the no-tier test fails
  (1 failed, 5 passed). With the `ReportDiagnostic` call removed, the analyzer project no longer compiles
  (`IDE0051`, `IDE0060`), so the report is load-bearing by construction.

**Gates.**
- Fast gate before the analyzers: `GREEN in 6.6s` (build 1.9s, tests 4.3s, guard 0.5s). With the reverted
  wiring in place: `GREEN in 7.0s` (build 2.1s, tests 4.3s, guard 0.6s) — about 0.4 s, which the workflow doc
  counts as seconds, not minutes. The number is kept because whatever wiring replaces it should not cost
  more; it is not a measurement of what is on the branch now, which is the 6.6 s figure.
- `../tradegame-game` with `EngineRoot` pointing at this worktree, `check.ps1 -Full`: `GREEN in 9.1s`
  (build 7.1s, tests 1.8s, guard 0.2s), `git status --porcelain` empty in that repo afterwards, and
  `src/Economicon.Analyzers/bin/Release/netstandard2.0/Economicon.Analyzers.dll` in this worktree afterwards,
  so the game's Release build really did build and load this worktree's analyzer assembly.
- CI on the goal branch, `https://github.com/tgg12321/economicon/actions/runs/48232927966` (commit `fb19d3c`):
  `check (ubuntu-latest)` green, `native-aot` red with
  `error NETSDK1207: Ahead-of-time compilation is not supported for the target framework.` against
  `src/Economicon.Analyzers`. Cause: MSBuild hands a global property down the whole project graph, and NuGet's
  restore walk passes it on whatever a reference asks to undefine, so `dotnet publish -p:PublishAot=true`
  asked a netstandard2.0 assembly to be compiled ahead of time. `UndefineProperties` on the reference does
  not help, because restore ignores it (`NuGet.targets:526`, the `MSBuild` task in
  `_GenerateRestoreGraphProjectEntry` takes `Properties` and no `RemoveProperties`); with `--no-restore` the
  same publish succeeds. The fix that works, measured: the analyzer project declares those properties local
  (`TreatAsLocalProperty="PublishAot;PublishTrimmed;PublishSingleFile;PublishReadyToRun"`) and answers them
  false itself. After it, `https://github.com/tgg12321/economicon/actions/runs/48234041176` (commit
  `9a95000`) has `native-aot` and `check (macos-latest)` green, and locally
  `dotnet publish src/Economicon.Cli -c Release -r win-x64 -p:PublishAot=true` produces a native `econ.exe`
  that prints `{"name":"Economicon.Core","tier":"L"}`, and the benchmark publishes and runs natively with
  `diag-load` at median 55.1 us, 99th percentile 57.8 us, maximum 118.2 us, 0 B allocated, budget met. This
  fix belongs in whatever wiring replaces the reverted one.
- The same run 48234041176 is what shows the wiring unsound: `check (windows-latest)` and
  `check (ubuntu-latest)` red, for the three reasons under *What is not done*.
- After the revert, `https://github.com/tgg12321/economicon/actions/runs/48235203422` (commit `203b1cb`, the
  branch's final state this session) is green on all four jobs: the three OS checks and NativeAOT.
- Fast gate on the branch as it stands: `GREEN in 15.5s` cold, and `GREEN in 6.6s` warm, which is where the
  branch started.

### Decision: how does `Economicon.Analyzers` build under the shared settings, and what target framework? (T1, 2026-12-08)
**Options:**
- **netstandard2.0** (chosen). RS1041 is explicit: "Types which implement compiler extension points should
  only be declared in assemblies targeting netstandard2.0", because the compiler "may execute under .NET
  Framework or .NET" and a more specific target framework "may cause the feature to behave unpredictably".
  Measured: with `TargetFramework` net10.0 and one `DiagnosticAnalyzer` present, the build fails with
  `error RS1041: This compiler extension should not be implemented in an assembly with target framework
  '.NET 10.0'.` So net10.0 is not a choice this repo can make: its own analysis settings forbid it.
- **net10.0**: 0 warnings, and the analyzer does load in a `dotnet build` here, but RS1041 above makes it a
  build error, and it would not load in a compiler hosted on .NET Framework.
- **Multi-target `netstandard2.0;net10.0`**: measured, and it does *not* silence NETSDK1210 (1 warning
  remained). The SDK silences that warning only when a target framework supporting AOT is also supported by
  the minimum non-EOL one, which net10.0 is not (`Microsoft.NET.Publish.targets:101-114`). Adding net8.0 to
  silence it would build a dead target framework and rot when net8.0 goes EOL.
**Sources:** `https://github.com/dotnet/roslyn-analyzers/blob/main/docs/rules/RS1041.md` (read this session);
`C:\Program Files\dotnet\sdk\10.0.404\Sdks\Microsoft.NET.Sdk\targets\Microsoft.NET.Publish.targets` lines
20-120, read this session, for how `IsAotCompatible` reaches NETSDK1210 and when the SDK silences it; the
measurements above.
**Chosen:** netstandard2.0, overriding only `TargetFramework`, plus `<EnforceExtendedAnalyzerRules>true</...>`
(RS1036 requires it) and `AnalyzerReleases.{Shipped,Unshipped}.md` as `AdditionalFiles` (RS2008 requires the
rule table, and RS2002 fails the build if the table lists a rule no analyzer supports — measured). The
compiler package is `PrivateAssets="all" ExcludeAssets="runtime"`, so no project that gets these rules gets
Roslyn in its output folder.

### Decision: how do the shared settings hand the analyzers to every build? (T1, 2026-12-08)
**Options:**
- **`ProjectReference` with `OutputItemType="Analyzer"` and `ReferenceOutputAssembly="false"`** (chosen),
  in `quality/Economicon.props`, pathed from `$(MSBuildThisFileDirectory)` so it resolves inside whichever
  engine checkout a repo imports — proven by the `tradegame-game` run above, which built this worktree's
  analyzer. `ReferenceOutputAssembly="false"` "doesn't include the output of the referenced project as a
  Reference of this project, but still ensures that the other project builds before this one", which is
  exactly the ordering an analyzer needs. `EconomiconQualityDir` could not be used: the build guards reject
  any added line naming it, even in a granted file.
- **`<Analyzer Include="<built dll>" />`**: no project to build, so no build-order guarantee and nothing to
  build the assembly on a clean checkout. Rejected.
- Conditioning the reference on `'$(EconomiconSimTier)' != ''` was rejected because the log generator (T6)
  must reach projects that declare a log method whether or not they set a tier (goal.md's grant says so), and
  because then "a project with no tier gets none of the six" would be true only by never running them.
**Sources:** `https://learn.microsoft.com/en-us/visualstudio/msbuild/common-msbuild-project-items#projectreference`
(read this session) for `OutputItemType` and `ReferenceOutputAssembly`; the measurements above.
**Chosen:** nothing yet — this is the one decision the spike did not reach, and the next session owns it.
The `ProjectReference` form was chosen, built and reverted: see *What is not done*, item 1, for the three CI
failures that rule it out and for the shapes left to measure. What the attempt did settle and the next
session should keep:
- The condition `!$(MSBuildProjectName.StartsWith('Economicon.Analyzers'))` keeps the assembly from carrying
  its own rules and keeps its test project, which references it as a library, from naming the same project
  twice as a `ProjectReference`.
- An assembly passed to the compiler with `-analyzer:` that contains no analyzer type is silent (no CS8033 or
  anything else), measured — so the wiring can be landed and tested before the rules exist.
- `$(MSBuildThisFileDirectory)` resolves inside whichever engine checkout a repo imports, proven by the
  `tradegame-game` run above building this worktree's analyzer assembly in Release.
- Whatever hands the assembly over, the publishing properties have to be dealt with as under *Gates*, or a
  native publish of a game fails.

### Decision: how does a rule learn the project's tier? (T1, 2026-12-08)
**Options:**
- **The tier stamp** (chosen): `SimTierOfAssembly.Of(Compilation)` reads
  `[assembly: SimAssembly(SimTier.X)]` off `compilation.Assembly`, and returns the enum member's *name* by
  matching the constructor argument against the enum's constants, so a message says `L` or `A` rather than a
  number and a future tier needs no change here. No new line in an owner file, and one source of truth: the
  engine already reads the same stamp at run time (design section 5).
- **A compiler-visible build property**: `<CompilerVisibleProperty Include="EconomiconSimTier" />` in
  `quality/Economicon.props` and `AnalyzerConfigOptions.GlobalOptions["build_property.EconomiconSimTier"]` in
  the rule. It passes the guards and is the documented Roslyn way to read an MSBuild property, but it adds a
  second source of truth for the tier and another line in an owner file for no gain.
**Sources:** `src/Economicon.Core/SimAssemblyAttribute.cs`, `src/Economicon.Core/SimTier.cs` and
`quality/Economicon.props:72-80` (the stamp the SDK writes), read this session; the tests below.
**Chosen:** the stamp. Proven by `SimTierOfAssemblyTests`: a compilation stamped `L` reads `"L"`, stamped `A`
reads `"A"`, unstamped reads null. `ECON0001` already guarantees a project that sets a tier references
`Economicon.Core`, so the attribute is always resolvable where a tier exists.

### Decision: the IDs for all six rules (T1, 2026-12-08)
**Options:** continue the existing `ECON` numbering from `ECON0002`, or start the analyzer rules in their own
block.
**Sources:** `quality/Economicon.props:93` (`ECON0001`, an MSBuild `<Error>` code, ratified 2026-12-05 per
`docs/handoff/2026-12-06-m0-complete.md:31`), read this session.
**Chosen:** a separate block, so a build error raised by MSBuild and a rule reported by the compiler are told
apart by their number alone. `ECON0001` to `ECON0099` stay with the build; the six determinism rules take
`ECON0100` to `ECON0105`, in the order design section 5 lists them; the log generator's diagnostics (T6) will
take `ECON0200` upward.

| ID | Rule | Tiers |
|----|------|-------|
| `ECON0100` | `float`/`double` in state and arithmetic (use `long`, `Fixed64`, `DMath`) | L only |
| `ECON0101` | enumeration of `Dictionary`/`HashSet` | L and A |
| `ECON0102` | statics with mutable state | L and A |
| `ECON0103` | `async` in simulation code | L and A |
| `ECON0104` | `GetHashCode()` of a string or an object in logic | L and A |
| `ECON0105` | culture-dependent parsing and formatting | L and A |

**Follow-ups noticed.**
- The log generator (T6) emits an `<auto-generated` header and a `[GeneratedCode]` attribute from string
  literals in its own source, which the same guard scan rejects. Q1 option (a) does not cover the
  `<auto-generated` half; whoever answers Q1 should decide both at once.
- `.claude/rules/determinism.md` will describe rules the build checks once they exist (goal.md *Out*; agents
  cannot edit it).
