# 3. A store and a system

A boost exists in the content now, and nothing in the world knows about it. This page gives the world
somewhere to remember which boosts are on - a **store** - and something that acts on it every tick - a
**system**.

Those two words are most of the engine. A store is a column of numbers, one row per something. A system is a
function over stores that runs once a tick, declares what it reads and what it writes, and holds no state of
its own. Everything a game simulates is stores and systems.

## Where the world remembers

```csharp change=src/Game/GameModule.cs
     public static readonly NamespacedId Stock = new("game:stock");
+
+    /// <summary>Which boosts are on, one row per boost the content declares.</summary>
+    public static readonly NamespacedId Boosts = new("game:boosts");
```

```csharp change=src/Game/GameModule.cs
     public static readonly NamespacedId Gaining = new("game:gaining");
+
+    /// <summary>The system that adds each boost that is on to the thing it points at, once a tick.</summary>
+    public static readonly NamespacedId Boosting = new("game:boosting");
```

```csharp change=src/Game/GameModule.cs
     public const int StockCount = 0;
+
+    /// <summary>The one column of <see cref="Boosts"/>: 1 while the boost is on, 0 while it is off.</summary>
+    public const int BoostOn = 0;
```

A store's rows are not a number you choose. They are however many the content declares, so a mod that adds a
boost gives the store another row and no line below changes.

## Registering them

```csharp change=src/Game/GameModule.cs
                 Writes = [Stock],
             });
+
+        // One row per boost the content declares, and a system that adds every boost that is on to the
+        // thing its def points at.
+        var boosts = builder.Defs.AllOf<BoostDef>();
+        var switches = builder.AddTableStore(Boosts, boosts.Length, typeof(long));
+        builder.AddSystem(
+            new SystemDeclaration(
+                Boosting,
+                SystemPhase.Update,
+                new BoostingSystem(stock, switches, WhatEachBoostAddsTo(builder.Defs, things, boosts)))
+            {
+                Reads = [Boosts],
+                Writes = [Stock],
+            });
```

`Reads` and `Writes` are not documentation. The engine works the tick's order out from them, and a system
that touches a store it did not declare is stopped. Two systems now write `game:stock`; the engine puts them
in one order, the same order on every machine, every run.

## The system itself, and the one piece of plumbing

```csharp change=src/Game/GameModule.cs
                 counts[row] = checked(counts[row] + things[row].Def.GainedPerTick);
             }
         }
     }
+
+    // Which row of the stock each boost adds to and how much, in the order the content declares boosts. A
+    // def points at another def by a reference, and a reference carries the slot the load gave that def, so
+    // finding the thing's row is a walk over the things: it happens here, once, and never in a tick.
+    private static (int Row, long AddedPerTick)[] WhatEachBoostAddsTo(
+        DefDatabase defs,
+        ImmutableArray<(NamespacedId Id, ThingDef Def)> things,
+        ImmutableArray<(NamespacedId Id, BoostDef Def)> boosts)
+    {
+        var rows = new (int Row, long AddedPerTick)[boosts.Length];
+        for (var boost = 0; boost < boosts.Length; boost++)
+        {
+            rows[boost] = (StockRowOf(defs, things, boosts[boost]), boosts[boost].Def.AddedPerTick);
+        }
+
+        return rows;
+    }
+
+    private static int StockRowOf(
+        DefDatabase defs,
+        ImmutableArray<(NamespacedId Id, ThingDef Def)> things,
+        (NamespacedId Id, BoostDef Def) boost)
+    {
+        for (var row = 0; row < things.Length; row++)
+        {
+            if (defs.TryGetSlot(things[row].Id, out var slot) && slot == boost.Def.Thing.DenseId)
+            {
+                return row;
+            }
+        }
+
+        throw new InvalidOperationException(
+            $"The boost '{boost.Id}' points at a thing no loaded pack holds.");
+    }
+
+    // Every boost that is on adds what its def says, every tick. It holds its rows and its numbers from
+    // registration and allocates nothing, which is what a system that runs every tick has to do.
+    private sealed class BoostingSystem(
+        TableStore stock, TableStore switches, (int Row, long AddedPerTick)[] added) : ISystem
+    {
+        public void Run(in SystemContext context)
+        {
+            var counts = stock.Write<long>(StockCount);
+            var on = switches.Read<long>(BoostOn);
+            for (var boost = 0; boost < on.Length; boost++)
+            {
+                if (on[boost] == 0)
+                {
+                    continue;
+                }
+
+                var row = added[boost].Row;
+
+                // Checked, as every sum in a simulation is: a count that wrapped would carry on as if
+                // nothing had happened, and no simulation may do that.
+                counts[row] = checked(counts[row] + added[boost].AddedPerTick);
+            }
+        }
+    }
 }
```

Three things in that code are not style, they are rules:

- **Nothing is allocated.** A collection during play is a hitch a player sees. A system reads the arrays it
  was handed at registration and makes nothing.
- **Nothing is looked up by name.** Names are resolved once, when the world is built. A tick works in rows.
- **Every sum is `checked`.** A simulation that wraps silently has lied about its own state.

## Prove it

Nothing can switch a boost on yet - not even a test. A world's store is written only by a system that
declared the write, during its own run, and the engine stops anything else. That is not an inconvenience to
work around: it is why a run of this engine can be replayed at all, and it is exactly why the next page
exists.

So what there is to prove now is that the world grew a store of the right shape and still does what it did:

```csharp file=tests/Game.Tests/BoostingSystemTests.cs
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Game.Tests;

/// <summary>
/// The store and the system the boosts brought. Every boost is off until something switches it on, so a
/// world nobody has acted on gains exactly what it gained before boosts existed - and a boosting system that
/// ran when no boost was on would show up here and nowhere else.
/// </summary>
public class BoostingSystemTests
{
    /// <summary>The thing the game's own pack declares.</summary>
    private static readonly NamespacedId FirstThing = new("game:first-thing");

    [Test]
    public void TheWorld_KeepsOneRowOfBoostsPerBoostTheContentDeclares()
    {
        using var game = GameUnderTest.Create();

        var switches = (TableStore)game.Game.World.GetStore(GameModule.Boosts);

        Assert.That(switches.RowCount, Is.EqualTo(game.Game.Defs.AllOf<BoostDef>().Length));
    }

    [Test]
    public void AWorldNobodyHasActedOn_GainsWhatItDidBeforeBoostsExisted()
    {
        using var game = GameUnderTest.Create();

        game.Advance(ticks: 10);

        Assert.That(game.Held(FirstThing), Is.EqualTo(game.GainedPerTick(FirstThing) * 10));
    }

    // A second system runs every tick beside the first, so the tick still has to allocate nothing at all.
    [Test]
    public void AdvancingTheWorld_WithASecondSystemInIt_AllocatesNothing()
    {
        using var game = GameUnderTest.Create();
        game.Advance(ticks: 50);

        var before = GC.GetAllocatedBytesForCurrentThread();
        game.Advance(ticks: 100);

        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }

    // Two systems now write one store, so the order they run in decides the numbers. The engine works that
    // order out from what each declared, the same way on every machine: this is the test that would fail if
    // it ever stopped being the same.
    [Test]
    public void TwoRunsOfTheSameSeed_WithBothSystemsInThem_EndOnTheSameStateHash()
    {
        using var once = GameUnderTest.Create();
        using var again = GameUnderTest.Create();

        once.Advance(ticks: 20);
        again.Advance(ticks: 20);

        Assert.That(once.StateHash(), Is.EqualTo(again.StateHash()));
    }
}
```

```pwsh run
dotnet test Game.slnx
```

## Look at it without running the game

A new store is not something you have to write a dump for. It is part of the world, so it shows up wherever
the world does - in a state query, in a save, in the hash two runs are compared by - with no line of code per
feature. The same holds for whatever you add next.

Next: [a command](4-a-command.md).
