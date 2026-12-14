// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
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
    // the fast tier; the scene asks for its second font at frame 8.
    private const int Frames = 96;

    private TextLoad _load = null!;
    private string _lastFrameJson = null!;

    [OneTimeSetUp]
    public void DrawTheScene()
    {
        _load = TextLoad.Refilling(SmallWidth, SmallHeight);
        for (var frame = 0; frame < Frames; frame++)
        {
            _load.RunTick();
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

    [Test]
    public void RunTick_WithGlyphsItsAtlasCannotHold_StillDrawsTheOnesItHas()
    {
        using var report = JsonDocument.Parse(_lastFrameJson);

        var text = report.RootElement.GetProperty("text");
        Assert.That(text.GetProperty("glyphsDrawn").GetInt32(), Is.GreaterThan(0));
    }

    [Test]
    public void RunTick_TheWholeRefillRun_ReportsNoFailureFromTheThreadItsGlyphsAreRasterizedOn() =>
        Assert.That(_load.Failure, Is.Null);
}
