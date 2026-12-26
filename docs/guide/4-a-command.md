# 4. A command

A test can write a store directly. A game cannot. Everything that changes a world from outside it - a click,
a key, a bot, another player, a replay - comes in as a **command**: a type, a payload of bytes, the player it
came from and the tick it is meant for.

That is not ceremony. It is what makes a run repeatable: the same content, the same seed and the same
commands give the same world, here, on another machine, and a year from now out of a saved command log.

A command is three pieces: what one use of it is told (its payload), what it does (an **action**, which
validates first and then changes the world), and the line that ties the two together.

## What the command is told

```csharp file=src/Game/BoostSwitch.cs
using System.Runtime.InteropServices;
using Economicon.Core;

namespace Game;

/// <summary>
/// What one use of the switch-a-boost command is told: which boost, and whether it is being switched on.
/// The mark writes both halves of its byte format into the build, and those bytes are what a command really
/// carries - so the payload a window writes is the payload a replay, a save or another machine reads back.
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct BoostSwitch(int Boost, bool On);
```

A payload is a plain value of fixed-size fields, and nothing else: no strings, no lists, no references to
objects. It has to mean the same thing on every machine that reads it.

## What it does

```csharp file=src/Game/SwitchingBoost.cs
using Economicon.Sim;

namespace Game;

/// <summary>
/// Switching one boost on or off: the only way the world's boosts change. Whether it may happen is decided
/// here, inside the simulation, so a command from a window, a test, a bot or another machine is judged by
/// exactly the same rule.
/// </summary>
internal sealed class SwitchingBoost(TableStore switches) : IAction<BoostSwitch>
{
    private readonly ActionVerdict _noSuchBoost = ActionVerdict.RejectedBecause(GameModule.NoSuchBoost);

    public ActionVerdict Validate(in SystemContext context, in BoostSwitch input) =>
        input.Boost >= 0 && input.Boost < switches.RowCount ? ActionVerdict.Accepted : _noSuchBoost;

    public void Apply(in SystemContext context, in BoostSwitch input) =>
        switches.Write<long>(GameModule.BoostOn)[input.Boost] = input.On ? 1 : 0;
}
```

`Validate` reads the world and changes nothing; `Apply` is called only for an input `Validate` has just
accepted. Keeping them apart is what lets the engine refuse a command the same way on every machine instead
of half-applying it on one.

A refusal carries a reason of your own - `game:no-such-boost` - which comes back to whoever sent the command
and shows up in the run's own report. "Nothing happened" is never an answer.

## Tying them together

```csharp change=src/Game/GameModule.cs
     public static readonly NamespacedId Boosting = new("game:boosting");
+
+    /// <summary>The command that switches one boost on or off.</summary>
+    public static readonly NamespacedId SwitchBoost = new("game:switch-boost");
+
+    /// <summary>Why switching a boost the content does not hold is refused.</summary>
+    public static readonly NamespacedId NoSuchBoost = new("game:no-such-boost");
```

```csharp change=src/Game/GameModule.cs
                 Reads = [Boosts],
                 Writes = [Stock],
             });
+
+        // What anything outside the world may ask of a tick. The command type is the only way in: a window,
+        // a test, a bot, a replay and another player's machine all hand in the same bytes.
+        var switching = builder.AddAction(
+            new ActionDeclaration<BoostSwitch>(SwitchBoost, new SwitchingBoost(switches))
+            {
+                Writes = [Boosts],
+            });
+        builder.AddCommandType(SwitchBoost, switching, BoostSwitch.Read);
```

`BoostSwitch.Read` is the reader the mark on the payload generated. The engine calls it on the bytes of every
command of this type, wherever they came from, and refuses a payload that does not read - so bad bytes off a
wire can never reach your action.

## Prove it

```csharp file=tests/Game.Tests/BoostCommandTests.cs
using Economicon.Core;
using NUnit.Framework;

namespace Game.Tests;

/// <summary>
/// The switch-a-boost command, used the way everything outside a world uses one: submitted for a tick, and
/// judged by the action before that tick applies it. These tests would fail if the command stopped reaching
/// the store, or if it stopped refusing a boost the content does not hold.
/// </summary>
public class BoostCommandTests
{
    /// <summary>The thing the game's own pack declares, and the only boost over it.</summary>
    private static readonly NamespacedId FirstThing = new("game:first-thing");

    private const int FirstBoost = 0;

    /// <summary>What the pack's own boost adds while it is on.</summary>
    private const long Added = 2;

    [Test]
    public void AWorldToldToSwitchItsBoostOn_GainsTheBoostsNumberAsWellFromThatTickOn()
    {
        using var game = GameUnderTest.Create();

        Switch(game, FirstBoost, on: true);
        game.Advance(ticks: 10);

        Assert.That(game.Held(FirstThing), Is.EqualTo((game.GainedPerTick(FirstThing) + Added) * 10));
    }

    [Test]
    public void AWorldToldToSwitchABoostTheContentDoesNotHold_IsRefusedAndGainsWhatItDidBefore()
    {
        using var game = GameUnderTest.Create();

        Switch(game, boost: 7, on: true);
        game.Advance(ticks: 10);

        Assert.That(game.Held(FirstThing), Is.EqualTo(game.GainedPerTick(FirstThing) * 10));
    }

    [Test]
    public void AWorldToldToSwitchItsBoostOnAndOffAgain_GainsWhatItDidBefore()
    {
        using var game = GameUnderTest.Create();

        Switch(game, FirstBoost, on: true);
        game.Advance(ticks: 1);
        Switch(game, FirstBoost, on: false);
        game.Advance(ticks: 1);

        Assert.That(
            game.Held(FirstThing),
            Is.EqualTo((game.GainedPerTick(FirstThing) * 2) + Added));
    }

    // Two runs given the same commands at the same ticks are the same run. This is the property commands
    // exist for, and the one to test for every command you add.
    [Test]
    public void TwoRunsGivenTheSameCommandAtTheSameTick_EndOnTheSameStateHash()
    {
        using var once = GameUnderTest.Create();
        using var again = GameUnderTest.Create();

        Switch(once, FirstBoost, on: true);
        Switch(again, FirstBoost, on: true);
        once.Advance(ticks: 20);
        again.Advance(ticks: 20);

        Assert.That(once.StateHash(), Is.EqualTo(again.StateHash()));
    }

    // What a host, a bot or another machine does: hand the world a command for the tick about to run. The
    // sequence number is the command's place among that player's own, which is what keeps two commands of
    // one tick in one order everywhere.
    private static void Switch(GameUnderTest game, int boost, bool on) =>
        game.Game.World.Submit(
            GameModule.SwitchBoost,
            playerSlot: 0,
            game.Game.World.Tick,
            sequence: 0,
            new BoostSwitch(boost, on),
            BoostSwitch.Write);
}
```

```pwsh run
dotnet test Game.slnx
```

## Where you are

Your game now has all four pieces every game on this engine is made of:

| Piece | Yours |
|-------|-------|
| Content | `game:thing`, `game:boost`, and the files declaring them |
| State | `game:stock`, `game:boosts` |
| Mechanism | `game:gaining`, `game:boosting` |
| A way in from outside | `game:switch-boost` |

Everything else - a screen that shows it, a bot that plays it, a save that remembers it, a mod that changes
it - is built on those four, and none of them needs a fifth idea.

```pwsh run
pwsh -NoProfile -File scripts/check.ps1
```

Next: [on the screen](5-on-the-screen.md).
