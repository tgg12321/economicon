// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text.Json;
using Economicon.UI;
using IdleGame.Presentation;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// The game's screen as a control client reaches it: read as a widget tree and clicked by widget ID at the
/// point of a frame where the screen stands still, which is what a run serving control hands its client
/// (work/m7-idle-game/goal.md, <i>Agents can play it</i>). The reads happen on a thread of the client's own
/// while this test draws the frames, exactly as they do in a served run.
/// </summary>
/// <remarks>Each test opens a GPU device, so the fixture runs on its own.</remarks>
[TestFixture]
[NonParallelizable]
public class ScreenServedToAClientTests
{
    /// <summary>A window the pack's own panel fits in: it is 420 by 620 pixels (the pack's screens.json).</summary>
    private const int WindowWidth = 480;

    private const int WindowHeight = 700;

    /// <summary>The button of the workshops screen whose press opens the market.</summary>
    private const string ToTheMarket = "idle.screens:workshops-to-market";

    /// <summary>How long a client's ask is given while frames are drawn for it.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly SavesOfItsOwn _saves = new();

    [OneTimeTearDown]
    public void RemoveTheSaves() => _saves.Dispose();

    /// <summary>
    /// The press is in two halves because opening a screen reads the loaded defs and allocates, which never
    /// belongs on the thread that draws: reporting the pointer is what a frame serves, and what the press
    /// asks the game for happens between frames. The bug this catches is a half that does both, which would
    /// build a screen inside the frame that is drawing the old one.
    /// </summary>
    [Test]
    public void ReportAClickOn_AWayButton_OpensNoScreenUntilThePressIsFinished()
    {
        using var game = OpenANewGame();
        WarmedFrame.Warm(game);
        var opened = game.Screens.Screen;

        var refusal = game.Screens.ReportAClickOn(ToTheMarket, game.Frames);
        var afterThePointer = game.Screens.Screen;
        var pressed = game.Screens.PressWhatWasClicked();

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.None));
            Assert.That(opened, Is.EqualTo(GameScreens.Workshops));
            Assert.That(afterThePointer, Is.EqualTo(GameScreens.Workshops), "the pointer alone opens nothing");
            Assert.That(pressed, Is.True);
            Assert.That(game.Screens.Screen, Is.EqualTo(GameScreens.Market));
        });
    }

    /// <summary>A press nothing reported asks the game for nothing, so a frame's own loop may always ask.</summary>
    [Test]
    public void PressWhatWasClicked_WithNoClickReported_AsksTheGameForNothing()
    {
        using var game = OpenANewGame();
        WarmedFrame.Warm(game);

        var pressed = game.Screens.PressWhatWasClicked();

        Assert.Multiple(() =>
        {
            Assert.That(pressed, Is.False);
            Assert.That(game.Screens.Screen, Is.EqualTo(GameScreens.Workshops));
        });
    }

    /// <summary>
    /// A client reading the tree off the frame thread is served by the frame after it asked, and gets the
    /// screen on view with the widgets the pack's layout named. The bug this catches is a frame that lays
    /// the screen out and never serves what a client asked of it, which would hang every agent reading it.
    /// </summary>
    [Test]
    public void Reads_OffTheFrameThread_AnswerTheTreeOfTheScreenOnView()
    {
        using var game = OpenANewGame();
        WarmedFrame.Warm(game);

        using var written = new MemoryStream();
        var read = Task.Run(() => game.Screens.Reads.Read(
            written, from: 0, ScreenCopy.DefaultLimit, ScreenCopy.TheRowsOnShow, ScreenCopy.DefaultRowLimit));
        DrawUntil(game, () => read.IsCompleted, "the screen served no read");

        using var tree = JsonDocument.Parse(written.ToArray());
        Assert.Multiple(() =>
        {
            Assert.That(read.GetAwaiter().GetResult(), Is.GreaterThanOrEqualTo(0), "the frame it was read at");
            Assert.That(
                tree.RootElement.GetProperty("widgets").EnumerateArray()
                    .Select(widget => widget.GetProperty("id").GetString()),
                Does.Contain(ToTheMarket));
        });
    }

    /// <summary>
    /// A click a client drives is applied at the frame point, by the screen the frame laid out, so the
    /// pointer goes through hit testing exactly as a real one does; the press it reported is then the frame
    /// loop's to finish. The bug this catches is a driven click that reaches the tree on the client's own
    /// thread, where the frame could be laying the screen out under it.
    /// </summary>
    [Test]
    public void Drive_AClickByWidgetId_ReportsThePointerAtTheFramePoint()
    {
        using var game = OpenANewGame();
        WarmedFrame.Warm(game);

        var driven = Task.Run(() => game.Screens.Reads.Drive(
            _ => game.Screens.ReportAClickOn(ToTheMarket, game.Frames)));
        DrawUntil(game, () => driven.IsCompleted, "the screen served no click");

        // Any frame drawn while the client was still being served finishes the press itself, so what this
        // asks of the game is that the driven pointer opens the market, not which thread pressed it.
        DrawUntil(game, () => game.Screens.Screen == GameScreens.Market, "the driven click opened no screen");

        Assert.Multiple(() =>
        {
            Assert.That(driven.GetAwaiter().GetResult().Refusal, Is.EqualTo(InputRefusal.None));
            Assert.That(game.Screens.Screen, Is.EqualTo(GameScreens.Market));
        });
    }

    // Draws frames of the run until the client's own thread has been served, which is what a run serving
    // control does from inside the request itself.
    private static void DrawUntil(IdleGameRun game, Func<bool> served, string stuck)
    {
        var waited = Stopwatch.StartNew();
        while (!served())
        {
            if (waited.Elapsed >= Patience)
            {
                Assert.Fail($"{stuck} in {Patience}: {game.Frames} frames drawn");
            }

            game.Frame();
        }
    }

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
}
