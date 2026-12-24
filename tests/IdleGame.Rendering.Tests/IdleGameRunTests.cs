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

    private static IdleGameArguments ASmallGame(long ticks) =>
        new(ticks, IdleGameArguments.DefaultSeed, Width: 64, Height: 64);

    [Test]
    public void Run_OfTheGame_PlaysItInAHiddenWindowAndSaysSoAsJson()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var code = Program.Run(["--ticks", "2", "--size", SmallWindow], output, error);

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
                Is.EqualTo(["idle"]).AsCollection);
            Assert.That(report.GetProperty("gpuBackend").GetString(), Is.Not.Empty);
            Assert.That(
                report.GetProperty("host").GetProperty("hostFrame").GetInt64(),
                Is.EqualTo(report.GetProperty("frames").GetInt32()));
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

        var code = Program.Run(["--size", SmallWindow, "--report", file], output, error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.Ok), error.ToString());
            Assert.That(File.ReadAllText(file), Is.EqualTo(output.ToString().TrimEnd('\r', '\n')));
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
            ["--ticks", "1000000", "--size", SmallWindow], output, error, content: null,
            longestPlay: TimeSpan.FromMilliseconds(50));

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.EqualTo(ExitCode.CheckFailed));
            Assert.That(error.ToString(), Does.Contain("1000000"));
            Assert.That(JsonDocument.Parse(output.ToString()).RootElement.GetProperty("played").GetBoolean(),
                Is.False);
        });
    }

    /// <summary>
    /// A window the run never shows: the owner games on this PC while agents work, so a run that showed or
    /// focused a window would interrupt him. No line can ask for one, and every run reports it was hidden.
    /// </summary>
    [Test]
    public void Run_HasNoWayToShowItsWindow_AndReportsThatItWasHidden()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();

        var shown = Program.Run(["--window"], output, error);

        using var game = IdleGameRun.Open(ASmallGame(ticks: 1), IdleGameRun.BesideTheProgram);
        game.Frame();
        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.EqualTo(ExitCode.UsageError), "a line asked for a window and got one");
            Assert.That(game.Report().Visible, Is.False);
        });
    }

    /// <summary>
    /// A warmed frame of the running game allocates nothing on the frame thread. A garbage collection is a
    /// hitch, so the frame path must not make one however long the game is left playing
    /// (.claude/rules/performance.md).
    /// </summary>
    [Test]
    public void Frame_OfAWarmedRun_AllocatesNoBytesOnTheFrameThread()
    {
        using var game = IdleGameRun.Open(ASmallGame(ticks: 1), IdleGameRun.BesideTheProgram);

        var bytes = Allocation.Measure(warmUpRuns: 32, measuredRuns: 32, _ => game.Frame());

        Assert.That(bytes, Is.Zero);
    }
}
