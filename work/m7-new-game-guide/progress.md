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

## 2026-12-26, T2: the starter's one pack, one module, one store and one system

The game `econ new-game` writes is now a simulation, not a greeting. It has:

- `src/Game`, a lockstep simulation assembly (`EconomiconSimTier=L`) holding `ThingDef` (one def type, two
  fields), `GamePack` (the def-type registration and where the pack sits beside the binaries), `GameModule`
  (one store `game:stock` with one row per thing the content declares, one `Update` system `game:gaining`
  that adds each thing's `gainedPerTick` to its row, `checked`), and `pack/` with `pack.json` and
  `defs/things.json` declaring `game:first-thing`.
- `src/Game.Run`, the host: `GameWorld` loads the pack through `PackSet.Open` and `ContentLoad.Of` and builds
  the world with `WorldBuilder`, and `Program` plays `--ticks <n>` (ten by default) and prints one line of
  JSON (`{"ticks":7,"holds":[{"id":"game:first-thing","label":"first thing","count":7}]}`). Exit codes 0, 1
  (the game's own content has a fault, named with its file and line) and 2 (the command line).
- `tests/Game.Tests`, which plays the same world the program does: the system gains what the pack says over 1
  and 7 ticks, an untouched world holds nothing, two runs of one seed end on one state hash, and advancing
  100 ticks after a warm-up allocates nothing.
- `Directory.Build.targets`, which copies the game's own assembly into its pack beside every project's
  binaries, and `tests/Directory.Build.props`, which imports the engine's shared test settings.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 133.3s (build, fast tests, guard scan).
`NewGameBuildsTests.TheFolderItWrote_BuiltInRelease_ShipsTheEngine_PassesItsTests_AndPlaysAWorld` (slow)
creates the folder with the built `econ`, builds `Game.slnx` in Release against an engine copy found by
walk-up, runs `dotnet test` on it (green), runs `game-run.dll --ticks 7` and reads its JSON, then runs
`econ content validate` and `econ content def --id game:first-thing` over the created pack. Five new fast
tests in `ContentPackCodeDefTypesTests` cover the engine half; three of the five fail when the one line that
hands the catalog to `econ content` is reverted.

**Looked at:** the created game's own JSON line (ticks 7, one thing held 7), `econ content validate --json`
over its pack (`ok: true`, `defsChecked: true`, one pack in load order, the assembly it carries listed), and
`econ content def --id game:first-thing --json` (type `game:thing`, `gainedPerTick` 1 with the file and line
it was written on).

### Decision: how a tool reads the content of a game built on this engine (T2, 2026-12-26)

T2 asks that the created game's pack load with no fault under `econ content validate` and that
`econ content def` print its one def by ID. Measured first: the created game's pack, validated by the
shipped `econ`, came back `ok: false` with `unknown-def-type: no def type 'game:thing' is registered` at
`defs/things.json:5` - not "not checked" but a fault, because the engine's own catalog brings def types and a
game's are not among them.

**Options:**
- *The game references `Economicon.Cli` and exposes the verbs itself.* `Program.Run(args, output, error,
  DefTypeRegistry?, ModuleCatalog?, RuleValueCatalogue?)` exists for exactly this and its own summary says a
  game's packs "join a catalog of its own the same way" (`src/Economicon.Cli/ModuleCatalog.cs`, read this
  session). But `Economicon.Cli.csproj` references `samples/IdleGame` and `samples/SampleScene.Presentation`
  as well as every engine assembly, so a created game would ship the engine's sample game inside it.
- *The pack carries the game's own simulation assembly, and `econ content` reads the def types the packs'
  code brings.* `LoadedCode.Of(packs)` and `PackModules.Of(loaded)` already do this for `econ run`
  (`src/Economicon.Cli/ScenarioCode.cs:51`) and for the verbs that work on a file
  (`src/Economicon.Cli/NamedPacks.cs:89`); `econ content` alone took its def types from
  `host.Catalog.DefTypes()` and nothing else (`src/Economicon.Cli/Verbs.cs:87`).
- *Leave it: read the game's content only through the game's own tests.* An agent then cannot see a created
  game's content at all without building and running the game, which the visibility rule refuses.

**Sources:** `ScenarioCode.cs`, `NamedPacks.cs`, `ContentCommand.cs`, `Verbs.cs`, `ModuleCatalog.cs`,
`PackManifest.cs` and `PackCode.cs`, all read this session; the measurement above, taken by running the
built `econ` over a created game's pack.

**Chosen:** the second. `econ content` now loads the set's code once, before its defs, and reads the defs
against the def types the host's and the packs' modules register together
(`src/Economicon.Cli/ContentCommand.Modules.cs`); the starter's `pack.json` declares `carriesCode` with
`code/game.dll`, and `Directory.Build.targets` puts the file there. It is the moddability rule applied to the
base game ("the base game loads as the first content pack through the same path as any mod"), it costs a
created game nothing at run time (the game builds its world from the module it compiled in, and never loads
its pack's code), and it gives `econ run` and `econ inspect` the created game as well. Reversing it means
dropping `carriesCode` from the starter's manifest and the one line in `Verbs.cs`.

Two things the change deliberately does not do. A module the loader refuses, and one the binary already
holds, bring no def types and are **not** reported as faults of their pack: the set is then read against the
host's own def types exactly as before, so no pack that validated before this change stops validating. (The
test packs under `tests/Economicon.Cli.Tests` carry `TestMod`, whose modules are `testmod:*` inside packs
named `mod` or `carrier`; reading their modules as faults would have turned eight existing tests red over
packs the engine's own rule has always called wrong.) And `validate` still puts the loaded code in its answer
only where it takes a fingerprint, so what that number covers has not changed.

### Other choices

- Chose two projects for the starter, `src/Game` (the simulation, tier L) and `src/Game.Run` (the host), over
  one, following `samples/IdleGame` and `samples/IdleGame.Run`. The module must be in a tier L assembly for
  the determinism bans to hold it, and a tier L assembly may not touch `Console` or a clock, which the
  program must. T1's single `src/Game` Exe could not be both.
- Chose one neutral name for each thing the starter brings: pack `game`, def type `game:thing`, def
  `game:first-thing`, store `game:stock`, system `game:gaining`, module `game:game`. The starter carries no
  game design (goal.md, *Decisions already made*), and the README says which IDs to change together.
- Chose `[assembly: DeclaredModules(typeof(Game.GameModule))]` in `GameModule.cs` over a file of its own:
  the loader refuses an assembly that declares no module, and the line belongs beside the module it names.
- Chose `GC.GetAllocatedBytesForCurrentThread()` in the starter's own test project over a shared helper: the
  engine ships none a game repo can reach, and the ten lines are the pattern a game copies for every per-tick
  path it adds.
- Chose a source-generated `JsonSerializerContext` for the run's report, as `samples/IdleGame` does for its
  def types: the build a game ships as has no reflection to serialize with.
- Widened `PackFolder.PackCarrying` by a `params` of files rather than writing a near-duplicate helper, so a
  test can build a pack that carries code and holds defs of the type that code brings.

### Notes for review this change adds

- `tests/Economicon.Quality.Tests/NewGameBuildsTests.cs`: the one test is renamed
  (`..._ShipsTheEngineBesideTheGame` to `..._ShipsTheEngine_PassesItsTests_AndPlaysAWorld`) because the task
  changes what it proves: the folder now also passes its own tests and plays a world. Nothing it asserted
  before was dropped.

### Follow-ups

- `econ content` says nothing about a module it refused to take from a pack's code: a pack whose module ID
  sits outside its own pack ID, or whose module the binary already has, is reported as a pack full of defs of
  an unknown type instead of being told why. Naming the module fault would be the better message, and would
  need the test packs carrying `TestMod` renamed to `testmod` first.
- `ModuleCatalog.DefTypes()` throws `ArgumentException` where two modules register one def type ID, so a pack
  whose code brings a def type the binary already has would end `econ content` with a stack trace rather than
  a fault naming the pack. `econ run` and `econ inspect` have had the same exposure since the mod loader
  landed; it belongs with them, not here.
- The starter's run program opens no window and the pack's art and screens are T3's.
- Still open from T1: the starter sets no GC or PGO properties (they belong with T3's host), and a created
  game gets no `global.json` (T4).
