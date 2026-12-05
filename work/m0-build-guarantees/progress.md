# Progress

## 2026-12-05: Planned 9 tasks

Read goal.md, the parent epic, design sections 5, 9 and 12, `quality/`, `scripts/check.ps1`, the CI workflow, the
two source projects and `../tradegame-game`'s build files.

- **Order.** The stamp first (T1), because everything else reads it and tier L fixture projects need it to
  compile. Then `econ info --json` (T2) and straight after it the NativeAOT spike (T3), the goal's main
  unknown. The banned-call builds (T4, T5), the API golden test and its gate proof (T6, T7), the CI job (T8)
  and the final measurements (T9) follow.
- **Risks to early tasks.** The stamp under NativeAOT is T3. `tradegame-game` is checked in T1, as soon as
  `quality/Economicon.props` changes, and again in T9. Build timeouts are a criterion of T4.
- **Owner files.** T1 edits `quality/Economicon.props`, T6 adds the golden file, T3 (only if the spike has to
  run in CI) and T8 edit `.github/workflows/ci.yml`. Nothing else owner-controlled is touched.
- **Found while planning.** `tradegame-game` sets no `<EconomiconSimTier>` today, so the stamp reaches it only
  through the shared props file. Its `Directory.Packages.props` reads `Packages.props` from the main
  `economicon` checkout whatever `EngineRoot` says; that is harmless here because this goal adds no package.
- **plan.json has a `notes` field per task** (the outcome it serves, granted owner files, traps). The
  autopilot's contract check covers `id`, `title`, `acceptance` and `depends`; `notes` is guidance only.
- Two planning assumptions are logged in questions.md (A1, A2). Nothing is parked for the owner.
- **Workflow shakedown.** This is the first real autopilot run: any misbehaviour of the workflow itself is
  written up here, not worked around.

## 2026-12-05: T1 — tiered assemblies carry `[SimAssembly]`

**What changed** (start `c1c7499`, code in `9fd08a2`)
- `src/Economicon.Core/SimTier.cs`: public enum `SimTier { L, A }`.
- `src/Economicon.Core/SimAssemblyAttribute.cs`: public sealed assembly attribute with one `Tier` property.
- `quality/Economicon.props` (granted): seven added lines inside the existing
  `Condition="'$(EconomiconSimTier)' != ''"` item group, an `<AssemblyAttribute>` item. No existing line changed.
- `tests/Economicon.Core.Tests/SimAssemblyAttributeTests.cs`: two fast tests.

### Decision: how is the tier stamp generated, and what is the shape of its argument? (T1, 2026-12-05)
**Options (generation):**
1. *An `<AssemblyAttribute>` item in `quality/Economicon.props`.* The SDK already turns these items into
   `obj/<project>.AssemblyInfo.cs`: `Microsoft.NET.GenerateAssemblyInfo.targets` (SDK 10.0.404, lines 172-202)
   hashes `@(AssemblyAttribute)` identity and `_Parameter1..8` into a cache file, so a changed tier regenerates
   the file, and passes the items to the `WriteCodeFragment` task. Cost: one item, no target, nothing to keep
   incremental ourselves. The generated file carries the SDK's auto-generated header, so analyzers skip it, and
   it lives in `obj/`, so the guard scan's "generated-code files" rule (tracked files only) never sees it.
2. *Our own target that writes a `.cs` file and adds it to `Compile`.* Would repeat by hand what those SDK
   lines do (inputs hash, `WriteLinesToFile`, `Compile` include before `CoreCompile`), for the same output.
   More MSBuild in an owner file, more to get wrong, no gain.
3. *A source generator.* Rejected in goal.md (needs the analyzers project, out of scope).

**Options (argument shape):**
- *String, `[SimAssembly("L")]`.* The default: the Microsoft docs say parameter values are quoted as strings
  unless told otherwise. Any text builds, so `<EconomiconSimTier>l</EconomiconSimTier>` or `Lockstep` would
  switch on the bans and stamp a tier nothing recognises; every reader would have to parse and validate.
- *Enum literal, `[SimAssembly(SimTier.L)]`,* through `_Parameter1_IsLiteral` ("interpret the parameter value
  text as is, without surrounding with quotes", MSBuild 17.7 or later; we are on SDK 10). The compiler checks
  the tier: measured below, an unknown tier is a build error. Readers get a typed value.
- *`_Parameter1_TypeName`.* The docs describe it for types the task can name (their example is `System.Type`);
  they do not say it reaches an enum defined in the project being compiled, and the task runs before that
  enum exists as a loadable type. Not pursued: the literal form needs no type lookup.

**Sources (opened this session):**
- https://learn.microsoft.com/en-us/visualstudio/msbuild/writecodefragment-task (`_TypeName`, `_IsLiteral`,
  "In MSBuild 17.7 or later", "isn't supported in F#", literal syntax "is therefore language-specific").
- https://learn.microsoft.com/en-us/dotnet/standard/assembly/set-attributes-project-file (`<AssemblyAttribute>`
  items "tell the SDK what type of attribute to create"; `_Parameter1` maps to the constructor).
- https://learn.microsoft.com/en-us/dotnet/core/project-sdk/msbuild-props (`GeneratedAssemblyInfoFile` defaults
  to `[project-name].AssemblyInfo.[cs|vb]` in `obj`; `GenerateAssemblyInfo` defaults to `true`).
- `C:\Program Files\dotnet\sdk\10.0.404\Sdks\Microsoft.NET.Sdk\targets\Microsoft.NET.GenerateAssemblyInfo.targets`.
- Experiments on this PC (SDK 10.0.404), all on `src/Economicon.Core`:
  - normal build: `obj/Debug/net10.0/Economicon.Core.AssemblyInfo.cs` holds
    `[assembly: Economicon.Core.SimAssemblyAttribute(Economicon.Core.SimTier.L)]`; the test project's
    generated file has no `SimAssembly` line.
  - `dotnet build src/Economicon.Core -p:EconomiconSimTier=X`: exit 1,
    `Economicon.Core.AssemblyInfo.cs(13,73): error CS0117: 'SimTier' does not contain a definition for 'X'`.
  - `-p:EconomiconSimTier=A`: exit 0, generated line ends `SimTier.A`.

**Chosen:** option 1 with the enum literal. It is the least build logic, it is the SDK's documented path, and
the tier is checked by the compiler instead of by every reader. The enum members are named `L` and `A`
because the literal is `SimTier.$(EconomiconSimTier)`: the member names are the values the design doc and
every project file already use. Consequences, accepted:
- A tiered assembly must reference `Economicon.Core` (the plan already says so); without it the generated line
  does not compile. Not run here: T4's tier L fixture is the first project that will meet it.
- The literal is C# syntax and the docs say `_IsLiteral` is not supported in F#. The engine and its mods are C#.
- The unknown-tier error points at a generated file. It names `SimTier` and the bad value, which is enough to
  find the project property, but nothing in the suite proves it yet: appended as T10.

**Evidence**
- Red: `Stamp_OnEconomiconCore_IsTierL` failed with `Expected: L  But was: null` before the props change.
- `Stamp_OnAssemblyBuiltWithoutATier_IsAbsent` passes from the start (nothing stamps an untiered assembly), so
  it was shown able to fail: `dotnet test tests/Economicon.Core.Tests -p:EconomiconSimTier=L` gave
  `Expected: null  But was: <Economicon.Core.SimAssemblyAttribute>`. Rebuilt normally afterwards.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 2.7s`. `-Full`: `[ok] build 1.1s`,
  `[ok] tests (all) 1.6s`, `[ok] guard scan 0.4s`, `GREEN in 3.0s`.
- `tradegame-game` (on `main`, nothing changed there), run from `../tradegame-game`:
  - `dotnet build TradeGame.Game.slnx -p:EngineRoot=C:/Users/Trenton/source/repos/economicon--m0-build-guarantees/`
    → `Build succeeded.  0 Warning(s)  0 Error(s)`, exit 0.
  - `dotnet test TradeGame.Game.slnx -p:EngineRoot=C:/Users/Trenton/source/repos/economicon--m0-build-guarantees/`
    → `Passed!  - Failed: 0, Passed: 1, Skipped: 0, Total: 1 - Game.Tests.dll (net10.0)`, exit 0.
  - `git -C ../tradegame-game status --porcelain` → nothing.
- **Looked at** (no `econ` verb shows the tier until T2, so the built files were read directly with a
  throwaway .NET 10 script in a temp folder, since removed): `Economicon.Core.dll` in both
  `src/Economicon.Cli/bin/Debug/net10.0` and `tradegame-game/src/Game/bin/Debug/net10.0` reports
  `[Economicon.Core.SimAssemblyAttribute((Economicon.Core.SimTier)0)]` (0 is `L`); `econ.dll` and
  `tradegame.dll` report no stamp.

**Follow-ups**
- T10 appended: a build test that an unknown tier fails the build (uses T4's harness).
- PowerShell 7 here runs on .NET 9 and cannot reflect over the net10 assemblies; inspecting a build from a
  script needs `dotnet`, not `pwsh` reflection. Relevant to T4's "inspect a build" decision.
- Workflow shakedown: nothing misbehaved in this task.

**Review:** `reviewer` on `c1c7499..8cfc41e`: PASS, check `GREEN in 2.4s` (`-Full`). It re-ran both stamp tests
to failure, the unknown-tier build and the `tradegame-game` commands. Two optional findings: the unknown-tier
claim has no test in the suite (carried as T10), and this entry said eight added lines where the diff has
seven (corrected).
