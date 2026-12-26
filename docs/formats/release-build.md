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

## Mods a player installs beside it

A player drops a mod into a `mods` folder next to the program and the game loads it the next time it starts.
The packing step does not create the folder; a build with no `mods` folder, or an empty one, plays exactly as
it did before. A game reads the folder through `InstalledMods.Beside(AppContext.BaseDirectory)`, which both
finds the packs and reports what it refused.

Two shapes are read, so a mod of one pack and a mod of several look the same to a player: a mod folder holding
a `pack.json` of its own (folders under it are that pack's content, not further packs), or a mod folder of such
folders, one per pack. A data mod and a mod carrying code are found the same way: a pack naming assemblies in
its manifest is nothing special to the search. Anything else under `mods` - a loose file, a folder holding no
manifest at either of those two depths - is refused by name, and the game plays on without it.

The folders are searched in ordinal name order, but that is not the load order. Mods join the game's own packs
in one set and the engine orders the whole set by what each pack depends on, ties broken by pack ID, so a mod
always loads after the pack it extends, however its folder is named.

A mod the pack load refuses - its manifest cannot be read, it needs a pack the player does not have, it claims
an ID the game already uses - is dropped with a message naming it, and the game starts with the rest. A mod
whose packs load but whose content is wrong still fails the start loudly, naming the pack, file and line.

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
