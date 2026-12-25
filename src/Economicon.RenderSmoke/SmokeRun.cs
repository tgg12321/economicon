// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Microsoft.Extensions.Logging;

namespace Economicon.RenderSmoke;

/// <summary>
/// The smoke run: clears an offscreen target through the engine's renderer, reads it back and checks every
/// pixel, then runs the same as a frame loop, times each frame where the GPU finishes it and counts what a
/// frame allocates.
/// </summary>
public static class SmokeRun
{
    // Few, because a frame is slow where the GPU is software: on the Windows build server 72 frames of a
    // 160 by 90 target took 1.0 to 1.4 s inside a loaded gate, over a fast test's 1 s. Nothing is lost: over
    // 10,000 frames only the very first allocated, on Direct3D 12 and on Vulkan (work/m4-gpu-spike/progress.md, T4).
    private const int WarmUpFrames = 4;
    private const int MeasuredFrames = 16;

    // The report's name for how a frame is timed: its commands are submitted with a fence, and the clock is
    // read when the wait on that fence returns, which is when the GPU has finished the frame.
    private const string FenceWait = "fence-wait";

    // What every frame of the loop clears to, but for its blue.
    private const byte FrameRed = 32;
    private const byte FrameGreen = 64;
    private const byte FrameAlpha = 255;
    private const byte LastFrame = WarmUpFrames + MeasuredFrames - 1;

    private const int TextureWidth = 4;
    private const int TextureHeight = 2;

    // One sprite a frame.
    private const int SpritesPerFrame = 1;

    /// <summary>
    /// Runs on an App of its own, on the GPU driver named or the one SDL picks. Where SDL cannot start, create
    /// a device or draw, the report holds SDL's error: on a machine that cannot render, that is the finding.
    /// </summary>
    public static SmokeReport OnItsOwnApp(string? gpuDriver, int width, int height, int clearsPerFrame)
    {
        string? backend = null;
        string? device = null;
        try
        {
            using var app = new App(gpuDriver);
            (backend, device) = (app.GpuBackend, app.GpuDevice);
            return On(app, width, height, clearsPerFrame) with { Quad = QuadOn(app, width, height) };
        }
        catch (PlatformException failure)
        {
            return new(
                App.SdlVersion, backend, device, width, height, [], WarmUpFrames, MeasuredFrames,
                AllocatedBytesPerFrame: null, FrameTiming: null, Quad: null, failure.Message);
        }
    }

    /// <summary>
    /// Runs on an App the caller holds. Each frame of the loop clears the target
    /// <paramref name="clearsPerFrame"/> times: more is heavier work for the GPU alone.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not create the target, clear it or read it back.</exception>
    public static SmokeReport On(App app, int width, int height, int clearsPerFrame)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(clearsPerFrame);
        using var log = TheRenderersLog();
        using var renderer = RendererOn(app, log);
        using var target = renderer.CreateOffscreenTarget(width, height);
        var pixels = new byte[width * height * OffscreenTarget.BytesPerPixel];

        // Two colours, each with four different channel values: a buffer left over from the other clear, a
        // zeroed one, or channels in another order cannot pass.
        var first = ClearAndCheck(renderer, target, pixels, new Rgba(32, 64, 128, 255));
        var second = ClearAndCheck(renderer, target, pixels, new Rgba(200, 100, 50, 25));

        // Made before the loop, which only writes numbers into them: a frame allocates nothing.
        var submitMilliseconds = new double[MeasuredFrames];
        var frameMilliseconds = new double[MeasuredFrames];
        var allocated = BytesAllocatedByTheFrameLoop(
            renderer, target, texture: null, pixels, clearsPerFrame, submitMilliseconds, frameMilliseconds);
        var last = PixelCheck.OfOneColour(
            $"last frame of the loop, cleared to {FrameRed}, {FrameGreen}, {LastFrame}, {FrameAlpha}",
            pixels, FrameRed, FrameGreen, LastFrame, FrameAlpha);

        var mesh = CheckMesh(renderer, target, pixels, width, height);
        var line = CheckLine(renderer, target, pixels);
        var timing = new FrameTiming(FenceWait, clearsPerFrame, submitMilliseconds, frameMilliseconds);
        return new(
            App.SdlVersion, app.GpuBackend, app.GpuDevice, width, height, [first, second, last, mesh, line],
            WarmUpFrames, MeasuredFrames, (double)allocated / MeasuredFrames, timing, Quad: null, Error: null);
    }

    /// <summary>
    /// The quad's part of the run, on an App the caller holds: the same frame loop, each frame a clear and one
    /// sprite of the engine's sprite shader, filling the middle of the target a quarter in from each edge,
    /// then every pixel of the last frame checked.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not create the target or the texture, draw or read back.</exception>
    public static QuadReport QuadOn(App app, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(app);
        var checkerboard = Checkerboard();
        using var log = TheRenderersLog();
        using var renderer = RendererOn(app, log);
        using var target = renderer.CreateOffscreenTarget(width, height);
        using var texture = renderer.CreateTexture(TextureWidth, TextureHeight, checkerboard);
        var pixels = new byte[width * height * OffscreenTarget.BytesPerPixel];

        var submitMilliseconds = new double[MeasuredFrames];
        var frameMilliseconds = new double[MeasuredFrames];
        UntilTheTextureIsReady(renderer, target, texture);
        var allocated = BytesAllocatedByTheFrameLoop(
            renderer, target, texture, pixels, clearsPerFrame: 1, submitMilliseconds, frameMilliseconds);
        var (under, around) = PixelCheck.OfAQuad(
            pixels, width, checkerboard, TextureWidth, [FrameRed, FrameGreen, LastFrame, FrameAlpha]);

        var timing = new FrameTiming(FenceWait, ClearsPerFrame: 1, submitMilliseconds, frameMilliseconds);
        return new(TextureWidth, TextureHeight, [under, around], (double)allocated / MeasuredFrames, timing);
    }

    // The run's findings are its report, which already names the backend and the GPU, so the renderer's own
    // lines are dropped rather than mixed into the report on standard output.
    private static JsonLinesLog TheRenderersLog() => new(Stream.Null, world: 0, LogLevel.Information);

    // A tint that leaves the texture's own colours: white, opaque, and so premultiplied already.
    private static Rgba Opaque => new(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);

    // One sprite a frame is all this program draws, so the frame's sprite buffers stay small.
    private static Renderer RendererOn(App app, JsonLinesLog log) =>
        new Renderer(app, new RendererSettings(RendererSettings.DefaultFramesInFlight, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), log);

    // Two instances tile the target. Either instance missing leaves clear pixels in the readback.
    private static PixelCheck CheckMesh(Renderer renderer, OffscreenTarget target, byte[] pixels, int width, int height)
    {
        using var mesh = renderer.CreateMesh(4, 6);
        var half = width / 2f;
        Vector3[] points = [new(0, 0, 0), new(half, 0, 0), new(half, height, 0), new(0, height, 0)];
        mesh.UpdateAsync(points, new Vector3[4], new Vector2[4], new uint[] { 0, 1, 2, 0, 2, 3 })
            .GetAwaiter().GetResult();
        var material = new MeshMaterial(new Rgba(56, 124, 212, 255));
        var camera = OrthographicCamera.OverPixels(width, height);
        while (mesh.IsPending)
        {
            renderer.BeginFrame(target, default, 1);
            renderer.EndFrame();
        }

        renderer.BeginFrame(target, default, 1);
        renderer.UseCamera(RenderPass.Scene, camera);
        renderer.DrawMesh(mesh, material, Matrix4x4.CreateTranslation(0, 0, .5f), Opaque);
        renderer.DrawMesh(mesh, material, Matrix4x4.CreateTranslation(half, 0, .5f), Opaque);
        renderer.EndFrame();
        target.ReadPixels(pixels);
        return PixelCheck.OfOneColour("generated mesh instances", pixels, 56, 124, 212, 255);
    }

    // What the line smoke draws its line in, and what it clears the frame to, each with four channel values of
    // its own so a picture in the wrong channels or left over from another frame cannot pass.
    private static Rgba LineColour => new(18, 200, 90, 255);

    private static Rgba BehindTheLine => new(60, 25, 140, 255);

    // One flat line across the whole target at its vertical middle, drawn by the engine's line shader and
    // checked row by row. Its ends sit on the target's own edges, so the half-width the quad reaches past each
    // end is what covers the first and last columns: a form that stopped at the ends would leave them clear.
    private static PixelCheck CheckLine(Renderer renderer, OffscreenTarget target, byte[] pixels)
    {
        var middle = target.Height / 2f;

        // A sixteenth of the target on each side of the middle, and never less than one pixel, so the check
        // means something on a target of any size.
        var reach = Math.Max(1f, target.Height / 16f);
        renderer.BeginFrame(target, BehindTheLine, clears: 1);
        renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(target.Width, target.Height));
        renderer.DrawLine(
            RenderPass.Ui,
            [new Vector2(0, middle), new Vector2(target.Width, middle)],
            reach * 2,
            LineColour);
        renderer.EndFrame();
        target.ReadPixels(pixels);
        return PixelCheck.OfALine(
            pixels,
            target.Width,
            middle,
            reach,
            [LineColour.Red, LineColour.Green, LineColour.Blue, LineColour.Alpha],
            [BehindTheLine.Red, BehindTheLine.Green, BehindTheLine.Blue, BehindTheLine.Alpha]);
    }

    private static PixelCheck ClearAndCheck(Renderer renderer, OffscreenTarget target, byte[] pixels, Rgba colour)
    {
        renderer.BeginFrame(target, colour, clears: 1);
        renderer.EndFrame();
        target.ReadPixels(pixels);
        return PixelCheck.OfOneColour(
            $"clear to {colour.Red}, {colour.Green}, {colour.Blue}, {colour.Alpha}",
            pixels, colour.Red, colour.Green, colour.Blue, colour.Alpha);
    }

    // A texture's pixels reach the GPU over the frames after it was made (work/m4-render-core/progress.md,
    // T7), so these frames run first: a frame given a texture still on its way skips the sprite, and the
    // pixel check below would find the clear colour where the quad should be.
    private static void UntilTheTextureIsReady(Renderer renderer, OffscreenTarget target, Texture texture)
    {
        while (!texture.IsReady)
        {
            renderer.BeginFrame(target, new Rgba(FrameRed, FrameGreen, 0, FrameAlpha), clears: 1);
            renderer.EndFrame();
        }
    }

    // Read from the thread's own count, as Economicon.Testing's Allocation.Measure does. That helper is not
    // used here because it brings NUnit into a program that is published with NativeAOT.
    //
    // Each measured frame also leaves the two times its report carries: the CPU's part, up to the submit, and
    // the whole frame, from the GPU finishing the frame before it to the GPU finishing it. A frame starts only
    // after the one before it has finished, so the second is never the shorter (work/m4-gpu-spike/progress.md, T6).
    private static long BytesAllocatedByTheFrameLoop(
        Renderer renderer,
        OffscreenTarget target,
        Texture? texture,
        byte[] pixels,
        int clearsPerFrame,
        double[] submitMilliseconds,
        double[] frameMilliseconds)
    {
        for (var frame = 0; frame < WarmUpFrames; frame++)
        {
            Frame(renderer, target, texture, pixels, clearsPerFrame, frame);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var measured = 0; measured < MeasuredFrames; measured++)
        {
            var report = Frame(renderer, target, texture, pixels, clearsPerFrame, WarmUpFrames + measured);
            submitMilliseconds[measured] = report.CpuTimeToSubmit.TotalMilliseconds;
            frameMilliseconds[measured] = report.FrameTime.TotalMilliseconds;
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    // The frame's number is its blue, so every frame's pixels differ from the frame before. With a texture the
    // frame is one clear and one sprite drawn over it, filling the middle of the target a quarter in from each
    // edge. The pixels are read back after the frame, so the frame's own CPU time covers the drawing alone.
    private static FrameReport Frame(
        Renderer renderer, OffscreenTarget target, Texture? texture, byte[] pixels, int clearsPerFrame, int frame)
    {
        renderer.BeginFrame(target, new Rgba(FrameRed, FrameGreen, (byte)frame, FrameAlpha), clearsPerFrame);
        if (texture is not null)
        {
            // This program draws on the target's own pixels, which is what a camera over them gives (T4).
            renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(target.Width, target.Height));
            renderer.DrawSprite(
                RenderPass.Scene,
                texture,
                new Material(TextureFilter.Nearest),
                new Sprite(
                    new Vector2(target.Width / 4f, target.Height / 4f),
                    new Vector2(target.Width / 2f, target.Height / 2f),
                    new TexelRect(0, 0, TextureWidth, TextureHeight),
                    Opaque));
        }

        var report = renderer.EndFrame();
        target.ReadPixels(pixels);
        renderer.WaitForSubmittedFrames();
        return report;
    }

    // Generated test art: a checkerboard in blue, with each texel's column in its red and its row in its
    // green, so every texel has a colour of its own and a texture drawn mirrored or turned cannot pass.
    private static byte[] Checkerboard()
    {
        var texels = new byte[TextureWidth * TextureHeight * OffscreenTarget.BytesPerPixel];
        for (var y = 0; y < TextureHeight; y++)
        {
            for (var x = 0; x < TextureWidth; x++)
            {
                var texel = texels.AsSpan(((y * TextureWidth) + x) * OffscreenTarget.BytesPerPixel);
                texel[0] = (byte)(40 + (x * 50));
                texel[1] = (byte)(40 + (y * 100));
                texel[2] = (x + y) % 2 == 0 ? byte.MaxValue : byte.MinValue;
                texel[3] = byte.MaxValue;
            }
        }

        return texels;
    }
}
