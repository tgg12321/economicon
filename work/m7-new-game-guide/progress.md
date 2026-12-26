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

## 2026-12-25 - T1: `econ new-game` writes a game folder that builds against the engine

`econ new-game <folder> [--json]` writes a game of the shape `../tradegame-game` has - `Game.slnx`,
`Directory.Build.props`, `Directory.Packages.props`, `src/Game/Game.csproj`, `src/Game/Program.cs` and a
`README.md` - prints the folder and every file it wrote, and refuses before writing anything where the folder
already holds files, is a file, or sits inside an engine checkout. The starter's six files are templates
embedded in the binary; `GameStarter.Files` is the one list that names each template and the path a created
game holds it at.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1` → `GREEN in 119.7s` (build 5.5s, fast tests 107.2s,
guard scan 6.9s). New fast tests: `NewGameCommandTests` (16 cases: the whole manifest written, the text and
JSON reports, the line feed, an empty folder, a folder that holds a file, a folder that holds a folder, a
fabricated engine checkout, this checkout, no folder, an unknown option, a path the system cannot make, a
file under that name, every file non-empty, the build props that find the engine). Three rows added to
`EveryExitCodeTests` (0, 2, 3), which fails if a verb declares a code no row reaches. Slow test:
`NewGameBuildsTests.TheFolderItWrote_BuiltInRelease_ShipsTheEngineBesideTheGame` → passed in 19 s. `econ
help` and `econ help --json` carry the verb by construction (one table is both the dispatch and the help),
and `HelpAgreesWithTheBinaryTests` now covers it through `EveryVerb`.

**Looked at it, not only the tests.** Ran the built `econ new-game` into a temp folder: it printed the six
files and the README line; `--json` printed
`{"folder":"...","files":["Directory.Build.props","Directory.Packages.props","Game.slnx","README.md","src/Game/Game.csproj","src/Game/Program.cs"]}`.
`econ help` prints the verb with its option and its three exit codes, and the `help --json` entry carries the
same summary, option and codes. Pointed it at a folder in this checkout and got the refusal naming
`Economicon.slnx`. Checked the written files on disk: six files, LF endings on Windows.

### Decision: where the starter's files live in this repo (T1, 2026-12-25)

**Options:**
- *Template files committed under the paths a created game holds them at* (`starter/scripts/check.ps1`,
  `starter/CLAUDE.md`, `starter/Directory.Build.props`). `quality/protected-paths.txt` matches
  `(^|/)scripts/`, `(^|/)\.claude/`, `(^|/)claude(\.local)?\.md$` and `(^|/)(license|cla\.md)$` anywhere in a
  path, so from T4 on those are process-file writes: the hook asks the owner and `check.ps1` is red on this
  branch. Read this session: `tests/Economicon.Quality.Tests/ShippedPackageSettingsTests.cs:21,75-84` takes
  every `*.csproj`, `*.props` and `*.targets` in the repo bar `bin, obj, artifacts, tmp, .git` as one of the
  repository's own build files, and `scripts/check.ps1:47` picks the first root `*.slnx` as the solution to
  gate. A committed `Game.csproj` or `Directory.Build.props` would join those sets.
- *The templates as C# raw string literals beside the verb.* No path the guard matches and no build file
  changing, which is why `tests/Economicon.Quality.Tests/FixtureGame.cs:44-59` does it for its one-file
  program. But `scripts/check.ps1:42,380-388` fails any `.cs` under `src/` over 400 lines, counting
  raw-string lines, and by T6 the starter is a pack, a module, a screen, a check script, a CI workflow and
  agent instructions - several hundred lines that would have to be split across files by line count rather
  than by responsibility. Raw text scans over `src/**/*.cs` would read the template's lines as the engine's
  own: `InterfaceKeysStayInThePackTests.cs:69` fails a `.cs` holding an interface action ID beside
  `\bKey\.[A-Z]\w*`, which T3's screen template would, and `check.ps1:212-256` reads added `.cs` lines for
  suppressions and skipped tests whatever quotes they sit in.
- *Template files under names the guard and the repo's own scans do not match, with a manifest naming the
  destination.* Every scan above is keyed on an extension: `.cs`, `.csproj`, `.props`, `.targets`, `.slnx`.
  A `.template` suffix is outside all of them, and `GameStarter.Files` carries the path each template takes
  in a created game.

**Sources:** `quality/protected-paths.txt`; `scripts/check.ps1:42,47,212-256,380-388`;
`tests/Economicon.Quality.Tests/ShippedPackageSettingsTests.cs:21,75-84`;
`tests/Economicon.Quality.Tests/EngineSource.cs:13-24` (every file of any extension under `src/`);
`tests/Economicon.Quality.Tests/InterfaceKeysStayInThePackTests.cs:69`;
`tests/Economicon.Quality.Tests/FixtureGame.cs:44-59`; `../tradegame-game/Directory.Build.props`,
`Directory.Packages.props`, `src/Game/Game.csproj` and `TradeGame.Game.slnx`, read this session.

**Chosen:** template files in `src/Economicon.Cli/starter/`, each named `<file>.template`, embedded in the
binary as resources and mapped to a destination path by `GameStarter.Files`. It keeps the starter readable as
a repo rather than as string constants, it stays outside every path rule and extension-keyed scan above, and
it scales to the pack, module, screen, check script and CI workflow T2 to T4 add without a 400-line file or a
process-file write. Reversing it means moving the template text into C# and splitting those files by line
count.

### Decision: how a created game is written where econ was published (T1, 2026-12-25)

**Options:**
- *Embedded resources.* `Assembly.GetManifestResourceStream` reads them out of the assembly itself, so a game
  is created wherever `econ` was published and a template cannot go missing beside the binary.
- *Content files copied beside the binary*, the way the engine's scenarios and packs travel
  (`src/Economicon.Cli/Economicon.Cli.csproj`, the `Content` lines). Those are content a load order reads and
  a mod may replace, which is why they are loose; a starter template is neither.

**Sources:** the `Content` lines of `src/Economicon.Cli/Economicon.Cli.csproj`, read this session;
Microsoft's `EmbeddedResource` metadata reference
(https://learn.microsoft.com/visualstudio/msbuild/common-msbuild-project-items#embeddedresource).

**Chosen:** embedded resources, with `LogicalName="starter/%(Filename)%(Extension)"`. Measured on the way:
`WithCulture="false"` is needed. Without it MSBuild read `cs` in `Program.cs.template` as the Czech culture
and compiled it into `cs/econ.resources.dll` as a satellite assembly instead of embedding it, so a created
game came out with no `Program.cs` at all. `NewGame_WritesEveryFileOfTheManifestWithSomethingInIt` is the
test that caught it and fails again if the metadata is dropped.

### Other choices

- Chose the verb name `new-game` over `new`: it says what it makes in `econ help`, and the table already
  holds hyphenated verbs (`compare-pictures`, `hash-trail`).
- Chose one neutral name for everything the starter writes (`Game.slnx`, `src/Game`, namespace `Game`,
  assembly `game`) over deriving names from the folder: the folder name is the player's and may be anything
  (`2048`, `my game`), and deriving a namespace from it would need rules for every such case. The README's
  last section says which five places to change to rename it.
- Chose an engine checkout recognised by `Economicon.slnx` walked up from the target folder, the same marker
  the created game's own build props walk up for, over anything about where `econ` itself sits: `econ` may be
  published anywhere, and the marker is the one the game will use.
- Chose the guarded `Condition="'$(EngineRoot)' == ''"` form in the starter's build props, as
  `../tradegame-game` has it, over `FixtureGame`'s unconditional form. The ambient `EngineRoot` that form
  guards against belongs to this repo's own fixtures (`FixtureGame.cs`); a created game is outside it, and
  the guarded form is what lets `-p:EngineRoot=` point a build at a worktree.
- The slow test puts the engine copy under a junction named `economicon` beside the game, so the build proves
  the starter's own walk-up and not a `-p:EngineRoot=` the test supplied. `LinkedFolder.AtAsync` is the
  existing helper widened by one parameter to allow a chosen link name.

### Notes for review this change adds

- `src/Economicon.Cli/Economicon.Cli.csproj`: an `EmbeddedResource` line for the starter's templates. The
  verb has to carry the files it writes; the comment beside it says why `WithCulture` is off.

### Follow-ups

- The starter's project sets no GC or PGO properties, which `../tradegame-game/src/Game/Game.csproj` does
  (`ServerGarbageCollection`, `ConcurrentGarbageCollection`, `TieredPGO`). They belong with the host T3 adds,
  where a frame can be measured; nothing in T1 would show their effect.
- A created game gets no `global.json`, so it builds with the newest SDK on the machine rather than the one
  the engine pins. T4 sets the created repo's checks and CI up and is where the pin belongs.
