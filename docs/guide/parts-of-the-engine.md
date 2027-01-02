# Parts of the engine

The engine is not one library but a set of them, and your game references only the ones it needs: a headless
game references three, the game the starter writes six, and nothing forces the rest on you.

This page is the map. Each row is one part: what it is for, where the engine's own idle game uses it, and the
command that shows you that part working without a window. It is not a step in building your first game -
[start there](1-your-first-game.md) - but it is the page to come back to when you are about to add something
and are not sure which part of the engine already does it.

Every part of the map declares its public surface, so nothing can change under you without the engine's own
build saying so. A part with no row here does not exist, and a part the engine has cannot be left out: a test
holds this page to the projects (`EngineMapTests`).

## The simulation

Same result on every machine, every time. No clocks, no floating point in state, no window - these parts run
headless and are the half a multiplayer game must keep identical on every peer.

| Part | What it is for | Where the idle game uses it | What shows it |
|------|----------------|-----------------------------|---------------|
| `Mercator.Core` | Worlds, entity tables, stores, namespaced ids, fixed-point numbers and the job scheduler: what every other part is built on. | Everywhere. Every file of `samples/IdleGame` names it. | `econ info` says which engine a binary is and what it would run on. |
| `Mercator.Content` | Packs, the defs in them, the order they load in, patching and removing, and the fingerprint a save carries so it knows what it needs. | `samples/IdleGame/pack` is the game's own content, loaded by `samples/IdleGame.Run/GameContent.cs`. | `econ content validate samples/IdleGame/pack` loads a pack and says what it found. |
| `Mercator.Sim` | The tick loop, systems, commands, rules, publications and the module API your game logic is written against. | `samples/IdleGame` registers every store, system and command through it. | `econ run scenarios/core-load.json` plays a world and leaves its report. |
| `Mercator.Persistence` | Saving and loading a world, snapshots, and the bytes state is written as. | `samples/IdleGame.Run/SavedGames.cs` writes and reads the game's save slots. | `econ inspect` says what a snapshot holds; `econ diff` says how two differ. |
| `Mercator.Session` | One world being played: the players, the order commands arrive in, and recording a run so it can be replayed. | `samples/IdleGame.Run/IdleGameRun.cs` plays the world through a one-player session. | `econ replay` plays a recording back and holds it to the hashes it was recorded with. |
| `Mercator.Net` | The control channel an agent or a tool drives a world through, and the peers of a lockstep game. | `samples/IdleGame.Run/IdleGameRun.cs` reaches it for its one-player session. | `econ serve` holds a world for clients; `econ call` asks it to do one thing. |
| `Mercator.Authority` | Simulation that may use floating point - land, climate, generation - and holds on the machine and build that ran it rather than on every peer. | It does not. The idle game is lockstep only. | `econ run scenarios/single-machine/decimal-load.json` runs the engine's own float-heavy load. |
| `Mercator.FloatMath` | Decimal maths whose every function gives the same bits on every machine, for the parts above that are allowed floating point. | It does not. Its numbers are counts and fixed-point. | `econ bench engine` measures it among the engine's own loads. |

## What a player sees

The window, the drawing and the sound. None of it takes part in a simulation, and a headless game references
none of it.

| Part | What it is for | Where the idle game uses it | What shows it |
|------|----------------|-----------------------------|---------------|
| `Mercator.Platform` | The window, the keyboard and mouse, fonts and images, and the player's own settings. | `samples/IdleGame.Presentation/GameReadings.Settings.cs` declares the game's settings through it. | `econ settings list` lists every setting a binary declares, without opening a window. |
| `Mercator.Render` | The graphics card: sprites, textures, text and the pictures a frame is made of. | `samples/IdleGame.Presentation/WorkshopsView.cs` draws the game's rows through it. | `econ bench presentation` measures every drawn scene and reports its frames. |
| `Mercator.UI` | Screens as data: widgets, layout, themes, and the tree an agent reads a screen back as. | `samples/IdleGame.Presentation/GameScreens.cs` declares the game's screens. | `econ call ui:tree` reads a running screen back as a widget tree. |
| `Mercator.Audio` | The mixer: the sounds and music a pack holds, the buses they play on, and what is playing now. | It does not. The idle game is silent. | `econ audio packs/mercator.audio` says what is playing, with no device opened. |
| `Mercator.Host` | The program that runs a game: the frame loop, the simulation thread beside it, and the crash guard around both. | `samples/IdleGame.Presentation/GameReadings.cs` publishes to the host what a frame reads. | `econ bench presentation` reports the frame's own zones and its worst frame. |
| `Mercator.Mods` | The mod loader, and the contract between a game and the code and screens a content pack carries. | `samples/IdleGame.Run/GameContent.cs` loads the game's own pack through the path a mod takes. | `econ content code <pack>...` lists the code the packs in a set carry. |

## Building and debugging

Parts you reach for while the game is being built, and leave out of what a player installs.

| Part | What it is for | Where the idle game uses it | What shows it |
|------|----------------|-----------------------------|---------------|
| `Mercator.Reports` | What a crash leaves behind: the chain of errors, the run's log, and which mod raised it. | Through the host, which installs the crash guard around every run of the game. | `econ report list` lists the reports on this machine; `econ report read` reads one whole. |
| `Mercator.Moments` | A player pressing one key to send you a picture, a save and a note from the moment play went wrong. | It does not. A game's program hands this to its host; the idle game does not. | `econ report read` reads a moment report the same way it reads a crash. |
| `Mercator.DevTools` | The console, the tunables panel and the time controls, drawn over a game in a development build and left out of a release one. | It does not. `samples/SampleScene.Run` is the sample that adds them. | `econ content validate packs/mercator.devtools` loads the pack their screens live in. |
| `Mercator.HotReload` | Watching a pack's files and loading the change into a running world, so content can be edited while the game plays. | It does not. It is the run program's to install, and the idle game does not. | `econ call world:reloads` lists what a served run has reloaded and what became of each. |
| `Mercator.Testing` | What a test needs and a game does not: measuring what a tick allocates, golden files, and holding the culture still. | `tests/IdleGame.Tests/WorkshopAllocationTests.cs` measures what a tick of the game allocates. | `econ bench engine` judges the same per-tick allocation this measures in a test. |

## What the starter references

The game [the starter](1-your-first-game.md) writes references seven of them: `Mercator.Core`,
`Mercator.Content` and `Mercator.Sim` for the simulation, `Mercator.Host`, `Mercator.Render` and
`Mercator.UI` for the screen, and `Mercator.Testing` in its test project. A test holds this list to what the
starter's own project files reference, so it cannot drift from the game you get.

## The ones a game adds later

Add a part when you want what it does; a reference you do not use costs nothing but is one more thing to read.
Three of them are never the game's own: `Mercator.Testing` stays in your test projects,
`Mercator.DevTools` to a development build, and `Mercator.Authority` only to a game with land or weather
to generate.

Next: [your first game](1-your-first-game.md), [recording video](recording-video.md) of it, or [updating the engine](updating-the-engine.md).
