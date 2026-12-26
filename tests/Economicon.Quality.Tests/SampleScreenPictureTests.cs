// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// A capture of the sample screen is the same picture every time it is taken (work/m5-sample-screen/goal.md,
/// T7). A reference committed per machine and compared to the pixel is worth nothing against a run whose own
/// repeats disagree: the simulation has to stand still on the tick the line asked for, so every publication
/// the screen reads is that tick's and the frames after it redraw one state.
/// </summary>
/// <remarks>
/// Slow, not fast: each run loads packs, makes a device and draws until its words have settled
/// (.claude/rules/tests.md). Drawn at the size the layout file is written in, which is what the line asks for
/// when it names no size.
/// </remarks>
[Category("Slow")]
public class SampleScreenPictureTests
{
    private const int Width = 1920;
    private const int Height = 1080;

    /// <summary>
    /// Far enough in that the chart's series, the table's rows and the list have all been published several
    /// times, so a run that did not stop on this tick shows a different screen rather than the same one.
    /// </summary>
    private const int RunTick = 120;

    /// <summary>How many captures are held against one another: two show a difference, three show a drift.</summary>
    private const int Repeats = 3;

    /// <summary>The series the base screen's chart plots, each one a point a tick from tick 0 onwards.</summary>
    private const int SeriesOnTheChart = 2;

    /// <summary>
    /// How many line segments a capture at <see cref="RunTick"/> holds: a segment between every two of each
    /// series' points, so <see cref="RunTick"/> of them a series. Named here rather than only compared between
    /// the two captures, because two runs that both lost the same history would agree with one another.
    /// </summary>
    private const int SegmentsAtTheRunTick = SeriesOnTheChart * RunTick;

    /// <summary>
    /// How long a capture's frames are held back on purpose: far longer than the simulation needs to run the
    /// whole way to <see cref="RunTick"/>, so a run whose hold on it is not in place before the frames begin
    /// loses the publications of every tick in between.
    /// </summary>
    private static readonly TimeSpan LateFirstFrame = TimeSpan.FromSeconds(1);

    /// <summary>A device, a pack and a few seconds of frames; two minutes means something is stuck.</summary>
    private static readonly TimeSpan RunTimeout = ChildProcessTimeout.Of(TimeSpan.FromSeconds(120));

    private static readonly string Sample = Path.Combine(AppContext.BaseDirectory, "SampleScreen.Run.dll");

    /// <summary>
    /// Three captures of one specification, byte for byte the same picture. Before the simulation was held on
    /// the tick asked for, repeats of this run differed: the frames went on while the world ticked past it, so
    /// the picture held whatever the chart and the table had reached by the time the words settled.
    /// </summary>
    [Test]
    public async Task SampleScreenPicture_CapturedThreeTimesAtOneSpecification_IsTheSameBytesEveryTime()
    {
        using var folder = ScratchFolder.Create();

        var taken = await TheCapturesAsync(folder, Repeats);

        Assert.That(
            taken.Select(capture => capture.Sha256).Distinct(StringComparer.Ordinal).Count(),
            Is.EqualTo(1),
            $"three captures of the same specification gave different pictures: {Described(taken)}");
    }

    /// <summary>
    /// And the tick those pictures are of is the tick that was asked for, on every publication the screen
    /// reads rather than only on the one the run waits for. A run that captured a later tick would repeat
    /// itself only while nothing else on the machine disturbed its timing.
    /// </summary>
    [Test]
    public async Task SampleScreenReport_OfACapture_ShowsEveryPublicationStoppedOnTheTickAsked()
    {
        using var folder = ScratchFolder.Create();

        var taken = await TheCapturesAsync(folder, count: 1);

        var report = taken[0].Report.RootElement;
        var published = report.GetProperty("host").GetProperty("publicationTicks");
        Assert.Multiple(() =>
        {
            Assert.That(report.GetProperty("publicationTick").GetInt64(), Is.EqualTo(RunTick));
            foreach (var feed in published.EnumerateObject())
            {
                Assert.That(
                    feed.Value.GetInt64(),
                    Is.EqualTo(RunTick),
                    $"'{feed.Name}' was published at a tick the picture was not asked for");
            }
        });
    }

    /// <summary>
    /// And a capture whose frames begin long after the simulation could have run the whole way to the tick
    /// asked for draws that same picture, with every point of the chart on it. The hand-over keeps only the
    /// newest publication, so a run that let the world tick on while nothing drew would plot the few
    /// publications its frames happened to land on: two points where there should be a hundred and twenty-one.
    /// Both captures are held to <see cref="SegmentsAtTheRunTick"/> as well as to each other, so a run that
    /// lost its history cannot pass by being as broken as the run beside it.
    /// </summary>
    [Test]
    public async Task SampleScreenPicture_CapturedWithItsFirstFrameFarBehind_HoldsTheSameChartAsAnUndisturbedRun()
    {
        using var folder = ScratchFolder.Create();

        var undisturbed = await TheCaptureAsync(folder, "undisturbed.png", late: TimeSpan.Zero);
        var behind = await TheCaptureAsync(folder, "behind.png", LateFirstFrame);

        Assert.Multiple(() =>
        {
            Assert.That(
                SegmentsOf(undisturbed),
                Is.EqualTo(SegmentsAtTheRunTick),
                $"an undisturbed run did not plot every tick: {Described([undisturbed])}");
            Assert.That(
                SegmentsOf(behind),
                Is.EqualTo(SegmentsAtTheRunTick),
                $"the chart lost points to frames that began late: {Described([undisturbed, behind])}");
            Assert.That(
                behind.Sha256,
                Is.EqualTo(undisturbed.Sha256),
                $"the pictures came apart: {Described([undisturbed, behind])}");
        });
    }

    private static async Task<Capture[]> TheCapturesAsync(ScratchFolder folder, int count)
    {
        var taken = new List<Capture>(count);
        for (var repeat = 0; repeat < count; repeat++)
        {
            taken.Add(await TheCaptureAsync(
                folder,
                FormattableString.Invariant($"screen-{repeat.ToString(CultureInfo.InvariantCulture)}.png"),
                late: TimeSpan.Zero));
        }

        return [.. taken];
    }

    private static async Task<Capture> TheCaptureAsync(ScratchFolder folder, string name, TimeSpan late)
    {
        var picture = folder.PathOf(name);
        var run = await CaptureAsync(picture, late);
        Assert.That(run.ExitCode, Is.Zero, run.Output);
        return new Capture(
            Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(picture))),
            JsonDocument.Parse(run.StandardOutput));
    }

    // One run of the program written to a picture, as a player's own machine would run it, held back from its
    // first frame for as long as the caller asked.
    private static Task<CommandResult> CaptureAsync(string picture, TimeSpan late) =>
        Command.RunAsync(
            Worktree.Root,
            RunTimeout,
            "dotnet",
            [
                Sample,
                "--capture",
                picture,
                "--tick",
                RunTick.ToString(CultureInfo.InvariantCulture),
                "--size",
                FormattableString.Invariant($"{Width}x{Height}"),
                "--late-first-frame",
                ((long)late.TotalMilliseconds).ToString(CultureInfo.InvariantCulture),
            ]);

    private static int SegmentsOf(Capture capture) =>
        capture.Report.RootElement.GetProperty("host").GetProperty("render")
            .GetProperty("lineSegmentsDrawn").GetInt32();

    // What a failure reads: the fingerprint of each picture beside the tick and the line segments the frame
    // it came from drew, which is where two captures of this screen come apart.
    private static string Described(Capture[] taken) =>
        string.Join(
            ", ",
            taken.Select(capture =>
            {
                var report = capture.Report.RootElement;
                return FormattableString.Invariant(
                    $"{capture.Sha256[..16]} at tick {report.GetProperty("publicationTick")} with {SegmentsOf(capture)} line segments");
            }));

    private sealed record Capture(string Sha256, JsonDocument Report);
}
