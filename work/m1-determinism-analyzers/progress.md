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

**What changed.** `src/Economicon.Analyzers` (netstandard2.0) and `tests/Economicon.Analyzers.Tests` exist,
are in `Economicon.slnx`, and build under the shared settings. `quality/Packages.props` gains
`Microsoft.CodeAnalysis.CSharp` 5.0.0 and nothing else; `quality/Economicon.props` gains one `ItemGroup` that
hands the analyzer assembly to the compiler of every project these settings reach, and nothing else. Neither
added line names an analysis setting, so the guard scan passes. The analyzer assembly ships the tier reader
every rule needs (`SimTierOfAssembly`) with its tests.

**What is not done.** The `async` rule itself. It was written, measured working, and then taken back out: the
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
- Fast gate before the analyzers: `GREEN in 6.6s` (build 1.9s, tests 4.3s, guard 0.5s). After:
  `GREEN in 7.2s` (build 2.1s, tests 4.5s, guard 0.5s) — about 0.6 s, which the workflow doc counts as
  seconds, not minutes.
- `../tradegame-game` with `EngineRoot` pointing at this worktree, `check.ps1 -Full`: `GREEN in 9.1s`
  (build 7.1s, tests 1.8s, guard 0.2s), `git status --porcelain` empty in that repo afterwards, and
  `src/Economicon.Analyzers/bin/Release/netstandard2.0/Economicon.Analyzers.dll` in this worktree afterwards,
  so the game's Release build really did build and load this worktree's analyzer assembly.
- CI on the goal branch: run 48232927966 on commit `fb19d3c` (link at the end of this entry).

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
**Chosen:** the `ProjectReference` form, conditioned on
`!$(MSBuildProjectName.StartsWith('Economicon.Analyzers'))`. That one condition keeps the assembly from
carrying its own rules and keeps its test project, which references it as a library, from naming the same
project twice as a `ProjectReference`. Measured: an assembly passed to the compiler with `-analyzer:` that
contains no analyzer type is silent (no CS8033 or anything else), which is why the wiring could be landed
green ahead of the rules.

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
