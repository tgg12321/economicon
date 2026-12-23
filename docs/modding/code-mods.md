# Writing a mod with code

A mod is a folder a game loads: a manifest, some content files, and - if the mod brings new mechanics - .NET
assemblies beside them. This page takes you from an empty folder to that folder, built. The mod it builds is
the one committed at `samples/SampleCodeMod`, so you can read the finished files there as you go, and copy
them as the start of your own.

What you need:

- The .NET SDK the engine is built with (`global.json` in the engine's repository pins the version).
- The engine's packages. They are not published yet, so build them from a checkout of the engine:
  `dotnet pack Economicon.slnx -c Release --output packages` writes the four of them into a `packages` folder.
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
    <EconomiconSimTier>L</EconomiconSimTier>
  </PropertyGroup>
  <ItemGroup>
    <!-- The one thing a mod installs. It brings the engine assemblies to compile against, the rules above and
         the build step that lays out the pack/ folder a game loads. -->
    <PackageReference Include="Economicon.ModSdk" Version="0.1.0-alpha" />
  </ItemGroup>
</Project>
```

`EconomiconSimTier` is not optional. `L` is for code the simulation ticks in a game that may be multiplayer,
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

## 3. A module, with a store and a system

Everything a mod adds to a run - stores, systems, commands, def types - is registered by a module. Its ID has
to be inside your pack's own ID, so a mod can never register under another pack's name.

This one adds state of its own and a rule that writes it. The state is a **table store**: rows and typed
columns the world makes, owns, hashes and saves, exactly as it does the engine's. The rule is a **system**:
something the world runs once a tick, in the phase you name, over the stores it declares it writes. Declaring
the stores is not paperwork - it is what lets the world run your system beside others without them treading on
each other.

```csharp title="TallyModule.cs"
// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace SampleCodeMod;

/// <summary>
/// Everything this mod adds to a run, under an ID inside the pack's own: the loader refuses a module whose ID
/// is outside it, so a mod can never register under another pack's name.
/// </summary>
public sealed class TallyModule : IModule
{
    /// <summary>The store's one column: what the mod has tallied so far.</summary>
    public const int TalliedColumn = 0;

    // What one tick adds to a tally. The number means nothing on its own - this mod's content is synthetic -
    // but it is the mod's own, so a store growing by it is a store this mod's system wrote.
    private const long TalliedPerTick = 3;

    /// <summary>The ID of the mod's store, which is what a query of its state names it by.</summary>
    public static NamespacedId Tallies { get; } = new("sample.code:tallies");

    /// <summary>The ID of the system that writes that store, once every tick.</summary>
    public static NamespacedId Tallying { get; } = new("sample.code:tallying");

    /// <summary>The ID of the module itself, inside the pack's own ID.</summary>
    public NamespacedId Id { get; } = new("sample.code:tally");

    /// <summary>The mod's own version, which is not the engine's: a pack versions itself.</summary>
    public ModuleVersion Version => new(1, 0, 0);

    /// <summary>The tally needs nothing else of a world: it is the mod's own state alone.</summary>
    public IReadOnlyList<NamespacedId> DependsOn => [];

    /// <summary>
    /// Registers the tally for the world being built, which makes and owns it, and adds the system that
    /// writes it as a system of <c>Update</c>.
    /// </summary>
    public void Register(ModuleBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var tallies = builder.AddTableStore(Tallies, rowCount: 1, typeof(long));
        builder.AddSystem(new SystemDeclaration(Tallying, SystemPhase.Update, new Tally(tallies))
        {
            Writes = [Tallies],
        });
    }

    // One step onto every row, every tick, so whoever reads the store sees it grow from tick to tick. The
    // column is written in place, through the span the store hands out, so a tick allocates nothing.
    private sealed class Tally(TableStore tallies) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var tallied = tallies.Write<long>(TalliedColumn);
            for (var row = 0; row < tallied.Length; row++)
            {
                tallied[row] = checked(tallied[row] + TalliedPerTick);
            }
        }
    }
}
```

Two rules of tier `L` are visible in that system, and the build enforces both. The tally is a `long` and not a
`double`, because floating-point arithmetic does not give the same answer on every machine; and the addition is
`checked`, because a number that silently wrapped round would put two machines' worlds out of step with no
error anywhere.

## 4. Declaring it

Nothing is found by scanning. Say once which modules the assembly brings, and the loader makes exactly those.

```csharp title="DeclaredModules.cs"
// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using SampleCodeMod;

// The modules this assembly brings, written once. The loader makes exactly these and looks at no other type
// here, so a class the line leaves out is never touched (docs/formats/pack-code.md).
[assembly: DeclaredModules(typeof(TallyModule))]
```

## 5. The pack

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

## 6. Content beside the code

Content files go under `pack/` wherever you want them, and the build mirrors the folder as you wrote it.

```json title="pack/defs/tallies.json"
// SPDX-License-Identifier: AGPL-3.0-only
// The content this pack carries, which the build mirrors into the pack beside the code.
[]
```

## 7. Build it

```sh
dotnet build SampleCodeMod.csproj
```

The build compiles your code under the determinism rules for the tier you named, stamps the assembly with that
tier, and lays out the pack: your `pack/` folder copied as it stands, with every assembly your build produced
added under `code/`. The pack is beside the build output, at `bin/Debug/net10.0/pack`.

## 8. Check the pack

```sh
econ content validate bin/Debug/net10.0/pack
```

This is the same check a game runs when it loads the folder: it reads the manifest, resolves the content, and
hashes the code without running a line of it. A pack it accepts is a pack a game can load.

## Where to go next

- `docs/formats/pack-code.md` - what a pack declares, what the loader does with it, and every reason it refuses.
- `samples/SampleCodeMod` - the finished mod this page builds.
