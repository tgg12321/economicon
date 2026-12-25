# The release build of a game

What the engine's packing step leaves: a folder a player unpacks anywhere and runs, holding the game's
program, the .NET runtime it needs, the engine's native library, the game's content packs, the licence of
everything in it, a readme, and `release.json` saying what was packed. The debug symbols of the same build go
into a folder of their own beside it, with `symbols.json` saying which build they belong to.

The step is `quality/Economicon.Pack.targets`, shared by the engine and every game repo built on it as the
rest of `quality/` is. It is a plain MSBuild project with no SDK, so it imports none of a repo's settings and
is run by name; nothing a game repo's ordinary build does reaches it.

## How a game repo calls it

From the repo's own folder, naming its own project - the one whose program a player starts - and the system
to pack for:

```
dotnet msbuild ../economicon/quality/Economicon.Pack.targets \
  -p:EconomiconPackProject=src/Game/Game.csproj \
  -p:EconomiconPackSystem=win-x64
```

`EconomiconPackSystem` is `win-x64`, `linux-x64` or `osx-arm64`; the engine runs on nothing else and the step
refuses anything else by name. A project path is read from the folder the command was started in, so the line
above works from the root of a game repo.

Two optional properties say where the output goes. Without them the build lands in `bin/pack/<system>/`
beside the project and the symbols in `bin/pack/<system>-symbols/`:

```
  -p:EconomiconPackFolder=<where the build goes>
  -p:EconomiconPackSymbolsFolder=<where the symbols go>
```

The build is self-contained, JIT and untrimmed, because that is the only shape a C# mod survives. The step
refuses a folder that is not a build a player could run - a missing program, runtime, native library or
content pack, a missing licence or readme, or debug symbols still in it - and refuses to pack a library whose
licence is not recorded under `quality/licences/`.

## `release.json`

One object, written last and leaving itself out of its own counts, so packing twice over one folder reports
the same numbers.

| Field | What it is |
|-------|------------|
| `system` | the system the build is for, as `EconomiconPackSystem` named it |
| `version` | the informational version stamped into the game's own assembly, without the commit |
| `files` | how many files the folder holds, not counting this one |
| `bytes` | how many bytes those files come to |

`symbols.json` holds the same four fields for the symbols folder.
