// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// What a frame of the nested-container scene lays out again: one changed text costs the changed widget
/// alone, a frame nothing changed in costs nothing, and a scale change costs the whole screen (goal.md,
/// <c>Performance</c>). One test in its own fixture, because the counts follow one another over a pass and
/// the scene holds a GPU device no other fixture may hold at the same time.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class LayoutLoadCountTests
{
    private const int ScaleEveryFrames = 2;
    private const int Widgets = 200;
    private const int AreaWidth = 320;
    private const int AreaHeight = 192;

    private LayoutLoad _load = null!;

    [OneTimeSetUp]
    public void StartTheScene() =>
        _load = LayoutLoad.AtSize(Widgets, AreaWidth, AreaHeight, ScaleEveryFrames);

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load?.Dispose();

    [Test]
    public void RunTick_OverTheFramesOfAPass_LaysOutOnlyWhatChanged()
    {
        // The pass's first frame changes one widget's text, which moves nothing around it.
        _load.BeforeTick();
        _load.RunTick();
        var afterAChangedText = WidgetsLaidOut();

        // A frame nothing changed in: the cache answers the whole screen.
        _load.RunTick();
        var afterNothingChanged = WidgetsLaidOut();

        // The next frame is the one the scene changes the scale on: every widget's box is in other pixels now.
        _load.BeforeTick();
        _load.RunTick();
        var afterAScaleChange = WidgetsLaidOut();

        Assert.Multiple(() =>
        {
            Assert.That(afterAChangedText, Is.EqualTo(1), "one changed text");
            Assert.That(afterNothingChanged, Is.Zero, "nothing changed");
            Assert.That(afterAScaleChange, Is.EqualTo(Widgets), "a scale change");
            Assert.That(_load.ScaleChangesRun, Is.EqualTo(1), "the scale changes of the pass");
        });
    }

    private int WidgetsLaidOut()
    {
        using var json = JsonDocument.Parse(_load.LastFrameJson);
        return json.RootElement.GetProperty("widgetsLaidOut").GetInt32();
    }
}
