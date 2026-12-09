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

## 2026-12-09: T3 — the `GetHashCode()` rule and the culture-dependent text rule

**What changed.** Two call-site rules, both in tier L and tier A, both built on the compiler's operation
actions rather than a syntax walk: `ECON0104` (`src/Economicon.Analyzers/HashCodeInSimLogicAnalyzer.cs`, with
`HashCodeCall.cs` for what one call means) reports a hash code the simulation cannot rely on, and `ECON0105`
(`CultureDependentTextAnalyzer.cs`, with `CultureDependentCall.cs` and `CultureTypes.cs`) reports parsing,
formatting and comparing text that the machine's language or the OS's Unicode library would decide. One
existing engine line had to change to pass `ECON0105`, and nothing was suppressed.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 9.9s` (build 2.9s, fast tests 5.8s, guard scan 1.1s)
  against T2's `GREEN in 7.5s`. 86 fast tests in `Economicon.Analyzers.Tests`, 959 ms in total, slowest test
  99 ms (`Over_AHashOfTheBitsAValueHolds_IsNotReported`), so the gate's one-second limit keeps its margin on a
  machine three times slower than this one, which is what CI's loaded runners measure as (T2's record).
- `ECON0104`, 14 fast tests (`HashCodeInSimLogicAnalyzerTests`): a string's hash and an object's hash reported
  in tier L and tier A and not in a project with no tier; the hash of the one integer a value is made of
  (`Fixed64`, `EntityId`) and a hash folded from a value's own bits (`NamespacedId`) reported nothing; a
  `record struct` holding a string reported nothing (`ZoneRecord`'s shape: the compiler writes a record's
  `Equals`, `GetHashCode` and `ToString` itself rather than into a source document, so no rule of ours can see
  them); `HashCode.Combine`, a comparer asked for a string's hash, and the method handed on as a delegate all
  reported; `TimeSpan` reported by name as the boundary case.
- `ECON0105`, 33 fast tests (`CultureDependentTextAnalyzerTests`): a number written or read without a culture,
  text searched or ordered by a language's rules, `ToLower`/`ToUpper`, a culture or comparison that is not the
  invariant or ordinal one, a comparer that is not ordinal, and an interpolated string hole holding a number
  are reported; `FormattableString.Invariant`, `string.Create(CultureInfo.InvariantCulture, ...)`,
  `ToString(format, CultureInfo.InvariantCulture)`, `TryParse(..., CultureInfo.InvariantCulture, ...)`,
  `StringComparison.Ordinal`, `string.CompareOrdinal`, `IndexOf(char)`, `ToLowerInvariant`, an enum's and an
  exception's `ToString`, and an interpolated string holding only text, a character, an enum member or a type
  with its own `ToString` report nothing.
- Slow tier, through the shared build settings: `HashCodeInSimLogicBuildTests` builds a tier L fixture that
  hashes a string and the build fails with `ECON0104` naming it; `CultureDependentTextBuildTests` builds one
  that writes a number and searches for a substring and the build fails with `ECON0105` naming both calls.
  Both assert the ID is among the build's errors rather than the only one: the repo's existing `MA0021` and
  its format-provider rule fire on the same source, and `MA0021`'s own advice — hash through an explicit
  `StringComparer` — is itself reported by `ECON0104`, which is the point of having the rule.
- `dotnet build Economicon.slnx`: `0 Warning(s) 0 Error(s)`. `Economicon.Core` and `testmods/TestMod` are
  clean under both rules with no `#pragma`, `SuppressMessage`, `NoWarn`, lowered severity or new approved
  exception anywhere.
- Looked at in a real build rather than only in tests (the owner's check 2, with both of this task's rules):
  a probe file in `Economicon.Core` holding `good.GetHashCode()`, `$"{amount} at {amount.ToString()}"` and
  `text.StartsWith("base")`, then `dotnet build src/Economicon.Core`, gives four errors —
  `error ECON0104: The hash code of a string is taken, which tier L simulation logic must not do: a hash code
  is the same only inside one process. Compare the values themselves, or key by a stable ID.`,
  `error ECON0105: 'long.ToString()' is called without a culture`,
  `error ECON0105: 'string.StartsWith(string)' compares text by a language's rules` and
  `error ECON0105: The hole 'amount' of an interpolated string formats a long without a culture`, each with
  the invariant form to use. The probe file was removed again.
- Looked at through the CLI (visibility rule): `dotnet run --project src/Economicon.Cli -- info --json` gives
  `{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"econ","tier":null}]}`
  — the one tier L assembly in the engine is the one both rules were held against, and `econ`, with no tier,
  gets neither.

**Notes for review, with their reasons.**
- `src/Economicon.Analyzers/HashCodeInSimLogicAnalyzer.cs:50-51` and
  `src/Economicon.Analyzers/CultureDependentTextAnalyzer.cs:53-54` (`ConfigureGeneratedCodeAnalysis`): the call
  `RS1025` requires of every analyzer, with the flags that ask for the opposite of switching analysis off —
  source a tool wrote is held to the rule too. Same reason as the async and floating-point rules' (Q1,
  answered 2026-12-09); it is written in each rule's `Initialize` because `RS1025` and `RS1026` look for the
  calls there.

### Decision: what does the `GetHashCode()` rule catch, and where is its boundary? (T3, 2026-12-09)
**The hazard, from the framework's own documentation** (all read this session): `String.GetHashCode` —
"Hash codes for identical strings can differ across .NET implementations, across .NET versions, and across
.NET platforms ... This implies that two subsequent runs of the same program may return different hash codes";
`Object.GetHashCode` — "You should never persist or use a hash code outside the application domain in which it
was created" and "a different hash code can be returned if the application is run again"; `ValueType.GetHashCode`
— "One or more fields of the derived type is used to calculate the return value", with no promise of which;
`System.HashCode` — "HashCode uses a statically initialized random seed ..., meaning that the hash codes are
only deterministic within the scope of an operating system process". `Int64.GetHashCode` carries no such
remark and no description at all.
**Options for what is allowed:**
- **The hash of an integral type, a character, a `bool` or an enum member, and nothing else** (chosen). These
  are the only hashes the simulation can rely on, and they are what the repo's own overrides take:
  `src/Economicon.Core/Fixed64.cs:42` hashes its `long` raw value and `src/Economicon.Core/EntityId.cs:72` its
  `ulong` bits, both clean with nothing added. `nint`/`nuint` are deliberately not on the list: their width,
  and so their hash, differs between a 32-bit and a 64-bit machine. Every other receiver is reported by name,
  including a type whose hash may well be stable (`TimeSpan`): the framework does not say so, and a rule that
  guesses on the reader's behalf is worse than one that asks for a stable ID.
- **Only `string` and reference types**, the design's exact words. Rejected: `ValueType.GetHashCode` is
  documented as using "one or more fields", which for a struct holding a string is that string's hash, so a
  struct would be a hole the rule cannot see rather than a boundary it reports (the same argument A3 made for
  `Half`).
- **Every `GetHashCode` call, with the override's own body exempt.** Rejected: the body is exactly where the
  hazard lives (`_text.GetHashCode()` inside an override is the mistake `NamespacedId` was written to avoid),
  and `Fixed64`'s override needs no exemption to pass.
**What else is caught, for the same reason and in the same two lines:** every member of `System.HashCode`
(its seed), a comparer asked for a value's hash (`StringComparer.Ordinal.GetHashCode(text)` — which is what
the repo's existing `MA0021` tells an author to write, and it carries the same per-process seed), and
`GetHashCode` handed on as a delegate rather than called. A record's generated members are not source and are
invisible to any rule here, which a test pins (`ZoneRecord`'s shape).
**Sources:** `https://learn.microsoft.com/en-us/dotnet/api/system.string.gethashcode`,
`https://learn.microsoft.com/en-us/dotnet/api/system.object.gethashcode`,
`https://learn.microsoft.com/en-us/dotnet/api/system.valuetype.gethashcode`,
`https://learn.microsoft.com/en-us/dotnet/api/system.int64.gethashcode`,
`https://learn.microsoft.com/en-us/dotnet/api/system.hashcode` (all read this session);
`src/Economicon.Core/Fixed64.cs:42`, `src/Economicon.Core/EntityId.cs:72`,
`src/Economicon.Core/NamespacedId.cs:80`, `src/Economicon.Core/ZoneRecord.cs` (read this session).

### Decision: what does the culture rule catch, and where is its boundary? (T3, 2026-12-09)
**Options for recognising culture-dependent parsing and formatting:**
- **The overload mechanism Microsoft's own rules use** (chosen for formatting and parsing): CA1305 reports
  "a call ... to a method that has an overload that accepts a System.IFormatProvider argument, and that
  overload isn't called", and CA1304 the same for `CultureInfo`. A `CultureInfo` *is* an `IFormatProvider`, so
  one test covers both, and `ToLower()`/`ToUpper()` fall out of it without being named (their
  `CultureInfo`-taking overloads exist), as CA1311 asks separately. It needs no list of formatting methods to
  keep up to date: a method whose own overload set offers a culture is culture-dependent by construction.
  Overloads the framework marked `[Obsolete]` are skipped, which is what keeps an enum's `ToString()` clean —
  its culture-taking overloads are obsolete because the culture is ignored — and the types whose `ToString`
  ignores the culture it is handed (`bool`, `char`, `Guid`, an enum member) are excluded, the same list CA1305
  excludes.
- **A named list of the culture-sensitive framework calls.** Rejected: it would have to name `ToString`,
  `Parse`, `TryParse`, `TryFormat`, `Format`, `ToLower`, `ToUpper` and every type they are on, and a mod can
  call a culture-sensitive method the list has never heard of.
**Options for text comparison**, where the overload mechanism alone is wrong:
- **Only the `string` members that ask a language when no `StringComparison` is passed** (chosen):
  `Compare`, `CompareTo`, `IndexOf`, `LastIndexOf`, `StartsWith`, `EndsWith`, and of those four searches only
  the overloads that take a string. "Best practices for comparing strings in .NET" is the source for which
  default is which: "Some overloads with default parameters (those that search for a Char in the string
  instance) perform an ordinal comparison, whereas others (those that search for a string in the string
  instance) are culture-sensitive", and `Equals` and `==` are ordinal — "Ordinal semantics are the default for
  String.Equals overloads that don't include a StringComparison argument (including the equality operator)".
  So `text.IndexOf(':')` in `src/Economicon.Core/NamespacedId.cs:43` passes untouched, and
  `text.IndexOf(ReuseMark, mark + 1)` in `src/Economicon.Core/EntityId.cs:49` passes too — `ReuseMark` is a
  `char` (`EntityId.cs:17`), so that overload is ordinal, where the same call on a string would not be.
- **CA1307's mechanism: any call that could have passed a `StringComparison`.** Rejected on correctness. Its
  own page admits it "can be potentially noisy for methods that use the Ordinal string comparison by default",
  and it reports `str.IndexOf(ch)`; as an *error* whose message says the result differs between machines, that
  would be false. `Contains`, `Replace`, `Split` and `Equals` would be reported for nothing.
**What counts as the culture to use:** `CultureInfo.InvariantCulture` for formatting and parsing, and
`StringComparison.Ordinal` or `OrdinalIgnoreCase` for comparison. `StringComparison.InvariantCulture` is
reported with the rest: it still asks for a linguistic order, which comes from the OS's Unicode library, and
the same page says "Don't use string operations based on StringComparison.InvariantCulture in most cases".
Any other static member of `CultureInfo`, `StringComparison` or `StringComparer`, and a `CultureInfo` made at
the call site, is reported as the culture choice it is; an instance member of a culture
(`CultureInfo.InvariantCulture.NumberFormat`) is not a choice and is not reported.
**Interpolated strings are in, and this is the part no CA rule covers.** `$"{amount} coins"` writes the number
with the machine's language, and CA1305 does not see it (its own example of the fix is
`string.Create(CultureInfo.InvariantCulture, $"...")`, and its violation is `string.Format`). Leaving it out
would leave the most common way a number becomes text in this engine unchecked. A hole is reported when a
culture decides how its value is written — the type implements `IFormattable` and is not one of the four that
ignore it — unless the whole interpolated string is handed a culture, which `FormattableString.Invariant` and
`string.Create(CultureInfo.InvariantCulture, $"...")` both do. This is the engine's own existing convention:
`EntityId.ToString`, `NamespacedId`'s validation messages, `EntityIdAllocator`'s and `Fixed64`'s overflow
messages all already wrap their interpolations invariantly.
**What changed in existing code and why:** exactly one line.
`src/Economicon.Core/JsonLinesLog.cs:66` built its "has {holes} holes and was given {values.Length} values"
message with a plain interpolated string, the only numeric interpolation in tier L that was not already
wrapped; it is now `FormattableString.Invariant(...)` like its neighbours. Nothing else in `Economicon.Core`
or `testmods/TestMod` had to change.
**Where the boundary ends** (workflow doc: handle what the repo uses, fail clearly on the rest): the rule
reports a call whose own overload set offers a culture, the named linguistic `string` members, a culture or
comparison value chosen at the call site, and an interpolated hole a culture formats. A game's own helper that
reads the machine's language inside itself is past that edge — the call into it names no culture and offers no
overload that does — and is review's business, as design section 5 always said. Nothing the rule recognises
passes silently.
**Sources:** `https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca1305`,
`.../ca1304`, `.../ca1307`, `.../ca1310`, `.../ca1311` and
`https://learn.microsoft.com/en-us/dotnet/standard/base-types/best-practices-strings` (all read this session);
`src/Economicon.Core/EntityId.cs:17,47-66`, `src/Economicon.Core/NamespacedId.cs:43,67,76,132-167`,
`src/Economicon.Core/JsonLinesLog.cs:53,66-75`, `src/Economicon.Core/Fixed64.Display.cs:25-35`,
`src/Economicon.Core/LineBuffer.cs:46`, `src/Economicon.Core/MetricSampler.cs:155`,
`testmods/TestMod/SamplingBenchmark.cs:54-59`, `quality/Economicon.props:11`
(`InvariantGlobalization`, which changes what the engine does at run time and not what a mod's source may
hold) and `tests/Economicon.Quality.Tests/CultureSensitiveTextUse.cs` (the text-based check these rules now
supersede for tier assemblies), all read this session.

### Decision: operation actions for a call-site rule, against T2's one pass per document (T3, 2026-12-09)
**Options:**
- **`RegisterOperationAction` for the kinds a culture or a hash can reach** (chosen): an invocation, an object
  creation, a field or property read, an interpolated string, and a method reference. Both rules are about
  what a *call* does, which is executable code, and the Roslyn documentation recommends operation blocks
  "for semantic analysis of executable code for improved performance". The objection that made T2 choose one
  top-down pass does not apply here: these rules never ask what a declaration's type is, so there is no second
  action kind to interleave with and nothing to report twice.
- **One semantic-model pass per document**, as `ECON0100` does. Rejected: it would have to find calls by
  syntax kind and then ask the model for each symbol itself, which is what the operation tree already is.
**Measured cost:** the fast gate is 9.9 s with four rules against 7.5 s with two, and `dotnet build
Economicon.slnx` stays at seconds; the fast test suite's slowest test is 99 ms. Seconds of build time are not
worth a decision (workflow doc), so no further tuning was done.
**Sources:** `https://github.com/dotnet/roslyn/blob/main/docs/analyzers/Analyzer%20Actions%20Semantics.md`
(read this session, for the recommendation and for the ordering of action kinds); the measurements above.

- CI on the goal branch at the end of this session, all four jobs green:
  `https://github.com/tgg12321/economicon/actions/runs/48261504205` (commit `87ddd12`):
  `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` all `success`,
  so both rules load into the compiler on all three OSes and the native build still passes. The run on the
  `ECON0104` commit, `https://github.com/tgg12321/economicon/actions/runs/48259735360` (`e010b96`), was green
  too.

**Follow-ups noticed.**
- `tests/Economicon.Quality.Tests/CultureSensitiveTextUse.cs` bans culture-sensitive calls in named files by
  reading their text. `ECON0105` now bans them through the compiler in every tier assembly, by what the call
  means rather than by how it is spelled. The text check is narrower and still true, so it is left alone;
  whether it should go is the same question T2 left for `NoFloatingPointInFixedMathTests`, to be answered once
  all six rules land.
- `ECON0105` reports a hole of an interpolated string that is only ever logged, which is why
  `JsonLinesLog.cs:66` changed rather than passing by a boundary. If a future goal wants plain interpolation
  back for human-facing text, the boundary to add is a kind of *destination*, not a kind of value, and that is
  a bigger design than this goal's.
- A game's own helper that takes no culture and reads the machine's language inside itself is outside both
  rules, as it is outside CA1304 and CA1305. Nothing in the engine does this; it stays review's business.

## 2026-12-09: T4 — the unordered-enumeration rule for `Dictionary` and `HashSet`

**What changed.** `ECON0101` (`src/Economicon.Analyzers/UnorderedEnumerationAnalyzer.cs`, with
`UnorderedEnumeration.cs` for what one operation means and `UnorderedCollections.cs` for which collection
families promise no order) reports simulation code that walks through a hash-keyed collection, in tier L and
tier A alike. Nothing in `Economicon.Core` or `testmods/TestMod` had to change: neither holds a `Dictionary`
or a `HashSet` at all, which is the design's own state model (section 4.3, entity tables "iterated in stable
entity ID order").

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 8.7s` (build 2.0s, fast tests 5.6s, guard scan 1.1s)
  against T3's `GREEN in 9.9s`; the rule costs the gate nothing a run-to-run difference does not cover. 162
  fast tests in `Economicon.Analyzers.Tests`, 367 ms in total, slowest test 113 ms
  (`Over_ADictionaryHandedToLinq_NamesTheMethodThatEnumeratesIt`), so the gate's one-second limit keeps its
  margin on a machine three times slower than this one.
- `ECON0101`, 79 fast tests (`UnorderedEnumerationAnalyzerTests`), each form reported in tier L and tier A and
  none of them in a project with no tier: `foreach` over a dictionary, over its `Keys`, over its `Values`,
  over the key view held in a variable of its own, over a set, over a concurrent dictionary's keys, over a
  dictionary held in `var`, over one a method returned, over an `IReadOnlyDictionary` parameter, over a type
  derived from `Dictionary`, over an immutable dictionary and over a frozen set; LINQ over a dictionary and
  LINQ ordering a set; a set handed to `new List<long>(...)`; a set spread into an array; an enumerator taken
  by hand; a concurrent dictionary copied by its own `ToArray`; a set returned as a sequence and a set kept in
  a sequence-typed local. Reported nothing: a lookup by key with `ContainsKey`, `TryGetValue`, the indexer and
  `Count`; the allowed way of producing the same result (a `foreach` over an array of stable IDs with a lookup
  per ID); `SortedDictionary` and its `Keys`; `SortedSet`; `List` and an array; and filling and emptying a
  dictionary with `Add`, `Remove` and `Clear`.
- Slow tier, through the shared build settings (`UnorderedEnumerationBuildTests`): a tier L fixture that sums
  a dictionary and hands its keys to `Select` fails with `ECON0101` naming both forms, and the same source in
  a project with no tier builds clean (exit 0).
- `dotnet build Economicon.slnx`: `0 Warning(s) 0 Error(s)`, with no `#pragma`, `SuppressMessage`, `NoWarn`,
  lowered severity or new approved exception anywhere.
- Looked at in a real build rather than only in tests (the owner's check 2, with this task's rule): a probe
  file in `Economicon.Core` with a dictionary `foreach`, a `HashSet` assigned to an `IEnumerable<long>` local
  and `holdings.Keys.Select(...)`, then `dotnet build src/Economicon.Core`, gives three errors —
  `error ECON0101: A Dictionary<long, long> is enumerated, which tier L simulation code must not do: the
  order a hash table hands its items back in is unspecified and can differ between runs and machines. Iterate
  an array, sorted keys or stable IDs.`,
  `error ECON0101: A HashSet<long> is handed on as IEnumerable<long> to be enumerated, ...` and
  `error ECON0101: The Keys collection of a Dictionary<long, long> is handed to 'Select' to be enumerated,
  ...`, each pointing at the collection rather than at the statement. The probe file was removed again.

**Notes for review, with their reasons.**
- `src/Economicon.Analyzers/UnorderedEnumerationAnalyzer.cs:58-59`
  (`ConfigureGeneratedCodeAnalysis`): the call `RS1025` requires of every analyzer, with the flags that ask
  for the opposite of switching analysis off — source a tool wrote is held to the rule too. Same reason as the
  other four rules' (Q1, answered 2026-12-09); it is written in each rule's `Initialize` because `RS1025` and
  `RS1026` look for the calls there.

### Decision: what counts as enumeration of `Dictionary`/`HashSet`, and where is the boundary? (T4, 2026-12-09)
**Which collections the rule covers.** The question is which families promise no order, and the framework's
own words decide it (all read this session): `Dictionary<TKey,TValue>` — "The order in which the items are
returned is undefined"; `Dictionary<TKey,TValue>.Keys` — "The order of the keys in the
`Dictionary<TKey,TValue>.KeyCollection` is unspecified"; `HashSet<T>` — a set "whose elements are in no
particular order", and "is not sorted"; `ImmutableDictionary<TKey,TValue>` — "an immutable, **unordered**
collection of keys and values". `ConcurrentDictionary`, `FrozenDictionary` and `FrozenSet` say nothing at all
about order, which is the same promise as saying it is undefined, so they are in. Against that,
`SortedDictionary` is "sorted on the key" and `SortedSet` is "maintained in sorted order", so both are out:
their order is a function of the keys and a comparer, which is what the rule asks for in the first place.
`Hashtable` and the non-generic `IDictionary` are in by the same argument as `Dictionary`.
**Why the hazard is real and not only formal** (what the rule's message claims): a string-keyed `Dictionary`
starts with a non-randomized comparer and switches to the framework's randomized one when its buckets become
unbalanced — in `Dictionary.cs`, "We use a non-randomized comparer for improved perf, falling back to a
randomized comparer if the hash buckets become unbalanced", and
`if (!typeof(TKey).IsValueType && collisionCount > HashHelpers.HashCollisionThreshold && comparer is
NonRandomizedStringEqualityComparer)` then `Resize(entries.Length, true)` — and that randomized hash is
seeded once per process from random bytes: `public static ulong DefaultSeed { get; } = GenerateSeed();`, which
calls `Interop.GetRandomBytes`. So the same keys can be bucketed differently in two runs of the same build on
the same PC, which is exactly what a lockstep tick must not depend on.
**The generic interfaces are in, the sorted concrete types are out, and the two do not collide** because the
rule classifies the static type an expression *has*, not every interface it implements: `IDictionary<,>`,
`IReadOnlyDictionary<,>`, `ISet<>` and `IReadOnlySet<>` promise no order to whoever holds one, so enumerating
through them is reported; a `SortedDictionary` enumerated as itself is not, because its own type is not in the
list. A type derived from one of the families, and a view or enumerator nested in one
(`Dictionary.KeyCollection`), count as the family they belong to, which is what makes `holdings.Keys` held in
a variable of its own still a finding.
**Which forms count as enumeration.** Four, chosen because they are the four ways the order can reach the
program at all:
- a `foreach` over the collection (`IForEachLoopOperation.Collection`);
- the collection handed to a call that walks it for the caller — any argument whose parameter is a plain
  sequence (`IEnumerable`, `IEnumerable<T>`, `ICollection`, `ICollection<T>`, `IReadOnlyCollection<T>`). This
  is every LINQ operator, `new List<long>(set)` and `string.Join(",", dict.Values)` in one rule, with no list
  of method names to keep up to date;
- a spread into a collection expression (`[.. set]`);
- the collection handed on *as* a plain sequence — returned, assigned, or stored in a variable or field of a
  sequence type — because its reader cannot then see that it is walking a hash table, and the `foreach` there
  is past the rule's sight. The target type comes from the semantic model's converted type, since the compiler
  elides the conversion node for an implicit reference conversion in those positions (measured this session
  with an operation-tree probe over fifteen forms).
  Beside them, a call *on* the collection that hands its order out is reported too: `GetEnumerator()` asked
  for by hand, and a member that copies the collection into a sequence of its own in whatever order it walks
  (`ConcurrentDictionary.ToArray()`).
**What stays allowed, and what the allowed way looks like:** a lookup by key (the indexer, `TryGetValue`,
`ContainsKey`, `Contains`), `Count`, and adding, removing and clearing — none of them depends on the order.
The allowed way of producing the same result is design section 4.3's own: keep the stable IDs in an array (or
a sorted collection) and look each one up, which the tests pin as reporting nothing.
**Where the boundary ends** (workflow doc: handle what the repo uses, fail clearly on the rest). The rule is
deliberately strict in two places rather than reasoning about whether a particular caller's result depends on
the order, because that reasoning is exactly what a build check cannot do:
- an order-independent aggregate is reported too (`dict.Count()`, `set.Sum()`), and the allowed form is the
  `Count` property or an ordered source. In tier A a `Sum()` of floating-point values genuinely depends on the
  order, so a rule that waved aggregates through would be wrong there;
- a set operation that takes a sequence (`set.UnionWith(other)`) is reported when `other` is unordered,
  although the resulting set is the same whatever the order; the allowed form is to pass an array.
Past the edge: a collection handed on as an interface of a game's own (`IHoldings`), and a helper that
enumerates inside itself — the call site names no sequence and offers no overload that does, so neither is
visible to any build check, and both stay review's business, as design section 5 always said. `CopyTo` into an
array is also not an enumeration by this rule; a copy that is then sorted is the allowed route, and one left
unsorted is only a finding where the array is read, which is not a form the rule can see.
**Sources:** `https://learn.microsoft.com/en-us/dotnet/api/system.collections.generic.dictionary-2`,
`.../system.collections.generic.dictionary-2.keys`, `.../system.collections.generic.hashset-1`,
`.../system.collections.concurrent.concurrentdictionary-2`,
`.../system.collections.generic.sorteddictionary-2`, `.../system.collections.generic.sortedset-1`,
`.../system.collections.immutable.immutabledictionary-2`, `.../system.collections.frozen.frozendictionary-2`,
`.../system.collections.frozen.frozenset-1`,
`https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Collections/Generic/Dictionary.cs`
and `.../System/Marvin.cs` (all read this session); `docs/design/2026-12-04-engine-design.md:164,247`;
the operation-tree probe run in this session over `foreach`, `Keys`, LINQ, `OrderBy`, `new List<T>(set)`,
a sequence-typed return, a spread, an interface parameter, a method return, a concurrent dictionary, a lookup,
a sorted dictionary and `Keys.ToArray()`, whose output decided the four forms above and showed which positions
carry a conversion node (the extension-method receiver) and which do not (a constructor argument, a return).

### Decision: one rule over nine operation kinds, against a syntax walk (T4, 2026-12-09)
**Options:**
- **`RegisterOperationAction` over the nine kinds that can carry a collection into an enumeration**
  (chosen): `Loop`, `Spread`, `Invocation`, `ObjectCreation`, `Return`, `SimpleAssignment`,
  `VariableDeclarator`, `FieldInitializer` and `PropertyInitializer`. Each kind already carries the target
  type beside the expression, which is the whole question this rule asks, and the semantic model is only
  needed for the converted type of a handoff. It is the same shape T3's two call-site rules took.
- **A `foreach`-only syntax rule**, as the design's words alone would suggest. Rejected: every other form
  above would pass silently, and `set.Select(...)`, `[.. set]` and a sequence-typed return are not exotic —
  they are how the same loop is written in modern C#.
**Measured cost:** the fast gate is 8.7 s with five rules, against 9.9 s with four and 7.5 s with two; the
difference is run-to-run noise on a machine the owner also games on. `dotnet build Economicon.slnx` stays at
seconds. Seconds of build time are not worth a decision (workflow doc), so no further tuning was done.
**Sources:** `https://github.com/dotnet/roslyn/blob/main/docs/analyzers/Analyzer%20Actions%20Semantics.md`
(read in this goal's T3 session, for the recommendation to use operation actions for executable code); the
measurements above.

**Follow-ups noticed.**
- `.claude/rules/determinism.md` names `ConcurrentDictionary` beside `Dictionary` and `HashSet`, and the
  design's section 5 list does not. `ECON0101` covers it, with the immutable and frozen families too; the rule
  file is the owner's to edit (goal.md *Out*), and this is one line for the follow-up list at finish.
- The rule reports an order-independent aggregate and a set operation (above). If a later goal finds a real
  case, the narrower boundary to add is a list of members whose result cannot depend on the order, not a
  loosening of the forms.

- CI on the goal branch for this task's rule, all four jobs green:
  `https://github.com/tgg12321/economicon/actions/runs/48266039626` (commit `27c116c`):
  `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` all `success`,
  so the rule loads into the compiler on all three OSes, the full gate passes there — no existing slow test
  broke under the new build error — and the native build still passes.

## 2026-12-09: T5 — the mutable-statics rule, and one build that shows all six IDs

**What changed.** `ECON0102` (`src/Economicon.Analyzers/MutableStaticStateAnalyzer.cs`, with
`UnchangeableTypes.cs` for whether a value of a type can still change after it is created) reports simulation
code that keeps state in a static, in tier L and tier A alike. Five static lookup tables in
`Economicon.Core`'s `DMath` became `ImmutableArray<ulong>`/`ImmutableArray<long>` rather than passing by a
boundary (the decision record below says why); nothing else in `Economicon.Core`, `Economicon.Sim` or
`testmods/TestMod` had to change. `main` was merged in first (its new empty `Economicon.Sim`, tier L, builds
clean under all six rules), which the task's own notes asked for.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 20.3s` (build 12.8s, fast tests 6.2s, guard scan 1.2s)
  and `GREEN in 8.5s` on a warm build, against T4's `GREEN in 8.7s`: the sixth rule costs the gate nothing a
  run-to-run difference does not cover. 198 fast tests in `Economicon.Analyzers.Tests`, under 400 ms in total.
- `ECON0102`, 33 fast tests (`MutableStaticStateAnalyzerTests`), each form reported in tier L and tier A and
  none of them in a project with no tier: a static field that can be reassigned, a `[ThreadStatic]` field, a
  static `Dictionary`, a static array, a static property with a setter, a static get-only property over a
  `Dictionary`, a static event, and an `ImmutableArray` of dictionaries, whose elements can change under the
  promise the collection makes about itself. Reported nothing: a `const` number and a `const` string, a
  `static readonly` of a readonly struct, the same table as an `ImmutableArray` of numbers, a
  `SearchValues<char>`, a computed static property, a get-only static property over a readonly struct, a
  `static readonly` delegate, and a `static abstract` property of an interface.
- Slow tier, through the shared build settings (`EveryDeterminismRuleBuildTests`, 2 tests, 4 s): one tier L
  fixture that breaks all six rules fails with all six IDs in its build output, and the same source in a
  project with no tier builds clean (exit 0). This is also `ECON0102`'s own real-build proof, which is what
  goal.md's *Done when* item 2 allows ("one project may break all six").
- `dotnet build Economicon.slnx`: `0 Warning(s) 0 Error(s)`, Debug and Release, with no `#pragma`,
  `SuppressMessage`, `NoWarn`, lowered severity or new approved exception anywhere.
- Looked at in a real build rather than only in tests (the owner's check 2, with this task's rule): a probe
  file in `Economicon.Core` holding one of each form, then `dotnet build src/Economicon.Core`, gives six
  errors, each pointing at the name rather than at the statement —
  `error ECON0102: '_settled' is a static field that can be reassigned, which a tier L simulation assembly
  must not have: a static is shared by every world in the process and outlives a run, so what a tick computes
  can depend on what ran before it. State belongs to a world: hold it there and pass it in. A table that
  never changes can be a const, a readonly field of a value type, or an immutable collection such as
  ImmutableArray or FrozenDictionary.`, and the same for `'_perThread' is a [ThreadStatic] field` (whose
  message ends "Scratch space a thread needs is handed to the work as an argument."),
  `'Cache' is a static field of Dictionary<long, long>, which can change after it is created`,
  `'Table' is a static field of long[], whose elements can be changed through it`,
  `'Tally' is a static property with a setter` and `'Settling' is a static event` (whose message ends
  "Systems hear what happened through the world, not through a static subscriber list."). The probe file was
  removed again.
- `econ bench engine` in Release on the owner's PC (AMD Ryzen 9 9950X3D, 16 logical processors allowed,
  mask 0xFFFF0000), after the table change, no baseline re-recorded: exit 0, `5 scenarios: 5 passed, 0 failed`,
  `engine:dmath` median 4,351,300 ns, 99th percentile 4,426,800 ns, maximum 4,428,400 ns, 0 hitches, 0 bytes,
  against its budget of 6.9 ms / 6.9 ms / 13.8 ms. That median is +2.7 % on the stored baseline while
  `engine:fixed-math`, which this task did not touch, is +3.5 % on its own in the same run, so the tables cost
  nothing the machine's own drift does not: the two tables `Exp` reads and the three `Log` reads are indexed
  exactly as before, one reference behind an `ImmutableArray`'s indexer. Two earlier runs in the same session
  failed on a maximum (`engine:diag-load` 4.9 ms once, `engine:dmath` 21.3 ms once, each with the median
  within 5 % of its baseline) while Steam, Chrome and a QEMU virtual machine were running; a different
  scenario each time, and both medians unmoved, so those are the owner's PC under load, not this change.
  Worth knowing for T7, whose `diag-load` number has to be taken on a quiet machine (it was 59,400 ns in the
  clean run, the baseline to the hundred nanoseconds).

**Notes for review, with their reasons.**
- `src/Economicon.Analyzers/MutableStaticStateAnalyzer.cs:60-61` (`ConfigureGeneratedCodeAnalysis`): the call
  `RS1025` requires of every analyzer, with the flags that ask for the opposite of switching analysis off —
  source a tool wrote is held to the rule too, which is exactly what made the logging package's own generated
  static a finding to decide (below). Same reason as the other five rules' (Q1, answered 2026-12-09).

### Decision: what counts as mutable static state, and where is the boundary? (T5, 2026-12-09)
**What the rule reports**, each form chosen because it is a way a run's later answer can depend on an earlier
one:
- a **static field that is not `readonly`** and not `const`: it can be assigned at any time from anywhere in
  the assembly;
- a **`[ThreadStatic]` field**, whatever its type: "A static field marked with ThreadStaticAttribute is not
  shared between threads. Each executing thread has a separate instance of the field", so the answer depends
  on which thread did the work — and, as the same page warns, an initializer on one "occurs only once, when
  the class constructor executes, and therefore affects only one thread";
- a **`static readonly` field whose type can still change** after it is created, which is the subtle one.
  `readonly` fixes the reference and nothing more: "the modifier doesn't prevent the instance data of the
  field from being modified through the read-only field", while "a field that is a `readonly` value type is
  immutable" because a value type carries its data itself (C# reference, `readonly`). So a struct is judged by
  the fields it carries, recursively — `Fixed64` (a `long`), `NamespacedId` (strings), `TickBudget`
  (`TimeSpan`s) all pass, a struct holding an array does not — and a class only by what its own documentation
  promises;
- a **static property with a setter**, and a **get-only static property the compiler gives a field of its
  own**, judged by its type exactly as a field is. A property that computes its answer (`=> default`, or an
  accessor with a body) holds nothing and is not reported;
- a **static event**: its subscriber list is replaced every time something subscribes. A field-like event's
  backing field is implicit, so it is reported at the declaration rather than through the field rule.
**What stays allowed:** `const`; a `static readonly` of a primitive, a string or an enum; a `static readonly`
of a struct whose fields are themselves unchangeable; the immutable and frozen collection families
(`ImmutableArray<T>` "can't be changed once it's created", the frozen collections are "immutable, read-only");
`SearchValues<T>` ("an immutable, read-only set of values"), which is what `LineBuffer` and `LogTemplate`
already hold; and a **delegate**, because combining delegates returns "a new delegate with an invocation list
that concatenates the invocation lists" (`Delegate.Combine`) rather than changing either — which is what the
logging package's own generator writes into every assembly that declares a `[LoggerMessage]` method, including
`testmods/TestMod`. A class the rule cannot take as unchangeable is reported, not waved through: a build check
cannot see inside a class another assembly compiled, and only the type's own documented promise can stand in
for that. The namespace families count for their top-level types only, so `ImmutableDictionary.Builder`, which
exists to be changed, is still a finding.
**Where the boundary ends** (workflow doc: handle what the repo uses, fail clearly on the rest):
- a `static readonly` of a class the rule has no promise for is a finding with the type named, which is the
  clear failure rather than a silent pass. A game that wants one has to make it a value, an immutable
  collection, or world state;
- a delegate that closes over something mutable (`static readonly Func<long> Next = MakeCounter();`, whose
  closure holds a counter) is past the rule's sight: the call site names a delegate type and nothing else.
  Where the captured thing is itself a static, that static is reported where it is declared; a closure over a
  local is review's business, as design section 5 always said;
- a write into the elements of a `static readonly` array is not a separate finding, because the array itself
  is already one: there is no allowed static array to write into;
- a `static abstract` property or event of an interface is not a finding: it is a contract a type must meet
  rather than state, which is how the framework's generic maths interfaces are written, and the implementing
  type's own member is judged where it is declared;
- an immutable collection is unchangeable only when what it holds is too: `ImmutableArray<long>` passes and
  `ImmutableArray<Dictionary<long, long>>` is reported, because the family's promise is about the collection
  and not about the objects in it;
- `const` is never a finding, including a `const string`, because a constant is copied into every use at
  compile time.
**Sources:** `https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/readonly`,
`https://learn.microsoft.com/en-us/dotnet/api/system.threadstaticattribute`,
`https://learn.microsoft.com/en-us/dotnet/api/system.collections.immutable.immutablearray-1`,
`https://learn.microsoft.com/en-us/dotnet/api/system.buffers.searchvalues-1` and
`https://learn.microsoft.com/en-us/dotnet/api/system.delegate.combine` (all read this session; CA2105, the old
FxCop rule on read-only array fields, is gone from the docs — its URL is a 404 — so the C# reference's own
words on `readonly` stand in its place). `.claude/rules/determinism.md` ("No static mutable state, no
`[ThreadStatic]`, no lazily initialized caches that change behavior. All state belongs to a `World`; many
worlds run in one process") and `docs/design/2026-12-04-engine-design.md` section 5. In the repo:
`src/Economicon.Core/DMath.Exp.cs:205,229`, `src/Economicon.Core/DMath.Log.cs:161,193,224`,
`src/Economicon.Core/LineBuffer.cs:19`, `src/Economicon.Core/LogTemplate.cs:13-14`,
`src/Economicon.Core/Fixed64.cs:20`, `testmods/TestMod/WidgetPricing.cs:32`,
`testmods/TestMod/WidgetSampling.cs:72`, `testmods/TestMod/SamplingBenchmark.cs:28,38,65`,
`testmods/TestMod/Workshop.cs:59` (the `[LoggerMessage]` method whose generated static the delegate decision
turns on), all read this session.

### Decision: DMath's five lookup tables become ImmutableArray, rather than the rule allowing a private array (T5, 2026-12-09)
**The problem.** `DMath`'s `Exp` and `Log` read five constant tables from `private static readonly ulong[]` /
`long[]` fields. They are the one place in the repo the rule touched, and the acceptance criterion allows
either answer: pass them by a boundary, or change them and say why.
**Options:**
- **Hold each table in an `ImmutableArray<T>`** (chosen): the framework's own answer for a constant table that
  "can't be changed once it's created", one line per table, indexed exactly as before (`Table[i]`, and
  `reciprocals[^1]` still binds through `Length`). Measured: `engine:dmath` median 4,351,300 ns against the
  stored baseline's 4,235,800 ns, +2.7 %, in a run where untouched `engine:fixed-math` was +3.5 % on its own
  baseline; 0 bytes and 0 hitches; every `DMath` test (1,252 in `Economicon.Core.Tests`, accuracy, allocation
  and fingerprint among them) passes unchanged, so the tables' values and the answers they give are
  bit-for-bit what they were.
- **Allow a `private static readonly` array the compilation never writes**, and report element writes and
  escapes instead. Rejected: it needs the whole compilation walked to decide one declaration (a write can be
  in any file of a partial type), it reports at compilation end rather than while an author types, and it
  cannot see a write through an alias (`var table = Table; table[0] = 1;`) or through a call that takes the
  array — so it would be a more complicated rule with holes where this one has none. It would also tell a mod
  author "your table is fine until you hand it to anything", which is not a rule anyone can hold in their
  head.
- **`static ReadOnlySpan<T>` properties**, the usual trick for a constant table. Rejected on a measurement
  already in the repo: the compiler lays a span of constants out in the assembly for single-byte types only,
  so a span of `ulong` hands out a fresh array on every call — 144 bytes a call across `Exp`'s two tables,
  which `m1-fixed-math`'s allocation test caught, and the reason these were fields in the first place
  (`src/Economicon.Core/DMath.Exp.cs:197-204`). A per-tick zero-byte path cannot take that.
**Chosen:** the first. It makes the engine's own constant tables provably constant rather than constant by
convention, costs nothing measurable per tick, and keeps the rule a per-declaration one that an editor can
report while the author types.
**Sources:** the measurements above (`econ bench engine`, three runs this session; `dotnet test
tests/Economicon.Core.Tests --filter DMath`), the `ImmutableArray<T>` page above, and the allocation
measurement recorded in `src/Economicon.Core/DMath.Exp.cs:197-204` and `DMath.Log.cs:154-160` by
`m1-fixed-math`.

**Follow-ups noticed.**
- The rule reports a `static readonly` of any class it has no immutability promise for. If a later goal meets
  a real case (a game holding a deeply immutable configuration object), the narrower boundary to add is a
  structural check for a source type whose every instance field is `readonly` of an unchangeable type —
  deliberately not built now, because no code in the repo needs it and a metadata class hides its fields.
- `.claude/rules/determinism.md` says "no lazily initialized caches that change behavior". A `Lazy<T>` static
  is reported by `ECON0102` as a class with no promise, which is the right answer for the wrong reason; a
  rule that named `Lazy<T>` in its message would read better. One line, and the rule file is the owner's
  (goal.md *Out*).
- `tests/Economicon.Quality.Tests/FloatingPointUse.cs` and `NoFloatingPointInFixedMathTests`,
  `CultureSensitiveTextUse.cs` and `SystemRandomUse.cs` check by reading file text what three of the six
  rules now check through the compiler. All six rules exist now, so the question T2 and T3 left — whether
  those text checks should go — can be answered at finish, in one place.

- CI on the goal branch for this task's rule, all four jobs green:
  `https://github.com/tgg12321/economicon/actions/runs/48271870153` (commit `933277f`):
  `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` all `success`,
  so the sixth rule loads into the compiler on all three OSes, the full gate passes there — the all-six
  fixture build and the `ImmutableArray` tables included — and the native build still passes. The run on the
  merge of `main`, `https://github.com/tgg12321/economicon/actions/runs/48267848364` (`0b9cbdb`), was green
  too.

## 2026-12-09: T6 — the typed log generator, its boundary diagnostics and zero bytes

**What changed.** `Economicon.Core`'s `[LogMessage(level, template)]`
(`src/Economicon.Core/LogMessageAttribute.cs`, declared in `PublicAPI.Unshipped.txt`) marks a
`static partial void` method whose first parameter is a `JsonLinesLogger`; `LogMessageGenerator`
(`src/Economicon.Analyzers/`, with `LogMethod.cs`, `LogMessageRefusal.cs`, `LogTemplateHoles.cs` and
`EnumMemberName.cs`, the last extracted from `SimTierOfAssembly`) writes the body as one call to the engine's
typed `JsonLinesLogger.Write`. Three new build errors refuse what it will not write: `ECON0110` a value of a
type a log line cannot hold, `ECON0111` a declaration it cannot implement, `ECON0112` a template that does not
match its values. `tests/Economicon.Core.Tests/TypedLogMessages.cs` declares the methods and
`TypedLogMessageTests.cs` checks the bytes and the allocation; the generator's own tests are
`LogMessageGeneratorTests.cs`, `LogMessageRefusalTests.cs` and `SourceAToolWroteTests.cs`.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 9.4s` (build 2.2s, fast tests 5.7s, guard scan 1.4s) on
  a warm build, against T5's `GREEN in 8.5s`; cold, build 13.3s, fast tests 5.9s. The generator costs the gate
  nothing a run-to-run difference does not cover. 239 fast tests in `Economicon.Analyzers.Tests`, 340 ms in
  total.
- **Byte-identical** (`TypedLogMessageTests`, 6 tests, 46 ms): the line a generated method writes equals, byte
  for byte, the line the hand-written typed call writes for the same level, template and values — with values
  (`long.MinValue` and a string holding a quote, `é` and `☃`), without values, and with one parameter of every
  type a line holds. The level and the message are read back out of the line as well, so a generator that
  wrote the right bytes from the wrong level could not pass.
- **Zero bytes** (same fixture): `Allocation.Measure(warmUpRuns: 1_000, measuredRuns: 10_000)` reports exactly
  `0` bytes on the calling thread for a generated call taking a `long`, an `int`, a `uint`, a `short`, a
  `byte`, a `char`, a `string` and a null `string`, with the level enabled and the lines written into a stream
  taken at full size, and `0` for the call without values. This is the measurement behind goal.md's
  "exactly 0 bytes per call" row; it is also the only evidence for the `params ReadOnlySpan<LogValue>`
  argument list being laid out on the stack, because the C# 13 params-collections page
  (`https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/proposals/csharp-13.0/params-collections`)
  is a 404 — the number stands in for the words.
- **The refusals**, 34 fast tests (`LogMessageRefusalTests`), each a build error with the ID and a message
  that names what is wrong. `ECON0110` names the parameter and its type: `double`, `bool`, `ulong`, `decimal`,
  `object`, `long?` and `DateTime` are each refused, and every bad value of one method is reported rather than
  only the first; `long`, `int`, `string` and `string?` are written. `ECON0111`: not static, not partial,
  already implemented, not returning void, no logger at all, a logger that is not the first parameter, a value
  passed by `ref`, a generic method, a method on a generic type, an extension method, an attributed local
  function, `LogLevel.None`, a level that is not one of the levels, and an attribute whose arguments do not
  bind yet. `ECON0112`: more holes than values, fewer holes than values, an escaped brace, a hole with a
  format, a hole with an alignment, a closing brace alone and a hole that never closes.
- **Looked at what was built, not only the tests.** `dotnet build tests/Economicon.Core.Tests
  -p:EmitCompilerGeneratedFiles=true -p:CompilerGeneratedFilesOutputPath=generated` wrote
  `Economicon.Core.Tests.TypedLogMessages.LogMessages.g.cs`, read in full: an `// <auto-generated/>` header, a
  `#nullable enable`, the namespace and the type repeated as written, and one method per declaration whose
  body is a single `@logger.Write(global::Microsoft.Extensions.Logging.LogLevel.Information, "Built {Count}
  widgets for {Owner}", @count, @owner);`. Beside it in the same folder was the logging package's own
  `LoggerMessage.g.cs` for this project's `[LoggerMessage]` methods: the two generators run in one compilation
  without touching each other's methods, which is the risk goal.md calls "Two generators on one attribute".
  The folder was removed again.

### Decision: our own attribute, or `[LoggerMessage]`? (T6, 2026-12-09)
**Options:**
- **Our own `[LogMessage]` in `Economicon.Core`** (chosen). The attribute sits beside the typed call it
  drives, so a project that can declare a log method already references the assembly whose `Write` the
  generated body calls, and nothing else has to be shipped or generated to make the attribute exist.
- **Reuse `Microsoft.Extensions.Logging`'s `[LoggerMessage]`.** Rejected, because the package ships its own
  generator for exactly that attribute and there is no documented way to stop it: "The source generator is
  triggered when `[LoggerMessageAttribute]` is used on `partial` logging methods" and "When triggered, it
  autogenerates the implementation of the `partial` methods it's decorating". Two generators writing one
  partial method is a duplicate definition, and the page says nothing about reuse, about two generators on one
  method, or about using the attribute without the package's generator. Its shape also does not fit: its
  logger is an `ILogger` found anywhere in the parameter list, in a field or in a primary constructor
  parameter ("There are no constraints on the ordering of log method parameters"), while the typed call is a
  method on `JsonLinesLogger` and the engine's zero-byte path needs that concrete type, not the interface. Its
  own generated code goes through `ILogger.Log` with a boxed state object; that is the allocation M0 Q1 set
  out to avoid.
**Sources:** `https://learn.microsoft.com/en-us/dotnet/core/extensions/logger-message-generator` (read this
session; the quotes above are from it, as are the constraints "Logging methods must be `partial` and return
`void`" and "If a logging method is `static`, the `ILogger` instance is required as a parameter"). In the
repo: `src/Economicon.Core/JsonLinesLogger.cs:40-51`, `LogValue.cs`, `LogTemplate.cs`,
`src/Economicon.Cli/DiagLoad.cs:100-116` (both ways of writing a line today) and
`tests/Economicon.Core.Tests/LogMessages.cs`, all read this session.
**Chosen:** our own attribute, taking the level and the template as constructor arguments rather than named
properties, so neither can be left out.

### Decision: the shape of the generated code (T6, 2026-12-09)
**What it writes.** One file per declaring type, named `<full type name>.LogMessages.g.cs`, so two overloads
of one name cannot ask the compiler for the same file; the namespace and every enclosing type are repeated
from the source text rather than rebuilt from the symbol, so the generated part cannot disagree with the
written one over a modifier or a kind; the method's own modifiers come from the declaration the same way, and
its parameter types are printed fully qualified and with the nullable annotations the declaration carries,
because a partial method's two parts must agree on both. Every parameter name is written with an `@`, so a
parameter named after a keyword still compiles. The body is one `Write` call with the level named
(`LogLevel.Information`, not a cast number) and the template as a C# literal.
**Options for how the pipeline is built:** `ForAttributeWithMetadataName` (chosen) against
`CreateSyntaxProvider`. The compiler indexes attribute names, so a project with no log method pays nothing;
the Roslyn document recommends it ("when at all possible, it is recommended to use attributes to drive source
generators, rather than other syntax constructs"). The results are then `Collect()`ed so that one file holds
all of a type's methods — the input is a handful of declarations per assembly, so the coarser caching costs
nothing worth a more divided pipeline.
**Sources:** `https://github.com/dotnet/roslyn/blob/main/docs/features/incremental-generators.md` (read this
session: "An incremental generator is an implementation of `Microsoft.CodeAnalysis.IIncrementalGenerator`",
"Implementations are required to be annotated with the `Microsoft.CodeAnalysis.GeneratorAttribute`",
"`IIncrementalGenerator` has an `Initialize` method that is called by the host exactly once", and the
`RegisterSourceOutput` example). The page was truncated past its first 40,000 characters, so the
`ForAttributeWithMetadataName` signature and its recommendation were taken from that run's summary of the rest
and then checked against the compiler itself: the pipeline above compiles and its 40 tests pass, which is the
evidence that stands.
**Chosen:** as above.

### Decision: the generated source, the guard and whether the compiler analyses it (T6, 2026-12-09)
**Whether generated source is analysed, checked rather than assumed.** It is — by these rules, deliberately.
Each of the six calls `ConfigureGeneratedCodeAnalysis(Analyze | ReportDiagnostics)`, and
`SourceAToolWroteTests` proves the effect rather than the intent: a source whose first line is
`// <auto-generated/>`, compiled as tier L, with an `async` method in it, is reported as `ECON0103` exactly as
a hand-written one is. Without that positive check, the test that what the generator writes breaks none of the
six rules would prove nothing — zero findings would be indistinguishable from nothing being looked at.
**What the header is for, then.** Not our rules, which opt in; the analyzers that ship with the SDK and the
packages, which skip generated files. With `TreatWarningsAsErrors` on, a style rule firing inside generated
code would fail the build of every project that declares a log method, a mod's included, over code its author
never wrote. So the header is emitted, and `.g.cs` is in the file name as well.
**And `#nullable enable` with it, which was measured rather than guessed.** The header turns the nullable
context off whatever the project set, and the compiler then refuses an annotation without an explicit
directive: the first file this generator wrote failed with
`error CS8669: The annotation for nullable reference types should only be used in code within a '#nullable'
annotations context. Auto-generated code requires an explicit '#nullable' directive in source.` The directive
puts the generated signature back in the context its declaration was read in. A project that switched nullable
off is unaffected: its parameters are oblivious, which matches either side.
**The guard.** Three added lines name the thing the guard scan watches for — the header literal in
`LogMessageGenerator.cs:27` and two comments explaining it there and in `LogMessageGeneratorTests.cs` — so
`check.ps1` lists them under "Notes for review". Reason for each: a source generator cannot emit a header
without writing the header, and the comments beside it say why it is emitted. This is what the owner's answer
to Q1 (2026-12-09) allows.
**The IDs.** `ECON0110`, `ECON0111`, `ECON0112`, in a `Logging` category rather than `Determinism`: they are
not determinism rules and a build output should not group them with the six. They are listed in
`AnalyzerReleases.Unshipped.md` because the release-tracking rule covers a generator's descriptors too, not
only an analyzer's — measured: without the three entries, `dotnet build src/Economicon.Analyzers` fails with
`error RS2000: Rule 'ECON0110' is not part of any analyzer release` and the same for the other two.

**Notes for review this task added, with their reasons.**
- `src/Economicon.Analyzers/LogMessageGenerator.cs:27` (`+private const string Written = "// <auto-generated/>";`):
  the generator has to emit that header, so its own source has to hold it; the decision record above says what
  the header is for.
- `src/Economicon.Analyzers/LogMessageGenerator.cs:25` and
  `tests/Economicon.Analyzers.Tests/LogMessageGeneratorTests.cs:142`: comments naming
  `ConfigureGeneratedCodeAnalysis`, which is what makes the six rules see generated source.
- `src/Economicon.Core/PublicAPI.Unshipped.txt`: the four lines declaring `[LogMessage]`, the public type the
  attribute needs — an owner file this goal grants for exactly that.

**Follow-ups noticed.**
- A `char` value is written as its code point, because that is the conversion the typed call offers
  (`char` to `long` to `LogValue`). The generator matches the typed call rather than inventing a rule of its
  own, and goal.md's *Out* forbids new accepted value types. A later goal that wants `{Letter}` to read as a
  letter would add a `LogValue` conversion from `char` and a test; recorded as assumption A5.
- `Economicon.Core`'s and `Economicon.Cli`'s own `[LoggerMessage]` methods (`DiagLoad.LogStepReached`) have
  not moved to the generator: that is T7's acceptance, with the `diag-load` budget beside it.
- The generated file is one per type and holds every log method of that type, so an edit to one declaration
  re-runs the whole output for that assembly. The inputs are a handful of declarations, so this is a choice
  rather than a cost; a later goal with hundreds of log methods would split the pipeline per method and name
  the file after the signature.
- CI on the goal branch for this task, all four jobs green:
  `https://github.com/tgg12321/economicon/actions/runs/48277014479` (commit `d7a5c26`):
  `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` all `success`, so
  the generator loads into the compiler and writes the same source on all three OSes, the full gate passes
  there, and the native build — whose own job rebuilds `diag-load` ahead of time — still passes.

## 2026-12-09: T7 — a mod's generated log method, `diag-load` at its budget, and the gates

**What changed.** `testmods/TestMod`'s `Workshop` declares its log method with the engine's own
`[LogMessage]` and the build writes the body (`testmods/TestMod/Workshop.cs`): the line now carries the
batch the tick built (`"Built {Widgets} widgets"`), so the generated call is proved with a value a mod
computes and not only with a constant message. `src/Economicon.Cli/DiagLoad.cs` moves the engine's last
`[LoggerMessage]` method to `[LogMessage]` as well, so every log method in `src/` and in the stand-in mod is
written the same way. Two tests check the mod's line: the new
`WorkshopTests.RunTick_WritesTheLineItsLogMethodDeclares` (the whole line, from the mod's own tick, through
Economicon.Core's public API as a mod's test project would) and the existing
`TestModTests.Diag_WithTestModTakingPart_WritesItsLogLinesUnderItsCategoryWithWorldTickAndSystem`, whose
expectation now holds a value that differs per tick.

**Evidence.**
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 10.0s` (build 2.1s, fast tests 5.8s, guard scan 1.4s).
- `pwsh -NoProfile -File scripts/check.ps1 -Full`: `GREEN in 94.6s` (build 5.3s, tests (all) 87.7s, guard scan
  1.6s) on a warm build; `GREEN in 138.3s` on the run before it, which rebuilt Release from cold.
- The mod's line, byte for byte: `{"world":1,"tick":4,"system":"workshop","level":"info","category":"testmod.workshop","message":"Built 5 widgets"}`
  — tick 4 builds five widgets, so a generated call that dropped or reordered the value could not pass.
- The mod's own allocation test is unchanged and still passes: `WorkshopTests.RunTick_AfterWarmUp_AllocatesNothing`
  measures 1,000 ticks after 100 and reports exactly 0 bytes, with the generated call now in the tick. That is
  outcome 5's zero bytes proved from a mod's side as well as from the engine's (T6's `TypedLogMessageTests`).
- The engine's line is unchanged by the move: `DiagLoadTests` and `DiagCommandTests` assert
  `"message":"Step reached"` and pass untouched, which is what makes the move a refactor rather than a change.
- **`econ bench` on the owner's PC** (AMD Ryzen 9 9950X3D 16-Core, x64, Windows, 16 logical processors
  allowed to the run — cores 16-31, the agent job's mask), Release,
  `dotnet run -c Release --project src/Economicon.Cli -- bench engine`: exit 0, 5 scenarios, 5 passed,
  0 failed, no baseline re-recorded (`benchmarks/baselines.jsonl` unchanged, `git status` empty afterwards).
  `engine:diag-load`, against its budget of median 200 µs, 99th percentile 400 µs, maximum 2 ms, and its
  stored baseline of 59,400 / 66,500 / 186,000 ns:

  | Run | Median | 99th percentile | Maximum | Hitches | Bytes |
  |-----|--------|-----------------|---------|---------|-------|
  | 1 (`--json`) | 58,400 ns (-1.7 % of baseline) | 73,000 ns (+9.8 %) | 188,300 ns | 0 | 0 |
  | 2 | 57,300 ns (-3.5 %) | 70,900 ns (+6.6 %) | 131,300 ns | 0 | 0 |

  So the median is faster than the baseline the `[LoggerMessage]` method recorded, the 99th percentile is
  inside the report's 25 % tolerance, and every time is far inside the owner's budget. Nothing was loosened.
- **`../tradegame-game`**, its own gate forwarded to this worktree (`EngineRoot` set to this worktree, this
  worktree's gate script run from the game repo with `-Full`): `GREEN in 6.1s` (build 3.9s, tests 2.0s, guard
  scan 0.1s), exit 0, and `git status --porcelain` empty in that repo afterwards. That this worktree's
  analyzers really reached the game's compiler was read off the compiler command line of its Release build
  (`dotnet build src/Game/Game.csproj -c Release --no-incremental -v d`):
  `/analyzer:...economicon--m1-determinism-analyzers\artifacts\Economicon.Analyzers.dll`,
  and that build also restored and compiled the analyzer project itself out of this worktree. The game repo
  was left unchanged by every one of those runs.
- **The gates' cost, before and after the goal** (same PC, warm builds, the owner gaming on it as usual).
  Before is `main` at `80a2784`, which is this branch's base, measured in the main checkout; after is this
  branch:

  | Gate | Before the goal | After the goal |
  |------|-----------------|----------------|
  | fast | `GREEN in 6.1s` (build 1.9s, fast tests 3.9s, guard 0.3s) | `GREEN in 10.0s` (build 2.1s, fast tests 5.8s, guard 1.4s) |
  | `-Full` | `GREEN in 78.8s` (build 10.9s, tests 67.5s, guard 0.3s) | `GREEN in 94.6s` (build 5.3s, tests 87.7s, guard 1.6s) |

  About 4 s on the fast gate and 16 s on the full one. Most of it is the goal's own tests rather than the
  analyzers' cost to a build: the 239 fast tests of `Economicon.Analyzers.Tests` and, in the full gate, the
  slow tests that build real fixture projects. The build step itself does not grow (the two build numbers
  differ by how much Release output each checkout had cached, not by the rules). Seconds, not minutes, which
  is the workflow doc's bar.
- **Looked at what was built, not only the tests** (visibility rule).
  `dotnet run -c Release --project src/Economicon.Cli -- diag --runs tmp/t7` wrote a run whose `log.jsonl`
  opens `{"world":1,"tick":0,"system":"system0","level":"info","category":"diag.load","message":"Step reached"}`
  beside `"message":"Step 10 of system0 done"` — the generated method and the hand-written typed call, the
  same two lines `diag-load` wrote before the move. `econ info --json` gives
  `{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"econ","tier":null}]}`.
  `dotnet build testmods/TestMod -p:EmitCompilerGeneratedFiles=true` wrote
  `TestMod.Workshop.LogMessages.g.cs`, read in full: the `// <auto-generated/>` header, `#nullable enable`,
  `namespace TestMod`, `public sealed partial class Workshop` repeated from the source, and
  `@logger.Write(global::Microsoft.Extensions.Logging.LogLevel.Information, "Built {Widgets} widgets", @widgets);`
  as the body. Both scratch folders were removed again.

### Decision: do the engine's own `[LoggerMessage]` methods move to the generator? (T7, 2026-12-09)
**Options:**
- **Move `DiagLoad.LogStepReached` to `[LogMessage]`** (chosen). One way to log in the engine and in a mod,
  which is what design section 9 and the goal's "authors see one way to log" ask for: after this, no log
  method in `src/` is declared any other way. The line it writes is unchanged, and `DiagLoadTests` and
  `DiagCommandTests` already assert that line, so the existing tests are the proof the move changes nothing a
  reader of a run can see. `diag-load`'s measured median went from a baseline of 59,400 ns (recorded with the
  package's method) to 57,300-58,400 ns, so the move costs the scenario nothing.
- **Leave it on `[LoggerMessage]`**, so that `diag-load` keeps measuring the package's generated path beside
  the typed one. Rejected: what `diag-load` is for is the cost of a tick's diagnostics as the engine writes
  them, and after this goal the engine writes them one way. The package's `ILogger` path is still covered
  where it belongs — `JsonLinesLogger` implements `ILogger` for games and mods that log through the standard
  abstraction, and `tests/Economicon.Core.Tests/LogMessages.cs` keeps its five `[LoggerMessage]` methods to
  test exactly that. Those are a test fixture, not an engine log site, so they stay.
**Sources:** the repo, read this session: `src/Economicon.Cli/DiagLoad.cs:100-117`,
`tests/Economicon.Cli.Tests/DiagLoadTests.cs:72`, `tests/Economicon.Cli.Tests/DiagCommandTests.cs:53`,
`tests/Economicon.Core.Tests/LogMessages.cs`, `src/Economicon.Core/JsonLinesLogger.cs`; and the two `econ bench`
runs above, which are the measurement.
**Chosen:** move it; the measurement above is what says the budget still holds.

**Notes for review this task added, with their reasons.** None. The task changed no setting, no golden file
and no public API; `check.ps1`'s notes are the ones T1-T6 already explained, plus the two granted owner files
and the public API file listed as changed since `main`.

One test's expectation changed, with its reason:
`TestModTests.Diag_WithTestModTakingPart_WritesItsLogLinesUnderItsCategoryWithWorldTickAndSystem` now expects
`"Built <n> widgets"` instead of `"Widgets built"`, because the task changes what the mod logs — the message
carries the tick's batch so that a value a mod computed is seen reaching the line. The assertion is stronger
than the one it replaces: it differs per tick.

**Follow-ups this goal leaves.**
- `.claude/rules/determinism.md` still presents the six rules as review-only ("The compiler bans ... It can't
  catch these, so you must"). The build now checks all six; the file is the owner's to edit (goal.md *Out*).
- `.claude/rules/determinism.md` names `ConcurrentDictionary` beside `Dictionary` and `HashSet`, which the
  design's section 5 list does not. `ECON0101` covers it, with the immutable and frozen families (T4).
- `JsonLinesLogger.Write`'s own XML doc still points a reader to "a log method the logging package
  generates" for a message with values on a tick path. The engine's generator is that method now; one line of
  wording, and nothing a build or a test reads.
- A `char` value reaches a line as its code point, because that is the conversion the typed call offers
  (assumption A5). A later goal that wants `{Letter}` to read as a letter adds a `LogValue` conversion from
  `char`; goal.md *Out* forbids adding one here.
- The generated file is one per declaring type and holds every log method of that type, so an edit to one
  declaration re-runs that type's output (T6). A goal with hundreds of log methods would split the pipeline.
- The logging package reference stays, because `JsonLinesLogger` is an `ILogger` and `Economicon.Core`'s
  public API speaks `LogLevel`. Nothing to do; recorded so that a later reader does not take the remaining
  package reference for an oversight.
- The analyzers are not published as a package for mods: a C# mod gets the rules by importing the shared build
  settings, which is how `tradegame-game` and `testmods/TestMod` get them. The mod SDK is M6 (goal.md *Out*).
- CI on the goal branch at this task's state, all four jobs green:
  `https://github.com/tgg12321/economicon/actions/runs/48281203629` (commit `af31279`, the whole of T7):
  `check (windows-latest)`, `check (ubuntu-latest)`, `check (macos-latest)` and `native-aot` all `success`.
  The only commit after it is the one holding this link.

## Adversary round 1 (2026-12-09)

**Verdict: FIX FIRST.** The gate it ran itself in its own worktree at `6d0261c` was green
(`pwsh -NoProfile -File scripts/check.ps1 -Full`, exit 0, 275.0s, 24 notes all with reasons), `econ bench
engine --json` exited 0 with `engine:diag-load` at median 60,000 ns / p99 63,300 ns / max 202,400 ns and no
baseline rewritten, and it found no suppression, removed test or skipped test anywhere in the diff. Five
deliberate mutations of the analyzers were all caught by the test project. Two findings block.

**Finding 1 (goal gap, becomes T8).** `ECON0100` only sees a type that *names* `float`, `double` or `Half`:
`FloatingPointType.Mentions` looks at the type itself, an array's element, a pointer's target and the type
arguments, and nothing else. Float state wrapped in another type passes silently - `System.Numerics.Vector2`,
`Vector3`, `Vector4`, `Quaternion`, `Matrix3x2`, `Matrix4x4`, `Complex`, or any struct a game or mod compiles
in a non-tier assembly. `quality/BannedSymbols.Sim.txt` bans only `Vector<T>`, so nothing else in the build
stops them either. Its evidence: a `Vector3` field pair plus `Vector3.Normalize` added to `Economicon.Core`
(tier L) built with `0 Warning(s) 0 Error(s)`, while a `double` field in the same project gave two
`error ECON0100` lines; the same source in an out-of-tree tier L project importing only the shared settings
also built clean. Agreed, and it is a *Done when* gap, not a boundary: the item says the rule reports its ID on
"`float`/`double` in tier L state and arithmetic", and T2's own record claims "Nothing holding floating point
passes silently" (above). `Vector3.Normalize` and `Matrix4x4.Multiply` are exactly the hardware-dependent
float math the rule exists to stop, and tier L sim code is written under this rule from `m1-world-schedule`
onward, so the goal's own use reaches it.

**Finding 2 (bug, becomes T9).** A log method in a partial type nested inside an enclosing type that is *not*
partial - legal C#, because only the immediately containing type must be partial - makes the generator write a
second, non-partial declaration of the enclosing type, and the build fails with `CS0101` pointing at the
generated file instead of `ECON0111` pointing at the declaration. `LogMethod.WhereItSitsOrWhatItTakes` checks
every enclosing type for genericity but never for `partial`, and `LogMethod.Header` repeats each enclosing
type's modifiers verbatim from the source, so the missing `partial` is copied into the generated header.
Confirmed by reading both (`src/Economicon.Analyzers/LogMethod.cs:224-233`, `:175-181`). Agreed: T6's
acceptance says a declaration the generator's boundary does not cover "fails with a clear message rather than
generating something wrong", and this one generates something wrong.

**Note fixed in the review session.** `quality/Packages.props`'s header comment had been reverted at `9038dfb`
to wording from before the owner's own edit in `eab8ef2` ("Adding a package is an owner decision: agents may
not edit quality/ unless their goal.md grants the file"), which contradicts the Q1/Q2 answers. Restored to the
owner's wording ("other changes need a reason in progress.md and are listed for review"). Comment only, no
behaviour, no package changed.

**Follow-ups round 1 added (not tasks: the goal's own use does not reach them).**
- `dict.Keys.CopyTo(array, 0)` is outside `ECON0101` by its recorded boundary (T4) and is also the only way to
  get the keys out, so an author who then forgets to sort reintroduces hash order with a clean build. A later
  rule could require the sort at the copy site.
- Culture calls past `ECON0105`'s declared edge and silent: `Array.Sort(string[])` and `List<string>.Sort()`
  (linguistic by default, and sorting string IDs is `ECON0101`'s own recommended remedy), `string.Join` over
  numbers, `StringBuilder.Append(long)`. `InvariantGlobalization` in the shared settings is what makes these
  safe at run time, not the rule; a game that turns that setting off loses the cover with no build error.
- `Economicon.Analyzers` has one output path per checkout (`artifacts/Economicon.Analyzers.dll`) shared by
  Debug and Release, so the two configurations overwrite one another's copy and re-link on every flip. Two
  deliberately raced configuration builds both exited 0, but a genuinely parallel gate could collide.
- `ECON0102` reports any `static readonly` of a class it has no immutability promise for (`Lazy<T>`, a game's
  config object); the narrower structural check is already a recorded follow-up (T5).
- Shipping the rules to mods as a package (M6) replaces the `ProjectReference` in `quality/Economicon.props`
  with one ItemGroup; the `EconomiconAnalyzersAssembly` hook already covers the "given a built file" form.
- A seventh rule has to be added in three places (the analyzer, `AnalyzerReleases.Unshipped.md`,
  `EveryDeterminismRule` plus `CompilerWarmUp`), which the release file's comment already says.

**Nothing disagreed with.** Both blocking findings are accepted as tasks; every other finding is a follow-up
above or an observation the records already hold.

## 2026-12-09: T8 — `ECON0100` sees floating point held inside another type

**What changed.** `ECON0100` no longer needs a source to *name* `float`, `double` or `Half`: it walks the
instance fields of the type a declaration or an expression has, through the fields those fields carry and
through the types a type inherits, and reports the floating point it finds there.
`src/Economicon.Analyzers/FloatingPointType.cs` holds the walk and the one question the rule asks a type -
"what does a message call the floating point you are or hold?" - and `FloatingPointInSource.cs` now carries
that answer (a string) to each message instead of the type, which is the whole of its diff. Nothing in
`src/Economicon.Core` or `testmods/TestMod` had to change; `main` was merged in first (the empty
`Economicon.Sim` and `Economicon.Content` projects, both tier L) and builds clean under the walk too.

**Evidence.**
- The adversary's own probe (round 1, finding 1), run against `Economicon.Core` itself: a class with a
  `System.Numerics.Vector3` field and `this._from + this._from` in it, added to the engine's tier L assembly,
  now gives three `error ECON0100` lines - `The field '_from' is a Vector3, which holds floating point in
  Vector3.X`, the same for the return type, and `Floating-point arithmetic over a Vector3, which holds
  floating point in Vector3.X` - where it built with `0 Warning(s) 0 Error(s)` before. The probe file was
  removed again.
- 22 new fast tests in `FloatingPointInTierLAnalyzerTests`, 264 in the project, all green in 337 ms: the
  Vector3 pair with arithmetic over it is reported in tier L and reported nothing in tier A or with no tier;
  a field of each of `Vector2`, `Vector3`, `Vector4`, `Quaternion`, `Matrix3x2`, `Matrix4x4`, `Plane`,
  `Complex` and `NFloat` is reported naming the type; each construct the acceptance names (field, property,
  parameter, return type, a local written as the type and a local written `var`) over a struct the test
  declares with a `float` field; a type that inherits float state (`The field 'place' is a Place, which holds
  floating point in Spot.x`); a float-bearing struct another assembly with no tier compiled, read through a
  compilation reference; and the allowed way - a struct of `long`, `Fixed64` and `string` - reporting nothing.
- Where the walk stops, each with a test: `dynamic` is reported as `a type this rule cannot see inside`, and
  so is a struct nested deeper than the walk goes (ten levels).
- Slow tests through a real build, `FloatingPointInTierLBuildTests`: a fixture tier L project with a
  `Vector3` field, arithmetic over it and a `Complex` field fails with `ECON0100` and nothing else, naming
  both; the same source in a tier A project builds clean. This is the test that matters for the two halves of
  the rule, because a real build compiles against reference assemblies and the fast tests do not (below).
  4 tests, 10 s.
- `dotnet build Economicon.slnx`: `0 Warning(s) 0 Error(s)`. `Economicon.Core` (with `Fixed64`'s conversion
  to `double` for display untouched), `Economicon.Sim`, `Economicon.Content` and `testmods/TestMod` are clean
  under the deeper rule with no `#pragma`, `SuppressMessage`, `NoWarn`, lowered severity or new approved
  exception anywhere.
- Fast gate: `GREEN in 9.2s` warm (build 2.0s, fast tests 5.7s, guard 1.5s) against T7's `GREEN in 10.0s`
  (build 2.1s, fast tests 5.8s, guard 1.4s) - the deeper walk costs the gate nothing above the run-to-run
  spread. `GREEN in 25.8s` on the run right after the merge, which built the two new projects from cold.
  One answer is kept per type for the length of a compilation, because `Fixed64` alone is asked about
  thousands of times in one build of `Economicon.Core`.
- Looked at through the CLI (visibility rule): `dotnet run --project src/Economicon.Cli -- info --json` gives
  `{"engine":"Economicon","contractVersion":0,"assemblies":[{"name":"Economicon.Core","tier":"L"},{"name":"econ","tier":null}]}`,
  so the assembly the probe above was rejected in is the one the CLI reports as tier L.

**Notes for review, with their reasons.** None added by this task; the notes the gate lists are the ones T1 to
T7 explained.

### Decision: how does `ECON0100` see floating point a type holds without naming it? (T8, 2026-12-09)
**What the rule could read, measured this session.** A compilation sees a type's fields only as far as the
assembly it reads them from carries them. Printing the instance fields of 40 types out of two reference sets
from inside the test host gave:
- From the *implementation* assemblies the test host runs against: `Vector2/3/4`, `Quaternion`, `Matrix3x2`,
  `Matrix4x4` and `Plane` show their `float` fields; `Complex` shows `private double m_real, m_imaginary`;
  `Guid` shows its eleven private fields; `TimeSpan` shows `_ticks`.
- From the *targeting pack* every real build compiles against
  (`C:/Program Files/dotnet/packs/Microsoft.NETCore.App.Ref/10.0.15/ref/net10.0`): the public fields survive
  (`Vector3` is still three floats, `Plane` still a `Vector3` and a `float`), and every private one is gone,
  replaced by a placeholder: `Complex`, `Guid`, `TimeSpan`, `Index`, `Range`, `DateTimeOffset`, `Rune`,
  `NFloat`, `Vector<T>`, `Vector128<T>`, `Drawing.Point`, `SizeF`, `RectangleF` and `Half` each show one
  `private int _dummyPrimitive`; `ReadOnlySpan<T>`, `Span<T>`, `Memory<T>`, `CancellationToken`,
  `BigInteger` and `Dictionary<K,V>.Enumerator` show `_dummy` and `_dummyPrimitive`; `DateTime` shows none at
  all.
- From the compiler's own reference assembly of a project in this repo
  (`src/Economicon.Core/obj/Debug/net10.0/ref/Economicon.Core.dll`): `Fixed64`, `EntityId`, `LogValue`,
  `WorldSeed` and `NamespacedId` show **no instance fields whatsoever**, so `testmods/TestMod` cannot see
  inside the engine's own value types either. (Round 2 measured why, and it narrows this line: the compiler's
  reference assemblies *do* keep a struct's private fields and an auto-property's backing field. These five
  show none because each holds its state in an auto-property, which a reference-only compile declares without
  a body and so without a backing field. The build genuinely cannot see inside only the framework's
  hand-authored reference assemblies, which the named list below covers.)
**Options:**
- **A walk of the fields the compilation can see, with the framework's hidden float-bearing value types named**
  (chosen). A declaration's or an expression's type is read field by field: a value type is followed as deep
  as it nests, because a value type carries its state inside itself; a reference type is read where it is
  declared and a field of one is not followed, because that field holds a reference to state of its own, and
  floating point in a class a tier L assembly compiles is reported at the field that declares it. A type's
  inherited fields count, and so does what a generic type holds (`List<Vector3>` is float state exactly as
  `List<double>` already was). Five types are named rather than walked, because the measurement above shows a
  build cannot see their fields: `System.Numerics.Complex`, `System.Runtime.InteropServices.NFloat`,
  `System.Drawing.PointF`, `SizeF` and `RectangleF`. `NFloat` also closes a T2 follow-up: it is a `float` on a
  32-bit machine and a `double` on a 64-bit one, so even its width differs between machines.
- **Report every value type whose fields the build cannot see.** Rejected on the measurement, not on taste:
  that set is `TimeSpan`, `Guid`, `DateTime`, `ReadOnlySpan<T>`, `Span<T>`, `Nullable<T>`,
  `CancellationToken`, `Index`, `Range`, `Rune` *and every struct any other assembly in this repo compiled*,
  including `Fixed64`. `Economicon.Core` and `TestMod` would need a suppression on nearly every line, which
  goal.md's "Clean, without suppression" forbids outright.
- **Keep a list of the framework value types known to hold nothing** and report the rest. Rejected for the
  same reason one step removed: the list would have to hold at least those fourteen framework types plus
  every struct of every referenced assembly a game writes, and a game that reached one the list missed would
  have a build error with no way to answer it.
- **Judge a hidden type by its public surface** (a `float` or `double` in a constructor, a property or an
  operator). Rejected on the measurement: `TimeSpan.TotalSeconds` is a `double` property and
  `BigInteger` has a `BigInteger(double)` constructor, so `TimeSpan` and `BigInteger` would both be reported
  while holding no floating point at all.
**Where it stops, and what it says when it does.** The walk reads eight types deep - nothing in the engine is
more than one (`Fixed64` is a `long`) - and a cycle, which only a malformed assembly could produce once
reference-typed fields are not followed, is stopped by the set of types already walked. Past that depth, and
for `dynamic`, whose type is whatever the game turns out to hand it, the rule reports the declaration as
holding `a type this rule cannot see inside` rather than taking it as clean, with a test for each. What it
does *not* report, by the measurement above: a struct whose floating point is private and which another
assembly compiled. Inside a tier L assembly that is no hole, because the field that declares the floating
point is reported where it is written; across assemblies it is the boundary this rule has, and the five
framework types that fall in it are named instead of walked.
**What it costs the build.** The fast gate is 9.2 s against T7's 10.0 s. One answer per type is kept for the
length of a compilation, so the walk runs once per distinct type rather than once per declaration, and
reference types are only ever read at the declaration itself, which is what keeps the fan-out small.
**Sources:** the three measurements above, run this session from inside
`tests/Economicon.Analyzers.Tests` (a probe file, since removed);
`https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/readonly` (read this session)
for a value type carrying its own data, which is why a struct is followed and a class's field is not;
`src/Economicon.Analyzers/UnchangeableTypes.cs:84-100`, the walk `ECON0102` already does over a struct's
fields, which this one is shaped after; `src/Economicon.Core/Fixed64.Display.cs` and the adversary's probe
quoted in *Adversary round 1* above.

**Follow-ups noticed.**
- A struct with private floating-point fields that a *tier-less* assembly compiled passes **only when its
  state sits in an auto-property**: round 2 emitted a real reference assembly and showed that a declared
  private `float` field and an auto-property's backing field both survive, so both are reported. What stays
  invisible is a value type from a hand-authored reference assembly that the named list does not hold. A rule
  could instead read such a type's public surface and report what it cannot answer for, at the cost of
  reporting `TimeSpan` and `BigInteger` unless both are named.
- `System.Runtime.Intrinsics.Vector64/128/256/512<T>` are hidden value types whose element is a type
  argument, so `Vector128<float>` is reported by the type argument alone and `Vector128<long>` is not
  reported at all. Integer SIMD is design section 5's "review and tests only" and goal.md *Out*.
- A member whose declared type holds floating point reports again where its body hands one back
  (`public Spot Place() => default;` is two reports). Each is true and the fix removes both, as T2's record
  already says of a member whose declared type is floating point itself.

## 2026-12-09: T9 — the generator refuses a log method whose enclosing type is not partial

**What changed.** `LogMethod.WhereItSitsOrWhatItTakes` now reads the types around a log method from the
declaration rather than from the symbol, and checks each one for `partial` beside the check it already did for
genericity. `ECON0111` names the type that lacks it: *the type 'Bench' around it is not partial, so mark every
type around a log method partial*.

**The bug, measured both ways.** Only the type immediately around a partial method has to be partial, so a
log method in a partial type nested inside a non-partial one compiles. `LogMethod.Header` repeats each
enclosing declaration verbatim, so the generated part declared the non-partial enclosing type a second time.
Measured this session by building `Economicon.Core` with such a declaration added, once with the new check
removed and once with it in place (probe file, since removed):

- before: `error CS0101: The namespace 'Economicon.Core' already contains a definition for 'ZzProbeBench'`, at
  `obj/Debug/net10.0/.../Economicon.Core.ZzProbeBench.ZzProbeLog.LogMessages.g.cs(6,21)` — a file the author
  never wrote, with no word about logging;
- after: `error ECON0111: Log method 'Idle' cannot be written: the type 'ZzProbeBench' around it is not
  partial, so mark every type around a log method partial. ...`, at `src/Economicon.Core/ZzProbe.cs(12,38)` —
  the author's own line. `CS8795` (the partial method has no implementation) stands beside it, as it does
  behind every other refusal, and points at the same line.

**Where the check belongs.** Beside the generic-enclosing-type check and not in `Header`, because `Header` is
the writer: by the time it runs the generator has already decided to write a file, and the acceptance for T6
asks for a clear message *instead of* generating something wrong. Reading the enclosing types from the
declaration rather than from the symbol is what makes the refusal and the writer agree — `Header` repeats that
same declaration, so whatever it cannot carry is exactly what is refused here, and nothing else. The symbol
walk it replaces found the same types (every declaration of a partial type carries `partial`, and all of them
carry the same type parameters), so the generic refusals are unchanged; their tests pass untouched.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 43.0s` (build 23.9s, tests (fast) 17.1s,
guard scan 1.9s), no note added by this change. `dotnet test tests/Economicon.Analyzers.Tests`: 267 passed.
New: `Generate_AnEnclosingTypeThatIsNotPartial_SaysSo` and
`Generate_AnEnclosingTypeDeeperUpThatIsNotPartial_SaysSo` (one `ECON0111` naming the type, nothing written, no
`CS0101`), and `Generate_AMethodTwoPartialTypesDeep_WritesAnImplementationThatCompiles` for the allowed shape
more than one level deep. Untouched and passing: `Generate_AMethodInsideAnotherType_...`,
`Generate_AMethodInNoNamespace_...`, `Generate_AMethodOnAGenericType_SaysSo`,
`Generate_AGenericMethod_SaysSo`, the byte-identical test and the zero-byte test.

**Looked at, not only tested.** The two real builds of `Economicon.Core` quoted above: the error an author
actually gets, with its file, line and column, before and after.

**Gate wall time.** The fast gate was `GREEN in 13.1s` at the start of this session and `GREEN in 43.0s` after,
both on the owner's PC — but the second ran while the machine was loaded (build 23.9s against 3.4s incremental
at the start). This change adds no analyzer work: it is one syntax check inside a generator that already walked
those ancestors to write the header.

### A fast test over the gate's limit on macos-latest, fixed in this session

CI run 48287158365 (the push before this session) failed on macos-latest in the full check:
`Over_ARecordStructWithAStringField_IsNotReported: took 1.6s; fast tests must take <= 1s`, inside the nested
gate that `PublicApiGateTests` runs. Cause: it is the first test to compile a `record`, and the compiler writes
a record's `Equals`, `GetHashCode`, `ToString`, `Deconstruct` and copy constructor the first time it meets one —
a cost `CompilerWarmUp`'s own comment says is paid by whichever test meets a construct first. Measured this
session on the owner's PC, with every other warm-up already run (probe file, since removed): a plain struct
2 ms, the first record declaration **72 ms**, the next one **1 ms**. A `readonly record struct` is now in
`CompilerWarmUp.BreaksEveryRule`, and the same first record measures **3 ms**. Nothing about a rule changed and
no test expectation moved.

A separate fast-gate RED earlier in this session was machine load, not this branch: the same tree re-ran
`GREEN in 43.0s` with no change, and the first run's build alone took 81.6s against 23.9s. The slowest fast
test on an idle owner's PC is 0.247 s, so the limit has roughly fourfold headroom there; under about fourfold
load it tips over. That is the gate script's own threshold, which agents may not loosen.

**Follow-ups noticed.**
- `CompilerWarmUp` has to grow a construct every time a test uses a C# shape no earlier test did, and nothing
  tells an author that except a CI failure on the slowest runner. A test that asserted the warm-up source
  covers every construct the suite compiles would catch it here instead.

**CI at the branch's final state.** Run 48293599485
(`https://github.com/TrentonGoins/economicon/actions/runs/48293599485`), the push that carries T9 and the
record warm-up: `success` — `check (ubuntu-latest)`, `check (windows-latest)`, `check (macos-latest)` and
`native-aot` all green. macos-latest is green again, which is the proof the record warm-up fixed the
over-budget fast test. The two runs before it (48292271550 and 48293408024) each failed on windows-latest
alone with `vstest.console process failed to connect to testhost process after 90 seconds ... machine
slowness` — the hosted runner starving a test host, after the full suite had already run 314 s of fixture
builds, not a test failing. The same tree passed on the next run, and the run before them (48291291702, T8)
was green on windows-latest too.

**Follow-up noticed.** The full suite's fixture-build slow tests each spawn `dotnet build`, which on a
two-core hosted Windows runner can keep the next test host from connecting inside vstest's 90 s limit (twice
in three runs above). Running the fixture-build tests in one test project, or serialising the suite's test
hosts, would take the flake out of the branch gate.

## Adversary round 2 (2026-12-09)

**Verdict: SHIP.** Round 2 re-checked round 1's two findings and nothing else, as the finish-goal rules ask.
Its own `pwsh -NoProfile -File scripts/check.ps1 -Full` in its own detached worktree at `2b4bd0f` was
`GREEN in 155.7s`, exit 0, with the same 23 notes T1 to T7 explained and none added by T8 or T9. **No
findings.** No suppression, `#pragma`, `SuppressMessage`, `NoWarn`, lowered severity, loosened budget,
re-recorded baseline or removed, renamed or skipped test appears anywhere in `1204c8c~1..HEAD`, and only
`src/`, `tests/` and `work/` files are touched by the two fixes.

**Round 1 finding 1 (T8, `ECON0100` blind to floating point held inside another type): fixed.** Round 1's own
probe now reports: a tier L class with two `System.Numerics.Vector3` fields and `this._from + this._towards`
plus `Vector3.Normalize(...)` built with `0 Warning(s) 0 Error(s)` before and now gives `error ECON0100` on
each field, on the arithmetic and on both return types, naming the type and the field it holds float in.
`Vector2`, `Vector4`, `Quaternion`, `Matrix3x2`, `Matrix4x4`, `Plane`, `Complex`, `NFloat`, a struct with a
`float` field and a class inheriting `protected float` all report too. Nothing round 1 found working
regressed: `dotnet build Economicon.slnx` is `0 Warning(s) 0 Error(s)` with `Fixed64.Display.cs` untouched,
and tier A and a project with no tier still report nothing. It probed the cross-assembly case harder than our
tests do, emitting a reference assembly with `new EmitOptions(metadataOnly: true, includePrivateMembers:
false)` — what `ProduceReferenceAssembly` does — and both a private `float` field and a `public float X { get;
}` backing field survived and were reported, so finding 1's "any struct a game or mod compiles in a non-tier
assembly" clause holds in practice and not only for the public-field shape. That measurement corrected two
lines of the T8 record, fixed above.

**Round 1 finding 2 (T9, a non-partial enclosing type): fixed.** A real build of `Economicon.Cli` with three
probe shapes gives `ECON0111` naming `AdvOneLevel` and `AdvMiddle` (one level and two levels up) at the
author's own line, with `CS8795` beside it and **no `CS0101`**; the all-partial three-deep shape generates its
implementation as before. The byte-identical line test, the zero-byte allocation test
(`DiagLoadTests.RunTick_AfterWarmUp_AllocatesNothing`) and all 267 analyzer tests pass.

**Mutations planted, all caught.** Dropping the inherited-field walk (1 fast test fails), not reading struct
fields (18 fail), deleting the `partial` check (2 fail), checking only the immediate enclosing type (2 fail).
One mutation — removing `System.Numerics.Complex` from `FloatingPointType.HiddenFloatBearing` — leaves all 267
*fast* tests green and is caught only by the slow `FloatingPointInTierLBuildTests`, because the in-memory
compilation references implementation assemblies where `Complex`'s private doubles are visible. That is the
design the T8 record already states, and `-Full` and CI run the slow tier, so nothing is unprotected; worth
knowing that the fast gate alone does not protect the named-type list.

**Follow-ups round 2 added (not tasks: the goal's own use does not reach them).**
- Inert tier L state that reaches floating point only through a *reference* compiled in a tier-less assembly
  (a tier L field of a class holding a class with a `float`) is not reported — the walk's recorded boundary,
  since a reference type is read where it is declared. Any tier L *read* of that float is caught, but a
  snapshot or a hash of such state would not be.
- A float-bearing value type whose fields a hand-authored reference assembly strips and that
  `HiddenFloatBearing` does not name would pass silently, with no way for the rule to tell it from a clean
  struct. The alternatives were rejected with measurements in the T8 decision record, so this is the
  mechanism's accepted boundary.

**Nothing disagreed with.** Round 2 left no blocking finding and no owner question.

## 2026-12-09: CI at the branch's final state — the Windows job's test host, status "needs owner"

**What happened.** `pwsh -NoProfile -File scripts/check.ps1 -Full` is green on this PC (`GREEN in 167.9s`,
build 16.8s, tests (all) 149.4s, guard scan 1.7s, exit 0, the 23 notes T1 to T7 explained) and the adversary's
own `-Full` in its own worktree at `2b4bd0f` was green too. On CI, `check (ubuntu-latest)`,
`check (macos-latest)` and `native-aot` are green at the branch head; `check (windows-latest)` fails.

**Always the same cause, and never a test.** Every Windows failure on this branch is
`test host: vstest.console process failed to connect to testhost process after 90 seconds ... The process
with id N was still running when this message was reported`, after 314 to 374 s of `tests (all)`. No
assertion, no `error ECON`, no `error CS` appears in any of them. Across the six runs since T9 landed the
Windows job failed four times and passed twice on the same code
(`48292271550` fail, `48293408024` fail, `48293599485` pass, `48294823447` pass, `48295144706` fail,
`48297856428` fail — the last two differ from the pass before them by `status.md` text alone), so it is the
runner, not the branch: the full suite's fixture-build slow tests each spawn `dotnet build`, and on a two-core
hosted Windows runner that starves the next test host inside vstest's 90 s connect limit. The follow-up was
already recorded at T8.

**Why it is the owner's.** This is round 2, which may add no tasks (finish-goal step 4), and `gh run rerun` is
outside the `gh` set an agent may run, so neither the fix nor a re-run is mine to do in this session. The
goal's last *Done when* item asks for all four CI jobs green, so the goal goes to the owner as **needs
owner** on that item alone. Two ways out, for the owner to pick: re-run the Windows job (it passes about one
run in three), or a follow-up goal that takes the flake out — `VSTEST_CONNECTION_TIMEOUT` raised for the CI
step, the fixture-build tests gathered into one test project, or the suite's test hosts serialised. CI is a
file agents may change with a reason, so that follow-up needs no grant; it needs a goal.

