// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The two options the host rows take for the frame-budget work: how many frames they keep in flight, and
/// whether each frame's submit, poll and completion stamps are reported beside the row
/// (work/m4-d3d12-frame-budget, T2).
/// </summary>
internal sealed class BenchHostTraceOptionsTests
{
    [Test]
    public void Of_NoHostOptions_KeepsOneFrameInFlightAndStampsNothing()
    {
        var options = BenchOptions.Of("presentation", []);

        Assert.That(options, Is.Not.Null);
        Assert.That(options!.Value.FramesInFlight, Is.EqualTo(PresentationSuite.HostFramesInFlight));
        Assert.That(options.Value.TraceFences, Is.False);
        Assert.That(options.Value.VisibleWindow, Is.False);
    }

    /// <summary>
    /// The report flow's own option: a word of its own with no value after it, so the scenario named by
    /// <c>--only</c> after it is still read as a scenario (BenchOptions.Of). A scene that draws is hidden
    /// unless the line asks for the window.
    /// </summary>
    [Test]
    public void Of_TheVisibleWindow_AsksForItAndLeavesTheRestOfTheLineReadable()
    {
        var options = BenchOptions.Of(
            "presentation", ["--visible-window", "--only", PresentationSuite.MomentReportName]);

        Assert.That(options, Is.Not.Null);
        Assert.That(options!.Value.VisibleWindow, Is.True);
        Assert.That(options.Value.Only, Is.EqualTo(new[] { PresentationSuite.MomentReportName }));
    }

    [TestCase("1", 1)]
    [TestCase("2", 2)]
    [TestCase("3", 3)]
    public void Of_FramesInFlightAndTraceFences_ReadsTheDepthAndAsksForTheStamps(string word, int depth)
    {
        var options = BenchOptions.Of("presentation", ["--frames-in-flight", word, "--trace-fences", "--json"]);

        Assert.That(options, Is.Not.Null);
        Assert.That(options!.Value.FramesInFlight, Is.EqualTo(depth));
        Assert.That(options.Value.TraceFences, Is.True);
        Assert.That(options.Value.Json, Is.True);
    }

    // A depth no renderer accepts is a usage error of the command line, not an exception out of the pass.
    [TestCase("0")]
    [TestCase("4")]
    [TestCase("two")]
    [TestCase("--trace-fences")]
    public void Of_AFramesInFlightNoRendererAccepts_IsNoOptionLine(string depth)
    {
        Assert.That(BenchOptions.Of("presentation", ["--frames-in-flight", depth]), Is.Null);
    }
}
