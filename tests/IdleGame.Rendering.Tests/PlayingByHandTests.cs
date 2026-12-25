// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using Economicon.Platform;
using Economicon.UI;
using IdleGame.Presentation;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// Playing the whole game from the window alone (work/m7-idle-game/goal.md, <i>Playable by hand</i>): from a
/// new game to the first restart by the pointer alone and by the keyboard alone, moving between the three
/// screens and the yard, selling, buying workshops, buying an upgrade and starting over - every one of them
/// aimed at a widget by the ID the base pack's layout gave it, with nothing of the game touched from the
/// test but the numbers it reads back.
/// </summary>
/// <remarks>
/// Each test opens a GPU device and the playthroughs play a real game at its own rate of twenty ticks a
/// second, so the fixture runs on its own and those two are slow.
/// </remarks>
[TestFixture]
[NonParallelizable]
public class PlayingByHandTests
{
    /// <summary>A window the pack's own panel fits in: it is 420 by 620 pixels (the pack's screens.json).</summary>
    private const int WindowWidth = 480;

    private const int WindowHeight = 700;

    /// <summary>The good a new game's workshops dig, which is the one the market screen opens on.</summary>
    private const int TheFirstGood = 0;

    /// <summary>The kind of workshop the buy button builds, which is the first row of the kinds.</summary>
    private const int TheFirstKind = 0;

    /// <summary>The columns of a good's row, in the order <see cref="GoodRow"/> lays them out.</summary>
    private const int InStock = 0;

    /// <summary>The columns of a kind's row, in the order <see cref="KindRow"/> lays them out.</summary>
    private const int Standing = 0;
    private const int NextCost = 1;

    /// <summary>The columns of an upgrade's row, in the order <see cref="UpgradeRow"/> lays them out.</summary>
    private const int UpgradeCost = 0;

    /// <summary>
    /// How many workshops a playthrough builds at most. Each is bought as soon as the purse can afford one,
    /// which is how an idle game's earnings grow; past this the coins for an upgrade come in fast enough that
    /// buying more only slows the test down.
    /// </summary>
    private const int MostWorkshopsBought = 12;

    /// <summary>
    /// How many widgets of a screen the keyboard walks past before a test gives up looking for one. A screen
    /// of this game holds a dozen widgets, so anything past this is a focus order that never comes round.
    /// </summary>
    private const int MostTabStopsWalked = 64;

    /// <summary>
    /// How long a playthrough may take before the test gives up on it. A run plays at twenty ticks a second
    /// and the coins an upgrade costs are earned over hundreds of ticks, so a whole game is a minute's work
    /// on a busy PC; past this the game is not slow but stuck.
    /// </summary>
    private static readonly TimeSpan LongestPlaythrough = TimeSpan.FromMinutes(3);

    private readonly SavesOfItsOwn _saves = new();

    [OneTimeTearDown]
    public void RemoveTheSaves() => _saves.Dispose();

    /// <summary>
    /// The game answers the keys the engine's own navigation pack binds, because the game loads that pack:
    /// without it nothing in the game is bound to Tab or to the activation, and a player at the window could
    /// reach no widget by the keyboard at all.
    /// </summary>
    [Test]
    public void Bindings_OfANewGame_NameAKeyForMovingTheFocusAndForActivating()
    {
        using var game = OpenANewGame();

        Assert.Multiple(() =>
        {
            Assert.That(
                game.Host.Bindings.TryKey(
                    NavigationActions.IdOf(NavigationAction.FocusTheNext), out var focus),
                Is.True,
                "no key moves the focus on");
            Assert.That(focus, Is.EqualTo(Key.Tab));
            Assert.That(
                game.Host.Bindings.TryKey(NavigationActions.IdOf(NavigationAction.Activate), out _),
                Is.True,
                "no key activates what holds the keyboard");
        });
    }

    /// <summary>
    /// The pointer reaches every screen the pack declares and the yard itself, by the buttons the layout file
    /// put on each of them: nothing but a click by widget ID moves the program between them.
    /// </summary>
    [Test]
    public void Click_OnTheWayButtonsOfEachScreen_MovesBetweenTheScreensAndTheYard()
    {
        using var game = OpenANewGame();
        WarmedFrame.Warm(game);

        var opened = game.Screens.Screen?.ToString();
        var market = PressByPointer(game, "idle.screens:workshops-to-market");
        var upgrades = PressByPointer(game, "idle.screens:market-to-upgrades");
        var yard = PressByPointer(game, "idle.screens:upgrades-to-yard");
        var back = PressByPointer(game, "idle.screens:yard-to-workshops");

        Assert.Multiple(() =>
        {
            Assert.That(opened, Is.EqualTo(GameScreens.Workshops.ToString()));
            Assert.That(market, Is.EqualTo(GameScreens.Market.ToString()));
            Assert.That(upgrades, Is.EqualTo(GameScreens.Upgrades.ToString()));
            Assert.That(yard, Is.EqualTo(GameScreens.Yard.ToString()));
            Assert.That(back, Is.EqualTo(GameScreens.Workshops.ToString()));
        });
    }

    /// <summary>
    /// The keyboard reaches them the same way: Tab walks the screen's own focus order to the button and the
    /// activation presses it. Every frame's report names the widget the keyboard belongs to, so an agent
    /// playing without a window sees where the focus is.
    /// </summary>
    [Test]
    public void Navigate_ToTheWayButtonsByTheKeyboard_MovesBetweenTheScreensAndNamesTheFocusedWidget()
    {
        using var game = OpenANewGame();
        WarmedFrame.Warm(game);

        var focused = FocusByTheKeyboard(game, "idle.screens:workshops-to-upgrades");
        var reported = ScreenOf(game).Focused;
        var upgrades = PressTheFocusedWidget(game);

        Assert.Multiple(() =>
        {
            Assert.That(focused, Is.EqualTo("idle.screens:workshops-to-upgrades"));
            Assert.That(reported, Is.EqualTo("idle.screens:workshops-to-upgrades"), "the report named no focus");
            Assert.That(upgrades, Is.EqualTo(GameScreens.Upgrades.ToString()));

            // The screen was built afresh out of the pack, so nothing of it holds the keyboard until Tab is
            // pressed again.
            Assert.That(ScreenOf(game).Focused, Is.Null);
        });
    }

    /// <summary>
    /// A click picks the row it landed on and not some row of the screen's choosing: the upgrades a player
    /// buys are told apart by nothing but where on the table the pointer was, so a table that picked the
    /// first row whatever was clicked would sell the player the wrong upgrade.
    /// </summary>
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void Click_AtTheRowOfAnUpgrade_PicksTheRowUnderThePointer(int row)
    {
        using var game = OpenANewGame();
        WarmedFrame.Warm(game);
        Assert.That(PressByPointer(game, "idle.screens:workshops-to-upgrades"), Is.Not.Null);

        ClickAtTheRow(game, "idle.screens:upgrades-table", row);
        game.Frame();

        Assert.That(RowPicked(game, "idle.screens:upgrades-table"), Is.EqualTo(row));
    }

    /// <summary>
    /// The whole game by the pointer alone: a new game, a sale by hand, selling on its own switched on from
    /// the screen, workshops bought as the coins come in, the upgrade picked on the upgrades screen bought,
    /// and the run started over - every one of them a click on a widget the pack's layout named.
    /// </summary>
    /// <remarks>Slow: the coins an upgrade costs are earned over hundreds of real ticks of the game.</remarks>
    [Test]
    [Category("Slow")]
    public void Play_FromANewGameToTheFirstRestart_ByThePointerAlone() => PlayTheWholeGame(ByThePointer);

    /// <summary>
    /// The same game by the keyboard alone: Tab to each widget, the arrows to pick a row of a table, and the
    /// activation to press. Nothing of this path is the pointer's own.
    /// </summary>
    /// <remarks>Slow, for the same reason as the pointer's playthrough.</remarks>
    [Test]
    [Category("Slow")]
    public void Play_FromANewGameToTheFirstRestart_ByTheKeyboardAlone() => PlayTheWholeGame(ByTheKeyboard);

    // One playthrough, driven by one hand or the other: the same game, the same widgets, the same order.
    private void PlayTheWholeGame(Func<IdleGameRun, Hand> handOf)
    {
        using var game = OpenANewGame();
        WarmedFrame.Warm(game);
        var hand = handOf(game);
        var played = Stopwatch.StartNew();

        hand.Press("idle.screens:workshops-to-market");
        var soldByHand = SellOnce(game, hand, played);
        hand.Press("idle.screens:switch-auto-sell");
        hand.Press("idle.screens:market-to-upgrades");
        var upgrade = hand.PickAnUpgrade();
        var cost = game.Readings.Upgrades.Whole(upgrade, UpgradeCost);

        hand.Press("idle.screens:upgrades-to-workshops");
        var workshopsBuilt = BuyWorkshopsUntilThePurseHolds(game, hand, played, cost);

        hand.Press("idle.screens:workshops-to-upgrades");
        var bought = BuyTheUpgrade(game, hand, played, upgrade);
        var startedOver = StartOver(game, hand, played);

        Assert.Multiple(() =>
        {
            Assert.That(soldByHand, Is.True, "a press on the sell button earned nothing");
            Assert.That(workshopsBuilt, Is.GreaterThan(0), "no press on the buy button built a workshop");
            Assert.That(bought, Is.True, "a press on the buy button bought no upgrade");
            Assert.That(startedOver, Is.True, "a press on the start over button started no new run");
        });
    }

    // Sells one unit by hand once the workshops have dug something to sell, and answers whether the purse
    // rose for it. On the market screen, which is where the sell button is.
    /// <summary>
    /// A player saves by hand from the window alone: the save button the pack puts on the workshops screen
    /// writes the slot a player plays into, with the game's own timer off. The bug this catches is a save
    /// reachable only from a command line, which would leave a player at the window unable to keep a game
    /// (work/m7-idle-game/goal.md, <i>Saves</i>).
    /// </summary>
    [Test]
    public void Click_OnTheSaveButton_WritesTheSlotAPlayerPlaysInto()
    {
        using var game = OpenANewGame();
        WarmedFrame.Warm(game);

        _ = PressByPointer(game, "idle.screens:save-game");

        // The press asks for the save and waits for nothing: the world's thread takes it at the next tick
        // boundary and a thread of the saving's own writes it, while the frames here go on being drawn.
        PlayUntil(
            game,
            Stopwatch.StartNew(),
            () => game.SavesWritten > 0,
            "the press on the save button wrote no save");
        game.WaitForTheSavesAskedFor();

        var written = game.Saves();
        Assert.Multiple(() =>
        {
            Assert.That(written.Written, Is.EqualTo(1), written.Failure);
            Assert.That(
                written.Slots[SaveSlots.FirstChosenSlot].Tick,
                Is.Not.Null,
                written.Slots[SaveSlots.FirstChosenSlot].Refused);
            Assert.That(
                written.Slots[SaveSlots.TimerSlot].Tick,
                Is.Null,
                "the game's own timer is off, so nothing wrote its slot");
        });
    }

    private static bool SellOnce(IdleGameRun game, Hand hand, Stopwatch played)
    {
        PlayUntil(
            game,
            played,
            () => game.Readings.Goods.Whole(TheFirstGood, InStock) > 0,
            "the workshops dug nothing to sell");
        hand.Press("idle.screens:sell");
        PlayUntil(game, played, () => game.Readings.Purse > 0, "the sale earned nothing");
        return game.Readings.Purse > 0;
    }

    // Buys a workshop of the first kind whenever the purse can afford one, which is what a player does while
    // an idle game earns, until the purse holds what the upgrade costs. Answers how many the presses built.
    private static int BuyWorkshopsUntilThePurseHolds(
        IdleGameRun game, Hand hand, Stopwatch played, long coins)
    {
        var built = 0;
        while (game.Readings.Purse < coins)
        {
            var next = game.Readings.Kinds.Whole(TheFirstKind, NextCost);
            var enough = built < MostWorkshopsBought ? Math.Min(coins, next) : coins;
            PlayUntil(game, played, () => game.Readings.Purse >= enough, "the game earned no more coins");
            if (game.Readings.Purse >= coins)
            {
                break;
            }

            var standing = game.Readings.Kinds.Whole(TheFirstKind, Standing);
            hand.Press("idle.screens:buy-workshop");
            PlayUntil(
                game,
                played,
                () => game.Readings.Kinds.Whole(TheFirstKind, Standing) > standing,
                "the purchase built no workshop");
            built++;
        }

        return built;
    }

    // Picks the upgrade again on the screen just opened - a screen built afresh picks nothing - and buys it.
    // Answers whether the game recorded one more upgrade as bought.
    private static bool BuyTheUpgrade(IdleGameRun game, Hand hand, Stopwatch played, int upgrade)
    {
        Assert.That(hand.PickAnUpgrade(), Is.EqualTo(upgrade), "the screen picked another upgrade");
        var bought = game.Readings.BoughtUpgrades;
        hand.Press("idle.screens:buy-upgrade");
        PlayUntil(game, played, () => game.Readings.BoughtUpgrades > bought, "the purchase bought no upgrade");
        return game.Readings.BoughtUpgrades > bought;
    }

    // Starts the run over and answers whether the game really began again: a restart clears the purse and
    // forgets every upgrade the run bought.
    private static bool StartOver(IdleGameRun game, Hand hand, Stopwatch played)
    {
        var bought = game.Readings.BoughtUpgrades;
        hand.Press("idle.screens:restart");
        PlayUntil(
            game,
            played,
            () => game.Readings.BoughtUpgrades < bought && game.Readings.Purse == 0,
            "the run was never started over");
        return game.Readings.BoughtUpgrades < bought && game.Readings.Purse == 0;
    }

    // Draws frame after frame while the game plays, until the readings say what the playthrough is waiting
    // for. Bounded by the clock rather than by a frame count, because the frames are drawn far faster than
    // the world ticks and what is waited for is a number of ticks' worth of earnings.
    private static void PlayUntil(IdleGameRun game, Stopwatch played, Func<bool> shown, string stuck)
    {
        while (!shown())
        {
            if (played.Elapsed >= LongestPlaythrough)
            {
                Assert.Fail($"{stuck}: gave up after {LongestPlaythrough}, at tick {game.Tick}");
            }

            game.Frame();
        }
    }

    /// <summary>
    /// Where on screen a player can click a widget: the middle of its own pixels cut down to the pixels of
    /// every container it sits in, because a widget laid out past its container's edge is drawn and answers
    /// the pointer only where that container shows it. Read out of the widget tree the run reports, which is
    /// what an agent sees of the screen (.claude/rules/visibility.md).
    /// </summary>
    private static (int X, int Y) WhereAPlayerCanClick(IdleGameRun game, string id)
    {
        using var json = JsonDocument.Parse(game.Report().ToJson());
        var widgets = json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets");
        var at = TheWidgetCalled(widgets, id);
        var box = PixelBoxOf(widgets[at]);
        for (var parent = widgets[at].GetProperty("parent").GetInt32();
             parent >= 0;
             parent = widgets[parent].GetProperty("parent").GetInt32())
        {
            box = TheOverlapOf(box, PixelBoxOf(widgets[parent]));
        }

        Assert.That(box.Width, Is.GreaterThan(0), $"no pixel of '{id}' is on screen");
        Assert.That(box.Height, Is.GreaterThan(0), $"no pixel of '{id}' is on screen");
        return (box.X + (box.Width / 2), box.Y + (box.Height / 2));
    }

    private static int TheWidgetCalled(JsonElement widgets, string id)
    {
        for (var at = 0; at < widgets.GetArrayLength(); at++)
        {
            if (string.Equals(widgets[at].GetProperty("id").GetString(), id, StringComparison.Ordinal))
            {
                return at;
            }
        }

        Assert.Fail($"the screen holds no widget called '{id}'");
        return -1;
    }

    private static (int X, int Y, int Width, int Height) PixelBoxOf(JsonElement widget)
    {
        var box = widget.GetProperty("pixelBounds");
        return (box.GetProperty("x").GetInt32(), box.GetProperty("y").GetInt32(),
            box.GetProperty("width").GetInt32(), box.GetProperty("height").GetInt32());
    }

    private static (int X, int Y, int Width, int Height) TheOverlapOf(
        (int X, int Y, int Width, int Height) box, (int X, int Y, int Width, int Height) clip)
    {
        var left = Math.Max(box.X, clip.X);
        var top = Math.Max(box.Y, clip.Y);
        return (left,
            top,
            Math.Min(box.X + box.Width, clip.X + clip.Width) - left,
            Math.Min(box.Y + box.Height, clip.Y + clip.Height) - top);
    }

    // A whole click of the real mouse at those pixels, injected as the system sends one, and the one frame
    // that reports it to the screen. What the widget under it is bound to is asked for by the frame after,
    // because opening a screen reads the loaded defs and never happens inside a frame.
    private static void ClickAt(IdleGameRun game, int x, int y)
    {
        game.Host.Injection.MoveMouse(x, y, 0, 0);
        game.Host.Injection.PressMouseButton(MouseButton.Left, x, y);
        game.Host.Injection.ReleaseMouseButton(MouseButton.Left, x, y);
        game.Frame();
    }

    // Clicks the middle of one row of a table of the screen on view, at the pixels the screen itself says
    // that row is drawn in: the table reports where its topmost row stands and how tall a row is, and every
    // row below it is that box moved down by its height. Whether the click really landed on the row asked
    // for is the caller's to say.
    private static void ClickAtTheRow(IdleGameRun game, string id, int row)
    {
        using var json = JsonDocument.Parse(game.Report().ToJson());
        var widgets = json.RootElement.GetProperty("screen").GetProperty("tree").GetProperty("widgets");
        var table = widgets[TheWidgetCalled(widgets, id)].GetProperty("state");
        var first = table.GetProperty("firstRowShown").GetInt32();
        var height = table.GetProperty("rowHeightInPixels").GetInt32();
        Assert.That(first, Is.Zero, $"'{id}' does not show its rows from the first");
        ClickAt(
            game,
            table.GetProperty("firstRowXInPixels").GetInt32()
                + (table.GetProperty("rowWidthInPixels").GetInt32() / 2),
            table.GetProperty("firstRowYInPixels").GetInt32() + (height * row) + (height / 2));
    }

    // One press and release of the real key the player's own bindings put that action on, injected as the
    // system sends one, and the one frame that reports it to the screen. The key is read off the loaded
    // bindings, so a pack or a player that moved the action onto another key moves this with it.
    private static void PressTheKeyBoundTo(IdleGameRun game, NavigationAction action)
    {
        var id = NavigationActions.IdOf(action);
        Assert.That(game.Host.Bindings.TryKey(id, out var key), Is.True, $"no key is bound to {id}");
        game.Host.Injection.PressKey(key);
        game.Frame();
        game.Host.Injection.ReleaseKey(key);
    }

    // One click of the real mouse on the widget of that ID, with a frame drawn after it so whatever screen
    // it opened is laid out and can be clicked in turn.
    private static string? PressByPointer(IdleGameRun game, string id)
    {
        var (x, y) = WhereAPlayerCanClick(game, id);
        ClickAt(game, x, y);
        game.Frame();
        return game.Screens.Screen?.ToString();
    }

    // Walks the screen's focus order with the real key bound to moving the focus on, until the widget of that
    // ID holds the keyboard, checking as it goes that each frame's report names the widget the screen says is
    // focused. Answers what is focused.
    private static string? FocusByTheKeyboard(IdleGameRun game, string id)
    {
        for (var stop = 0; stop < MostTabStopsWalked; stop++)
        {
            PressTheKeyBoundTo(game, NavigationAction.FocusTheNext);
            Assert.That(
                ScreenOf(game).Focused,
                Is.EqualTo(game.Screens.Focused),
                "the frame's report and the screen disagree about which widget holds the keyboard");
            if (string.Equals(game.Screens.Focused, id, StringComparison.Ordinal))
            {
                return game.Screens.Focused;
            }
        }

        Assert.Fail($"the keyboard did not reach '{id}' in {MostTabStopsWalked} stops of the focus order");
        return null;
    }

    private static string? PressTheFocusedWidget(IdleGameRun game)
    {
        Assert.That(game.Screens.Focused, Is.Not.Null, "nothing holds the keyboard to activate");
        PressTheKeyBoundTo(game, NavigationAction.Activate);
        game.Frame();
        return game.Screens.Screen?.ToString();
    }

    // The pointer's hand: a press is a click of the real mouse in the middle of the widget, and an upgrade is
    // picked by clicking the pixels of the row it stands in.
    private static Hand ByThePointer(IdleGameRun game) =>
        new(
            id => PressByPointer(game, id),
            () =>
            {
                var row = CheapestUpgrade(game);
                ClickAtTheRow(game, "idle.screens:upgrades-table", row);
                game.Frame();
                var picked = RowPicked(game, "idle.screens:upgrades-table");
                Assert.That(picked, Is.EqualTo(row), "the click picked another row than the one under it");
                return picked;
            });

    // The keyboard's hand: a press is the real key bound to moving the focus, pressed until the widget holds
    // the keyboard, and then the real key bound to activating it; an upgrade is picked by giving the table
    // the keyboard and walking its rows with the arrow key the bindings name.
    private static Hand ByTheKeyboard(IdleGameRun game) =>
        new(
            id =>
            {
                Assert.That(FocusByTheKeyboard(game, id), Is.EqualTo(id));
                return PressTheFocusedWidget(game);
            },
            () =>
            {
                var row = CheapestUpgrade(game);
                FocusByTheKeyboard(game, "idle.screens:upgrades-table");
                for (var step = 0; step <= row; step++)
                {
                    PressTheKeyBoundTo(game, NavigationAction.MoveDown);
                }

                var picked = RowPicked(game, "idle.screens:upgrades-table");
                Assert.That(picked, Is.EqualTo(row), "the arrows picked another row than the one walked to");
                return picked;
            });

    // Which row of the upgrades costs the least, which is the one a playthrough earns its way to.
    private static int CheapestUpgrade(IdleGameRun game)
    {
        var cheapest = 0;
        for (var row = 1; row < game.Readings.Upgrades.RowCount; row++)
        {
            if (game.Readings.Upgrades.Whole(row, UpgradeCost)
                < game.Readings.Upgrades.Whole(cheapest, UpgradeCost))
            {
                cheapest = row;
            }
        }

        return cheapest;
    }

    // The row picked in a table of the screen on view, read out of the widget tree the run reports rather
    // than out of the widget, because what the test is about is what a player picked on the screen.
    private static int RowPicked(IdleGameRun game, string id)
    {
        using var json = JsonDocument.Parse(game.Report().ToJson());
        var tree = json.RootElement.GetProperty("screen").GetProperty("tree");
        foreach (var widget in tree.GetProperty("widgets").EnumerateArray())
        {
            if (string.Equals(widget.GetProperty("id").GetString(), id, StringComparison.Ordinal))
            {
                return widget.GetProperty("state").GetProperty("selectedRow").GetInt32();
            }
        }

        Assert.Fail($"the screen holds no widget called '{id}'");
        return -1;
    }

    private static ScreenShown ScreenOf(IdleGameRun game) => game.Report().Screen;

    // A new game of the pack beside the program, in its own folder of slots with the game's own timer off, so
    // nothing is saved behind the test's back. The run asks for one tick: the playthrough drives the frames
    // itself and stops when it is done, not when a tick count is reached.
    private IdleGameRun OpenANewGame() =>
        IdleGameRun.Open(
            new IdleGameArguments(
                Ticks: 1,
                IdleGameArguments.DefaultSeed,
                WindowWidth,
                WindowHeight,
                Report: null,
                _saves.Folder,
                AutosaveSeconds: 0,
                Screen: IdleGameArguments.DefaultScreen,
                PlayerFolder: _saves.Player),
            IdleGameRun.BesideTheProgram);

    /// <summary>
    /// What one hand does to a screen: press the widget of an ID, and pick an upgrade of the table on view,
    /// answering which row that was. The playthrough is written once and run by each hand.
    /// </summary>
    /// <param name="Press">Presses the widget of that ID and answers the screen on view afterwards.</param>
    /// <param name="PickAnUpgrade">Picks one of the upgrades on view and answers the row picked.</param>
    private sealed record Hand(Func<string, string?> Press, Func<int> PickAnUpgrade);
}
