<!-- SPDX-License-Identifier: AGPL-3.0-only -->

# The idle game

The engine's own game. Workshops make goods, the market prices them, the player buys more workshops and
upgrades, and a run can be left alone for hours and caught up when it comes back. It is small enough to read
in an afternoon and complete enough to exercise the whole engine, which is what it is for: every part of the
engine the build ships has to be reachable from a real game, and this is the game that proves it.

It is four projects and four packs:

- `samples/IdleGame` — the simulation: the stores, the systems, the commands a player sends, and the def
  types its content is read into. It references three parts of the engine and opens no window.
- `samples/IdleGame.Presentation` — what a frame reads and what the screens are built from.
- `samples/IdleGame.Run` — the program that composes the two, loads the packs, plays the world and saves it.
- `samples/IdleGame.Soak` — the program that plays a seed range for a long run with the game's own bots,
  with every invariant checked on every tick; it is what the nightly soak runs.
- `samples/IdleGame/pack`, `samples/IdleGameScreens`, `samples/IdleGameLook`, `samples/IdleGameKeys` — what
  the game plays by, its screens, their style and the keys they answer to, each a content pack of its own.

A mod of the game is more packs, loaded after the game's own through the same path the game itself is loaded
by. Nothing here knows of any: a mod is a pack like the game's, which is why the game can be read without one.

Play it with

```
dotnet run --project samples/IdleGame.Run -- --window
```

and drive it without a window with `--control <folder>`, which is how the tests and the engine's own tools
play it.

## The parts of the engine it uses

One row per part of the engine a game can compile against - a project of `src` that declares a public API -
with the subsystem of the architecture it belongs to (design section 3) and the file of the game that uses it,
or the reason it does not.

`IdleGamePartsTests` holds this table to the engine and to the game: a part the game neither references nor
excuses here fails it, a row for a part the engine no longer has fails it, and a file named here fails it
unless it exists, names the part it is listed against, and belongs to a project of the game that reaches it.
So a row names files of the game and nothing else - a pack or a folder belongs in the prose, since every path
in a row is read as a file the part is compiled into.

| Part | Subsystem | Where the game uses it, or why it does not |
|------|-----------|--------------------------------------------|
| `Economicon.Platform` | Presentation | `samples/IdleGame.Presentation/GameReadings.Settings.cs` declares the window, the size of the interface and the game's own key bindings as settings a player sets. |
| `Economicon.Render` | Presentation | `samples/IdleGame.Presentation/WorkshopsView.cs` draws the workshop rows, their sprites and their numbers. |
| `Economicon.UI` | Presentation | `samples/IdleGame.Presentation/GameScreens.cs` declares every screen the game has as widgets. |
| `Economicon.Host` | Presentation | `samples/IdleGame.Presentation/GameReadings.cs` publishes what a frame reads, and `samples/IdleGame.Run/IdleGameRun.cs` runs the frame loop with the simulation thread beside it. |
| `Economicon.Audio` | Presentation | Not used: the game is silent. The host brings the mixer with it, but nothing of the game, its packs or its mods reaches it. |
| `Economicon.DevTools` | Presentation | Not used: the console, the tunables panel and the time controls belong to a development build, and this game's program leaves them out. |
| `Economicon.Moments` | Presentation | Not used: a game's own program decides whether a player can send a moment back, and this one does not install it. |
| `Economicon.Session` | Session | `samples/IdleGame.Run/IdleGameRun.cs` plays the world through a one-player session, and `samples/IdleGame.Run/SaveSlots.cs` asks that session for the state a slot is written from. |
| `Economicon.Net` | Network | `samples/IdleGame.Run/IdleGameRun.cs` opens the control channel a tool, a test or an agent drives the game through. |
| `Economicon.Persistence` | Persistence | `samples/IdleGame.Run/SavedGames.cs` copies the world at a tick boundary and writes the save slots away from the frame's thread. |
| `Economicon.Sim` | Simulation runtime | `samples/IdleGame/IdleModule.cs` registers every store, system and command the game has through the module API. |
| `Economicon.Authority` | Simulation runtime | Not used: the game is lockstep throughout and has no land, climate or generation to run on one machine. |
| `Economicon.Content` | Content | `samples/IdleGame/IdlePack.cs` declares the def types the game's content is read into, and `samples/IdleGame.Run/GameContent.cs` loads the packs they come from. |
| `Economicon.Mods` | Content | `samples/IdleGame.Run/GameContent.cs` loads every pack of the game through the path a mod takes, and reads the code and screens a pack carries the same way. |
| `Economicon.HotReload` | Content | Not used: watching a pack's files and loading a change into a running world is the run program's to install, and this one does not. |
| `Economicon.Core` | Foundation | `samples/IdleGame/Market.cs` prices every good in fixed-point and runs the market's own work as a job. |
| `Economicon.FloatMath` | Foundation | Not used: every number the game keeps is a count or a fixed-point value, so it never reaches decimal maths. |
| `Economicon.Reports` | Foundation | Not used by name: the host installs the crash guard around every run of the game, so the game's own files never reach it. |
| `Economicon.Testing` | Tooling | Not used by anything the game ships: measuring what a tick allocates is a test project's reference, never a game's. |

The engine's own map, [parts of the engine](../../docs/guide/parts-of-the-engine.md), is the same ground from
the other side: what each part is for and the command that shows it working.
