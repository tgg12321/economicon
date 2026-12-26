# 5. On the screen

The world knows which boosts are on. The screen does not, and it may not simply go and look: the thread that
draws never touches simulation state, or a frame would wait for a tick and a player would see it.

So state reaches a screen one way. The world **publishes** a copy of a store at the end of each tick, a
**view model** reads that copy, and the pack's layout binds a widget to a value on the view model. Three
pieces, in that order, and none of them ever reads the world.

## The world publishes the boosts

```csharp change=src/Game/GameModule.cs
     public static readonly NamespacedId Holdings = new("game:holdings");
+
+    /// <summary>
+    /// What the screen reads of the boosts: a copy of <see cref="Boosts"/>, handed over at the end of each
+    /// tick beside <see cref="Holdings"/>. Two publications and not one, because a publication's rows are
+    /// the rows of the columns it copies, and a mod may give the game another thing without giving it
+    /// another boost.
+    /// </summary>
+    public static readonly NamespacedId Switches = new("game:switches");
```

```csharp change=src/Game/GameModule.cs
         builder.AddPublication(
             new PublicationDeclaration(Holdings, new PublishedColumn(Stock, StockCount)) { Reads = [Stock] });
+        builder.AddPublication(
+            new PublicationDeclaration(Switches, new PublishedColumn(Boosts, BoostOn)) { Reads = [Boosts] });
```

A publication costs the world's thread a copy of one column and nothing else. It declares what it `Reads` the
way a system does, so the engine knows it may run after the systems that write that store and never during
them.

## The row the screen shows

```csharp file=src/Game.Run/BoostRow.cs
using System.Runtime.InteropServices;

namespace Game.Run;

/// <summary>
/// One boost as the screen's table shows it: one field per column, in the order the columns stand. The
/// field is the width the publication's own column is, so comparing two rows reads no padding as a change.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct BoostRow
{
    /// <summary>Whether the boost is on, as the store keeps it: 1 while it is on, 0 while it is off.</summary>
    public long On;
}
```

## The view model reads it

```csharp change=src/Game.Run/GameReadings.cs
     private readonly HoldingsReader _holdings;
+    private readonly SwitchesReader _switches;
```

```csharp change=src/Game.Run/GameReadings.cs
     private readonly long[] _heldPerThing;
+
+    // Whether each boost was on in the last publication, kept for the same reason: a run reports the boosts
+    // its screen really showed rather than reading the world's own store from the thread that draws.
+    private readonly long[] _onPerBoost;
```

```csharp change=src/Game.Run/GameReadings.cs
     private long _readAt = NothingPublished;
+
+    // The same for the switches. They are handed over by a publication of their own, so they are read at a
+    // tick of their own and a frame that has already read one does no work for it again.
+    private long _switchesReadAt = NothingPublished;
```

```csharp change=src/Game.Run/GameReadings.cs
     /// <summary>
     /// Keeps <paramref name="bufferCount"/> buffers of the holdings publication, with room for
-    /// <paramref name="things"/> things.
+    /// <paramref name="things"/> things, and as many of the switches publication with room for
+    /// <paramref name="boosts"/> boosts.
     /// </summary>
     /// <exception cref="ArgumentOutOfRangeException">
-    /// Fewer buffers than a hand-over needs, or fewer than one thing.
+    /// Fewer buffers than a hand-over needs, or fewer than one thing or one boost.
     /// </exception>
-    public GameReadings(int bufferCount, int things)
+    public GameReadings(int bufferCount, int things, int boosts)
     {
         ArgumentOutOfRangeException.ThrowIfLessThan(things, 1);
+        ArgumentOutOfRangeException.ThrowIfLessThan(boosts, 1);
         _holdings = new HoldingsReader(bufferCount, things);
+        _switches = new SwitchesReader(bufferCount, boosts);
         _heldPerThing = new long[things];
+        _onPerBoost = new long[boosts];
     }
```

```csharp change=src/Game.Run/GameReadings.cs
     [Bound]
     public partial RowsOf<ThingRow> Things { get; }
+
+    /// <summary>Every boost the content declares, one row each: whether it is on.</summary>
+    [Bound]
+    public partial RowsOf<BoostRow> Boosts { get; }
```

A `[Bound]` value is the whole of what a widget may show. The compiler writes the plumbing behind these two
marks, and the load checks every binding in the pack against them - so a widget bound to a name the view
model has not is a fault of the content file, with its line, rather than a widget that opens showing nothing.

```csharp change=src/Game.Run/GameReadings.cs
     public ReadOnlySpan<long> HeldPerThing => _heldPerThing;
+
+    /// <summary>
+    /// Whether each boost was on in the last publication, in the order the content declares them. This is
+    /// the copy the screen is drawn from, so a run reports exactly what a player saw.
+    /// </summary>
+    public ReadOnlySpan<long> OnPerBoost => _onPerBoost;
```

Both publications are opened as views of the host, on the thread that owns the world, before its first tick:

```csharp change=src/Game.Run/GameReadings.cs
             () => world.Unsubscribe(GameModule.Holdings),
             this.TakeTheHoldings);
+        host.OpenView(
+            GameModule.Switches,
+            _switches.Handover,
+            () => _switches.Subscribe(world),
+            () => world.Unsubscribe(GameModule.Switches),
+            this.TakeTheSwitches);
     }
```

```csharp change=src/Game.Run/GameReadings.cs
         this.Things.Take(things);
         return moved;
     }
+
+    /// <summary>
+    /// Shows the boosts of the publication at <paramref name="tick"/> and answers how many bound values
+    /// moved. Rows are not bound values of their own, so this moves none: the table reads them itself.
+    /// </summary>
+    /// <param name="tick">The publication's tick, <see cref="NothingPublished"/> before the first.</param>
+    /// <param name="boosts">One row per boost the content declares.</param>
+    public int ShowTheSwitches(long tick, ReadOnlySpan<BoostRow> boosts)
+    {
+        if (tick == _switchesReadAt)
+        {
+            return 0;
+        }
+
+        _switchesReadAt = tick;
+        for (var row = 0; row < boosts.Length; row++)
+        {
+            _onPerBoost[row] = boosts[row].On;
+        }
+
+        this.Boosts.Take(boosts);
+        return 0;
+    }
```

```csharp change=src/Game.Run/GameReadings.cs
         frame.ReportBinding(
             this.ShowTheHoldings(lease.Tick, lease.Rows), this.Things.RowsCompared, rowsRebuilt: 0);
+
+    private void TakeTheSwitches(ViewFrame frame, ViewLease<BoostRow> lease) =>
+        frame.ReportBinding(
+            this.ShowTheSwitches(lease.Tick, lease.Rows), this.Boosts.RowsCompared, rowsRebuilt: 0);
```

The reader's side of a publication is the one place a column of the world becomes rows of a screen, and it
happens on the thread that copies them, at the tick boundary. A frame converts nothing itself:

```csharp change=src/Game.Run/GameReadings.cs
         public void Write(ReadOnlySpan<EntityId> ids, Span<ThingRow> rows) =>
             throw new InvalidOperationException(
                 $"'{GameModule.Holdings}' published entity ids, and the screen reads it as rows of numbers.");
     }
+
+    // The same, for the switches: the column the simulation copied becomes the rows the table shows.
+    private sealed class SwitchesReader : IPublicationWriter<BoostRow>
+    {
+        private readonly Publication<BoostRow> _reader;
+
+        internal SwitchesReader(int bufferCount, int boosts)
+        {
+            this.Handover = new PublicationHandover<BoostRow>(bufferCount, boosts);
+            _reader = new Publication<BoostRow>(this.Handover, this);
+        }
+
+        internal PublicationHandover<BoostRow> Handover { get; }
+
+        internal void Subscribe(World world) => world.Subscribe(GameModule.Switches, _reader);
+
+        public void Write(int column, ReadOnlySpan<long> values, Span<BoostRow> rows)
+        {
+            for (var row = 0; row < values.Length; row++)
+            {
+                rows[row].On = values[row];
+            }
+        }
+
+        public void Write(int column, ReadOnlySpan<Fixed64> values, Span<BoostRow> rows) =>
+            throw new InvalidOperationException(
+                $"Column {column} of '{GameModule.Switches}' was published as a fraction, and the screen "
+                + "reads it as a whole number.");
+
+        public void Write(ReadOnlySpan<EntityId> ids, Span<BoostRow> rows) =>
+            throw new InvalidOperationException(
+                $"'{GameModule.Switches}' published entity ids, and the screen reads it as rows of numbers.");
+    }
 }
```

## The run gives it the rows it needs

How many rows a publication keeps is how many the content declares, which is known only once the content has
loaded - so the view model is built where the world is:

```csharp change=src/Game.Run/GameWorld.cs
     public int Things => Defs.AllOf<ThingDef>().Length;
+
+    /// <summary>How many boosts the content declares, which is how many rows every switches publication has.</summary>
+    public int Boosts => Defs.AllOf<BoostDef>().Length;
```

```csharp change=src/Game.Run/GameRun.cs
         world = new GameWorld(log, seed, jobs);
-        readings = new GameReadings(PublicationHandover<ThingRow>.MinimumBufferCount, world.Things);
+        readings = new GameReadings(
+            PublicationHandover<ThingRow>.MinimumBufferCount, world.Things, world.Boosts);
```

## The widget

No C# says what the screen looks like. The table below is the whole of the change, and a mod may move it,
restyle it, rename its column or take it away:

```json change=src/Game/pack/defs/screens.json
       { "name": "Held", "holds": "whole" },
-      { "name": "Things", "holds": "rows", "columns": { "count": 1 } }
+      { "name": "Things", "holds": "rows", "columns": { "count": 1 } },
+      { "name": "Boosts", "holds": "rows", "columns": { "count": 1 } }
     ]
```

The panel has to grow with it, because another table does not fit in the height it had:

```json change=src/Game/pack/defs/screens.json
     "screen": "game:screen", "kind": "engine:column",
-    "width": { "pixels": 420 }, "height": { "pixels": 220 },
+    "width": { "pixels": 420 }, "height": { "pixels": 320 },
```

```json change=src/Game/pack/defs/screens.json
     "binding": "Things", "rowHeight": { "pixels": 24 }, "height": { "pixels": 120 },
     "columns": [ { "header": "Held", "width": 380 } ]
-  }
+  },
+
+  // One row per boost the content declares, bound to the view model's own name for them. A boost a mod adds
+  // shows up here with no change in C# and none in this file.
+  {
+    "type": "engine:widget", "id": "game:boosts",
+    "screen": "game:screen", "kind": "engine:table", "holder": "game:panel",
+    "binding": "Boosts", "rowHeight": { "pixels": 24 }, "height": { "pixels": 72 },
+    "columns": [ { "header": "On", "width": 380 } ]
+  }
 ]
```

## Prove it

The screen's own tests count the widgets the layout declares and check what the view model makes of a
publication. Both change, so that file now reads:

```csharp file=tests/Game.Tests/ScreenTests.cs
using Economicon.Sim;
using Game.Run;
using NUnit.Framework;

namespace Game.Tests;

/// <summary>
/// The screen as the pack declares it, and what it reads of the game. No test here draws anything: a drawn
/// frame needs a graphics device, and these hold the two halves a device cannot change - the widgets the
/// layout file builds, and the numbers the screen takes from a publication.
/// </summary>
public class ScreenTests
{
    /// <summary>
    /// What <c>src/Game/pack/defs/screens.json</c> declares: the root the engine puts over every screen, the
    /// panel, the two lines of text and the two tables.
    /// </summary>
    private const int WidgetsTheLayoutDeclares = 6;

    /// <summary>The tick a publication carries in these tests, which is any tick but the first.</summary>
    private const long SomeTick = 3;

    private const int Buffers = PublicationHandover<ThingRow>.MinimumBufferCount;

    [Test]
    public void TheScreen_BuiltFromThePack_HoldsEveryWidgetTheLayoutDeclares()
    {
        using var game = GameUnderTest.Create();
        var look = game.Game.OpenTheLook();
        var screen = new GameScreen(look, new GameReadings(Buffers, things: 1, boosts: 1));

        screen.Show();

        Assert.That(screen.Widgets, Is.EqualTo(WidgetsTheLayoutDeclares));
    }

    [Test]
    public void TheReadings_ShownAPublication_CountWhatTheWorldHoldsOfEachThing()
    {
        var readings = new GameReadings(Buffers, things: 2, boosts: 1);
        ThingRow[] published = [new() { Held = 7 }, new() { Held = 9 }];

        readings.ShowTheHoldings(SomeTick, published);

        Assert.Multiple(() =>
        {
            Assert.That(readings.ShownTick, Is.EqualTo(SomeTick));
            Assert.That(readings.Held, Is.EqualTo(7), "the line of text counts the first thing");
            Assert.That(readings.HeldPerThing.ToArray(), Is.EqualTo(new long[] { 7, 9 }));
        });
    }

    // A publication the screen has already taken is taken again by every frame of that tick: a frame after
    // the first of a tick must report nothing as moved, or a screen would restyle and relay out every frame.
    [Test]
    public void TheReadings_ShownTheSameTickTwice_ReportNothingMovedTheSecondTime()
    {
        var readings = new GameReadings(Buffers, things: 1, boosts: 1);
        ThingRow[] published = [new() { Held = 7 }];
        readings.ShowTheHoldings(SomeTick, published);

        var moved = readings.ShowTheHoldings(SomeTick, published);

        Assert.That(moved, Is.Zero);
    }

    // The table of boosts reads the switches publication, and nothing else: this is the test that would fail
    // if the boosts stopped reaching the screen, or reached it in another order than the content declares.
    [Test]
    public void TheReadings_ShownTheSwitches_HoldEveryBoostInTheOrderTheContentDeclaresThem()
    {
        var readings = new GameReadings(Buffers, things: 1, boosts: 3);
        BoostRow[] published = [new() { On = 0 }, new() { On = 1 }, new() { On = 0 }];

        readings.ShowTheSwitches(SomeTick, published);

        Assert.Multiple(() =>
        {
            Assert.That(readings.OnPerBoost.ToArray(), Is.EqualTo(new long[] { 0, 1, 0 }));
            Assert.That(readings.Boosts.RowCount, Is.EqualTo(3));
        });
    }
}
```

```pwsh run
dotnet test Game.slnx
```

## Look at it without opening a window

```pwsh run
dotnet run --project src/Game.Run -- --picture screen.png --ticks 7 --click game:boosts
```

The picture is a file; the line it prints is the whole screen. The new table is in it under the ID the layout
gave it, with a row for the game's one boost and a `0` in it, because nothing has switched the boost on - and
the click the command line aimed at it landed:

```text prints
"id":"game:boosts"
"clicked":"game:boosts","clickRefused":"None"
```

That is the point of a widget ID. An agent reads the screen without seeing it, aims a click by name, and the
run says whether the widget took it - so a screen is as testable as a store.

Next: [a bot](6-a-bot.md).
