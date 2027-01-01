// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class PerspectiveCameraTests
{
    // A square target, so the camera's field of view spans the same world angle both ways and the pixel a
    // world point lands on is exact: the view across follows from the target's shape.
    private const int Side = 64;

    // Half a turn's quarter: with a square target, the world the camera takes in at a distance d reaches d
    // world units up, down, left and right of its line of sight. The camera below stands 4 units from the
    // origin, so the target's 64 pixels span 8 world units there and one world unit is 8 pixels.
    private const float QuarterTurn = float.Pi / 2f;

    private const float Near = 0.5f;
    private const float Far = 100f;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private Texture _white;
    private Mesh _quad;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void CreateTheAppTheTargetTheTextureAndTheQuad()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(
                _app,
                new RendererSettings(RendererSettings.DefaultFramesInFlight, SpritesPerFrame: 4, RendererSettings.DefaultUploadBytesPerFrame),
                _log);
            _target = _renderer.CreateOffscreenTarget(Side, Side);
            _white = _renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
            _pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
            Uploads.Finish(_renderer, _target, _white);

            // A square two world units across, standing in the world's z = 0 plane and facing the camera.
            _quad = _renderer.CreateMesh(4, 6);
            Vector3[] corners = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
            _quad.UpdateAsync(corners, new Vector3[4], new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 })
                .GetAwaiter().GetResult();
            WaitUntilTheQuadIsOnTheGpu();
        }
        catch
        {
            DisposeTheQuadTheTextureTheTargetAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheQuadTheTextureTheTargetAndTheApp()
    {
        try
        {
            try
            {
                _quad?.Dispose();
                _white?.Dispose();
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

    private static Rgba Nearer => new(255, 0, 0, 255);

    private static Rgba Farther => new(0, 0, 255, 255);

    /// <summary>The camera of these tests, standing <paramref name="back"/> world units in front of the origin.</summary>
    private static PerspectiveCamera Looking(float back) =>
        new(new Vector3(0, 0, -back), Vector3.Zero, Vector3.UnitY, QuarterTurn, Near, Far);

    // Two of the same square, one twice as far from the camera as the other. The nearer covers four times the
    // pixels, because perspective halves what a square spans when its distance doubles, and the farther one
    // is gone from every pixel the two share even though it is drawn second: 48 of its 64 pixels.
    //
    // The camera stands 4 units from the origin, where 1 world unit is 8 pixels, and 8 from the farther
    // square, where it is 4. The nearer square, moved half a unit left, spans world x -1.5 to 0.5 and y -1 to
    // 1: pixels 20 to 35 across and 24 to 39 down, counting down from the target's top because the camera's
    // own up is +y. The farther one, moved half a unit right, spans world x -0.5 to 1.5 and the same y:
    // pixels 30 to 37 across and 28 to 35 down.
    [Test]
    public void DrawMesh_UnderAPerspectiveCamera_DrawsTheNearerSquareLargerAndOverTheFartherOne()
    {
        TestContext.Out.WriteLine($"GPU backend: {_app.GpuBackend}, device: {_app.GpuDevice}");
        var nearerBlock = new PixelBlock(20, 24, 16, 16);
        var fartherBlock = new PixelBlock(30, 28, 8, 8);

        var nearerAlone = DrawTheSquares(nearer: true, farther: false);
        var fartherAlone = DrawTheSquares(nearer: false, farther: true);
        var both = DrawTheSquares(nearer: true, farther: true);

        Assert.Multiple(() =>
        {
            Assert.That(nearerAlone.Nearer, Is.EqualTo(256), "pixels the nearer square covers on its own");
            Assert.That(fartherAlone.Farther, Is.EqualTo(64), "pixels the farther square covers on its own");
            Assert.That(
                Pixels.CountOtherThan(both.Pixels, Side, nearerBlock, Nearer),
                Is.Zero,
                "pixels of the nearer square's block that are not its colour, with the farther square drawn after it");
            Assert.That(
                both.Farther,
                Is.EqualTo(16),
                "pixels of the farther square left where the nearer one does not stand over it");
            Assert.That(both.Nearer, Is.EqualTo(256), "pixels the nearer square covers with both drawn");
        });

        // The picture itself, so an agent can look at the two squares (.claude/rules/visibility.md).
        SaveThePicture("perspective-squares.png");
        Assert.That(
            Pixels.CountOtherThan(both.Pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
            Is.EqualTo((16 * 16) + 16),
            "pixels of the target that are neither square");
        Assert.That(nearerBlock.Width * nearerBlock.Height, Is.EqualTo(256));
        Assert.That(fartherBlock.Width * fartherBlock.Height, Is.EqualTo(64));
    }

    // A scene sprite is drawn through the perspective camera it was given, not refused and not left where a
    // flat camera would put it: the same sprite is half as wide and half as tall from twice the distance.
    // It stands in the world's own z = 0 plane, so a sprite of world x 0 to 2 and y 0 to 1 covers 16 by 8
    // pixels from 4 units away and 8 by 4 from 8, in both cases reaching right of the target's middle column
    // and up from its middle row, because the camera looks along +z with +y up and so has +x to its right.
    // Neither side of the sprite straddles the middle, so a camera that flipped an axis would move it.
    [TestCase(4f, 32, 24, 16, 8)]
    [TestCase(8f, 32, 28, 8, 4)]
    public void DrawSprite_UnderAPerspectiveCamera_IsProjectedByIt(
        float back, int left, int top, int width, int height)
    {
        var sprite = new Sprite(new Vector2(0, 0), new Vector2(2, 1), new TexelRect(0, 0, 1, 1), Nearer);

        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, Looking(back));
        _renderer.DrawSprite(RenderPass.Scene, _white, new Material(TextureFilter.Nearest), sprite);
        _renderer.EndFrame();
        _target.ReadPixels(_pixels);

        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.CountOtherThan(_pixels, Side, new PixelBlock(left, top, width, height), Nearer),
                Is.Zero,
                "pixels of the sprite's block that are not the sprite's colour");
            Assert.That(
                Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
                Is.EqualTo(width * height),
                "pixels of the target that are not the clear colour");
        });
    }

    // The camera's own matrices are struct arithmetic over arrays made once, so a frame that turns the
    // camera costs no garbage collection (.claude/rules/performance.md).
    [Test]
    public void UseCamera_FrameAfterFrameWithAPerspectiveCameraThatTurns_AllocatesNothing()
    {
        const int WarmUpFrames = 4;
        const int MeasuredFrames = 16;
        var white = new Rgba(255, 255, 255, 255);

        // The camera swings around the square a degree a frame, so no frame's pixels are the frame before's.
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, frame =>
        {
            var turn = frame * float.Pi / 180f;
            _renderer.BeginFrame(_target, ClearColour, clears: 1);
            _renderer.UseCamera(
                RenderPass.Scene,
                new PerspectiveCamera(
                    new Vector3(4f * float.Sin(turn), 0, -4f * float.Cos(turn)),
                    Vector3.Zero,
                    Vector3.UnitY,
                    QuarterTurn,
                    Near,
                    Far));
            _renderer.DrawMesh(_quad, new MeshMaterial(white), Matrix4x4.Identity, Nearer);
            _renderer.EndFrame();
        });

        Assert.That(allocated, Is.Zero);

        // The last frame really drew: the square still stands in front of the camera.
        _target.ReadPixels(_pixels);
        Assert.That(
            Pixels.CountOtherThan(_pixels, ClearColour.Red, ClearColour.Green, ClearColour.Blue, ClearColour.Alpha),
            Is.GreaterThan(0),
            "pixels the square covers in the last frame");
    }

    [TestCaseSource(nameof(TheCamerasNothingCanBeDrawnThrough))]
    public void UseCamera_WithAPerspectiveCameraNothingCanBeDrawnThrough_ThrowsNamingTheFault(
        PerspectiveCamera camera, string fault)
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        try
        {
            Assert.That(
                () => _renderer.UseCamera(RenderPass.Scene, camera),
                Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains(fault));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [Test]
    public void UseCamera_WithAPerspectiveCameraForTheShadowPass_ThrowsNamingThePass()
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);

        try
        {
            Assert.That(
                () => _renderer.UseCamera(RenderPass.Shadows, Looking(4f)),
                Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains(nameof(RenderPass.Shadows)));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    // A pass draws with one camera a frame, whichever kind it is: a flat one and a perspective one in the
    // same frame would leave which of them drew the sprites already submitted unanswerable.
    [Test]
    public void UseCamera_WithAPerspectiveCameraAfterAFlatOne_ThrowsNamingThePass()
    {
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, new OrthographicCamera(Vector2.Zero, 1f));

        try
        {
            Assert.That(
                () => _renderer.UseCamera(RenderPass.Scene, Looking(4f)),
                Throws.InstanceOf<InvalidOperationException>().With.Message.Contains(nameof(RenderPass.Scene)));
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [Test]
    public void UseCamera_WithAPerspectiveCameraAndNoFrameRunning_ThrowsInvalidOperation()
    {
        Assert.That(
            () => _renderer.UseCamera(RenderPass.Scene, Looking(4f)),
            Throws.InstanceOf<InvalidOperationException>());
    }

    private static IEnumerable<TestCaseData> TheCamerasNothingCanBeDrawnThrough()
    {
        var good = new PerspectiveCamera(
            new Vector3(0, 0, -4), Vector3.Zero, Vector3.UnitY, QuarterTurn, Near, Far);
        yield return Case(good with { Position = new Vector3(float.NaN, 0, -4) }, "position");
        yield return Case(good with { Position = new Vector3(0, float.PositiveInfinity, -4) }, "position");
        yield return Case(good with { Target = new Vector3(0, 0, float.NaN) }, "target");
        yield return Case(good with { Up = new Vector3(float.NegativeInfinity, 1, 0) }, "up");
        yield return Case(good with { FieldOfView = 0f }, "field of view");
        yield return Case(good with { FieldOfView = -QuarterTurn }, "field of view");
        yield return Case(good with { FieldOfView = float.Pi }, "field of view");
        yield return Case(good with { FieldOfView = float.NaN }, "field of view");
        yield return Case(good with { Near = 0f }, "near distance");
        yield return Case(good with { Near = -1f }, "near distance");
        yield return Case(good with { Near = float.PositiveInfinity }, "near distance");
        yield return Case(good with { Far = Near }, "far distance");
        yield return Case(good with { Far = Near / 2f }, "far distance");
        yield return Case(good with { Far = float.NaN }, "far distance");

        // The camera standing on the point it looks at: it faces nowhere, and .NET's own look-at answers it
        // with a matrix of NaN rather than an exception.
        yield return Case(good with { Target = good.Position }, "target");

        // Up along the line of sight, which leaves which way is up on the target unanswerable, and an up of no
        // length at all, which says nothing about it either.
        yield return Case(good with { Up = Vector3.UnitZ }, "up");
        yield return Case(good with { Up = -Vector3.UnitZ }, "up");
        yield return Case(good with { Up = Vector3.Zero }, "up");

        static TestCaseData Case(PerspectiveCamera camera, string fault) =>
            new TestCaseData(camera, fault).SetArgDisplayNames(fault, $"{fault}: {camera}");
    }

    private void SaveThePicture(string name)
    {
        using var writes = new PictureWrites();
        writes.Save(_target, Path.Combine(AppContext.BaseDirectory, name));
        writes.WaitForEveryPicture();
    }

    private void WaitUntilTheQuadIsOnTheGpu()
    {
        for (var frame = 0; frame < 64 && !_quad.IsReady; frame++)
        {
            Assert.That(_renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(10)), Is.True);
            _renderer.BeginFrame(_target, ClearColour, clears: 1);
            _renderer.EndFrame();
            _renderer.WaitForSubmittedFrames();
        }

        Assert.That(_quad.IsReady, Is.True, "the square never reached the GPU");
    }

    // One frame drawing either or both of the two squares, the farther one last so that only depth can keep
    // it from standing over the nearer one, and the pixels each ended up covering.
    private (byte[] Pixels, int Nearer, int Farther) DrawTheSquares(bool nearer, bool farther)
    {
        var white = new Rgba(255, 255, 255, 255);
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Scene, Looking(4f));
        if (nearer)
        {
            _renderer.DrawMesh(
                _quad, new MeshMaterial(white), Matrix4x4.CreateTranslation(-0.5f, 0, 0), Nearer);
        }

        if (farther)
        {
            _renderer.DrawMesh(
                _quad, new MeshMaterial(white), Matrix4x4.CreateTranslation(0.5f, 0, 4f), Farther);
        }

        _renderer.EndFrame();
        _target.ReadPixels(_pixels);
        var all = new PixelBlock(0, 0, Side, Side);
        return (
            _pixels,
            (Side * Side) - Pixels.CountOtherThan(_pixels, Side, all, Nearer),
            (Side * Side) - Pixels.CountOtherThan(_pixels, Side, all, Farther));
    }
}
