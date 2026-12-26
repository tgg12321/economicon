// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Core;
using Economicon.Quality.Tests;
using Economicon.Testing;
using Economicon.UI;
using IdleGame.Presentation;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// The game's screens as the running program really shows them: every widget, colour, label and number comes
/// from the base pack's own layout, theme and text files, the screen reads back as a widget tree, and a
/// click aimed by widget ID reaches the simulation (work/m7-idle-game/goal.md, *Moddability*, and
/// .claude/rules/visibility.md).
/// </summary>
/// <remarks>
/// Each test opens a GPU device and some read the allocation counter, so the fixture runs on its own.
/// </remarks>
[TestFixture]
[NonParallelizable]
public class ScreensFromThePackTests
{
    /// <summary>
    /// A window the pack's own panel fits in, so the frames really draw every widget rather than clipping
    /// most of them away. The panel is 420 by 620 pixels (the pack's screens.json).
    /// </summary>
    private const string PanelWindow = "480x700";

    /// <summary>
    /// The margin the panel class of the pack's theme leaves on every side of a panel, in pixels (the
    /// pack's themes.json). Nothing a panel holds may be drawn closer to its edge than this.
    /// </summary>
    private const int TheMarginOfAPanel = 8;

    /// <summary>One good, kind of workshop and upgrade of each the committed pack holds.</summary>
    private const int TheRowsOfThePack = 3;

    // A number with a point and exactly two places after it, which is what a price read as money is.
    private const string ToTwoPlaces = @"^\d+\.\d\d$";

    /// <summary>
    /// The language the committed pack words the game in and every line falls back to, which is the one a
    /// player who chose none is shown.
    /// </summary>
    private const string TheGamesOwnLanguage = "en";

    /// <summary>Every screen the committed pack declares, which is where a player's commands must be.</summary>
    private static readonly NamespacedId[] TheScreensOfThePack =
    [
        GameScreens.Workshops,
        GameScreens.Market,
        GameScreens.Upgrades,
        GameScreens.Settings,
    ];

    /// <summary>The good the first workshop makes and the kind the buy button buys, the first row of each.</summary>
    private const int TheFirstGood = 0;
    private const int TheFirstKind = 0;

    /// <summary>
    /// The columns of a kind's row, in the order <see cref="KindRow"/> lays them out: the name content gave
    /// it comes first, so its numbers start at the column after.
    /// </summary>
    private const int Standing = 1;
    private const int NextCost = 2;

    /// <summary>
    /// How many frames a test draws while it waits for the world to publish. The world ticks on its own
    /// thread at its own rate, so this bounds a test that would otherwise draw for ever on a world that
    /// cannot tick at all.
    /// </summary>
    private const int MostFramesWaitedFor = 100_000;

    /// <summary>
    /// A pack of this test's own that gives a good, a kind of workshop and an upgrade a name longer than one
    /// cell holds, handed to the run as the folder a player would install.
    /// </summary>
    private static string TheLongNames =>
        Path.Combine(Worktree.Root, "tests", "IdleGame.Rendering.Tests", "packs", "long-names");

    private readonly SavesOfItsOwn _saves = new();

    private string _root = string.Empty;

    [OneTimeTearDown]
    public void RemoveTheSaves() => _saves.Dispose();

    [SetUp]
    public void MakeAContentRootOfItsOwn() =>
        _root = Path.Combine(Path.GetTempPath(), $"economicon-idle-screens-{Guid.NewGuid():N}");

    [TearDown]
    public void RemoveTheContentRoot()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    /// <summary>
    /// The workshops screen as the program shows it: a widget tree built from the pack's layout file alone,
    /// worded by the pack's text file, coloured by its theme, with the rows the simulation published in the
    /// table and a stable ID on every widget a player uses.
    /// </summary>
    [Test]
    public void Run_OfTheGame_ShowsTheWorkshopsScreenBuiltFromThePacksOwnFiles()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            ["--ticks", "2", "--size", PanelWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player], output, error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        using var json = JsonDocument.Parse(output.ToString());
        var shown = json.RootElement.GetProperty("screen");
        var tree = shown.GetProperty("tree");
        Assert.Multiple(() =>
        {
            Assert.That(shown.GetProperty("screen").GetString(), Is.EqualTo("idle.screens:workshops"));
            Assert.That(shown.GetProperty("look").GetString(), Is.EqualTo("idle.screens:dusk"));
            Assert.That(shown.GetProperty("language").GetString(), Is.EqualTo(TheGamesOwnLanguage));
            Assert.That(shown.GetProperty("widgets").GetInt32(), Is.Positive, "the screen holds no widget");
            Assert.That(shown.GetProperty("glyphsDrawn").GetInt32(), Is.Positive, "no text was drawn");
            Assert.That(shown.GetProperty("sprites").GetInt32(), Is.Positive, "the screen drew nothing");

            // The wordings come from the pack's text file, not from the game's code.
            Assert.That(TextOf(tree, "idle.screens:workshops-heading"), Is.EqualTo("Workshops"));
            Assert.That(TextOf(tree, "idle.screens:buy-workshop"), Is.EqualTo("Build a workshop"));

            // The purse is the pack's own wording with the game's number put in its place.
            Assert.That(TextOf(tree, "idle.screens:workshops-purse"), Is.EqualTo("Coins: 0"));

            // How far the game has got carrying on the time it was away, and the button that stops it, are
            // written on this screen and are on it only while there is something to carry on
            // (work/m7-idle-game/plan.json, T13). This is a new game, which was away no time at all, so the
            // screen shows neither: CarryingOnFromASaveTests reads both on a game picked up from a save.
            Assert.That(ShownOf(tree, "idle.screens:carrying-on"), Is.False);
            Assert.That(ShownOf(tree, "idle.screens:stop-carrying-on"), Is.False);

            // The rows are the simulation's, one per kind of workshop the pack declares.
            Assert.That(RowsOf(tree, "idle.screens:kinds"), Is.EqualTo(TheRowsOfThePack));

            // And the way off the screen is a button of the file too, naming the screen it opens.
            Assert.That(OpensOf(tree, "idle.screens:workshops-to-market"), Is.EqualTo("idle.screens:market"));
            Assert.That(
                OpensOf(tree, "idle.screens:workshops-to-upgrades"), Is.EqualTo("idle.screens:upgrades"));
            Assert.That(
                OpensOf(tree, "idle.screens:workshops-to-settings"), Is.EqualTo("idle.screens:settings"));
        });
    }

    /// <summary>
    /// The upgrades screen beside the other two, built from the same pack's files: what each upgrade costs
    /// and whether it is bought, the two purchases a player makes there, and the ways back to the rest.
    /// </summary>
    [Test]
    public void Run_AskedForTheUpgradesScreen_ShowsItBuiltFromThePacksOwnFiles()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            [
                "--ticks", "2", "--size", PanelWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player,
                "--screen", "idle.screens:upgrades",
            ],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        using var json = JsonDocument.Parse(output.ToString());
        var shown = json.RootElement.GetProperty("screen");
        var tree = shown.GetProperty("tree");
        Assert.Multiple(() =>
        {
            Assert.That(shown.GetProperty("screen").GetString(), Is.EqualTo("idle.screens:upgrades"));
            Assert.That(shown.GetProperty("look").GetString(), Is.EqualTo("idle.screens:dusk"));
            Assert.That(shown.GetProperty("glyphsDrawn").GetInt32(), Is.Positive, "no text was drawn");
            Assert.That(TextOf(tree, "idle.screens:upgrades-heading"), Is.EqualTo("Upgrades"));
            Assert.That(TextOf(tree, "idle.screens:upgrades-purse"), Is.EqualTo("Coins: 0"));
            Assert.That(TextOf(tree, "idle.screens:buy-upgrade"), Is.EqualTo("Buy the upgrade"));
            Assert.That(TextOf(tree, "idle.screens:restart"), Is.EqualTo("Start over"));
            Assert.That(RowsOf(tree, "idle.screens:upgrades-table"), Is.EqualTo(TheRowsOfThePack));
            Assert.That(
                OpensOf(tree, "idle.screens:upgrades-to-workshops"), Is.EqualTo("idle.screens:workshops"));
        });
    }

    /// <summary>
    /// A game with no mod loaded has the four screens of its own pack and no way to a fifth: the yard is a
    /// screen a sample mod adds, so a plain game declares none and no button of its screens opens one
    /// (goal.md of work/idle-game-polish, <i>Done when</i>). BothModsOnTheGamesScreensTests reads the yard
    /// off the same game with that mod loaded.
    /// </summary>
    [Test]
    public void Run_OfAGameWithNoModLoaded_DeclaresNoYardAndPutsNoYardButtonOnItsScreens()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            ["--ticks", "2", "--size", PanelWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player, "--screen", "idle.code:yard"],
            output,
            error);

        // The refusal names the screen asked for and then lists the ones the packs really declare, so what
        // it declares is read from the second half alone.
        var refused = error.ToString();
        var declared = refused[(refused.IndexOf("They declare:", StringComparison.Ordinal) + 1)..];
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.CheckFailed), output.ToString());
            Assert.That(refused, Does.Contain("idle.code:yard"), "the screen asked for");
            foreach (var screen in TheScreensOfThePack)
            {
                Assert.That(declared, Does.Contain(screen.ToString()), "a screen of the game's own pack");
            }

            Assert.That(
                declared,
                Does.Not.Contain("yard"),
                "the game's own packs still declare a yard of their own");
        });
    }

    /// <summary>
    /// No widget of the four screens opens the yard either, so a player of a plain game is never shown a way
    /// to a screen that is not there.
    /// </summary>
    [TestCase(IdleGameArguments.DefaultScreen)]
    [TestCase("idle.screens:market")]
    [TestCase("idle.screens:upgrades")]
    [TestCase("idle.screens:settings")]
    public void Run_OfAScreenWithNoModLoaded_HoldsNoButtonOpeningAYard(string screen)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            ["--ticks", "2", "--size", PanelWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player, "--screen", screen],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        using var json = JsonDocument.Parse(output.ToString());
        var ids = json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets")
            .EnumerateArray()
            .Select(widget => widget.GetProperty("id").GetString()!)
            .ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(ids, Is.Not.Empty, "the screen holds no widget");
            Assert.That(
                ids.Where(id => id.EndsWith("-to-yard", StringComparison.Ordinal)),
                Is.Empty,
                "a plain game shows a way to a yard no pack declares");
        });
    }

    /// <summary>
    /// Every command a player of this game gives has a button bound to it on one of the pack's screens, so
    /// nothing of the game can be done only from a command line (work/m7-idle-game/goal.md, <i>Playable by
    /// hand</i>). Fails when a command loses its widget, naming the one that cannot be reached.
    /// </summary>
    [Test]
    public void Screens_OfThePack_HaveAWidgetBoundToEveryCommandAPlayerGives()
    {
        using var game = IdleGameRun.Open(
            AGameShowing(IdleGameArguments.DefaultScreen), IdleGameRun.BesideTheProgram);
        WarmedFrame.Warm(game);

        var bound = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var screen in TheScreensOfThePack)
        {
            game.Screens.Show(screen);
            WarmedFrame.Warm(game);
            bound.UnionWith(CommandsBoundOn(game));
        }

        Assert.That(
            string.Join(", ", bound),
            Is.EqualTo(string.Join(", ", GameReadings.BoundCommandNames.Split(", ").Order(StringComparer.Ordinal))),
            "a command of the game has no widget bound to it on any screen of the pack");
    }

    /// <summary>
    /// The market screen the same way, with the price chart the pack's layout file declares and the price
    /// the simulation published in the wording its text file gives.
    /// </summary>
    [Test]
    public void Run_AskedForTheMarketScreen_ShowsItWithThePriceChartFromThePacksOwnFiles()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            ["--ticks", "2", "--size", PanelWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player, "--screen", "idle.screens:market"],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        using var json = JsonDocument.Parse(output.ToString());
        var shown = json.RootElement.GetProperty("screen");
        var tree = shown.GetProperty("tree");
        Assert.Multiple(() =>
        {
            Assert.That(shown.GetProperty("screen").GetString(), Is.EqualTo("idle.screens:market"));
            Assert.That(shown.GetProperty("look").GetString(), Is.EqualTo("idle.screens:dusk"));
            Assert.That(shown.GetProperty("glyphsDrawn").GetInt32(), Is.Positive, "no text was drawn");
            Assert.That(TextOf(tree, "idle.screens:market-heading"), Is.EqualTo("Market"));
            Assert.That(TextOf(tree, "idle.screens:sell"), Is.EqualTo("Sell a unit"));
            Assert.That(
                TextOf(tree, "idle.screens:market-price"),
                Does.StartWith("A unit sells for "),
                "the price wording did not reach the screen");
            Assert.That(RowsOf(tree, "idle.screens:goods"), Is.EqualTo(TheRowsOfThePack));
            Assert.That(KindOf(tree, "idle.screens:price-chart"), Is.EqualTo("engine:line-chart"));
        });
    }

    /// <summary>
    /// Every row of the three tables names what it is, in the label the content gives that good, kind of
    /// workshop or upgrade: the name is a column of the pack's own layout file, filled from the defs the
    /// load read, so a player can tell one row from the next. The bug this catches is a table of bare
    /// numbers, which is what the three screens showed before (work/idle-game-polish/goal.md, <i>Done when</i>).
    /// </summary>
    [TestCase("idle.screens:workshops", "idle.screens:kinds", "digsite", "pressworks", "toolworks")]
    [TestCase("idle.screens:market", "idle.screens:goods", "ore", "plate", "tool")]
    [TestCase("idle.screens:upgrades", "idle.screens:upgrades-table", "better tools", "bigger batches", "better prices")]
    public void Run_OfATableOfThePack_NamesEveryRowAsTheContentLabelsIt(
        string screen, string table, string first, string second, string third)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            ["--ticks", "2", "--size", PanelWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player, "--screen", screen],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        using var json = JsonDocument.Parse(output.ToString());
        var tree = json.RootElement.GetProperty("screen").GetProperty("tree");

        Assert.That(NamesOf(tree, table), Is.EquivalentTo(new[] { first, second, third }));
    }

    /// <summary>
    /// The market reads as money: the price above the table and the price column both show two decimal
    /// places, which the pack writes in its own wording and its own column, and the places below the second
    /// are rounded into it rather than cut. The bug this catches is the ten decimal places the market showed
    /// before (work/idle-game-polish/goal.md, <i>Done when</i>: "Numbers read as money").
    /// </summary>
    [Test]
    public void Run_OfTheMarketScreen_ShowsEveryPriceToTwoPlaces()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            ["--ticks", "2", "--size", PanelWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player, "--screen", "idle.screens:market"],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        using var json = JsonDocument.Parse(output.ToString());
        var tree = json.RootElement.GetProperty("screen").GetProperty("tree");
        var reading = json.RootElement.GetProperty("readings").GetProperty("shownPrice").GetRawText();
        Assert.Multiple(() =>
        {
            Assert.That(TextOf(tree, "idle.screens:market-price"), Does.Match(@"^A unit sells for \d+\.\d\d$"));
            Assert.That(PricesOf(tree, "idle.screens:goods"), Is.All.Matches(Does.Match(ToTwoPlaces)));

            // The rounding is the screen's alone: the reading the game published behind those cells still
            // carries the places the simulation worked the price out to.
            Assert.That(reading, Does.Match(@"^\d+\.\d{3,}$"));
        });
    }

    /// <summary>
    /// A name content makes longer than one cell of a table holds is cut where the cell ends, so the
    /// characters past it are never carried into the row and can never be drawn over the number beside them.
    /// The bug this catches is a pack whose long label runs across the cells to its right.
    /// </summary>
    [TestCase("idle.screens:market", "idle.screens:goods", "ore from the very deepest of the old pits")]
    [TestCase("idle.screens:workshops", "idle.screens:kinds", "digsite dug deeper than any other one here")]
    [TestCase("idle.screens:upgrades", "idle.screens:upgrades-table", "better tools than any smith has ever made")]
    public void Run_OfATableWhoseContentNamesARowPastTheCell_CutsThatNameAtTheColumn(
        string screen, string table, string label)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            [
                "--ticks", "2", "--size", PanelWindow, "--saves", _saves.Folder,
                "--player-folder", _saves.Player, "--screen", screen, "--mod", TheLongNames,
            ],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        using var json = JsonDocument.Parse(output.ToString());
        var tree = json.RootElement.GetProperty("screen").GetProperty("tree");

        Assert.Multiple(() =>
        {
            Assert.That(label, Has.Length.GreaterThan(CellWords.CharactersPerCell), "the label was not long");
            Assert.That(
                NamesOf(tree, table), Does.Contain(label[..CellWords.CharactersPerCell]).And.Not.Contain(label));
        });
    }

    /// <summary>
    /// A panel screen hides the yard behind it: the column the pack writes with the panel class is painted
    /// in the backdrop that class names, which the tree reports so an agent can tell a panel apart from a
    /// container that draws nothing of its own (work/panel-look/goal.md, <i>Done when</i>).
    /// </summary>
    [TestCase("idle.screens:workshops", "idle.screens:workshops-panel")]
    [TestCase("idle.screens:market", "idle.screens:market-panel")]
    [TestCase("idle.screens:upgrades", "idle.screens:upgrades-panel")]
    [TestCase("idle.screens:settings", "idle.screens:settings-panel")]
    public void Run_OfAPanelScreen_PaintsOutTheYardBehindThePanel(string screen, string panel)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            ["--ticks", "2", "--size", PanelWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player, "--screen", screen],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        using var json = JsonDocument.Parse(output.ToString());
        var tree = json.RootElement.GetProperty("screen").GetProperty("tree");
        Assert.That(
            PaintsABackdrop(WidgetOf(tree, panel)),
            Is.True,
            $"'{panel}' paints nothing of its own, so the yard shows through its text");
    }

    /// <summary>
    /// Everything a panel holds is laid out inside the margin the panel class leaves on every side, so no
    /// text, table or button of the game starts at the panel's own edge.
    /// </summary>
    [TestCase("idle.screens:workshops", "idle.screens:workshops-panel")]
    [TestCase("idle.screens:market", "idle.screens:market-panel")]
    [TestCase("idle.screens:upgrades", "idle.screens:upgrades-panel")]
    [TestCase("idle.screens:settings", "idle.screens:settings-panel")]
    public void Run_OfAPanelScreen_KeepsWhatThePanelHoldsAMarginFromItsEdge(string screen, string panel)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            ["--ticks", "2", "--size", PanelWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player, "--screen", screen],
            output,
            error);

        Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
        using var json = JsonDocument.Parse(output.ToString());
        var widgets = json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets")
            .EnumerateArray().ToArray();
        var panelAt = Array.FindIndex(
            widgets, widget => string.Equals(widget.GetProperty("id").GetString(), panel, StringComparison.Ordinal));
        Assert.That(panelAt, Is.Not.Negative, $"the screen holds no widget called '{panel}'");

        // Only what the screen is showing: a widget one of the game's own readings hides is laid out nowhere
        // at all, and a box of nothing at the screen's own corner is no breach of the panel's margin.
        var held = widgets
            .Where(widget => widget.GetProperty("parent").GetInt32() == panelAt
                && widget.GetProperty("shown").GetBoolean())
            .ToArray();
        var onTheEdge = held
            .Where(widget => !AMarginInside(widgets[panelAt], widget))
            .Select(widget => widget.GetProperty("id").GetString());

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.Not.Empty, "the panel holds nothing");
            Assert.That(onTheEdge, Is.Empty, "the widgets the panel's margin does not keep off its edge");
        });
    }

    /// <summary>
    /// A screen no pack declares is refused by name, and the refusal says which screens the packs do declare
    /// so an agent driving the game without a window can ask for one of them instead.
    /// </summary>
    [Test]
    public void Run_AskedForAScreenNoPackDeclares_IsRefusedAndNamesTheOnesThereAre()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            ["--ticks", "1", "--size", PanelWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player, "--screen", "idle.screens:nowhere"],
            output,
            error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.CheckFailed));
            Assert.That(error.ToString(), Does.Contain("idle.screens:nowhere"));
            Assert.That(error.ToString(), Does.Contain("idle.screens:workshops"));
            Assert.That(error.ToString(), Does.Contain("idle.screens:market"));
        });
    }

    /// <summary>
    /// A click aimed by widget ID is a player's click: the pointer lands in the middle of the button the
    /// pack's layout gave that ID, the command its entry names reaches the simulation, a workshop is built
    /// and the purse the screen shows falls by what it cost.
    /// </summary>
    /// <remarks>
    /// Slow: the world has to tick a recipe's worth of ticks before there is ore to sell, and selling it is
    /// how the purse comes to hold what a workshop costs.
    /// </remarks>
    [Test]
    [Category("Slow")]
    public void Click_OfTheBuyButtonByItsId_BuildsAWorkshopAndTheScreenShowsThePurseFall()
    {
        using var game = IdleGameRun.Open(
            AGameShowing(IdleGameArguments.DefaultScreen), IdleGameRun.BesideTheProgram);
        WarmedFrame.Warm(game);
        var cost = game.Readings.Kinds.Whole(TheFirstKind, NextCost);
        var standing = game.Readings.Kinds.Whole(TheFirstKind, Standing);
        EarnUntilThePurseHolds(game, cost);
        var purseBefore = PurseShown(game);

        var refusal = game.Screens.Click("idle.screens:buy-workshop", game.Frames);
        DrawUntil(game, () => game.Readings.Kinds.Whole(TheFirstKind, Standing) > standing);

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.None), "the pointer could not reach the button");
            Assert.That(game.Readings.Purse, Is.LessThan(cost), "the purse did not pay for the workshop");
            Assert.That(PurseShown(game), Is.Not.EqualTo(purseBefore), "the screen still shows the old purse");
        });
    }

    /// <summary>
    /// A warmed frame showing either screen over a game of a thousand workshops allocates nothing on the
    /// thread that draws: a garbage collection is a hitch, and the screens are drawn every frame of a game
    /// that is left playing for hours (.claude/rules/performance.md).
    /// </summary>
    [TestCase(IdleGameArguments.DefaultScreen)]
    [TestCase("idle.screens:market")]
    [TestCase("idle.screens:upgrades")]
    [TestCase("idle.screens:settings")]
    public void Frame_ShowingAScreenOverAThousandWorkshops_AllocatesNoBytesOnTheFrameThread(string screen)
    {
        using var game = IdleGameRun.Open(ACrowdedGameShowing(screen), _root);
        WarmedFrame.Warm(game);

        var bytes = Allocation.Measure(warmUpRuns: 32, measuredRuns: 32, _ => game.Frame());

        var shown = game.Report().Screen;
        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);

            // What was measured, so frames that drew no screen can never be read as frames that allocated
            // nothing: every measured frame drew this screen's widgets and its text.
            Assert.That(shown.Screen, Is.EqualTo(screen));
            Assert.That(shown.Sprites, Is.Positive, "the measured frames drew no screen");
            Assert.That(shown.GlyphsDrawn, Is.Positive, "the measured frames drew no text");
        });
    }

    // A line that shows one screen of a new game out of the packs beside the program, with its own folder of
    // slots and the game's own timer off, so nothing is saved behind the test's back.
    private IdleGameArguments AGameShowing(string screen) =>
        new IdleGameArguments(
            Ticks: 1,
            IdleGameArguments.DefaultSeed,
            Width: 480,
            Height: 700,
            Report: null,
            _saves.Folder,
            AutosaveSeconds: 0,
            Screen: screen,
            PlayerFolder: _saves.Player);

    // The same, over the crowded game the frame budget is stated at.
    private IdleGameArguments ACrowdedGameShowing(string screen)
    {
        ACrowdedGame.LaidOutUnder(_root);
        return new IdleGameArguments(
            Ticks: 1,
            IdleGameArguments.DefaultSeed,
            Width: 480,
            Height: 700,
            Report: null,
            _saves.Folder,
            AutosaveSeconds: 0,
            Screen: screen,
            PlayerFolder: _saves.Player);
    }

    // What the screen says the purse holds, read out of the widget tree the run reports rather than out of
    // the view model, because what the test is about is the number a player sees.
    private static string PurseShown(IdleGameRun game)
    {
        using var json = JsonDocument.Parse(game.Report().ToJson());
        return TextOf(json.RootElement.GetProperty("screen").GetProperty("tree"), "idle.screens:workshops-purse");
    }

    // Puts the first good on its standing order, so the world sells what the workshops make every tick, and
    // draws frames until the purse holds what the next workshop costs. One switch and then waiting, rather
    // than a sale per frame: the frames are drawn far faster than the world ticks, and orders past the
    // queue's depth are refused. The switch turns the order on because a new game has it off.
    private static void EarnUntilThePurseHolds(IdleGameRun game, long coins)
    {
        game.Readings.ChosenGood = TheFirstGood;
        game.Readings.SwitchAutoSell();
        Assert.That(game.Readings.AutoSellOn, Is.True, "the switch did not turn the standing order on");
        DrawUntil(game, () => game.Readings.Purse >= coins);
    }

    // Draws frame after frame until the readings say what the test is waiting for, bounded by a frame count
    // so a world that cannot tick ends the test instead of hanging the gate.
    private static void DrawUntil(IdleGameRun game, Func<bool> shown)
    {
        for (var frame = 0; frame < MostFramesWaitedFor && !shown(); frame++)
        {
            game.Frame();
        }

        Assert.That(shown(), Is.True, $"the game did not reach it in {MostFramesWaitedFor} frames");
    }

    // Every command a button of the screen on view is bound to, read out of the widget tree the run reports,
    // which is the same tree a modder patches and an agent drives by.
    private static List<string> CommandsBoundOn(IdleGameRun game)
    {
        using var json = JsonDocument.Parse(game.Report().ToJson());
        var tree = json.RootElement.GetProperty("screen").GetProperty("tree");
        var bound = new List<string>();
        foreach (var widget in tree.GetProperty("widgets").EnumerateArray())
        {
            if (widget.GetProperty("state").TryGetProperty("command", out var command))
            {
                bound.Add(command.GetString()!);
            }
        }

        return bound;
    }

    private static string TextOf(JsonElement tree, string id) => WidgetOf(tree, id).GetProperty("text").GetString()!;

    private static string OpensOf(JsonElement tree, string id) =>
        WidgetOf(tree, id).GetProperty("state").GetProperty("opens").GetString()!;

    private static string KindOf(JsonElement tree, string id) => WidgetOf(tree, id).GetProperty("kind").GetString()!;

    // Whether the screen is showing the widget at all, which is what a widget hidden by one of the game's own
    // readings reads as.
    private static bool ShownOf(JsonElement tree, string id) =>
        WidgetOf(tree, id).GetProperty("shown").GetBoolean();

    private static int RowsOf(JsonElement tree, string id) =>
        WidgetOf(tree, id).GetProperty("rows").GetProperty("total").GetInt32();

    // The first cell of every row of a table, which is the column that names what the row is.
    private static IReadOnlyList<string> NamesOf(JsonElement tree, string id) =>
        [.. WidgetOf(tree, id).GetProperty("rows").GetProperty("rows").EnumerateArray()
            .Select(row => row.GetProperty("cells")[0].GetString()!)];

    // The price cell of every row of the goods table, which is the last of its three columns.
    private static IReadOnlyList<string> PricesOf(JsonElement tree, string id) =>
        [.. WidgetOf(tree, id).GetProperty("rows").GetProperty("rows").EnumerateArray()
            .Select(row => row.GetProperty("cells")[2].GetString()!)];

    // Whether the tree says this container paints its own box, which is what a theme asking for a backdrop
    // shows up as; a container that paints nothing leaves the field out altogether.
    private static bool PaintsABackdrop(JsonElement widget) =>
        widget.GetProperty("state").TryGetProperty("backdrop", out var backdrop) && backdrop.GetBoolean();

    // Whether a widget sits at least the panel's margin inside every edge of the panel that holds it.
    private static bool AMarginInside(JsonElement panel, JsonElement held)
    {
        var box = panel.GetProperty("bounds");
        var inner = held.GetProperty("bounds");
        var left = box.GetProperty("x").GetInt32();
        var top = box.GetProperty("y").GetInt32();
        var heldLeft = inner.GetProperty("x").GetInt32();
        var heldTop = inner.GetProperty("y").GetInt32();
        return heldLeft >= left + TheMarginOfAPanel
            && heldTop >= top + TheMarginOfAPanel
            && heldLeft + inner.GetProperty("width").GetInt32()
                <= left + box.GetProperty("width").GetInt32() - TheMarginOfAPanel
            && heldTop + inner.GetProperty("height").GetInt32()
                <= top + box.GetProperty("height").GetInt32() - TheMarginOfAPanel;
    }

    private static JsonElement WidgetOf(JsonElement tree, string id)
    {
        foreach (var widget in tree.GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            {
                return widget;
            }
        }

        Assert.Fail($"the screen holds no widget called '{id}'");
        return default;
    }
}
