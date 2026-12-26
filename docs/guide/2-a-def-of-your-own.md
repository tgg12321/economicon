# 2. A kind of content of your own

The game you made holds one kind of content: a *thing*, with a name and how many of it a tick gains. This
page adds a second kind - a **boost**, which adds to what one thing gains - and that is three small pieces:
a C# record saying what fields such a def has, one line telling the pack about it, and a file declaring one.

Content first, always. A kind of content exists before anything uses it, and the engine can already read it,
check it and print it while no code of yours touches it at all.

## The fields a boost has

```csharp file=src/Game/BoostDef.cs
using Economicon.Content;

namespace Game;

/// <summary>
/// Something that can be switched on to make the world gain more of one thing each tick. A boost points at
/// the thing it adds to, so the pack decides what can be boosted and by how much, and a mod adds a boost of
/// its own by writing one more entry beside them.
/// </summary>
public sealed record BoostDef
{
    /// <summary>What it is called.</summary>
    public required string Label { get; init; }

    /// <summary>The thing it adds to.</summary>
    public required ContentRef Thing { get; init; }

    /// <summary>How many more of that thing a tick gains while the boost is on.</summary>
    public required long AddedPerTick { get; init; }
}
```

`required` is doing real work here: a def file that leaves a field out fails the load with its own file and
line, rather than giving your world a zero nobody meant.

`ContentRef` is how one def points at another. In the file you write `"thing": "game:first-thing"` - a
plain ID - and the load turns it into a number. We come back to that on the next page.

## Two lines telling the game about it

A def file is read without reflection, so the build has to be told which records can come out of one:

```csharp change=src/Game/GameDefs.cs
 [JsonSerializable(typeof(ThingDef))]
+[JsonSerializable(typeof(BoostDef))]
```

That whole file is short, and this is all of it:

```csharp matches=src/Game/GameDefs.cs
using System.Text.Json.Serialization;

namespace Game;

/// <summary>
/// The def types this game brings, so the compiler writes their metadata and a def file is read without
/// reflection - which is what lets the game run as the build it ships as. One line per def type.
/// </summary>
[JsonSerializable(typeof(ThingDef))]
[JsonSerializable(typeof(BoostDef))]
public sealed partial class GameDefs : JsonSerializerContext;
```

Then give the kind its own ID and register it:

```csharp change=src/Game/GamePack.cs
     public static readonly NamespacedId ThingType = new("game:thing");
+
+    /// <summary>The def type of a boost, which adds to what one thing gains each tick.</summary>
+    public static readonly NamespacedId BoostType = new("game:boost");
```

```csharp change=src/Game/GamePack.cs
         registry.Add<ThingDef>(ThingType, GameDefs.Default);
+        registry.Add<BoostDef>(BoostType, GameDefs.Default);
```

`game:boost` is the name every file, save, log line and tool will know this kind by, forever. The part
before the colon is your pack; a mod that adds boosts writes `game:boost` too, because that names the *kind*,
and gives its own boosts IDs beginning with its own pack name.

## One boost

```json file=src/Game/pack/defs/boosts.json
// Boosts: each adds to how many of one thing a tick gains, while it is on. The numbers are here and not in
// the code, so a mod - or you, tomorrow - changes them without a build.
[
  {
    "type": "game:boost",
    "id": "game:first-boost",
    "label": "first boost",
    "thing": "game:first-thing",
    "addedPerTick": 2
  }
]
```

No project file changed. The pack copies `pack/**/*.json` beside the binaries, so a new def file is picked up
by being there.

## Prove it

```csharp file=tests/Game.Tests/BoostTests.cs
using Economicon.Core;
using NUnit.Framework;

namespace Game.Tests;

/// <summary>
/// What the game's own pack says about boosts. Every number here comes from the content, so this test fails
/// if a boost stops being read at all, or if its def stops pointing at the thing it adds to.
/// </summary>
public class BoostTests
{
    private static readonly NamespacedId FirstBoost = new("game:first-boost");

    [Test]
    public void ThePack_DeclaresOneBoost_WithTheNumberAndTheThingItsFileNames()
    {
        using var game = GameUnderTest.Create();

        var boosts = game.Game.Defs.AllOf<BoostDef>();

        Assert.Multiple(() =>
        {
            Assert.That(boosts.Length, Is.EqualTo(1));
            Assert.That(boosts[0].Id, Is.EqualTo(FirstBoost));
            Assert.That(boosts[0].Def.AddedPerTick, Is.EqualTo(2));
            Assert.That(game.Game.Defs.Get<ThingDef>(boosts[0].Def.Thing).Label, Is.EqualTo("first thing"));
        });
    }
}
```

```pwsh run
dotnet test Game.slnx
```

## Look at it without running the game

The engine's own tool reads your pack, because the pack carries the assembly that says what fields its defs
have. No window, no game, no code of yours:

```pwsh run
econ content def --id game:first-boost src/Game.Run/bin/Debug/net10.0/pack --json
```

That prints the def as it loaded - every field with its value and the file and line it came from - and
`econ content validate <pack>` checks the whole pack the same way. This is how you, and any agent working on
your game, look at content without opening anything.

## What a mod already gets

Nothing above was written for mods, and yet: a mod can add a boost, change the number on yours, or take yours
away, because your game's content went in through the one path a mod's content uses. That is the rule the
whole engine is built on - there is no second, faster way for the base game.

Next: [a store and a system](3-a-store-and-a-system.md).
