// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.Testing;
using Economicon.UI;
using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The text scene <c>econ</c> benchmarks, drawn into a target small enough for the fast tier. One App at a
/// time in a process, and a frame's bytes are measured here, so this fixture never runs beside another. One
/// scene for the whole fixture, for the same reason: a second would be a second App.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class TextLoadTests
{
    // Few frames, because the owner games on this PC while agents work and every frame here waits for the
    // GPU; the scene's own 2560x1440 run is the benchmark's, not a test's.
    private const int WarmUpFrames = 2;
    private const int MeasuredFrames = 6;
    private const int SmallWidth = 320;
    private const int SmallHeight = 200;

    private TextLoad _load = null!;
    private string _jsonBeforeTheFirstFrame = null!;

    [OneTimeSetUp]
    public void DrawTheScene()
    {
        _load = TextLoad.Cached(SmallWidth, SmallHeight);
        _jsonBeforeTheFirstFrame = _load.LastFrameJson;
    }

    [OneTimeTearDown]
    public void ReleaseTheScene() => _load.Dispose();

    [Test]
    public void LastFrameJson_BeforeTheFirstFrame_IsTheJsonNull() =>
        Assert.That(_jsonBeforeTheFirstFrame, Is.EqualTo("null"));

    [Test]
    public void RunTick_TheWholeSceneFrameAfterFrame_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => _load.RunTick());

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void RunTick_OnceTheGlyphsAreCached_DrawsEveryGlyphOfTheSceneInOneBatch()
    {
        _load.RunTick();
        _load.RunTick();

        using var report = JsonDocument.Parse(_load.LastFrameJson);
        var frame = report.RootElement.GetProperty("frame");
        var text = report.RootElement.GetProperty("text");
        Assert.Multiple(() =>
        {
            Assert.That(text.GetProperty("glyphsDrawn").GetInt32(), Is.EqualTo(TextLoad.Glyphs));
            Assert.That(text.GetProperty("glyphsPending").GetInt32(), Is.Zero);
            Assert.That(text.GetProperty("atlas").GetProperty("refills").GetInt32(), Is.Zero);
            Assert.That(frame.GetProperty("spritesDrawn").GetInt32(), Is.EqualTo(TextLoad.Glyphs));
            Assert.That(frame.GetProperty("spritesSkipped").GetInt32(), Is.Zero);
            Assert.That(frame.GetProperty("batches").GetInt32(), Is.EqualTo(1));
            Assert.That(frame.GetProperty("targetWidth").GetInt32(), Is.EqualTo(SmallWidth));
            Assert.That(frame.GetProperty("targetHeight").GetInt32(), Is.EqualTo(SmallHeight));
        });
    }

    [Test]
    public void RunTick_FrameAfterFrame_ChangesTheDigitsOfEveryRow()
    {
        var first = TextLoad.CountFor(frame: 1, row: 0);
        var second = TextLoad.CountFor(frame: 2, row: 0);

        Assert.That(first, Is.Not.EqualTo(second));
    }

    [Test]
    public void TheScenesShape_IsTheOneTheBudgetWasMeasuredOn()
    {
        Assert.Multiple(() =>
        {
            Assert.That(TextLoad.Glyphs, Is.EqualTo(20_000));
            Assert.That(TextLoad.ChangingGlyphs, Is.EqualTo(2_000));
            Assert.That(TextLoad.SceneWidth, Is.EqualTo(2_560));
            Assert.That(TextLoad.SceneHeight, Is.EqualTo(1_440));
            Assert.That(TextLoad.BodySize, Is.EqualTo(16));
            Assert.That(TextLoad.HeadingSize, Is.EqualTo(24));
            Assert.That(GlyphAtlas.PixelSizeFor(TextLoad.BodySize), Is.EqualTo(TextLoad.BodySize));
            Assert.That(GlyphAtlas.PixelSizeFor(TextLoad.HeadingSize), Is.EqualTo(TextLoad.HeadingSize));
        });
    }

    [TestCase(0, 200, TestName = "Cached_WithNoWidth_IsRefused")]
    [TestCase(200, 0, TestName = "Cached_WithNoHeight_IsRefused")]
    public void Cached_WithATargetTheSceneCannotDrawInto_IsRefused(int width, int height) =>
        Assert.That(() => TextLoad.Cached(width, height), Throws.TypeOf<ArgumentOutOfRangeException>());
}
