// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// One App at a time in a process, and allocation is measured here, so this fixture never runs beside another.
[NonParallelizable]
public class CameraTests
{
    // Three targets: one to draw on, a second of another size for the same world position, and the odd
    // 1001 by 37 of goal.md, which stretches a square sprite if the camera scales the axes apart.
    private const int TargetWidth = 64;
    private const int TargetHeight = 32;
    private const int BiggerWidth = 128;
    private const int BiggerHeight = 64;
    private const int ThinWidth = 1001;
    private const int ThinHeight = 37;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private OffscreenTarget _bigger;
    private OffscreenTarget _thin;
    private Texture _white;
    private byte[] _pixels;
    private byte[] _biggerPixels;
    private byte[] _thinPixels;

    [OneTimeSetUp]
    public void CreateTheAppTheTargetsAndTheTexture()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(
                _app, new RendererSettings(RendererSettings.DefaultFramesInFlight, SpritesPerFrame: 4, RendererSettings.DefaultUploadBytesPerFrame), _log);
            _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
            _bigger = _renderer.CreateOffscreenTarget(BiggerWidth, BiggerHeight);
            _thin = _renderer.CreateOffscreenTarget(ThinWidth, ThinHeight);

            // One opaque white texel, so a sprite drawn through it shows its tint and nothing else: these tests
            // are about where a sprite lands, not about what is on it.
            _white = _renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
            _pixels = new byte[TargetWidth * TargetHeight * OffscreenTarget.BytesPerPixel];
            _biggerPixels = new byte[BiggerWidth * BiggerHeight * OffscreenTarget.BytesPerPixel];
            _thinPixels = new byte[ThinWidth * ThinHeight * OffscreenTarget.BytesPerPixel];

            // The frames that carry the texture's pixels to the GPU, so every test below draws it rather than
            // having it skipped (T7).
            Uploads.Finish(_renderer, _target, _white);
        }
        catch
        {
            DisposeTheTextureTheTargetsAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheTextureTheTargetsAndTheApp()
    {
        try
        {
            try
            {
                _white?.Dispose();
                _thin?.Dispose();
                _bigger?.Dispose();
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

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba SpriteColour => new(255, 0, 0, 255);

    private static Material PointSampled => new(TextureFilter.Nearest);

    // A 4 by 4 world-unit sprite at world (2, 2), with the world's origin at the target's middle (32, 16):
    // at a zoom of 1 it covers pixels 34 to 37 across and 18 to 21 down, and at a zoom of 2 it is twice as
    // wide and twice as far from the middle. Every edge falls between two pixels at both zooms, so no
    // pixel's centre lies on one and the readback is exact on any GPU (goal.md *Risks*).
    [TestCase(1f, 34, 18, 4)]
    [TestCase(2f, 36, 20, 8)]
    public void UseCamera_AtAZoom_PutsAWorldSquareOnExactlyThosePixels(float zoom, int left, int top, int side)
    {
        TestContext.Out.WriteLine($"GPU backend: {_app.GpuBackend}, device: {_app.GpuDevice}");

        DrawOn(_target, _pixels, new OrthographicCamera(Vector2.Zero, zoom), WorldSquare(new Vector2(2, 2), 4));

        AssertOnlyThisBlockIsTheSprite(_pixels, TargetWidth, new PixelBlock(left, top, side, side));
    }

    // A pan is the camera's own position: the world point it is at is drawn at the middle of the target,
    // whatever the zoom, so the sprite standing on that point starts there.
    [Test]
    public void UseCamera_PannedToTheSpritesOwnPosition_PutsTheSpriteAtTheTargetsMiddle()
    {
        var sprite = WorldSquare(new Vector2(2, 2), 4);

        DrawOn(_target, _pixels, new OrthographicCamera(sprite.Position, 2f), sprite);

        AssertOnlyThisBlockIsTheSprite(
            _pixels, TargetWidth, new PixelBlock(TargetWidth / 2, TargetHeight / 2, 8, 8));
    }

    // The same camera and the same world position on two target sizes: the sprite lands 2 world units right
    // and down of each target's own middle, so the pixel it covers is the target's, not a fixed one.
    [TestCase(TargetWidth, TargetHeight, 34, 18)]
    [TestCase(BiggerWidth, BiggerHeight, 66, 34)]
    public void UseCamera_OnTargetsOfTwoSizes_PutsAWorldPositionAtEachTargetsOwnMiddle(
        int width, int height, int left, int top)
    {
        var (target, pixels) = Sized(width, height);

        DrawOn(target, pixels, new OrthographicCamera(Vector2.Zero, 1f), WorldSquare(new Vector2(2, 2), 4));

        AssertOnlyThisBlockIsTheSprite(pixels, width, new PixelBlock(left, top, 4, 4));
    }

    // A camera scales both axes by its zoom alone, so a square sprite is square on a target 27 times wider
    // than it is tall. The camera stands half a world unit right and down of the world's origin because
    // 1001 by 37 has its middle between pixels (500.5, 18.5): that half unit puts every edge of the sprite
    // between two whole pixels again.
    [Test]
    public void UseCamera_OnATargetFarWiderThanItIsTall_KeepsASquareSpriteSquare()
    {
        const int Side = 12;
        var camera = new OrthographicCamera(new Vector2(0.5f, 0.5f), 1f);

        DrawOn(_thin, _thinPixels, camera, WorldSquare(new Vector2(-6, -6), Side));

        AssertOnlyThisBlockIsTheSprite(_thinPixels, ThinWidth, new PixelBlock(494, 12, Side, Side));
    }

    // Each pass draws with the camera it was given: the scene's camera pans and the interface's does not, so
    // the scene's sprite moves across the target and the interface's stays on its pixels.
    [Test]
    public void UseCamera_PannedForTheScenePassAlone_MovesTheScenesSpriteAndNotTheUis()
    {
        var still = new OrthographicCamera(Vector2.Zero, 1f);
        var scene = WorldSquare(new Vector2(-20, -4), 8);
        var ui = WorldSquare(new Vector2(8, -4), 8);
        var uiPixels = new PixelBlock(40, 12, 8, 8);

        DrawTwoPasses(still, still, scene, ui);
        var sceneBeforeThePan = Pixels.CountOtherThan(
            _pixels, TargetWidth, new PixelBlock(12, 12, 8, 8), SpriteColour.Red, SpriteColour.Green, SpriteColour.Blue, SpriteColour.Alpha);
        var uiBeforeThePan = Pixels.CountOtherThan(
            _pixels, TargetWidth, uiPixels, UiColour.Red, UiColour.Green, UiColour.Blue, UiColour.Alpha);

        // The scene's camera moves 8 world units right: its sprite moves 8 pixels left.
        DrawTwoPasses(new OrthographicCamera(new Vector2(8, 0), 1f), still, scene, ui);

        Assert.Multiple(() =>
        {
            Assert.That(sceneBeforeThePan, Is.Zero, "the scene's sprite before the pan");
            Assert.That(uiBeforeThePan, Is.Zero, "the interface's sprite before the pan");
            Assert.That(
                Pixels.CountOtherThan(
                    _pixels, TargetWidth, new PixelBlock(4, 12, 8, 8), SpriteColour.Red, SpriteColour.Green, SpriteColour.Blue, SpriteColour.Alpha),
                Is.Zero,
                "the scene's sprite after the pan");
            Assert.That(
                Pixels.CountOtherThan(
                    _pixels, TargetWidth, new PixelBlock(12, 12, 8, 8), ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.Zero,
                "where the scene's sprite stood before the pan");
            Assert.That(
                Pixels.CountOtherThan(
                    _pixels, TargetWidth, uiPixels, UiColour.Red, UiColour.Green, UiColour.Blue, UiColour.Alpha),
                Is.Zero,
                "the interface's sprite after the pan");
        });
    }

    // A camera that makes one world unit one pixel from the target's left top, which is what the interface
    // and a pixel test draw in.
    [Test]
    public void OverPixels_DrawsAWorldPositionOnThePixelOfTheSameNumber()
    {
        DrawOn(
            _target,
            _pixels,
            OrthographicCamera.OverPixels(TargetWidth, TargetHeight),
            WorldSquare(new Vector2(5, 3), 4));

        AssertOnlyThisBlockIsTheSprite(_pixels, TargetWidth, new PixelBlock(5, 3, 4, 4));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void UseCamera_FrameAfterFrameWithACameraThatMoves_AllocatesNothing(int depth)
    {
        using var renderer = new Renderer(_app, new RendererSettings(depth, 4, RendererSettings.DefaultUploadBytesPerFrame), _log);
        // As few frames as the other frame loops in this project, for the same reason: a frame is slow where
        // the GPU is software, and only the very first frame was ever seen to allocate.
        const int WarmUpFrames = 4;
        const int MeasuredFrames = 16;
        const int LastFrame = WarmUpFrames + MeasuredFrames - 1;
        var sprite = WorldSquare(new Vector2(0, 0), 4);

        // The camera pans one world unit a frame, so no frame's pixels are the frame before's.
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
            DrawOn(renderer, _target, _pixels, new OrthographicCamera(new Vector2(-frame, 0), 1f), sprite));

        Assert.That(allocated, Is.Zero);

        // The last frame really drew: its camera stood LastFrame units left of the world's origin, so the
        // sprite sits that many pixels right of the target's middle.
        AssertOnlyThisBlockIsTheSprite(
            _pixels, TargetWidth, new PixelBlock((TargetWidth / 2) + LastFrame, TargetHeight / 2, 4, 4));
    }

    [TestCase(0f)]
    [TestCase(-1f)]
    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    public void UseCamera_WithAZoomThatIsNotAboveZeroAndFinite_ThrowsNamingTheZoom(float zoom)
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        try
        {
            Assert.That(
                () => _renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, zoom)),
                Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("zoom"));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [Test]
    public void UseCamera_WithAPositionThatIsNotANumber_ThrowsNamingThePosition()
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        try
        {
            Assert.That(
                () => _renderer.UseCamera(
                    RenderPass.Scene, new OrthographicCamera(new Vector2(float.NaN, 0f), 1f)),
                Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("position"));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    // The shadow pass draws nothing until there are shadow casters, so giving it a camera is a mistake rather
    // than a silent no-op, exactly as submitting a sprite to it is.
    [Test]
    public void UseCamera_ForTheShadowPass_ThrowsNamingThePass()
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        try
        {
            Assert.That(
                () => _renderer.UseCamera(RenderPass.Shadows, new OrthographicCamera(Vector2.Zero, 1f)),
                Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains(nameof(RenderPass.Shadows)));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    // A pass draws with one camera a frame: a second one would leave which of the two drew the sprites
    // already submitted to that pass unanswerable.
    [Test]
    public void UseCamera_TwiceForOnePass_ThrowsNamingThePass()
    {
        var camera = new OrthographicCamera(Vector2.Zero, 1f);
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, camera);

        try
        {
            Assert.That(
                () => _renderer.UseCamera(RenderPass.Scene, camera),
                Throws.InstanceOf<InvalidOperationException>().With.Message.Contains(nameof(RenderPass.Scene)));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [Test]
    public void UseCamera_WithNoFrameRunning_ThrowsInvalidOperation()
    {
        Assert.That(
            () => _renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 1f)),
            Throws.InstanceOf<InvalidOperationException>());
    }

    [Test]
    public void DrawSprite_IntoAPassWithNoCamera_ThrowsNamingThePass()
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        try
        {
            Assert.That(
                () => _renderer.DrawSprite(
                    RenderPass.Scene, _white, PointSampled, WorldSquare(Vector2.Zero, 4)),
                Throws.InstanceOf<InvalidOperationException>().With.Message.Contains(nameof(RenderPass.Scene)));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    // A camera belongs to one frame: the next frame says again where it looks, so a frame can never draw
    // through the camera of the frame before it.
    [Test]
    public void DrawSprite_InTheFrameAfterTheOneThatGaveThePassItsCamera_ThrowsNamingThePass()
    {
        DrawOn(_target, _pixels, new OrthographicCamera(Vector2.Zero, 1f), WorldSquare(Vector2.Zero, 4));
        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        try
        {
            Assert.That(
                () => _renderer.DrawSprite(
                    RenderPass.Scene, _white, PointSampled, WorldSquare(Vector2.Zero, 4)),
                Throws.InstanceOf<InvalidOperationException>().With.Message.Contains(nameof(RenderPass.Scene)));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    private static Rgba UiColour => new(0, 255, 0, 255);

    // A square sprite of one texel, in world units.
    private static Sprite WorldSquare(Vector2 position, float side) =>
        new(position, new Vector2(side, side), new TexelRect(0, 0, 1, 1), SpriteColour);

    private (OffscreenTarget Target, byte[] Pixels) Sized(int width, int height) =>
        (width, height) == (TargetWidth, TargetHeight) ? (_target, _pixels) : (_bigger, _biggerPixels);

    // One frame: the target cleared, one sprite drawn in the scene pass through the given camera, then the
    // pixels read back.
    private void DrawOn(OffscreenTarget target, byte[] pixels, in OrthographicCamera camera, in Sprite sprite) =>
        DrawOn(_renderer, target, pixels, camera, sprite);

    private void DrawOn(Renderer renderer, OffscreenTarget target, byte[] pixels, in OrthographicCamera camera, in Sprite sprite)
    {
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, camera);
        renderer.DrawSprite(RenderPass.Scene, _white, PointSampled, sprite);
        renderer.EndFrame();
        target.ReadPixels(pixels);
    }

    // One frame with a sprite in the scene pass and one in the interface pass, each through its own camera.
    private void DrawTwoPasses(
        in OrthographicCamera sceneCamera, in OrthographicCamera uiCamera, in Sprite scene, in Sprite ui)
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, sceneCamera);
        _renderer.UseCamera(RenderPass.Ui, uiCamera);
        _renderer.DrawSprite(RenderPass.Scene, _white, PointSampled, scene);
        _renderer.DrawSprite(RenderPass.Ui, _white, PointSampled, ui with { Tint = UiColour });
        _renderer.EndFrame();
        _target.ReadPixels(_pixels);
    }

    // The block is the sprite's colour in every pixel, and no pixel outside it was drawn on: a sprite one
    // pixel off, stretched or scaled wrong fails one of the two.
    private static void AssertOnlyThisBlockIsTheSprite(byte[] pixels, int targetWidth, PixelBlock block)
    {
        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.CountOtherThan(
                    pixels, targetWidth, block, SpriteColour.Red, SpriteColour.Green, SpriteColour.Blue, SpriteColour.Alpha),
                Is.Zero,
                "pixels of the block that are not the sprite's colour");
            Assert.That(
                Pixels.CountOtherThan(
                    pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(block.Width * block.Height),
                "pixels of the target that are not the clear colour");
        });
    }
}
