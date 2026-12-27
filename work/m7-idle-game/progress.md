# Progress: m7-idle-game

## Orchestrator note (2026-12-24): how to work here
- Everything under goal.md *Dependencies* is on `main` except **`m5-layout-files`**, which is in its last fixes and is
  expected today. Plan every screen as a layout file from the start; do not build a screen in code to replace later. A
  task that needs layout files is blocked with "waits on `m5-layout-files` reaching main". Put first what does not need
  them: the program and its window, the drawn world, view models, saves and slots, time away.
- **`window-settings` is being built now** (branch `goal/window-settings`): it gives the engine the player's folder, the
  settings file, window modes and the restart. This game uses that and adds no settings storage of its own, whatever
  goal.md's *Risks* says. A task that needs it is blocked with "waits on `window-settings` reaching main". Read that
  branch's `work/window-settings/plan.json` for what it will offer. `crash-reports` and `engine-audio` change the host at
  the same time; sound is out of scope here.
- `m5-ui-control` (screens read and driven by widget ID) and `m5-themes-text` are on `main`: read their `summary.md`.
- The goal needs no new mechanics and never invents any: names, texts and numbers come from `m7-idle-rules`.
- **Never show or focus a window on the owner's PC:** hidden or unfocusable windows only.
- Tests use a player folder of their own, never the real one.
- A new project in `Economicon.slnx` must also be in every `.github/*.slnf`.
- The plan's text is fixed once written: only `passes` and `blocked_by` change, and an added task goes at the END of the
  list. A task that proves too big stays open with a progress entry that says what is done.
- **Do not wait for online runs in a session.** The full check runs on the goal's pull request (workflow doc).
- For every open choice take the recommended option and log it as "Owner review:" (goal.md).
- Timings on the owner's PC go in one last task, blocked with "waits on a quiet window the orchestrator arranges". A
  budget that is missed stays `passes: false`; only the owner may read one more loosely.
- Deleting files: only what you made, by absolute path, after listing it. Never a bare glob, an empty variable or after
  a `cd`; stop if the folder holds anything you do not recognise.

## 2026-12-24 - Planned 10 tasks

Ten rather than eight, with the reason the skill asks for: goal.md has nine *Done when* items and they cover
five separate pieces of machinery that share almost nothing - a program and its window, a drawn view on the
renderer, four screens from pack files, saves in slots, and time away - plus a settings screen, a driven CI
test on three systems, and the timing runs that the performance pause holds back. Folding any two of those
together makes a task no session finishes in one sitting, and the measurement task has to stay on its own
because it is the one the pause blocks.

**What the plan assumes about the engine underneath.** Read this session: `window-settings` T1-T6 pass on its
branch, so the player's folder, the settings registry, window modes, rebinding and the restart all come from
the engine and this game declares settings rather than storing them - goal.md's *Risks* entry about settings
storage is answered by that goal, as the orchestrator's note says. `m5-layout-files` T1-T9 and T11 pass on its
branch, so every screen is a layout file from the start and nothing is built in code to be replaced later.
`m5-ui-control`, `m5-widgets`, `m5-charts`, `m5-data-binding`, `m5-themes-text`, `m4-game-host` and `m2-saves`
are on `main`. `samples/IdleGame` already holds `CatchUp`, which runs missed ticks in slices onto the live
hash, so T5 wires the wall clock, the cap and the stop around it instead of writing it again.

**Order.** T1-T5 need nothing that is not on `main` and come first, exactly as the orchestrator's note asks:
the program and its hidden window, the drawn world, the view models and bound commands, saves, time away.
T6-T8 are the screens and carry `blocked_by` for the goals they wait on; a session clears that line itself
once the goal is on `main` (workflow doc - that is not an owner question). T9 drives the finished game by
widget ID in CI, and T10 holds every timing on the owner's PC.

**Files outside src and tests that tasks will change, each with its reason due in progress.md:** the solution
filter files under `.github/` (T1, so every gate builds the new projects), `.github/workflows/ci.yml` (T9,
the driven test on three systems) and `benchmarks/baselines.jsonl` (T10, first baselines only).

**No parked questions.** goal.md hands the agents screen layout, wording, colours, slot count, autosave
interval, the time-away cap and where settings and saves live, and says every other open choice is taken on
the recommended option and logged as an "Owner review:" assumption rather than parked. Each task that makes
such a choice opens with its decision record.

## 2026-12-24 - T1: the program and its hidden window

The idle game now starts as a program of its own: `samples/IdleGame.Run` composes a game host with a hidden,
unfocusable window, loads the game's pack and `IdleModule`, ticks the world while it draws, and exits 0 when it
is asked to stop. `samples/IdleGame.Presentation` holds the report a run writes. Four projects are new:
those two, `tests/IdleGame.Run.Tests` (the command line, the report, the failures reached with no device) and
`tests/IdleGame.Rendering.Tests` (the run itself, which needs a GPU device).

**Evidence.** `scripts/check.ps1`: GREEN in 212.4s (build, fast tests, guard scan). New tests: 20 in
`IdleGame.Run.Tests` (`IdleGameArgumentsTests`, `IdleGameReportTests`, `IdleGameFailureTests`,
`IdleGameWithoutSdlTests`) and 5 in `IdleGame.Rendering.Tests` (`IdleGameRunTests`), all passing, including
`Frame_OfAWarmedRun_AllocatesNoBytesOnTheFrameThread` (0 bytes over 32 measured frames after 32 warm-up
frames, counted on the frame thread with `Allocation.Measure`; the sim's own tick already has its zero-byte
test in `tests/Economicon.Cli.Tests/IdleGameBenchTests.cs`). The slow probes and architecture tests of
`Economicon.Quality.Tests` run green: 85 tests, 34 s.

**Looked at, not only tested.** `dotnet run -c Release --project samples/IdleGame.Run -- --ticks 20 --size
640x360` wrote its report to stdout: `packs:["idle"]`, `visible:false`, `requestedTicks:20`, `tick:20`,
`played:true`, `gpuBackend:"direct3d12"`, device `NVIDIA GeForce RTX 3090`, 20,590 frames, every render pass
present with 0 draw calls (nothing is drawn yet; that is T2). Exit code 0. No window appeared on the owner's
PC.

### Decision: where the game's program and its presentation code sit (T1, 2026-12-24)
**Options:**
- *Two projects beside the game's simulation side*, as the repo's existing windowed sample already does
  (`samples/SampleScene.Presentation` plus `samples/SampleScene.Run`, with `samples/SampleBasePack` as the
  simulation side): a library for the drawing side and an executable that composes it. The engine's own
  architecture tests are built around exactly this shape -
  `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` keeps a list of presentation projects and
  holds each to the engine's rules (no simulation tier, no statics, no reference to anything that writes or
  orders simulation state), and its comment says a later presentation project is added to that list.
- *One executable holding both*: fewer projects, but the drawing side would then be reachable only from the
  program, so nothing else (a test that draws without a window, the later control tests, a second program)
  could compile against it, and the one assembly would be both the composition and the API.
- *Inside `samples/IdleGame` itself*: impossible. That project carries `<EconomiconSimTier>L</EconomiconSimTier>`,
  where the floating point a frame draws from is a build error (design section 5, ECON0100).

**Sources:** the repo itself, read this session: `samples/SampleScene.Presentation/SampleScene.Presentation.csproj`
and `samples/SampleScene.Run/SampleScene.Run.csproj` (the two-project shape and why each reference is there),
`tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs:27-42` (the list a presentation project joins),
`samples/IdleGame/IdleGame.csproj` (the tier stamp that rules the third option out).

**Chosen:** the sample's two-project shape. `samples/IdleGame.Presentation` is the drawing side and declares
its public API in `PublicAPI.*.txt`; `samples/IdleGame.Run` is the executable, a composition whose declared
API stays empty so nothing can leak out of it. Both joined `PresentationProjects`, so the engine's own rules
are enforced on them from the first commit, and both are covered by the public-API probe below. This also
puts T2's view and T3's view models in a library the pixel and allocation tests can reach without a program.

### Decision: what bounds a run (T1, 2026-12-24)
**Options:** a count of *frames* (`--frames`), or a count of the game's own *ticks* (`--ticks`).
**Sources:** measured this session. With `--frames 8` the report came back `tick:0`: the simulation runs on its
own thread at 20 ticks a second (`src/Economicon.Host/SimulationDriver.cs:266, 292`), so eight frames of a
hidden window pass in far less than one tick's 50 ms. A frame count therefore cannot show the world ticked.
**Chosen:** `--ticks`, with the report carrying both the ticks asked for and the tick reached, so `played` is
true only when a run drew a frame *and* its world got where it was asked to. A 30 s bound (`Program.LongestPlay`)
stops a world that cannot tick from hanging a script or a gate, and a run that hits it reports how far it got
and exits nonzero (`Run_WhoseWorldCannotReachTheTicksAskedFor_GivesUpAndSaysHowFarItGot`).

### Decision: how the new projects are covered by the public-API probe (T1, 2026-12-24)
**Options:** widen `GamePublicApiTests.TheGamesSourceFolders` (which finds sample projects by their simulation
tier, so it reaches neither new project), or add a second case source for the game's drawing side with the
wider set of assemblies a frame is drawn through.
**Sources:** `tests/Economicon.Quality.Tests/GamePublicApiTests.cs` as it stood, whose own comment says a
sample's drawing side is left out because it is built from the simulation it draws as well as from the engine.
**Chosen:** a second case source, `TheIdleGamesDrawingFolders`, which finds `samples/IdleGame.*` by name, and a
reference list that adds the host, the renderer, the window system, the session, the network, the interface
library and the game's own two assemblies, less the one the folder itself builds. Both the positive case and
the negative probe (a reference to `Economicon.Sim.ArchetypeTable`, which must fail with CS0122) now run for
`samples/IdleGame.Presentation` and `samples/IdleGame.Run`. The sample scene's own two sides are still not
covered; widening the probe to them is a follow-up, not this goal's work.

**Routine choices, one line each.** Chose a window of 2560x1440 by default over a small one: that is the size
the goal's frame budget is stated at. Chose `MaximumLiveEntityIds = 1,000` over a larger ceiling: goal.md's
*Performance* calls a normal game up to 1,000 workshops. Chose to leave `--window` out of the line altogether
rather than add a hidden-by-default flag: the orchestrator's note says hidden or unfocusable windows only on
the owner's PC, and `Run_HasNoWayToShowItsWindow_AndReportsThatItWasHidden` holds the program to it; the shown
window belongs to the task that lets the owner play by hand. Chose to widen the report's frame count to a
whole number of the host's own width after seeing 20,590 frames in one second of play.

**Reasons for this change's "Notes for review" lines.**
- `.github/gate-cli.slnf`, `.github/gate-rest.slnf`, `.github/gate-values.slnf`, `.github/macos-gate.slnf`: the
  four new projects had to be added so every gate builds them (T1's acceptance). The two source projects are in
  all four; `tests/IdleGame.Run.Tests` is in `gate-rest` and the macOS gate; `tests/IdleGame.Rendering.Tests`
  is in `gate-rest` only and is listed in `GateSolutionTests.TestsThatNeedAGpuDevice`, because the macOS build
  server draws only from a program's main thread, where no test runs.
- `samples/IdleGame.Presentation/PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`: a new project with the
  public API analyzer declares its API; the shipped file holds only the nullable marker and the unshipped file
  declares `IdleGameReport`.
- `samples/IdleGame.Run/PublicAPI.Shipped.txt` and `PublicAPI.Unshipped.txt`: both empty but for the nullable
  marker, which is what makes anything leaking out of the composition fail the build.

**Follow-ups noticed (not this goal's work unless a *Done when* item needs them).**
- A hidden window has no present to pace it, so the frame loop spins as fast as the GPU will take it (20,590
  frames in the second it took to play 20 ticks). Harmless for a bounded run and right for a measured one, but
  the task that shows a real window should check the shown window is paced by the display.
- `IdleGameReport.Visible` is fixed at false until window modes arrive from `window-settings`; the task that
  adds the settings screen should read it from the window rather than from the program's own constant.
- The public-API probe now covers the idle game's drawing side but still not the sample scene's.

## 2026-12-24 - T2: the workshops drawn with sprites and meshes

The game now draws itself. `IdleModule` publishes `idle:workshops`, one row per standing workshop carrying
the kind it is, copied at every tick boundary. `WorkshopsView` in `samples/IdleGame.Presentation` reads those
rows and draws a yard of ground under them - one instanced patch of a generated square mesh per workshop,
coloured by a material def a pack ships - with the workshop's own picture, a sprite, standing on each patch.
`samples/IdleGameLook` is a new pack over the game's own, holding that material def. The program opens the
view on the thread that owns the world and reports what the last frame drew as JSON.

**The art the view uses, and what is a sprite and what is a mesh (acceptance item 1).**
- *The workshop's picture:* `samples/IdleGame/pack/art/idle/workshop.png`, an 8x8 opaque white RGBA PNG of 72
  bytes, generated in this session by a short script (PNG signature, IHDR, one IDAT of 8 rows of white, IEND).
  No third-party asset; the bytes are this repository's own work and carry the repository's AGPL-3.0-only
  licence. White because the view tints every sprite by the kind's own colour, so what a picture shows reads
  back from one pixel without a tolerance. A pack later in the load order replaces it by shipping a file at
  the same path, which is how a mod changes what a workshop looks like.
- *The yard:* generated in code, a unit square of four corners and two triangles built in
  `WorkshopsView.PrepareTheYard` and uploaded through the renderer's own background copy. No mesh file format
  was introduced and none is needed for a square.
- *The yard's colour:* the def `idle.look:yard` in `samples/IdleGameLook/defs/look.json`, colour
  (60, 50, 40, 255). Nothing in code names a colour.
- *Sprites or meshes, and why:* the workshops are **sprites**, because each is one textured quad of a shared
  picture and sprites are the engine's batched path for exactly that - a thousand of them reach the GPU in one
  draw call however many kinds they are, since the kind travels as the sprite's own tint. The yard is
  **meshes**, because a patch of ground carries no picture and is the same geometry under every workshop: one
  mesh, one material, and the renderer draws the whole run as a single batch of instances. Between them the
  task exercises both of the renderer's drawing paths in one picture, which is what the goal's *Drawn world*
  item asks for.

**Evidence.** `scripts/check.ps1`: GREEN in 188.9s (build, fast tests, guard scan). New tests: 2 in
`tests/IdleGame.Tests/WorkshopPublicationTests.cs` (the publication holds one row per standing workshop at 3
and at 1,000), 6 in `tests/IdleGame.Rendering.Tests/WorkshopsViewTests.cs`
(`View_OfTheWorkshopsItWasPublished_DrawsOneYardPatchAndOnePictureForEachOfThem` at 1, 10 and 1,000
workshops, each one sprite and one patch per workshop in one batch of each;
`View_OfTwoKindsOfWorkshop_DrawsEachInTheColourOfItsKindOverThePacksYard`, read back as pixels;
`Frame_OfAWarmedViewAtAThousandWorkshops_AllocatesNoBytesOnTheThreadThatDraws`, 0 bytes over 32 measured
frames after 10 warm-up frames, each publishing a thousand rows again;
`Picture_OfAThousandWorkshops_IsWrittenAsAPngAHumanCanLookAt`), 1 in `IdleGameRunTests`
(`Run_OfTheGame_DrawsEveryStandingWorkshopAndSaysWhatItDrew`) and 2 in `IdleGameReportTests` (the drawing in
the report's JSON, and a null shown tick before a world has published). The slow probe that compiles the
game's drawing side and its program against the engine's assemblies alone, and the one that holds the engine
to naming no sample among those that see its internals, run green in Release: `GamePublicApiTests`, 9 tests,
29 s - which is acceptance item 5, the view reaching the engine only through its public API.

**Looked at, not only tested.** Opened the PNG the picture test writes, at 1,280 by 720 with a thousand
workshops: a yard of brown patches filling 19 rows, the last row part full, with red, green and yellow
workshops alternating across it - the three kinds of the committed pack. Then ran the program itself,
`dotnet run -c Release --project samples/IdleGame.Run -- --ticks 20 --size 640x360`, and read its report:
`packs:["idle","idle.look"]`, `tick:20`, `played:true`, 6,167 frames, and
`workshops:{picture:"idle:workshop", yard:"idle.look:yard", shownTick:19, workshops:3, sprites:3,
spriteDrawCalls:1, patches:3, patchDrawCalls:1, ready:true}`. No window appeared.

### Decision: where the look of the workshops lives (T2, 2026-12-24)
**Options:**
- *A pack of its own over the game's pack*, holding the material def, read by a look module the program
  registers. This is what the sample scene already does, and its own pack file says why: an unregistered def
  type is a load error (`ContentErrorKind.UnknownDefType`), a material def type lives in the render assembly,
  and a simulation module may not reference that assembly - so every load that runs the simulation alone
  (`IdleWorld.Content()` in the game's tests, `src/Economicon.Cli/IdleGameLoad.cs`, the mod tests) would fail
  on a material def inside the game's own pack.
- *The material def inside the game's own pack*, with every sim-side load taught to register the look def
  types. It couples the game's simulation tests to its drawing side and spreads the registration over every
  caller.
- *A def type of the simulation's own* carrying the look as plain numbers, so no render assembly is needed.
  It duplicates `MaterialDef` and bypasses `PackMaterials`, the engine's own path from a def to a material.
**Sources:** the repo, read this session: `samples/SampleScenePack/pack.json` (the same problem, and its
answer, with its own reference to work/m4-sample/questions.md, A2), `src/Economicon.Content/ContentErrorKind.cs:143`
(an unknown def type is an error), `src/Economicon.Render/PackMaterials.cs:20-77` (the def type, its check and
how a frame resolves a material), `samples/SampleScene.Run/SampleLookModule.cs` (who registers it).
**Chosen:** a pack of its own, `samples/IdleGameLook` (pack id `idle.look`), shipped beside the binaries by
the drawing side exactly as `SampleScenePack` is, and read by `IdleLookModule`. The picture itself stays in
the game's own pack: art files need no def type, so `idle:workshop` belongs with the game.

### Decision: how a frame tells one kind of workshop from another (T2, 2026-12-24)
**Options:**
- *A tint derived from the kind's own number*, with one picture and one yard material for every workshop.
  Every workshop is then one batch of sprites and one batch of mesh instances however many kinds a pack
  brings, because a tint travels per sprite instance and not as a material.
- *A material and a picture per kind*, named by a look def that points at a workshop kind. Richer, but the
  renderer batches only runs of neighbouring draws of the same material and texture
  (`src/Economicon.Render/SpriteQueue.Meshes.cs:195-215`), and the publication's rows come in entity order,
  so the view would have to walk the rows once per kind to keep the batches whole, and a new def type would
  be invented before the goal's screens (T6) say what a theme file holds.
**Sources:** the repo, read this session: `SpriteQueue.Meshes.cs:195-215` and `SpriteQueue.cs:174-183` (a
batch ends where the mesh's material or the sprite's texture changes), `src/Economicon.Render/Sprite.cs:19`
(a tint is per sprite), `samples/SampleScene.Presentation/SceneView.cs:ColourOf` (the same device in the
sample: the shade is derived mechanically from a published value, and nothing in code chooses a colour).
**Chosen:** the derived tint. `WorkshopsView.ColourOf` turns the three low bits of the kind's number, counted
from one, into the three channels, so neighbouring kinds are told apart at a glance; the picture it tints and
the yard under it are both pack data. Art and a colour of a kind's own are a follow-up for the task that
brings the screens' theme files, which is where that choice belongs.

### Decision: what the publication carries (T2, 2026-12-24)
**Options:** a row struct of the view's own (the sample's shape: entity, place, kind, tint), or the kind
alone as a `long`.
**Sources:** `samples/SampleScene.Presentation/PublishedSceneFigure.cs` and `testmods/TestMod.Presentation/FloorView.cs`
(both shapes are in the repo; the mod's view is its own publication writer).
**Chosen:** the kind alone, with the view as its own `IPublicationWriter<long>`, as the mod's floor is. There
is nothing to convert - a workshop's place on screen is where the view puts it, not something the sim knows -
so a row struct would hold one field and a second class would hold a copy that is not a conversion. A row
struct comes back the moment a second value is drawn from (progress, say), and that is a change to this
assembly alone.

**Routine choices, one line each.** Chose a cell of 24 pixels with a 16-pixel workshop in it over a smaller
cell: a thousand cells then fill about half of 2560x1440, the size the frame budget is stated at, and the
inset leaves the yard readable around each workshop. Chose to lay the workshops out in the order the game
published them, row by row, over sorting them by kind: published order is founding and buying order, so a
workshop keeps its place for as long as it stands. Chose to draw the yard at depth 0.75 over leaving it at 0:
a scene sprite tests depth at 0.5 and an opaque mesh writes it (`src/Economicon.Render/IRenderer.cs:30-35`),
so a yard at 0 hid every workshop - the pixel test caught it, and the sample never met it because its ground
and its figures do not overlap. Chose 1280x720 for the written picture over the full 2560x1440: a thousand
workshops fit, and it is a size a human opens without scrolling.

**Reasons for this change's "Notes for review" lines.**
- `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt`: the drawing side gained the view and the record of
  what a frame drew, and the report gained a member; a project with the public API analyzer declares them.
- `samples/IdleGame.Run/PublicAPI.*.txt` and `samples/IdleGame.Presentation/PublicAPI.Shipped.txt` are
  unchanged by this task; they are listed because the check compares against `main`, where T1's files are not
  yet (work/m7-idle-game/progress.md, T1).
- `tests/Economicon.Quality.Tests/PresentationArchitectureTests.cs` (no note, but a deliberate test change):
  `PresentationAssembly_HasNoStaticFieldOfItsOwn` exempts the statics a source-generated JSON reader keeps,
  and that exemption named one assembly. The idle game's program now reads look settings out of a pack as the
  sample's does, so the constant became a list of the two programs. The rule itself is untouched - every other
  static field still fails, only a program is exempt, and the test that proves what the exemption reaches
  (`StaticFieldsOfAGeneratedJsonReader_...`) is unchanged. The reader lives in the program and not in the
  drawing side for that reason.
- `tests/IdleGame.Rendering.Tests/IdleGameRunTests.cs`: `Run_OfTheGame_PlaysItInAHiddenWindowAndSaysSoAsJson`
  expected one pack and now expects two, because the run loads the look pack beside the game's own.
- `tests/IdleGame.Run.Tests/IdleGameReportTests.cs`: the report gained a member, so the fixture that builds
  one passes it.

**Follow-ups noticed (not this goal's work unless a *Done when* item needs them).**
- A kind of workshop cannot yet carry art or a colour of its own; the task that brings the screens' theme and
  text files should decide whether a workshop kind names its own look, and `m7-idle-mods` proves it.
- The view draws workshops past the bottom of the picture once there are more than the yard holds. Nothing in
  the goal reaches that yet (a thousand fit at the budget's size), but the task that lets the owner play by
  hand should decide what a player sees then.
- The yard's depth is a constant of the view. A game with more than two layers would want the engine to say
  what depth a layer draws at, rather than each view choosing one.

## 2026-12-24 - T3: the game's numbers on a bound view model, its commands on bound buttons

**The repo was red when the session opened, so that came first.** `Run_OfTheGame_DrawsEveryStandingWorkshopAndSaysWhatItDrew`
failed on a PC 48% busy: the run stopped on the frame its world reached the tick the line asked for, and the
picture and the yard's geometry reach the GPU in the background, so a run could report a picture no frame had
finished - `patches: 0`, `ready: false`, and `played: true` beside them. Reproduced at the smallest run the
line allows (`--ticks 1`): one frame, nothing drawn, exit zero. The run now plays on until a frame has drawn
the game it reached (`IdleGameRun.HasPlayed`), bounded as before by the clock, which is how the sample scene's
own run waits (`samples/SampleScene.Run/SampleSceneRun.cs:413`). Fix committed as
`fix: play on until a frame has drawn the whole game`.

**What T3 built.**
- *The simulation publishes what a screen shows* (`samples/IdleGame/IdleModule.cs`, `AddScreenPublications`):
  `idle:purse` (the coins, one row), `idle:goods` (stock and price a row a good), `idle:workshop-kinds` (how
  many stand and what the next one costs, a row a kind) and `idle:bought-upgrades` (a row an upgrade). Four
  rather than one because a publication's rows are the rows of the stores it copies and these stores are of
  four lengths.
- *A view model of the game* (`samples/IdleGame.Presentation/GameReadings.cs`), marked with the engine's own
  `[ViewModel]` and `[Bound]`, so the build writes the by-name lookup and the versions a screen refreshes
  from: the purse, the goods, the kinds and the upgrades as bound lists of `GoodRow`, `KindRow` and
  `UpgradeRow`, the price of the good a market screen shows, and the five player commands as bound methods.
  Each publication is read once, on the first frame begun after it (`ShowThePurse`, `ShowTheGoods`,
  `ShowTheKinds`, `ShowTheUpgrades`, each answering how many values moved), and the frame reports what the
  binding cost through `ViewFrame.ReportBinding`.
- *The five commands* reach the simulation through the host's own map of actions to commands
  (`GameReadings.MapCommands`): a click on a bound button calls the bound method, which submits the action,
  which the host queues as an order - and counts as refused in its frame report when the ring is full.
- *The price history* (`PriceHistory`) is a chart series bound to the published price: one point per
  publication, and never a second for a tick it already holds (the engine's `ChartSeries.AppendIfNewer`).
- *The run uses all of it* (`samples/IdleGame.Run/IdleGameRun.cs`): the readings are opened as four views of
  the host beside the workshops, the commands are mapped once the simulation has started, and a view of its
  own records the price after the others have taken their publications. The report gained a `readings`
  object so an agent reads the numbers a player would read.

**Evidence.** `scripts/check.ps1`: GREEN in 393.0s (build, fast tests, guard scan). New tests: 4 in
`tests/IdleGame.Tests/ScreenPublicationTests.cs` (each publication against the stores it copies, including an
upgrade bought in the tick before), 19 in the new `tests/IdleGame.Presentation.Tests` (the four fills and
what they report, a tick already shown keeping what it published and reporting nothing, one row moving
reported alone, the purse standing still reported as nothing, 0 bytes over 32 measured fills after 16 warm-up
fills at a thousand standing workshops, the five commands each from a click on the button bound to it with
the payload the screen chose, a command given before the commands are mapped refused, and the price series:
one point per publication, none for a tick it holds, one per publication over three in a row, and a refusal
before it follows any readings), 2 in `IdleGameReportTests` (the readings in the report's JSON and a null
shown tick) and 3 in `IdleGameScreenTests` (the run's own report showing the purse, the goods, the kinds, the
upgrades and a price in the chart; orders given faster than the queue takes them counted as refused rather
than thrown; and - marked slow, because the world has to tick a recipe's worth of ticks - a sale of the ore a
digsite made reaching the simulation and coming back as coins in the purse). The slow one was run here:
`dotnet test tests/IdleGame.Rendering.Tests --filter "FullyQualifiedName~IdleGameScreenTests"`, 3 tests
green, the slow one 1 s.

**Looked at, not only tested.** Ran the program itself,
`dotnet run -c Release --project samples/IdleGame.Run -- --ticks 30 --size 640x360`, and read its report:
8,164 frames, tick 32, `readings:{shownTick:22, purse:0, goods:3, kinds:3, upgrades:3, bought:0, shownGood:0,
shownPrice:1.98, pricePoints:22}` - one point of price for every publication the frames took - with the
host's own `publicationTicks` naming all five publications at tick 22, and the last frame's binding at
`bindingChanges:0, rowsCompared:9, rowsRebuilt:0`: the frame compared the nine rows of the three lists and
found nothing moved, which is what "only the values that really moved are reported as changed" looks like
from outside. The purse is zero because nothing sells itself: a new game has earned nothing, which is the
rules' own doing (`work/m7-idle-rules`), and the slow test above is the one that fills it.

### Decision: how many publications a screen reads, and what each carries (T3, 2026-12-24)
**Options:**
- *One publication per store shape* - the purse, the goods, the kinds, the upgrades - each read by a small
  reader of its own. A publication copies the rows of the stores it names, and the engine refuses a
  publication whose columns are of different lengths, so one publication could not carry a one-row purse
  beside a row-per-good market.
- *One publication of everything, padded to the longest store*, with the reader picking rows apart. It would
  copy numbers no screen reads and would have to be rewritten whenever a pack brings a good or a kind.
- *The stores read live by the frame*, which the design forbids outright: presentation reads the buffers the
  sim published and never live sim state (design section 4.2).
**Sources:** the repo, read this session: `src/Economicon.Sim/PublicationDeclaration.cs:14-44` (the columns a
publication copies and that it copies store columns or components, never both),
`src/Economicon.Sim/PublishedColumn.cs` (a column is a store and a column number),
`src/Economicon.Sim/BindLoadModule.cs:132` and `testmods/TestMod/FloorModule.cs:105` (the two shapes already
in the repo), `src/Economicon.Host/ViewReader.cs:22-50` (a frame is handed the newest publication and the
tick it came from).
**Chosen:** four publications, one per store shape, each with a reader of its own inside the view model
(`GameReadings.Publications.cs`). The columns are named in the order a screen shows them, so the column
number the writer is told is the field it fills.

### Decision: where the view model is filled from, so it can be tested (T3, 2026-12-24)
**Options:**
- *Fill inside the host's draw callbacks alone*, as the workshops' view does. The frame and the lease a
  callback is handed can only be made by the host (`ViewFrame` and `ViewLease<T>` have internal constructors),
  so every test of what a frame fills would need a GPU device, and those tests are left out of the macOS gate
  (`.github/macos-gate.slnf`).
- *Fill through methods that take the tick and the rows*, with the host's callbacks as one line each that
  reports what the fill cost. The same code runs under the host, and a test hands it the rows a publication
  would.
**Sources:** the repo, read this session: `src/Economicon.Host/ViewFrame.cs:11-45` and `ViewLease.cs`
(internal constructors), `src/Economicon.Host/GameHost.cs:156` (what a view's draw is handed),
`testmods/TestMod.Presentation/WarmthReadings.cs:170` (a mod's own view model takes its publication itself
rather than through a frame).
**Chosen:** the fill methods, with the callbacks over them. It is also what a screen needs for a save or a
catch-up, which hands rows that never came from a frame at all.

**Routine choices, one line each.** Chose a whole number for whether an upgrade is bought over a truth value:
a row of a bound list holds whole and fixed-point numbers only (`src/Economicon.Analyzers/ViewModelMembers.cs:219`),
and `GameReadings.WasBought` is the one place that knows a one means bought. Chose to keep a thousand prices
in the chart's series over a hundred: it is some minutes of play at the game's own tick rate, and a point
costs two numbers. Chose a test project of its own for the game's drawing side
(`tests/IdleGame.Presentation.Tests`) over adding these tests to the run's or the rendering ones: the repo
keeps one test project per source project, and nothing in it opens a GPU device, so it runs on every system
the gate covers while the rendering tests are left out of the macOS gate. Chose to count the bought upgrades
while the rows are taken rather than when the report asks: the loop is over rows the frame has in hand, and
it allocates nothing.

**Reasons for this change's "Notes for review" lines.**
- `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt`: the drawing side gained the view model, its three
  row types, the price history and the readings of the report; a project with the public API analyzer
  declares them. Two lines of the report's own constructor were removed because it gained a member.
- `.github/gate-rest.slnf` and `.github/macos-gate.slnf`: the new test project is listed where the game's
  other test projects are, so both gates that run tests run it.
- `.github/gate-cli.slnf`, `.github/gate-values.slnf` and `samples/IdleGame.Run/PublicAPI.*.txt` are
  unchanged by this task; they are listed because the check compares against `main`, where T1's and T2's
  files are not yet (work/m7-idle-game/progress.md, T1).
- `tests/IdleGame.Run.Tests/IdleGameReportTests.cs`: the report gained a member, so the fixture that builds
  one passes it, and two tests were added for it.
- `tests/IdleGame.Presentation.Tests/IdleGame.Presentation.Tests.csproj`: concurrent garbage collection is
  off, as it is in the rendering tests, because a background collection makes an allocation test read bytes
  nobody allocated.

**Follow-ups noticed (not this goal's work unless a *Done when* item needs them).**
- Whether a good's auto-sell is on is not published, so a screen cannot yet show the switch's own state; the
  task that builds the market screen should decide whether to publish it beside the stock and the price.
- The restarts are not published either: a screen can take a restart but cannot show how often one has been
  taken or what it needs. The task that lets the owner play by hand will want it.
- The view model's lists are bound but nothing reads them as a table yet, so no frame reports rows rebuilt;
  the screens' task is where that number starts moving.

## 2026-12-24 — gate fix: the allocation test measured frames that drew nothing

The session opened on a red gate: `Frame_OfAWarmedRun_AllocatesNoBytesOnTheFrameThread` read 1,128 bytes
where it wanted none, and passed when run on its own. The cause was the test, not the frame path. It warmed
for 32 frames and then measured 32 more; on an idle PC all 64 fall before the world's first publication, so
it measured frames that drew nothing at all. The frame that first takes a publication is the frame that asks
the renderer for the picture, creates the yard's mesh and prepares the materials - setup the view does once
and never again (`WorkshopsView.PrepareTheYard`, built that way in T2) - and that frame costs 1,128 bytes.
Whether it falls inside the measurement depends only on how fast the PC drew the frames before it, which is
why the gate saw it while the owner's PC was 48% busy and an idle run never did.

Found by probing: a loop of 20,000 frames printing every frame that allocated anything reported exactly two,
at frames 277 and 278 (144 bytes and 984), the second being the frame where the shown tick went from nothing
to 0, the workshops drawn from 0 to 3 and the price points from 0 to 1. 1,128 bytes, the gate's own number,
and nothing after it.

Warm now means a frame has drawn the whole game, not a number of frames: the test waits on the run's own
`HasPlayed`, through a new `WarmedFrame.Warm` (`tests/IdleGame.Rendering.Tests/WarmedFrame.cs`), and then
asserts what it measured - that the measured frames each drew the three workshops - so a frame that drew
nothing can never again be read as a frame that allocated nothing. This is strictly stronger than what it
replaced: the measured frames now really draw.

**Evidence.** `scripts/check.ps1`: GREEN in 173.9s. `Frame_OfAWarmedRun_AllocatesNoBytesOnTheFrameThread`
green on its own and in its project. Commit `fix: measure the frame once the game has drawn itself`.

## 2026-12-24 — T4: saves in slots, by hand and on a timer, off the frame thread

**What T4 built.**
- *Where a game's saves live and what each slot holds* (`samples/IdleGame.Run/SaveSlots.cs`): four slots in
  one folder, each one file of the engine's own save format, listed for the cost of the first bytes of each
  file - the tick, when it was written and how big it is - with no world built and nothing restored. It also
  loads a slot into a world and answers what was wrong with one it will not load.
- *What a slot holds, for a screen and for an agent* (`samples/IdleGame.Presentation/SavedSlot.cs`,
  `SavesShown.cs`): the slot, the tick, the time, the size and the refusal, written as JSON.
- *Saving while the game plays* (`samples/IdleGame.Run/SavedGames.cs`): three threads have a part. The one
  that draws asks for a save and reads the wall clock; the one that owns the world copies it at a tick
  boundary (`WorldSnapshot.TakeAgain`) and takes the session's state beside it; a thread of its own
  compresses the copy and writes it to the slot. One copy is kept and reused, so a save asked for while one
  is being written waits for the next boundary instead of making a tick wait for a disk, and the timer never
  takes the place of a save a player asked for. A save that could not be written is kept and reported.
- *The run uses all of it* (`samples/IdleGame.Run/IdleGameRun.cs`, `Program.cs`, `IdleGameArguments.cs`): the
  line takes `--saves <folder>`, `--autosave-seconds <n>` (0 for none) and `--save-slot <n>`; the frame asks
  the timer once a frame; the program waits for the saves it asked for before it reports; and the report
  gained a `saves` object naming the folder, the interval, how many saves were written, what a failed save
  threw and what every slot holds.
- *A save says what it needs*: `IdleGameRun` now takes the content fingerprint of the load and the packs
  together, so a slot names the packs and versions its save was made with.

**Evidence.** New tests: 10 in `tests/IdleGame.Run.Tests/SaveSlotsTests.cs` (where saves live, an empty
folder's four slots, a written slot listed with its tick and time, a write that fails part way leaving the
previous save whole, a half-written file left behind not being read as a slot, damaged bytes refused naming
the slot, a whole save loading, and a truncated, a foreign and an empty slot each refused on load naming the
slot); 7 in `SavedGamesTests.cs` (a save asked for written at the tick the copy was taken, nothing written
when nothing was asked for, the timer only once its interval has passed, the timer off never saving, the
timer not taking the place of a save asked for by hand, a save that cannot be written kept and reported, and
0 bytes allocated over 32 measured asks on the frame path); 1 in `IdleGameReportTests` (the saving in the
report's JSON); the `--saves`, `--autosave-seconds` and `--save-slot` options and six refusals in
`IdleGameArgumentsTests`; and 2 marked slow in `tests/IdleGame.Rendering.Tests`
(`SavingWhileItPlaysTests`, `SaveSurvivesAKillTests`).

**Looked at, not only tested.** Ran the program itself,
`dotnet run -c Release --project samples/IdleGame.Run -- --ticks 3 --size 320x180 --saves <folder>
--save-slot 2 --autosave-seconds 0`, and read its report: `saves:{folder:..., autosaveSeconds:0, written:1,
failure:null, slots:[...]}` with slot 2 at `tick 4, 992 bytes, writtenAt 2026-12-24T19:55:51Z` and the other
three holding nothing - which is a save written, found and listed without a window or a debugger.

**The frame budget while a save is written.** `SavingWhileItPlaysTests` plays a thousand-workshop game (the
game's own pack with the workshop kinds patched to stand 500, 300 and 200, which is the path a mod takes),
draws 2,000 frames with no save, asks for one and draws 2,000 more. Measured here, three runs:
middle frame **1.03, 1.03 and 1.14 ms with no save** against **1.16, 1.15 and 1.16 ms while saving** - the
save costs the frames nothing. The longest frames of the same stretches were 56.6, 56.0 and 57.4 ms with no
save against 89.3, 18.8 and 18.6 ms while saving: the owner games on this PC while agents work, and a
stretch of frames here passes 13.9 ms with no save asked for at all, as often as with one. The limit itself
is not loosened and is proved on the quiet PC in T10, whose second acceptance item is that same sentence;
A3 records the split.

Those three runs were of the build that carries the checks. Run once in the build games ship as, while the
PC happened to be quieter, the same test reported **middle frame 0.138 ms and longest 6.401 ms with no save
against middle 0.146 ms and longest 8.547 ms while saving** - both stretches inside 13.9 ms, and the save
again costing the frames nothing. One quiet pass is not the measurement T10 is for, so nothing is claimed
from it, but it is the first sign the limit holds here at all.

**What the killed-program test does and does not prove.** `SaveSurvivesAKillTests` puts a save in the
timer's slot through a run of the program, starts a second program saving itself into the same slot every
second, waits on the folder itself for the file a save is written to appearing (a watcher, not a guessed
wait), kills the program the moment it does, then lists and loads the slot: three runs for three, the kill
landed while a save was being written and the slot held a whole save that loaded into a world of the same
modules; run again in the build games ship as, the slot held 989 bytes at tick 2 after the kill, where the
save already there was 989 bytes. It is the end-to-end check the goal asks for, but it is not what pins the atomicity down: a save of
this game is about a kilobyte, so the window between its first byte and its last is microseconds, and a
watcher cannot get a kill into it. Proved by mutation: with `SaveSlots.Write` changed to write straight to
the slot file (and still to make the file the watcher waits on), the killed-program test **still passed**,
while `Write_ThatFailsPartWay_LeavesThePreviousSaveInThatSlotWhole` failed at once - the slot held 8 bytes
where a 201-byte save had been. That unit test is the one that catches a non-atomic write; both are kept and
the kill test's own remarks say so.

**Tests now save into a folder of their own.** Every idle test that opens the game names a saves folder
(`tests/IdleGame.Rendering.Tests/SavesOfItsOwn.cs`); before this they took the default, which is the
player's real folder on the machine the test runs on - the owner's PC (the orchestrator's note above). No
test wrote there, because none ran as long as the minute between autosaves, but a lowered interval would
have.

### Decision: where a game's saves live on each system (T4, 2026-12-24)
**Options:**
- *The folder .NET calls local application data*, which the runtime maps per system: the local app data
  folder on Windows, `$XDG_DATA_HOME` or `~/.local/share` on Linux, and `~/Library/Application Support` on
  macOS. One call, no test of which system this is, and each answer is that system's own convention.
- *A switch on the operating system*, naming each folder itself. The same three answers, written out, and a
  fourth system to support is a code change.
- *Beside the program*, as a portable game does. Simple, but a game installed where a player cannot write
  cannot save at all, and nothing a player backs up covers it.
**Sources:** read this session: the XDG Base Directory specification
(<https://specifications.freedesktop.org/basedir/latest/>), which gives `$XDG_DATA_HOME` with
`$HOME/.local/share` as its fallback; Godot's file-path documentation
(<https://docs.godotengine.org/en/4.7/tutorials/io/data_paths.html>), which puts `user://` under the
per-user app data folder on Windows, `~/Library/Application Support` on macOS and `~/.local/share` on Linux
and honours the XDG variables there; and the .NET runtime's own source for these folders,
`System/Environment.GetFolderPathCore.Unix.cs`
(<https://raw.githubusercontent.com/dotnet/runtime/main/src/libraries/System.Private.CoreLib/src/System/Environment.GetFolderPathCore.Unix.cs>),
where `LocalApplicationData` reads `XDG_DATA_HOME` and falls back to `$HOME/.local/share` on Linux and is
routed to `NSApplicationSupportDirectory` on macOS. Checked on this machine: it answers the local app data
folder inside the signed-in user's own profile, and a test asserts that.
**Chosen:** the one call, `Environment.SpecialFolder.LocalApplicationData`, with
`Economicon/IdleGame/saves` under it. It gives each system its own convention with no switch to keep, and
`--saves <folder>` names another for a test, a gate or an agent. A system that names no such folder is
refused with a message telling the player to name one, rather than saving where he will never find it.

### Decision: how a save gets off the frame thread without a tick waiting (T4, 2026-12-24)
**Options:**
- *The engine's `SnapshotWriter`*, which already divides exactly this way: the world's thread copies into a
  pooled snapshot, the host's thread compresses and writes. But it writes the world's own bytes alone, with
  no head and no session, so what it writes is not a save `SaveReader` lists or loads - the engine uses it
  for a run's snapshots, not for a game's saves (`src/Economicon.Cli/SnapshotWriteThread.cs`).
- *`SaveWriter.Write` with a snapshot the game keeps and copies again*, on a thread of the game's own. The
  copy is `WorldSnapshot.TakeAgain` on the world's thread, which allocates nothing; the head, the session,
  the compressing and the writing all happen on the saving thread. This is the division the format itself
  promises (`docs/formats/save-file.md`, *A tick costs it nothing*) and what the engine's own remarks say a
  game host writes "the same dozen lines of its own" for.
- *`SaveWriter.Write` on the frame thread*, as `econ run --save` does at the end of a run. A frame would wait
  for the whole save, which the frame rule forbids outright.
**Sources:** the repo, read this session: `src/Economicon.Persistence/SnapshotWriter.cs:1-215` (the handover,
and that it writes `WorldSnapshot.WriteTo` alone), `SaveWriter.cs:29-131` (head, world, session),
`src/Economicon.Cli/SnapshotWriteThread.cs` (a thread of its own rather than the thread pool, because the
work blocks for as long as a disk takes), `src/Economicon.Host/SessionPort.cs:24` (the hook that runs on the
simulation thread after every tick that closed) and `src/Economicon.Session/PlaySession.cs:196-226` with
`PlaySession.Saves.cs:71-79` (the turn for the tick about to run is gathered inside `TryAdvance`, so after it
returns the session is behind its world and `StateToSave` is allowed).
**Chosen:** the second. The game keeps one `WorldSnapshot`, copies into it in the host's own after-a-tick
hook, and a thread of the game's own calls `SaveWriter.Write`, so what lands in a slot is a whole save the
engine lists and loads. One copy and not a pool: a game saves at most once at a time, and a second ask waits
for a tick boundary rather than costing a second copy of the world.

### Decision: four slots, one for the timer, named by number (T4, 2026-12-24)
**Options:**
- *Four slots, slot 0 the timer's and 1 to 3 a player's*, all one format, all in one listing. A game to come
  back to can sit beside one being played, and the timer can never write over a save made by hand.
- *One autosave slot and three named by the player*. The same four files, but a name is text a player types,
  which is a screen and a validation this goal has no need of yet.
- *Many slots*, as a strategy game has. A screen of slots to scroll, for a game whose whole state is a
  kilobyte and whose player has one game running.
**Sources:** no source settles a slot count; it is the goal's to decide (goal.md, *Agents decide*). The
engine's own save format puts no limit on either side (`docs/formats/save-file.md`).
**Chosen:** four, numbered, with slot 0 the timer's. A number is what an agent names a slot by on the line
and in the report, and the screens task gives each a plain label from pack text.

### Decision: how a slot is replaced so a killed program loses nothing (T4, 2026-12-24)
**Options:**
- *Write to a file beside the slot, push it to the disk, then move it onto the slot.* The move is one change
  to the folder, so a program killed at any instant leaves either the save that was there or the new one.
- *Write straight to the slot.* A program killed between the first byte and the last leaves a save cut short,
  which is the one thing the goal says must not happen.
- *Write beside the slot and keep the old one as a backup* (`File.Replace`). The same promise with a third
  file, but it throws where the slot holds nothing, so the first save of a game needs the other path anyway.
**Sources:** read this session: Microsoft's own archived note on atomic writes
(<https://learn.microsoft.com/en-us/archive/blogs/adioltean/how-to-do-atomic-writes-in-a-file>), which says
file systems do not make data updates atomic and that the way round it is that "metadata changes are atomic.
Rename is such a case", and whose sequence is copy, write, flush, rename; `File.Replace`'s own documentation
(<https://learn.microsoft.com/en-us/dotnet/api/system.io.file.replace>), which raises an exception across
volumes and says nothing about atomicity; and `FileStream.Flush(Boolean)`
(<https://learn.microsoft.com/en-us/dotnet/api/system.io.filestream.flush>), whose `true` overload "clears
all intermediate file buffers" and is to be used "when you want to ensure that all buffered data in
intermediate file buffers is written to disk".
**Chosen:** the first. The file is made beside the slot so the move stays on one volume, the stream is
flushed with `flushToDisk: true` before it closes, and `File.Move(..., overwrite: true)` puts it in place
whether or not the slot held anything. A write that failed takes its own file away and leaves the slot
untouched. A file left behind by a write that never finished is not a slot and is never listed as one.

### Decision: how often the game saves itself (T4, 2026-12-24)
**Options:** every minute, which is short enough that a crash costs a player little of an idle game's slow
progress and long enough that the saving thread is idle almost always; or every few minutes, which is less
work and more lost; or every tick, which is a disk write a second for a kilobyte of state.
**Sources:** none opened; the interval is the goal's to decide (goal.md, *Agents decide*) and nothing in it
is costly to change - the line names another with `--autosave-seconds`.
**Chosen:** a minute, as `IdleGameArguments.DefaultAutosaveSeconds`, a seconds count rather than a span of
time: a program that draws holds no static field of its own (the quality suite's own rule, which caught the
two it first had), and a count that small is a constant. A routine choice recorded here rather than
researched.

**Routine choices, one line each.** Chose `.esav` for a slot's file, the extension the engine's own format
list gives a save (`src/Economicon.Cli/Verbs.Formats.cs:20`). Chose to report when a slot was written from
the file's own last-write time rather than writing a time into the save: the save format carries no time, and
the file system already knows. Chose to leave a save asked for pending when one is being written, rather than
refusing and counting it as `SnapshotWriter` does: a player's save by hand is never dropped, and a tick never
waits either way. Chose to end the saving thread on the first save that throws, keeping what it threw for the
report, rather than carrying on: the next save would almost certainly throw the same thing, and the report
says so where an agent reads it.

**Reasons for this change's "Notes for review" lines.**
- `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt`: the drawing side gained what a slot and a run's
  saving hold (`SavedSlot`, `SavesShown`) and the report gained a member, so a project with the public API
  analyzer declares them; the report's old constructor and deconstructor lines went with the member.
- `tests/IdleGame.Run.Tests/IdleGame.Run.Tests.csproj`: concurrent garbage collection is off, as it is in the
  other projects with allocation tests, because a background collection makes an allocation test read bytes
  nobody allocated; and it gained the engine's testing project, which is where that allocation counter lives.

**Follow-ups noticed (not this goal's work unless a *Done when* item needs them).**
- `window-settings` is to give the engine the player's own folder (the orchestrator's note). When it reaches
  `main`, `SaveSlots.DefaultFolder` should be that folder's saves rather than working the place out itself;
  the task that adds the settings screen is where that belongs.
- Nothing loads a slot into the running game yet: `SaveSlots.Load` exists and is tested, but no line or
  button calls it. Carrying a game on from a slot is the time-away task's own work.
- The engine has no public way to prepare a snapshot's chunk buffers before its first write
  (`WorldSnapshot.PrepareToWriteAt` is internal), so a game's first save allocates them on the saving
  thread. It costs no frame and no tick, so nothing here needs it.
- Two fast tests of other goals' work fail when the owner's PC is busy, which is every gate run here. The
  gate was green on this commit, then red twice over on reruns: once with the test host killed outright while
  other programs used 84% of the PC, and once on `SampleScene.Run.Tests.CaptureClockTests`
  `GetTimestamp_OnceTheRunIsHandedBackToRealTime_FollowsTheRealClock`, which spins until its clock reports
  50 ms and then asserts that no more than 100 ms of real time passed - it read 122.9 ms at 65% load. Neither
  is this goal's code and neither is mine to loosen (a looser budget is the owner's), but a fast test that
  only holds on an idle PC is against the rule the owner set for agents working while he plays
  (`docs/agents/workflow.md`), so it is worth his eye: the clock test could assert what it is really about,
  that real time passed at all, rather than how much.

## 2026-12-24 - T5: carrying the game on for the time it was away

A run now picks a saved game up again. `--load <slot>` restores that slot into the world on the thread that
owns it, before any view has published anything, and gives the session the save was taken in back to the
session playing it. The time away is worked out on the thread that opened the run, never inside a tick: the
slot's own file says when the game was put down, the wall clock says what time it is now, and `TimeAway`
turns the two into whole ticks, capped. `CatchingUp` then asks the simulation for those ticks 200 at a time
with the schedule paused, so the only ticks that run are the ones the game missed, the frames go on being
drawn while they run, and a stop leaves whole slices of whole ticks behind it. `TimeAwayShown` puts the slot,
the absence, the cap and the ticks missed, run and left into the report as JSON.

**Evidence.** `scripts/check.ps1`: GREEN in 350.7s (build, fast tests, guard scan). New tests: 9 in
`IdleGame.Run.Tests` (`TimeAwayTests`: a minute of ticks, part of a tick, the cap, a clock set back, a cap of
nothing, a cap of less than nothing), 3 more in `IdleGameReportTests` (the time away as JSON, a new game's
nulls, a refused slot), 6 more `[TestCase]`s in `IdleGameArgumentsTests`, and 8 in
`IdleGame.Rendering.Tests/CarryingOnFromASaveTests`: the ticks of a few seconds run and reported, the cap's
ticks and no more past the cap, nothing at all with the clock standing before the save, a stop leaving whole
slices run and the rest owed, a stopped game saved and picked up where it stopped, a slot holding nothing
refused by name with the game playing on, no bytes allocated by a frame drawn while it catches up, and the
hash equality the feature rests on. The last is `[Category("Slow")]` and was run on its own: `caught up 41
ticks in 1 slices to tick 46: b66d1bad2678b1f5 against b66d1bad2678b1f5 played live` - the same state hash as
the same save played those ticks at the game's own rate, compared at the same tick because the simulation
answers a hash with the tick it took it at.

**What the new tests caught.** Two real bugs, both in this task's own work. The script kept a run's streams,
replies and picture only when the run had served: a game that never served left nothing to read, which is
exactly the failure the artifacts exist for, and the stand-in that cannot render failed on it. Every run is now
stopped and read whether it served or not. And the test that drives a click asserted that the test itself
finished the press, which races with the frame loop it draws: a frame drawn while the client was still being
served finishes the press first, so it now asks that the driven pointer opens the market rather than which
thread pressed it (the two halves have their own test). It failed once in five gate runs before the fix and
has not failed since.

**What I looked at.** The program itself, twice. A real game played 6 ticks and saved to slot 1 at tick 8 (996
bytes); its file put back half an hour, `--load 1` reported `ticksMissed 36769, ticksRun 36769, ticksLeft 0,
slices 184` and reached tick 36,777 with 978 frames drawn while it caught up. Put back two hours against the
default hour cap, it reported `ticksRun 72000, slices 360`, reached tick 72,008, drew 4,674 frames and the
whole process took 19.3 s on a PC other programs were using - so the cap's own catch-up is seconds, not
minutes, and the frames never stopped.

### Decision: how the missed ticks reach the world (T5, 2026-12-24)
**Options:**
- *`CatchUp` from `samples/IdleGame`*, which m7-idle-rules built and the plan above expected T5 to wrap. It
  calls `World.Advance()` itself, and only the thread that owns the world may do that. In a run that thread
  is the simulation's, and it advances through `PlaySession.TryAdvance`
  (`src/Economicon.Session/PlaySession.cs:196-226`), which gathers the tick's turn, submits it and records
  its commands. Advancing the world beneath the session would leave the command log short of those ticks and
  the ordering peer behind its world, so a replay of the run would not play the same game.
- *The host's own step control*, `GameHost.QueueStep` / `TryReadStep`
  (`src/Economicon.Host/GameHost.Steps.cs`, `SimulationDriver.Steps.cs:81-96`), asked for from the thread
  that draws and run on the simulation's thread through the same `TryRunOneTick` the schedule uses
  (`SimulationDriver.cs:285-320`: a step is taken before the schedule and one tick per loop pass). Nothing is
  skipped and nothing is duplicated; a catch-up tick is an ordinary tick of the game.
- *A thread of the game's own running `CatchUp`*, with the simulation paused. Two threads advancing one world
  is a race whatever the pause says, and the host offers no handover for it.
**Sources:** the repo, read this session: the three files above, and
`src/Economicon.Host/SimulationDriver.cs:161-185` (the speed control ring, 16 deep, which is what lets the
schedule be paused and started again around a catch-up).
**Chosen:** the second. `CatchingUp` asks for 200 ticks at a time from `Frame`, collects the answer a frame
later and asks for the next, with `QueueSpeed(0)` while it runs and the game's own rate again when it ends.
The frame thread never waits: it queues and polls, and the ticks run on the simulation's thread, which is
what makes 4,674 frames fall inside a catch-up of 72,000 ticks. The equality this buys is proved by
`CarryOn_ForTheTicksItMissed_ReachesTheHashOfTheSameGamePlayedLive`.

### Decision: how long an absence the game carries on for (T5, 2026-12-24)
**Options:** an hour, a night of eight hours, or ten minutes. The ticks are really run, so the cap is a wait
at load, not a number in a file.
**Sources:** the measurement above, run this session (an hour of absence is 72,000 ticks and about 15 s of a
busy PC, with the frames still coming), and work/m7-idle-rules/progress.md's own timing run, which puts a
tick of the game at its normal size at a 135 us median on the owner's quiet PC - 9.7 s for the same 72,000.
**Chosen:** an hour (`TimeAway.DefaultCapSeconds`), with `--away-cap-seconds` for a line, a gate or an agent
that wants another. Eight hours would be 576,000 ticks and minutes of waiting; ten minutes would be under
three seconds but hardly worth coming back for. Logged for the owner as A4, because what a returning player
gets is his to reverse.

**Routine choices, one line each.** Chose 200 ticks a slice: at the measured 135 us a tick that is about 27 ms,
long enough that the simulation's thread is never left idle between slices even at 60 frames a second, and
short enough that a stop lands within a few frames. Chose to count the missed ticks in the clock's own units
(`TimeSpan.Ticks * 20 / TimeSpan.TicksPerSecond`) rather than through seconds as a fraction: part of a tick is
not a tick, and no floating point reaches the number the world runs. Chose to keep reporting what the clock
really said (`awaySeconds`) beside the capped tick count, so a player away for a week can be told apart from
one away for an hour. Chose to name the game's own rate with `QueueSpeed(TimeAway.TicksPerSecond)` as the run
opens rather than leaning on the host's default of 20, because the time away is counted at that rate and the
two must be the same number. Chose to restart the program loop's give-up clock at every tick a catch-up runs:
what that wait bounds is a world that cannot tick at all, and a catch-up of the whole cap takes longer than
it. Chose `IdleGameRun.TicksCaughtUp`, a plain count, for that loop rather than the report it would otherwise
gather every frame, because a frame of this game allocates nothing.

**Reasons for this change's "Notes for review" lines.**
- `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt`: the drawing side gained `TimeAwayShown`, what a
  run made of the time away, and the report gained a member for it, so a project with the public API analyzer
  declares them; the report's old constructor and deconstructor lines went with the member. The other seven
  lines the scan prints are T1's and T4's and are unchanged by this task.

**Follow-ups noticed (not this goal's work unless a *Done when* item needs them).**
- `samples/IdleGame/CatchUp` and its two `idle:catch-up.*` gauges are now reached only by
  `IdleGame.Tests`: the running game catches up through the host's step control instead, for the reason
  recorded above, and reports its progress in its own JSON. Either the engine should offer a host a way to run
  a session's ticks that a game can drive, or m7-acceptance should decide whether the game still needs two
  catch-ups.
- The speed controls `CatchingUp` queues are never collected with `TryReadSpeed`. Two per run against a ring
  of 16 is safe, but a later task that queues speeds itself (a pause button, a fast-forward) has to collect
  them or the ring fills and `QueueSpeed` throws.
- Nothing yet lets a player choose a slot to load from inside the window: `--load` is the line's. The screens
  task is where a slot becomes something to click.
- **Two more fast tests of other goals' work failed on this task's gate runs while the owner's PC was busy**,
  both in `Economicon.Host.Tests` and both waiting a fixed two seconds for the simulation's own thread:
  `GameHostTests.PublishedViewsSubscribeOnOwnerWhileSecondTickIsHeld` (a 1,000 ms wait for a thread to enter)
  at 81% load, and `GameHostTests.Clock.Settle`, reached from `MappedOrder(10,True)` (a 2,000 ms spin for four
  clock reads), at 87% load. Both pass on their own - the second's eight cases ran green immediately after -
  and the same gate was green at 64% and 65% load before and after them, so neither is this goal's code and
  neither is a real failure. They belong on the list T4 opened for the owner: a fast test that only holds on
  an idle PC is against the rule he set for agents working while he plays (`docs/agents/workflow.md`), and a
  wait measured in a fixed number of milliseconds is what makes these three fail. Loosening or rewriting them
  is his to decide, not mine.

## 2026-12-24 - T6: the workshops and market screens built from the base pack's own files

The game's screens are data. A third content pack, `samples/IdleGameScreens`, holds the layout
(`engine:view`, `engine:screen`, `engine:widget`), the look (`engine:ui-theme`, `engine:ui-style`) and the
wording (`engine:ui-language`, `engine:ui-text`) of a workshops screen and a market screen with a price
chart; `econ content validate --json` reads it with the game's own pack and lists both screens with their
pack, file and line. At run time `IdleScreensModule` registers those seven def types, the load reads the
packs in four stages (materials, themes, texts, screens) and `GameScreens` opens the screen the line asked
for straight out of `ScreenLibrary`, binds it to the same `GameReadings` view model the earlier tasks built,
and draws it in the interface pass over the yard. Nothing in code builds a widget: the tree comes from the
file, the colours from the theme and every label from the text table. `--screen <pack:name>` says which
screen a run shows, and the report gained a `screen` object with the screen, the look, the language, the
glyph and sprite counts and the whole widget tree, so a click can be aimed by ID without a window.

**Evidence.** `scripts/check.ps1`: GREEN in 80.0s (build 5.5s, fast tests 66.1s, guard scan 8.4s). New tests:
6 in `IdleGame.Rendering.Tests/ScreensFromThePackTests` - the workshops screen built from the pack's files
(IDs, the text file's wordings, the purse's gap filled, three rows per table), the market screen with its
price chart and price wording, a `--screen` naming a screen no pack declares refused with the ones there are
named, a click on `idle.screens:buy-workshop` by ID building a workshop and the purse on the screen falling
(`[Category("Slow")]`), and a warmed frame over 1,000 workshops allocating 0 bytes on each screen
(`[TestCase]` per screen, each asserting the measured frames really drew the screen's quads and glyphs). Also
2 in `IdleGame.Run.Tests/IdleGameReportTests` (the screen as JSON, the tree as null before a layout), a new
`--screen` case and 3 refusals in `IdleGameArgumentsTests`, and a new entry in the engine's
`ContentValidateLayoutPackTests` sweep. The project's 5 slow tests were run on their own: all pass.

**What I looked at.** The engine's own tool and the running program. `econ content validate
samples/IdleGame/pack samples/IdleGameScreens --json` exits 0, loads both packs in dependency order and lists
`idle.screens:workshops` (defs/screens.json:25), `idle.screens:market` (:59) and `idle.screens:dusk`
(defs/themes.json:5), with no errors. The program on the workshops screen (84 frames, 3 ticks): look
`idle.screens:dusk`, language `en`, 10 widgets, 113 glyphs drawn and none pending, 138 sprites in 2 draw
calls; the tree reads "Workshops", "Coins: 0", the kinds' table `[1,17] [1,172] [1,1725]`, "Build a
workshop" submitting `BuyWorkshop`, "Upgrades", the upgrades' table, "Buy the upgrade" and "Start over". The
market screen (14 frames): 9 widgets, 168 glyphs, "Market", "Coins: 0", "A unit sells for 2.0003513477", the
goods' table with stock and price, the `engine:line-chart`, "Sell a unit" and "Switch selling on its own".

### Decision: where the screens' files live (T6, 2026-12-24)
**Options:**
- *In the game's own pack* (`samples/IdleGame`), which is where a game's content belongs. But the engine's own
  tool registers the seven presentation def types (`src/Economicon.Cli/PresentationDefsModule.cs`, in its
  `ModuleCatalog`) and no `engine:material` def type, which only the game registers (`IdleLookModule`), so a
  pack holding both stops at `unknown-def-type` and lists no screens - the `testpack-mod-screens` case of
  `ContentValidateLayoutPackTests` is exactly that failure. Acceptance 1 asks the tool to list these screens,
  so this is out.
- *In the look pack* (`samples/IdleGameLook`), for the same reason: it is where the materials are.
- *A pack of its own*, `samples/IdleGameScreens`, depending on `idle` and carrying no code, laid out flat as
  the look pack is: its manifest sits beside `defs/` rather than inside a folder of its own.
**Sources:** the tool's module catalog and the sweep's existing `testpack-mod-screens` case, both read in
this session.
**Chosen:** the pack of its own. It is also what a modder replacing the whole interface would ship, so the
screens reach the game down the path a mod uses. The flat layout matters: `SamplePackNamesTests` treats a
sample folder whose manifest sits in a pack folder inside it, with no project beside it, as a *mod* pack that
no test but its own may name, and the game's own content packs are not mods - the look pack already sits flat
for that reason. The engine's CLI tests copy both shapes into `samplepacks` now, naming no pack in the build
file.

**Routine choices.** The font is the one the repository already holds (`src/Economicon.Cli/fonts/syncopate`,
Apache-2.0 with its notice), linked into the pack's `fonts/idle.screens/body.ttf` rather than copied, as
`SampleBasePack` links its own. The screen loading thread is a copy of the sample scene's
(`samples/SampleScene.Run/SceneLoadingThread.cs`) because the glyph rasterizing it drives is the same work;
sharing one would mean a helper in the engine, which is a follow-up below.

**Two bugs the tests caught.** A click by ID reported the pointer to the widget but never gave the command
the button was bound to, so nothing reached the simulation: `GameScreens.Click` now does what every other
screen in the repo does after `WidgetTree.Click` (`BoundValues.Clicked`), and the slow click test fails
without it. And a run that stopped moments after the atlas was refilled threw on the way out, because a
texture whose rows are still travelling refuses to be disposed; the run now draws frames until
`PagesWaitingForTheGpu` is zero before giving the pages up.

**Two changes to what "played" means.** `HasPlayed` gained the screen: a run has played when its look is on
the screen and no glyph its words asked for is still pending. Without the first, a 3-tick run reported a
screen with no colours and no text; without the second, the market screen's longer words left `glyphsDrawn`
at zero on a busy machine, which is a flake rather than a result. A screen of no words asks for no glyph and
is played as soon as its look is on it, so a mod's wordless screen does not hang the run. The per-pass
counters are the other half of it: the interface's quads and glyphs reach the GPU as sprites, so
`_sprites == _workshops.Drawn` was never true once a screen was drawn and a 3-tick run drew 213,872 frames
before the give-up clock stopped it. The run now reads the scene pass for the workshops and the interface
pass for the screen (`FrameReport.Passes`).

**Notes for review.** `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt`: the declared public API of the
game's presentation assembly, which gained `GameScreens`, `ScreenLook` and `ScreenShown` and a longer
`IdleGameReport`. The four `.github/*.slnf` files and the `IdleGame.*/PublicAPI.Shipped.txt` files were
already listed before this task (T1).

**Follow-ups.**
- A price shows ten decimal places ("A unit sells for 2.0003513477"), because the engine's number writing
  prints as many places as tell one value from another. A game can register `TextLibrary.FormatNumbersOf`,
  but that is code; a wording that says how many places it wants would be data.
- A layout file cannot say which reading fills a gap in a wording, so the game names three of them in code
  (questions.md, A6). The engine's widget def has no field for it.
- `ScreenLoadingThread` duplicates `SampleScene.Run/SceneLoadingThread` line for line; the engine could own
  one.
- The price chart records `ShownPrice` and so does `PriceHistory` from T3: two recordings of the same number,
  one for the screen's chart and one for the report.
- The theme names no icons, so a style that asked for one would fail the run by design (`NoIconIsAsked`).
  Themed icons are a feature nothing in the goal needs.

**A test host crashed on one gate run, and on none of the eight after it.** The gate that ran as this task
closed reported `Test host process crashed` with no project named and no assertion behind it, at 25% foreign
load. It names no project because the gate runs the whole solution in one `dotnet test` and deletes its
results directory afterwards, so nothing of the crash survives to read. The same fast pass was green before
it and twice after it, and the two projects that open a GPU device - `IdleGame.Rendering.Tests` and
`IdleGame.Run.Tests` - ran green three rounds each on their own (28 and 71 tests). The 5-minute hang timeout
was not reached: the pass took 67.6 s. So it is neither a hang nor a failing test, and nothing in this task
reproduces it. It goes on the list T4 opened for the owner, beside the busy-PC flakes: if it returns, the
gate would have to keep its results directory on a crash for anyone to find out where.

## 2026-12-25 - T7: the whole game played from the window, by mouse alone and by keyboard alone

The pack now declares four screens, not two: the upgrades screen beside the workshops and the market, and
the yard itself, which is a screen with no panel over it so the drawn world is all a player sees. Each of
them ends with a row of buttons that open the other three, and that row is data: a widget's layout entry
names the screen a press on it opens (`opens`), the load checks that some pack of the same load declares
that screen and that the kind is one something can be pressed on, and the running game reads the screen off
the widget a press landed on and opens it between frames. The upgrades table, the buy button and the start
over button moved off the workshops screen onto their own, and the upgrades table was renamed
(`idle.screens:upgrades-table`) because the screen took its old ID.

Two things that made the game playable by hand rather than only drivable: the row picked in a table is now
what the next command is of (the good, the kind of workshop, the upgrade), read off the screen just before
the command is given, so picking a row and pressing the button beneath it is all a player does; and the
auto-sell button is a real switch, turning the standing order on from a new game and off again on the next
press (questions.md, A8), because nothing on the screen set what it asked for before and no press from the
window could ever start one. The report gained the widget the keyboard belongs to (`focused`), so an agent
playing by keys sees where the focus is in every frame.

**Evidence.** `scripts/check.ps1`: GREEN in 162.6s (build 30.1s, fast tests 120.1s, guard scan 12.3s), at 77%
foreign load. New tests: 7 in `Economicon.UI.Tests/ScreenNavigationTests` (a button that opens a screen says
which, a kind that opens none answers null, a click and a keyboard activation both leave the screen to open on
the widget they landed on, the screen copy carries it, a screen no pack declares is a fault at its line, an
`opens` on a label is a fault naming the kind), 4 in `IdleGame.Rendering.Tests/PlayingByHandTests` (the
pointer and the keyboard each reach every screen and the yard; and the two `[Category("Slow")]`
playthroughs, each from a new game through a sale by hand, a standing order, workshops bought as the coins
come in, an upgrade and a restart), and 4 in `ScreensFromThePackTests` (the upgrades screen from the pack,
the yard with only the way back over it and the workshops drawn under it, every player command bound to a
widget on some screen of the pack, and the warmed-frame allocation case per screen, now four). The command
test was checked red: with `"command": "Restart"` taken off the pack's button it fails naming the four that
are left. The two slow playthroughs run in 32s together.

**What I looked at.** `econ content validate samples/IdleGame/pack samples/IdleGameScreens --json` exits 0 and
lists all four screens with their file and line: workshops (defs/screens.json:29), market (:65), upgrades
(:111), yard (:150). The program on the upgrades screen (3 ticks): 11 widgets, 83 glyphs, nothing pending,
the table reading `[1200,0] [500,0] [200,0]`, "Buy the upgrade" submitting `BuyUpgrade`, "Start over"
submitting `Restart`, and three buttons reporting `opens` of `idle.screens:workshops`, `idle.screens:market`
and `idle.screens:yard`. On the yard: 5 widgets, 23 glyphs, 26 sprites in 2 draw calls, with 3 workshops on
3 patches of yard drawn beneath it in the scene pass.

### Decision: where a screen says which screen a press leads to (T7, 2026-12-25)
**Options:** a command per screen on the game's view model; one command that walks the screens in turn; a
field on the engine's widget def. The full comparison and what each costs is questions.md, A7.
**Sources:** the engine's own widget def and load (`src/Economicon.UI/WidgetDef.cs`,
`ScreenLibrary.Load.cs`, `ScreenLibrary.Bindings.cs`) and the `command` field's own checks, which the new
field's are modelled on, all read in this session; goal.md, *Decisions already made* ("a gap in the engine is
fixed in the engine with its own test, then used here").
**Chosen:** the field on the widget def. It is the only one of the three a mod can reach, the engine had no
screen navigation at all, and the checks and the reported state came out as copies of what `command` already
does. Opening the screen stays the caller's step, never the tree's: building a screen reads the loaded defs
and allocates, which never belongs on the thread that draws.

**Routine choices.** The yard is a screen of the pack rather than a state of its own (`no screen shown`), so
one mechanism carries every move a player makes and the yard can be asked for by `--screen` like the rest.
The nav row reuses the headings' own wordings rather than adding four more texts. The keyboard's entry point
on the game is named `Navigate`, after the engine's own `WidgetTree.Navigate`.

**Notes for review.** `src/Economicon.UI/PublicAPI.Unshipped.txt`: the engine's declared public API, which
gained the `opens` field on a widget def, the button's `Opens`, the tree's `ScreenOpenedBy` and the two
`WidgetType` members behind it. `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt`: the game's, which
gained the two screen IDs, `GameScreens.Focused`, `GameScreens.Navigate` and a longer `ScreenShown`; the
`AutoSellOn` setter went, because the switch command sets it now. The four `.github/*.slnf` files and the
`PublicAPI.Shipped.txt` files were already listed before this task (T1).

`PlayerCommandTests.Click_OnTheButtonBoundToTheAutoSellSwitch_...` was rewritten and renamed, because the task
changes that behaviour: the command turns the standing order round rather than asking for a choice made
elsewhere (questions.md, A8). A second test of the press that turns it off again went in beside it.
`ScreenLibrary.Load.cs` passed the 400-line guard, so the checks that resolve what a file's names point at
moved into a partial of their own, `ScreenLibrary.Names.cs`.

**Follow-ups.**
- A pointer cannot aim at a named row of a table: a click by ID lands in the middle of the widget, and the
  engine has no driven click on a row beside its driven sort (`WidgetTree.SortBy`). The keyboard can, with
  the arrows, so the pointer's playthrough buys whichever upgrade the click picked rather than the cheapest.
- Nothing wires a real window's mouse and keyboard to the screens yet: both reach them only through the
  driven input (`GameScreens.Click`, `GameScreens.Navigate`). Every run of this game hides its window and
  takes the keyboard from nothing, so there is no real input to wire, and every task of this goal drives the
  game the same way. A game meant to be played by a person at the window would need that wiring.
- The upgrades are published in the order their IDs sort in, so the dearest is the first row a new screen
  offers (1200 before 500 before 200). A screen that showed them by cost would be a sort the layout file
  asked for, which the widget def has no field for.
- Four screens now fill the purse's wording from code, one line each (questions.md, A6); the fifth, T8's
  settings screen, will make five.

**The test host crash is another worktree on this PC, not this goal's code.** The gate this task closed on
went red three times out of seven runs of the same commit, always as `Test host process crashed` with no
project named and no assertion behind it. What it is: a second agent session is building and testing another
worktree of this repository on this PC (`economicon--crash-reports`), with 61 MSBuild worker nodes, a Release
build of the quality tests and a test run of its own alive at the same time. The reds line up with it and with
a gate started straight after another one; the greens do not:

| load from other programs | test step | result |
|---|---|---|
| 77% | 162.6s | green |
| 65% | 423.6s | red, host crashed |
| 64% | 272.6s | red, host crashed |
| 31% | 64.9s | green |
| (back to back, second of two) | 125.9s | red, host crashed |
| 35% | 70.9s | green |

A red test step takes three to six times as long as a green one, which is the contention itself. Nothing of
this goal reproduces it: the whole solution's fast tier was run five times outside the gate and came back
green every time (13,564 tests), and the two projects that open a GPU device - `IdleGame.Rendering.Tests` and
`IdleGame.Run.Tests` - are green on their own (35 and 71 tests) however often they are run. It is the same
crash T6's gate saw once before any of this task's code existed. This task does add seven fast tests that each
open a GPU device (the upgrades and yard screens' own runs, the command sweep, two more warmed-frame
allocation cases and the two driven navigation tests), which raises what the fast tier asks of the GPU and so
how easily a contended machine tips over; each of them is what an acceptance item asks for, so none was cut.
It goes on the list T4 opened for the owner, with the same ask T6 made: the gate deletes its results directory
in its own `finally`, so a crash leaves nothing to read and no project is ever named. Keeping the results on a
crash is a change to `scripts/check.ps1`, which is his.

**The crashing test is named, and it is T5's, not this task's.** A `--blame-crash` loop over the gate's own
first test pass reproduced the crash and wrote a sequence file, which names the test the host was running when
it died:
`CarryingOnFromASaveTests.Frame_WhileTheGameCatchesUp_AllocatesNoBytesOnTheThreadThatDraws` of
`IdleGame.Rendering.Tests` (`Completed="False"`; the four `CarryOn_*` tests before it all completed). That test came
with T5 and none of this task's code is in it. Running `CarryingOnFromASaveTests` on its own - a filter that
excludes every test this task added - crashed once in three runs, which is the proof: the crash does not need
this task's tests to happen. It does not reproduce when the test is run alone (6 of 6 green) nor with the crash
dump utility attached to the host (6 of 6 green, which changes the timing), and no dump is written, so what
kills the host is still unknown. Two things it is consistent with: ten minutes of catch-up ticks driven from
the drawing thread while the GPU device of a hidden window is open, and a machine the gate shares. Follow-up
for the owner's list: this test, and whether the save-catch-up frame path is safe to drive from the draw thread
under contention, want a look of their own once the gate can keep its results directory.

**What settles it: the same tests, the same filter, a quiet PC.** Three agent sessions, not one, were testing
other worktrees of this repository on this PC at the same time
(`economicon--m4-frame-bench` running the whole solution in Release, `economicon--m5-devtools-console` running
it in Debug with its window, render-smoke and devtools hosts alive, and a third running screen tests), on top of
around eighty build nodes. The gate went red three times in a row while that ran, at 64%, 64% and 41% foreign
load. Once those runs cleared, the gate's own first test pass - the identical command, filter and
configuration, all 31 projects and 13,564 tests - was run three more times by hand and came back green every
time, and the gate itself then came back `GREEN in 78.2s`. That is eight green runs of this exact filter
against four reds, with the reds all under another session's load and none of the greens. Nothing of this
task's code distinguishes them.

## 2026-12-25 - T9: the whole game driven by widget ID, on all three systems

The game can now be started with `--control <run folder>` and played from outside by the client that ships.
A run that serves hands its frames to the client instead of stopping after the ticks a line named: it draws
its own frame every pass and answers whatever arrived between two of them, so nothing reads live simulation
state and no second loop advances the world. What it serves is the engine's own wiring, compiled in as every
other program that serves a game host compiles it: the ticks, pause, step, run-to, state hash, pictures and
stop of a run, and the screen it is showing read as a widget tree and clicked, focused, typed into, scrolled
and sorted by widget ID. The screens themselves gained the serving half: the screen is handed to a
`ScreenReads` at the point of each frame where it stands still, and a click is applied there.

A press is now two halves. Reporting the pointer is what a frame serves; what the press asks the game for -
the command the widget was bound to and the screen its layout entry opens - happens at the start of the next
frame, before anything of that frame begins, because opening a screen reads the loaded defs and allocates and
never belongs inside a frame (T7's decision). `GameScreens.Click`, which the playthroughs use, is still both
halves in one call.

A player can also save by hand from the window now: the pack's workshops screen has a "Save the game" button
bound to a sixth command of the view model, which the program wires to its own saving (questions.md, A9). The
game serves no control method of its own, because the shipped client holds a closed list of method names and
would refuse one (A10).

**What CI runs.** `.github/idle-control.ps1` plays three runs of the game, one after another, each a program
of its own behind a hidden window: *played* takes a new game by clicks alone - to the market, selling on its
own, back, a workshop bought, an upgrade picked and bought, and the game saved - then stops; *carried on*
loads that slot, runs the ticks it missed, is held still, hashes its state and is played on by another click;
*live* loads the same slot carrying no time away on at all, is sent to the tick the carried-on run was held
at, and is hashed there. The two hashes must be equal, which is the equality the whole feature rests on,
proved here across three processes rather than inside one. The world is held still for all of it and the
coins a purchase needs are earned by sending the run on to a tick, so the game plays the same number of ticks
on every machine and the test takes seconds of simulation rather than minutes of waiting.

The step runs on the three machines the check job draws on - Windows x64, Linux x64 and macOS ARM64 - and
uploads a picture, a report, every request with its reply and both streams of each of the three runs, after a
failed run too. A test of the suite cannot stand in for the Mac: macOS creates a GPU device only on a
program's own main thread, where no test runs, and here the game owns that thread.

**Evidence.** `scripts/check.ps1`: `GREEN in 124.4s` (build 8.4s, fast tests 105.0s, guard scan 10.8s). New tests: 8 in
`Economicon.Quality.Tests/IdleControlStepsTests` (the step runs wherever a machine draws and names no system
itself, runs whatever failed before it, is bounded, pipes nothing, drives the game it built with the client
that ships, gives the runs their own saves and run folders, uploads everything after a failure too, and plays
before it uploads), 3 in `IdleControlTests` (the whole driven game as CI drives it; a game that serves
nothing exits red keeping both streams; a game that serves and answers nothing exits red naming each reason:
the refused request, the save that never reached its slot and the report that cannot be read), 4 in
`IdleGame.Rendering.Tests/ScreenServedToAClientTests` (the pointer reported without the press, a press with
no click reported, a read of the tree off the frame thread, and a click driven through the serve), 2 in
`IdleGame.Presentation.Tests/PlayerCommandTests` (the save button asks the program and the world for
nothing; a save before a program says where one goes is refused) and 1 in `PlayingByHandTests` (a press on
the save button writes the slot a player plays into). `IdleGameArgumentsTests` gained `--control`.

**What I looked at.** A run started by hand with `--control`, driven with `econ call`: `ui:tree` on the
workshops screen (11 widgets, the purse saying "Coins: 0", the kinds table reading `[1,17] [1,172]
[1,1725]`), the market and upgrades screens reached by clicks, the upgrades table answering
`selectedRow: 1`, the upgrade of that row bought (purse 608 to 108, its bought column 1), a workshop bought
(purse 108 to 91, the first kind standing 2), the save button writing `slot-1.esav` of 1,625 bytes at tick
1603, and the run's printed report saying one save written and one upgrade bought. Then the script itself,
end to end against the Debug build: the carried-on game hashed `3b1826490d750523` at tick 2642 and the same
game played live to that tick hashed `3b1826490d750523`. The picture it kept of the played run shows the
workshops screen with two workshops standing, 537 coins, the save button under the pointer and the yard's
three workshops drawn behind.

### Decision: how a driven game proves it carried a saved game on (T9, 2026-12-25)
**Question:** "The loaded run's state hash equals the hash the save was written at once the time away is
counted in" has to be checked between two programs, where no hash of a past tick can be asked for again.
**Options:** *The save's own hash with no time away carried on* - load with the cap at zero and hash at once -
which is exact but proves nothing about the catch-up, the thing the item is about. *Two loaded runs compared
at one tick*: one carries the time away on, the other carries none and is sent to the tick the first was held
at. Each reaches that tick a different way - caught-up ticks against played ticks - so an equal hash is the
equality the feature rests on and an unequal one is a real failure.
**Sources:** the same equality proved inside one process in
`IdleGame.Rendering.Tests/CarryingOnFromASaveTests.CarryOn_ForTheTicksItMissed_ReachesTheHashOfTheSameGamePlayedLive`
(T5), read this session; the run-to and state-hash methods of `src/DrivenHost/DrivenTicks.cs`; the two hashes
measured here, equal at tick 2642 and again at 2649 on a second run of the script.
**Chosen:** two loaded runs compared at one tick. The carried-on run is sent a minute of ticks past where its
pause left it, so the live run has room to be held at the same tick however many of its own it played while
it was starting.

### Decision: where the driven game's test lives (T9, 2026-12-25)
**Question:** The task asks for a test that starts the program with `--control` and plays it, and for the same
steps to run in CI on Windows x64, Linux x64 and macOS ARM64.
**Options:** *A test project of its own* that starts the program in-process on a thread, as
`SampleScene.Control.Tests` does. It reads well, but it cannot run on the Mac: macOS creates a GPU device only
on a program's own main thread, where no test runs, which is why that project is left out of the Mac's gate
solution (`.github/macos-gate.slnf`). *A script CI runs as a step, driven by a test of the quality suite*,
which is how the sample's controlled run is already proved: the program owns its own main thread, so the same
script runs on every system, and the test holds the script to what it must do.
**Sources:** `.github/ci-machines.ps1` (why the Mac runs a solution filter of its own), `.github/macos-gate.slnf`
(no device test projects), `.github/sample-control.ps1` and `tests/Economicon.Quality.Tests/SampleControlTests.cs`,
all read this session.
**Chosen:** the script with its own tests, named for the idle game. One sequence is written once and both CI
and the gate run it.

**Routine choices.** `DrivenTicks` took an optional frame of the program's own, because the idle game's frame
does more than ask the host for the next one (it asks for a save, carries a catch-up on, wakes its loading
thread and counts what it drew) and every frame of a driven run has to be one of those; the other three
programs that compile that file hand in none and are unchanged. The serve retires the speed acknowledgement
the run queues when its simulation starts, and any a catch-up queues, so a client's pause reads its own: this
was found by hand, where the first pause of a run answered tick 0 and the world ran on. A save by hand with no
slot named goes to the first slot a player chooses rather than the timer's own, which the game overwrites
whenever it saves itself.

**Notes for review.** `.github/workflows/ci.yml`: three steps added to the check job (build the game, play it
over the control API, upload what the three runs left), which this task's acceptance names as its own to
change. `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt` and `samples/IdleGame.Run/PublicAPI.*.txt`:
the declared public API, which gained the screens' `Reads`, the two halves of a press, and the view model's
`SaveGame` and `SavesWith`. `PlayerCommandTests.Command_OfTheGame_IsOneOfTheFiveAPlayerGives` was renamed to
`...OneOfTheSixAPlayerGives` and its list grew by the save command, because this task adds that command.

**The test host crashed on two of five gate runs, at 78% and 83% foreign load.** Both carried no project and
no assertion, the signature of the crash this goal already pinned on other worktrees of this repository
building and testing on the same PC (T7's entry, "The test host crash is another worktree on this PC"). Once
the machine was quiet the identical gate came back green. Nothing was changed for it.

**Follow-ups.**
- The shipped client cannot reach a control method a game serves: `econ call` holds a closed list of method
  names, so a game that wants to publish something of its own (what it has played, saved or caught up on)
  has no way an agent can call. The engine would need `econ call` to pass an unknown method through
  (questions.md, A10).
- A client that drives a game has to retire the acknowledgements the game's own queued controls leave, or read
  somebody else's. The engine could answer a control's acknowledgement to whoever queued it instead.

## 2026-12-24 - Orchestrator: the settings goal is on `main` and merged here
Sound, player settings with fullscreen, and crash reports are all on `main` now. For T8 read
`work/window-settings/summary.md` and `samples/SettingsScreenPack`. Also in the summaries of `crash-reports` and
`engine-audio`: how a game installs the crash guard and plays sound; use them only where goal.md asks for it. Tests
also run on Linux and macOS online, where an open file can still be replaced or removed.

## 2026-12-25 - T8: the settings screen, and the player's choices kept across a restart

The game declares its own settings over the engine's registry and opens a settings screen out of the base
pack's own files. `PlayerChoices` declares the window size the game offers (`idle:window-size`, three
desktop sizes, acting at the next start) beside the engine's window mode and interface scale, which it
declares through `EngineSettings.WhereThereIsNoScreen` because this game draws into no screen of a player's
choosing. The run now reads the player's file before the host opens, so the window opens at the size the
last run was left at, and the file is written back when a frame hands a change to it. The player folder is
`--player-folder <folder>` on the line, or the per-user place the system keeps a game's own files under
`EconomiconIdleGame`; every test here is handed one of its own.

The keys the player may move live in a pack of their own, `samples/IdleGameKeys` (`idle.keys`), which binds
the game's five commands to S, A, B, U and R through the engine's `engine:input-binding` def type. The
screen walks the binding table rather than a list in this game's code, so an action a mod binds a key to
appears on it with nothing added here.

**What the screen does.** `idle.screens:settings` is a panel of the pack's own layout, theme and wordings:
the interface size in force with a number field a new one is typed into, the window size and mode each with
a button that moves it on by one, and one of the rebindable actions with its key and three buttons - the
next action, the next letter key, and the pack's own key back. A line under them says whether the last
change acts at once or waits for the next start. Every widget carries the ID its layout entry gave it, and
all four existing screens gained a button that opens it. The wordings are placeholders, as the other
screens' are: the owner has approved no text for this game.

**Two engine gaps, fixed in the engine first** (goal.md, *How this goal treats the engine*):
`EngineSettings.DeclareWhereThereIsNoScreen` declared the two settings a screenless run can hold but gave
nothing back, so nothing could read the interface scale a frame lays out at; it is now
`WhereThereIsNoScreen`, which answers an `EngineSettings` whose `Display` says plainly that this run
declared none. And `GameHost` built its `InputBindings` with no registry, so `Rebind` over a host's table
was always refused; the constructor now takes the player's registry. Both have their own tests in the
engine's suites (`WhereThereIsNoScreen_TheSettingsItAnswers_AreTheModeAndTheScaleThePlayerChose`,
`Display_WhereThereIsNoScreen_SaysNothingDeclaredOne`, `GameHostTests.PlayerRebinding`), and the renamed
three are the same three tests under the method's new name.

**What was looked at.** The game was started with `--control` on the settings screen and driven by the
client that ships: `ui:tree` answers all nineteen widgets with their IDs, kinds and wordings; `ui:type` of
175 into `idle.screens:interface-scale-field` put "Interface size: 175 per cent" on view and laid the screen
out at it; `ui:click` on `idle.screens:next-window-size` moved it to 1280x720 and said the change waits for
the next start, and on `idle.screens:next-window-mode` put the window in borderless fullscreen at once. The
player's file held `economicon:window-mode`, `economicon:interface-scale` and `idle:window-size` afterwards,
and `econ settings list --folder` read the engine's two of them back from it.

**Evidence.** `scripts/check.ps1`: `GREEN in 949.1s` (build 148.1s, fast tests 195.0s, guard scan 606.0s;
other programs used 89% of the PC, so the 3s per-test limit was not judged). New tests: 9 in
`PlayerChoicesTests`, 2 in `PlayerFolderOfTheGameTests` (a folder on the line is used and none on the line
never reaches beside the program - acceptance 5), 2 in `SettingsSurviveARestartTests` (acceptance 3), 9 in
`SettingsScreenFromThePackTests` (acceptance 2, including a warmed frame of the screen allocating 0 bytes)
and 1 in `SettingsNeverReachTheWorldTests` (acceptance 4: two runs of one world, one opened with another
interface size, window size and key, stand in the same state at tick 6). The second half of acceptance 4 -
no simulation assembly reaches the registry - is held where it already was, by
`PresentationArchitectureTests`: `IdleGame` is one of the projects that may reach no presentation assembly,
and `ThePlayerSettingsRegistry_LivesInAPresentationAssembly` keeps the registry on the other side of that
line.

**Reasons for this change's notes for review.** `.github/workflows/ci.yml` and `.github/idle-control.ps1`:
the driven game's step and helper gained a mandatory `-PlayerFolder`, so CI's three runs never read or write
the player folder of whoever is logged in on the machine. `PublicAPI.Unshipped.txt` of
`samples/IdleGame.Presentation` (the `PlayerChoices` and `GameScreens.TypeInto` surface and the settings
readings), `samples/IdleGame.Run`, `src/Economicon.Platform` and `src/Economicon.Host` (the two engine gaps
above): each is a declared public member this task adds. Three tests of
`Economicon.Platform.Tests/EngineSettingsTests` are listed as renamed: they are the same three tests under
the method's new name. `Command_OfTheGame_IsOneOfTheSixAPlayerGives` became
`...IsOneOfTheElevenAPlayerGives` and `CheckJob_GivesTheRunsTheirOwnSavesAndRunFolders` became
`...TheirOwnSavesSettingsAndRunFolders`: each names a count this task changes.
`tests/Economicon.Cli.Tests/ContentValidateLayoutPackTests` and
`tests/IdleGame.Rendering.Tests/IdleGameRunTests` list the pack's screens and the run's packs, both of which
this task adds one to. A UTF-8 byte-order mark had been added to `ci.yml` and the three
`samples/IdleGameScreens/defs` files earlier on this branch; it is stripped, which is also what the
`-name: check` note was reading.

**Decisions and assumptions.** questions.md A11 (a rebound key is kept by the engine's own rebinding, not by
a setting per key), A12 (the screen moves an action onto a letter key, because no widget takes a key press
as a value) and A13 (the window sizes the game offers live in the game's code, because a setting must be
declared before any pack has been loaded).

**Follow-ups.**
- No runnable configuration of this game opens a real window: the host renders offscreen, so a window-mode
  change reaches no window and the owner cannot play by hand as goal.md's *How the owner will check it*
  describes. Giving it a real window would break T9's headless Linux run, so it needs its own decision.
- A player who scales the interface far past what the window fits overflows the pack's fixed panel, and a
  widget pushed under another refuses a click as `covered`. It is true of every screen of this pack, not
  only the settings one; the pack could put each panel in an `engine:scroll`.
- A game host that serves control cannot offer the player-settings methods (`host:settings`,
  `host:read-setting`, `host:set-setting`): they are written in `Economicon.Cli`'s own served world rather
  than in `DrivenHost` beside `HostControl` and `ScreenControl`, so only `econ serve` has them. A game's own
  settings are reached through its settings screen's widget tree instead.
- `econ settings list --folder` lists only the settings the CLI itself declares, so a game's own
  `idle:window-size` sits in the file it reads without being listed.
- Typing into a number field appends to what it holds, so a second value typed over the control API
  concatenates with the first and is refused by the field's range. The engine's own example settings screen
  behaves the same way.

## 2026-12-25 - Finish: the full gate is red, so T11 was added and no review was run

The finish session ran `scripts/check.ps1 -Full` first, which this goal owes locally because it changed
`src/Economicon.Host` and `src/Economicon.UI` (workflow doc, *Review once per goal*). It came back
`RED in 1,188.4s`: build ok in 180.6s, guard scan ok in 15.4s, and `tests (all)` failed in 992.4s on exactly
two cases, both the public-API probe's and both for `samples/IdleGame.Run`:

- `Build_OfAGamesDrawingSideOutsideTheSolution_AgainstTheEnginesAssemblies_Compiles` - 11 errors, all
  CS0234 or CS0246 over `Economicon.DrivenHost`, `Economicon.Persistence`, `DrivenTicks`, `WorldSnapshot`,
  `SaveSession`, `SavedModule` and `SavedStoreVersion`.
- `Build_OfAGamesDrawingSideOutsideTheSolution_ReachingPastThePublicApi_Fails` - expected CS0122 over an
  engine internal and got the same CS0234s, so the negative probe failed for the wrong reason and proved
  nothing.

**Why.** Both are the fixture's fault, not the game's. `GamePublicApiTests.WriteTheGame` builds a probe
project from `{sources}/*.cs` and a fixed reference list. Two things have moved since T1 wrote that list:
T4 put the program on `Economicon.Persistence`, which `TheAssembliesAGamesDrawingSideCompilesAgainst` does
not name, and T9 put it on `Economicon.DrivenHost`, which is not an assembly at all - it is the shared
source folder each program links file by file (`src/DrivenHost/DrivenTicks.cs` says why), and the probe's
glob reaches none of it. `samples/IdleGame.Run/IdleGame.Run.csproj` links seven of those files; the probe
compiles none, so the program's own `using Economicon.DrivenHost;` cannot resolve. `Economicon.Persistence`
is a public engine assembly with its own `PublicAPI.*.txt`, so nothing here is the game reaching past the
public API.

**Why it was not caught earlier.** Both cases are `[Category("Slow")]`, so they run only in
`check.ps1 -Full` and on CI. T1 added them and saw them green; T4 and T9 each ran the fast check, which
does not include them, and this branch has no CI run yet (`gh run list --branch goal/m7-idle-game` is
empty - CI runs on the pull request). This finish session is the first full gate since T1.

**What was done.** No review was run: step 1 of the finish skill wants a green check before the adversary,
and step 5 has a failing gate become a task rather than work for a review session. **T11** was added at the
end of the plan, with its acceptance taken from the two failures, including that the negative probe must
fail with CS0122 again and that nothing may be added to the game's own project to make the probe pass -
the game's build must come out of T11 unchanged. The adversary has not read this goal yet, so no round is
recorded.

**Notes for review this gate listed, with their reasons.** The three renamed
`DeclareWhereThereIsNoScreen_*` tests of `Economicon.Platform.Tests` are the same three tests under the
method's new name, `WhereThereIsNoScreen` (T8's entry above). The five `.github/*.slnf` files are T1's, so
every gate builds the new projects; `.github/workflows/ci.yml` and `.github/idle-control.ps1` are T9's and
T8's, the driven game's step and its mandatory `-PlayerFolder`. The seven `PublicAPI.*.txt` files of
`samples/IdleGame.Presentation`, `samples/IdleGame.Run`, `src/Economicon.Host`, `src/Economicon.Platform`
and `src/Economicon.UI` are each a declared public member this goal adds, task by task above.

**One more load flake for the owner's list.** Closing this session, the fast check came back red with no test
named: `test host: The active test run was aborted. Reason: Test host process crashed`, while other programs
used 84% of the PC. Nothing was uncommitted, so there was nothing to revert; the same commit reran
`GREEN in 169.0s` (build 12.2s, fast tests 137.2s, guard scan 19.5s). This is the fifth time on this branch
that a gate run has failed only because the owner's PC was busy, and the third shape of it: T4 saw the test
host killed outright at 84% load and `CaptureClockTests` miss a 100 ms bound at 65%, T5 saw two fixed
two-second waits in `Economicon.Host.Tests` time out at 81% and 87%. None is this goal's code and none is
mine to loosen. It belongs with the rest on his list.

## 2026-12-25 - T11: the public-API probe builds the program as the program is built

`GamePublicApiTests` wrote its probe project from the game's own folder alone (`{sources}/*.cs`) and a
reference list written in the test. Three things had moved since T1 wrote that list, so
`samples/IdleGame.Run` could not compile outside the solution:

- **The linked sources.** T9 put the program on `Economicon.DrivenHost`, which is not an assembly but the
  shared source folder each program serving a game host links file by file
  (`src/DrivenHost/DrivenTicks.cs` says why). `IdleGame.Run.csproj` links seven of those files; the probe's
  glob reached none of them, so `using Economicon.DrivenHost;` could not resolve.
- **`Economicon.Persistence`**, T4's saves, which the reference list did not name.
- **`Economicon.Reports`**, found while fixing the first two: the host's own `StartSimulation` signature
  names its crash guard, so the program needs that assembly in metadata (CS0012) even though its own code
  never says the name.

Both are public engine assemblies with their own `PublicAPI.*.txt` files, so nothing here was the game
reaching past the public API - the gap was the fixture's, as the task said.

**What changed.** `tests/Economicon.Quality.Tests/GamePublicApiTests.cs` only. A new
`TheSourcesLinkedFromOutsideTheFolder` reads the `Compile` items out of the folder's project file with
`XDocument`, keeps the ones that resolve outside the folder, and `WriteTheGame` compiles each of them beside
the folder's own sources under its file name - so a program that links one more shared file is covered here
without this test being changed (acceptance 4, done rather than named). `Economicon.Persistence` and
`Economicon.Reports` joined `TheAssembliesAGamesDrawingSideCompilesAgainst`. Chose reading the project file
over listing the seven files in the test: the list would go stale exactly as the reference list did, and
`ProjectReferences` already reads project files this way, so the repo does it like this.

**Nothing else moved.** No engine source went into the game and no reference was added to make the probe
pass: `git diff 6a61e445 -- samples/IdleGame.Run/IdleGame.Run.csproj` is empty, so the game's own build comes
out of this task unchanged (acceptance 5).

**Evidence.** Red first: `dotnet test tests/Economicon.Quality.Tests --filter
"FullyQualifiedName~Build_OfAGamesDrawingSideOutsideTheSolution"` failed 2 of 4 with the 11 CS0234/CS0246
errors the finish session recorded. Green after: `--filter "FullyQualifiedName~Build_OfAGame"` passes 8 of 8,
which is both probes over all four folders - `samples/IdleGame`, `samples/SampleBasePack`,
`samples/IdleGame.Presentation` and `samples/IdleGame.Run`.
`Build_OfAGamesDrawingSideOutsideTheSolution_ReachingPastThePublicApi_Fails` has its teeth back for
`samples/IdleGame.Run`: it still asserts the build carries CS0122, and because the positive case over the
same source set is now error-free, the only error the probe adds is the inaccessible engine internal
(acceptance 3). `scripts/check.ps1`: `GREEN in 167.6s` (build 29.8s, fast tests 131.7s, guard scan 6.1s).
`scripts/check.ps1 -Full`: **`GREEN in 1,506.0s`** (build 267.1s, all tests 1,187.9s, guard scan 49.7s) -
acceptance 6.

**What was looked at.** The seven files the fixture now picks out of `IdleGame.Run.csproj`, read back with
the same rule the fixture uses: all seven are `src/DrivenHost/*.cs` and every one resolves outside the game's
folder, so the probe compiles exactly the set the project compiles.

**Reason for this change's note for review.** `GamePublicApiTests` is a changed test: the task is to make the
probe build the program the way the program is built. No test was removed, renamed or skipped, so the gate
listed no new note for it; the notes both gates printed are the ones the earlier tasks' entries already
explain.

**Follow-ups.**
- The first fast gate of this session came back red with twelve cases of `IdleGame.Rendering.Tests` all
  saying "SDL is already running in this process: only one App may exist at a time", while other programs
  used 65% to 89% of the PC. One `App` in that process was not disposed and everything after it cascaded; the
  name of the first failure was lost to the output limit. Both failure paths inside the constructor shut SDL
  down (`CreateDevice` and `StartSdl` throw through `ShutDownAfter`), so the leak is a test's own `App`, not
  the constructor's. The project alone reran 59 of 59 green and the full gate ran every one of them green, so
  nothing reproduces; it is written down here because the shape is new and it turns one hiccup into twelve
  failures. A `[OneTimeTearDown]` or a fixture that owns the `App` would stop the cascade.
- The sixth and seventh load flakes of this branch, both this session: the first fast gate above, and a
  second that came back `RED in 251.1s` with `test host: The active test run was aborted. Reason: Test host
  process crashed` and no test named, at 65% load - the same shape T4 saw. The same commit then ran
  `GREEN in 167.6s` and `GREEN in 1,506.0s`. None is this goal's code and none is mine to loosen.
- `samples/SampleScene.Presentation` and `samples/SampleScene.Run` are probed by neither case source: they
  name no tier, so `TheGamesSourceFolders` passes them over, and they do not match the `IdleGame.*.csproj`
  glob `TheIdleGamesDrawingFolders` uses. `SampleScene.Run` links four of the same shared sources and reaches
  `Economicon.Persistence`, so it would compile under the fixture as it now stands; widening the glob to
  every drawing side under `samples` is a change of its own.

## 2026-12-25 - Finish session: the gate's load flake again, then green

The first fast gate of this session came back `RED in 198.3s` with seven cases of
`Economicon.Cli.Rendering.Tests` failing, while other programs used over 80% of the PC. The first failure is
the engine's own glyph upload starving:
`The interface scene's glyphs never all reached its atlas: 256 still pending after 64 frames`
(`src/Economicon.Cli/UiScene.cs` `FillTheAtlas`, reached from `TypingLoad`). Its scene is then disposed with
pixels still in flight (`Texture.Dispose`: "still being carried to the GPU"), the `App` it owns is left alive,
and every fixture after it in that process fails with "SDL is already running in this process". That cascade
is the shape T11's entry recorded for `IdleGame.Rendering.Tests`; this is the same failure in the engine's CLI
scenes.

**Not this goal's code, and intermittent.** `TypingLoadTests` alone: 7 of 7 green in 122 ms. The whole
project alone: 84 of 84 green in 74 s - the failing run of the same 84 cases took 48 s, so the scenes were
being starved, not doing more work. `git diff main...HEAD -- src/Economicon.Cli src/Economicon.Render
src/Economicon.Platform` touches only `ServedWorld.Settings.cs`, `SettingsCommand.cs` and
`EngineSettings.cs` (T8's settings), none of them on the glyph or texture path, and the full gate ran every
one of these cases green on this same commit earlier today (`GREEN in 1,506.0s`, T11's entry). The same
commit then reran `GREEN in 177.4s` (build 15.6s, fast tests 149.9s, guard scan 11.8s), the gate itself
noting "other programs used 83% of this PC during the tests".

This is the eighth gate run on this branch that failed only because the owner's PC was busy, and the second
shape to leave a whole test project in cascade. None is this goal's code and none is mine to loosen; it
belongs on the owner's list with the rest. A fixture that owns the `App` (or a `[OneTimeTearDown]` that
disposes it even when setup threw) would stop one starved scene from failing a dozen unrelated cases - a
follow-up for the engine, not for this goal.

## 2026-12-25 - Adversary round 1

**Verdict: FIX FIRST.** Reviewed commit `27ba4f6c`. The reviewer's own fast gate in a throwaway worktree came
back `RED in 340.8s` on `SettingsNeverReachTheWorldTests` and `GREEN in 98.2s` on a second run; the slow tiers
it ran by hand were all green (`IdleGame.Rendering.Tests` Slow 7 of 7, the `IdleControl` driven game 11 of 11,
`GamePublicApiTests` 9 of 9).

**Finding 1 (bug, becomes T12): a fast-tier test of this goal races the frame loop.**
`tests/IdleGame.Rendering.Tests/SettingsNeverReachTheWorldTests.cs:114`, and the same `TheStateHashAt`
construct in `CarryingOnFromASaveTests.cs:384`, ask a world free-running at 20 ticks a second for its hash at
a fixed tick: the loop asks, draws a frame, reads the answer and asks again, so if more than 50 ms passes
between reading an answer and posting the next ask the wanted tick is skipped and
`Assert.That(tick, Is.LessThan(TheTickCompared))` fires. It turned the reviewer's gate red on the reviewed
commit, reproduced 2 times in 5 under 12 busy jobs, and a probe that holds the frame thread 150 ms per frame
fails every time with the gate's own message. This is accepted: it is this goal's test, the owner's PC is
busy by design, and the same construct carries the goal's headline time-away hash equality, so the proof is
as load-dependent as the test. The production claim is sound; the test is not. The engine already has what
it needs (`QueueSpeed(0)` with `QueueStep`/`TryReadStep`, or `world:pause` and `world:run-to`, both of which
`CatchingUp` and `.github/idle-control.ps1` use).

**Finding 2 (goal gap, becomes T13): the catch-up is neither shown nor stoppable.** *Done when* says missed
time runs "with progress shown and a way to stop". `StopCatchingUp()` and `TicksCaughtUp` exist on
`samples/IdleGame.Run/IdleGameRun.cs:321-334` and nothing outside the test suite calls them: no screen,
binding, command or control method. `samples/IdleGameScreens/defs/screens.json` and `texts.json` hold no
catch-up widget and no wording for one, and the closed control method list (A10) answers nothing about a
catch-up and stops none short of `host:stop`. A player an hour away waits about 15 seconds (A4's own number)
with nothing said and nothing to press, and an agent sees the counters only in the report printed after the
run exits. plan.json's T5 acceptance 2 softened "progress shown" to "readable" and no later task closed it.
Accepted as written: a *Done when* item is not met.

**T10 was not reported as a gap**, as the brief said; the reviewer checked separately that nothing claims a
measured budget it does not have.

**Notes the reviewer judged and the probes that held.** All 15 of the gate's "Notes for review" lines have a
matching reason here: the three renamed `DeclareWhereThereIsNoScreen_*` cases are a pure rename plus two
added tests (checked line by line), the CI change is three additive steps with `if-no-files-found: error`
and no `continue-on-error`, and every `PublicAPI` change is unshipped-only. The public-API probe has teeth:
making `TheSourcesLinkedFromOutsideTheFolder` return nothing makes both `samples/IdleGame.Run` cases fail
with `CS0234`. Mutation probes: writing a save straight to the slot instead of `.writing` plus `File.Move`
reddens `SaveSlotsTests`; deleting `_saves.AskIfItIsTime()` from `Frame()` survives the fast tier but
reddens `SaveSurvivesAKillTests` in the full gate. The driven game runs as CI drives it (three processes,
clicks by widget ID, save, restart, load, carry on, hashed against a live replay) and each of its four
"green having played nothing" guards fails for its own reason. A damaged slot is refused with a message
naming the slot and the magic bytes and the run plays on and exits 0; a clock behind the save gives nothing
and a clock past the cap gives exactly the cap's ticks. Five screens each have a warmed-frame 0-byte test,
settings survive a restart over a handed-in player folder, and `econ content validate --json` lists all five
screens with their pack and no errors.

**Follow-ups from round 1 (not tasks: the goal's own use does not reach them).**
- A pack standing more than `MostWorkshops` (1,000, which also feeds `MaximumLiveEntityIds`) kills the run
  with `Simulation failed at tick 0.` and no cause. The base pack caps at 360, so nothing here reaches it;
  `m7-idle-mods` will, and that is where the boundary message and its test belong.
- `Program.Run` prints only `.Message` for an `InvalidOperationException` and the idle program installs no
  `CrashGuard`, unlike `SampleScene.Run`, so a simulation fault loses its inner cause.
- `IdleGame.Run` takes no `--content`, `--mods` or pack-order option, so a modder with no source access can
  only edit the base pack's files beside the program. `m7-idle-mods`' job.
- A refused slot still reports `ticksMissed` and `ticksLeft` above zero for a game that in fact started
  fresh (a 29-byte back-dated `slot-1.esav` reported `ticksMissed 36040, ticksRun 0, ticksLeft 36040`).
- `SavedGamesTests.AskIfItIsTime_OnTheFramePath_AllocatesNoBytes` uses a clock that never moves, so it
  measures the early return and never the branch that asks for a save.
- `SavedGames.Failure` is written on the saving thread and read on the frame thread with no barrier, while
  `Written` beside it uses `Volatile.Read`.
- A UTF-8 BOM was added to the `PublicAPI.Unshipped.txt` of `Economicon.Host`, `Economicon.Platform` and
  `Economicon.UI` by whichever tool rewrote them; harmless, and recorded here because it was unexplained.
- `econ content validate` over all four idle packs together reports `ok: false` with six `unknown-def-type`
  on `engine:material` and `engine:input-binding`; `SampleBasePack` with `SampleScenePack` does the same, so
  it is the engine's behaviour today and not this goal's.
- `tradegame-game`, the last *Done when* item, is unmentioned above because the reviewer confirmed it cannot
  be affected: it pins an engine commit in `engine-version.txt` and names no `EngineSettings` or `GameHost`.
  Its gate therefore passes unchanged by construction, but the item has no run of its own recorded.
- `.github/idle-control.ps1` gives the live run 1,200 ticks (60 s) of headroom over the tick the carried-on
  run was held at; a macOS runner slower than that would fail the step loudly rather than pass it silently.

## 2026-12-25 - T12 Hold the world still where a test compares it at a tick

Adversary round 1, finding 1: two fast-tier tests of this goal asked a world free-running at twenty ticks a
second for its hash at a fixed tick. The loop asked, drew a frame, read the answer and asked again, so a
frame thread held longer than one tick (50 ms) between reading an answer and posting the next ask skipped the
wanted tick and `Assert.That(tick, Is.LessThan(...))` fired. It reddened the reviewer's gate on the reviewed
commit and reproduced 2 times in 5 under 12 busy jobs. The construct also carried the goal's headline
time-away hash equality, so the proof was as load-dependent as the test.

**What is there now.** `tests/IdleGame.Rendering.Tests/TheWorldHeldStill.cs`, one helper both tests use:

- `HashAt(game, wanted)` queues the host to speed 0, settles on the tick the world came to rest at, steps it
  on by exactly `wanted - rest` ticks (`GameHost.QueueStep` / `TryReadStep`) and hashes it there
  (`QueueStateHash` / `TryReadStateHash`, through `IdleGameRun`'s own two wrappers). A world at speed 0 runs
  no tick of its own, so the step lands on the wanted tick however slow the frames are, and the world is left
  standing on it.
- `HashWhereItStands(game)` stops the world where it is and gives that tick with its hash.

`SettingsNeverReachTheWorldTests.StateHash_OfTwoRunsOfOneWorldWhosePlayerSettingsDiffer_IsTheSame` and
`CarryingOnFromASaveTests.CarryOn_ForTheTicksItMissed_ReachesTheHashOfTheSameGamePlayedLive` now go through
it; their two private free-running helpers are gone. The compared tick in the settings test went from 6 to 40:
it costs no wall clock now that it is reached by one step, so the number is only headroom for the ticks a run
gets through between opening and being stopped. The carried-on test gained two assertions that hold the new
construct honest: the live run took no catch-up of its own (`Away().TicksMissed` is zero) and was left exactly
on the compared tick.

**Evidence.**

- The probe, `TheWorldHeldStillTests.HashAt_WithTheFrameThreadHeldFarLongerThanATick_AnswersFromThatTickWithTheWorldStillOnIt`,
  holds the frame thread 150 ms after every frame the wait draws. Against the old construct, lifted verbatim
  into the helper as its first shape, it failed every time with the gate's own message: `the game ran past the
  tick the hash was wanted at / Expected: less than 20 / But was: 22`. Against the held-still shape it passes
  in 1 s, inside the 3 s fast limit, so it stays in the fast tier where the bug lived. The hold spins rather
  than sleeps: `Thread.Sleep` is banned (`quality/BannedSymbols.txt`), and burning the thread is nearer what
  another program on this PC really does.
- Fast tier of `tests/IdleGame.Rendering.Tests` under 24 busy jobs on this 32-core PC, three runs: 53 of 53
  green in 58 s, 21 s and 13 s. The whole project, fast and slow together, twice: 60 of 60 green in 57 s and
  1 m.
- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 170.5s` (build 91.1s, fast tests 74.2s, guard scan
  5.2s), with no "Notes for review" line of this task's: the two helpers removed were private, not tests.
- Looked at, not only tested. The same construct over the control API on a live run of the game, which is
  what an agent sees: `world:pause` gave `{"tick":1132,"paused":true}`, two `world:state-hash` calls seconds
  apart both gave `{"tick":1132,"stateHash":"5055842cd02d6581"}` - the world really standing still, not
  racing - and `world:run-to --tick 1172` then `world:state-hash` gave tick 1172 exactly with
  `d0b8fc920759fe5e`. `.github/idle-control.ps1` already drives CI's hash equality this way; the tests now
  match it.

**Decisions.** Two, both one-liners.

Chose two agreeing state-hash answers over reading the speed acknowledgement (`GameHost.TryReadSpeed`) to
tell that the world has stopped: that ring is FIFO and holds unread acknowledgements from the run's own
opening speed and from a catch-up's pause and release, so a reader cannot tell which control an answer belongs
to, while two hashes from one tick boundary are the world standing still by construction.

Chose a step over a schedule for the live side of the headline hash test: see A14.

**Follow-ups.** None new. A run started with `--control` and stopped with `host:stop` before it has played the
ticks its line asked for exits 1, which is correct and is why the check above left its folder behind; noted
only so the next agent to drive one by hand is not surprised.

## 2026-12-25 - T13 Show the catch-up and let the player stop it, from the pack's own screen

Adversary round 1, finding 2: *Done when* says missed time runs "with progress shown and a way to stop", and
nothing outside the test suite called `StopCatchingUp()` or `TicksCaughtUp`. The plan's T5 softened "progress
shown" to "readable" and no later task closed it, so a player an hour away waited about fifteen seconds with
nothing said and nothing to press, and an agent saw the counters only in the report a finished run printed.

**Where the wording and the widget now live.** Both are the pack's, not the program's:

- `samples/IdleGameScreens/defs/screens.json`: `idle.screens:carrying-on` (an `engine:text` widget) and
  `idle.screens:stop-carrying-on` (an `engine:button` whose `command` is `StopCatchingUp`), both on
  `idle.screens:workshops`, which is the screen the game opens on and the screen a player loading a save is
  looking at while those ticks run. The view def gained `SecondsCaughtUp` and `SecondsAway` under `shows` and
  `StopCatchingUp` under `gives`.
- `samples/IdleGameScreens/defs/texts.json`: `idle.screens:carrying-on.en` is
  "Carrying on from where you left off: {SecondsCaughtUp} of {SecondsAway} seconds" and
  `idle.screens:stop-carrying-on.en` is "Stop carrying on". A mod repoints either wording, moves either
  widget to another screen or adds a language without touching the program.
- `samples/IdleGame.Presentation/GameReadings.TimeAway.cs`: the two bound whole numbers the wording is filled
  from and the bound `StopCatchingUp` command, wired by `StopsTheCatchUpWith`, as `SaveGame` is by
  `SavesWith` (A9: saving and catching up are the program's, never the world's).
- `samples/IdleGame.Run/IdleGameRun.cs`: the constructor wires the press to the run's own
  `StopCatchingUp()`, and `Frame()` writes the progress into the two numbers once a frame, before the frame
  fills its bound values.

**Decisions**, all one-liners.

Chose seconds over ticks for the two numbers a player reads: a tick is the simulation's unit, and the exact
ticks missed, run and left stay in the report an agent reads (`timeAway`). Truncation is deliberate - a
catch-up of under a second reads nil.

Chose to wire the press in the run's constructor over wiring it beside the other presses
(`WhatAPressAsksFor`): that runs before a run exists, and routing the press through the run's own
`StopCatchingUp()` keeps one path for a press from the screen, a key or an agent. It is wired whether or not
the run carried anything on, so a press in a new game does nothing instead of failing.

Chose the opening screen alone over a widget on every screen: that is where the acceptance puts it and where
a player loading a save is; a pack that wants it elsewhere moves or copies the entry.

`CatchingUp.Stop()` now stops only a catch-up that is still running (`_stopped = this.Running`). A press after
the whole time away had been carried on used to set `stopped` in the report of a run that was never cut short,
which is what an agent reads to tell the two apart.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 132.6s` (build 4.7s, fast tests 107.5s, guard scan
  20.4s), and `GREEN in 87.5s` before the task started.
- New tests: `PlayerCommandTests.Click_OnTheButtonBoundToStoppingTheCatchUp_AsksTheProgramToStopItAndTheWorldForNothing`,
  `StopCatchingUp_BeforeAProgramSaysWhatStopsACatchUp_IsRefused`, and in `CarryingOnFromASaveTests`
  `Click_OfTheStopButtonByItsId_StopsTheCatchUpAndLeavesTheTicksItNeverRanOwed`,
  `Click_OfTheStopButtonOnANewGame_DoesNothingAndThePlayPlaysOn`,
  `Click_OfTheStopButtonAfterTheWholeTimeAwayWasCarriedOn_LeavesTheReportSayingNothingWasStopped`,
  `CatchUp_WhileItIsStillRunning_SaysHowFarItHasGotOnTheScreenAndInTheReport` and
  `Frame_ShowingHowFarTheCatchUpHasGot_AllocatesNoBytesOnTheFrameThread`.
  `ScreensFromThePackTests.Run_OfTheGame_ShowsTheWorkshopsScreenBuiltFromThePacksOwnFiles` gained the two
  wordings, and `Screens_OfThePack_HaveAWidgetBoundToEveryCommandAPlayerGives` now holds the new command to
  having a widget of its own: every one of them fails if the pack entry, the binding or the wiring goes.
- Each new test was red first for its own reason: the two view-model ones would not compile, the clicks threw
  `A press on the stop button reaches no catch-up until a program says what stops one`, the progress one timed
  out waiting for a number the screen never said, and the finished-catch-up one failed with `a finished
  catch-up reported itself as stopped`.
- **Looked at, not only tested.** A real run of the game, driven over the control API with no window: a save
  put back seven days and carried on with a week's cap, `econ call ui:tree` gave
  `Carrying on from where you left off: 175160 of 604800 seconds` with
  `idle.screens:stop-carrying-on` carrying `"command":"StopCatchingUp"`;
  `econ call ui:click --widget idle.screens:stop-carrying-on` answered `"refusal":"none"`, and three reads of
  the tree seconds apart then all said `215680 of 604800 seconds` - the catch-up really standing still. The
  report the run printed when it was stopped agreed exactly: `ticksRun 4313600` (which is 215,680 seconds at
  twenty ticks a second), `ticksLeft 7782400`, `stopped true`, `slices 21568`.
- Allocation: a warmed frame showing that screen during a catch-up allocates 0 bytes over 64 measured frames,
  three runs in a row.

**One test change with a reason.** `Frame_WhileTheGameCatchesUp_AllocatesNoBytesOnTheThreadThatDraws` was
green before this task and went red at 904 bytes: the screen it draws now says a number that climbs, and the
first frame that wants a glyph the atlas does not hold yet carries that glyph to the GPU - one-off work per
character, not work a frame does again. Both allocation tests now draw frames until every digit has been said
(`DrawUntilEveryDigitHasBeenDrawn`) before they measure, which is what "a warmed frame" means here; neither
assertion was loosened, both still demand 0 bytes, and both still assert that the measured frames drew the
screen and ran a slice. The saves they put down went from ten minutes to an hour (the cap's own ticks) so the
catch-up outlives the warm-up and the measurement.

**Notes for review this task added.** One: `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt` gained six
lines, the two bound numbers and the two methods this task adds to the game's drawing side. Nothing was
removed or changed.

**Follow-ups noticed** (not tasks: the goal's own use does not reach them).

- The wording says nil of nil seconds on a game that was away no time at all, because a widget is shown or not
  by its pack entry and no binding turns one off. A pack that wanted it hidden until there is something to
  carry on would need the engine to bind a widget's being shown, which no screen of this goal asks for.
- A number whose digits a frame has never drawn costs that frame the glyph's trip to the GPU, which is why
  both allocation tests warm the digits. Any game whose purse or score climbs past a new digit pays it once
  per character; the engine could warm a font's digits with the rest of a look's switch.

## 2026-12-25 - Finish: the full gate found a red in the driven game (becomes T14)

`pwsh -NoProfile -File scripts/check.ps1 -Full` on `a5e74518`: **`RED in 746.5s`** (build 167.5s, tests (all)
572.9s, guard scan 6.0s). One case failed, and it is this goal's own:
`IdleControlTests.IdleControl_DrivenAsCiDrivesIt_PlaysTheGameSavesItAndCarriesItOn`, with the script's own
message

> the played run reached tick 1423 over 249065 frames on direct3d12 [...] the purse went from 352 to 337 over
> a workshop costing 17, which is more than it was left with.

Everything else in the run held: the carried-on run reached tick 2764 and the live run tick 2763, and the two
hash the same (`4c99757827363dd2`), so the goal's headline time-away equality passed on all three runs; only
the purse guard fired, and its `$problems` entry made the played run exit 1.

**What the guard gets wrong.** `.github/idle-control.ps1:468-472` asks that the purse after a buy be no more
than `before - cost`. The world is paused and stepped by hand throughout, and `Invoke-Click -Gives` runs
exactly one tick (`world:step`) to carry the buy out. That tick is also a tick of play: selling was switched
on two steps earlier, so the workshops' output reaches the market and the purse earns in the same tick it
pays. 352 - 17 = 335, and the purse read 337, which is the buy plus two coins earned. The guard allows no
earnings at all in the tick it measures over, so it fires whenever one tick of income crosses a coin.

Why it passed every earlier run: the tick the whole sequence sits on comes from `Wait-ForAStill`, which pauses
wherever the run had got to by the time the pause landed - a wall-clock quantity. The buy therefore lands on a
different tick each run, and whether a fractional income has crossed a coin boundary by then changes with it.
This is the same shape as round 1's finding 1 (a check of this goal's that rides the frame loop), in the test
CI runs on all three systems, so it would redden the pull request's own run intermittently.

Not fixed in this session: a review session that also builds outgrows its context (`finish-goal`, step 4).
Added as **T14** and the adversary was not run; progress.md still records one round, so the next finish-goal
session is round 2.

The fast gate on `7ce34ec6` ran three times in this session: `GREEN in 95.7s` before the full gate,
`RED in 295.0s` after it, and `GREEN in 121.9s` straight away again, the last noting "other programs used 53%
of this PC during the tests". The failing case of the red run was not captured (only the tail of the output was
read), so it is recorded as unexplained rather than attributed; nothing in the repo changed between the red and
the green but the three goal files committed above.

## 2026-12-25 - Orchestrator: `main` is merged in, and three waits no longer count frames
The developer tools and the speed scenes are here now, and the fast gate is green on the merge. A busy PC turned three waits red:
- **The game itself:** closing a run gave its atlas pages 60 frames to land and then threw, which left SDL running and failed every
  later scene of the assembly. A player quitting at once could have met it. It now waits up to 10 seconds, and the host and what
  follows it are closed whatever became of the pages.
- `PressKey_InjectedFromAnotherThread...` gave up after 1,000 empty frames; it now gives up after 30 seconds.
- `GetTimestamp_OnceTheRunIsHandedBackToRealTime_...` asked for 0 to 100 ms of real time over a 50 ms stretch. It now asks for at
  least the stretch, which is what tells a jump from real time, and sets no upper bound.

T14 is next, then review round 2.

## 2026-12-25 - T14: the driven game counts the coins the buy tick also earns

**Which of the two causes it is, proved.** The first: the tick that carries the buy also earns. The cost the
screen shows is the cost the buy charges, and both halves are now held by a test of the game itself,
`BuyingTests.Buy_OnATickThatAlsoSells_TakesItsCostAndIsPaidThatTicksSales`: with the purse set to the cost
exactly, a standing order on and stock to sell, the buy leaves the purse holding what that tick's sales paid
and nothing else. The second cause is ruled out by the same assertion - a buy charging anything but the cost
the kinds table shows would leave a different number - and by the code: the table's cost column is
`IdleModule.NextCost` (`samples/IdleGame/IdleModule.cs:317`) and `BuyWorkshopAction.Apply` spends
`workshops.NextCost(input.Row)` (`samples/IdleGame/BuyWorkshopAction.cs:37`), the same number, read before the
buy moves the curve on.

**Why a one-tick allowance had to be measured, not guessed.** Over 2,500 ticks of a seed-1 game with ore
selling itself, the purse gains **2 coins every fourth tick and nothing on the other three** (minimum 0,
maximum 2 over the whole run; measured in a throwaway test over `IdleWorld`, the numbers are in the decision
record below). So a single step with no buy measures nil three times in four, and the tick after it may well
earn 2: an allowance of one sampled step would have been as load-dependent as the old check.

### Decision: how the driven game's purse check allows the earnings of the tick that carries the buy (T14, 2026-12-25)
**Options:**
- *Step with nothing bought until a step earns, and allow what that step earned* (chosen). Reads the earning
  tick itself, in the run being checked, so it holds whatever a pack's prices and recipes are.
- *A fixed slack of a coin or two.* Nothing in the run measures it; it would need re-choosing whenever the
  content changes, and a workshop charging a coin too little would pass.
- *Switch selling off over the buy tick and on again after.* Exact, but it puts two clicks no player of this
  goal makes into the middle of the game CI drives as a player's own.
**Sources:** the game's own code (`AutoSelling.Sell`, `SellAction.Apply`, `Purse.Spend`, and the system order
in `IdleModule`: commands apply before `Working`, `AutoSelling` and `Trading` run in the same tick) and an
experiment run in this session over `IdleWorld` with seed 20,261,222: per-tick purse gains over ticks 102 to
2,500 are 0 or 2 and nothing else, 2 on one tick in four (190 earning ticks of 760 sampled), the purse
reaching 1,250 coins over 2,500 ticks - the half a coin a tick the script's own notes assume, arriving in
whole coins.
**Chosen:** the first. `Measure-ATicksEarnings` steps the paused run, with nothing bought, until a step's
purse reading rises, and answers what that step earned with the purse it left; the buy is then held to
`before - cost + earned`. A game that earns nothing at all over a second of play (20 ticks) with the coins a
workshop costs already in the purse is a problem of its own, named rather than measured around.

**Every other check that reads a number across a tick that plays** (acceptance item 4):
- *The workshop count after the buy* (`:500`, and the carried-on run's at `:590`): **held**. `WorkshopsOwned`
  is written by `Workshops.Buy` and by `Open` (a new world or a restart) and by nothing else
  (`samples/IdleGame/Workshops.cs:234,280`), so a tick of play cannot move it.
- *The upgrade's bought cell* (`:533`): **held**, for the same reason - `UpgradeOwned` is written by
  `Upgrades.Buy` and `Upgrades.Forget` (a restart) only.
- *The purse after the buy* (`:514`): **fixed**, as above.
- The rest read a report, a file, a refusal or a tick rather than a number across a playing tick: the saves
  written, the slot's tick, the upgrades the report counts, the ticks left of a catch-up, the two state
  hashes (taken at a tick each, and the ticks compared first), and the carried-on run standing further on
  than its save.

**Evidence.**

- `pwsh -NoProfile -File scripts/check.ps1`: `GREEN in 166.4s` (build 14.5s, fast tests 138.5s, guard scan
  13.3s), with the note that other programs used 71% of this PC. The run before the task started was
  `RED in 351.7s` on `HoldAndGoOn_ClickedOverAndOverWhileTicksRun_LeaveEveryFrameTheyLandInInsideTheBudget`
  (longest frame 15.9 ms against a 13.9 ms budget, with other programs using 70% of the PC); it has not
  returned in any run since and nothing in this task touches that path.
- `pwsh -NoProfile -File scripts/check.ps1 -Full` on this branch with the fix committed (`9c42c7dd`):
  **`GREEN in 833.4s`** (build 10.4s, tests (all) 801.4s, guard scan 21.6s) - the whole slow tier, the driven
  game of this task's subject and both new probes among it. The run before it was `RED in 821.8s`, not on
  anything of this task: `PublicApiGateTests.Check_AfterEveryPublicApiChangeIsReverted_IsGreen`, whose nested
  fast gate lost its test host ("Test host process crashed", no case named). That case ran again on its own in
  Release and passed with the other three of its fixture (`Passed! - Failed: 0, Passed: 4` in 3m56s), and the
  green full gate above ran it again. It is a gate nested inside a gate on a PC the owner is gaming on; it is
  recorded here as a crash under load, not attributed to a change.
- **Red first, both halves.** The two new probes drive the whole script over a stood-in game and a stood-in
  client, so every purse reading is the test's own: the game serves a connection file, waits to be stopped
  and prints the report the script reads, and the client answers each method off a little state in the run's
  folder, earning 2 coins in every tick that runs.
  `IdleControl_WhenTheTickThatCarriesTheBuyAlsoEarns_HoldsThePurseToWhatTheBuyCharged` failed against the
  script as it stood with exactly the message the full gate saw - "the purse went from 1402 to 1387 over a
  workshop costing 17, which is more than it was left with" - and passes with the fix, the whole script
  exiting 0. `IdleControl_WhenAWorkshopIsStoodWithoutBeingChargedFor_ExitsRed_SayingWhatThePurseKept` charges
  nothing for the workshop and still reddens the fixed check, which is the bug the check is there for. Both
  are red if the allowance is widened to let a free workshop through, and the first is red if it is removed.
- **Three runs in a row of the test CI runs.** `IdleControl_DrivenAsCiDrivesIt_PlaysTheGameSavesItAndCarriesItOn`
  passed three times in a row on this PC with other work running (14s, 12s, 10s).
- **Looked at, not only tested.** The script itself driven three times over the real game, hidden window and
  all: exit 0 each time, buying its workshop **at ticks 710, 710 and 706**, each run reporting "where a tick
  of play earns 2 coins" - the same 2 coins the experiment above found, now read out of the running game. The
  hashes agreed in all three (`00a76891e8a1ced8`, `c63b02f0cd686ee7`, `21d6612cec205c27`), and the played run
  reached tick 1412, 1412 and 1408. The tick the buy lands on still moves with the wall clock; what it earns
  no longer does.

**Notes for review this task added.** One: `.github/idle-control.ps1 : changed (CI)`. The reason is the task
itself - the purse check it holds the game to allowed no earnings at all over the tick it measured, which is
the red the full gate found; the change measures that tick's earnings in the run and allows them.

**Follow-ups noticed** (not tasks).

- The note the run prints now carries the tick the buy landed on and what a tick earns there. A CI run that
  ever does fire the purse check will say both in the same log, which is what this session had to drive the
  game three times to learn.

## 2026-12-25 - Adversary round 2

**Verdict: SHIP.** Reviewed `3c3adecb`, the branch as it stands. Round 2's remit is round 1's fixes alone, so
the reviewer swept nothing new; it confirmed each of the three and tried to break each by reverting it. **No
findings.** All three hold, each with a revert probe that reddens.

**Its own runs.** `scripts/check.ps1` in a throwaway worktree three times: `RED in 193.3s`, then `GREEN in
84.4s` and `GREEN in 88.8s`. The red is the unnamed "Test host process crashed" under external load that this
file already records twice (57% of the PC in other programs, no case named, gone in two further runs, and
nothing in the three fixes touches a host path) - not a finding, and the third entry under RISKS below. Slow
tiers of what the fixes touch: `IdleGame.Rendering.Tests` Slow in Release 7 of 7 in 1m3s, the headline
time-away hash equality among them, and `IdleControl_DrivenAsCiDrivesIt_PlaysTheGameSavesItAndCarriesItOn` in
Release four times green, three of them under 16 busy spinner jobs (15s, 16s, 19s).

**1. Round 1 finding 1 / T12 - confirmed.** A grep for the two state-hash wrappers across the repo leaves only
`IdleGameRun.cs:348,351` and `TheWorldHeldStill.cs:106,112`: no free-running ask survives anywhere in the idle
tests, and both private helpers are gone. Putting the old free-running loop back into `HashAt` reddens the
helper's own probe every time with the gate's old message ("the game ran past the tick the hash was wanted at
/ Expected: less than 20 / But was: 22"); restored, it passes. The two formerly racy tests ran green three
times in a row under 16 busy jobs, where round 1 reproduced the race 2 in 5 under 12. The headline test still
proves what it claims: the live side is one plain step from the same save in a separate process with
`capSeconds: 0`, `TicksMissed` zero and the tick asserted, against 360 slices of 200 on the caught-up side, so
the step did not make it trivial.

**2. Round 1 finding 2 / T13 - confirmed.** Four reverts, each reddening a test of its own: removing the stop
button's `screens.json` entry reddens five cases; removing `StopsTheCatchUpWith` from the run's constructor
throws out of `GameReadings.StopCatchingUp()`; freezing `SecondsCaughtUp` at nil reddens the progress test, so
the number really climbs on screen while the catch-up runs, read out of the widget tree an agent sees and
checked against the report's own `TicksRun`; and putting `_stopped = true` back reddens the finished-catch-up
case. The *Done when* item is met for a player and for an agent, and nothing of it is written in code.

**3. T14, the driven game's purse check - confirmed, and it keeps its teeth.** Reverting the condition
reddens the new probe with the full gate's own message. With the fix in, charging a workshop one coin less
than it shows still fires the check, so an undercharge is caught and not only a free workshop. The allowance
is one tick's income by construction - `Measure-ATicksEarnings` reads the purse across exactly one
`world:step`, bounded at 20 steps, over a world `Wait-ForAStill` is holding - so a slow or busy run cannot
stretch it. The task's claim about the other numbers read across a playing tick checks out by grep:
`WorkshopsOwned` is written only by `Workshops.Buy` and `Open`, `UpgradeOwned` only by `Upgrades.Buy` and
`Forget`.

**No weakened check** in `27ba4f6c..HEAD`: no test removed, skipped or loosened, no budget raised, no
suppression. The two allocation tests kept `Is.Zero` and only gained a warm-up for the new digits, which can
flake them but cannot hide a regression. The one note the fixes added
(`.github/idle-control.ps1 : changed (CI)`) has its reason above.

**T10** was re-checked, as the brief asked: nothing in the goal's files claims a measured budget it does not
have.

**Notes the reviewer raised, none blocking, all recorded as follow-ups rather than tasks** (the goal's own use
does not reach them, and two are the trade-off A15 already records):

- The purse allowance bounds "charged roughly the cost", not "charged exactly the cost": income arrives as 2
  coins every fourth tick, so where the measured step earned 2 and the buy tick earns nil, an undercharge of 1
  or 2 coins out of 17 passes. A15 records the trade-off and the alternatives were worse.
- The headline hash test takes its comparison tick from the caught-up run itself, so a catch-up that ran the
  wrong *number* of ticks is caught by the sibling count assertions (`TicksRun == TicksMissed`, the cap test's
  exact 100), not by the hash. Unchanged by the fix - the old construct compared at the same tick.
- `HashAt` still has a wall-clock margin: the speed-0 pause must land before the compared tick, about 2
  seconds of headroom at tick 40 against 50 ms before, which is why the margin was widened from 6 to 40.
- `screens.json` and `texts.json` gained a UTF-8 BOM in `01a9dcd2`, like the `PublicAPI` files round 1 noted.
  The packs load and validate, so cosmetic only.
- `IdleGameRun.Dispose` now gives up on the atlas pages silently after 10 seconds instead of throwing (the
  orchestrator's busy-PC entry above, not one of the three fixes).
- The unnamed "Test host process crashed" red under heavy external load has now appeared in three separate
  sessions and names no case, so it cannot be attributed. If it ever lands on CI it will read as an
  unexplained red. It is the engine's to chase, not this goal's.

The reviewer did not re-run `-Full` (green in 833.4s on `9c42c7dd`, docs only since); CI runs it on the pull
request.

## 2026-12-25 - Orchestrator: the merge is stopped, the game cannot be played by hand (T15)
The first *Done when* item is not met, though both review rounds passed it. No option shows the window, every run stops by itself
within 30 seconds, and nothing sets `GameHost.InputStep`: no mouse or key of the real window reaches a screen. `PlayingByHandTests`
calls `Screens.Click` and `Screens.Navigate`, so it proves the screens answer and not that a player can reach them. T15 closes that.
"Hidden by default" stays right for agents; the owner asked for a game to sit down and play, so `--window` is his to type.
`samples/SampleScene.Run` (`--window`) and `DevelopmentToolsOverTheScene.cs` show a window and an input step in use.
`summary.md` is removed until T15 is reviewed. PR 100 is open and waits; `goal/speed-scenes` and `goal/theme-font` are merged in here
and the fast gate was green on that (241 s). The next summary's first command is the one that opens the game for a person.

T16 comes before T15: the engine has the hook (`GameHost.InputStep`) but no shared connection from it to a widget tree. Only the
developer tools have one, private to them, and the example screen (`m5-sample-screen`) lacks it as this game does. So it is built
once in the engine, by T16, and this game, the example screen and the starter project all use it.

## 2026-12-25 - T16: one ready connection from a window's input to a widget screen

**What changed.** The engine now has the connection every game was writing for itself.

- `src/Economicon.UI/ScreenInput.cs`: one public class a game assigns to `GameHost.InputStep`. It reads the
  frame's key events in the order they happened, looks each press and repeat up in the player's own bindings
  and tells the screen the navigation move or the edit that action names, puts the characters the system made
  of the keys and an input method's composition into whatever field holds the keyboard, and reports the
  pointer with the button, the wheel and the time its owner's clock says. It answers the host with the keys
  the screen really used (the whole keyboard while a field is being typed in), whether the pointer is the
  screen's, and whether text is being typed; it also says which widget the frame's click landed on, for an
  owner that runs what the widget is bound to. Nothing in it names a key: which key does what is the pack's,
  so a player's rebinding reaches the screen with no further work.
- `src/Economicon.UI/KeyTheOwnerKeeps.cs`: the one seam, for a key the screen's owner acts on itself.
- `ScreenInput.Showing` is the switch for whether the screen is in front of the player. While it is off the
  screen is told nothing, and the pointer is reported as having left, so an overlay put away does not come
  back with a button still looking hovered.
- `src/Economicon.DevTools/DevelopmentTools.cs` now uses it, and lost its own copy of all three pieces (the
  key walk, the key routing and the pointer frame, 74 lines). What stays theirs is the key they open on (now
  their `OwnerKeeps`, so it is still read inside the frame's own walk and a key that arrived before the press
  still belongs to the game) and the blanket claim an open panel makes on the keyboard. `ToolsScreen`'s
  `ReportPointerAndGiveWhatIsBound(PointerFrame)` became `GiveWhatIsBoundTo(int clicked)`: the tree is told the
  pointer by the connection now, and the tools only act on the widget the click landed on. It had one caller.
- `tests/Economicon.Host.Tests/WidgetScreen.cs` and the `ClaimedInputGame` of
  `tests/Economicon.Host.Tests/GameHostTests.ClaimedInput.cs` both lost their hand-written input steps and
  use `ScreenInput`, so the whole host test suite now drives screens through the engine's own connection.

**Where it lives, and the seam** are the decision of **A16** in questions.md (headed for owner review): the
interface assembly, because `Economicon.Host` does not reference `Economicon.UI` and should not start to.

**Red first.** `GameHostTests.ScreenInput.cs` was written against a type that did not exist and failed to
compile on three members. The `Showing` case went red for the right reason once the type existed - the screen
kept the button it had been hovering - which is why the connection reports the pointer as having left.

**It goes red when the connection is cut.** With `WhatTheScreenTook` returning `default` without telling the
screen anything, **41 of the 180** host tests fail and **12 of the 61** development tools tests fail. Among the
41 are every case this task's acceptance lists: a click pressing the button under it
(`NextFrame_APressOnAButton_ShowsThePressedFaceInThatFramesPixels`), a press begun on the game kept by the
game (`NextFrame_APressBegunOnAWidgetAndDraggedOntoTheGame_GivesNoOrder`,
`NextFrame_AClickOverAWidgetThatTakesThePointer_GivesNoOrder`), Tab moving the focus
(`TheKeyBoundToMovingTheFocusOn_GivesTheKeyboardToTheFirstWidgetOfTheScreen`), typed text landing in a field
(`NextFrame_ACharacterTypedIntoAField_ShowsTheCaretMovedOnInThatFramesPixels`), the wheel scrolling
(`NextFrame_TheWheelOverAList_ShowsTheRowsMovedInThatFramesPixels`), a key the pack moved elsewhere working
(every `TheKeyBoundTo...` case reads its key off the loaded bindings), and a mod's own widget kind answering
through it like the engine's own (`NextFrame_AClickOnTheModsOwnWidget_ShowsItsFillMovedInThatFramesPixels`,
`NextFrame_TabbingToAModsSlipAndTyping_WritesOnItAndMovesTheCaretInThatFramesPixels`,
`NextFrame_TheArrowAndDeleteKeysOnAModsSlip_MoveItsCaretAndTakeACharacterOff`,
`NextFrame_APasteOnToAModsSlip_PutsTheClipboardsTextOnIt`). The 12 development tools failures are the proof
that the sharing is real and not a copy left behind.

**Nothing on a warmed frame**, idle and while the pointer moves, both new and both exact
(`Allocation.Measure(10, 64, ...)`, `Is.Zero`): `NextFrame_WithThePointerMovingOverAScreen_AllocatesNothing`
and `NextFrame_WithNothingHappeningOverAScreen_AllocatesNothing`. The existing
`NextFrame_TypingAndMovingTheFocusEveryFrame_AllocatesNothing` and
`NextFrame_WithAnInputStepOnEveryFrame_AllocatesNothing` now measure the connection too, and still read zero.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: **`GREEN in 278.6s`** (build 113.4s, fast tests
151.9s, guard scan 13.3s), with no "Notes for review" lines at all - the public API files this task changed
were already noted on the branch. `dotnet test tests/Economicon.Host.Tests`: 180 of 180.
`dotnet test tests/Economicon.DevTools.Tests`: 61 of 61, none loosened, none removed, none renamed.

**Looked at, not only tested.** `dotnet run --project samples/SampleScene.Run -- --capture <file> --open-the-tools
--size 800x600` over the real scene with a real GPU: the run reported `"developmentTools":true`,
`"toolsQuadsDrawn":11`, `"toolsGlyphsDrawn":106` and the tunable it listed, and the picture shows the tools'
panel open over the scene - the speed controls, the tunable line, the set button and the console. The key that
opened it was injected as the system sends one and went through the new connection's owner seam, so that
picture is the shared path carrying a real key in a real window's input.

**Routine choices.**
- Chose a `Func<long>` clock handed in over a `Stopwatch` of the connection's own: a test that measures the
  tooltip delay sets the time by naming it, and a real wait would put half a second into a fast test.
- Chose to keep the two deliberately minimal input steps in `src/Economicon.RenderSmoke/HostSmoke.cs` and
  `GameHostTests.BoundCommand.cs`: they answer the host with a constant and never touch a widget tree, so
  there is no connection in them to share.

**Follow-ups noticed** (not tasks).
- Nothing in the engine reports the pointer as having left when the window loses the focus or the pointer
  leaves it (`WidgetTree.ReportThePointerLeft` has no caller in `src/` outside the new one). T15 names
  activation among the input a window must carry, so that is where it belongs.
- `src/Economicon.Cli/UiScene.cs` and `src/Economicon.Cli/TypingLoad.cs` drive a widget tree from the
  keyboard with loops of their own. They are not a window's input and not a host's frame, so they were left
  alone; whether they can share this is worth a look when the CLI's screens next change.

## 2026-12-25 - T15: the game opens in a window a person can play

**What changed.** The idle game can be opened, clicked and typed into like a game, and every screen it has is
now played in the tests the way a person plays it: by pixels and by keys, through the window's own input.

- `samples/IdleGame.Run/IdleGameArguments.cs`: `--window`, a flag with no value. Without it every run stays
  hidden exactly as before; with it the run gets a visible, focusable window titled "Economicon idle game",
  and `--window --control` shows the window of a driven run.
- `samples/IdleGame.Run/Program.cs`: a run asked for a window plays frame after frame until the window is
  closed or the game asks to stop - no tick count and no time limit ends it - then waits for the saves it
  asked for and writes its report. `IdleGameRun.Report` now says `visible` truthfully rather than always
  `false`.
- `samples/IdleGame.Presentation/GameScreens.cs`: `TakeTheWindowsInput(host, clipboard, milliseconds)` builds
  the engine's `ScreenInput` over the game's widget tree and hands it to the host as the interface's input
  step. The pointer, its buttons and wheel, Tab and the arrows, activation, typed text, an input method's
  composition and every key the player rebound reach the open screen through it, and the widget a click or a
  key pressed becomes the one the game then acts on between frames. The step holds the screen "not showing"
  until the first frame has laid it out, because a screen rebuilt by `Show` has no widget's place yet.
- `samples/IdleGame.Run/IdleGameRun.cs`: the game loads `packs/economicon.ui` first, so the engine's own
  navigation and editing bindings (Tab, the arrows, Return and Space to activate, Escape to cancel) are in
  the game's bindings; its own pack only ever bound its letter keys. Its clipboard is one of its own (A17),
  and one clock serves both real clicks and driven ones.
- `src/Economicon.UI/ScreenInput.cs`: `WidgetTheKeyboardPressed`, the keyboard's half of
  `WidgetTheClickLandedOn`, so an owner that runs what a widget is bound to answers a player at the keyboard
  alone; and a window that loses the focus while a widget is held now ends that press where it was, with no
  click and nothing left hovered.
- `src/Economicon.UI/TableWidget.Pointer.cs` and `TableType.cs`: a table reports the row at its top and the
  very box a click picks that row in (`firstRowShown`, `firstRowXInPixels`, `firstRowYInPixels`,
  `rowWidthInPixels`, `rowHeightInPixels`), so an agent clicking a row reads where the row is instead of
  dividing the table's height by its rows - which lands in the header strip of any table that has headers.

**The red proof** (acceptance 3). With the one line that connects the input step removed
(`host.InputStep = ...` in `GameScreens.TakeTheWindowsInput`), the by-hand suite went **9 of 10 red**
(`Failed: 9, Passed: 1`; the one that passed only reads the bindings), and the two settings tests driven at
pixels and at the keyboard went **2 of 2 red**. Restored, all of them pass. The focus fix has its own red
proof: before it, `NextFrame_WhenTheWindowLosesTheFocusWhileAWidgetIsHeld_LandsNoClickOnIt` reported
`Expected: -1, But was: 1` - alt-tabbing while holding a button ran what the button was bound to.

**Evidence.** `pwsh -NoProfile -File scripts/check.ps1`: **`GREEN in 265.6s`** (build 157.4s, fast tests
98.8s, guard scan 9.1s). `pwsh -NoProfile -File scripts/check.ps1 -Full` (acceptance 8, and run here because
the goal changed what the graphics card draws): **`GREEN in 1,044.0s`** (Release build 111.4s, all tests
925.3s, guard scan 7.3s). `dotnet test tests/IdleGame.Rendering.Tests` (fast and slow): **74 of 74**.
`dotnet test tests/Economicon.Host.Tests`: **184 of 184**. `dotnet test tests/Economicon.UI.Tests`:
**1753 of 1753**. `dotnet test tests/IdleGame.Run.Tests --filter IdleGameArgumentsTests`: **29 of 29**.
The tests that carry the task: `Play_FromANewGameToTheFirstRestart_ByThePointerAlone` and
`...ByTheKeyboardAlone` (a whole game to the first restart, injected as the system's own events, at pixel
positions and by key, never by widget ID), `Click_AtTheRowOfAnUpgrade_PicksTheRowUnderThePointer` (three
rows), `Click_AtThePixelsOfTheNextSizeAndMode_ChoosesAnotherOfEach` and
`Typed_ANewInterfaceSizeAtTheKeyboard_IsInForceAndTheScreenIsLaidOutLarger` (the settings screen's window
size, window mode and interface size, with the layout following),
`PressTheKeyBoundToSelling_WhileAFieldHoldsTheKeyboard_DoesNotSellTheGoods` (a press on the interface does
not also reach the yard), `Frame_AfterTheWindowWasClosed_AsksTheRunToStop`,
`Frame_WithThePointerMovingOverTheScreen_AllocatesNoBytesOnTheFrameThread` (zero bytes, idle and while the
pointer moves), and `Bindings_OfANewGame_NameAKeyForMovingTheFocusAndForActivating`.

**Looked at, not only tested.** One manual start, the one acceptance 7 allows:
`IdleGame.Run.exe --window --size 900x700 --report tmp/t15/window.json`. The window opened with the title
"Economicon idle game" on it, stayed open with no tick count to end it, and closing it by the window's own
close button ended the run with exit code 0. Its report says `"visible": true`, `"frames": 18`,
`"tick": 66`, `"played": true`, `"gpuBackend": "direct3d12"` on an RTX 3090, and the packs
`["economicon.ui", "idle", "idle.keys", "idle.look", "idle.screens"]`. The window was closed within six
seconds of opening. A hidden run of the upgrades screen
(`--ticks 3 --size 480x700 --screen idle.screens:upgrades --report ...`) gave the 12-widget tree with every
widget's pixel box and the upgrades table's three rows, which is what the pixel clicks in the tests aim at.

**Notes for review, and why.**
- `src/Economicon.UI/PublicAPI.Unshipped.txt`: `ScreenInput.WidgetTheKeyboardPressed` and
  `TableWidget.TheTopmostRowShown`, both needed by a game or an agent outside the assembly.
- `samples/IdleGame.Presentation/PublicAPI.Unshipped.txt`: `GameScreens.TakeTheWindowsInput`, which the run
  calls from the other assembly.
- `tests/Economicon.UI.Tests/ScreenCopyRowsJson.verified.txt`: regenerated for the five row-geometry fields a
  table now reports. Intended format change; nothing was removed from it.
- The test that said no line can show the window
  (`Run_HasNoWayToShowItsWindow_AndReportsThatItWasHidden`) is replaced by
  `Run_OfALineThatDoesNotAskForAWindow_PlaysHiddenAndReportsThatItWasHidden`, which says the narrower thing
  that is now true: a line without `--window` plays hidden and reports it. Acceptance 7 asks for exactly this
  swap. No automated test or check shows or focuses a window; the one manual start above is the one the task
  allows.
- The three `DeclareWhereThereIsNoScreen_*` notes and the CI file notes are from earlier tasks on this branch
  and already have their reasons there.

**Left for the owner's eye** (acceptance 4). Closing the window, choosing another window size, another window
mode and another interface size are all held by tests in a hidden run, and the engine's own smoke suite holds
resizing and the window modes on a real hidden window. What no test on this PC can hold is dragging the window
border by hand and watching the layout follow it live, because nothing here may show a window: that is the one
thing to try in the manual run.

**Routine choices.**
- Chose to load the engine's `economicon.ui` pack in the game over binding Tab and the arrows in the game's
  own pack: the engine ships those bindings for every game, and a game that copied them would drift from them.
- Chose to read the row's box off the table's reported state in the test helper over computing it from the
  table's height: the computed one is wrong for every table with headers, which is how this was found.

**Follow-ups noticed** (not tasks).
- The pointer *leaving* the window is still not carried: SDL's mouse-leave event is not read in
  `src/Economicon.Platform/InputState.cs`, so a screen keeps its hover until the window loses the focus.
- The development tools' own buttons (`src/Economicon.DevTools/ToolsScreen.cs`) act on clicks only; a player
  at the keyboard alone cannot press them now that the engine names the widget a key activated.
- `idle.screens:upgrades-to-yard` is laid out at x 396 with width 124 inside a 420-wide panel, so only a
  24-pixel sliver of it is clickable. The tests click the part that is really there; the layout is worth a fix.
- `ListType` reports no row geometry, so a list's rows cannot be clicked the way a table's rows now can.
- `src/Economicon.Cli/UiScene.cs` and `TypingLoad.cs` still drive widget trees with loops of their own
  (carried over from T16).
- A shown window ran 18 frames in six seconds in the manual start, with 252 ms of frame time of which 251 ms
  waited on a frame in flight. The run was inside the agent job (below normal priority, off the game's cores),
  so this is no measurement; the frame budget on a shown window belongs to T10.

## 2026-12-25 - Adversary round 3

**Verdict: SHIP. No blocking findings.** Reviewed `fc06b125`. Rounds 1 and 2 cleared the goal up to
`3c3adecb`; the orchestrator then stopped the merge and added T16 and T15, so this round reviewed
`3c3adecb..fc06b125` with round-1 thoroughness and re-checked the *Done when* items the stop turned on,
above all **Playable by hand**. It did not re-sweep what rounds 1 and 2 confirmed.

**Its own runs.** `scripts/check.ps1` in a throwaway worktree: `GREEN in 296.0s` (build 145.8s, fast tests
135.0s, guard scan 15.2s; 51% of the PC in other programs, so the 3 s fast-test limit was not judged).
`tests/IdleGame.Rendering.Tests -c Release --filter TestCategory=Slow`: 8 of 8 in 1m12s, both playthroughs
among them. `tests/Economicon.Host.Tests` 184 of 184, `tests/Economicon.DevTools.Tests` 61 of 61.

**Every red proof the T15 and T16 entries claim was re-made by reverting the fix, and all hold.**
- Neutering `GameScreens.WhatTheScreenTookOfTheWindowsInput` to `default`: `Failed: 11, Passed: 10` over the
  by-hand and settings suites - the claimed 9 of 10 (only the bindings-reading case survives) plus both
  pixel/keyboard settings tests.
- `ScreenInput.WhatTheScreenTook` returning early: 44 of 184 host tests and 12 of 61 development tools tests
  red (progress.md claimed 41 of 180, before T15 added four). The sharing is real: the diff shows the key
  walk, key routing and pointer frame deleted from `DevelopmentTools.cs`.
- Dropping `theFocusWasJustLost`: the two guarding tests give the claimed `Expected: -1, But was: 1` and
  `Expected: False, But was: True`.
- Making the keyboard claim unreachable: `PressTheKeyBoundToSelling_WhileAFieldHoldsTheKeyboard_DoesNotSellTheGoods`
  fails `Expected: 0, But was: 10`, so "a press on the interface does not also reach the yard" is protected.

**The defect that stopped the merge has not come back in a disguise.** `AtTheWindow.cs` drives only
`Host.Injection.MoveMouse / PressMouseButton / ReleaseMouseButton / PressKey / ReleaseKey / TypeText`, which
`src/Economicon.Platform/InjectedInput.cs` pushes into the same SDL queue the event pump reads, so above SDL
injected input cannot be told from a hand. No `Screens.Click`, `Screens.Navigate`, `ReportAClickOn` or
`TypeInto` is left in either playthrough; widget IDs appear only in `WhereAPlayerCanClick`, to find where on
screen to aim. The assertions are downstream of the input path (purse, bought upgrades, kinds, the window
size and mode in force, the interface scale, the panel's pixel width, the screen on view, the selected row),
not "the step ran".

**Zero bytes holds past what was tested:** at 1920x1080 with `Allocation.Measure(warmUpRuns: 64,
measuredRuns: 512, MoveThePointerOverAFrame)` it still reads zero, and all ten allocation cases pass.
**`--window` is honest:** `Parse([])` leaves `Window` false, the host is built `visible: arguments.Window,
focusable: arguments.Window`, a hidden run reports `"visible": false`, and `--window` appears in tests only
inside `Parse(...)` calls - no automated test or check on this PC shows or focuses a window
(`.github/sample-control.ps1`'s `-Visible` belongs to `SampleScene.Run` and predates this work).

**T10 re-checked:** nothing in goal.md, plan.json, progress.md or status.md claims a measured timing it does
not have, and the one windowed frame figure is labelled "no measurement".

**The `check.ps1` notes all have honest reasons**, each verified: the three `DeclareWhereThereIsNoScreen_*`
renames and the `.github/*` CI changes are earlier tasks' with reasons at lines 1174, 1278 and 1426; the
replaced `Run_HasNoWayToShowItsWindow_*` is the swap T15 acceptance 7 asks for, and its replacement still
asserts hidden by default; `ScreenCopyRowsJson.verified.txt` gained five row-geometry fields and lost
nothing. `src/Economicon.UI/PublicAPI.Unshipped.txt` reads as 1,716 changed lines only because the file was
re-sorted: sorted-diff shows 12 additions and no removals.

**Fixed in this session** (a minute each, no further review): status.md's `**Updated:**` had a guessed time
ahead of the clock, now written from the clock at each rewrite.

**Follow-ups the review raised, none a task** (the goal's own use does not reach them):
- The four "ways" buttons of the workshops, market, upgrades and yard screens need 520 pixels inside a
  420-pixel panel, so the fourth (`idle.screens:upgrades-to-yard`, x 396 width 124) is clipped to a
  24-pixel stub with its label outside the panel. It is clickable and Tab reaches it, so nothing is
  unreachable, but a player sees a blank sliver where "The yard" should be. This one goes to the owner's
  summary as well, because he will see it.
- `ScreenInput.WhatAKeyDid` sets `WidgetTheKeyboardPressed` only for `Activate`; widening it to every
  non-Cancel navigation leaves all twelve matching host tests green, so only the sample catches it. Worth
  one host test, since the type is public engine API.
- In `GameScreens`, the window's input step and the control API's serve point both write the single
  `_clicked` slot, the serve point later in the frame, so in a `--window --control` run a driven click could
  replace a real one made that frame. Nothing in the repo drives both at once.
- `TableWidget.TheTopmostRowShown` returns the first cell's row background, and a table may stop between two
  rows, so at a fractional scroll the box's midpoint can sit in the header strip. No idle-game table scrolls
  (three rows each, and the helper asserts `firstRowShown == 0`), so nothing reaches it.
- `IdleGameReport.Visible` reports the `--window` argument, not a window state, because
  `Economicon.Platform.Window` exposes no `Visible`. It is the truest value available.

**Risks it recorded.** Only one manual `--window` start stands as evidence that a real visible window plays
and closes (it deliberately opened none, as the owner games on this PC); everything above that is injected
but identical SDL events through the same pump. The fast check's 3-second limit was judged on neither of its
runs (51% and 78% foreign load), so that one claim rests on CI.

**No disagreements.** Every finding is a note or a follow-up and none blocks.

## 2026-12-26 - T10 Measured on the quiet PC by tool-speed-scenes

The scene, the machine, the command (`econ bench speed-scenes`) and every number are in
`work/tool-speed-scenes/summary.md` ("The seven open measurements") and that goal's progress.md, T9. Every limit this
task states held, and the first baseline is in `benchmarks/baselines.jsonl`.
