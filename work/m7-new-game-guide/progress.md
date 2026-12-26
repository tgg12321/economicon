# Progress: m7-new-game-guide

## 2026-12-25 - Orchestrator: how to work here

- `m7-idle-game` and `m6-mod-sdk` are on main. A screen's mouse, keys and typing go through
  `src/Economicon.UI/ScreenInput.cs`, the way `samples/IdleGame.Run` sets it as its input step; use it in the starter.
- `m7-release-build` and `m7-idle-mods` are finished or nearly so and not yet on main: the starter should not need them.
  Do not change `tradegame-game`.
- `docs/agents/`, `.claude/` and `scripts/` are process files and stay as they are.
- Up to five other agents share this PC. Pass `-m:8` to every build and test you start: without it one build takes a
  helper per processor and the PC runs out of memory. A build that a test starts takes
  `DotnetBuild.AtMostTheHelpersAllowed`.
- Before deleting a folder recursively, resolve it to an absolute path, list what is in it, and delete only what you
  made; stop and ask if it holds anything you do not recognise.

## 2026-12-25 - Planned 8 tasks

Eight tasks, in the order a reader meets the work: the one command and the folder it writes (T1), the
starter's pack and module (T2), its screen (T3), the created repo's own checks and CI (T4), the guide's
harness and first steps (T5), its remaining steps (T6), the engine update page and its test (T7), the map of
the engine and the last sweep (T8). Each leaves a created folder that goes one step further, so no task is a
layer nobody can run.

What the plan is built on, read this session:

- `../tradegame-game` is the shape a game on this engine has today: `Directory.Build.props` finds the engine by
  walking up for a folder named `economicon` and imports `quality/Economicon.props` from it,
  `Directory.Packages.props` imports `quality/Packages.props`, `scripts/check.ps1` forwards to the engine's
  gate, `engine-version.txt` pins one engine commit, and `.github/workflows/check.yml` checks both repos out
  side by side at that commit. `CLAUDE.md` there points at the engine's shared agent guidance with `@` rather
  than copying it.
- The mod kit (`src/Economicon.ModSdk/Economicon.ModSdk.csproj`) is compile-only
  (`ProjectReference ... ExcludeAssets="runtime"`) and carries Sim, Content and Core alone. A game needs Host,
  Render, UI, Platform, Audio and Persistence at run time, with SDL's native libraries beside them, and
  publishing packages is out of this goal's scope, so the mod kit cannot be the way the starter reaches the
  engine. T1 records the comparison goal.md asks for.
- The test infrastructure a created folder is built with already exists in
  `tests/Economicon.Quality.Tests`: `FixtureGame` (a game outside the solution, with the `EngineRoot` and
  trailing-slash traps already solved), `RepoCopy`, `ScratchFolder`, `DotnetBuild`, `Command`, `CiWorkflow`,
  `PackedFeed`. `GameOutsideTheSolutionTests` is the pattern T1's slow test follows; a plain `starter`
  fixture should extend these rather than grow a second set.

Planning decisions:

- **Where the starter's files live is constrained by the guard, not by taste.** `quality/protected-paths.txt`
  matches `(^|/)scripts/`, `(^|/)\.claude/`, `(^|/)claude(\.local)?\.md$` and `(^|/)(license|cla\.md)$`
  anywhere in a path, so a template committed as `starter/scripts/check.ps1` or `starter/CLAUDE.md` is a
  process-file write: the hook asks the owner and `check.ps1` is red on this branch. The starter's files must
  therefore be committed under names the guard does not match (a template folder with a manifest mapping each
  template to the path it is written to, or strings in the verb's own source). T1 chooses and records which.
  A second reason points the same way: a committed `.csproj` referencing `$(EngineRoot)` would be a project
  the engine's own solution and gate try to build.
- **The create command is a CLI verb, not a script.** `scripts/` is a process file, and the visibility rule
  wants `--json` and documented exit codes, which `Verbs.cs` gives for free: the verb and its help entry are
  one table there, so help cannot drift from the dispatch.
- **Outcome 6 is confirmed at finish**, except `tradegame-game`'s gate, which nothing else in the plan would
  run: that is T8's last criterion. The full gate and CI on three systems are `finish-goal`'s single
  confirmation. Whether the local full check is also needed is `finish-goal`'s call: this goal changes no
  engine render file, but what it creates draws.
- **T7 and T8 are small** (three and four criteria). They are ordered next to each other so one session may
  take both.
