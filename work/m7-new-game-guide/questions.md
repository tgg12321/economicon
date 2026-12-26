# Questions for the owner

Nothing is parked: no task is blocked.

## A1 (T1, 2026-12-25): Owner review: the starter uses the engine folder beside it

**Question:** How does a game created by the starter reach the engine: a project reference to the engine
checkout beside it (as `../tradegame-game` does today), or the mod kit's packages?

**Options:**
- *The engine checkout beside it.* What `../tradegame-game` already does and what the engine's own tests
  already cover: `Directory.Build.props` finds the engine by walking up for a folder named `economicon` and
  imports `quality/Economicon.props`; `Directory.Packages.props` imports `quality/Packages.props`;
  `engine-version.txt` pins the commit; CI checks both out side by side. `GameOutsideTheSolutionTests` and
  `FixtureGame` in `tests/Economicon.Quality.Tests` prove this shape builds in Release with an optimised
  engine beside the game, including the `EngineRoot` traps (trailing slash, global property versus ambient
  environment variable) already solved there.
- *The mod kit's packages.* `src/Economicon.ModSdk/Economicon.ModSdk.csproj` is build-only
  (`IncludeBuildOutput=false`) and references `Economicon.Sim` with `ExcludeAssets="runtime"`, deliberately,
  so nothing of the engine is ever copied beside a mod. It therefore carries Sim, Content and Core as
  reference assemblies only, and no Host, Render, UI, Platform, Audio or Persistence at all, and no SDL
  natives. A game is a program that must ship the engine beside it, so this package cannot give a game what
  it needs; and goal.md puts publishing packages out of scope, so there is no published engine package to
  reference instead.

**Chosen:** The engine checkout beside the game. It is what goal.md's *Decisions already made* names as the
default, the mod kit demonstrably cannot carry a game's run-time engine, and the engine's own slow tests
already hold that shape to a Release build.

**To change it later:** the starter's build props, package props and pinned-version file, the created repo's
CI workflow, and the engine-update page. Nothing in the game's own code or content changes, because the
reference is a build-time matter only.

## A2 (T2, 2026-12-26): Owner review: a new game comes as two projects, and its content carries its code

**Question:** How is a created game laid out, and how does an engine tool read the game's own content?

**Options:**
- *Two projects, and the game's pack carries the game's simulation assembly.* `src/Game` is the simulation
  (lockstep tier: the determinism bans hold it, so no clock, no floating point in state, no printing) and
  `src/Game.Run` is the host that loads content, builds the world and prints. The pack declares the
  simulation assembly, so `econ content validate`, `econ content def` and `econ run` load the game's module
  out of the pack and read its content without the game. This is what `samples/IdleGame` and
  `samples/IdleGame.Run` do, and the moddability rule applied to the base game.
- *One project.* What T1 wrote. A single Exe cannot be a lockstep simulation assembly and print at the same
  time, so the module would sit outside the tier that checks it.
- *The game references the engine's command-line tool to read its own content.* The engine's tool references
  the sample idle game and the sample scene, so a created game would ship the engine's sample game inside it.

**Chosen:** the first. Measured on the way: before the change, the shipped engine tool reported every def
file of a created game as content of a type nobody registered.

**To change it later:** the starter's project files, its manifest and build targets, and the one line that
hands the engine tool's own module list to the content verb. A game already created would keep working:
nothing of its run-time behaviour depends on the pack carrying the code.

## A3 (T3, 2026-12-26): Owner review: the new game's screen is one file in the game's own pack

**Question:** Where does a created game's screen live, and what draws it: the game's own content pack with
the rest of its content, or a pack of its own as the sample idle game keeps its screens?

**Options:**
- *One pack, and the program registers what a screen file is.* The screen, its look and its wording are three
  files beside the game's def files in `src/Game/pack/defs`, and `src/Game.Run` carries a second module whose
  only job is to say what fields a screen, a widget, a view, a theme, a style, a language and a wording have.
  Everything that loads the game's content - the program, its own tests, `econ content validate` - goes
  through `GameWorld`, which registers both modules, so one pack is read by all of them. This is what the
  goal asks for ("one screen, one module and one pack").
- *A pack of its own, as `samples/IdleGameScreens` is.* The sample keeps its screens apart because a load
  that runs the simulation alone registers no screen def type, and such a load would report every screen file
  as content of an unknown type. A created game has no simulation-only load: the one host it ships registers
  both.
- *The screen built in code.* Nothing a mod could restyle, reword or rearrange, which the moddability rule
  refuses.

**Chosen:** the first. Measured on the way: the created game's pack, with the three screen files in it and
the screen module registered, passes `econ content validate` with its defs checked, and the drawn frame holds
the five widgets the layout declares under the IDs it gave them.

**To change it later:** the starter's pack folder and manifest, the def-type module and the one line of
`GameWorld` that registers it. A game already created would keep working; its screen files would move folder.

## A4 (T3, 2026-12-26): The game's own window and picture are one program, told apart by one line

**Question:** How does a created game draw its screen without a window, so a test and an agent can see it?

**Options:**
- *The same run, with no window title.* `GameRun.Open(..., inAWindow)` hands the host a window title or
  nothing; with nothing the engine draws to an offscreen target. `--picture <file>` then draws frames until
  the world has published and every glyph has reached the GPU, writes that frame as a PNG and prints the
  whole widget tree beside the world's numbers. One composition serves both, so what a picture shows is what
  a window shows.
- *A screenshot through the control API, as the sample idle game takes one.* It needs the session, the
  network and the control server in a created game before it has a single screen, which is far more than the
  starter should carry.
- *No picture at all, a window only.* An agent could then never see a created game's screen, which the
  visibility rule refuses, and the goal's own test could not look at a drawn frame.

**Chosen:** the first. The created game's program owns its main thread, which is where macOS makes a graphics
device, so the engine's own slow test can draw a frame of a created game on every system CI runs.

**To change it later:** the run's options and the report record. Nothing of the game's content or simulation.
