// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Testing;
using IdleGame.Run;
using NUnit.Framework;

namespace IdleGame.Rendering.Tests;

/// <summary>
/// The game as it really runs: a hidden window nothing can take the keyboard from, its pack loaded, its
/// world ticking while the frames are drawn, and a report an agent reads instead of looking at a screen.
/// </summary>
/// <remarks>
/// Each test opens a GPU device and reads the allocation counter, so the fixture runs on its own.
/// </remarks>
[TestFixture]
[NonParallelizable]
public class IdleGameRunTests
{
    // Small enough that opening a device and drawing frames stays inside the fast tier's own limit. What the
    // window's size changes is how much is drawn, and this task draws nothing into it yet.
    private const string SmallWindow = "64x64";

    /// <summary>A window the pack's own panel fits in: it is 420 by 620 pixels (the pack's screens.json).</summary>
    private const int WindowWidth = 480;
    private const int WindowHeight = 700;

    /// <summary>One workshop of each kind the committed pack holds, which is what a new game founds.</summary>
    private const int TheWorkshopsANewGameStandsWith = 3;

    private readonly SavesOfItsOwn _saves = new();

    [OneTimeTearDown]
    public void RemoveTheSaves() => _saves.Dispose();

    private IdleGameArguments ASmallGame(long ticks) =>
        new(ticks, IdleGameArguments.DefaultSeed, Width: 64, Height: 64, Report: null, _saves.Folder,
            PlayerFolder: _saves.Player);

    [Test]
    public void Run_OfTheGame_PlaysItInAHiddenWindowAndSaysSoAsJson()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--ticks", "2", "--size", SmallWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player], output, error);

        using var json = JsonDocument.Parse(output.ToString());
        var report = json.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
            Assert.That(report.GetProperty("played").GetBoolean(), Is.True);
            Assert.That(report.GetProperty("requestedTicks").GetInt64(), Is.EqualTo(2));
            Assert.That(report.GetProperty("tick").GetInt64(), Is.GreaterThanOrEqualTo(2));
            Assert.That(report.GetProperty("frames").GetInt32(), Is.Positive, "no frame was drawn");
            Assert.That(report.GetProperty("visible").GetBoolean(), Is.False);
            Assert.That(
                report.GetProperty("packs").EnumerateArray().Select(pack => pack.GetString()),
                Is.EqualTo(["economicon.ui", "idle", "idle.keys", "idle.look", "idle.screens"]).AsCollection);
            Assert.That(report.GetProperty("gpuBackend").GetString(), Is.Not.Empty);
            Assert.That(
                report.GetProperty("host").GetProperty("hostFrame").GetInt64(),
                Is.EqualTo(report.GetProperty("frames").GetInt32()));
        });
    }

    /// <summary>
    /// The game drawn as the program really draws it: every workshop the world stands is a sprite on a patch
    /// of the pack's yard, and the run says what it drew, so an agent reads the picture without opening a
    /// window (design principle 7).
    /// </summary>
    [Test]
    public void Run_OfTheGame_DrawsEveryStandingWorkshopAndSaysWhatItDrew()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--ticks", "3", "--size", SmallWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player], output, error);

        using var json = JsonDocument.Parse(output.ToString());
        var drawn = json.RootElement.GetProperty("workshops");
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
            Assert.That(drawn.GetProperty("picture").GetString(), Is.EqualTo("idle:workshop"));
            Assert.That(drawn.GetProperty("yard").GetString(), Is.EqualTo("idle.look:yard"));
            Assert.That(
                drawn.GetProperty("shownTick").GetInt64(),
                Is.AtLeast(3),
                "the picture is older than the ticks asked for");

            // One of each kind of workshop is what a new game of the committed pack starts with.
            Assert.That(drawn.GetProperty("workshops").GetInt32(), Is.EqualTo(TheWorkshopsANewGameStandsWith));
            Assert.That(drawn.GetProperty("sprites").GetInt32(), Is.EqualTo(TheWorkshopsANewGameStandsWith));
            Assert.That(drawn.GetProperty("patches").GetInt32(), Is.EqualTo(TheWorkshopsANewGameStandsWith));
            Assert.That(drawn.GetProperty("spriteDrawCalls").GetInt32(), Is.EqualTo(1));
            Assert.That(drawn.GetProperty("patchDrawCalls").GetInt32(), Is.EqualTo(1));
            Assert.That(drawn.GetProperty("ready").GetBoolean(), Is.True);
        });
    }

    // The report an agent reads from a file rather than from the program's output, which is how a run
    // started by a script leaves what it did behind it.
    [Test]
    public void Run_AskedForAReportFile_WritesTheSameReportThere()
    {
        var file = Path.Combine(TestContext.CurrentContext.WorkDirectory, $"idle-{Guid.NewGuid():N}.json");
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--size", SmallWindow, "--report", file, "--saves", _saves.Folder, "--player-folder", _saves.Player], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
            Assert.That(File.ReadAllText(file), Is.EqualTo(output.ToString().TrimEnd('\r', '\n')));
        });
    }

    /// <summary>
    /// The fewest ticks a line can ask for, which is where a run would otherwise report a picture it never
    /// finished: the picture and the yard's geometry reach the GPU in the background, so the loop draws on
    /// until the workshops are all there rather than stopping on the frame the world reached its tick.
    /// </summary>
    [Test]
    public void Run_AskedForTheFewestTicks_DrawsEveryWorkshopBeforeItReportsWhatItDrew()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--ticks", "1", "--size", SmallWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player], output, error);

        using var json = JsonDocument.Parse(output.ToString());
        var drawn = json.RootElement.GetProperty("workshops");
        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
            Assert.That(drawn.GetProperty("ready").GetBoolean(), Is.True, "a resource was still missing");

            // Not the empty lease of tick -1 a frame is handed before the world's first publication.
            Assert.That(drawn.GetProperty("shownTick").GetInt64(), Is.Not.Negative);
            Assert.That(drawn.GetProperty("workshops").GetInt32(), Is.EqualTo(TheWorkshopsANewGameStandsWith));
            Assert.That(drawn.GetProperty("sprites").GetInt32(), Is.EqualTo(TheWorkshopsANewGameStandsWith));
            Assert.That(drawn.GetProperty("patches").GetInt32(), Is.EqualTo(TheWorkshopsANewGameStandsWith));
        });
    }

    /// <summary>
    /// A run whose world cannot reach the ticks it was asked for gives up rather than drawing for ever, and
    /// says how far it got. Without the bound a gate or a script would hang on a world that cannot tick.
    /// </summary>
    [Test]
    public void Run_WhoseWorldCannotReachTheTicksAskedFor_GivesUpAndSaysHowFarItGot()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(
            ["--ticks", "1000000", "--size", SmallWindow, "--saves", _saves.Folder, "--player-folder", _saves.Player], output, error,
            content: null, longestPlay: TimeSpan.FromMilliseconds(50));

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.CheckFailed));
            Assert.That(error.ToString(), Does.Contain("1000000"));
            Assert.That(JsonDocument.Parse(output.ToString()).RootElement.GetProperty("played").GetBoolean(),
                Is.False);
        });
    }

    /// <summary>
    /// Reaching the tick a line asked for is not having played it: the picture and the yard's geometry reach
    /// the GPU in the background, so a run that stopped on the tick alone would report a picture no frame had
    /// finished drawing. Until a frame has drawn the workshops, the run has not played what it was asked for.
    /// </summary>
    [Test]
    public void HasPlayed_OfARunThatReachedItsTickBeforeAnyFrameDrewTheWorkshops_IsFalse()
    {
        using var game = IdleGameRun.Open(ASmallGame(ticks: 1), IdleGameRun.BesideTheProgram);

        Assert.That(
            game.HasPlayed(ticks: 0), Is.False, "a run counted a picture no frame had drawn as played");
    }

    /// <summary>
    /// Only a line that asks for a window gets one. The owner games on this PC while agents work, so a run
    /// that showed or focused a window behind his back would interrupt him: every line but his own leaves
    /// the window hidden and reports it, and nothing here opens a window it can see
    /// (work/m7-idle-game/plan.json, T15). That a window really opens on the one line that asks for it is
    /// proved by starting the game by hand, which is what the option is for.
    /// </summary>
    [Test]
    public void Run_OfALineThatDoesNotAskForAWindow_PlaysHiddenAndReportsThatItWasHidden()
    {
        using var game = IdleGameRun.Open(ASmallGame(ticks: 1), IdleGameRun.BesideTheProgram);
        game.Frame();

        Assert.Multiple(() =>
        {
            Assert.That(game.Arguments.Window, Is.False, "a line that named nothing asked for a window");
            Assert.That(game.Report().Visible, Is.False);
            Assert.That(
                IdleGameArguments.Parse([IdleGameArguments.WindowOption], out var error)!.Window,
                Is.True,
                "a line asking for a window was refused");
            Assert.That(error, Is.Empty);
        });
    }

    /// <summary>
    /// Closing the window ends the game: the system's own close of the window asks the run to stop, and the
    /// loop a player's run draws in leaves on that frame. Nothing of the program repeats that handling, so
    /// the bug this catches is a game a player can only end by killing it.
    /// </summary>
    [Test]
    public void Frame_AfterTheWindowWasClosed_AsksTheRunToStop()
    {
        using var game = IdleGameRun.Open(ASmallGame(ticks: 1), IdleGameRun.BesideTheProgram);
        WarmedFrame.Warm(game);
        Assert.That(game.StopRequested, Is.False, "the run asked to stop before anything closed it");

        game.Host.Injection.RequestClose();
        game.Frame();

        Assert.That(game.StopRequested, Is.True);
    }

    /// <summary>
    /// What the window's input costs a warmed frame while the pointer moves over the screen: nothing. The
    /// pointer is reported on every frame and the screen hit tests whatever is under it, which is the frame
    /// the connection does its most work in (.claude/rules/performance.md).
    /// </summary>
    [Test]
    public void Frame_WithThePointerMovingOverTheScreen_AllocatesNoBytesOnTheFrameThread()
    {
        using var game = IdleGameRun.Open(
            ASmallGame(ticks: 1) with { Width = WindowWidth, Height = WindowHeight },
            IdleGameRun.BesideTheProgram);
        WarmedFrame.Warm(game);

        var bytes = Allocation.Measure(warmUpRuns: 32, measuredRuns: 32, MoveThePointerOverAFrame);

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);
            Assert.That(
                game.Report().Screen.Widgets,
                Is.Positive,
                "the measured frames had no screen under the pointer");
        });

        void MoveThePointerOverAFrame(int run)
        {
            var along = run % WindowWidth;
            game.Host.Injection.MoveMouse(along, along, 1, 1);
            game.Frame();
        }
    }

    /// <summary>
    /// A warmed frame of the running game allocates nothing on the frame thread. A garbage collection is a
    /// hitch, so the frame path must not make one however long the game is left playing
    /// (.claude/rules/performance.md). Warm here means a frame has drawn the whole game, not a number of
    /// frames: see <see cref="WarmedFrame"/> for why counting frames measured the wrong ones.
    /// </summary>
    [Test]
    public void Frame_OfAWarmedRun_AllocatesNoBytesOnTheFrameThread()
    {
        using var game = IdleGameRun.Open(ASmallGame(ticks: 1), IdleGameRun.BesideTheProgram);
        WarmedFrame.Warm(game);

        var bytes = Allocation.Measure(warmUpRuns: 32, measuredRuns: 32, _ => game.Frame());

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);

            // What was measured, so a frame that drew nothing can never be read as a frame that allocated
            // nothing: every measured frame drew the game the warm-up waited for.
            Assert.That(
                game.Report().Workshops.Sprites,
                Is.EqualTo(TheWorkshopsANewGameStandsWith),
                "the measured frames drew no workshops");
        });
    }
}
