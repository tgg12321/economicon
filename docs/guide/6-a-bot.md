# 6. A bot

A bot is a player with no hands. It reads the world, decides, and hands commands in through the same door a
window does - so the run it plays is a run you can replay, and nothing in your game has to know whether a
person or a program is at the other end.

That is also why a bot is worth having before anything else: it plays for hours while you sleep. Which raises
the question this page is really about. **If it goes wrong at tick 400,000, what tells you?**

## A rule the world is held to

An **invariant** is a rule about the state of the world, checked after every tick. It reads; it never writes.
If it finds the rule broken, the tick fails with the rule's name, the tick number and the invariant's own
words - and the run stops there, rather than carrying on and putting the damage in a save.

Your game has had one rule all along without saying it: a thing's count only ever goes up.

```csharp change=src/Game/GameModule.cs
     public static readonly NamespacedId Boosting = new("game:boosting");
+
+    /// <summary>The rule the world is held to: no thing's count ever falls from one tick to the next.</summary>
+    public static readonly NamespacedId StockNeverFalls = new("game:stock-never-falls");
```

```csharp change=src/Game/GameModule.cs
         builder.AddPublication(
             new PublicationDeclaration(Switches, new PublishedColumn(Boosts, BoostOn)) { Reads = [Boosts] });
+
+        // The rule, with a row of its own to remember the tick before by. A world checks its rules after
+        // every tick unless its host says otherwise, so nothing else has to be switched on.
+        builder.AddInvariant(
+            new InvariantDeclaration(StockNeverFalls, new StockNeverFalling(stock, new long[things.Length]))
+            {
+                Reads = [Stock],
+            });
```

```csharp change=src/Game/GameModule.cs
                 counts[row] = checked(counts[row] + added[boost].AddedPerTick);
             }
         }
     }
+
+    // The rule: no row of the stock is below what it was after the tick before. It keeps last tick's counts
+    // in an array it was given at registration and compares against them, so a check costs one pass over the
+    // rows and allocates nothing - which a rule checked every tick has to do as much as a system does.
+    private sealed class StockNeverFalling(TableStore stock, long[] after) : IInvariant
+    {
+        public void Check(in InvariantContext context)
+        {
+            var counts = stock.Read<long>(StockCount);
+            for (var row = 0; row < counts.Length; row++)
+            {
+                if (counts[row] < after[row])
+                {
+                    // Only on the way to failing, so the happy path still allocates nothing. Invariant
+                    // formatting, like every other, says the same thing in every region.
+                    context.Fail(FormattableString.Invariant(
+                        $"Row {row} of '{Stock}' fell from {after[row]} to {counts[row]}."));
+                }
+
+                after[row] = counts[row];
+            }
+        }
+    }
 }
```

A rule that reads a store declares it, exactly as a system does. The world then knows the check may run after
the systems that write that store, and never in the middle of them.

## The bot

```csharp file=src/Game.Run/BoostBot.cs
using Mercator.Sim;

namespace Game.Run;

/// <summary>
/// A player with no window: every tick, it switches on any boost that is off. It decides from what it can
/// read of the world from outside - a store may be read there, only never written - and acts the one way
/// anything outside a world acts, by handing a command in for the tick about to run.
/// </summary>
/// <remarks>
/// The bot owns the loop here because in a run with no window nothing else does. With a window the host owns
/// the ticks and a bot only submits; the commands are the same either way, which is the whole point of them.
/// </remarks>
public sealed class BoostBot
{
    /// <summary>The player this bot is. One machine's own player is slot 0.</summary>
    public const int PlayerSlot = 0;

    private readonly GameWorld _game;
    private readonly TableStore _switches;

    // The bot's place in its own stream of commands. Two commands of one tick from one player are ordered by
    // this, which is what keeps them in one order on every machine.
    private long _sequence;

    /// <summary>Plays <paramref name="game"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="game"/> is null.</exception>
    public BoostBot(GameWorld game)
    {
        ArgumentNullException.ThrowIfNull(game);
        _game = game;
        _switches = (TableStore)game.World.GetStore(GameModule.Boosts);
    }

    /// <summary>How many commands the bot has handed in.</summary>
    public long Switched { get; private set; }

    /// <summary>Plays <paramref name="ticks"/> ticks, deciding before each of them.</summary>
    public void Play(int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            this.Decide();
            _game.World.Advance();
        }
    }

    // What the bot wants of the tick about to run. Reading the store from out here is allowed and writing it
    // is not, which is exactly the line a command crosses for it.
    private void Decide()
    {
        var on = _switches.Read<long>(GameModule.BoostOn);
        for (var boost = 0; boost < on.Length; boost++)
        {
            if (on[boost] != 0)
            {
                continue;
            }

            _game.World.Submit(
                GameModule.SwitchBoost,
                PlayerSlot,
                _game.World.Tick,
                _sequence++,
                new BoostSwitch(boost, On: true),
                BoostSwitch.Write);
            this.Switched++;
        }
    }
}
```

## Playing it from the command line

```csharp change=src/Game.Run/Program.cs
 /// dotnet run --project src/Game.Run -- --ticks 100
+/// dotnet run --project src/Game.Run -- --ticks 100 --bot
 /// dotnet run --project src/Game.Run -- --window
```

```csharp change=src/Game.Run/Program.cs
     private const string Usage =
-        "Usage: game-run [--ticks <n>] [--window | --picture <file.png>] [--size <width>x<height>] "
+        "Usage: game-run [--ticks <n>] [--bot] [--window | --picture <file.png>] [--size <width>x<height>] "
         + "[--click <widget>]";
```

```csharp change=src/Game.Run/Program.cs
         using var game = new GameWorld(log, Seed);
-        game.Advance(asked.Ticks);
+        if (asked.Bot)
+        {
+            new BoostBot(game).Play(asked.Ticks);
+        }
+        else
+        {
+            game.Advance(asked.Ticks);
+        }
+
         return new GameReport(game.World.Tick, game.Holdings(), null);
```

```csharp change=src/Game.Run/Program.cs
         var asked = new Asked(
-            TicksByDefault, Window: false, Picture: null, WidthByDefault, HeightByDefault, Click: null);
+            TicksByDefault,
+            Window: false,
+            Picture: null,
+            WidthByDefault,
+            HeightByDefault,
+            Click: null,
+            Bot: false);
```

```csharp change=src/Game.Run/Program.cs
                 case "--window":
                     asked = asked with { Window = true };
                     break;
+                case "--bot":
+                    asked = asked with { Bot = true };
+                    break;
```

```csharp change=src/Game.Run/Program.cs
-        return asked.Window && asked.Picture is not null ? null : asked;
+        // A window and a picture are two different things. A bot is a third: it owns the ticks, which a
+        // host that draws owns itself, so neither pair is a command line this program takes.
+        var drawn = asked.Window || asked.Picture is not null;
+        return (asked.Window && asked.Picture is not null) || (asked.Bot && drawn) ? null : asked;
     }
```

```csharp change=src/Game.Run/Program.cs
     /// <param name="Click">A widget to click before the picture is taken, by its ID, or null to click none.</param>
+    /// <param name="Bot">Whether a bot plays the run, which only a run with nothing on screen takes.</param>
     private readonly record struct Asked(
-        int Ticks, bool Window, string? Picture, int Width, int Height, string? Click);
+        int Ticks, bool Window, string? Picture, int Width, int Height, string? Click, bool Bot);
```

## Content the game did not ship

A rule is only worth having if something can break it, and the thing most likely to break this one is content
- a boost whose number is below zero takes stock away instead of adding to it. Your game can be handed a pack
beside its own, so a test can give it exactly that:

```csharp change=src/Game.Run/GameWorld.cs
     /// <summary>Builds a world of this game's module over this game's content, with a scheduler of its own.</summary>
     /// <exception cref="ArgumentNullException"><paramref name="log"/> is null.</exception>
     /// <exception cref="InvalidOperationException">The game's own pack has a fault, named with its file and line.</exception>
-    public GameWorld(JsonLinesLog log, ulong seed)
-        : this(log, seed, new JobScheduler(threadCount: 1), jobsAreMine: true)
+    public GameWorld(JsonLinesLog log, ulong seed, params string[] morePacks)
+        : this(log, seed, new JobScheduler(threadCount: 1), jobsAreMine: true, morePacks)
     {
     }
```

```csharp change=src/Game.Run/GameWorld.cs
-    public GameWorld(JsonLinesLog log, ulong seed, JobScheduler jobs)
-        : this(log, seed, jobs, jobsAreMine: false)
+    public GameWorld(JsonLinesLog log, ulong seed, JobScheduler jobs, params string[] morePacks)
+        : this(log, seed, jobs, jobsAreMine: false, morePacks)
     {
     }
```

```csharp change=src/Game.Run/GameWorld.cs
-    private GameWorld(JsonLinesLog log, ulong seed, JobScheduler jobs, bool jobsAreMine)
+    private GameWorld(JsonLinesLog log, ulong seed, JobScheduler jobs, bool jobsAreMine, string[] morePacks)
     {
         ArgumentNullException.ThrowIfNull(log);
         ArgumentNullException.ThrowIfNull(jobs);
+        ArgumentNullException.ThrowIfNull(morePacks);
```

```csharp change=src/Game.Run/GameWorld.cs
-        _packs = PackSet.Open([GamePack.Folder]);
+        _packs = PackSet.Open([GamePack.Folder, .. morePacks]);
+        if (!_packs.Ok)
+        {
+            throw new InvalidOperationException(
+                "A pack this game was given could not be opened:" + Environment.NewLine
+                + string.Join(Environment.NewLine, _packs.Errors.Select(fault => "  " + fault)));
+        }
+
         var content = this.Loaded();
```

The game's own pack goes first and the rest follow it. Which one wins where two say something about the same
def is not the order they were named in: a pack declares what it depends on and the load works the order out
from that, the same way on every machine.

Nothing about this is for tests. It is the door every mod comes in through, and the last page of this guide
walks through it.

```json file=tests/Game.Tests/packs/breaking-boost/pack.json
{
  // A pack no game ships: it patches the game's own boost so that the boost takes stock away instead of
  // adding to it. The tests load it over the game's content to show what the game's own rules do with
  // content that breaks them.
  "id": "breaking",
  "version": "1.0.0",
  "gameVersions": "(,)",
  "dependencies": ["game"],
  "carriesCode": false
}
```

```json file=tests/Game.Tests/packs/breaking-boost/defs/changes.json
// One change to one field of one def. `patch` leaves every other field of the boost as the game declared it,
// which is how a mod changes a number without having to repeat the def.
[
  {
    "type": "game:boost",
    "id": "game:first-boost",
    "patch": { "addedPerTick": -5 }
  }
]
```

```xml change=tests/Game.Tests/Game.Tests.csproj
     <ProjectReference Include="../../src/Game.Run/Game.Run.csproj" />
     <ProjectReference Include="$(EngineRoot)src/Mercator.Testing/Mercator.Testing.csproj" />
   </ItemGroup>
+  <ItemGroup>
+    <!-- The test packs travel beside the test binaries, so a test names one by folder and the load reads it
+         exactly as it reads a pack a player installed. -->
+    <Content Include="packs/**/*.json" CopyToOutputDirectory="PreserveNewest"
+             Link="packs/%(RecursiveDir)%(Filename)%(Extension)" />
+  </ItemGroup>
 </Project>
```

```csharp change=tests/Game.Tests/GameUnderTest.cs
-    internal static GameUnderTest Create()
+    /// <summary>
+    /// A world of this game, over its own content and whatever <paramref name="morePacks"/> name beside it.
+    /// </summary>
+    internal static GameUnderTest Create(params string[] morePacks)
     {
         var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
-        return new GameUnderTest(log, new GameWorld(log, Seed));
+        return new GameUnderTest(log, new GameWorld(log, Seed, morePacks));
     }
+
+    /// <summary>The folder of the test pack <paramref name="name"/>, beside the test binaries.</summary>
+    internal static string PackOf(string name) => Path.Combine(AppContext.BaseDirectory, "packs", name);
```

## Prove it

```csharp file=tests/Game.Tests/BotTests.cs
using Mercator.Core;
using Mercator.Sim;
using Game.Run;
using NUnit.Framework;

namespace Game.Tests;

/// <summary>
/// The bot playing with nothing on screen, and the rule that watches it. The bot reaches the world only
/// through commands, so what it plays is a run anything else could have played - and the rule is what says so
/// at tick 400,000 as loudly as at tick 1.
/// </summary>
public class BotTests
{
    /// <summary>The thing the game's own pack declares, and the one boost over it.</summary>
    private static readonly NamespacedId FirstThing = new("game:first-thing");

    /// <summary>What the pack's own boost adds while it is on.</summary>
    private const long Added = 2;

    private const int Ticks = 20;

    // The bot switches the boost on before the first tick runs, so every tick gains the boost's number as
    // well as the thing's own. This is the test that would fail if the bot stopped reaching the world.
    [Test]
    public void TheBot_PlayingAWorldWithNothingOnScreen_SwitchesTheBoostOnAndTheWorldGainsMore()
    {
        using var game = GameUnderTest.Create();
        var bot = new BoostBot(game.Game);

        bot.Play(Ticks);

        Assert.Multiple(() =>
        {
            Assert.That(bot.Switched, Is.EqualTo(1), "it has nothing left to switch on after the first tick");
            Assert.That(
                game.Held(FirstThing),
                Is.EqualTo((game.GainedPerTick(FirstThing) + Added) * Ticks),
                "a command is submitted for the tick about to run, so the first tick is boosted too");
        });
    }

    // What a bot is for: two runs of one seed given the same bot are one run. A bot that read a clock, a
    // random number of its own or anything else outside the world would fail here and nowhere else.
    [Test]
    public void TwoRunsOfOneSeed_PlayedByTheSameBot_EndOnTheSameStateHash()
    {
        using var once = GameUnderTest.Create();
        using var again = GameUnderTest.Create();

        new BoostBot(once.Game).Play(Ticks);
        new BoostBot(again.Game).Play(Ticks);

        Assert.That(once.StateHash(), Is.EqualTo(again.StateHash()));
    }

    // The rule, bitten. Content the game did not ship turns its own boost into something that takes stock
    // away; the bot switches it on, as it switches on any boost; and the tick that follows stops the run
    // naming the rule and the tick. Without the rule the run would carry on into negative numbers and the
    // first anybody knew of it would be a save nobody could play.
    [Test]
    public void AWorldOverAPackWhoseBoostTakesStockAway_StopsTheTickNamingTheRuleAndTheTick()
    {
        using var game = GameUnderTest.Create(GameUnderTest.PackOf("breaking-boost"));
        var bot = new BoostBot(game.Game);

        var broken = Assert.Throws<InvariantFailedException>(() => bot.Play(ticks: 3));

        Assert.Multiple(() =>
        {
            Assert.That(
                broken.Failures.Select(failure => failure.Invariant),
                Does.Contain(GameModule.StockNeverFalls));
            Assert.That(
                broken.Tick,
                Is.Zero,
                "the very first tick: the bot's command lands in the tick it was submitted for");
            Assert.That(broken.Message, Does.Contain("fell from"));
        });
    }
}
```

```pwsh run
dotnet test Game.slnx
```

## Watch it play

```pwsh run
dotnet run --project src/Game.Run -- --ticks 20 --bot
```

```json prints
{"ticks":20,"holds":[{"id":"game:first-thing","label":"first thing","count":60}],"screen":null}
```

Twenty of the thing from the ticks themselves, and forty more from the boost the bot switched on before the
first tick and left on. Without `--bot` the same twenty ticks come to twenty, and that difference is the
whole of what a bot is: commands, and nothing else.

Next: [a save](7-a-save.md).
