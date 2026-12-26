# 8. A mod over your game

Everything your game is made of went in through the path a mod uses. This page is where that stops being a
claim: you are going to change the game's numbers, add a boost it never had, and watch the bot play with both
- without opening a single file of the game.

## Where mods go

A player's mods are folders. Your game is given one folder that holds them, and loads every pack inside it
beside its own:

```csharp change=src/Game.Run/Program.cs
 /// dotnet run --project src/Game.Run -- --ticks 10 --load game.save
+/// dotnet run --project src/Game.Run -- --ticks 100 --bot --mods mods
 /// dotnet run --project src/Game.Run -- --window
```

```csharp change=src/Game.Run/Program.cs
     private const string Usage =
         "Usage: game-run [--ticks <n>] [--bot] [--window | --picture <file.png>] [--size <width>x<height>] "
-        + "[--click <widget>] [--save <file>] [--load <file>]";
+        + "[--click <widget>] [--save <file>] [--load <file>] [--mods <folder>]";
```

```csharp change=src/Game.Run/Program.cs
         "--load" when value is { Length: > 0 } => asked with { Load = value },
+        "--mods" when value is { Length: > 0 } => asked with { Mods = value },
         _ => null,
     };
```

```csharp change=src/Game.Run/Program.cs
     /// <param name="Load">A save to read before the run starts, or null to start a new game.</param>
+    /// <param name="Mods">A folder whose every folder is a pack to load, or null to load none.</param>
     private readonly record struct Asked(
         int Ticks,
         bool Window,
         string? Picture,
         int Width,
         int Height,
         string? Click,
         bool Bot,
         string? Save,
-        string? Load);
+        string? Load,
+        string? Mods);
```

```csharp change=src/Game.Run/Program.cs
             Save: null,
-            Load: null);
+            Load: null,
+            Mods: null);
```

```csharp change=src/Game.Run/Program.cs
     private static string? Next(string[] args, int at) => at + 1 < args.Length ? args[at + 1] : null;
+
+    // Every pack in the mods folder, in one order. The order a file system lists a folder in is not a
+    // promise anybody made, and the content a game loaded has to be the same content on every machine, so
+    // the folders are sorted here and nowhere else. A folder that is not there is said so rather than
+    // thrown at whoever typed it.
+    private static string[] ThePacksIn(string? mods) => mods switch
+    {
+        null => [],
+        _ when Directory.Exists(mods) => [.. Directory.GetDirectories(mods).Order(StringComparer.Ordinal)],
+        _ => throw new InvalidOperationException($"This game has no mods folder at '{mods}'."),
+    };
```

```csharp change=src/Game.Run/Program.cs
         using var log = new JsonLinesLog(logTo, world: 1, LogLevel.Information);
-        using var game = new GameWorld(log, Seed);
+        using var game = new GameWorld(log, Seed, ThePacksIn(asked.Mods));
```

A window loads them too, because a mod a window cannot load is not a mod:

```csharp change=src/Game.Run/Program.cs
     private static GameReport Drawn(Asked asked, Stream logTo)
     {
-        using var game = GameRun.Open(logTo, Seed, asked.Width, asked.Height, asked.Window);
+        using var game = GameRun.Open(
+            logTo, Seed, asked.Width, asked.Height, asked.Window, ThePacksIn(asked.Mods));
```

```csharp change=src/Game.Run/GameRun.cs
     /// <param name="inAWindow">Whether a window opens. Without one the frames are drawn offscreen.</param>
+    /// <param name="morePacks">Packs to load beside the game's own, a folder each.</param>
     /// <exception cref="InvalidOperationException">
     /// The game's own content has a fault, or the screen's font could not be read.
     /// </exception>
-    public static GameRun Open(Stream logTo, ulong seed, int width, int height, bool inAWindow)
+    public static GameRun Open(
+        Stream logTo, ulong seed, int width, int height, bool inAWindow, params string[] morePacks)
```

```csharp change=src/Game.Run/GameRun.cs
             OrderPayloadBytes,
-            jobs => TheGame(log, seed, host, jobs, out world, out readings));
+            jobs => TheGame(log, seed, morePacks, host, jobs, out world, out readings));
```

```csharp change=src/Game.Run/GameRun.cs
     private static SessionPort TheGame(
         JsonLinesLog log,
         ulong seed,
+        string[] morePacks,
         GameHost host,
         JobScheduler jobs,
         out GameWorld world,
         out GameReadings readings)
     {
-        world = new GameWorld(log, seed, jobs);
+        world = new GameWorld(log, seed, jobs, morePacks);
```

That is the last line of C# this guide asks you to write. Everything below is content.

## The mod

Two files, in a folder your game has never heard of:

```json file=mods/more-boosts/pack.json
{
  // A mod of the game. It brings no code of its own - nothing below needs any - so a player installs it by
  // putting this folder in the game's mods folder and nothing else happens.
  "id": "more",
  "version": "1.0.0",
  // Which versions of the game it works with. "(,)" is every version; a real mod narrows it.
  "gameVersions": "(,)",
  // The pack it changes things in. The load works the order out from this, so a mod never has to be
  // installed in a particular place in a list.
  "dependencies": ["game"],
  "carriesCode": false
}
```

```json file=mods/more-boosts/defs/boosts.json
// What the mod does to the game's boosts: makes the game's own worth more, and adds one of its own. Both go
// through the same operations any pack uses on any other pack's content.
[
  // `patch` changes the fields it names and leaves the rest of the def exactly as the game declared it.
  {
    "type": "game:boost",
    "id": "game:first-boost",
    "patch": { "addedPerTick": 5 }
  },

  // `add` brings a def that did not exist. Its ID begins with this pack's own name, because the part before
  // the colon says who declared it - and it points at the game's thing, because a mod may name the game's
  // content freely.
  {
    "type": "game:boost",
    "id": "more:second-boost",
    "add": {
      "label": "second boost",
      "thing": "game:first-thing",
      "addedPerTick": 3
    }
  }
]
```

The whole vocabulary is `add`, `patch`, `replace` and `remove`, and every kind of content in your game
answers all four from the day the kind exists. Nothing in the game had to be written for it.

## Watch it

```pwsh run
dotnet run --project src/Game.Run -- --ticks 20 --bot --mods mods
```

```json prints
{"ticks":20,"holds":[{"id":"game:first-thing","label":"first thing","count":180}],"screen":null}
```

Twenty ticks came to 180 instead of 60. One of the thing per tick, five from the boost the mod made worth
more, and three from the boost the mod invented - and the bot switched *both* on, because the bot was written
against however many boosts the content declares and has no idea one of them is new.

The store grew a row too, which is why nothing had to be told about it: the store's rows are the boosts the
content declares, and the screen's table is bound to the same list.

```pwsh run
dotnet run --project src/Game.Run -- --picture with-the-mod.png --ticks 7 --mods mods
```

```text prints
"id":"game:boosts"
"rows":{"total":2,"from":0,"limit":50,"rows":[{"row":0,"cells":["0"],"cellsFit":[true]},{"row":1,"cells":["0"],"cellsFit":[true]}]
```

Two rows where there was one, in a picture drawn from a layout nobody changed. Both read `0`, because this
run had no bot in it to switch them on.

## What the mod could not do

It could not break the world. The rule from page 6 is still checked after every tick, and a mod whose boost
took stock away would stop the run on its first tick, naming the rule and the mod's own numbers - rather than
quietly running a game into negative counts.

It could not change a save behind your back either. A save made with this mod records that the pack `more`
version 1.0.0 was loaded, so a game without the mod refuses it before a byte reaches a store, and says what
is missing:

```text aside
dotnet run --project src/Game.Run -- --ticks 5 --bot --mods mods --save modded.save
dotnet run --project src/Game.Run -- --ticks 1 --load modded.save

'modded.save' was made with other content than this game is running: the pack list differs:
pack 'more' 1.0.0 here and pack 'more' missing in the other fingerprint.
```

That is the whole bargain: content is wide open, and the rules are not.

## Check it all

```pwsh run
dotnet test Game.slnx
pwsh -NoProfile -File scripts/check.ps1
```

## Where you are

You have written a game with every piece a game on this engine has:

| Piece | Yours |
|-------|-------|
| Content | `game:thing`, `game:boost` |
| State | `game:stock`, `game:boosts` |
| Mechanism | `game:gaining`, `game:boosting` |
| A way in from outside | `game:switch-boost` |
| A rule it is held to | `game:stock-never-falls` |
| What a screen reads | `game:holdings`, `game:switches` |
| A screen | `game:screen` and the widgets under it |
| A player with no hands | the bot |
| A file it comes back from | the save |
| Content it never saw | the mod |

None of them needed a trick, a hook or a second path. Add the next thing the same way: content in the pack, a
store and a system for what the world remembers and does, a command for anything from outside, a rule for
what must always be true, a publication and a widget for what a player sees - and a test for each, because
the test is how you know your game still works while an agent changes it.

The engine itself has a map of its own: [Parts of the engine](parts-of-the-engine.md) lists each part,
what it is for, where the engine's own sample game uses it, and which `econ` command shows it.

And when the engine has moved on and you want what it gained, [Updating the engine](updating-the-engine.md)
says where the version your game is checked against is written, how to move it, and what to do when the move
turns your game red.
