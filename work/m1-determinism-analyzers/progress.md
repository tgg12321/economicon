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

## 2026-12-09: T1 — the rules reach every tier build, with `async` failing real builds

**What changed.** `src/Economicon.Analyzers` (netstandard2.0) and `tests/Economicon.Analyzers.Tests` exist and
are listed in `Economicon.slnx`; the first of the six rules, `ECON0103` (`async` in a simulation assembly),
reports in tier L and tier A and fails a real build; `quality/Economicon.props` hands the assembly to every
project these settings reach, here and in `../tradegame-game`. The owner's answers to Q1 and Q2 unblocked both
halves: the guard scan now lists the call Roslyn requires as a note rather than a failure, and the one project
the `IsAotCompatible` setting cannot apply to is excepted by name.

What the reverted first attempt (2026-12-08, above) had wrong was the wiring, and the fix is below under its
decision record: a `ProjectReference` from *every* project made every build of every project build the analyzer
project, and the test suite runs dozens of scratch builds at once in a process each.

**Evidence.**
- Fast gate: `GREEN in 8.0s` warm (build 2.1s, tests (fast) 5.0s, guard 0.8s), against `GREEN in 6.4s` warm at
  the session's start (build 1.8s, 4.1s, 0.5s). The analyzers cost about 1.6 s: 0.3 s to build the project and
  0.9 s for its 13 new fast tests and their one-time warm-up. Seconds, not minutes (workflow doc).
- Full gate: `pwsh scripts/check.ps1 -Full` `GREEN in 95.4s` (build 12.1s, tests (all) 82.4s, guard 0.9s).
  This is the run that matters for the reverted attempt's three CI failures: it is the gate that runs
  `BannedCallTests`' parallel fixture builds, `PassBaselinesTests`' throwaway git worktrees and
  `PublicApiGateTests`' nested gate inside a repo copy. All green.
- `../tradegame-game`, `EngineRoot` pointing at this worktree, `check.ps1 -Full`: `GREEN in 7.3s` (build 4.8s,
  tests 2.2s, guard 0.2s), and `git status --porcelain` empty in that repo afterwards. Proof the game's own
  compiler is handed *this worktree's* assembly, not a copy: `dotnet build src/Game -c Release -t:Rebuild -v:n`
  there puts
  `/analyzer:C:\Users\Trenton\source\repos\economicon--m1-determinism-analyzers\artifacts\Economicon.Analyzers.dll`
  on the compiler's command line, and `artifacts/obj/Release/` appears in this worktree.
- The owner's own check 2 (goal.md *How the owner will check it*), run here with an `async` method instead of a
  `double`: one `async` method added to `Economicon.Core` and `dotnet build src/Economicon.Core` gives
  `error ECON0103: 'Settle' is declared async, which a tier L simulation assembly must not be: which thread
  resumes a continuation, and when, is not the same on every machine. Do the work in the tick, or hand it to a
  background job and apply its result at a tick boundary.` The probe file was removed again.
- `dotnet build Economicon.slnx`: `0 Warning(s) 0 Error(s)`, so `Economicon.Core` (tier L) and
  `testmods/TestMod` (tier L) are clean under the rule with no `#pragma`, `SuppressMessage`, `NoWarn`, lowered
  severity or new approved exception anywhere. Q2's fix is what keeps that at zero warnings: without it every
  build of the engine and of every game prints `NETSDK1210` twice.
- Fast tests, 13 of them, all under 100 ms: `AsyncInSimCodeAnalyzerTests` (tier L and tier A report it; the
  message names the method, the tier and what to do instead; the report points at the `async` keyword; the same
  work written synchronously reports nothing; an assembly with no tier reports nothing; a method, a lambda, an
  anonymous method and a local function are each reported and each named) and `SimTierOfAssemblyTests`.
- Slow tests through a real build: `AsyncInSimCodeBuildTests.Build_OfATierLProjectWithAnAsyncMethod_FailsWith`
  `OnlyECON0103NamingTheMethod` and `Build_OfAProjectWithNoTierAndTheSameSource_Succeeds`.

- CI on the goal branch, all four jobs green, twice:
  `https://github.com/tgg12321/economicon/actions/runs/48250995049` (commit `f8f2eb7`, the wiring) and
  `https://github.com/tgg12321/economicon/actions/runs/48251758216` (commit `e4b63b5`, the branch's state at
  the end of this session, with `main` merged in): `check (windows-latest)`, `check (ubuntu-latest)`,
  `check (macos-latest)` and `native-aot` all `success`. Windows and Ubuntu are the two jobs the reverted
  attempt failed, and `native-aot` is the one that failed before the publishing-properties fix, which this
  wiring keeps.
- The guard against a stale build folder: with a `.cs` file planted in `src/Economicon.Analyzers/obj/Debug/`,
  `dotnet build src/Economicon.Analyzers` reports 0 errors. Without `DefaultItemExcludes`, the same planted
  file is compiled a second time and the build fails with `CS0579`, because the SDK excludes a project's
  `obj/` only when that is where it writes, and these settings send this one's output elsewhere.
- Looked at through the CLI (visibility rule): `dotnet run --project src/Economicon.Cli -- info --json` gives
  `{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"econ","tier":null}]}`
  - the same stamp the rule reads at build time, so what the engine calls simulation code and what the rule
  holds to the rule are one list: `Economicon.Core` is tier L and gets the rules, `econ` has no tier and does
  not.

**Notes for review, with their reasons.**
- `quality/Economicon.props` (two lines naming `IsAotCompatible`, one of them in a comment): the owner's answer
  to Q2 — a compiler extension targets netstandard2.0, where ahead-of-time analysis cannot run, so the setting
  has nothing to say about this one project and the SDK warns twice in every build without it.
- `quality/Packages.props` (`Microsoft.CodeAnalysis.CSharp` 5.0.0): the compiler surface the rules and the
  generator are written against; granted by goal.md *Owner files this goal may change*.
- `src/Economicon.Analyzers/AsyncInSimCodeAnalyzer.cs:53-54` (`ConfigureGeneratedCodeAnalysis`): the call
  `RS1025` requires of every analyzer, and the flags ask for the opposite of switching analysis off — source a
  tool wrote is held to the rule too. This is what Q1 was about; the owner's answer says to write it as the
  analyzer rules require. It is written in each rule's `Initialize` rather than in one shared helper because
  `RS1025` and `RS1026` look for the calls in `Initialize` itself: measured this session, moving them into
  `DeterminismRule` failed the build with both IDs.

### Decision: how do the shared settings hand the analyzers to every build? (T1, 2026-12-09)
**Options:**
- **A project reference from every project, the assembly built per consumer** (what 2026-12-08 shipped and
  reverted). Correct build order everywhere, including a fresh game repo, but every consumer *builds* the
  analyzer project, and a consumer is not always a solution build: `tests/Economicon.Quality.Tests` writes
  scratch projects under `tmp/` and builds each in its own `dotnet build` process, dozens of them, several at
  once, with no `--no-restore`. They all restore and build one project into one `obj`. That is CI run
  48234041176: `GenerateDepsFile` failing on a file "being used by another process", and
  `src/Economicon.Analyzers/obj/Debug/netstandard2.0/...` inside a `building-<32 hex>` worktree too long for
  `git worktree remove` to delete. Warming the output does not fix it, because a restore writes whatever the
  build does not.
- **A file reference from every project, nothing built** (`<Analyzer Include="<built dll>" />` alone). No
  shared writes at all, but nothing builds the assembly and nothing orders the build, so a clean checkout, or a
  game repo whose engine was never built, compiles with no rules or with a hard compiler error. Rejected on its
  own.
- **Both, chosen by whether the consumer already has the assembly** (chosen). `quality/Economicon.props` gives
  a project the `ProjectReference` by default, so MSBuild builds the assembly and orders the build the way it
  does for every analyzer; a build that already has the assembly sets `EconomiconAnalyzersAssembly` and is
  given the file instead. The test suite takes the second path, which is the invariant the repo already held
  before the analyzers existed and the reverted attempt broke: *a fixture build never builds into `src/`*
  (`FixtureProject`, which references the built `Economicon.Core.dll` for the same reason).
**Sources:** `https://learn.microsoft.com/en-us/visualstudio/msbuild/common-msbuild-project-items#projectreference`
(read this session) for `OutputItemType` and for `ReferenceOutputAssembly="false"` still ordering the build;
`tests/Economicon.Quality.Tests/FixtureProject.cs:31-33` and `DotnetBuild.cs` (a fixture build restores) read
this session; CI run `https://github.com/tgg12321/economicon/actions/runs/48234041176` for what the first shape
cost; the gate and game-gate measurements above for what this one costs.
**Chosen:** both paths, as above. The assembly also lands in **one place per checkout**,
`artifacts/Economicon.Analyzers.dll`, the same whichever configuration built it (`OutputPath` and
`BaseIntermediateOutputPath` set for that one project, `AppendTargetFrameworkToOutputPath` off), for two
reasons measured here: a fixture can then name the file without guessing a configuration, and the path the
assembly's own build writes under drops from 254 to 224 characters inside the throwaway worktrees
`BaseBuildCache` builds in, which is the limit `git worktree remove` hit on CI. `artifacts/` is already
git-ignored. The known limit: two builds of *different* configurations running at the same time in one checkout
would write the same `.dll`; the full gate does run Debug and Release builds in one checkout and is green, and
no consumer builds the assembly except a real solution or game build.

### Decision: how do the fast tests run a rule, and how is the compiler's one-time cost kept off them? (T1, 2026-12-09)
**Options:**
- **Warm the compiler with a throwaway compilation** (what 2026-12-08 had). Measured this session: not enough.
  The first `GetTypeByMetadataName` for the tier stamp costs about 190 ms whatever was compiled before it, and
  the first `CompilationWithAnalyzers` run about 520 ms. Those landed on whichever test ran first — 519 ms here
  on an idle PC, and 1.7 s on a loaded `ubuntu-latest` in CI run 48234041176, over the gate's 1 s limit for a
  fast test.
- **Warm it along the path a test takes** (chosen): `CompilerWarmUp` now runs a real rule over a stamped source
  that breaks it, so the compilation, the metadata read and the analyzer driver are all paid in `OneTimeSetUp`.
  Measured: the slowest fast test in the suite falls from 519 ms to 97 ms, and `check.ps1` reads per-test
  durations out of the TRX, where a `[SetUpFixture]`'s one-time cost is not attributed to a test.
- **Move the rule tests to the slow tier.** Rejected: 40-odd per-construct tests over six rules are the tests
  the TDD loop is built on, and they are milliseconds each once the compiler is warm.
**Sources:** the per-test TRX durations measured this session, before and after; `scripts/check.ps1:22,97`
(`$FastTestLimitSeconds = 1.0`, read from each TRX `UnitTestResult`), read this session; CI run
`https://github.com/tgg12321/economicon/actions/runs/48234041176` for the 1.7 s failure this replaces.
**Chosen:** warm along the real path. Also fixed in the harness while there: `StampedCompilation` prepended the
tier stamp to the source text, which made any source that opens with a `using` directive fail to compile
(`CS1529`); the stamp is now its own syntax tree, as it is its own generated file in a real build.

**Follow-ups noticed.**
- `EconomiconAnalyzersAssembly` is the one way a consumer can be given the rules without building them. Nothing
  checks that the file it names actually holds the rules; a wrong path is a compiler error (`CS8034` under
  `TreatWarningsAsErrors`), not silence, so this is a note rather than a hole.
- `FixtureProject` names `artifacts/Economicon.Analyzers.dll` by hand, as it already names `net10.0` by hand,
  and `quality/Economicon.props` names it in `EconomiconAnalyzersDir`. If the path moves, the fixture's own
  error message says what is missing.

## 2026-12-09: T2 — the `float`/`double` rule, tier L only, with `Fixed64`'s display conversion as its boundary

**What changed.** `ECON0100` reports `float`, `double` and `Half` in tier L state and arithmetic, in tier L
alone, and allows one thing: an explicit conversion operator out to a floating-point type, which is what
`src/Economicon.Core/Fixed64.Display.cs` already is. `src/Economicon.Analyzers/FloatingPointInTierLAnalyzer.cs`
is the rule, `FloatingPointInSource.cs` the one top-down pass over a document that finds it, and
`FloatingPointType.cs` the question of which types count. One existing line had to change to pass it, under
*Decision: what the rule catches* below: `testmods/TestMod/PricingBenchmark.cs` wrote its slowest-tick budget
as `TimeSpan.FromMilliseconds(6.9)`, a `double` literal, and now writes the same length as
`TimeSpan.FromMilliseconds(6, 900)` — whole milliseconds and microseconds, the overload that takes two longs,
exactly 69,000 ticks either way.

**Evidence.**
- Fast gate: `GREEN in 7.7s` warm (build 1.9s, tests (fast) 4.9s, guard 0.9s), against `GREEN in 8.0s` warm at
  the end of T1 (build 2.1s, 5.0s, 0.8s). The rule and its 26 new fast tests cost nothing above the run-to-run
  spread on a machine the owner also games on.
- Full gate: `pwsh scripts/check.ps1 -Full` `GREEN in 132.6s` (build 19.4s, tests (all) 112.3s, guard 0.9s),
  run after the warm-up fix below, because that is the gate CI was red on.
- 26 fast tests in `FloatingPointInTierLAnalyzerTests`, all under 100 ms: the message names the field, the
  tier's state and what to use instead; the same state written in `Fixed64` and `DMath.Scale` reports nothing;
  tier A reports nothing and no tier reports nothing; and one case per construct the repo or a mod would use —
  a field, a property with and without a body, a parameter, a return type, a local written `double` and a
  local written `var`, arithmetic, a literal, a cast, an implicit conversion at an argument, a member of
  another assembly (`double.Epsilon`), an array, a `List<double>` and a `double?`.
- The boundary, each a test of its own: `Fixed64`'s shape (an explicit conversion operator out to a `double`
  whose body divides by `(double)RawOne`) reports nothing; the same operator written `implicit` is reported;
  a conversion *in* from a `double` is reported at its parameter; `decimal` reports nothing; `Half` is
  reported; and a `switch` expression holding a `double` — a construct the rule does not classify — is
  reported naming it, rather than passing silently.
- Slow tests through a real build, `FloatingPointInTierLBuildTests`: a fixture tier L project with a `double`
  field and a multiplication fails with `ECON0100` and nothing else, naming the field; the same source in a
  tier A project builds clean, which is the tier scoping proven through the shared build settings rather than
  only in memory.
- `dotnet build Economicon.slnx`: `0 Warning(s) 0 Error(s)`. `Economicon.Core` is clean under the rule with
  `Fixed64`'s conversion to `double` for display untouched and no `#pragma`, `SuppressMessage`, `NoWarn`,
  lowered severity or new approved exception anywhere; `testmods/TestMod` is clean after the one-line change
  above.
- The owner's own check 2 (goal.md *How the owner will check it*), run here: a method holding
  `double x = 1.5;` and `(long)(amount * x)` added to `Economicon.Core`, then `dotnet build src/Economicon.Core`
  gives `error ECON0100: The local 'x' is a double, which tier L state must not be: a floating-point result is
  not the same on every machine. Use long for counts and money, Fixed64 for prices, rates and ratios, and
  DMath for the rest; a float or a double is allowed only in an explicit conversion operator to one, for
  display.` and a second `ECON0100` on the multiplication. The probe file was removed again.
- `../tradegame-game` with `EngineRoot` pointing at this worktree, `check.ps1 -Full`: `GREEN in 8.4s` (build
  6.5s, tests 1.8s, guard 0.1s), `git status --porcelain` empty in that repo afterwards. No project there sets
  a tier today, so the rule is carried into that build and reports nothing, which is what a game that has not
  written its simulation yet should see.
- `TestModBenchTests`, 13 tests, pass with the rewritten budget, so the mod's scenario still hands in the size
  and budget those tests read.
- Looked at through the CLI (visibility rule): `dotnet run --project src/Economicon.Cli -- info --json` gives
  `{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"econ","tier":null}]}`
  — `Economicon.Core` is the one tier L assembly in the engine, and it is the one this rule held to the
  boundary; `econ` has no tier and gets none of it.

**Notes for review, with their reasons.**
- `src/Economicon.Analyzers/FloatingPointInTierLAnalyzer.cs:44-45` (`ConfigureGeneratedCodeAnalysis`): the call
  `RS1025` requires of every analyzer, with the flags that ask for the opposite of switching analysis off —
  source a tool wrote is held to the rule too. Same reason as the async rule's (Q1, answered 2026-12-09); it
  is written in each rule's `Initialize` because `RS1025` and `RS1026` look for the calls there.

### Decision: what does the rule catch, and where is its boundary? (T2, 2026-12-09)
**Options for finding floating point:**
- **One top-down pass over each document, stopping at the outermost thing that is floating point** (chosen).
  A declaration is read from the type it writes (`var` included, which reads as the type it was inferred to
  be), an expression from the semantic model's type for it, and the pass does not descend into what it has
  already reported. Every construct is therefore covered by construction, including the ones the acceptance
  names — fields, properties, locals, parameters, return types, literals, arithmetic, conversions — and each
  place floating point *enters* the assembly is reported once: a read of something this assembly declared is
  not reported, because its declaration is.
- **Operation blocks and `IOperation`**, which the Roslyn docs recommend "for semantic analysis of executable
  code for improved performance". Rejected for this rule, not on performance but on coverage: a field's type,
  a property's type, a parameter and a return type are not in an operation block at all, so the rule would
  need symbol actions beside the operation actions, and the two then report the same mistake twice (the field
  *and* its initializer) with no ordering guarantee between them to dedupe by — the same document says
  "there are no ordering constraints for the invocations of any actions" and "invocations of actions of one
  kind may be interleaved with invocations of actions of another kind". One pass that owns the whole document
  can prune, and reports once.
- Measured cost of the chosen form: the fast gate is 7.7 s against T1's 8.0 s, so asking the semantic model
  for the type of each expression in `Economicon.Core` and TestMod costs nothing worth a number.

**Options for recognising the presentation boundary** (design section 5 allows floating point in tier L "only
in explicit conversion at the presentation boundary"), each judged against `src/Economicon.Core/Fixed64.Display.cs`:
- **The declaration: an explicit user-defined conversion operator whose target is a floating-point type, with
  its signature and its whole body allowed** (chosen). `Fixed64`'s is
  `public static explicit operator double(Fixed64 value) => value.Raw / (double)RawOne;` and passes with
  nothing added to it. The body does `double` *arithmetic* inside — a division, not a single cast — which is
  why the boundary has to be the member and not the expression. An `implicit` operator is not the boundary: it
  would let a `double` out wherever one is expected with nothing written at the call site to see. A conversion
  *in* from a `double` is not the boundary either: the presentation boundary is the way out.
- **The expression: allow a cast to a floating-point type wherever one is written.** Rejected on the code that
  exists: `Fixed64`'s conversion body would need `double` division allowed at any cast site, which is the
  arithmetic the rule exists to stop, and `(double)x` anywhere in tier L would then pass. The rule would be
  nearly empty.
- **A marker attribute on the member.** Rejected: a new public type (goal.md grants `PublicAPI.*.txt` for the
  log generator's attribute, not for an opt-out), and a member-by-member opt-out is a suppression by another
  name, which goal.md's *Done when* "Clean, without suppression" forbids.

**Which types count:** `float`, `double` and `System.Half` — the framework's IEEE-754 binary floating-point
types — wherever one is mentioned, including as an array's element, a pointer's target or a type argument, so
`double[]`, `List<double>` and `double?` are floating-point state. `Half` is in because it carries the same
hazard and leaving it out would be a hole the rule cannot see rather than a boundary it reports (questions.md,
A3). **`decimal` is not covered**, and this is the one place in the repo it matters:
`src/Economicon.Core/ChromeTrace.cs:54` scales a tick count with `decimal` on purpose, to divide exactly
without a float and without overflowing a `long` ("In decimal, so the product cannot overflow as it would in a
long ... and no float is involved"). `decimal` is base-10 and its arithmetic is specified by the language
rather than by the hardware's floating-point unit, design section 5 names `float`/`double` only, and a seventh
rule is outside this goal (goal.md *Out*, "Rules beyond the six").

**Where the boundary fails clearly** (workflow doc: handle what the repo uses, fail clearly on the rest): the
rule names the constructs above, and a floating-point value in any other construct is still `ECON0100`, with a
message naming the construct in the compiler's own words — "A double appears in a switch expression, a
construct this rule does not classify, which tier L code must not hold". Nothing holding floating point
passes silently.

**What changed in existing code and why:** `testmods/TestMod/PricingBenchmark.cs` wrote its maximum-tick
budget as `TimeSpan.FromMilliseconds(6.9)`, which binds to the overload taking a `double`. It is not state and
not simulation arithmetic, but it is a `double` literal in a tier L assembly, and allowing "constants used by
tooling" would be a hole with no edge to it. The allowed way exists and is exact:
`TimeSpan.FromMilliseconds(6, 900)` takes two `long`s and gives the same 69,000 ticks, so the budget is
unchanged and `TestModBenchTests` still passes.

**Sources:** `https://github.com/dotnet/roslyn/blob/main/docs/analyzers/Analyzer%20Actions%20Semantics.md`
(read this session) for "A semantic model action is invoked once per source document", for the recommendation
to use operation blocks for executable code, and for the ordering quotes above;
`https://learn.microsoft.com/en-us/dotnet/api/microsoft.codeanalysis.diagnostics.compilationstartanalysiscontext`
(read this session) for what a semantic model action is given;
`src/Economicon.Core/Fixed64.Display.cs`, `src/Economicon.Core/ChromeTrace.cs:20-55`,
`testmods/TestMod/PricingBenchmark.cs:30-33` and
`tests/Economicon.Quality.Tests/NoFloatingPointInFixedMathTests.cs` (the text-based ban this rule now
supersedes for tier L, read this session); the measurements above.

### Decision: how is a new rule's first run kept off the fast tests? (T2, 2026-12-09)
**What happened:** CI run `https://github.com/tgg12321/economicon/actions/runs/48255320934` was red on
`check (ubuntu-latest)` with `Over_AConstructTheRuleDoesNotClassify_IsReportedNamingTheConstruct: took 1.1s;
fast tests must take <= 1s`, inside `PublicApiGateTests`' nested gate in a repo copy on a loaded runner. This
is the same failure T1's warm-up decision was written for, returning because the warm-up ran one rule and the
new rule takes a path that one does not: `ECON0100` asks the semantic model for the type of each expression,
and binding a document's semantic model is about 400 ms the first time in a process.
**Options:**
- **Warm every rule, over a source written in the shapes the tests use** (chosen). Measured here, slowest fast
  test in the suite and the suite's own total: one rule warmed, a plain source — 247 ms, 814 ms; every rule
  warmed, a plain source — 113 ms, 405 ms; every rule warmed, a source holding a struct with a conversion
  operator, a property, a local, a cast, arithmetic, a `switch` expression and an `await` — **58 ms, 166 ms**.
  The compiler jits a binder the first time it meets each kind of construct, so a kind left out of the warm-up
  is paid by whichever test meets it first. The loaded runner that failed was about three times slower than
  this PC (16.5 s for the fast suite against 5 s here), which puts the slowest fast test near 170 ms there.
- **Find the rules by reflection** rather than listing them. Rejected, and not by preference: walking an
  assembly's types is unsafe under trimming and these settings hold every project to it
  (`IL2026`, `IL2067` on `Assembly.GetTypes()` and `Activator.CreateInstance`), and the only way past that
  would be a suppression, which goal.md forbids. The list is written out, and
  `AnalyzerReleases.Unshipped.md` — which the build already forces every rule into (RS2008) — now says in its
  header that a rule added there belongs in the warm-up too.
- **Mark the rule tests slow.** Rejected for T1's reason: the per-construct tests are what the TDD loop runs,
  and they are milliseconds each once the compiler is warm.
**Sources:** CI run `https://github.com/tgg12321/economicon/actions/runs/48255320934` (the failure);
`scripts/check.ps1:22` (`$FastTestLimitSeconds = 1.0`), read this session; the per-test TRX durations measured
this session, quoted above.
**Chosen:** warm every rule along the shapes the tests use. T3, T4 and T5 each add their rule to
`tests/Economicon.Analyzers.Tests/CompilerWarmUp.cs` as they land.

- CI on the goal branch after the fix, all four jobs green:
  `https://github.com/tgg12321/economicon/actions/runs/48256874023` (commit `9fcc789`, the branch's state at
  the end of this session): `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and
  `native-aot` all `success`. The run before the fix,
  `https://github.com/tgg12321/economicon/actions/runs/48256006072` (commit `e9d65bb`), was green too, which
  is what makes the 1.1 s a loaded-machine flake rather than a steady failure - and why the warm-up was
  widened rather than the test moved or the limit touched.

**Follow-ups noticed.**
- `System.Runtime.InteropServices.NFloat` is a floating-point type the rule does not name. Nothing in the repo
  or a game could reach it without interop, which tier L has no business doing, so it is a note rather than a
  hole to close here.
- `tests/Economicon.Quality.Tests/NoFloatingPointInFixedMathTests.cs` bans floating point in `Fixed64`, `DMath`
  and the money helpers by reading the text of those files, and says so itself: "The analyzers that will ban
  the rest in tier L are a later goal, so until then this test is the ban." `ECON0100` now bans it in all of
  tier L, through the compiler. The text test is narrower and still true, so it is left alone; whether it
  should go is a question for after the six rules land.
- A member whose own declared type is floating point may report more than once if its body also holds
  arithmetic in floating point. Each report is true and the fix removes all of them, so this is deliberate,
  not a defect.
