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

    private static async Task<Capture[]> TheCapturesAsync(ScratchFolder folder, int count)
    {
        var taken = new List<Capture>(count);
        for (var repeat = 0; repeat < count; repeat++)
        {
            var picture = folder.PathOf(
                FormattableString.Invariant($"screen-{repeat.ToString(CultureInfo.InvariantCulture)}.png"));
            var run = await CaptureAsync(picture);
            Assert.That(run.ExitCode, Is.Zero, run.Output);
            taken.Add(new Capture(
                Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(picture))),
                JsonDocument.Parse(run.StandardOutput)));
        }

        return [.. taken];
    }

    // One run of the program written to a picture, as a player's own machine would run it.
    private static Task<CommandResult> CaptureAsync(string picture) =>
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
            ]);

    // What a failure reads: the fingerprint of each picture beside the tick and the line segments the frame
    // it came from drew, which is where two captures of this screen come apart.
    private static string Described(Capture[] taken) =>
        string.Join(
            ", ",
            taken.Select(capture =>
            {
                var report = capture.Report.RootElement;
                var lines = report.GetProperty("host").GetProperty("render")
                    .GetProperty("lineSegmentsDrawn").GetInt32();
                return FormattableString.Invariant(
                    $"{capture.Sha256[..16]} at tick {report.GetProperty("publicationTick")} with {lines} line segments");
            }));

    private sealed record Capture(string Sha256, JsonDocument Report);
}
