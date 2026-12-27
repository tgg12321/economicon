// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The <c>ui-frame-load</c> row of the presentation suite, measured the way <c>econ bench</c> measures it:
/// every frame runs, the frame thread allocates nothing, the scene finds nothing wrong with its own pass,
/// and the row's counts and its one JSON object say what the frames drew (goal.md, <c>ui-frame-load</c>).
/// The window is a short one; the times are of a busy machine and are judged by nothing here.
/// </summary>
// The scene is drawn at its own 2560 by 1440 and not at a small size: its screen is the sample's own, laid
// out from the sample's own pack, and in a small window the chart the scene rests its pointer on is covered
// by its neighbour, so the scene refuses to start at all. The window is the small part instead.
[NonParallelizable]
public class UiFrameLoadScenarioTests
{
    // Frames enough that the pass's own observations - the publications, the sorts, the rows laid out - are
    // all of measured frames, and few enough that the whole pass is seconds on a machine with no GPU. The
    // window is counted in frames and the simulation publishes on a clock of its own, 40 ticks a second, so
    // the two have to be weighed against each other: 28 frames of this screen are about 25 ms on a machine
    // with a GPU, which is one tick, and a pass that fell between two ticks bound no publication at all and
    // failed the scene's own rule for it (progress.md, T7). These 196 are worth six ticks or more, and worth
    // more still on a machine whose frames are slower, so a pass that binds nothing means the screen is
    // bound to nothing rather than that the window landed inside one tick. A multiple of the sorting
    // interval, so the sorts the window asked for are the sorts it counts.
    private const int WarmUpFrames = 4;
    private const int MeasuredFrames = 192;

    // Sorted again every seventh frame rather than the scene's own 144, so sorting frames fall inside a
    // window of this length: what a sort costs is part of what the row measures.
    private const int SortEveryFrames = 7;

    /// <summary>
    /// One measured pass of the row: it is timed on the intervals between its frames' completions, as every
    /// drawn row of the suite is, its frame thread allocates not one byte while the loading threads' own are
    /// reported beside it, and the sorting and binding frames the window asked for really ran.
    /// </summary>
    [Test]
    [Category("Slow")]
    public void UiFrameLoadRow_OverAShortWindow_MeasuresDrawnFramesThatAllocateNothingOnTheFrameThread()
    {
        using var suite = new PresentationSuite();
        var scenario = suite.UiFrameLoadScenarioOf(
            () => new UiFrameLoad(
                UiFrameLoad.SceneWidth, UiFrameLoad.SceneHeight, UiFrameLoad.SceneRate, SortEveryFrames),
            WarmUpFrames,
            MeasuredFrames);

        var measurement = ScenarioMeasurement.Of(scenario, TimeProvider.System);

        var counts = scenario.Counts!();
        var report = scenario.LastTickJson!();
        TestContext.Out.WriteLine(report);
        TestContext.Out.WriteLine(string.Join(", ", counts.Select(count => $"{count.Key}={count.Value}")));
        TestContext.Out.WriteLine(scenario.Produced!());
        using var json = JsonDocument.Parse(report);
        Assert.Multiple(() =>
        {
            Assert.That(scenario.Name, Is.EqualTo(PresentationSuite.UiFrameLoadName));
            Assert.That(measurement.AllocatedOnTheTickThread, Is.Zero);
            Assert.That(measurement.MedianNanoseconds, Is.Positive);
            Assert.That(
                measurement.TimingMetric, Is.EqualTo(ScenarioMeasurement.FrameCompletionIntervals));
            Assert.That(scenario.Faults!(), Is.Empty);
            Assert.That(
                scenario.MeasuredUnder!(),
                Does.Contain($"{UiFrameLoad.SceneWidth}x{UiFrameLoad.SceneHeight}"));

            // What the measured frames did, so the zero above is a zero over frames that bound rows and
            // sorted ten thousand of them rather than over frames that stood still.
            Assert.That(counts["framesRun"], Is.EqualTo(WarmUpFrames + MeasuredFrames));
            Assert.That(counts["sortsRun"], Is.EqualTo((WarmUpFrames + MeasuredFrames) / SortEveryFrames));
            Assert.That(counts["framesWithNewRows"], Is.Positive);
            Assert.That(
                counts["rowsLaidOut"],
                Is.InRange(1, counts["visibleRows"] + UiFrameLoad.RowsBeyondTheBox));
            // The view scrolled on every frame of the pass past its first, and left the table somewhere
            // other than its first row: the element of the scene's shape a lighter frame would drop in
            // silence, carried by the JSON a run is read from (progress.md, adversary round 1).
            Assert.That(
                json.RootElement.GetProperty("framesThatScrolled").GetInt64(),
                Is.EqualTo(json.RootElement.GetProperty("frames").GetInt64() - 1));
            Assert.That(json.RootElement.GetProperty("scrollOffset").GetInt32(), Is.Positive);
            Assert.That(json.RootElement.GetProperty("noteOpen").GetBoolean(), Is.True);
            Assert.That(json.RootElement.GetProperty("developerToolsOpen").GetBoolean(), Is.False);
        });
    }
}
