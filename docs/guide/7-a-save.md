# 7. A save

A save is a copy of the world's stores, the tick it is on, and a note of what built it. Writing one costs the
world's thread one copy and nothing else: the compressing and the writing happen somewhere else, so a save
never stops a tick and never stops a frame.

Nothing in your game has to be taught to be saved. Stores are saved because they are stores.

## The engine half

```xml change=src/Game.Run/Game.Run.csproj
     <ProjectReference Include="$(EngineRoot)src/Economicon.Host/Economicon.Host.csproj" />
+    <!-- Saves, and the replays and command logs built on the same format. A simulation assembly may not
+         reference this either: writing a file is a host's job. -->
+    <ProjectReference Include="$(EngineRoot)src/Economicon.Persistence/Economicon.Persistence.csproj" />
```

## What a save says it needs

A save that loaded into content it was not made for would be worse than a save that refused: the numbers
would land in rows that mean something else. So a save carries a **fingerprint** of the content behind it -
every pack, its version, the modules and the hash of the whole load - and your game takes one when it loads
its packs:

```csharp change=src/Game.Run/GameWorld.cs
     /// <summary>The defs the game's content came to, which name the rows of its stores.</summary>
     public DefDatabase Defs { get; }
+
+    /// <summary>
+    /// What built this world's content: its packs and their versions, its modules, and a hash of the whole
+    /// load. A save records this and refuses to load into content it does not match.
+    /// </summary>
+    public ContentFingerprint Fingerprint { get; }
```

```csharp change=src/Game.Run/GameWorld.cs
         IModule[] simulation = [new GameModule()];
+
+        // Of the modules the world is built from, which are the ones a save's own head names.
+        Fingerprint = this.TheFingerprintOf(content, simulation);
         World = new WorldBuilder(simulation)
```

```csharp change=src/Game.Run/GameWorld.cs
     private ContentLoad Loaded()
     {
-        IModule[] modules = [new GameModule(), new GameScreensModule()];
+        var modules = TheModulesTheContentIsReadAgainst();
         return ContentLoad.Of(
```

```csharp change=src/Game.Run/GameWorld.cs
             _texts.Load,
             _screens.Load);
     }
+
+    // Every module the content is read against: the simulation's own, and the one that says what fields a
+    // screen file has. Named in one place, because the load and the fingerprint of that load have to agree.
+    private static IModule[] TheModulesTheContentIsReadAgainst() =>
+        [new GameModule(), new GameScreensModule()];
+
+    // What built this world's content, taken while the packs are still open: the fingerprint is of the packs
+    // as much as of the defs they loaded into. The modules it names are the simulation's, because those are
+    // the modules a save's head carries - a save and a game can only be compared on what both of them say.
+    private ContentFingerprint TheFingerprintOf(ContentLoad content, IReadOnlyList<IModule> simulation) =>
+        ContentFingerprint.Of(
+            content,
+            _packs,
+            ModuleDefTypes.Of(TheModulesTheContentIsReadAgainst()),
+            [.. simulation.Select(module => new FingerprintedModule(module.Id, module.Version))],
+            []);
 }
```

## Writing one and reading it back

```csharp file=src/Game.Run/GameSave.cs
using Economicon.Core;
using Economicon.Persistence;

namespace Game.Run;

/// <summary>
/// The game's saves: a copy of every store, the tick the world stands on and the fingerprint of the content
/// that built it, written to one file and read back into a world of the same shape.
/// </summary>
/// <remarks>
/// A save is bytes from outside the program, so everything that can be wrong with one - a file that is not a
/// save, a save of a game that had other modules, a save of other content - becomes a message naming what
/// was wrong, and never a stack trace out of a reader.
/// </remarks>
public static class GameSave
{
    /// <summary>Writes a save of <paramref name="game"/> to <paramref name="path"/>.</summary>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    public static void Write(GameWorld game, string path)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(path);
        using var file = File.Create(path);
        SaveWriter.Write(
            file,
            new SaveContents
            {
                // The copy of the stores, taken at this tick boundary. Everything else in the save is a note
                // about what the copy is of.
                Snapshot = WorldSnapshot.Of(game.World),
                Modules = SavedModule.AllOf(game.World),
                Stores = SavedStoreVersion.AllOf(game.World),
                Content = game.Fingerprint,
            });
    }

    /// <summary>
    /// Reads the save at <paramref name="path"/> into <paramref name="game"/>, which carries on from the tick
    /// the save was taken at.
    /// </summary>
    /// <exception cref="ArgumentNullException">Either argument is null.</exception>
    /// <exception cref="InvalidOperationException">
    /// The file is not a save this game can load, or was made with other content than this game has.
    /// </exception>
    public static void Load(GameWorld game, string path)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(path);
        using var file = File.OpenRead(path);
        try
        {
            // The head first, and nothing written into the world until it agrees: a save of other content
            // would otherwise put its numbers in rows that mean something else before anybody noticed.
            var head = SaveReader.ReadMetadata(file, new SaveReadLimits());
            if (head.Content?.ReasonItDiffersFrom(game.Fingerprint) is { } reason)
            {
                throw new InvalidOperationException(
                    $"'{path}' was made with other content than this game is running: {reason}");
            }

            file.Position = 0;
            SaveReader.Load(file, game.World, new SaveReadLimits());
        }
        catch (ByteFormatException badBytes)
        {
            throw new InvalidOperationException($"'{path}' is not a save this game can load.", badBytes);
        }
    }
}
```

`SavedModule.AllOf` and `SavedStoreVersion.AllOf` ask the world itself what it is made of, so a module, a
store or a column you add tomorrow is in the save with no line changed here. A store may also declare a
version and a step that brings an older save's rows up to it - which is how a save outlives a change to your
game - and until it does, every store is at version 1.

## On the command line

```csharp change=src/Game.Run/Program.cs
 /// dotnet run --project src/Game.Run -- --ticks 100 --bot
+/// dotnet run --project src/Game.Run -- --ticks 100 --bot --save game.save
+/// dotnet run --project src/Game.Run -- --ticks 10 --load game.save
 /// dotnet run --project src/Game.Run -- --window
```

```csharp change=src/Game.Run/Program.cs
     private const string Usage =
         "Usage: game-run [--ticks <n>] [--bot] [--window | --picture <file.png>] [--size <width>x<height>] "
-        + "[--click <widget>]";
+        + "[--click <widget>] [--save <file>] [--load <file>]";
```

```csharp change=src/Game.Run/Program.cs
         using var game = new GameWorld(log, Seed);
+        if (asked.Load is { } loadFrom)
+        {
+            GameSave.Load(game, loadFrom);
+        }
+
         if (asked.Bot)
```

```csharp change=src/Game.Run/Program.cs
             game.Advance(asked.Ticks);
         }
 
+        if (asked.Save is { } saveTo)
+        {
+            GameSave.Write(game, saveTo);
+        }
+
         return new GameReport(game.World.Tick, game.Holdings(), null);
```

The command line has nine options now, and the game's own check refuses a method this long and this branchy
- the same rule the engine holds itself to. So the parsing splits in two, by whether an option carries a
value after it:

```csharp change=src/Game.Run/Program.cs
             Click: null,
-            Bot: false);
+            Bot: false,
+            Save: null,
+            Load: null);
         for (var at = 0; at < args.Length; at++)
         {
-            switch (args[at])
-            {
-                case "--window":
-                    asked = asked with { Window = true };
-                    break;
-                case "--bot":
-                    asked = asked with { Bot = true };
-                    break;
-                case "--ticks" when WholeAbove(Next(args, at)) is { } ticks:
-                    asked = asked with { Ticks = ticks };
-                    at++;
-                    break;
-                case "--picture" when Next(args, at) is { Length: > 0 } file:
-                    asked = asked with { Picture = file };
-                    at++;
-                    break;
-                case "--click" when Next(args, at) is { Length: > 0 } widget:
-                    asked = asked with { Click = widget };
-                    at++;
-                    break;
-                case "--size" when SizeOf(Next(args, at)) is { } size:
-                    asked = asked with { Width = size.Width, Height = size.Height };
-                    at++;
-                    break;
-                default:
-                    return null;
-            }
+            if (WithTheFlag(asked, args[at]) is { } flagged)
+            {
+                asked = flagged;
+                continue;
+            }
+
+            if (WithTheValue(asked, args[at], Next(args, at)) is { } given)
+            {
+                asked = given;
+                at++;
+                continue;
+            }
+
+            return null;
         }
 
         // A window and a picture are two different things. A bot is a third: it owns the ticks, which a
         // host that draws owns itself, so neither pair is a command line this program takes.
         var drawn = asked.Window || asked.Picture is not null;
         return (asked.Window && asked.Picture is not null) || (asked.Bot && drawn) ? null : asked;
     }
+
+    // An option that is simply on, or null where the word is not one of those.
+    private static Asked? WithTheFlag(Asked asked, string word) => word switch
+    {
+        "--window" => asked with { Window = true },
+        "--bot" => asked with { Bot = true },
+        _ => null,
+    };
+
+    // An option and the word after it, or null where the word is not such an option or what follows it is
+    // not what that option takes. A missing or wrong value is a usage error, never a quiet default.
+    private static Asked? WithTheValue(Asked asked, string word, string? value) => word switch
+    {
+        "--ticks" when WholeAbove(value) is { } ticks => asked with { Ticks = ticks },
+        "--picture" when value is { Length: > 0 } => asked with { Picture = value },
+        "--click" when value is { Length: > 0 } => asked with { Click = value },
+        "--size" when SizeOf(value) is { } size => asked with { Width = size.Width, Height = size.Height },
+        "--save" when value is { Length: > 0 } => asked with { Save = value },
+        "--load" when value is { Length: > 0 } => asked with { Load = value },
+        _ => null,
+    };
```

```csharp change=src/Game.Run/Program.cs
     /// <param name="Bot">Whether a bot plays the run, which only a run with nothing on screen takes.</param>
+    /// <param name="Save">Where to write a save when the run is over, or null to write none.</param>
+    /// <param name="Load">A save to read before the run starts, or null to start a new game.</param>
     private readonly record struct Asked(
-        int Ticks, bool Window, string? Picture, int Width, int Height, string? Click, bool Bot);
+        int Ticks,
+        bool Window,
+        string? Picture,
+        int Width,
+        int Height,
+        string? Click,
+        bool Bot,
+        string? Save,
+        string? Load);
```

A loaded game is loaded before the first tick runs and a save is written after the last, so both happen
between ticks - which is where everything that is not the simulation belongs.

## Prove it

```csharp file=tests/Game.Tests/SaveTests.cs
using Economicon.Core;
using Game.Run;
using NUnit.Framework;

namespace Game.Tests;

/// <summary>
/// A save of this game, written and read back. The world the save is read into is a second world of the same
/// game, built from nothing, so what these tests prove is that the save carries the state and not that two
/// halves of one run share memory.
/// </summary>
public class SaveTests
{
    /// <summary>The thing the game's own pack declares, and the one boost over it.</summary>
    private static readonly NamespacedId FirstThing = new("game:first-thing");

    /// <summary>What the pack's own boost adds while it is on.</summary>
    private const long Added = 2;

    private const int TicksBeforeTheSave = 20;
    private const int TicksAfterIt = 10;

    // The state the guide says a loaded game finds: the counts the save was taken at, the tick it was taken
    // on, and the boost still on - which only shows up in the ticks after the load gaining the boost's number
    // as well. This is the test that would fail if a store stopped reaching the save, or reached it in
    // another order than the world keeps it.
    [Test]
    public void AGameLoadedFromASaveOfABotsRun_CarriesOnFromTheTickAndTheCountsTheSaveWasTakenAt()
    {
        var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, "round-trip.save");
        long saved;
        using (var played = GameUnderTest.Create())
        {
            new BoostBot(played.Game).Play(TicksBeforeTheSave);
            saved = played.Held(FirstThing);
            GameSave.Write(played.Game, path);
        }

        using var loaded = GameUnderTest.Create();
        GameSave.Load(loaded.Game, path);
        var onTheTickItWasTakenAt = loaded.Held(FirstThing);
        loaded.Advance(TicksAfterIt);

        Assert.Multiple(() =>
        {
            Assert.That(onTheTickItWasTakenAt, Is.EqualTo(saved), "the counts the save was taken at");
            Assert.That(loaded.Game.World.Tick, Is.EqualTo(TicksBeforeTheSave + TicksAfterIt));
            Assert.That(
                loaded.Held(FirstThing),
                Is.EqualTo(saved + ((loaded.GainedPerTick(FirstThing) + Added) * TicksAfterIt)),
                "the boost the bot switched on is still on in the loaded world");
        });
    }

    // Bytes from outside the program are untrusted, whatever they came from: a file that is not a save says
    // so and names itself, rather than throwing a reader's own exception at whoever opened it.
    [Test]
    public void AFileThatIsNotASave_IsRefusedNamingTheFile()
    {
        var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, "not-a-save.save");
        File.WriteAllText(path, "this is not a save at all");
        using var game = GameUnderTest.Create();

        var refused = Assert.Throws<InvalidOperationException>(() => GameSave.Load(game.Game, path));

        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain("not-a-save.save"));
            Assert.That(game.Game.World.Tick, Is.Zero, "nothing was read into the world");
        });
    }

    // A save made over content the game no longer has is refused by the fingerprint, before a byte of it
    // reaches a store. Here the save is of a world the test pack of page 6 patched; the game without that
    // pack holds the same stores, so nothing but the fingerprint could tell the two apart.
    [Test]
    public void ASaveMadeOverAnotherPack_IsRefusedByAGameWithoutIt_SayingWhatDiffers()
    {
        var path = Path.Combine(TestContext.CurrentContext.WorkDirectory, "other-content.save");
        using (var withThePack = GameUnderTest.Create(GameUnderTest.PackOf("breaking-boost")))
        {
            GameSave.Write(withThePack.Game, path);
        }

        using var withoutIt = GameUnderTest.Create();

        var refused = Assert.Throws<InvalidOperationException>(() => GameSave.Load(withoutIt.Game, path));

        Assert.Multiple(() =>
        {
            Assert.That(refused.Message, Does.Contain("other content"));
            Assert.That(withoutIt.Game.World.Tick, Is.Zero, "nothing was read into the world");
        });
    }
}
```

```pwsh run
dotnet test Game.slnx
```

## Save a run and carry it on

```pwsh run
dotnet run --project src/Game.Run -- --ticks 20 --bot --save game.save
dotnet run --project src/Game.Run -- --ticks 10 --load game.save
```

```json prints
{"ticks":30,"holds":[{"id":"game:first-thing","label":"first thing","count":90}],"screen":null}
```

Read that line twice. The second run played ten ticks and says it is on tick **30**, because it started on
the tick the save was taken at. And the ten ticks it played gained three each, not one - so the boost the
bot switched on in the first run was still on in the second. State and tick both came out of the file.

Next: [a mod over your game](8-a-mod.md).
