// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Text;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

[NonParallelizable]
public class BrightSceneTests
{
    private const int Width = 256;
    private const int Height = 128;

    private static readonly PixelBlock Lamp = new(40, 50, 24, 24);

    private App _app;
    private MemoryStream _logLines;
    private JsonLinesLog _log;
    private BrightStage _stage;
    private OffscreenTarget _target;

    [OneTimeSetUp]
    public void SetTheStage()
    {
        _app = new App();
        _logLines = new MemoryStream();
        _log = new JsonLinesLog(_logLines, world: 0, LogLevel.Information);
        _stage = new BrightStage(_app, _log);
        _target = _stage.Renderer.CreateOffscreenTarget(Width, Height);
    }

    [OneTimeTearDown]
    public void ClearTheStage()
    {
        _target?.Dispose();
        _stage?.Dispose();
        _log?.Dispose();
        _logLines?.Dispose();
        _app?.Dispose();
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Glow_AboveWhite_SpreadsPastTheEdgeOfWhatGivesIt(bool coarse)
    {
        var pixels = Draw(BrightStage.Look with { CoarseBloom = coarse }, glow: 6);
        BrightStage.Save(_target, $"bright-scene-lamp-{(coarse ? "coarse" : "fine")}.png");

        Assert.Multiple(() =>
        {
            Assert.That(RedAt(pixels, 30, 62), Is.GreaterThan(BrightStage.Dark.Red + 20), "ten pixels from the lamp");
            Assert.That(
                RedAt(pixels, 20, 62), Is.LessThan(RedAt(pixels, 30, 62)), "twenty pixels from it, against ten");
            Assert.That(RedAt(pixels, 250, 5), Is.LessThan(RedAt(pixels, 20, 62)), "the far corner");
            Assert.That(RedAt(pixels, 52, 62), Is.GreaterThan(240), "the lamp itself");
        });
    }

    [Test]
    public void Glow_BelowTheThreshold_SpreadsNothing()
    {
        var pixels = Draw(BrightStage.Look with { BloomThreshold = 1.5f }, glow: 1.4f);

        Assert.That(CountOutsideTheLamp(pixels), Is.Zero);
    }

    [Test]
    public void Glow_WithNoBloomStrength_SpreadsNothing()
    {
        var pixels = Draw(BrightStage.Look with { BloomStrength = 0 }, glow: 6);

        Assert.That(CountOutsideTheLamp(pixels), Is.Zero);
    }

    [Test]
    public void Glow_OfALitMeshsCells_SpreadsOnlyWhenTheMaterialTakesItPastWhite()
    {
        var plain = CountOutsideTheLamp(DrawACell(glow: 1));
        var strong = DrawACell(glow: 6);

        Assert.Multiple(() =>
        {
            Assert.That(plain, Is.Zero, "a glow of the cell's own colour");
            Assert.That(RedAt(strong, 30, 62), Is.GreaterThan(BrightStage.Dark.Red + 20), "six times that");
        });

        byte[] DrawACell(float glow)
        {
            _stage.Begin(_target, BrightStage.Dark);
            _stage.Renderer.UseBrightScene(BrightStage.Look);
            _stage.GlowingCell(Lamp, BrightStage.White, glow);
            _stage.Renderer.EndFrame();
            return BrightStage.Read(_target);
        }
    }

    [Test]
    public void Glow_OfOnePixel_SpreadsTheSameWhereverThePixelStands()
    {
        var spread = Enumerable.Range(0, 8).Select(at =>
        {
            _stage.Begin(_target, default);
            _stage.Renderer.UseBrightScene(BrightStage.Look with { BloomStrength = 1 });
            _stage.Glowing(new PixelBlock(100 + at, 60, 1, 1), BrightStage.White, 400);
            _stage.Renderer.EndFrame();
            return BrightStage.Read(_target).Sum(channel => (long)channel);
        }).ToArray();
        TestContext.Out.WriteLine(string.Join(' ', spread));

        Assert.That(spread.Max() - spread.Min(), Is.LessThan(spread.Average() / 5), "light spread, in channel steps");
    }

    [Test]
    public void ColoursBelowWhite_StayAsAnOrdinarySceneDrawsThem()
    {
        var ordinary = DrawGreys(bright: false);
        var bright = DrawGreys(bright: true);

        for (var step = 0; step < 16; step++)
        {
            var (was, now) = (RedAt(ordinary, step * 16 + 8, 64), RedAt(bright, step * 16 + 8, 64));
            Assert.That(was - now, was < 230 ? Is.Zero : Is.InRange(0, 13), $"a grey of {was}");
        }

        byte[] DrawGreys(bool bright)
        {
            _stage.Begin(_target, BrightStage.Dark);
            if (bright)
            {
                _stage.Renderer.UseBrightScene(BrightStage.Look);
            }

            for (var step = 0; step < 16; step++)
            {
                var grey = (byte)(step * 17);
                _stage.Glowing(new PixelBlock(step * 16, 0, 16, Height), new Rgba(grey, grey, grey, 255), 1);
            }

            _stage.Renderer.EndFrame();
            return BrightStage.Read(_target);
        }
    }

    [Test]
    public void Exposure_DarkensTheSceneAndWhatItSpills()
    {
        var half = Draw(BrightStage.Look with { Exposure = 0.5f }, glow: 1.5f);

        Assert.Multiple(() =>
        {
            Assert.That(RedAt(half, 52, 62), Is.EqualTo(191).Within(1), "the lamp");
            Assert.That(RedAt(half, 250, 5), Is.EqualTo(BrightStage.Dark.Red / 2).Within(1), "the background");
            Assert.That(RedAt(half, 39, 62), Is.EqualTo(BrightStage.Dark.Red / 2).Within(1), "beside the lamp");
        });
    }

    [Test]
    public void OverlaysAndInterface_OverAGlowingScene_KeepTheirOwnColours()
    {
        var overlay = new Rgba(250, 130, 3, 255);
        var button = new Rgba(255, 255, 255, 255);
        _stage.Begin(_target, BrightStage.Dark);
        _stage.Renderer.UseBrightScene(BrightStage.Look with { Exposure = 2 });
        _stage.Glowing(Lamp, BrightStage.White, 20);
        _stage.Renderer.DrawRectangle(RenderPass.Overlays, new Vector2(30, 40), new Vector2(20, 20), overlay);
        _stage.Renderer.DrawRectangle(RenderPass.Ui, new Vector2(50, 60), new Vector2(40, 30), button);
        _stage.Renderer.EndFrame();
        var pixels = BrightStage.Read(_target);

        Assert.Multiple(() =>
        {
            Assert.That(Pixels.CountOtherThan(pixels, Width, new PixelBlock(30, 40, 20, 20), overlay), Is.Zero);
            Assert.That(Pixels.CountOtherThan(pixels, Width, new PixelBlock(50, 60, 40, 30), button), Is.Zero);
        });
    }

    [TestCase(128, false)]
    [TestCase(101, false)]
    [TestCase(101, true)]
    public void Views_SideBySide_EachBloomAsIfTheyWereAlone(int split, bool coarse)
    {
        var look = BrightStage.Look with { CoarseBloom = coarse };
        TexelRect[] views = [new(0, 0, split, Height), new(split, 0, Width - split, Height)];
        var lamp = new PixelBlock(split - 12, 50, 12, 24);

        _stage.Begin(_target, BrightStage.Dark);
        _stage.Renderer.UseBrightScene(look, views);
        _stage.Glowing(lamp, BrightStage.White, 20);
        var viewsBloomed = _stage.Renderer.EndFrame().BrightViews;
        var both = BrightStage.Read(_target);
        BrightStage.Save(_target, $"bright-scene-two-views-{split}-{coarse}.png");

        using var alone = _stage.Renderer.CreateOffscreenTarget(split, Height);
        _stage.Begin(alone, BrightStage.Dark);
        _stage.Renderer.UseBrightScene(look);
        _stage.Glowing(lamp, BrightStage.White, 20);
        _stage.Renderer.EndFrame();
        var left = BrightStage.Read(alone);

        var furthest = 0;
        for (var y = 0; y < Height; y++)
        {
            for (var x = 0; x < split; x++)
            {
                furthest = Math.Max(furthest, Math.Abs(RedAt(both, x, y) - left[((y * split) + x) * 4]));
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(viewsBloomed, Is.EqualTo(2));
            Assert.That(
                Pixels.CountOtherThan(both, Width, new PixelBlock(split, 0, Width - split, Height), BrightStage.Dark),
                Is.Zero, "pixels of the dark view that the lit one reached");
            Assert.That(RedAt(both, split - 20, 62), Is.GreaterThan(BrightStage.Dark.Red + 20), "beside the lamp");
            Assert.That(furthest, Is.LessThanOrEqualTo(1), "the lit view against a picture of it alone");
        });
    }

    [Test]
    public void Views_ThatLeaveSomeOfThePictureOut_ShowTheRestWithoutBloom()
    {
        _stage.Begin(_target, BrightStage.Dark);
        _stage.Renderer.UseBrightScene(BrightStage.Look, [new TexelRect(0, 0, 50, Height)]);
        _stage.Glowing(Lamp, BrightStage.White, 20);
        _stage.Renderer.EndFrame();
        var pixels = BrightStage.Read(_target);

        Assert.Multiple(() =>
        {
            Assert.That(RedAt(pixels, 60, 62), Is.GreaterThan(240), "the part of the lamp outside the view");
            Assert.That(RedAt(pixels, 70, 62), Is.EqualTo(BrightStage.Dark.Red), "beside it");
            Assert.That(RedAt(pixels, 35, 62), Is.GreaterThan(BrightStage.Dark.Red), "inside the view");
        });
    }

    [Test]
    public void AnOrdinaryFrame_AfterABrightOne_IsDrawnToTheBitAsBefore()
    {
        var before = DrawOrdinary();
        Draw(BrightStage.Look, glow: 6);
        var after = DrawOrdinary();

        Assert.That(Pixels.CountDifferingFrom(before, after), Is.Zero);

        byte[] DrawOrdinary()
        {
            _stage.Begin(_target, BrightStage.Dark);
            _stage.Glowing(Lamp, new Rgba(200, 90, 40, 255), 1);
            _stage.Renderer.DrawRectangle(RenderPass.Scene, new Vector2(60, 60), new Vector2(50, 20), new Rgba(40, 60, 20, 90));
            _stage.Renderer.DrawLine(RenderPass.Scene, [new(0, 0), new(200, 100)], 3, BrightStage.White);
            var report = _stage.Renderer.EndFrame();
            Assert.That(report.BrightScene, Is.Null);
            Assert.That(report.ToJson(), Does.Contain("\"brightScene\":null"));
            return BrightStage.Read(_target);
        }
    }

    [Test]
    public void SpritesAndLinesOfABrightScene_AreDrawnWithItsMeshes()
    {
        var sprite = new Rgba(200, 90, 40, 255);
        _stage.Begin(_target, BrightStage.Dark);
        _stage.Renderer.UseBrightScene(BrightStage.Look);
        _stage.Renderer.DrawRectangle(RenderPass.Scene, new Vector2(60, 60), new Vector2(50, 20), sprite);
        _stage.Renderer.DrawLine(RenderPass.Scene, [new(20, 20), new(200, 20)], 4, sprite);
        _stage.Renderer.EndFrame();
        var pixels = BrightStage.Read(_target);

        Assert.Multiple(() =>
        {
            Assert.That(Pixels.CountOtherThan(pixels, Width, new PixelBlock(60, 60, 50, 20), sprite), Is.Zero);
            Assert.That(Pixels.CountOtherThan(pixels, Width, new PixelBlock(20, 18, 180, 4), sprite), Is.Zero);
        });
    }

    [Test]
    public void ABrightScene_WithNothingDrawnInIt_StillExposesItsBackground()
    {
        _stage.Begin(_target, new Rgba(100, 50, 20, 0));
        _stage.Renderer.UseBrightScene(BrightStage.Look with { Exposure = 2 });
        _stage.Renderer.EndFrame();

        Assert.That(Pixels.CountOtherThan(BrightStage.Read(_target), 200, 100, 40, 0), Is.Zero);
    }

    [TestCase(1, 1)]
    [TestCase(3, 200)]
    [TestCase(200, 3)]
    public void ABrightScene_InATinyPicture_IsDrawn(int width, int height)
    {
        using var target = _stage.Renderer.CreateOffscreenTarget(width, height);
        foreach (var coarse in new[] { false, true })
        {
            _stage.Begin(target, BrightStage.Dark);
            _stage.Renderer.UseBrightScene(BrightStage.Look with { CoarseBloom = coarse, BloomWidth = 1 });
            _stage.Glowing(new PixelBlock(0, 0, 1, 1), BrightStage.White, 20);
            _stage.Renderer.EndFrame();

            Assert.That(BrightStage.Read(target)[0], Is.GreaterThan(240));
        }
    }

    [Test]
    public void FrameReport_OfABrightScene_SaysWhatItWasDrawnWith()
    {
        _stage.Begin(_target, BrightStage.Dark);
        _stage.Renderer.UseBrightScene(BrightStage.Look);
        var report = _stage.Renderer.EndFrame();

        Assert.Multiple(() =>
        {
            Assert.That(report.BrightScene, Is.EqualTo(BrightStage.Look));
            Assert.That(report.ToJson(), Does.Contain(
                "\"brightPicture\":\"r16g16b16a16_float\",\"brightScene\":{\"exposure\":1,\"bloomThreshold\":1,\"bloomStrength\":0.5,\"bloomWidth\":0.2,\"coarseBloom\":false,\"views\":1}"));
        });
    }

    [Test]
    public void UseBrightScene_OnADeviceWithoutThePictureFormat_DrawsAnOrdinarySceneAndSaysSoOnce()
    {
        using var stage = new BrightStage(_app, _log, static _ => false);
        using var target = stage.Renderer.CreateOffscreenTarget(Width, Height);
        var ordinary = DrawOn(stage, target, look: null);
        var asked = DrawOn(stage, target, BrightStage.Look);
        DrawOn(stage, target, BrightStage.Look);
        _log.Flush();

        var notes = Encoding.UTF8.GetString(_logLines.ToArray()).Split('\n')
            .Count(line => line.Contains("cannot draw into a r16g16b16a16_float picture", StringComparison.Ordinal));
        Assert.Multiple(() =>
        {
            Assert.That(Pixels.CountDifferingFrom(ordinary, asked), Is.Zero);
            Assert.That(notes, Is.EqualTo(1));
        });

        static byte[] DrawOn(BrightStage stage, OffscreenTarget target, BrightScene? look)
        {
            stage.Begin(target, BrightStage.Dark);
            if (look is { } given)
            {
                stage.Renderer.UseBrightScene(given);
            }

            stage.Glowing(Lamp, BrightStage.White, 6);
            var report = stage.Renderer.EndFrame();
            Assert.That(report.BrightPicture, Is.Null);
            Assert.That(report.BrightScene, Is.Null);
            return BrightStage.Read(target);
        }
    }

    [Test]
    public void SceneColour_WithoutTheSmallFormat_BloomsInTheScenesOwn()
    {
        var chosen = SceneColour.Choose(format => format == SceneColour.Light);

        Assert.That(chosen, Is.EqualTo(new SceneColour(SceneColour.Light, SceneColour.Light)));
    }

    [TestCase(0f, 1f, 1f, 0.1f, "exposure")]
    [TestCase(float.NaN, 1f, 1f, 0.1f, "exposure")]
    [TestCase(1f, -1f, 1f, 0.1f, "bloomThreshold")]
    [TestCase(1f, 1f, float.PositiveInfinity, 0.1f, "bloomStrength")]
    [TestCase(1f, 1f, 1f, 0f, "bloomWidth")]
    [TestCase(1f, 1f, 1f, 1.1f, "bloomWidth")]
    public void UseBrightScene_WithAValueNothingCanBeDrawnWith_NamesIt(
        float exposure, float threshold, float strength, float width, string field)
    {
        _stage.Begin(_target, BrightStage.Dark);
        var fault = Assert.Throws<ArgumentOutOfRangeException>(
            () => _stage.Renderer.UseBrightScene(new BrightScene(exposure, threshold, strength, width)));
        _stage.Renderer.EndFrame();

        Assert.That(fault!.Message, Does.Contain(field));
    }

    [Test]
    public void UseBrightScene_WithViewsThatCannotBloomApart_RefusesThem()
    {
        var renderer = _stage.Renderer;
        _stage.Begin(_target, BrightStage.Dark);
        Assert.Multiple(() =>
        {
            Assert.Throws<ArgumentOutOfRangeException>(
                () => renderer.UseBrightScene(BrightStage.Look, [new TexelRect(200, 0, 57, 10)]));
            Assert.Throws<ArgumentException>(
                () => renderer.UseBrightScene(BrightStage.Look, [new(0, 0, 20, 20), new(19, 19, 20, 20)]));
        });
        renderer.UseBrightScene(BrightStage.Look);
        Assert.Throws<InvalidOperationException>(() => renderer.UseBrightScene(BrightStage.Look));
        renderer.EndFrame();
    }

    [Test]
    public void DrawMesh_WithAGlowPastTheMost_IsRefused()
    {
        _stage.Begin(_target, BrightStage.Dark);
        Assert.Throws<ArgumentOutOfRangeException>(
            () => _stage.Glowing(Lamp, BrightStage.White, MeshMaterial.MostGlow + 1));
        _stage.Renderer.EndFrame();
    }

    [Test]
    public void BrightFrames_OneAfterAnother_AllocateNothing()
    {
        TexelRect[] views = [new(0, 0, 100, Height), new(100, 0, Width - 100, Height)];
        var allocated = Allocation.Measure(8, 64, frame =>
        {
            _stage.Begin(_target, BrightStage.Dark);
            _stage.Renderer.UseBrightScene(BrightStage.Look with { BloomWidth = (frame % 9 + 1) / 10f }, views);
            _stage.Glowing(Lamp, BrightStage.White, 6);
            _stage.Renderer.EndFrame();
        });

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void BloomLevels_OfViewsSideBySide_ShareNoTexelAndFillTheLevel()
    {
        for (var split = 1; split < Width; split++)
        {
            for (var level = 0; level < BloomLevels.MostIn(Width, Height); level++)
            {
                var left = BloomLevels.AreaOf(new TexelRect(0, 0, split, Height), level);
                var right = BloomLevels.AreaOf(new TexelRect(split, 0, Width - split, Height), level);
                var whole = BloomLevels.AreaOf(new TexelRect(0, 0, Width, Height), level);

                Assert.That(right.Left, Is.EqualTo(left.Width), $"split at {split}, level {level}");
                Assert.That(left.Width + right.Width, Is.EqualTo(whole.Width), $"split at {split}, level {level}");
            }
        }
    }

    [Test]
    public void BloomLevels_OfANarrowView_StopBeforeItsAreaIsEmpty()
    {
        for (var left = 0; left < 64; left++)
        {
            var view = new TexelRect(left, 0, 5, 100);
            var levels = BloomLevels.Of(BrightStage.Look with { BloomWidth = 1 }, view);

            Assert.That(BloomLevels.AreaOf(view, levels.End - 1).Width, Is.Positive, $"a view from {left}");
        }
    }

    private static int RedAt(byte[] pixels, int x, int y) => pixels[((y * Width) + x) * OffscreenTarget.BytesPerPixel];

    private static int CountOutsideTheLamp(byte[] pixels) =>
        Pixels.CountOtherThan(pixels, BrightStage.Dark.Red, BrightStage.Dark.Green, BrightStage.Dark.Blue, 255)
        - (Lamp.Width * Lamp.Height);

    private byte[] Draw(BrightScene look, float glow)
    {
        _stage.Begin(_target, BrightStage.Dark);
        _stage.Renderer.UseBrightScene(look);
        _stage.Glowing(Lamp, BrightStage.White, glow);
        _stage.Renderer.EndFrame();
        return BrightStage.Read(_target);
    }
}
