// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Text;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class SceneDepthTests
{
    // A square target, so the camera's field of view spans the same world angle both ways.
    private const int Side = 64;

    private const float QuarterTurn = float.Pi / 2f;

    // A planet of radius 1 seen from 4 radii: its sea stands at radius 1 and its land a ten-thousandth of a
    // radius above it, so the two surfaces are 2.9999 and 3 radii from the camera. At this near plane the two
    // lie 0.15 of a 16-bit depth step apart - one step, so a 16-bit target cannot tell them apart - and 37
    // steps of a 32-bit float one (progress.md, T3).
    private const float Near = 0.2f;
    private const float Far = 100f;
    private const float Radii = 4f;
    private const float SeaRadius = 1f;
    private const float LandRadius = 1.0001f;

    // The surfaces are tilted towards the camera, so the depth across the picture sweeps about 1,500 steps of
    // a 16-bit target rather than standing on one: where it cannot tell the two apart is then spread over the
    // picture instead of resting on how one depth value happens to round.
    private const float Tilt = float.Pi / 18f;

    // Ten world units across tilted this way covers every pixel of the target from this camera, so no pixel
    // reads the colour the frame was cleared to and no edge of the surfaces is in the picture.
    private const float Across = 10f;

    private App _app;
    private MemoryStream _logLines;
    private JsonLinesLog _log;

    [OneTimeSetUp]
    public void CreateTheAppAndTheLog()
    {
        try
        {
            _app = new App();
            _logLines = new MemoryStream();
            _log = new JsonLinesLog(_logLines, world: 0, LogLevel.Information);
        }
        catch
        {
            DisposeTheLogAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheLogAndTheApp()
    {
        try
        {
            _log?.Dispose();
            _logLines?.Dispose();
        }
        finally
        {
            _app?.Dispose();
        }
    }

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba Land => new(255, 0, 0, 255);

    private static Rgba Sea => new(0, 0, 255, 255);

    [Test]
    public void Choose_OnADeviceThatOffersThePreciseFormat_TakesIt()
    {
        Assert.That(SceneDepth.Choose(format => format == SceneDepth.Precise), Is.EqualTo(SceneDepth.Precise));
    }

    // SDL guarantees a depth-stencil target of D16_UNORM on every backend and only one of D24_UNORM and
    // D32_FLOAT, so a device that offers neither of those must still draw a scene.
    [Test]
    public void Choose_OnADeviceThatOffersOnlyWhatSdlGuaranteesEverywhere_FallsBackToIt()
    {
        Assert.That(SceneDepth.Choose(static _ => false), Is.EqualTo(SceneDepth.Everywhere));
    }

    // The land is drawn first and the sea after it, so only depth can keep the sea from standing over the
    // land: a target that cannot tell the two apart lets the sea through.
    [Test]
    public void DrawMesh_WithTwoSurfacesATenThousandthOfARadiusApart_ShowsOnlyTheNearerOne()
    {
        TestContext.Out.WriteLine($"GPU backend: {_app.GpuBackend}, device: {_app.GpuDevice}");

        var (pixels, _, sea) = DrawTheSurfaces(offered: null);

        Assert.Multiple(() =>
        {
            Assert.That(sea, Is.Zero, "pixels of the sea showing through the land");
            Assert.That(
                Pixels.CountOtherThan(pixels, Land.Red, Land.Green, Land.Blue, Land.Alpha),
                Is.Zero,
                "pixels of the picture that are not the land");
        });
    }

    // The same draw on the 16-bit target the engine drew scenes against before this task: the two surfaces
    // round to the same depth over most of the picture, so the sea drawn after the land shows through it.
    [Test]
    public void DrawMesh_WithTwoSurfacesATenThousandthOfARadiusApart_ShowsTheFartherOneOnA16BitTarget()
    {
        var (_, _, sea) = DrawTheSurfaces(static _ => false);

        Assert.That(sea, Is.GreaterThan(Side * Side / 2), "pixels of the sea showing through the land");
    }

    // The scene's sprite and line pipelines take the same depth format as its mesh ones and as the target's
    // own depth texture: a pipeline left on the format the engine used before would be drawing into a pass
    // whose depth target is another one. A line reaches half its width past each end, so the 4-wide line
    // from (8, 40) to (40, 40) covers pixels 6 to 41 across and 38 to 41 down.
    [Test]
    public void DrawSpriteAndDrawLine_InASceneOnTheFallbackFormat_BothReachThePicture()
    {
        using var renderer = new Renderer(
            _app, new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame), _log, art: null, static _ => false);
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var white = renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
        Uploads.Finish(renderer, target, white);
        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];

        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(Side, Side));
        renderer.DrawSprite(
            RenderPass.Scene,
            white,
            new Material(TextureFilter.Nearest),
            new Sprite(new Vector2(8, 8), new Vector2(8, 8), new TexelRect(0, 0, 1, 1), Land));
        renderer.DrawLine(RenderPass.Scene, [new Vector2(8, 40), new Vector2(40, 40)], 4, Sea);
        renderer.EndFrame();
        target.ReadPixels(pixels);

        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.CountOtherThan(pixels, Side, new PixelBlock(8, 8, 8, 8), Land), Is.Zero, "the scene's sprite");
            Assert.That(
                Pixels.CountOtherThan(pixels, Side, new PixelBlock(6, 38, 36, 4), Sea), Is.Zero, "the scene's line");
        });
    }

    // Which format a run took has to be readable without a window: the log says it once and every frame
    // report carries it (.claude/rules/visibility.md).
    [Test]
    public void Renderer_OnADeviceThatOffersOnlyWhatSdlGuaranteesEverywhere_SaysSoInItsLogAndEveryFrameReport()
    {
        using var renderer = new Renderer(
            _app, new RendererSettings(1, 1, RendererSettings.DefaultUploadBytesPerFrame), _log, art: null, static _ => false);
        using var target = renderer.CreateOffscreenTarget(Side, Side);

        renderer.BeginFrame(target, ClearColour, clears: 1);
        var report = renderer.EndFrame();
        _log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(report.SceneDepth, Is.EqualTo("d16_unorm"));
            Assert.That(report.ToJson(), Does.Contain("\"sceneDepth\":\"d16_unorm\""));
            Assert.That(Encoding.UTF8.GetString(_logLines.ToArray()), Does.Contain("d16_unorm"));
        });
    }

    // One frame drawing the land and then the sea a ten-thousandth of a radius behind it, and how many pixels
    // each ended up covering.
    private (byte[] Pixels, int Land, int Sea) DrawTheSurfaces(SceneDepth.Offered? offered)
    {
        using var renderer = new Renderer(
            _app,
            new RendererSettings(RendererSettings.DefaultFramesInFlight, SpritesPerFrame: 1, RendererSettings.DefaultUploadBytesPerFrame),
            _log,
            art: null,
            offered);
        using var target = renderer.CreateOffscreenTarget(Side, Side);
        using var surface = renderer.CreateMesh(4, 6);
        Vector3[] corners = [new(-1, -1, 0), new(1, -1, 0), new(1, 1, 0), new(-1, 1, 0)];
        surface.UpdateAsync(corners, new Vector3[4], new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 })
            .GetAwaiter().GetResult();
        WaitUntilTheSurfaceIsOnTheGpu(renderer, target, surface);

        var white = new Rgba(255, 255, 255, 255);
        var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
        renderer.BeginFrame(target, ClearColour, clears: 1);
        renderer.UseCamera(
            RenderPass.Scene,
            new PerspectiveCamera(new Vector3(0, 0, -Radii), Vector3.Zero, Vector3.UnitY, QuarterTurn, Near, Far));
        renderer.DrawMesh(surface, new MeshMaterial(white), At(LandRadius), Land);
        renderer.DrawMesh(surface, new MeshMaterial(white), At(SeaRadius), Sea);
        renderer.EndFrame();
        target.ReadPixels(pixels);

        // The picture itself, so an agent can look at the two surfaces (.claude/rules/visibility.md).
        using var writes = new PictureWrites();
        writes.Save(target, Path.Combine(AppContext.BaseDirectory, $"scene-depth-{SceneDepth.Name(renderer.SceneDepthFormat)}.png"));
        writes.WaitForEveryPicture();

        var all = new PixelBlock(0, 0, Side, Side);
        return (
            pixels,
            (Side * Side) - Pixels.CountOtherThan(pixels, Side, all, Land),
            (Side * Side) - Pixels.CountOtherThan(pixels, Side, all, Sea));
    }

    // A surface of the planet at that radius, facing the camera and tilted towards it.
    private static Matrix4x4 At(float radius) =>
        Matrix4x4.CreateScale(Across / 2f)
        * Matrix4x4.CreateRotationX(Tilt)
        * Matrix4x4.CreateTranslation(0, 0, -radius);

    private static void WaitUntilTheSurfaceIsOnTheGpu(Renderer renderer, OffscreenTarget target, Mesh surface)
    {
        for (var frame = 0; frame < 64 && !surface.IsReady; frame++)
        {
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(10)), Is.True);
            renderer.BeginFrame(target, ClearColour, clears: 1);
            renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
        }

        Assert.That(surface.IsReady, Is.True, "the surface never reached the GPU");
    }
}
