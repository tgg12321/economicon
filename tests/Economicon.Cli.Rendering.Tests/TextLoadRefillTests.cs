// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The refill run of the text scene: an atlas too small for the scene's glyphs, so it is thrown out and
/// filled again while frames draw, and a second font arriving part way through. Drawn into a small target,
/// as <see cref="TextLoadTests"/> is, and never beside another fixture: one App at a time in a process.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class TextLoadRefillTests
{
    private const int SmallWidth = 320;
    private const int SmallHeight = 200;

    // Long enough for the atlas to be thrown out and for the second font's read to finish, short enough for
    // the fast tier.
    private const int Frames = 96;

    // The frame the second font is read at: far enough in that frames are drawing by then, far enough from
    // the last that the run goes on drawing with both fonts after it.
    private const int SecondFontAtFrame = 8;

    // The frames the allocation test draws after the run above, few because each one waits for the GPU.
    private const int WarmUpFrames = 2;
    private const int MeasuredFrames = 60;

    private TextLoad _load = null!;
    private string _lastFrameJson = null!;

    [OneTimeSetUp]
    public void DrawTheScene()
    {
        _load = TextLoad.Refilling(SmallWidth, SmallHeight, SecondFontAtFrame);
        for (var frame = 0; frame < Frames; frame++)
        {
            _load.RunTick();

            // A measured frame never waits for the glyph work, so on a fast machine this loop can finish
            // every frame before the first pass rasterizes anything and the last frame would report an atlas
            // that holds nothing. Waiting here settles what each frame reports without moving any work onto
            // the frame thread.
            _load.WaitForTheGlyphWork();
        }

        _lastFrameJson = _load.LastFrameJson;
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load.Dispose();

    [Test]
    public void RunTick_WithAnAtlasTooSmallForTheScene_ThrowsThePagesGlyphsOutAndFillsThemAgain()
    {
        using var report = JsonDocument.Parse(_lastFrameJson);

        var atlas = report.RootElement.GetProperty("text").GetProperty("atlas");
        Assert.Multiple(() =>
        {
            Assert.That(atlas.GetProperty("refills").GetInt32(), Is.GreaterThan(0));
            Assert.That(atlas.GetProperty("glyphsCached").GetInt32(), Is.GreaterThan(0));
        });
    }

    [Test]
    public void RunTick_WhileTheFramesDraw_ReadsTheScenesSecondFont() =>
        Assert.That(_load.FontsRead, Is.EqualTo(2));

    // Over the run and not over the last frame: a page thrown out and filled again is held back until all of
    // it has reached the GPU, so whether any one frame draws depends on where in that handover it falls.
    [Test]
    public void RunTick_WithGlyphsItsAtlasCannotHold_StillDrawsTheOnesItHas() =>
        Assert.That(_load.GlyphsDrawn, Is.GreaterThan(0));

    [Test]
    public void RunTick_TheWholeRefillRun_ReportsNoFailureFromTheThreadItsGlyphsAreRasterizedOn() =>
        Assert.That(_load.Failure, Is.Null);

    // The refilling run's frames draw while its atlas is thrown out and filled again, which allocates on the
    // threads that rasterize and read; the frame thread itself still allocates not one byte
    // (work/m4-frame-bench/goal.md, "Loading and refill remain inside the measured proof").
    [Test]
    public void RunTick_WhileItsAtlasIsBeingRefilled_AllocatesNothingOnTheFrameThread()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => _load.RunTick());

        Assert.That(allocated, Is.Zero);
    }
}
