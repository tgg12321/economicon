# 1. Your first game

One command writes a whole game on this engine: a world that ticks, content in files, a screen, tests and a
check of its own. This page takes you from an empty folder to that game running, in about five minutes. The
pages after it add a kind of content, a store and a system, and a command, one small step at a time.

Every command and code box on the eight numbered pages is run by a test on every push, so nothing there can
quietly stop working; the few boxes marked as an aside only show you what to expect. The side pages this
guide links to are held by tests of their own, which each page names; their commands are not part of that
walk. If a step does not do what it says, that is a bug in the engine, not in you.

## What you need

- The .NET 10 SDK.
- A checkout of this engine, with room beside it for your game. The game sits *beside* the engine, never
  inside it:

```text aside
source/repos/
  economicon/     <- this engine
  my-game/        <- the game you are about to make
```

  Your game finds the engine by walking up for a folder called `economicon`. Nothing else connects them, and
  nothing of yours goes in the engine's folder.

- The engine's own tool, `econ`. Build it once:

```text aside
dotnet build economicon/src/Economicon.Cli
```

  Wherever this guide says `econ`, run
  `dotnet economicon/src/Economicon.Cli/bin/Debug/net10.0/econ.dll` - or put that on your path as `econ` and
  save yourself the typing.

## Make it

From the folder that holds `economicon`:

```pwsh run
econ new-game my-game
cd my-game
```

That writes about forty files: two projects, a content pack, a screen, tests, a check script, a CI workflow
and a note about the engine's licence. Nothing is downloaded and nothing is generated later - what it wrote
is all there is, and all of it is yours to change.

## Build it and run its tests

```pwsh run
dotnet build Game.slnx
dotnet test Game.slnx
```

The tests that came with it already hold the game to the four things every game on this engine must keep:
its numbers come from its content, its tick allocates nothing, two runs of one seed match, and its screen
draws what its files say.

## Play it

```pwsh run
dotnet run --project src/Game.Run -- --ticks 10
```

It plays ten ticks with no window at all and prints one line saying what the world came to:

```json prints
{"ticks":10,"holds":[{"id":"game:first-thing","label":"first thing","count":10}],"screen":null}
```

Ten ticks, ten of the one thing the game's content declares. `--ticks <n>` plays another number of them.

That line is not a debugging aid you will outgrow. It is how you - and any agent working on your game - look
at a run without a window: every run of this engine can say what it did as data.

## See it

```pwsh run
dotnet run --project src/Game.Run -- --picture screen.png --ticks 7 --size 480x360 --click game:things
```

No window opens. The game draws its one screen to `screen.png` and prints the whole screen beside the
world's numbers: every widget with the ID its pack gave it, what it says, where it was laid out, how many
glyphs really reached the graphics card, and whether the widget you named took the click.

To watch it instead:

```text aside
dotnet run --project src/Game.Run -- --window
```

That opens a window on the same screen and plays until you close it. The window and the picture are one
program with one line different, so what you see is what the test sees.

## Make it a repository, and check it

```pwsh run
git init
git add --all
git commit -m "a game on the Economicon engine"
pwsh -NoProfile -File scripts/check.ps1
```

`scripts/check.ps1` is the whole of what your game asks of a build: it compiles everything, runs the fast
tests and scans for the things a review would stop on, and says `GREEN` or `RED` once. It is not a copy of
the engine's gate - it forwards to it - so your game is checked exactly the way the engine checks itself, and
a check the engine gains, your game gains too.

`-Full` runs it in Release with the slow tests as well. That is what `.github/workflows/check.yml` runs on
every push, against the engine commit `engine-version.txt` names. When you want a newer engine than that one,
[Updating the engine](updating-the-engine.md) is the page for it.

## What you have

| Where | What it is |
|-------|------------|
| `src/Game` | The simulation. Same result on every machine, so no clocks, no floating point in state. |
| `src/Game/pack` | The game's content, loaded exactly the way a mod is loaded. |
| `src/Game.Run` | The program: it loads the content, builds the world, plays it and draws it. |
| `tests/Game.Tests` | The tests, playing the same world the program does. |

Three rules shape everything you add from here:

1. **Content in the pack, mechanisms in the module, hosting in the run program.** No number a player or a
   modder might want to change belongs in C#.
2. **The game's own content is a pack like any mod's.** If your game can reach something, a mod can too.
3. **Whatever you add, an agent can see.** New state shows up in a query; a new screen reads back as a
   widget tree. Nothing is doable only by clicking.

`README.md` in your new game says the same in short. Read `LICENSE-NOTE.md` before you give the game to
anybody.

Your game references six parts of the engine, and the engine has more. [Parts of the
engine](parts-of-the-engine.md) says what each one is for, where the engine's own sample game uses it, and
the command that shows it working - come back to it when you are about to add something and want to know
which part already does it.

Next: [a kind of content of your own](2-a-def-of-your-own.md).
