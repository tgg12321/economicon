// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// The game's numbers as its own program really shows them: the frames fill the view model from the
/// publications the running world makes, and the commands a bound button gives reach the simulation through
/// the host's own queue. Each test opens a GPU device, so the fixture runs on its own.
/// </summary>
[TestFixture]
[NonParallelizable]
public class IdleGameScreenTests
{
    private const string SmallWindow = "64x64";

    /// <summary>One good, kind of workshop and upgrade of each the committed pack holds.</summary>
    private const int TheGoodsOfThePack = 3;
    private const int TheKindsOfThePack = 3;
    private const int TheUpgradesOfThePack = 3;

    /// <summary>
    /// More orders than the host's queue holds between two ticks, so the ones past it are refused. The
    /// queue is 16 deep (<see cref="IdleGameRun"/>), and the simulation empties it as it ticks.
    /// </summary>
    private const int MoreOrdersThanTheQueueHolds = 200;

    private readonly SavesOfItsOwn _saves = new();

    [OneTimeTearDown]
    public void RemoveTheSaves() => _saves.Dispose();

    private IdleGameArguments ASmallGame(long ticks) =>
        new(ticks, IdleGameArguments.DefaultSeed, Width: 64, Height: 64, Report: null, _saves.Folder,
            PlayerFolder: _saves.Player);

    /// <summary>
    /// The numbers a screen shows, filled from the game's own publications: the purse the world started the
    /// run with, a row for every good, kind of workshop and upgrade the pack holds, and a price in the chart.
    /// </summary>
    [Test]
    public void Run_OfTheGame_ShowsThePurseTheGoodsTheKindsAndTheUpgradesItPublished()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--ticks", "3", "--size", SmallWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player], output, error);

        using var json = JsonDocument.Parse(output.ToString());
        var shown = json.RootElement.GetProperty("readings");
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
            Assert.That(shown.GetProperty("shownTick").GetInt64(), Is.Not.Negative);
            Assert.That(shown.GetProperty("purse").GetInt64(), Is.Zero, "a new game has earned nothing yet");
            Assert.That(shown.GetProperty("goods").GetInt32(), Is.EqualTo(TheGoodsOfThePack));
            Assert.That(shown.GetProperty("kinds").GetInt32(), Is.EqualTo(TheKindsOfThePack));
            Assert.That(shown.GetProperty("upgrades").GetInt32(), Is.EqualTo(TheUpgradesOfThePack));
            Assert.That(shown.GetProperty("bought").GetInt32(), Is.Zero, "a new game has bought none");
            Assert.That(shown.GetProperty("shownPrice").GetDouble(), Is.Positive);
            Assert.That(shown.GetProperty("pricePoints").GetInt32(), Is.Positive, "the chart held no price");
        });
    }

    /// <summary>
    /// The queue between the frames and the simulation is as deep as it is: a player clicking faster than
    /// the world ticks has the orders past it refused, and the host counts them in its own frame report
    /// instead of throwing in the middle of a frame.
    /// </summary>
    [Test]
    public void Commands_GivenFasterThanTheQueueTakesThem_AreCountedAsRefusedRatherThanThrown()
    {
        using var game = IdleGameRun.Open(ASmallGame(ticks: 1), IdleGameRun.BesideTheProgram);
        game.Frame();

        for (var order = 0; order < MoreOrdersThanTheQueueHolds; order++)
        {
            game.Readings.Sell();
        }

        using var json = JsonDocument.Parse(game.Report().ToJson());
        Assert.That(
            json.RootElement.GetProperty("host").GetProperty("refusedOrders").GetInt32(),
            Is.Positive,
            "the queue took every order a player could give");
    }

    /// <summary>
    /// A command given once reaches the simulation and comes back as a number the screen shows: the game
    /// starts with nothing earned, so the first sale of the ore its digsite made puts coins in the purse the
    /// view model reads out of the next publication.
    /// </summary>
    /// <remarks>
    /// Slow: the world has to tick a recipe's worth of ticks before there is any ore to sell, and it ticks
    /// on its own thread at its own rate while the frames are drawn.
    /// </remarks>
    [Test]
    [Category("Slow")]
    public void Command_OfAPlayerSellingWhatAWorkshopMade_ReachesTheSimulationAndFillsThePurse()
    {
        using var game = IdleGameRun.Open(ASmallGame(ticks: 1), IdleGameRun.BesideTheProgram);
        DrawUntil(game, () => game.Readings.Goods.RowCount > 0 && StockOfTheFirstGood(game) > 0);

        game.Readings.ChosenGood = TheFirstGood;
        game.Readings.UnitsToSell = 1;
        game.Readings.Sell();
        DrawUntil(game, () => game.Readings.Purse > 0);

        Assert.That(game.Readings.Purse, Is.Positive, "the sale never reached the world");
    }

    /// <summary>The good the first workshop of the committed pack makes, which is the first row of them.</summary>
    private const int TheFirstGood = 0;

    /// <summary>The column of a good's row holding its stock, which follows the name content gave it.</summary>
    private const int InStock = 1;

    /// <summary>
    /// How many frames a test draws while it waits for the world to publish. The world ticks on its own
    /// thread at its own rate, so this bounds a test that would otherwise draw for ever on a world that
    /// cannot tick at all.
    /// </summary>
    private const int MostFramesWaitedFor = 100_000;

    /// <summary>
    /// What the first good holds, read from the column after the one that names it: a row names what it is
    /// first and carries its numbers after that.
    /// </summary>
    private static long StockOfTheFirstGood(IdleGameRun game) =>
        game.Readings.Goods.Whole(TheFirstGood, InStock);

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
}
