# The idle game's mod with code

This is the example to copy when a mod needs **code**: a .NET project of your own, outside the engine's
solution, that installs one package and produces a content pack with an assembly in it. The idle game's other
example mod, beside this one, is files alone and needs none of this.

## Mod code is not sandboxed

**Code a mod carries runs with the game's permissions.** There is no sandbox and no permission list: a mod's
assembly can read and write your files, open the network and start processes, exactly like the game itself.
What the engine gives instead is knowing in advance - a pack has to say in its manifest that it carries code,
and a game can list every pack that does, and every assembly each one brings, before a line of it runs. Only
install a code mod you trust, and expect players of a game you mod to want the same.

## Two halves, one pack

A mod with a screen in it is two projects, because the engine holds the two apart: the half the simulation
ticks must reach the same result on every machine, and the half that draws may use the floating point a
frame needs. They are side by side here:

- `IdleGameCodeMod` - the half the simulation ticks (tier `L`). It knows nothing of screens.
- `IdleGameCodeMod.Screens` - the half that draws (tier `P`). It names the first one, never the other way
  round, and it is the project that holds `pack/`: its build is the one that produces every assembly the
  pack carries, so building it lays out the whole mod.

A mod with no screen is one project and holds its own `pack/`, as the other sample mod's does.

## What is here

| File | What it is |
|------|-----------|
| `IdleGameCodeMod.csproj` | The ticked half's project: the framework, the determinism tier, and the one package. |
| `SalvageModule.cs` | The module: what the mod adds to a world of the idle game. |
| `SalvagingSystem.cs` | The tick's work: what the mod's own system writes every tick. |
| `TakeScrapAction.cs` | The one order a player may give the mod, and when it is refused. |
| `YardReport.cs` | The mod's console command: what the yard answers, and the argument it refuses. |
| `Haul.cs` | What that order carries, in the byte format the engine reads a payload in. |
| `DeclaredModules.cs` | The one line naming the modules the loader may make from this assembly. |
| `both-mods.json` | A scenario that runs this mod, the game and the game's data mod in one world. |

And in the folder beside this one, `../IdleGameCodeMod.Screens`:

| File | What it is |
|------|-----------|
| `IdleGameCodeMod.Screens.csproj` | The drawing half's project: tier `P`, the kit, and the other half. |
| `SalvageReadings.cs` | The mod's own view model: the heap as its screen shows it, filled from the publication. |
| `HeapReading.cs` | One row of that view model, one field a column. |
| `SalvageScreens.cs` | What the mod hands a game: the view model to register, and the bindings of its screen. |
| `DeclaredScreens.cs` | The one line naming the screens the loader may make from this assembly. |
| `../IdleGameCodeMod.Screens/pack/pack.json` | The manifest: who the pack is, what it needs, and the two assemblies it carries. |
| `../IdleGameCodeMod.Screens/pack/defs/goods.json` | The mod's own content, in data, read like any other pack's files. |
| `../IdleGameCodeMod.Screens/screens/pack.json` | The manifest of the mod's second pack, the one that carries no code. |
| `../IdleGameCodeMod.Screens/screens/defs/screens.json` | The mod's own screen, and the button on the game's screen that opens it. |
| `../IdleGameCodeMod.Screens/screens/defs/texts.json` | Every line that screen says. |

## What the mod adds

A salvage yard. The town throws scrap on its heap every tick, and the player may order scrap taken off the
heap. That is one store of the mod's own (`idle.code:heap`, one row, two counts), one system that writes it
every tick (`idle.code:salvaging`), and one command the game has not got (`idle.code:take-scrap`), all
registered through the same module API the game's own code uses. An order for more scrap than the heap holds
is refused with `idle.code:not-in-the-heap` and changes nothing, which is what keeps every player of a game
on the same heap.

The mod also registers a **console command** of its own, `idle.code:yard`: it says what the heap holds and
whether the haul you are thinking of could be taken now. A console command answers the world and never
changes it - taking the scrap is the order's work - so the engine refuses a write from one. In a game whose
developer console runs its commands you type `idle.code:yard 20`. From outside the game, serve it and call the
command by the same name:

```
econ serve <your scenario> --runs runs
econ call idle.code:yard --units 20
econ call world:console
```

The last line lists the console commands the world's modules registered, with what each does and what it
takes. A number that is no haul comes back as the mod's own reason, and nothing changes.

The heap shows up in `econ inspect` with no work of the mod's own, as any store does. Run the game with
`--snapshot`, then from the run folder it left, naming the packs that run's world was built from:

```
econ inspect world.snapshot idle.code:heap --pack samples/IdleGame/pack --pack <your built pack>
```

## From an empty folder to a built pack

**1. Get the mod kit.** `Economicon.ModSdk` is the one package a mod installs; everything else arrives with
it. It is not on a public feed yet, so produce it from a checkout of the engine and keep the output folder:

```
dotnet pack Economicon.slnx --configuration Release --output <a folder of yours>
```

Then tell your own folder to restore from it, by writing a `NuGet.config` beside your project that adds that
folder as a package source. Keep nuget.org in the list: the engine's own dependencies come from there.

**2. Write the project.** Four lines matter, and they are all in `IdleGameCodeMod.csproj`:

- `<TargetFramework>` - `net10.0`, the framework the engine is built for.
- `<EconomiconSimTier>` - `L` if the simulation ticks your code and every machine must reach the same result
  from it, `A` if it ticks on one machine only, `P` if your code only draws. There is no default: a build
  that names none of the three stops and tells you so. The kit stamps the tier on the assembly, and the
  engine reads that stamp at load.
- `<PackageReference Include="Economicon.ModSdk" ...>` - the kit. It brings the engine to compile against,
  the determinism rules your tier is held to (a banned call is a build error, not a warning), and the step
  that lays your pack out. Add package and project references of your own freely; the build copies what they
  produce into the pack beside your assembly.

**3. Write the code.** A module names itself `yourpack:something`, says which modules must register before
it, and adds its parts in `Register`. Declare the modules the loader may make in one line, as
`DeclaredModules.cs` does: nothing is found by reflection, so a type you leave out is never made.

**4. Write the pack.** A `pack/` folder beside one of your projects, with `pack/pack.json` in it. A pack that
carries code says so and names each assembly, at the path the build puts it at: a `code` folder, then the
assembly's own file name. Content files of your own go under `pack/` at any path you like, as
`samples/IdleGameCodeMod.Screens/pack/defs/goods.json` does here.

A mod of several projects puts `pack/` in the one at the end of its reference chain, because that build is
the one whose output holds every assembly: here that is `IdleGameCodeMod.Screens`, which names
`IdleGameCodeMod`. Only one project of a mod may hold a `pack/` folder; a project without one lays out
nothing.

A screen, a style or a wording of your own goes in a **second pack**, with no code in it, as
`../IdleGameCodeMod.Screens/screens` does here: a run that plays the simulation and draws nothing registers
no screen def type, so a layout def beside your simulation content would be read as a def of an unknown type
and refuse the whole load. That pack is files alone, so no build lays it out; a player installs it beside the
one your build does.

**5. Build the project that holds the pack.**

```
dotnet build
```

The pack is laid out beside that project's build output, under `bin/Debug/net10.0/pack`: your `pack/` folder
copied as it stands, with every assembly the build produced added under `code`. That folder is the mod - it
is what you would hand a player, and nothing else of the build goes with it.

## Check it, with the game's own tools

Run these from the folder holding `econ`, with the folder the build laid out as the second pack. The first is
the game this mod is for, which a player already has:

```
econ content validate samples/IdleGame/pack <your built pack>
econ content code samples/IdleGame/pack <your built pack>
```

`validate` reads both packs, puts them in load order, checks every def of both against the fields its type
declares and prints the fingerprint a run over them would take. `code` lists every pack that carries code,
each assembly with the tier it was compiled under, and a hash of the bytes of every file that became one -
which is what tells two builds of one mod under one version apart. Add `--json` to either for an answer a
program can read.

`docs/formats/pack-code.md` in the engine says the rest: every field of the manifest, what the loader does
with an assembly, and every reason it refuses one.

## Run it beside the game's other mod

`both-mods.json` is a scenario of all three at once: the game, the mod of files alone beside it, and this
one. It names the three packs as folders beside each other, so lay them out that way - this mod's folder
holding the pack the build laid out and the scenario file, and beside it a folder called IdleGame holding the
game's pack and one called IdleGameMod holding the data mod's - and run it from inside this mod's folder:

```
econ run both-mods.json --runs <a folder for the run>
```

The run plays 2,000 ticks with the game's rules checked every tick, gives the orders the file lists (this
mod's among them) and ends by checking what each of its claims says the world holds. It exits 0 when every
claim held, and 1 naming the first claim that did not, with a failure bundle beside the report.

## Install it the way a player would

A player drops the built mod into a `mods` folder beside the game's program - a folder named for the mod,
holding the built pack and the screens pack side by side - and the game finds it the next time it starts. A
mod carrying code is found exactly as a mod of files alone is; nothing in the search treats an assembly
specially, because the build a game ships as is untrimmed and JIT for that reason. The release build's own
format note has the whole convention.

## The screen it adds

The mod adds a screen of its own, `idle.code:salvage`, and a button on the game's workshops screen that
opens it. Neither is built in code: `screens/defs/screens.json` says which widgets the screen holds, what
they show and where they lead, exactly as the game's own screens are written.

What the code does is the part a file cannot: it registers the view model the screen reads
(`idle.code:salvage-view`), fills it from the publication the ticked half declared, and hands the game the
bindings of it. That is `SalvageScreens.cs`, four calls long, and every one of them is a call the game makes
for its own screens.

The game knows none of the mod's IDs. It loads the packs, asks each one what screens it brings, registers
what they say, and opens whatever screen a button names - the mod's screens going the way the game's own do.

A screen of a pack is read and driven without a window like any other: `econ content validate`, given the
game's screens pack and this mod's two, checks the layout and its bindings, and a game serves its widget tree
and takes a click by widget ID.

## Make it your own

1. Copy both folders, rename the projects and the pack folder's `id`.
2. Give your module and your screens an ID under your pack's own name - the loader refuses one that is not.
3. Change the assembly paths in `pack/pack.json` to match your projects' names.
4. Build the project that holds the pack, then `econ content validate` it beside the game's. Fix what it
   names.
