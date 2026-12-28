// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render.Tests;

// One App at a time in a process, and allocation is measured here, so this fixture never runs beside another.
[NonParallelizable]
public class SpriteTests
{
    // A target big enough that every block checked below is many pixels across, and small enough that a frame
    // on a software GPU stays well inside a fast test's 1 s.
    private const int TargetWidth = 64;
    private const int TargetHeight = 32;

    // The numbered-tile texture: every texel has a colour of its own, so a sub-rectangle drawn mirrored,
    // turned or one texel off cannot pass.
    private const int TextureWidth = 4;
    private const int TextureHeight = 2;

    // Each texel is drawn over a block of this many pixels on a side, at a pixel-aligned position, so no
    // pixel's centre lies on an edge between two texels and every pixel has one right colour on any GPU.
    private const int TexelSize = 8;

    // How many columns of a two-texel sprite drawn at that size linear filtering mixes strongly enough for a
    // test to count on: the columns WhereTheTexelsMeet picks out.
    private const int MixedColumns = 4;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private Texture _tiles;
    private Texture _white;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void CreateTheAppTheTargetAndTheTextures()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(_app, Settings, _log);
            _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
            _tiles = _renderer.CreateTexture(TextureWidth, TextureHeight, NumberedTiles());

            // One opaque white texel, so a sprite drawn through it shows its tint and nothing else.
            _white = _renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
            _pixels = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];

            // The frames that carry both textures' pixels to the GPU, so every test below draws them rather
            // than having them skipped (T7).
            Uploads.Finish(_renderer, _target, _tiles, _white);
        }
        catch
        {
            DisposeTheTexturesTheTargetAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheTexturesTheTargetAndTheApp()
    {
        try
        {
            try
            {
                _white?.Dispose();
                _tiles?.Dispose();
                _target?.Dispose();
            }
            finally
            {
                try
                {
                    _renderer?.Dispose();
                }
                finally
                {
                    _log?.Dispose();
                }
            }
        }
        finally
        {
            _app?.Dispose();
        }
    }

    private static RendererSettings Settings =>
        new(
            RendererSettings.DefaultFramesInFlight,
            RendererSettings.DefaultSpritesPerFrame,
            RendererSettings.DefaultUploadBytesPerFrame);

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba White => new(255, 255, 255, 255);

    private static Material PointSampled => new(TextureFilter.Nearest);

    private static Material Smoothed => new(TextureFilter.Linear);

    // These tests place sprites on the target's own pixels, so every pass draws through the camera whose
    // world units are those pixels (T4).
    private static OrthographicCamera InPixels => OrthographicCamera.OverPixels(TargetWidth, TargetHeight);

    // Every texel of a 2 by 1 sub-rectangle in turn, drawn 8 pixels to the texel: a sprite that sampled the
    // whole texture, the wrong texels, or them mirrored cannot pass.
    [Test]
    public void DrawSprite_OfASubRectangleOfATexture_PutsEachTexelOnExactlyTheExpectedPixels(
        [Values(0, 2)] int sourceLeft,
        [Values(0, 1)] int sourceTop,
        [Values(0, 1)] int texelX)
    {
        TestContext.Out.WriteLine($"GPU backend: {_app.GpuBackend}, device: {_app.GpuDevice}");
        var sprite = new Sprite(
            new Vector2(16, 8),
            new Vector2(2 * TexelSize, TexelSize),
            new TexelRect(sourceLeft, sourceTop, 2, 1),
            White);

        DrawOverAClearedTarget(_tiles, PointSampled, sprite);

        var block = new PixelBlock(16 + (texelX * TexelSize), 8, TexelSize, TexelSize);
        var texel = Texel(sourceLeft + texelX, sourceTop);
        Assert.That(
            Pixels.CountOtherThan(_pixels, TargetWidth, block, texel.Red, texel.Green, texel.Blue, texel.Alpha),
            Is.Zero);
    }

    // The tint multiplies the texel, each channel of both a fraction of 255 (the decision record, T3). A
    // channel may be 1 out: the GPU rounds in its own fixed-point maths.
    [Test]
    public void DrawSprite_WithATint_MultipliesEachTexelByTheTint()
    {
        var tint = new Rgba(128, 64, 255, 255);
        var sprite = new Sprite(
            new Vector2(16, 8), new Vector2(TexelSize, TexelSize), new TexelRect(0, 0, 1, 1), tint);

        DrawOverAClearedTarget(_tiles, PointSampled, sprite);

        var texel = Texel(0, 0);
        Assert.That(
            Pixels.FurthestChannelFrom(
                _pixels,
                TargetWidth,
                new PixelBlock(16, 8, TexelSize, TexelSize),
                new Rgba(
                    Multiplied(texel.Red, tint.Red),
                    Multiplied(texel.Green, tint.Green),
                    Multiplied(texel.Blue, tint.Blue),
                    Multiplied(texel.Alpha, tint.Alpha))),
            Is.LessThanOrEqualTo(1));
    }

    // The four bands around the sprite, which together are every pixel outside it.
    [TestCase(0, 0, TargetWidth, 8, TestName = "{m}(above)")]
    [TestCase(0, 16, TargetWidth, 16, TestName = "{m}(below)")]
    [TestCase(0, 8, 16, 8, TestName = "{m}(left)")]
    [TestCase(48, 8, 16, 8, TestName = "{m}(right)")]
    public void DrawSprite_OutsideTheSprite_GivesTheClearColourInEveryPixel(int left, int top, int width, int height)
    {
        var sprite = new Sprite(
            new Vector2(16, 8), new Vector2(32, 8), new TexelRect(0, 0, TextureWidth, TextureHeight), White);

        DrawOverAClearedTarget(_tiles, PointSampled, sprite);

        Assert.That(
            Pixels.CountOtherThan(
                _pixels, TargetWidth, new PixelBlock(left, top, width, height),
                ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
            Is.Zero);
    }

    // The frame's passes run scene, then overlays, then UI, whatever order the sprites were given in: three
    // sprites nested on the same centre, submitted smallest and last-drawn first, leave the UI colour in the
    // middle, the overlay colour in the ring around it and the scene colour in the outer ring.
    [Test]
    public void Frame_WithNestedSpritesSubmittedUiFirst_DrawsTheScenePassFirstAndTheUiPassLast()
    {
        var ui = new Rgba(255, 0, 0, 255);
        var overlay = new Rgba(0, 255, 0, 255);
        var scene = new Rgba(0, 0, 255, 255);

        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, InPixels);
        _renderer.UseCamera(RenderPass.Overlays, InPixels);
        _renderer.UseCamera(RenderPass.Scene, InPixels);
        _renderer.DrawSprite(RenderPass.Ui, _white, PointSampled, Nested(8, ui));
        _renderer.DrawSprite(RenderPass.Overlays, _white, PointSampled, Nested(16, overlay));
        _renderer.DrawSprite(RenderPass.Scene, _white, PointSampled, Nested(24, scene));
        _renderer.EndFrame();
        _target.ReadPixels(_pixels);

        Assert.That(Pixels.CountOtherThan(_pixels, TargetWidth, Middle(8), ui.Red, ui.Green, ui.Blue, ui.Alpha), Is.Zero);
        Assert.That(
            Pixels.CountOtherThan(_pixels, TargetWidth, Ring(8, 16), overlay.Red, overlay.Green, overlay.Blue, overlay.Alpha),
            Is.Zero);
        Assert.That(
            Pixels.CountOtherThan(_pixels, TargetWidth, Ring(16, 24), scene.Red, scene.Green, scene.Blue, scene.Alpha),
            Is.Zero);
    }

    // The shadow pass is in the frame's sequence and draws nothing: nothing casts a shadow yet (meshes and
    // lights are later goals), so a sprite submitted to it is a mistake, not a silent no-op.
    [Test]
    public void DrawSprite_IntoTheShadowPass_ThrowsNamingThePass()
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        try
        {
            Assert.That(
                () => _renderer.DrawSprite(RenderPass.Shadows, _white, PointSampled, Nested(8, White)),
                Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains(nameof(RenderPass.Shadows)));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    // The blending the engine draws with: result = source + destination * (1 - source alpha), on colours
    // whose channels are already multiplied by their alpha (the decision record, T3). Half-transparent white
    // over the opaque clear colour must land halfway, within 1 per channel of the GPU's rounding.
    [Test]
    public void DrawSprite_HalfTransparentOverTheClearColour_BlendsBySourcePlusDestinationTimesOneMinusSourceAlpha()
    {
        // Premultiplied: white at half alpha is 128 in every channel, not 255.
        var halfWhite = new Rgba(128, 128, 128, 128);
        var sprite = new Sprite(
            new Vector2(16, 8), new Vector2(TexelSize, TexelSize), new TexelRect(0, 0, 1, 1), halfWhite);

        DrawOverAClearedTarget(_white, PointSampled, sprite);

        Assert.That(
            Pixels.FurthestChannelFrom(
                _pixels,
                TargetWidth,
                new PixelBlock(16, 8, TexelSize, TexelSize),
                new Rgba(
                    Blended(halfWhite.Red, halfWhite.Alpha, ClearColour.Red),
                    Blended(halfWhite.Green, halfWhite.Alpha, ClearColour.Green),
                    Blended(halfWhite.Blue, halfWhite.Alpha, ClearColour.Blue),
                    Blended(halfWhite.Alpha, halfWhite.Alpha, ClearColour.Alpha))),
            Is.LessThanOrEqualTo(1));
    }

    // Point sampling takes the one texel under a pixel's centre, so a sprite drawn across two texels has only
    // their two colours; a material asking for linear filtering mixes them.
    [Test]
    public void DrawSprite_ThroughALinearMaterial_MixesTheTexelsWherePointSamplingWouldNot()
    {
        var across = new Sprite(
            new Vector2(16, 8), new Vector2(2 * TexelSize, TexelSize), new TexelRect(0, 0, 2, 1), White);
        var block = new PixelBlock(16, 8, 2 * TexelSize, TexelSize);

        DrawOverAClearedTarget(_tiles, PointSampled, across);
        var pointSampledMixes = Pixels.CountNeitherOf(_pixels, TargetWidth, block, Texel(0, 0), Texel(1, 0));
        DrawOverAClearedTarget(_tiles, Smoothed, across);
        var smoothedMixes = Pixels.CountNeitherOf(_pixels, TargetWidth, block, Texel(0, 0), Texel(1, 0));

        Assert.That(pointSampledMixes, Is.Zero);
        Assert.That(smoothedMixes, Is.GreaterThan(0));
    }

    // The material is the other half of what cuts a batch, and the pixels are what it is for: two sprites of
    // one texture, side by side, one point-sampled and one smoothed, are two batches and each block shows its
    // own filter. Were a batch cut by the texture alone, both would be drawn with whichever material the run
    // began with, so the block of the other one would hold the wrong colours. Both parameter orders, because
    // a batch takes its material from its first sprite.
    [Test]
    public void Frame_WithTwoMaterialsOverOneTexture_CutsTwoBatchesAndFiltersEachBlockItsOwnWay(
        [Values(false, true)] bool smoothedFirst)
    {
        // Both sprites leave their sort keys at 0, so they are drawn in the order they are given here, and
        // a batch holding them both would take its material from whichever is given first.
        const int SmoothedAt = 8;
        const int PointSampledAt = 40;
        var smoothed = (Smoothed, AcrossTwoTexels(SmoothedAt));
        var pointSampled = (PointSampled, AcrossTwoTexels(PointSampledAt));
        var (firstMaterial, firstSprite) = smoothedFirst ? smoothed : pointSampled;
        var (secondMaterial, secondSprite) = smoothedFirst ? pointSampled : smoothed;

        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, InPixels);
        _renderer.DrawSprite(RenderPass.Scene, _tiles, firstMaterial, firstSprite);
        _renderer.DrawSprite(RenderPass.Scene, _tiles, secondMaterial, secondSprite);
        var report = _renderer.EndFrame();
        _target.ReadPixels(_pixels);

        var pointSampledBlock = BlockOf(PointSampledAt);
        var whereTheSmoothedTexelsMeet = WhereTheTexelsMeet(BlockOf(SmoothedAt));
        TestContext.Out.WriteLine($"point-sampled row: {MiddleRowOf(pointSampledBlock)}");
        TestContext.Out.WriteLine($"smoothed row: {MiddleRowOf(whereTheSmoothedTexelsMeet)}");
        Assert.Multiple(() =>
        {
            Assert.That(report.Batches, Is.EqualTo(2));
            Assert.That(
                Pixels.CountNeitherOf(_pixels, TargetWidth, pointSampledBlock, Texel(0, 0), Texel(1, 0)),
                Is.Zero,
                "the point-sampled block holds a colour that is no texel of the texture's first row");
            Assert.That(
                Pixels.CountNeitherOf(
                    _pixels, TargetWidth, whereTheSmoothedTexelsMeet, Texel(0, 0), Texel(1, 0)),
                Is.EqualTo(MixedColumns * TexelSize),
                "the smoothed block holds a source texel where the two have to be mixed");
        });
    }

    [Category("Slow")]
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public unsafe void SpriteUploads_BeforeRetiringEarlierSubmissions_KeepEachTintAndAllocateNothing(int depth)
    {
        using var queue = new SpriteQueue(_app, _renderer.SceneDepthFormat, 1);
        var targets = new OffscreenTarget[depth];
        var fences = new nint[depth];
        try
        {
            for (var slot = 0; slot < depth; slot++)
            {
                targets[slot] = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
            }

            const int WarmUp = 4;
            const int Measured = 16;
            var allocated = Allocation.Measure(WarmUp, Measured, round =>
            {
                // EndFrame still waits. Send all submissions through its queue before retiring any.
                for (var slot = 0; slot < depth; slot++)
                {
                    var tint = new Rgba((byte)(slot + 1), (byte)round, 255, 255);
                    queue.Add(RenderPass.Scene, _white, PointSampled, new Sprite(
                        Vector2.Zero, new Vector2(TargetWidth, TargetHeight), new TexelRect(0, 0, 1, 1), tint));
                    var commands = GpuCommands.Acquire(_app);
                    queue.Upload(commands);
                    var pass = targets[slot].BeginClearedPass(commands, ClearColour);
                    // The pass camera a sprite is drawn through: world units are the target's own pixels
                    // from its left top, and the z is the plane flat drawings stand in (PassCameras).
                    var transform = Matrix4x4.CreateScale(2f / TargetWidth, -2f / TargetHeight, 1f);
                    transform.Translation = new Vector3(-1f, 1f, 0.5f);
                    queue.Draw(pass, commands, RenderPass.Scene, transform, default);
                    SDL_EndGPURenderPass(pass);
                    fences[slot] = (nint)GpuCommands.SubmitWithFence(commands, "sprites");
                    queue.Reset();
                }

                Retire();
            });

            Assert.That(allocated, Is.Zero);
            for (var slot = 0; slot < depth; slot++)
            {
                targets[slot].ReadPixels(_pixels);
                Assert.That(Pixels.CountOtherThan(
                    _pixels, TargetWidth, new PixelBlock(0, 0, TargetWidth, TargetHeight),
                    (byte)(slot + 1), WarmUp + Measured - 1, 255, 255), Is.Zero, $"slot {slot}");
            }
        }
        finally
        {
            Retire();
            foreach (var target in targets)
            {
                target?.Dispose();
            }
        }

        void Retire()
        {
            for (var slot = 0; slot < depth; slot++)
            {
                var fence = fences[slot];
                if (fence != 0)
                {
                    fences[slot] = 0;
                    GpuCommands.WaitForAndRelease(_app, (SDL_GPUFence*)fence, "sprites");
                }
            }
        }
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void DrawSprite_FrameAfterFrame_AllocatesNothing(int depth)
    {
        using var renderer = new Renderer(_app, Settings with { FramesInFlight = depth }, _log);
        // As few frames as the other frame loops in this project, for the same reason: a frame is slow where
        // the GPU is software, and only the very first frame was ever seen to allocate.
        const int WarmUpFrames = 4;
        const int MeasuredFrames = 16;
        const int LastFrame = WarmUpFrames + MeasuredFrames - 1;

        // The frame's number is the clear colour's blue and the sprite's position, so no frame's pixels are
        // the frame before's.
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
        {
            renderer.BeginFrame(_target, new Rgba(32, 64, (byte)frame, 255), clears: 1);
            renderer.UseCamera(RenderPass.Scene, InPixels);
            renderer.DrawSprite(RenderPass.Scene, _tiles, PointSampled, new Sprite(
                new Vector2(frame, 8), new Vector2(TexelSize, TexelSize), new TexelRect(0, 0, 1, 1), White));
            renderer.EndFrame();
            _target.ReadPixels(_pixels);
        });

        Assert.That(allocated, Is.Zero);

        // The last frame really drew: its own clear colour above the sprite, and its texel under it.
        var texel = Texel(0, 0);
        Assert.That(
            Pixels.CountOtherThan(_pixels, TargetWidth, new PixelBlock(0, 0, TargetWidth, 8), 32, 64, LastFrame, 255),
            Is.Zero);
        Assert.That(
            Pixels.CountOtherThan(
                _pixels, TargetWidth, new PixelBlock(LastFrame, 8, TexelSize, TexelSize),
                texel.Red, texel.Green, texel.Blue, texel.Alpha),
            Is.Zero);
    }

    [Test]
    public void DrawSprite_InAFrame_CountsTheFramesCpuTimeToSubmitInsideTheCallItself()
    {
        var before = Stopwatch.GetTimestamp();
        var frame = DrawOverAClearedTarget(_white, PointSampled, Nested(8, White));
        var wholeCall = Stopwatch.GetElapsedTime(before);

        Assert.That(frame.CpuTimeToSubmit, Is.GreaterThan(TimeSpan.Zero).And.LessThan(wholeCall));
    }

    [Test]
    public void DrawSprite_WithNoFrameRunning_ThrowsInvalidOperation()
    {
        Assert.That(
            () => _renderer.DrawSprite(RenderPass.Scene, _white, PointSampled, Nested(8, White)),
            Throws.InstanceOf<InvalidOperationException>());
    }

    [Test]
    public void DrawSprite_WithADisposedTexture_ThrowsObjectDisposed()
    {
        var texture = _renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
        Uploads.Finish(_renderer, _target, texture);
        texture.Dispose();
        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        try
        {
            Assert.That(
                () => _renderer.DrawSprite(RenderPass.Scene, texture, PointSampled, Nested(8, White)),
                Throws.InstanceOf<ObjectDisposedException>());
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    // A sub-rectangle reaching past the texture would sample its edge texel over and over, which is a wrong
    // picture rather than an error: a mod's own sprite is untrusted input, so it is refused by name.
    [TestCase(0, 0, 5, 1)]
    [TestCase(0, 0, 1, 3)]
    [TestCase(-1, 0, 1, 1)]
    [TestCase(0, 0, 0, 1)]
    public void DrawSprite_WithASubRectangleOutsideTheTexture_ThrowsNamingItAndTheTexturesSize(
        int left, int top, int width, int height)
    {
        var sprite = new Sprite(
            new Vector2(16, 8), new Vector2(TexelSize, TexelSize), new TexelRect(left, top, width, height), White);
        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        try
        {
            Assert.That(
                () => _renderer.DrawSprite(RenderPass.Scene, _tiles, PointSampled, sprite),
                Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message
                    .Contains($"{left}, {top}, {width} by {height}").And.Message
                    .Contains($"{TextureWidth} by {TextureHeight}"));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    // The frame's sprite buffers are made once, at the size whoever created the renderer asked for, so a
    // frame never allocates. One sprite past that is refused by name rather than silently dropped.
    [Test]
    public void DrawSprite_PastWhatTheFrameCanHold_ThrowsNamingTheLimit()
    {
        const int TwoSprites = 2;
        var sprite = Nested(8, White);
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        using var renderer = new Renderer(
            _app, new RendererSettings(RendererSettings.DefaultFramesInFlight, TwoSprites, RendererSettings.DefaultUploadBytesPerFrame), log);
        renderer.BeginFrame(_target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, InPixels);
        renderer.UseCamera(RenderPass.Ui, InPixels);
        renderer.DrawSprite(RenderPass.Scene, _white, PointSampled, sprite);
        renderer.DrawSprite(RenderPass.Ui, _white, PointSampled, sprite);

        try
        {
            Assert.That(
                () => renderer.DrawSprite(RenderPass.Scene, _white, PointSampled, sprite),
                Throws.InstanceOf<InvalidOperationException>().With.Message.Contains($"{TwoSprites}"));
        }
        finally
        {
            renderer.EndFrame();
        }
    }

    // A run of sprites of one texture and material is the same drawing as the same sprites one by one: the
    // renderer judges the run's pass, texture and material once instead of per sprite, which is where a
    // frame of a hundred thousand sprites spends 7 ns of every 16.5 (progress.md, T16).
    [Test]
    public void DrawSprites_OfARunOfOneTexture_DrawsThemWhereDrawSpriteOneByOneWould()
    {
        var run = new[] { Nested(24, new Rgba(0, 0, 255, 255)), Nested(16, new Rgba(0, 255, 0, 255)), Nested(8, new Rgba(255, 0, 0, 255)) };
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, InPixels);
        _renderer.DrawSprite(RenderPass.Scene, _white, PointSampled, run[0]);
        _renderer.DrawSprite(RenderPass.Scene, _white, PointSampled, run[1]);
        _renderer.DrawSprite(RenderPass.Scene, _white, PointSampled, run[2]);
        _renderer.EndFrame();
        var oneByOne = new byte[_pixels.Length];
        _target.ReadPixels(oneByOne);

        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, InPixels);
        _renderer.DrawSprites(RenderPass.Scene, _white, PointSampled, run);
        var report = _renderer.EndFrame();
        _target.ReadPixels(_pixels);

        Assert.That(report.SpritesDrawn, Is.EqualTo(run.Length));
        Assert.That(_pixels, Is.EqualTo(oneByOne));
        Assert.That(
            Pixels.CountOtherThan(_pixels, TargetWidth, Middle(8), 255, 0, 0, 255), Is.Zero, "the last sprite of the run is on top");
    }

    // The sprites a run holds are still each judged against their texture: one sprite's bad sub-rectangle is
    // a mistake in that sprite, not in the run, and hoisting the test out of the loop would lose it.
    [Test]
    public void DrawSprites_WithOneSpritesSubRectangleOutsideTheTexture_ThrowsNamingItAndTheTexturesSize()
    {
        var run = new[]
        {
            new Sprite(new Vector2(16, 8), new Vector2(TexelSize, TexelSize), new TexelRect(0, 0, 1, 1), White),
            new Sprite(new Vector2(24, 8), new Vector2(TexelSize, TexelSize), new TexelRect(0, 0, 5, 1), White),
        };
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, InPixels);

        try
        {
            Assert.That(
                () => _renderer.DrawSprites(RenderPass.Scene, _tiles, PointSampled, run),
                Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message
                    .Contains("0, 0, 5 by 1").And.Message
                    .Contains($"{TextureWidth} by {TextureHeight}"));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    // The run is judged before its sprites, once: the pass has to draw sprites and to have a camera, the
    // material's filter has to be one the engine samples with, and the texture has to be alive.
    [Test]
    public void DrawSprites_IntoAPassWithNoCamera_ThrowsNamingThePass()
    {
        var run = new[] { Nested(8, White) };
        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        try
        {
            Assert.That(
                () => _renderer.DrawSprites(RenderPass.Scene, _white, PointSampled, run),
                Throws.InstanceOf<InvalidOperationException>().With.Message.Contains(nameof(RenderPass.Scene)));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [Test]
    public void DrawSprites_WithADisposedTexture_ThrowsObjectDisposed()
    {
        var run = new[] { Nested(8, White) };
        var texture = _renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
        Uploads.Finish(_renderer, _target, texture);
        texture.Dispose();
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, InPixels);

        try
        {
            Assert.That(
                () => _renderer.DrawSprites(RenderPass.Scene, texture, PointSampled, run),
                Throws.InstanceOf<ObjectDisposedException>());
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [Test]
    public void DrawSprites_WithNoFrameRunning_ThrowsInvalidOperation()
    {
        var run = new[] { Nested(8, White) };

        Assert.That(
            () => _renderer.DrawSprites(RenderPass.Scene, _white, PointSampled, run),
            Throws.InstanceOf<InvalidOperationException>());
    }

    // The frame path: a run draws no sprite record of its own, so frame after frame it holds no bytes.
    [Test]
    public void DrawSprites_FrameAfterFrame_AllocatesNothing()
    {
        const int WarmUpFrames = 4;
        const int MeasuredFrames = 16;
        var run = new Sprite[3];

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
        {
            for (var sprite = 0; sprite < run.Length; sprite++)
            {
                run[sprite] = new Sprite(
                    new Vector2(frame + sprite, 8),
                    new Vector2(TexelSize, TexelSize),
                    new TexelRect(0, 0, 1, 1),
                    White);
            }

            _renderer.BeginFrame(_target, new Rgba(32, 64, (byte)frame, 255), clears: 1);
            _renderer.UseCamera(RenderPass.Scene, InPixels);
            _renderer.DrawSprites(RenderPass.Scene, _tiles, PointSampled, run);
            _renderer.EndFrame();
            _target.ReadPixels(_pixels);
        });

        Assert.That(allocated, Is.Zero);
    }

    [Test]
    public void CreateTexture_WithPixelsThatAreNotItsSize_ThrowsNamingTheSizeItNeeds()
    {
        var tooFew = new byte[(TextureWidth * TextureHeight * OffscreenTarget.BytesPerPixel) - 1];

        Assert.That(
            () => _renderer.CreateTexture(TextureWidth, TextureHeight, tooFew),
            Throws.ArgumentException.With.Message.Contains("32 bytes"));
    }

    [TestCase(0, TextureHeight)]
    [TestCase(TextureWidth, -1)]
    public void CreateTexture_WithASideOfZeroOrBelow_ThrowsNamingTheSizeAndTheLimit(int width, int height)
    {
        Assert.That(
            () => _renderer.CreateTexture(width, height, NumberedTiles()),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message
                .Contains($"{width} by {height}").And.Message
                .Contains($"{_renderer.MaxTargetSize}"));
    }

    [Test]
    public void CreateTexture_OverTheSizeLimit_ThrowsNamingTheSizeAndTheLimit()
    {
        var tooLong = _renderer.MaxTargetSize + 1;

        Assert.That(
            () => _renderer.CreateTexture(tooLong, TextureHeight, NumberedTiles()),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message
                .Contains($"{tooLong} by {TextureHeight}").And.Message
                .Contains($"{_renderer.MaxTargetSize}"));
    }

    [Test]
    public void CreateTexture_OfTheSizeItWasAskedFor_GivesATextureOfThatSize()
    {
        var texture = _renderer.CreateTexture(TextureWidth, TextureHeight, NumberedTiles());
        Uploads.Finish(_renderer, _target, texture);

        try
        {
            Assert.That((texture.Width, texture.Height), Is.EqualTo((TextureWidth, TextureHeight)));
        }
        finally
        {
            texture.Dispose();
        }
    }

    // One frame: the target cleared, one sprite drawn in the scene pass, then the pixels read back.
    private FrameReport DrawOverAClearedTarget(Texture texture, Material material, in Sprite sprite)
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, InPixels);
        _renderer.DrawSprite(RenderPass.Scene, texture, material, sprite);
        var report = _renderer.EndFrame();
        _target.ReadPixels(_pixels);
        return report;
    }

    // A square sprite of the given side, centred on the target's middle and pixel-aligned, of one texel.
    private static Sprite Nested(int side, Rgba tint) =>
        new(
            new Vector2((TargetWidth - side) / 2, (TargetHeight - side) / 2),
            new Vector2(side, side),
            new TexelRect(0, 0, 1, 1),
            tint);

    private static PixelBlock Middle(int side) =>
        new((TargetWidth - side) / 2, (TargetHeight - side) / 2, side, side);

    // A sprite over the texture's first two texels, drawn 8 pixels to the texel at the given column, so its
    // left half is one texel and its right half the next.
    private static Sprite AcrossTwoTexels(int left) =>
        new(
            new Vector2(left, TexelSize),
            new Vector2(2 * TexelSize, TexelSize),
            new TexelRect(0, 0, 2, 1),
            White);

    private static PixelBlock BlockOf(int left) => new(left, TexelSize, 2 * TexelSize, TexelSize);

    // One row of a block as its red channels, so a failed filter test says what the pixels actually were.
    private string MiddleRowOf(PixelBlock block)
    {
        var row = ((block.Top + (block.Height / 2)) * TargetWidth) + block.Left;
        var reds = new string[block.Width];
        for (var pixel = 0; pixel < block.Width; pixel++)
        {
            reds[pixel] = _pixels[(row + pixel) * OffscreenTarget.BytesPerPixel].ToString();
        }

        return string.Join(' ', reds);
    }

    // The columns of such a block where linear filtering has to mix the two texels: the four around the edge
    // between them, whose pixel centres leave neither texel a weight below a third, so the colour there is
    // neither texel's on any GPU. Further out a weight falls towards a sixteenth, and nearer the block's
    // edges the sampler clamps to one texel and a mixed colour is not promised.
    private static PixelBlock WhereTheTexelsMeet(PixelBlock block) =>
        new(block.Left + ((block.Width - MixedColumns) / 2), block.Top, MixedColumns, block.Height);

    // A block of the ring between two squares nested on the same centre: the strip of the larger one that
    // lies above the smaller one.
    private static PixelBlock Ring(int inner, int outer) =>
        new((TargetWidth - inner) / 2, (TargetHeight - outer) / 2, inner, (outer - inner) / 2);

    // What the GPU's blending leaves where a premultiplied source covers the destination.
    private static byte Blended(byte source, byte sourceAlpha, byte destination) =>
        (byte)Math.Round(source + (destination * (1 - (sourceAlpha / 255.0))));

    private static byte Multiplied(byte texel, byte tint) => (byte)Math.Round(texel * tint / 255.0);

    // Generated test art: every texel its own colour, its column in the red and its row in the green, with a
    // checkerboard in the blue, so a texture drawn mirrored, turned or out of step cannot pass.
    private static byte[] NumberedTiles()
    {
        var texels = new byte[TextureWidth * TextureHeight * OffscreenTarget.BytesPerPixel];
        for (var y = 0; y < TextureHeight; y++)
        {
            for (var x = 0; x < TextureWidth; x++)
            {
                var texel = texels.AsSpan(((y * TextureWidth) + x) * OffscreenTarget.BytesPerPixel);
                var colour = Texel(x, y);
                texel[0] = colour.Red;
                texel[1] = colour.Green;
                texel[2] = colour.Blue;
                texel[3] = colour.Alpha;
            }
        }

        return texels;
    }

    private static Rgba Texel(int x, int y) =>
        new(
            (byte)(40 + (x * 50)),
            (byte)(40 + (y * 100)),
            (x + y) % 2 == 0 ? byte.MaxValue : byte.MinValue,
            byte.MaxValue);
}
