# Writing a mod with code

A mod is a folder a game loads: a manifest, some content files, and - if the mod brings new mechanics - .NET
assemblies beside them. This page takes you from an empty folder to that folder, built. The mod it builds is
the one committed at `samples/SampleCodeMod`, so you can read the finished files there as you go, and copy
them as the start of your own.

What you need:

- The .NET SDK the engine is built with (`global.json` in the engine's repository pins the version).
- The engine's packages. They are not published yet, so build them from a checkout of the engine:
  `dotnet pack Mercator.slnx -c Release --output packages` writes the four of them into a `packages` folder.
  That folder is the one written as `PATH-TO-THE-ENGINE-PACKAGES` below.

## Mod code is not sandboxed

**Code a mod carries runs with the game's permissions.** There is no sandbox, no permission list and no
restricted API: a mod's assembly can read and write the player's files, open the network and start processes,
exactly like the game itself. What the engine gives instead is knowing in advance - a pack has to declare that
it carries code, a game can list every such pack and every assembly in it before a line of it runs, and a
player can leave any of them out. See `docs/formats/pack-code.md` for what the loader does and refuses.

## 1. The project

Make a folder for your mod and work in it. The project file says three things: which .NET it builds for, which
half of the engine your code runs in, and the one package it installs.

```xml title="SampleCodeMod.csproj"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <!-- Which half of the engine this mod's code runs in, and the rules it is held to: L is lockstep, where
         every machine in a multiplayer game has to reach the same numbers, so the package turns the
         determinism rules into build errors and stamps the assembly with the tier the engine reads at load. -->
    <MercatorSimTier>L</MercatorSimTier>
  </PropertyGroup>
  <ItemGroup>
    <!-- The one thing a mod installs. It brings the engine assemblies to compile against, the rules above and
         the build step that lays out the pack/ folder a game loads. -->
    <PackageReference Include="Mercator.ModSdk" Version="0.1.0-alpha" />
  </ItemGroup>
</Project>
```

`MercatorSimTier` is not optional. `L` is for code the simulation ticks in a game that may be multiplayer,
where every machine has to reach the same numbers; `A` is for code the simulation ticks on one machine only;
`P` is for code that only draws. A project that names none of them does not build, because a mod the
simulation ticks with no tier would have none of the determinism rules on it and no stamp for the engine to
read.

## 2. Where the packages come from

Until the engine's packages are published, your build has to be told where they are. Replace
`PATH-TO-THE-ENGINE-PACKAGES` with the folder `dotnet pack` wrote.

```xml title="NuGet.config"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <add key="engine" value="PATH-TO-THE-ENGINE-PACKAGES" />
  </packageSources>
</configuration>
```

## 3. A def type of your own

A mod brings new kinds of content the same way the base game does: a record saying what a def of that kind
holds. A field a def file must write is `required`, and one it may leave out is nullable. Nothing is found by
scanning, so one line per def type tells the compiler to write that record's metadata; a def type the compiler
has not been told about cannot be registered.

```csharp title="PartDef.cs"
// SPDX-License-Identifier: AGPL-3.0-only

namespace SampleCodeMod;

/// <summary>
/// The kind of content this mod brings: one part of what it tallies, which says where that part's tally
/// starts and what every tick adds to it. A def type is an immutable record, and a field a def file must
/// write is <c>required</c>. The numbers mean nothing on their own - this mod's content is synthetic - but
/// they are the mod's own, so a store holding them is a store built from this pack's defs.
/// </summary>
public sealed record PartDef
{
    /// <summary>What this part's tally holds when the world is built.</summary>
    public required long Start { get; init; }

    /// <summary>What one tick adds to it.</summary>
    public required long Step { get; init; }
}
```

```csharp title="TallyDefs.cs"
// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Serialization;

namespace SampleCodeMod;

/// <summary>
/// The whole of what this mod's def types ask of their author beyond the records themselves: the types this
/// assembly brings, written once, so the compiler writes their metadata and nothing is collected by
/// reflection at run time. A mod writes one line per def type it brings.
/// </summary>
[JsonSerializable(typeof(PartDef))]
public sealed partial class TallyDefs : JsonSerializerContext;
```

## 4. A module, with a store and a system

Everything a mod adds to a run - def types, stores, systems, commands - is registered by a module. Its ID has
to be inside your pack's own ID, so a mod can never register under another pack's name.

This one declares the def type above, adds state of its own and a rule that writes it. The state is a **table
store**: rows and typed columns the world makes, owns, hashes and saves, exactly as it does the engine's. The
rule is a **system**: something the world runs once a tick, in the phase you name, over the stores it declares
it reads and writes. Declaring the stores is not paperwork - it is what lets the world run your system beside
others without them treading on each other.

Each row is filled from its own def while the world is built, and no tick asks the database anything after
that: a system reads its numbers out of the store it was handed.

```csharp title="TallyModule.cs"
// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Content;
using Mercator.Core;
using Mercator.Sim;

namespace SampleCodeMod;

/// <summary>
/// Everything this mod adds to a run, under an ID inside the pack's own: the loader refuses a module whose ID
/// is outside it, so a mod can never register under another pack's name.
/// </summary>
public sealed class TallyModule : IModule
{
    /// <summary>The store's first column: what the mod has tallied for that part so far.</summary>
    public const int TalliedColumn = 0;

    /// <summary>Its second: what one tick adds to that part, as the part's own def wrote it.</summary>
    public const int StepColumn = 1;

    /// <summary>The ID of the mod's own def type, as its def file names it.</summary>
    public static NamespacedId PartType { get; } = new("sample.code:part");

    /// <summary>The ID of the mod's store, which is what a query of its state names it by.</summary>
    public static NamespacedId Tallies { get; } = new("sample.code:tallies");

    /// <summary>The ID of the system that writes that store, once every tick.</summary>
    public static NamespacedId Tallying { get; } = new("sample.code:tallying");

    /// <summary>
    /// The ID the mod's tally is published under, which is what a screen of the mod subscribes to: both
    /// columns of the store, copied at every tick boundary. A screen reads the copy it is handed and never
    /// the store itself (design section 4.2), so this ID is the whole of what the mod's drawing half knows
    /// about its simulation half.
    /// </summary>
    public static NamespacedId TalliesPublished { get; } = new("sample.code:tallies-published");

    /// <summary>The ID of the module itself, inside the pack's own ID.</summary>
    public NamespacedId Id { get; } = new("sample.code:tally");

    /// <summary>The mod's own version, which is not the engine's: a pack versions itself.</summary>
    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>The tally needs nothing else of a world: it is the mod's own state alone.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    // The parts this mod tallies, one row of the store each, in the order a reader of the store counts them.
    // A store's rows are fixed when the world is built, so the module names the defs it was written for
    // rather than taking however many a load happens to hold.
    private static IReadOnlyList<NamespacedId> Parts =>
        [new("sample.code:part-001"), new("sample.code:part-002")];

    /// <summary>
    /// Declares the kind of content this mod brings, through the one public call the engine's own def types
    /// and every other mod's go through.
    /// </summary>
    public void RegisterDefTypes(DefTypeRegistry defTypes)
    {
        ArgumentNullException.ThrowIfNull(defTypes);
        defTypes.Add<PartDef>(PartType, TallyDefs.Default);
    }

    /// <summary>
    /// Registers the tally for the world being built, which makes and owns it, fills each row from its own
    /// part's def, and adds the system that writes it as a system of <c>Update</c>.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var tallies = builder.AddTableStore(Tallies, Parts.Count, typeof(long), typeof(long));
        FillTheRows(builder.Defs, tallies);
        builder.AddSystem(new SystemDeclaration(Tallying, SystemPhase.Update, new Tally(tallies))
        {
            Reads = [Tallies],
            Writes = [Tallies],
        });

        // The tally as a screen reads it: both columns, in the order a screen shows them. No previous
        // values, because a tally is a count and a frame between two ticks has nothing to blend along.
        builder.AddPublication(new PublicationDeclaration(
            TalliesPublished,
            new PublishedColumn(Tallies, TalliedColumn),
            new PublishedColumn(Tallies, StepColumn))
        {
            Reads = [Tallies],
        });
    }

    // What each part's def says its row starts at and grows by, read once while the world is built, so no
    // tick asks the database anything. A part no pack of the load declares keeps the zeros the store was made
    // with, and its row never grows: a world built from no content at all still holds the store.
    private static void FillTheRows(DefDatabase defs, TableStore tallies)
    {
        var tallied = tallies.Write<long>(TalliedColumn);
        var step = tallies.Write<long>(StepColumn);
        for (var row = 0; row < Parts.Count; row++)
        {
            if (defs.TryGetSlot(Parts[row], out var slot))
            {
                var part = defs.Get<PartDef>(slot);
                tallied[row] = part.Start;
                step[row] = part.Step;
            }
        }
    }

    // Every row's own step onto its own tally, every tick, so whoever reads the store sees each part grow at
    // its def's pace. The column is written in place, through the span the store hands out, so a tick
    // allocates nothing.
    private sealed class Tally(TableStore tallies) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var tallied = tallies.Write<long>(TalliedColumn);
            var step = tallies.Read<long>(StepColumn);
            for (var row = 0; row < tallied.Length; row++)
            {
                tallied[row] = checked(tallied[row] + step[row]);
            }
        }
    }
}
```

The publication at the end is what a screen reads: a copy of the store taken at every tick boundary, never the
store itself. A mod with no screen can leave it out.

Two rules of tier `L` are visible in that system, and the build enforces both. A tally is a `long` and not a
`double`, because floating-point arithmetic does not give the same answer on every machine; and the addition is
`checked`, because a number that silently wrapped round would put two machines' worlds out of step with no
error anywhere.

## 5. Declaring it

Nothing is found by scanning. Say once which modules the assembly brings, and the loader makes exactly those.

```csharp title="DeclaredModules.cs"
// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Sim;
using SampleCodeMod;

// The modules this assembly brings, written once. The loader makes exactly these and looks at no other type
// here, so a class the line leaves out is never touched (docs/formats/pack-code.md).
[assembly: DeclaredModules(typeof(TallyModule))]
```

## 6. The pack

Everything a game loads sits under `pack/`, and the manifest is what makes that folder a pack. `carriesCode`
is a statement your mod makes, not something the engine guesses from your files, and each assembly is named at
the path the build will lay it at.

```json title="pack/pack.json"
// SPDX-License-Identifier: AGPL-3.0-only
// The one file that makes this folder a pack: who this pack is, and that it carries code. The path each
// assembly is named at is where the build lays it, under code/ (docs/formats/pack-code.md).
{
  "id": "sample.code",
  "version": "1.0.0",
  "gameVersions": "(,)",
  "carriesCode": true,
  "assemblies": [{ "path": "code/SampleCodeMod.dll", "runs": "simulation" }]
}
```

## 7. Content beside the code

Content files go under `pack/` wherever you want them, and the build mirrors the folder as you wrote it. Each
def says which type it is and what it is called, both inside your pack's own ID.

```json title="pack/defs/parts.json"
// SPDX-License-Identifier: AGPL-3.0-only
// The content this pack carries, which the build mirrors into the pack beside the code. A def file is a list
// of defs; each one says what type it is and what it is called, and the rest of its fields are its def type's
// own. Comments and a trailing comma are allowed, because these files are written by hand.
[
  { "type": "sample.code:part", "id": "sample.code:part-001", "start": 0, "step": 3 },
  { "type": "sample.code:part", "id": "sample.code:part-002", "start": 10, "step": 5 },
]
```

## 8. Build it

```sh
dotnet build SampleCodeMod.csproj
```

The build compiles your code under the determinism rules for the tier you named, stamps the assembly with that
tier, and lays out the pack: your `pack/` folder copied as it stands, with every assembly your build produced
added under `code/`. The pack is beside the build output, at `bin/Debug/net10.0/pack`.

## 9. Check the pack

```sh
econ content validate bin/Debug/net10.0/pack
```

This is the same check a game runs when it loads the folder: it reads the manifest, loads the code your pack
carries to learn the def types it brings, resolves the content against them, and hashes every assembly. A pack
it accepts is a pack a game can load. To see what a pack carries before any of its own code is touched, run
`econ content code` instead: it lists the assemblies and makes no module of them.

## 10. Read your content back

`econ content def` prints one def as the load really read it: its def type, the slot this load gave it, and
every field beside the pack, file and line its value was written on. The def type is one your own code
registered and no game knows by itself, so a def printed under it is a def read against the code the pack
carries.

```sh
econ content def --id sample.code:part-001 bin/Debug/net10.0/pack
```

## 11. Run it

A **scenario** describes one run: which modules build the world, which pack folders its content comes from,
what seed and how many ticks. Yours names your module and your pack and nothing else - a world needs no base
game for a mod's own store to tick. Pack paths are read against the folder the scenario file is in, so this
one names the folder your build laid out. A scenario is plain JSON: unlike a pack's own files it takes no
comments.

```json title="tally.json"
{
  "formatVersion": 3,
  "name": "sample.code:tally-run",
  "modules": [{ "id": "sample.code:tally", "version": "1.0.0" }],
  "packs": ["bin/Debug/net10.0/pack"],
  "seed": 1,
  "ticks": 4
}
```

`--watch` follows one value through the run and prints every change to it with the tick and the system that
made it, so your own arithmetic is visible without opening a window. The query is your store's ID, the row and
the column (`docs/formats/state-query.md`).

```sh
econ run tally.json --watch sample.code:tallies/0/0
```

The first part's tally starts where its def says, at 0, and every tick adds that def's step of 3 to it, in
your mod's own system. A run counts its ticks from 0:

```text
Watch sample.code:tallies/0/0 at tick 0 in 'sample.code:tallying': sample.code:tallies/0/0 0 -> 3
Watch sample.code:tallies/0/0 at tick 1 in 'sample.code:tallying': sample.code:tallies/0/0 3 -> 6
```

## 12. Let your mod be modded

Your def type is content like any other, so a pack carrying no code at all can change what your defs say, and
a player can leave that pack out again. The pack below names yours as a dependency, which is what puts it
after yours however a game hands the two in - and what makes a load without yours say outright that this pack
needs it, rather than quietly patching nothing. Make it beside your mod's folder: it is somebody else's
pack - the one committed at `samples/SampleCodeModPatch`, which is why its comments speak of the sample.

```json title="../the-patch/pack/pack.json"
// SPDX-License-Identifier: AGPL-3.0-only
// A mod of the sample code mod: the one file that makes this folder a pack, carrying no code at all.
// Everything it does to the code mod's content is written in its def files. Naming that mod as a dependency
// is what puts this pack after it, whatever order a game hands the two in - and what makes a load without
// the code mod say outright that this pack needs it, rather than quietly patching nothing.
{
  "id": "sample.code.mod",
  "version": "1.0.0",
  "gameVersions": "(,)",
  "dependencies": ["sample.code"],
  "carriesCode": false
}
```

```json title="../the-patch/pack/defs/changes.json"
// SPDX-License-Identifier: AGPL-3.0-only
// What this pack does to the defs the code mod left. The def type is the code mod's own, brought by that
// mod's code and by nothing in the engine, so a load that reads this file at all is a load that read the
// mod's code first: a mod can be modded the same way the base game can.
[
  {
    // One field of one part: what every tick adds to its tally. Everything else about the def - where that
    // tally starts - stays as the code mod wrote it, and the mod's other part is untouched.
    "type": "sample.code:part",
    "id": "sample.code:part-001",
    "patch": { "step": 7 }
  }
]
```

A scenario loads it as one more pack folder. Nothing else changes: not your project, not your code, not your
own pack.

```json title="tally-and-patch.json"
{
  "formatVersion": 3,
  "name": "sample.code:tally-patched-run",
  "modules": [{ "id": "sample.code:tally", "version": "1.0.0" }],
  "packs": ["bin/Debug/net10.0/pack", "../the-patch/pack"],
  "seed": 1,
  "ticks": 4
}
```

```sh
econ run tally-and-patch.json --watch sample.code:tallies/0/0
```

The same tally now grows by 7 a tick instead of 3. The patched number reached the store your module filled
from the defs, through code that knows nothing of the pack that patched it - which is the whole of what it
takes for your mod to be moddable.

## Where to go next

- `docs/modding/a-planet-of-cells.md` - drawing a world map on a sphere from a record per cell, and the
  stitching that keeps holes from opening between cells at different heights.
- `docs/formats/pack-code.md` - what a pack declares, what the loader does with it, and every reason it refuses.
- `samples/SampleCodeMod` - the finished mod this page builds.
- `samples/SampleCodeMod.Screens` - a second pack over that mod, giving it a screen of its own. A
  screen lives in a pack of its own because it is built against the presentation packages, which a
  simulation pack never references; a player installs both folders.
