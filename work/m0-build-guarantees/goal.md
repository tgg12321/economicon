# The build proves its own guarantees: tier stamp, banned-call tests, declared public API, NativeAOT job

- **Status:** approved
- **Size:** feature
- **Created:** 2026-12-05 by Claude from the approved epic, under the owner's delegation of that day (he stepped away and asked for the work to continue without him)
- **Amended:** 2026-12-05 by the owner: the public API check is Microsoft's public-API analyzer with declared API files, not a golden file written with Verify
- **Parent:** m0-foundations
- **Repo:** economicon

## For the owner
**Name:** The build catches rule-breaking code
**Summary:** The engine promises that game logic runs the same on every machine, that games and mods get a clear, stable set of features to build on, and that it works as the build games ship as. This makes the build check each promise, so breaking one fails at once.
**You'll get:**
- Code that could differ between machines fails to build
- Changes to what games and mods can use are flagged for review
- The build games ship as is made and checked on GitHub on every change

## Why
The engine promises that simulation assemblies are deterministic by construction, that mods and games compile
against a visible public API, and that the code stays AOT-compatible (design §5, §12, principle 8). Today the
banned-symbol lists exist but no test shows a banned call fails the build, the tier of an assembly cannot be
read at run time, a public API change is invisible, and nothing publishes with NativeAOT. This goal makes each
promise something the build or CI proves. It is the first child of the `m0-foundations` epic and the first real
run of the autopilot.

## Done when
- [ ] A slow-tier test builds a tier L project containing a call listed in `quality/BannedSymbols.Sim.txt` and
      the build fails with RS0030 naming the symbol; the same source in a project with no tier builds. A call
      listed in `quality/BannedSymbols.txt` fails in both.
- [ ] Every assembly built with `<EconomiconSimTier>` carries `[SimAssembly]` with its tier: a test reads `L`
      from `Economicon.Core` and finds no stamp on an assembly built without the property.
- [ ] `econ info --json` exits 0 and prints one JSON object with the engine name, the contract version and each
      engine assembly with its tier (`Economicon.Core`: `L`; `econ`: none). An unknown verb still exits 2.
- [ ] With a public type or member added to, removed from or changed in `Economicon.Core` and the declared
      API files (`PublicAPI.*.txt`) untouched, `check.ps1` exits 1 and names the symbol; with the change
      reverted it exits 0.
- [ ] CI has a job that publishes `econ` with NativeAOT (trim and AOT warnings are errors), runs
      `info --json` on the published binary, and fails unless the output is byte-identical to the JIT build's
      on the same runner.
- [ ] In `../tradegame-game`, `dotnet build TradeGame.Game.slnx -p:EngineRoot=<this worktree>/` and
      `dotnet test TradeGame.Game.slnx -p:EngineRoot=<this worktree>/` succeed, with no file in that repo
      changed.
- [ ] CI on the goal branch is green: the three OS jobs and the NativeAOT job.
- [ ] `check.ps1` without `-Full` finishes in at most 6 s on the owner's PC (three runs recorded in
      progress.md); every test that runs a build is in the slow tier.

## Scope
**In:** the `[SimAssembly]` attribute and its stamp; `econ info --json`; the banned-symbol build tests; the
declared public API of `Economicon.Core`, checked by the build; the NativeAOT publish job; keeping `tradegame-game` building.

**Out:**
- Logging, metrics, profiling and the diagnostics verb (`m0-diagnostics`).
- The `Economicon.Analyzers` project and custom analyzers (M1).
- Comparing state hashes between JIT and NativeAOT or across platforms (M1).
- Any other `econ` verb, including `help --json` (M2).
- Changing what the banned-symbol lists contain.
- Declared public API files for `econ` or any assembly other than `Economicon.Core`.
- Any commit in `tradegame-game`.

## Decisions already made
- **The tier comes from `<EconomiconSimTier>` and the build stamps it** as an assembly attribute the engine
  can read at run time (design §5). The attribute is a public type in `Economicon.Core`.
- **The public API check is `Microsoft.CodeAnalysis.PublicApiAnalyzers`** (owner, 2026-12-05; design §12 is
  amended; the package is in `quality/Packages.props`). `Economicon.Core` declares its public API in
  `PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`, and an undeclared, removed or changed public member
  is a build error. The hand-written lister, its tests, the `.verified.txt` file and the `Verify.NUnit`
  reference are removed; the owner approved deleting those tests. No rule of the analyzer is suppressed.
- **No `Economicon.Analyzers` project**: the banned-API rules stay in the `BannedApiAnalyzers` package and the
  two `quality/` lists (owner, in the epic).
- **JIT and NativeAOT are compared on `info --json` output**, so that output carries nothing that differs
  between the two (owner, in the epic: no state hashes until M1).
- **The banned-call tests build real projects with the repo's real quality settings**, so they prove the lists
  are wired, not just that the analyzer works. Those projects are not part of `Economicon.slnx`.
- **`Economicon.Core` stays tier L; `econ` has no tier.**
- **JSON is written without reflection** (source-generated `System.Text.Json` or a hand-written writer;
  principle 8). Exit codes follow design §9: 0 ok, 2 usage error.
- **Implementation choices are researched** (workflow doc, *Decide with evidence*): at least how the stamp is
  generated, how a test runs and inspects a build, and how the public API analyzer is wired each get a decision record.

## Approach
Prove each guarantee from the outside, the way CI or a mod author would meet it: real builds of small projects
under the real settings, the real gate script, the published binary. Rejected: testing the analyzer
configuration in-process (it would pass even if the settings were never wired into the build); generating the
stamp with a source generator (needs the analyzers project, which is out of scope).

## Performance
Nothing here runs per tick or per frame. The budget is the developer loop: the fast gate (`check.ps1` without
`-Full`) stays at or under 6 s on the owner's PC (about 3 s today), and the build-running tests, which are slow
by nature, live in the slow tier and add at most 90 s to `check.ps1 -Full`. The last *Done when* item proves
the first number; record the second in progress.md.

## Moddability
Not applicable: build, CI and tooling, with no content. What a C# mod will meet in M6 is the same stamp and the
same bans, and they are proven here on projects outside the solution, which is how a mod is built.

## Agents decide / owner decides
**Agents decide (record the choice in progress.md):** naming and file layout; how the stamp is generated; how
the tests create, build and clean up their projects; the shape of the `info --json` object beyond the fields
listed; which runner the NativeAOT job uses; whether `econ` gets its own test project.
**Owner decides (park in questions.md):** any owner-controlled file not granted below; changing an existing
line in a granted file; a new package; anything that weakens a check; a departure from the design doc.

## Owner files this goal may change
- `quality/Economicon.props`: generate the `[SimAssembly]` stamp from `<EconomiconSimTier>`; wire the public API analyzer, if the decision record puts it there; fail the build with `ECON0001` when a project sets a sim tier without referencing `Economicon.Core` (ratified by the owner on 2026-12-05)
- `.github/workflows/ci.yml`: add the NativeAOT publish job
- `tests/**/*.verified.txt`: the public API golden file (now removed)
- `src/**/PublicAPI.*.txt`: declare the public API of `Economicon.Core`

## Risks and unknowns
- First real autopilot run: if the workflow itself misbehaves, say so in progress.md instead of working
  around it.
- The stamp under NativeAOT: trimming may drop or hide assembly attributes. Prove early that the published
  binary reports the tier (spike).
- A granted file is still held to the build guards: an added line in `quality/Economicon.props` that mentions
  an analysis setting, an `<Import>` or `EconomiconQualityDir` turns the gate red. Generate the stamp without
  them, or park the question.
- The analyzer package carries more rules than the two that report an undeclared or removed API. If one fires
  on existing code and cannot be met by changing the code, park it; do not suppress it.
- Building a project inside a test can be slow or leave processes behind: bound every build with a timeout.
- `tradegame-game` shares the engine's build settings: check it before the stamp is finished, not after.

## How the owner will check it
1. `pwsh scripts/check.ps1 -Full`: green.
2. `dotnet run --project src/Economicon.Cli -- info --json`: `Economicon.Core` shows tier `L`.
3. Add a public constant to `EngineInfo`, run `pwsh scripts/check.ps1`: red, naming it. Revert.
4. Add `var now = DateTime.Now;` to a method in `Economicon.Core` and build: RS0030. Revert.
5. The pull request's checks: three OS jobs and the NativeAOT job, all green.
