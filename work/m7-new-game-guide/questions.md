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

## A5 (T5, 2026-12-26): The guide's steps add a plainly named example, not game content

**Question:** The guide has to add *something* to the starter to teach a def, a store, a system and a
command. What should that something be, given the starter carries no game design and agents never make
creative decisions?

**Options:**
- *A plainly named mechanism (chosen).* A "boost" adds to how many of one thing a tick gains. The word
  describes the mechanism and nothing else: no theme, no balance, no fiction. It is to the guide what
  "first thing" is to the starter.
- *Something themed* (coins, workshops, a market). It would read better, and it would be game design nobody
  asked for, sitting in the engine's own documentation.
- *Four unrelated examples, one per page.* Each page would prove less: nothing would show a def reaching a
  store, or a command reaching a system.

**Chosen:** the first, as one thread across the three pages, so each page proves something the page before it
could not. A reader deletes all of it in a minute: it is four small files and six short additions, and the
guide says so.

**To change it later:** the three pages and the tests they write. Nothing in the starter, the engine or any
game already created.

## A6 (T6, 2026-12-26): A created game loads mods from a folder its command line names

**Question:** The guide's last page adds a mod over the created game's pack. How does a run of that game find
a mod, given the starter opens exactly one pack folder beside its binaries
(`src/Economicon.Cli/starter/GameWorld.cs.template`, `PackSet.Open([GamePack.Folder])`)?

**Options:**
- *A folder named on the command line (chosen).* `--mods <folder>` and every folder inside it is a pack. The
  run program sorts them and hands them to the world, which opens them beside its own.
- *A fixed folder beside the binaries.* No option to type, but the folder a reader drops a mod into is then
  `src/Game.Run/bin/Debug/net10.0/mods`, which is a path no guide should ask anybody to type, and which a
  rebuild may clear.
- *A folder beside the game's own source.* Same as the first but with no way to point at another one, which
  a test and a second install both want.

**Chosen:** the first. It is the one shape where the folder a reader types is the folder they can see, a test
can point at a pack of its own, and nothing depends on where the binaries ended up. The sources are sorted
with an ordinal comparison before they are opened, because the order a file system lists a folder in is not a
promise and the content a game loaded has to be the same content on every machine.

**To change it later:** three short methods of the created game's run program and one argument of its world
and its run; nothing in the engine, the starter or a mod.

## A7 (T6, 2026-12-26): Owner review: a save refuses to load into content it was not made for

**Question:** The engine's save format can carry a fingerprint of the content behind a save - every pack,
its version, the modules and a hash of the load - and `SaveContents.Content` is optional. Does the guide
teach a game that records one and checks it, or the simpler save that does not?

**Options:**
- *Record it and refuse a save that does not match (chosen).* A save made with a mod will not load into a
  game without that mod; the refusal names the pack that differs
  (`ContentFingerprint.ReasonItDiffersFrom`). The cost is about twenty lines in the created game and a
  promise players feel: install a mod, and old saves stop loading until it is installed again.
- *Leave the fingerprint out.* Ten fewer lines, and a save of modded content would load into a game without
  the mod, reading its rows into stores that mean something else. Nothing would say so.

**Chosen:** record it. A save that silently loads into other content is the kind of bug a reader would
inherit from the guide and never find; and the fingerprint is what makes the last page's claim true, that a
mod cannot change a save behind your back. The refusal happens before a byte reaches a store: the head is
read first, compared, and only then is the save loaded.

**To change it later:** one property of the created game's world, one line of its save writer and one check
in its loader. Saves already written would keep their fingerprint and simply stop being checked.
