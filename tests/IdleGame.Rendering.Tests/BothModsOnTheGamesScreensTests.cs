// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Quality.Tests;
using Economicon.Testing;
using Economicon.UI;
using IdleGame.Presentation;
using IdleGame.Run;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// The game as a player who installed both of its mods sees it: the data mod's restyled screen and a screen
/// the C# mod brings, bound to a view model of the mod's own and reached from the game's own screen
/// (work/m7-idle-mods/goal.md, <i>C# mod</i>). The C# mod is built here the way its readme tells a modder to
/// build it, from the engine's packages alone, because a pack with no assemblies in it is a pack no game can
/// load.
/// </summary>
/// <remarks>
/// Here rather than beside the other mod-build fixtures because the frame below needs a GPU device, which
/// the macOS build server gives only to a program's main thread: this project is the one the macOS gate's
/// solution leaves out (work/m4-gpu-spike, question 3). The case that needs no graphics at all is here too,
/// so the mod is built once for both.
/// </remarks>
[Category("Slow")]
[NonParallelizable]
public sealed partial class BothModsOnTheGamesScreensTests
{
    /// <summary>A window the packs' own 420 by 620 panels fit in, so the frames draw the whole screen.</summary>
    private const int Width = 480;
    private const int Height = 700;

    /// <summary>The screen the C# mod brings, as its own layout file declares it.</summary>
    private const string TheModsScreen = "idle.code:salvage";

    /// <summary>The button on the game's own workshops screen that the C# mod adds to open that screen.</summary>
    private const string TheWayIn = "idle.code:workshops-to-salvage";

    /// <summary>The table on the mod's screen that shows its store.</summary>
    private const string TheHeap = "idle.code:heap";

    /// <summary>The way back out of the mod's screen, which leads to the screen the data mod restyled.</summary>
    private const string TheWayBack = "idle.code:salvage-to-market";

    /// <summary>
    /// The yard, which is the other screen the C# mod brings: a screen with no panel over the workshops the
    /// renderer draws, bound to the game's own view model rather than the mod's.
    /// </summary>
    private const string TheModsYard = "idle.code:yard";

    /// <summary>The button the mod puts on the game's workshops screen to open the yard.</summary>
    private const string TheWayToTheYard = "idle.code:workshops-to-yard";

    /// <summary>The button on the yard that leads back to the screen the game opens on.</summary>
    private const string TheWayOutOfTheYard = "idle.code:yard-to-workshops";

    /// <summary>The style class the data mod patches that screen's widgets to carry.</summary>
    private const string TheModsStyleClass = "market";

    /// <summary>How much scrap the C# mod's own system throws on the heap every tick.</summary>
    private const long ScrapEachTick = 3;

    /// <summary>The folder of the mod's drawing half, which is the half that holds the pack.</summary>
    private const string ScreensFolder = "IdleGameCodeMod.Screens";

    private const string ModFolder = "IdleGameCodeMod";

    private const string ModProject = $"{ScreensFolder}/{ScreensFolder}.csproj";

    // Restoring and compiling two small projects against a local feed takes seconds; three minutes is the
    // allowance for a PC the owner is gaming on.
    private static readonly TimeSpan BuildTimeout = ChildProcessTimeout.Of(TimeSpan.FromMinutes(3));

    private readonly SavesOfItsOwn _saves = new();

    private ScratchFolder _folder = null!;
    private string _codeMod = null!;
    private string _codeModScreens = null!;

    /// <summary>
    /// Copies both halves of the committed C# mod into a folder of a modder's own and builds the half that
    /// holds the pack, which builds the other half with it: what the cases below load is the pack that build
    /// laid out, exactly as a player would install it.
    /// </summary>
    [OneTimeSetUp]
    public async Task BuildTheCommittedCodeModOutsideTheRepositoryAsync()
    {
        var feed = await PackedFeed.OfThisCheckoutAsync();
        _folder = ScratchFolder.CreateOutsideTheRepository();
        _folder.Write(ModRestoreSettings.FileName, ModRestoreSettings.OnlyFrom(feed));
        CopyTheCommittedFolderInto(_folder, ModFolder);
        CopyTheCommittedFolderInto(_folder, ScreensFolder);

        var build = await DotnetBuild.RunAsync(_folder.PathOf(ModProject), BuildTimeout);
        Assert.That(build.ExitCode, Is.Zero, build.Output);
        _codeMod = Path.Combine(
            Path.GetDirectoryName(_folder.PathOf(ModProject))!, "bin", "Debug", "net10.0", "pack");

        // The mod's other pack, which no build lays out: the screen it adds, its wording and the button it
        // puts on the game's own screen. A pack of its own because a load that runs the simulation alone
        // registers no screen def type.
        _codeModScreens = _folder.PathOf(Path.Combine(ScreensFolder, "screens"));
    }

    [OneTimeTearDown]
    public void RemoveWhatTheRunsWrote()
    {
        _folder.Dispose();
        _saves.Dispose();
    }

    /// <summary>
    /// The mod's screen as a player reaches it: the game opens on its own workshops screen, the button the
    /// mod added to it opens the mod's own screen, and that screen shows the mod's store filling, three
    /// units a tick, with nothing taken off it. The bug this catches is a mod's screen that opens empty -
    /// bindings of a view model nothing fills, or a publication nothing subscribed to.
    /// </summary>
    [Test]
    public void Screen_OfTheCodeModReachedFromTheGamesOwn_ShowsTheStoreItsSimulationSideFills()
    {
        using var game = IdleGameRun.Open(
            ALine(IdleGameArguments.DefaultScreen), IdleGameRun.BesideTheProgram);
        WarmedFrame.Warm(game);

        var opened = game.Screens.Click(TheWayIn, game.Frames);

        // Warmed again, which is also the proof that every word of the mod's screen was drawn: the screen
        // says words the game's own screens never said, their glyphs are rasterized on the loading thread
        // that no frame waits for, and Warm fails if a frame never draws the whole screen.
        WarmedFrame.Warm(game);
        var first = TheHeapShownBy(game);
        PlayOn(game);
        var later = TheHeapShownBy(game);

        Assert.Multiple(() =>
        {
            Assert.That(opened, Is.EqualTo(InputRefusal.None), "the mod's own button on the game's screen");
            Assert.That(game.Screens.Screen?.ToString(), Is.EqualTo(TheModsScreen));
            Assert.That(first.OnTheHeap, Is.GreaterThan(0), "the heap the mod's own system fills");
            Assert.That(first.OnTheHeap % ScrapEachTick, Is.Zero, "three units a tick and nothing else");
            Assert.That(first.TakenOut, Is.Zero, "no order has been given");
            Assert.That(later.OnTheHeap, Is.GreaterThan(first.OnTheHeap), "and it fills as the game plays");
        });
    }

    /// <summary>
    /// The yard, which belongs to this mod and not to the game: a game with the mod loaded carries the mod's
    /// own button on the game's own workshops screen, that button opens the mod's yard, and the yard leads
    /// back to the game's screens. The same game with no mod loaded has neither the screen nor the button
    /// (ScreensFromThePackTests), which is what the goal asked for
    /// (goal.md of work/idle-game-polish, <i>Done when</i>).
    /// </summary>
    [Test]
    public void Screen_OfTheYardTheModBrings_IsReachedFromTheGamesOwnScreenAndLeadsBackToIt()
    {
        using var game = IdleGameRun.Open(
            ALine(IdleGameArguments.DefaultScreen), IdleGameRun.BesideTheProgram);
        WarmedFrame.Warm(game);

        var intoTheYard = game.Screens.Click(TheWayToTheYard, game.Frames);
        WarmedFrame.Warm(game);
        var yard = game.Screens.Screen?.ToString();
        var outOfTheYard = game.Screens.Click(TheWayOutOfTheYard, game.Frames);
        WarmedFrame.Warm(game);

        Assert.Multiple(() =>
        {
            Assert.That(intoTheYard, Is.EqualTo(InputRefusal.None), "the mod's own yard button");
            Assert.That(yard, Is.EqualTo(TheModsYard));
            Assert.That(outOfTheYard, Is.EqualTo(InputRefusal.None), "the way back off the mod's yard");
            Assert.That(
                game.Screens.Screen?.ToString(),
                Is.EqualTo(GameScreens.Workshops.ToString()),
                "the yard's own button leads back to the screen the game opens on");
        });
    }

    /// <summary>
    /// What a frame costs with both mods loaded and the C# mod's own screen in front of the player: nothing.
    /// A screen of a pack is refreshed through the same bindings the game's own screens are
    /// (<see cref="ScreenBindings.Refresh"/>) and takes its publication the same way, so a mod's screen may
    /// not put a collection in the middle of play.
    /// </summary>
    [Test]
    public void Frame_WithBothModsOnAndTheCodeModsScreenOpen_AllocatesNoBytesOnTheFrameThread()
    {
        using var game = IdleGameRun.Open(ALine(TheModsScreen), IdleGameRun.BesideTheProgram);
        WarmedFrame.Warm(game);

        var bytes = Allocation.Measure(warmUpRuns: 32, measuredRuns: 32, _ => game.Frame());

        Assert.That(bytes, Is.Zero);
    }

    /// <summary>
    /// Both mods' screens built and driven by widget ID with no graphics at all: no window, no GPU device and
    /// no frame. The packs are opened and read exactly as the game's own program reads them
    /// (<see cref="IdleGameRun.TheContent"/>), the C# mod's screen is built with the bindings that mod handed
    /// over and the data mod's restyled screen with the game's own, and a click by ID reaches a widget of
    /// each. The bug this catches is a screen an agent cannot drive without a display
    /// (.claude/rules/visibility.md).
    /// </summary>
    [Test]
    public void Screens_OfBothModsWithNoGraphics_AreBuiltAndDrivenByWidgetId()
    {
        using var packs = IdleGameRun.OpenThePacks(IdleGameRun.BesideTheProgram, BothMods());
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var content = IdleGameRun.TheContent(packs, log, new InputBindings());
        var tree = new WidgetTree();

        content.Look.Screens.Open(
            tree,
            new NamespacedId(TheModsScreen),
            content.Look.Face,
            GameScreens.PixelSize,
            TheBindingsOfTheCodeMod(content));
        tree.LayOut(Width, Height);
        var onTheModsScreen = tree.Click(TheWayBack, atMilliseconds: 0);
        var heap = tree.IdOf(tree.WidgetOf(TheHeap));

        content.Look.Screens.Open(
            tree,
            new NamespacedId(TheRestyledScreen),
            content.Look.Face,
            GameScreens.PixelSize,
            TheBindingsOfTheGame(content));
        tree.LayOut(Width, Height);
        var onTheRestyledScreen = tree.Click(TheOrderOnIt, atMilliseconds: 0);
        var restyled = tree.StyleClassOf(tree.WidgetOf(TheOrderOnIt));

        Assert.Multiple(() =>
        {
            Assert.That(onTheModsScreen, Is.EqualTo(InputRefusal.None), "a widget of the C# mod's screen");
            Assert.That(heap, Is.EqualTo(TheHeap), "which holds the mod's own store as a table");
            Assert.That(onTheRestyledScreen, Is.EqualTo(InputRefusal.None), "and one of the data mod's");
            Assert.That(restyled, Is.EqualTo(TheModsStyleClass), "restyled by the data mod and no other");
        });
    }

    /// <summary>
    /// Every button of every screen a player with both mods loaded can reach holds its whole label inside
    /// its own box, at each interface size the goal names: the C# mod's two screens, and the game's own
    /// screens with the buttons that mod adds to them. The game's own screens are held to this by
    /// <see cref="ButtonsHoldTheirLabelsTests"/>; this is the same claim for the screens only a mod brings,
    /// laid out here with no graphics because the mod has to be built first
    /// (work/idle-game-polish/goal.md, <i>Readable at a glance</i>).
    /// </summary>
    [TestCase(50)]
    [TestCase(100)]
    [TestCase(200)]
    [TestCase(300)]
    public void Screens_OfBothModsAtAnInterfaceSize_DrawEveryButtonsWholeLabelInsideIt(int percent)
    {
        using var packs = IdleGameRun.OpenThePacks(IdleGameRun.BesideTheProgram, BothMods());
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var content = IdleGameRun.TheContent(packs, log, new InputBindings());

        var cutOff = EveryScreenWithBothMods
            .SelectMany(screen => ButtonsCutOffOn(content, screen, percent))
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(
                ButtonsOn(content, TheModsScreen, percent),
                Is.Not.Empty,
                "the buttons the mod's own screen holds");
            Assert.That(cutOff, Is.Empty, "the buttons whose label does not fit inside them");
        });
    }

    /// <summary>
    /// Every screen of a run with both mods: the game's four, which the C# mod puts buttons on, and the two
    /// that mod brings.
    /// </summary>
    private static string[] EveryScreenWithBothMods =>
    [
        "idle.screens:workshops",
        TheRestyledScreen,
        "idle.screens:upgrades",
        "idle.screens:settings",
        TheModsScreen,
        TheModsYard,
    ];

    // Which buttons of one screen do not hold their label, read out of the copy an agent reads the screen
    // from, with the screen laid out at that interface size in a window that holds its whole panel.
    private static IEnumerable<string> ButtonsCutOffOn(GameContent content, string screen, int percent) =>
        ButtonsOn(content, screen, percent)
            .Where(button => !button.Fits)
            .Select(button => $"{screen} {button.Id}: '{button.Label}'");

    private static (string Id, string Label, bool Fits)[] ButtonsOn(
        GameContent content, string screen, int percent)
    {
        var tree = new WidgetTree();
        content.Look.Screens.Open(
            tree,
            new NamespacedId(screen),
            content.Look.Face,
            GameScreens.PixelSize,
            string.Equals(screen, TheModsScreen, StringComparison.Ordinal)
                ? TheBindingsOfTheCodeMod(content)
                : TheBindingsOfTheGame(content));
        tree.LayOut(Width * percent / 100, Height * percent / 100, UiScale.OfRatio(percent, 100));

        var copy = new ScreenCopy();
        copy.Take(tree, frame: 1);
        return [.. Enumerable.Range(0, copy.Count)
            .Select(at => (
                Id: copy.IdOf(at).ToString(),
                Label: copy.TextOf(at).ToString(),
                Fits: TheFieldOf(copy, at, "labelFits")))
            .Where(button => button.Fits is not null)
            .Select(button => (button.Id, button.Label, Fits: button.Fits!.Value))];
    }

    // One reported field of one widget of the copy, or nothing where that widget's kind reports none: a
    // button is the only kind that says whether its label fits.
    private static bool? TheFieldOf(ScreenCopy copy, int at, string name)
    {
        for (var field = 0; field < copy.FieldCountOf(at); field++)
        {
            var reported = copy.FieldOf(at, field);
            if (reported.Name.SequenceEqual(name))
            {
                return reported.Truth;
            }
        }

        return null;
    }

    // The bindings the C# mod handed the game for its own screen: the one pack of this run that brought any.
    private static ScreenBindings TheBindingsOfTheCodeMod(GameContent content)
    {
        Assert.That(content.ScreenBindings.Length, Is.EqualTo(1), "the C# mod brought the run's only screens");
        return content.ScreenBindings[0].Bindings();
    }

    // The game's own bindings, built the way its own screens are built (GameScreens.Show).
    private static ScreenBindings TheBindingsOfTheGame(GameContent content)
    {
        var readings = IdleGameRun.TheReadings(content.Defs);
        return ScreenBindings.Of(
            ViewModelType.Of<GameReadings>(GameScreens.View),
            new BoundValues<GameReadings>(readings),
            text: readings.Text,
            truth: readings.Truth,
            rows: readings.Rows,
            gives: readings.Give,
            whole: readings.Whole,
            point: readings.FixedPoint,
            texts: content.Look.Texts);
    }

    // The heap as the frame last drew it, read out of the widget tree a client reads: the one row of the
    // mod's table, its two cells the two counts its publication carries.
    private static (long OnTheHeap, long TakenOut) TheHeapShownBy(IdleGameRun game)
    {
        using var json = JsonDocument.Parse(game.Screens.TreeAsJson(game.Frames)!);
        var table = json.RootElement.GetProperty("widgets").EnumerateArray()
            .Single(widget => string.Equals(
                widget.GetProperty("id").GetString(), TheHeap, StringComparison.Ordinal));
        var cells = table.GetProperty("rows").GetProperty("rows").EnumerateArray().Single()
            .GetProperty("cells").EnumerateArray().Select(cell => cell.GetString()!).ToArray();
        return (
            long.Parse(cells[0], CultureInfo.InvariantCulture),
            long.Parse(cells[1], CultureInfo.InvariantCulture));
    }

    // Draws frames until the world has run further than it had, so the heap the mod fills has grown. Bounded
    // the way a warm-up is: a simulation that published nothing more is a failure with a tick count in it,
    // not a test that never ends.
    private static void PlayOn(IdleGameRun game)
    {
        var from = game.Readings.ShownTick;
        var waited = Stopwatch.StartNew();
        while (game.Readings.ShownTick <= from + 1)
        {
            if (waited.Elapsed >= Program.LongestPlay)
            {
                Assert.Fail(
                    $"the world published no tick past {from + 1} in {Program.LongestPlay}: "
                    + $"tick {game.Tick}, {game.Frames} frames drawn");
            }

            game.Frame();
        }

        game.Frame();
    }

    // A line that shows one screen of a new game, with the slots and the player folder of this test and the
    // game's own save timer off, so nothing is written behind the test's back.
    private IdleGameArguments ALine(string screen) =>
        new(IdleGameArguments.FewestTicks,
            IdleGameArguments.DefaultSeed,
            Width,
            Height,
            Report: null,
            _saves.Folder,
            AutosaveSeconds: 0,
            Screen: screen,
            PlayerFolder: _saves.Player,
            Mods: BothMods());

    private static void CopyTheCommittedFolderInto(ScratchFolder folder, string name)
    {
        var committed = Path.Combine(Worktree.Root, "samples", name);
        foreach (var file in Directory.EnumerateFiles(committed, "*", SearchOption.AllDirectories))
        {
            var within = Path.GetRelativePath(committed, file);
            if (within.Split(Path.DirectorySeparatorChar).Any(part => part is "bin" or "obj"))
            {
                continue;
            }

            var copy = folder.PathOf(Path.Combine(name, within));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }
}
