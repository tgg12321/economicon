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

## 2026-12-26, T3: the starter's one screen, drawn in a window and as a picture

The game `econ new-game` writes now has a screen, and it can be looked at with or without a window.

- **The screen is content.** `src/Game/pack/defs/screens.json` declares the view the screen reads, the screen
  itself and four widgets (a panel, a heading, the line that counts and a table of the things), `look.json`
  the theme and one style per widget kind, `words.json` the language and the two wordings. The font the
  theme names is the engine's own Apache-2.0 face, linked into `pack/fonts/game/body.ttf` with its licence
  beside it rather than copied into the templates.
- **The simulation publishes; the screen reads.** `GameModule` adds publication `game:holdings`, a copy of
  its store handed over at each tick's end. `GameReadings` (`[ViewModel]`) reads that copy into `Held` and
  `RowsOf<ThingRow> Things`, which are the names the layout binds to. Nothing that draws touches the running
  world: the run's own report takes its numbers from the publication too.
- **The screen itself.** `GameScreen` opens the layout by ID, fills the `{Held}` of the line that counts,
  draws one frame (restyle, refresh, lay out, write the draw list, draw), gives the host's input to the
  engine's `ScreenInput` step, clicks a widget by ID and writes the whole tree as JSON.
- **The run.** `GameRun` composes host, world (built inside the host's build step, on the thread that owns
  it), publication, look and screen, owns the glyph loading thread, and takes a picture: it draws until the
  world has published and every glyph has reached the GPU, then writes the frame as a PNG.
- **The program** takes `--window`, `--picture <file.png>`, `--size <w>x<h>` and `--click <widget>` beside
  `--ticks`. A window and a picture differ in one line: whether the host is given a window title.
- `GameWorld` now keeps its pack set open (the font is read out of it after the load), takes the log from its
  caller, takes the host's job scheduler where a host builds it, and runs the theme, wording and screen
  stages of the one content load.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 186.1s.
`NewGameBuildsTests.TheFolderItWrote_BuiltInRelease_ShipsTheEngine_PassesItsTests_PlaysAWorld_AndDrawsItsScreen`
(slow) passed in 48s: it creates the folder, builds it in Release against an engine beside it, runs the
created game's own tests (now including `ScreenTests`), plays a world, validates the pack with `econ`, and
runs `game-run --picture screen.png --ticks 7 --size 480x360 --click game:things`. It asserts the PNG exists
and holds bytes, the report names `game:screen` at 480x360, the tree holds `game:panel`, `game:heading`,
`game:held` and `game:things`, glyphs were really drawn, and the click was taken.

**Looked at:** the line the created game printed (the test prints it, so a detailed run shows it):
`{"ticks":8,"holds":[{"id":"game:first-thing","label":"first thing","count":7}],"screen":{...}}` with
`widgets: 5`, `glyphsDrawn: 22`, `clicked: "game:things"`, `clickRefused: "None"`, `focused: "game:things"`,
and in the tree `game:heading` saying "Your game", `game:held` saying "Held so far: 7" and `game:things`
carrying one row whose cell is `"7"`. Every number on the screen came out of the pack and the publication.

### Decision: where a created game's screen lives and how it is drawn headless (T3, 2026-12-26)

Written up for the owner as `questions.md` A3 (one pack, with the host registering the seven screen def
types) and A4 (one run draws both a window and an offscreen picture).

**Options and sources:** `samples/IdleGameScreens/pack.json` and `samples/IdleGame.Run/IdleScreensModule.cs`
(why the sample keeps screens in a pack of its own: a simulation-only load registers no screen def type);
`samples/IdleGame.Presentation/GameScreens.cs` and `GameReadings*.cs` (the screen, the publication readers
and the frame); `samples/IdleGame.Run/IdleGameRun.cs` (host, content stages, look, simulation start);
`src/Economicon.Host/GameHost.Pictures.cs` (`TryCaptureFrame`, `WaitForEveryPicture`);
`samples/SampleScene.Presentation/SettingsScreen.cs` (the smallest screen the repo has);
`packs/economicon.devtools/defs/theme.json` and `samples/IdleGameScreens/defs/themes.json` (what a theme
holds); `.github/ci-machines.ps1` and `.github/macos-gate.slnf` (the quality tests run on macOS too, where a
graphics device is made only on a program's own main thread - which is why the picture is taken by the
created game as a process and never inside the test).

**Chosen:** one pack and one run, as above. The measurement that settled the first: with the screen files in
the game's own pack and the screen module registered, `econ content validate` over a created game's pack came
back `ok: true, defsChecked: true`, and a drawn frame held every widget the layout declares.

### Other choices

- Chose to put the presentation in `src/Game.Run` rather than a third project, as `samples/IdleGame` splits
  `IdleGame.Presentation` from `IdleGame.Run`: a starter with one screen has nothing to share between two
  assemblies, and the created game's tests already reference the run.
- Chose a text widget whose wording holds `{Held}` over a bound string property: the count changes every
  tick, and a string property would allocate on every change, where a filled wording allocates nothing.
- Chose a table bound to rows beside the line that counts, so the starter shows both binding shapes and a
  thing added to the pack appears on the screen with no change in C#.
- Chose to report the world's own tick (through the host) beside holdings taken from the publication, and
  said in `GameRun.Tick` why the two can differ by one: a publication is handed over at a tick's end and read
  by the next frame.
- Chose to wire the engine's screen input step in both modes, not only with a window, so an agent's input
  takes the path a player's does.
- The host project now sets the GC and PGO properties T1 left open (`ServerGarbageCollection` false,
  `ConcurrentGarbageCollection` false, `TieredPGO` true), following `samples/IdleGame.Run`: this is the task
  that gave the starter a frame to measure.

### Notes for review this change adds

- `tests/Economicon.Quality.Tests/NewGameBuildsTests.cs`: the one test is renamed
  (`..._AndPlaysAWorld` to `..._PlaysAWorld_AndDrawsItsScreen`) because the task changes what it proves: the
  created game now also draws its screen. Nothing it asserted before was dropped.

### Follow-ups

- `--ticks` means nothing in `--window` mode, where the game plays until the window closes. A window that
  stops itself after a number of ticks would be useful for a bench scenario; the guide's own steps (T6) are
  where that would earn its place.
- A click by widget ID is aimed at the middle of the widget, so clicking the table focuses it without picking
  a row (`selectedRow` stays -1). Picking a row by number is an engine capability the starter does not reach
  for yet.
- The starter has no control API and no save; both are the guide's later steps.
- `MusicTrackTests.Ready_OverATrackFarLongerThanItsRing_HoldsItsRingRatherThanTheTrack` failed once in the
  fast check while other programs used 78% of this PC, and passed alone and in the next whole run. Nothing in
  this task touches audio; worth watching for a flake on a busy machine.

## 2026-12-26 - T4: the created repo's own checks, CI, agent instructions and licence note

`econ new-game` now writes six more files, and a created game is a repository that checks itself.

- **`scripts/check.ps1`** forwards to the engine's own gate, walking up for the engine checkout beside the
  game and passing `@args` through, holding no copy of it, so a check the engine gains reaches every game
  built on it.
- **`.github/workflows/check.yml`** checks the game out at `game` and the engine at `economicon` beside it,
  chooses the engine commit (the pin, `main` on the nightly schedule, or a commit given by hand), names both
  commits it got, takes the SDK from the engine's own `global.json`, and runs the game's full gate.
- **`engine-version.txt`**, the pin: the commit of the engine checkout beside the new game, read with git at
  creation time, or `main` where there is no such checkout, it carries no history, or git is not installed.
- **`CLAUDE.md`** imports the engine's workflow document and its seven rule files by path rather than copying
  any of them, and names the game's commands, layout and engine boundary. It carries no game design: the
  starter has none.
- **`LICENSE-NOTE.md`**: what AGPL-3.0-only asks of a game built on the engine - nothing until the game is
  given out, then the complete source of that build under the same licence, the network clause, the right to
  pass it on, the notices, and that everything else in the build has to fit. It says it is not legal advice
  and that the game's own licence file is the author's to add.
- **`.gitignore`**: build output, test results, benchmark artifacts, run folders, IDE files, `*.user`,
  `.claude/settings.local.json` and `CLAUDE.local.md`.

The starter's README gained a *Check it* section, an *Its own repository* section (git init, what CI does,
what the pin means and that the pinned commit has to be pushed) and the six files in its table.

**Evidence:** `pwsh -NoProfile -File scripts/check.ps1` GREEN in 200.5s (build 25.6s, fast tests 170.4s,
guard scan 4.6s; the fast-test time limit was not judged, other programs used 78% of this PC).
`NewGameRepositoryTests` (11 tests, fast tier but for the last) covers each file:
`TheCheckScriptItWrites_ForwardsToTheEnginesOwnGate_AndRunsNoGateOfItsOwn`,
`TheWorkflowItWrites_ChecksOutTheGameAndTheEngine_AtTheCommitThePinnedFileHolds`,
`TheAgentInstructionsItWrites_ImportTheEnginesSharedGuidance_RatherThanCopyingIt`,
`TheLicenceNoteItWrites_NamesTheEnginesLicence_AndWhatItAsksOfAGameBuiltOnIt`,
`TheIgnoreFileItWrites_Covers` (five cases) and the two pin tests.
`NewGameCommandTests` holds the whole 41-file manifest.
`NewGameBuildsTests.TheFolderItWrote_BuiltInRelease_ShipsTheEngine_PassesItsOwnGate_PlaysAWorld_AndDrawsItsScreen`
(slow) passed in 1m41s: it makes a repository of the created folder and runs the game's own gate in full,
which came back `GREEN` with `tests (all)` green, then the same run, pack validation, picture and click
assertions as before.

**Looked at:** created a game by hand beside the real engine checkout and read what it wrote.
`econ new-game ... --json` named all 41 files in ordinal order; `engine-version.txt` held
`32dc98e0e5b2dc6d0138a101f51ecb226e5b48fe`, which is exactly what git answers for the engine checkout beside
it; the workflow parsed as YAML with one job and six steps, naming both checkout paths and reading the pin
from the file that holds it.

### Decision: where a created game's engine commit comes from (T4, 2026-12-26)

**Question:** the pin file has to hold something the game's CI can check the engine out at. Where does it come
from at creation time?

**Options:**
- *A template holding `main`.* Every starter file is written byte for byte from a template, so this keeps the
  one mechanism and needs nothing new. But a game created this way is not pinned at all: its CI builds against
  the engine's newest main, which is the surprise the pin exists to prevent, until its author thinks to change
  the file. tradegame-game's own pin file holds a bare sha, and its workflow's comment says why ("an engine
  change never turns the game red by surprise").
- *Embedded in the `econ` binary at build time.* The exact engine the binary was built from, with no git call
  at creation. But the engine's build embeds no commit today (nothing in `quality/` sets `SourceRevisionId`),
  so this would make every build of the engine call git, and an incremental build would carry a stale one.
- *Read off the engine checkout beside the new game (chosen).* The game's own `Directory.Build.props` walks up
  for the engine's solution under a folder named `economicon`; the same walk finds the checkout whose `HEAD` is
  the engine the game is being built against from its first minute. Where there is none to read, the pin falls
  back to `main`.

**Sources:** tradegame-game's pin file, its CI workflow (the one this one follows, nightly run against the
engine's newest included) and its check script; `src/Economicon.Cli/BaseBuildCache.cs:57-74` (how this repo
already runs git as a child process and reads a sha for being one); `quality/protected-paths.txt` (why the
templates are named apart from the paths they are written to). Experiment: created a game beside the real
engine checkout and compared the pin with what git answers there - equal, quoted above.

**Chosen:** read it off the engine beside the game. It is the only option that leaves a created game really
pinned, it costs one git call in a verb that already runs child processes, and it is cheap to reverse: the
file is one line and the fallback already covers every machine where git cannot answer.

### Other choices

- Chose to give `StarterFile.Template` a nullable type over a sentinel template name: the pin is the one file
  of the starter that is no template, and with nullable on the compiler forces every reader to handle it.
  `GameStarter.Files` stays the one place a starter file is declared.
- Chose to ask git only where the engine folder really holds a `.git` of its own (a folder or, for a worktree,
  a file). Asked inside a folder with no history git walks up and answers for whatever repository holds it,
  which would pin a commit of something else entirely.
- Chose `path: game` and `path: economicon` in the workflow over the repository's real name: the game finds
  the engine by walking up for a folder named `economicon`, and a starter cannot know what the game is called.
- Chose the engine's own `global.json` for the workflow's SDK over one of the game's: the SDK then moves with
  the engine pin, and the starter has one fewer file to keep in step.
- Chose to name the licence note `LICENSE-NOTE.md` rather than `LICENSE`: the game's own licence is its
  author's to choose, and a file called `LICENSE` would look like that choice had been made for them.
- Chose to replace the slow test's separate Release build and `dotnet test` with one run of the created game's
  own gate in full: the gate does both and adds the guard scan, so the acceptance item ("running that script
  inside the created folder is green") is proven with no second build. It cost about 50 seconds (48s to
  1m41s), all of it the analyzer project the gate builds that `FixtureGame.BuiltRules` used to skip.
- `tests/Economicon.Quality.Tests/FolderRemoval.cs` now clears the read-only attribute before its last delete
  attempt: git writes a checkout's objects read-only and Windows will not delete one, which is new because no
  test made a repository in a scratch folder before. Only after the waiting is over, so a folder that was free
  on the first try is still never walked.

### Notes for review this change adds

- The slow test is renamed (`..._PassesItsTests_...` to `..._PassesItsOwnGate_...`) because the task changes
  what it proves: the created game is now green under its own gate rather than merely built and tested by the
  test itself. Nothing it asserted before was dropped. (The test was added on this branch, so the guard scan
  raised no note for it.)

### Follow-ups

- The workflow runs one job on `ubuntu-latest`. The engine's own CI checks three systems; a game that wants
  the same would add a matrix. Left to the guide's own steps rather than guessed at here.
- The pin is written from the engine checkout's `HEAD` whether or not that commit has been pushed. The README
  says to make sure it is; nothing checks it, because a created game has no remote yet to check against.
- `CLAUDE.md` names the starter's solution and test project in its command table, so renaming the starter's
  projects means editing it too. The README's *Renaming it* section does not yet mention it.

## 2026-12-26 - T5: the guide's first steps, and the test that follows them

`docs/guide/` now holds four pages, and a test follows every one of them from an empty folder.

- **`1-your-first-game.md`**: what a reader needs, the one command that writes the game, building it,
  running its tests, playing it with no window, drawing its screen to a picture, making it a repository and
  running its own gate. It ends with the three rules every later page leans on (content in the pack,
  the game's content is a pack like a mod's, whatever you add an agent can see).
- **`2-a-def-of-your-own.md`**: a second kind of content, `game:boost` - the record saying what fields it
  has, the two lines registering it, one boost in a file, a test over the numbers the file gave it, and
  `econ content def` reading it with no game running. It is also the page that shows a whole file after
  changing it a line at a time, and the guide test holds the created game to every byte of what it shows.
- **`3-a-store-and-a-system.md`**: the store the world remembers boosts in and the system that acts on it,
  with the one piece of plumbing a def pointing at another def needs, and why a store may not be written
  from outside a system at all.
- **`4-a-command.md`**: the payload, the action that validates and applies, the two lines tying them to a
  command type, and the tests that show a boost switched on, a boost that does not exist refused, and two
  runs given the same command ending on the same hash.

**The harness.** `GuideBlock` reads a page's fenced blocks; `GuideWalk` applies them in order to a folder and
runs what the guide tells a reader to run; `GuidePages` reads the numbered pages of `docs/guide` in order.
Each block's info string carries its language and exactly one directive: `file=<path>` writes a whole file,
`change=<path>` applies a diff-shaped hunk at the one place its context matches, `matches=<path>` holds the
file to what the guide shows, `run` runs commands in the folder the guide has reached (`cd` moves it, `econ`
is the built binary), `prints` holds the last command's output to what the guide says it printed, and `aside`
is an illustration. A block with no directive, or with one the harness does not know, fails the test: a block
nothing is done with is code nothing compiles, which is the one failure the harness exists to stop.

**Evidence:** `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~Guide"` 27 passed in
2m59s. `GuideTests.EveryPageOfTheGuide_FollowedInOrderFromAnEmptyFolder_BuildsAndPlaysTheGameItDescribes`
(slow) creates a game beside a copy of this engine, applies all four pages and runs every command on them,
including the game's own gate twice. `GuideBlockTests` (20 fast tests) holds the harness to what it refuses,
`GuidePagesTests` (5 fast tests) reads the real guide in milliseconds, and
`GuideHarnessTests.ABlockOfCodeThatDoesNotCompile_FailsTheGuideTest_NamingTheBlockItCameFrom` (slow) proves
the first of the two failures the goal names, with the second
(`AMatchesBlock_OverAFileTheGuideAndTheSourceDisagreeOn_IsRefusedNamingBoth`) proven without a build.

**The harness caught its first real bug on its first full run**: page 3's helper declared a
`private readonly record struct BoostedRow`, and the game's own analyzers refused it (`MA0008`, a struct with
no explicit layout). The page now uses `(int Row, long AddedPerTick)[]`, which needs no attribute and no
further `using`. That is exactly the drift the guide test exists to catch, found before anyone read the page.

**Looked at:** followed the guide's own first page by hand through the harness and read the walk it made -
every block applied, every command run - and read the game's gate come back green at the end of page 4 as
well as the end of page 1.

### Decision: how the guide's code and its test share one source (T5, 2026-12-26)

**Question:** goal.md leaves this to agents (*Agents decide*). Does the guide hold its own code and the test
compile it, or does the code live in a real project the guide quotes from?

**Options:**
- *The guide is the source (chosen).* Each fenced block carries the code and one directive saying where it
  goes; the test applies the blocks to a game it created and builds after each step. This is what
  `mdbook test` does for a Rust book: "mdBook supports a `test` command that will run all available tests in
  a book", the blocks going through rustdoc, with `no_run` ("the code is compiled when tested, but it is not
  run") and `compile_fail` deciding how, and `ignore` blocks skipped. The prose is the compiled artefact.
- *The code is the source, the guide quotes it.* mdBook's own preprocessor does this with
  `{{#include file.rs:anchor}}`, the anchors being comment lines matching `ANCHOR:\s*[\w_-]+` and
  `ANCHOR_END:\s*[\w_-]+` in the real file; `embedmd` does it from outside markdown with
  `[embedmd]:# (pathOrURL language /start regexp/ /end regexp/)`, `embedmd -w` writing the snippet in and
  `embedmd -d` showing the difference when the markdown is out of date. The check is a diff, not a build.
- *Try .NET*, the .NET tool built for exactly this, is gone: its repository "was archived by the owner on
  Dec 3, 2025" and says "Try .NET is **retiring on December 31st, 2025**". Its learn.microsoft.com page is a
  404. So there is no maintained .NET-specific tool in either family to adopt.

**Sources:** https://rust-lang.github.io/mdBook/cli/test.html and
https://rust-lang.github.io/mdBook/format/mdbook.html (both read in this session: the `test` command, the
block attributes, `{{#include}}`, `{{#rustdoc_include}}` and the anchor regexes);
https://github.com/campoy/embedmd (the directive form and what `-w` and `-d` do);
https://github.com/dotnet/try#readme (archived and retired). Experiment: the first full run of the chosen
harness over the real guide failed on `MA0008` in page 3's own code, quoted above - the mechanism caught a
block that did not compile before a reader could.

**Chosen:** the guide is the source. What this guide teaches is a sequence of edits to a reader's own folder,
not snippets of one finished file: the thing worth proving is that *creating the game and applying the steps
in order* ends in a game that builds, and only the first option tests that. The second would need a second
complete copy of the finished game committed in this repository, built and kept green by the engine's own
gate - a second starter to maintain - and even then it would prove nothing about the order of the steps. The
cost of the choice is that an edit to an existing file reads as a diff rather than a whole file, which is why
`matches=<path>` exists: a page may show a whole file and be held to it byte for byte. It is cheap to
reverse, because every block already names its path: turning the blocks into includes later is mechanical.

### Other choices

- Chose a diff-shaped `change=` over an anchor comment planted in the starter's own files: an anchor would
  put guide scaffolding into every game anybody creates, and a reader would see it forever. The context of a
  hunk has to match in exactly one place, so a change can never land somewhere the guide did not mean.
- Chose to require a directive on every fenced block, with `aside` for an illustration, over ignoring blocks
  that carry none: a misspelt directive then fails the test rather than quietly turning a checked block into
  an unchecked one. `GuideBlockTests.ABlock_WithADirectiveTheHarnessDoesNotKnow_IsRefused` is that test.
- Chose to let the guide's own `cd` line move the folder the walk works in, over a directive that names a
  folder: the guide's first page really does tell a reader to step into the game it made, and a `cd` that
  leaves the folder the walk was given is refused.
- Chose to give every command of the walk a reader's git name and address through `GIT_AUTHOR_*` and
  `GIT_COMMITTER_*`: page 1 tells a reader to commit, a reader has an identity in git's own configuration and
  a CI runner has none, so without this the page would only hold on a developer's PC.
- Chose to teach the def -> store -> system -> command thread over four separate unrelated examples: one
  thread lets each page prove something the page before it could not, and page 3 then teaches the real rule
  it runs into (a store is written only by a system that declared the write) instead of working around it.
- Page 3 says a test may not switch a boost on because the engine refuses a write to a store outside a system
  (`src/Economicon.Sim/SystemStoreAccess.cs:290`). Reads from outside are allowed, which is what
  `GameWorld.Holdings()` already does, so the page tests the store's shape instead.

### Notes for review this change adds

- None. No setting, golden file, analyzer or test of anything existing was touched; every file this task
  added is new.

### Follow-ups

- The guide test runs the created game's own gate twice (end of page 1, end of page 4), about two of its five
  and a half minutes. If the slow tier gets tight, the second could become an `aside`; it is kept because it
  is what proves the game is still green after everything the guide told the reader to change.
- `docs/guide/` has no index page yet. T8 writes the map of the engine and links the guide; the index belongs
  with it.
- `MixerMusicTests.Render_ToTheEndOfATrackOfAWholeMinute_PlaysEveryFrameAndHoldsOnlyItsBuffers` failed once
  in the fast check at the end of this task (439688 bytes against a 262144 bound) while other programs used
  58% of this PC, and passed alone in 2s and in the next whole run (GREEN in 110.9s). It measures the
  difference between two `GC.GetTotalMemory(forceFullCollection: true)` readings and already takes the best
  of several rounds, so a busy machine moves it. This branch changes no file under `src/` at all. That is the
  second flake in `tests/Economicon.Audio.Tests` on a loaded PC (T3 saw `MusicTrackTests` go the same way):
  the bound is the owner's to move, so nothing here was touched, but the pair is worth a look.
- The guide's `prints` holds a command's output to what the guide says, line by line with spacing collapsed.
  Nothing yet holds a `prints` block to being about the command *immediately* before it rather than any
  earlier one in the same block - the guide writes only one command before each.

## 2026-12-26 - T6: the guide's remaining steps (a screen, a bot, a save, a mod)

Four more pages, each one applied and run end to end by the guide test:

- **`5-on-the-screen.md`**: how simulation state reaches a screen at all - a second publication of the boosts
  store, a row struct, a second reader and a second `[Bound]` value on the view model, and the table widget
  in the pack's layout that shows them. The created game's screen now holds six widgets, and the page ends
  with a picture run whose printed tree is held to the new widget's ID and to the click landing on it.
- **`6-a-bot.md`**: a rule (`game:stock-never-falls`, an `IInvariant` reading the stock and comparing against
  the tick before) and a bot that plays with no window, switching on every boost the content declares and
  submitting through the same command door a window uses. `--bot` plays it from the command line. The page
  also teaches the created game to open packs beside its own, because the only honest way to show the rule
  biting is content that breaks it: a test pack patches the game's boost to a negative number, the bot
  switches it on, and the first tick stops with the rule's name.
- **`7-a-save.md`**: `WorldSnapshot.Of` / `SaveWriter.Write` and `SaveReader.ReadMetadata` / `SaveReader.Load`
  wrapped in the game's own `GameSave`, with `--save` and `--load`. The game now takes a content fingerprint
  when it loads its packs and a save records it, so a save of other content is refused before a byte reaches
  a store. The page's two commands write a save of a bot's run and then start the game again over it; its
  `prints` block holds the second run to tick 30 and a count of 90, which is the acceptance item "loads that
  save and finds the state the guide said it would".
- **`8-a-mod.md`**: `--mods <folder>` through both the headless and the drawn path, then two JSON files in
  `mods/more-boosts/` that `patch` the game's boost and `add` one of their own. The last step edits no file
  of the created game. The modded run comes to 180 instead of 60 and the modded picture's boosts table has
  two rows where it had one, both held by `prints`.

Page 4 now links page 5.

**Evidence:** `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~Guide"` 27 passed in
3m49s, including `GuideTests.EveryPageOfTheGuide_FollowedInOrderFromAnEmptyFolder_BuildsAndPlaysTheGameItDescribes`,
which creates a game beside a copy of this engine, applies all eight pages in order, runs every command on
them (the created game's own gate twice, its tests six times) and now also asserts the save file, the mod's
pack file and the modded picture exist and that the walk really ran `--load game.save` and `--mods mods`.
Fast check GREEN in 166.6s. The created game's own tests grew from 14 to 24.

**Looked at:** read the drawn screen's widget tree out of the created game twice through
`--picture ... --json` - once with the game's own content (six widgets, the boosts table holding one row of
`0`, the click on `game:boosts` reported as taken and the row selected) and once with the mod loaded (the
same six widgets, the boosts table holding two rows). Also ran the modded save into a game without the mod by
hand and read the refusal: "the pack list differs: pack 'more' 1.0.0 here and pack 'more' missing in the
other fingerprint", which is the message page 8 quotes.

### Decision: how the guide proves an invariant bites (T6, 2026-12-26)

**Question:** goal.md's acceptance for this task asks that "the test fails when an invariant breaks". A rule
the created game cannot break is not proven by anything. What breaks it?

**Options:**
- *Content the game did not ship (chosen).* A pack patches the game's own boost to a negative number, so the
  boosting system subtracts; the bot switches it on and the next check fails. The engine already loads
  several packs (`PackSet.Open(ImmutableArray<string> sources, ...)`,
  `src/Economicon.Content/PublicAPI.Unshipped.txt:883`) and a def file already supports `add`, `patch`,
  `replace` and `remove` over another pack's defs (`samples/SampleDataMod/pack/defs/changes.json`,
  `samples/IdleGameMod/pack/defs/changes.json`), so the mechanism is the engine's, not the guide's.
- *A second module in the test project that writes the stock down.* The created game builds its world from
  one module list in one place (`GameWorld`), so this needs a second way to build a world that exists only
  for tests - guide scaffolding in every game anybody creates.
- *A direct unit test of the rule object.* Impossible: `InvariantContext.Fail` on a default context throws
  rather than collecting, because "a default context belongs to no check"
  (`src/Economicon.Sim/InvariantContext.cs:44-52`). A rule can only be checked by a world.

**Sources:** the three files above, all read in this session, and the experiment: the test the page writes
(`BotTests.AWorldOverAPackWhoseBoostTakesStockAway_StopsTheTickNamingTheRuleAndTheTick`) fails on the
created game's very first tick with `InvariantFailedException`, `Failures` naming `game:stock-never-falls`
and the message "fell from".

**Chosen:** content the game did not ship. It costs the created game one argument on its world and one on its
test helper - both of which the last page needs anyway for a mod - and it is the case a reader will actually
meet: the thing most likely to break a game's rules is content, including content somebody else wrote.

### Other choices

- The boosts are a second publication rather than a second column of the holdings publication: a
  publication's rows are the rows of the columns it copies (`PublicationDeclaration`), and a mod may give the
  game another thing without giving it another boost, so one publication over both stores would be a row
  count that happens to agree today.
- The fingerprint names the modules the world is built from and not the modules the content is read against.
  A save's head carries only the content hash, the packs and the code (`SaveWriter.WriteTheContent`,
  `src/Economicon.Persistence/SaveWriter.cs:85-118`), and the reader rebuilds the fingerprint's module list
  from the save's own module list, which is `SavedModule.AllOf(world)`. Naming the screen module as well made
  every save refuse itself; that was found by the round-trip test on its first run.
- The created game's command-line parsing split in two (`WithTheFlag`, `WithTheValue`) on page 7, because the
  game's own analyzers refused the grown method (`CA1502` at a cyclomatic complexity of 16, `MA0051` at 54
  lines). The page says so: it is the same rule the engine holds itself to, and a reader meets it the moment
  their own program grows.
- `--bot` is refused together with a window or a picture: a bot owns the ticks and a host that draws owns
  them itself.
- A missing mods folder is a message and exit code 1, not a `DirectoryNotFoundException` out of the run.
- The bot's test numbers come from the engine's own rule that a command is submitted for the tick about to
  run, so the first tick is boosted too; the first draft expected the tick after and was wrong.

### Notes for review this change adds

- None. No setting, golden file, analyzer or test of anything existing was touched. `GuideTests.cs` gained
  assertions and `4-a-command.md` gained a link; everything else this task added is a new file.

### Follow-ups

- The created game's `GameReadings` requires at least one boost, as it already required at least one thing,
  because a publication hand-over needs a row capacity of at least one
  (`PublicationHandover{T}.cs:108`). A pack that removed the game's only boost would fail to open the screen
  with an argument error rather than a content message. Nothing in the guide reaches that, and no page tells
  a reader to remove a boost.
- Page 8 adds no test to the created game: the mod it writes lives in the game's own `mods/` folder, which no
  test of `tests/Game.Tests` can name without walking out of its output folder. Loading a pack beside the
  game's own is covered by page 6's `breaking-boost` tests in the fast tier; loading one *through the run
  program* is covered only by the guide test, in the slow tier.
- The guide now runs the created game's own gate twice and its tests six times. The whole guide test is
  3m49s on this PC; if the slow tier gets tight, the earliest `dotnet test` blocks are the cheapest to drop.
- `docs/guide/` still has no index page, and page 8 ends by pointing at a map of the engine that does not
  exist yet. T8 writes both.

## 2026-12-26 - T7: moving a game from one engine version to a later one

A reference page of the guide and a slow test that really does the move.

- **`docs/guide/updating-the-engine.md`** (no number: it is not a step in building a first game, and the guide
  test follows the numbered pages only). It says where the version is - the checkout beside the game decides
  what you build, `engine-version.txt` decides what your CI builds, and leaving one of the two behind is the
  mistake the page exists to stop - then the three steps of a move, how to try an engine before moving to it
  (the nightly run against the engine's newest, and a run by hand against one commit), what an engine's shared
  settings can do to a game that did not change (a new rule, a moved package version, a package that went
  away, a newer SDK) with what to do about each, what an update does not touch (content, saves, the pin), and
  how to go back. Linked from page 1 where it first names the pin file, from the end of page 8, and from the
  starter's own `README.md` and `CLAUDE.md`.
- **`EngineUpdateTests`**: a game created beside a git repository of this engine, built and tested against the
  commit it was created beside, then moved to a later commit and built and tested again.

**The starter was red before this task, and is fixed here.** The created game's own tests failed on content
load - `screens.json:29: field-the-widget-kind-has-not: A widget of kind 'engine:column' reads no 'padding'`.
`engine:column` reads none of a widget's own fields (`WidgetType.FieldsItReads` is `None` for it), so the
12-pixel inset the starter's panel was written with had never done anything, and main's new rule (26bb6cab,
"report a field a widget's kind reads none of", merged into this branch at 3df6b8e5) now reports it. The
padding moved to where the engine reads it, the panel's style in `look.json`, which is where every pack the
engine ships puts it (`packs/economicon.devtools/defs/theme.json:14`). Page 5's change to the panel's height
lost a trailing comma with it. The starter is on this branch only, so main was never red.

**Evidence:** `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~EngineUpdateTests"` 1
passed in 1m16s; `~Guide` 27 passed in 2m47s; `~NewGame` 1 passed in 49s. Fast check GREEN in 154.2s, no notes
for review.

**Looked at:** read the created game's drawn screen out of `NewGameBuildsTests` as JSON. The panel now sits at
x=12, y=12 inside the root column and its three children at x=24, so the inset the starter always meant is
real; 24 glyphs reached the graphics card and the click on `game:things` was taken. Before the fix the whole
screen could not load at all.

### Decision: how an engine update is tested (T7, 2026-12-26)

**Question:** the test has to build a created game against one engine version and against a later one. Where
do two engine versions come from, and how does the test know the second build really used the later one?

**Options:**
- *Two commits of one engine repository, the game's pin moved between them (chosen).* A copy of this engine as
  a git repository of its own; a game created beside it, which pins that commit; build and test; then a commit
  to the engine's shared settings, the game's pin moved to it, build and test again. This is the shape a
  reader's move has: the game's build props find the engine by walking up for a folder named `economicon`
  (`src/Economicon.Cli/starter/Directory.Build.props.template`) and the pin is written from
  `git rev-parse HEAD` of exactly that checkout (`src/Economicon.Cli/EnginePin.cs:68`), so one repository
  moving forward is one engine moving forward, and `engine-version.txt` - the file the game's CI reads - is in
  the test.
- *Two engine folders at two versions, with the game's `EngineRoot` switched between them.* Works
  (`-p:EngineRoot=<path>/` is what the starter's README documents for a checkout elsewhere), but it is not how
  a reader moves: the walk-up name is fixed, and nothing in such a test would read the pin at all, so the one
  file an update really turns on would be untested.
- *A real earlier commit of this engine as the older version.* Rejected: `econ` is built from the current
  checkout and writes today's starter, which may legitimately not compile against an older engine, so the test
  would go red for reasons that are not an update failing.

**Sources:** the two starter files and `EnginePin.cs` above, `src/Economicon.Cli/starter/check.yml.template`
(what CI does with the pin: the pinned commit on a push, `main` nightly, an input by hand), and the experiment
- the test itself, which runs in 1m16s on this PC and was red before the starter fix, at exactly the created
game's own tests.

**Chosen:** two commits of one repository. The later commit sets `<Version>1.1.0</Version>` in the engine's
`quality/Economicon.props`, which is a change to the shared settings every game on this engine imports and the
half of an update a game cannot see in its own files. The test reads the assembly version out of both
`Economicon.Core.dll` and the game's own `game.dll` in the game's output: 1.0.0.0 against the first engine and
1.1.0.0 against the later one. A move that quietly went on building the old engine fails it, which no exit
code of a green build would have shown.

### Other choices

- The page is not numbered, so the guide test does not follow it. Its commands are git calls against the
  engine checkout beside the game, which is the one thing that harness cannot do: the walk's engine is a copy
  with no history, and `GuideWalk` runs programs with no shell, so neither `git -C ../economicon pull` nor
  `rev-parse HEAD > engine-version.txt` could be a `run` block. The page is held to reality by
  `EngineUpdateTests` instead, which does the move for real, and the eight-step walk keeps its shape and its
  minutes.
- The test compares the line the game printed before the move with the line after, so an update that changed
  what the game does would fail it too.
- The game is built and tested in Debug, which is what a reader gets by typing no configuration.
  `NewGameBuildsTests` already runs a created game's whole Release gate.

### Notes for review this change adds

- None. No setting, golden file, analyzer or test of anything existing was touched. The starter's
  `screens.json` and `look.json` templates changed because the starter was red, and `5-on-the-screen.md`'s
  change block follows that file.

### Follow-ups

- Nothing holds the starter's content to the engine's widget-field rules between TDD steps: the break this
  task found was visible only in the slow tier. `econ content validate` reads a pack's defs, so a fast test
  could validate the starter's own pack as written, without building a game at all. Worth a task of its own.

## 2026-12-26 - T8: the map of the engine, linked, and tradegame-game's gate against this branch

**What changed.** `docs/guide/parts-of-the-engine.md` is the map: every part of the engine a game or a mod
compiles against, in three tables (the simulation, what a player sees, building and debugging), each row
giving what the part is for, where the engine's own idle game uses it, and the `econ` command that shows it
working without a window. Two sections follow it: what the starter's game references, and the parts a game
adds later. `README.md` links the guide and the map; `docs/guide/1-your-first-game.md` links the map before
its "next" line; `8-a-mod.md`'s closing sentence about "a map of its own", which T6 left without one, is now
that link.

**What a part of the map is.** A project of `src` that declares a public API (`PublicAPI.Shipped.txt`), which
is the engine's own definition of a public surface - the analyzer gate fails a build whose public members that
file does not declare. Nineteen projects qualify. The six that do not have no public surface to document: the
`econ` tool, the two smoke programs, the analyzers, `Economicon.DrivenHost` and `Economicon.ModSdk`, which
ships build files rather than an assembly. Chose this over the eight `ShippedPackagesTests` lists as the
packaged engine assemblies: that list is what a *mod* installs, and the map is for a game's author, who
references `Economicon.Session`, `Economicon.Persistence` and `Economicon.Testing` too.

**Tests (`EngineMapTests`, fast tier, 7 of them).** Each was seen red for its own reason before it was made
green:

- `TheMap_AgainstTheEnginesProjects_NamesEveryPublicAssembly` and
  `..._NamesNoAssemblyTheEngineNoLongerHas`: red together when `Economicon.Audio`'s row was renamed
  `Economicon.Gone` - one for the part with no row, one for the row with no part.
- `EveryRowOfTheMap_SaysWhatThePartIsForWhereItIsUsedAndWhatShowsIt`: no row leaves a column empty.
- `EveryCommandTheMapNames_IsAVerbThisEconHas`: runs the built `econ` through `EconOfItsOwn` and reads the
  verbs out of its own help, so a renamed verb makes the page red. Red when `econ call ui:tree` was written
  `econ tree`.
- `ThePartsTheMapSaysTheStarterReferences_AreThePartsItsTemplatesReference`: the names in "What the starter
  references" against the `ProjectReference` items of `src/Economicon.Cli/starter/*.csproj.template`. Red when
  `Economicon.Mods` was added to the sentence.
- `TheGuidesFirstPage_LinksTheMap` and `TheEnginesReadme_LinksTheGuide`: both red before the links were
  written.

**The first draft had the starter's list wrong** and the test is why it is right now: it said eight parts
(Core, Content, Sim, Platform, Render, UI, Host, Mods), and the templates reference six - Core, Content and
Sim in `Game.csproj`, Host, Render and UI in `Game.Run.csproj`. Platform and Mods come in behind Render and
Content, not as references of the game's own. The counts in the page's opening and on page 1 were cut back to
the ones the repo can hold (three headless, six for the starter's game).

**tradegame-game's gate, against this branch, unchanged.** Its `scripts/check.ps1` forwards to the engine's,
found by walking up for a folder named `economicon`, and its `Directory.Build.props` resolves `EngineRoot` the
same way, so running it in place would have built against the `main` checkout beside it. It was run in a
layout that puts this branch there instead: a detached worktree of commit `8d2799b9` as `economicon`, and a
local clone of `../tradegame-game` beside it, both under `tmp/` and both removed afterwards. The clone's
working tree was untouched (`git status` and `git diff HEAD` both empty - its own files were never edited).

- `scripts/check.ps1` GREEN in 18.5s (build 12.8s, fast tests 5.5s, guard scan 0.2s).
- `scripts/check.ps1 -Full` GREEN in 50.1s (build 35.1s, all tests 14.8s, guard scan 0.2s).
- It really built against this branch: `src/Game/obj/project.assets.json` names
  `...\tmp\t8\against\economicon\src\Economicon.Core\Economicon.Core.csproj`, and the `Economicon.Core.dll`
  beside the built game is byte-identical (sha1 `16a23f24`) to the one that worktree produced.

**Evidence:** `dotnet test tests/Economicon.Quality.Tests --filter "FullyQualifiedName~EngineMapTests"` 7
passed in 0.4s. Fast check GREEN in 73.8s, no notes for review.

**Looked at:** ran every command the page names that does not need a running world, against this build, and
read what it printed: `econ info` (contract v0, 32 logical cores), `econ content validate samples/IdleGame/pack`
(1 pack in load order, defs checked), `econ content validate packs/economicon.devtools` (same for the tools'
pack), `econ content code`, `econ audio packs/economicon.audio` (0 voices of 64, 3 buses, no device opened),
`econ settings list --game idle` (interface scale and window mode), `econ run scenarios/core-load.json` (200
of 200 ticks, pass) and `econ run scenarios/single-machine/decimal-load.json` (8 of 8 ticks, pass). Two
commands named in the page were corrected by this: the Sim row named a scenario that does not exist
(`idle-game.json`, now `core-load.json`), and the audio row passed `--play` with no sound to play.
`econ call ui:tree` and `econ call world:reloads` were read from `ServedScreen.cs:119` and
`ServedMethods.cs:206` rather than run, since each needs a served world; the verb they use is checked by the
test above.

### Other choices

- The page is not numbered, so `GuideTests` does not walk it and it carries no `run` blocks. Its claims are
  held by `EngineMapTests` instead, which checks the facts that rot (the list of parts, the commands, the
  starter's references) without adding minutes to the eight-step walk.
- The "where the idle game uses it" column says plainly where it does not: eight of the nineteen parts the
  idle game never touches, and the row says which sample or which part of a program does instead. A column
  that invented a use would be worse than one that admits there is none.

### Notes for review this change adds

- None. No setting, golden file, analyzer or existing test was touched.

### Follow-ups

- The map's prose counts ("a headless game references three, the game the starter writes six") are held only
  by the starter-references test for the six; the three is unheld. A sentence is cheap to fix and the number
  is in the same templates, so this is a note, not a task.

## Adversary round 1 (2026-12-26, commit 5efa8cf0)

**Verdict: FIX FIRST.** One blocking finding, nine notes. The check was green for the adversary too
(177.7s whole, no notes for review), and it re-ran the slow sets in a throwaway worktree: Quality 503 passed,
Cli 262 passed, and the three heavy new tests (`GuideTests`, `NewGameBuildsTests`, `EngineUpdateTests`) pass in
2.96 min.

### The blocking finding, verified here and taken as T9

`docs/guide/updating-the-engine.md:120` tells a game author the opposite of what the engine does: "A save
records the content it was made with ... **and not the engine that wrote it**. Moving the engine does not
refuse your saves". It does. Read in this session: `src/Economicon.Persistence/SaveFormat.cs:15` writes a
`u32 simulation version` into the save head, `SaveMetadata.RefuseAnotherSimulationVersion` (line 134) throws a
`ByteFormatException` when that number differs from `EngineInfo.SimulationVersion`, and
`src/Economicon.Core/EngineInfo.cs:26` says the number is raised by hand exactly when a change can move a hash
- that is, on the engine updates this page exists for. Nothing holds the page: it is unnumbered, so
`GuidePages.InOrder()` skips it, and `EngineUpdateTests` never writes or loads a save across the pin move.
*Done when* item 4 ("updating the engine is documented and tested") is not met while the documentation is
wrong, so this is a task, not a follow-up: **T9**, with the page fix, a page test beside `EngineMapTests` and
a probe test for the refusal.

### Notes fixed in this session

- `src/Economicon.Cli/Verbs.cs:137`: `econ help`'s summary for `new-game` still said "one project"; T2 made it
  three (`src/Game`, `src/Game.Run`, `tests/Game.Tests`). Reworded to name the game, program and test
  projects. No test asserted the old phrase.
- `docs/guide/1-your-first-game.md:7`: "Everything in a grey box on these pages is run by a test" was not true
  of the page's three `text aside` boxes. It now says every command and code box is run and that the aside
  boxes only show what to expect.

### Notes taken as follow-ups (not tasks: the goal's own use does not reach them)

- The starter ships no `--mods` option, so a created game is mod-reachable only after the guide's page 8 adds
  it. goal.md scopes it that way; `GameWorld.cs.template`'s comment "A mod's pack is loaded by this very call"
  reads as if it were already true. Worth either the option or a plainer comment next time the starter moves.
- No harness self-test covers a `prints` block the game did not print. The adversary's probe showed the
  behaviour is right (such a block is refused); only the compile and `matches` failures have their own test.
- `src/Economicon.Cli/starter/check.yml.template:37` interpolates `${{ inputs.engine-ref }}` into a bash `run:`
  block in every created game's CI. An env var would close the usual injection hole for whoever can dispatch
  that workflow.
- A created game ships no `global.json`, so it builds locally with whatever SDK is installed while its CI takes
  the engine's pinned one. The update page mentions only the CI half.
- `econ content def`/`order` now load pack code as `validate` does; a pack whose module registers a def-type ID
  the host already has would reach `DefTypeRegistry.Add`'s `ArgumentException` uncaught and print a stack trace
  instead of exiting 1. `econ run` has had the same exposure through `ScenarioCode`, so this is pre-existing
  and wider than this goal.
- 21 guide `change=` blocks target `src/Game.Run/Program.cs` and 12 target `GameModule.cs`, each matching
  starter-template context exactly, so one edit to those templates can invalidate many blocks and only a
  ~3-minute slow test says which. Accepted by design (the guide and its test share one source by construction),
  but the cost lands on whoever next edits the starter.
- The map's prose count "a headless game references three" is still unheld; already listed above under T8.

### Risks the adversary raised, recorded without action

- *Done when* item 6 is half-evidenced locally: `tradegame-game`'s gate was run against a worktree of
  `8d2799b9`, and the three-system CI runs on the pull request. The new slow tests add several Release builds
  of a created game to the `quality` job on Windows and Ubuntu. The pull request's own run is what settles it,
  and a failure there comes back as a task.
- "Opens a window with one screen" is proven only offscreen. The window path differs from the picture path by
  `windowTitle`, `visible` and `focusable` alone, so the risk is small, but no window of a created game has
  been recorded as opening.
- A game created beside an engine *worktree* (`economicon--<goal>`, as every agent checkout here is) finds no
  engine and fails with MSBuild's bare "imported project was not found" rather than a message of the starter's
  own. Both this and pinning an unpushed commit are documented in the guide.

## 2026-12-26 - T9: what the update page says a save survives

The page told a game author the opposite of what the engine does (adversary round 1, above). Fixed and held.

**The page.** `docs/guide/updating-the-engine.md` no longer counts saves among what an update does not touch.
A new section, *What an update can end: your saves*, says what a save's head really records - the content and
the engine's own simulation version - and that a build whose number differs refuses the save at its first
bytes, naming both numbers, before any of the world reaches a store. It says when the engine raises that
number (by hand, only when a change can move a hash), that most commits do not, and names the two choices a
game author has when one does: keep the old build for the saves that matter, or let the update end them. The
promise the old text made - "a newer engine reads what an older one wrote" - is gone; the page now says only
that this build reads two layouts, which is not a promise about any other build. The page's own *How this
page is kept true* section names the two new tests.

**The page test.** `tests/Economicon.Quality.Tests/UpdatePageTests.cs`, beside `EngineMapTests`, four fast
tests: the saves section names the simulation version and the refusal; it offers at least two choices; the
"does not touch" section mentions no save at all (the exact drift that happened); and the refusal the page is
written around is still in `src/Economicon.Persistence/SaveMetadata.cs`, judged against
`EngineInfo.SimulationVersion`, so losing the refusal sends a reader back to the page rather than leaving the
page wrong in the other direction. Red before the page was fixed: 3 of the 4 failed, the fourth being the
engine-source one. Renaming `RefuseAnotherSimulationVersion` fails it (checked by renaming it and reverting).

**The behaviour test.** `SaveReaderTests.Load_OfASaveOfAnotherSimulationVersion_RefusesNamingBothVersionsAndWritesNoStore`
takes a real save of a world that ran four ticks, writes another simulation version into its head, and loads
it into a world that has also run: the load throws naming both numbers, and the loaded world is left at its
own tick with its own state hash. The file already held the browse-path refusal (`ReadMetadata_...`); the load
path is where a store could have been written before the refusal, and nothing covered it. Both go red when
the comparison in `RefuseAnotherSimulationVersion` is neutralised (checked, then reverted).

**Looked at it, not only the tests.** `econ run scenarios/core-load.json --save game.esav` wrote a 1.5 MB
save; loading it back is green ("Save made with 0 packs", exit 0). Writing simulation version 2 into bytes 5
to 8 of a copy and loading that gives exactly what the page now promises:
`Cannot load '...': The save is of simulation version 2, and this build reads version 1.`, exit 2. The scratch
folder was removed afterwards.

**Evidence.** Fast check GREEN in 57.7s (8 of 40 test projects, no notes for review). `UpdatePageTests` 4
passed, `SaveReaderTests` 11 passed, and the slow `EngineUpdateTests` still passes (1 m 3 s), which is the
other test this page is held by.

### Notes for review this change adds

- None. No setting, golden file, analyzer or existing test was touched; the one existing test file gained a
  test and lost nothing.

### Follow-ups

- The page's claim that a save "refuses it before any of the world reaches a store" is now held for the
  simulation version and was already held for the format version, the stores and the modules. Nothing holds
  the same for a content fingerprint that differs, which `SaveLoad` checks elsewhere; the page does not lean
  on it, so this is a note.

## Adversary round 2 (2026-12-26, commit 496f1363)

**Verdict: SHIP.** No blocking findings. The round confirmed round 1's three fixes only, as the workflow doc
asks of a second round; it swept nothing new. `check.ps1 -Whole` was green for it in 170.8s with no notes for
review, and it re-ran the relevant slow sets in Release in a throwaway worktree: `EngineUpdateTests` and
`UpdatePageTests` 5 passed in 1m12s, `SaveReaderTests` 11 passed.

### The three fixes, each confirmed with a revert test

- **T9, the update page's saves claim.** The page now names the simulation version, the refusal at the save's
  first bytes and the two choices, and the old promise is gone from the whole guide (grepped, not only the new
  section). Reverting the page to its round-1 wording fails 3 of the 4 `UpdatePageTests`, exactly as the T9
  entry records. The adversary also wrote a *vague* version that keeps the two choices but drops the refusal:
  that still fails, so the drift the acceptance names is caught. Neutralising the comparison in
  `SaveMetadata.cs:136` fails both the new load probe and the pre-existing browse test, and the probe asserts
  both version numbers appear in the message.
- **`econ help` for `new-game`.** `Verbs.cs:137` now names the game, program and test projects, which matches
  the three `.csproj` files `GameStarter` writes; checked by running `econ help`, not only by reading it.
- **Page 1's grey-box claim.** Every opening fence on all eight numbered pages was enumerated against
  `GuideBlock`/`GuideDirective`: the forms are `run`, `change=`, `file=`, `matches=`, `prints` and `aside`, and
  `aside` is the only one the walk does nothing with, so the new sentence is true of every box the numbered
  pages use.

It also read the whole `5efa8cf0..HEAD` diff for a weakened check and found none: nothing removed, skipped,
renamed or loosened, no suppression, budget, golden, package or CI change, goal.md untouched.

### Notes fixed in this session

- Page 1 said "every command and code box on these pages is run by a test", and a reader who follows the link
  to `updating-the-engine.md` lands on five `pwsh` boxes that the walk does not run (three of them carry
  `<the old commit>` placeholders and are not meant to be pasted). Page 1 now says the eight numbered pages,
  and says the side pages are held by tests of their own that each page names. `updating-the-engine.md`'s
  *How this page is kept true* now opens by saying its own commands are not part of that walk. No test
  asserted either sentence; the fast check is green after the edit.

### Notes taken as follow-ups

- `UpdatePageTests` holds the page by substrings, so a page that keeps the vocabulary and reverses the meaning
  would still pass - the adversary demonstrated it with "never refuses the save". The behaviour itself stays
  held by `SaveReaderTests`, so the exposure is prose only, and the guard the adversary could suggest (banning
  a list of negative phrases) is no less fragile. Worth a better idea than a word list, not a task.
- The new probe's `WritesNoStore` half is weak: both worlds are built and advanced the same way, so a refusal
  moved to *after* the store load would still pass. It copies the pattern of the
  `Load_OfALaterFormatVersion_...` test beside it, so it is not a regression; a save of a differently-advanced
  world would make those two lines bite.

### Round 1 items, unchanged

None of round 1's seven follow-ups or three recorded risks was made worse by the fixes, and none is re-opened
here. *Done when* item 6 stays half-evidenced locally; the pull request's three-system run settles it.

## 2026-12-26 - Orchestrator: the tests put a real engine folder beside the game
- Pull request run 51931703031, `quality (ubuntu-latest)`: `GuideTests`, `NewGameBuildsTests` and `EngineUpdateTests` could not build `Economicon.Host` in the created game. The engine stood beside the game as a link; the log shows the restore writing each engine project under the link's path and the real one. Windows junctions did not show it.
- `RepoCopy.CreateAtAsync` and `CreateFilesOnlyAtAsync` now make the copy itself at `<folder>/economicon`, as a reader's checkout is. No assertion changed. `LinkedFolder` is back to what `main` has.
- Follow-up, not covered: a game beside a linked engine checkout on Linux does not build.
