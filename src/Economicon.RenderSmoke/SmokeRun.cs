// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using Economicon.Render;

namespace Economicon.RenderSmoke;

/// <summary>
/// The smoke run: clears an offscreen target, reads it back and checks every pixel, then runs the same as a
/// frame loop and counts what a frame allocates.
/// </summary>
public static class SmokeRun
{
    // Few, because a frame is slow where the GPU is software: on the Windows build server 72 frames of a
    // 160 by 90 target took 1.0 to 1.4 s inside a loaded gate, over a fast test's 1 s. Nothing is lost: over
    // 10,000 frames only the very first allocated, on Direct3D 12 and on Vulkan (work/m4-gpu-spike/progress.md, T4).
    private const int WarmUpFrames = 4;
    private const int MeasuredFrames = 16;

    // What every frame of the loop clears to, but for its blue.
    private const byte FrameRed = 32;
    private const byte FrameGreen = 64;
    private const byte FrameAlpha = 255;

    /// <summary>
    /// Runs on an App of its own, on the GPU driver named or the one SDL picks. Where SDL cannot start, create
    /// a device or draw, the report holds SDL's error: on a machine that cannot render, that is the finding.
    /// </summary>
    public static SmokeReport OnItsOwnApp(string? gpuDriver, int width, int height)
    {
        string? backend = null;
        string? device = null;
        try
        {
            using var app = new App(gpuDriver);
            (backend, device) = (app.GpuBackend, app.GpuDevice);
            return On(app, width, height);
        }
        catch (PlatformException failure)
        {
            return new(
                App.SdlVersion, backend, device, width, height, [], WarmUpFrames, MeasuredFrames,
                AllocatedBytesPerFrame: null, failure.Message);
        }
    }

    /// <summary>Runs on an App the caller holds.</summary>
    /// <exception cref="PlatformException">SDL could not create the target, clear it or read it back.</exception>
    public static SmokeReport On(App app, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(app);
        using var target = new OffscreenTarget(app, width, height);
        var pixels = new byte[width * height * OffscreenTarget.BytesPerPixel];

        // Two colours, each with four different channel values: a buffer left over from the other clear, a
        // zeroed one, or channels in another order cannot pass.
        var first = ClearAndCheck(target, pixels, red: 32, green: 64, blue: 128, alpha: 255);
        var second = ClearAndCheck(target, pixels, red: 200, green: 100, blue: 50, alpha: 25);
        var allocated = BytesAllocatedByTheFrameLoop(target, pixels);
        const byte LastFrame = WarmUpFrames + MeasuredFrames - 1;
        var last = PixelCheck.OfOneColour(
            $"last frame of the loop, cleared to {FrameRed}, {FrameGreen}, {LastFrame}, {FrameAlpha}",
            pixels, FrameRed, FrameGreen, LastFrame, FrameAlpha);

        return new(
            App.SdlVersion, app.GpuBackend, app.GpuDevice, width, height, [first, second, last], WarmUpFrames,
            MeasuredFrames, (double)allocated / MeasuredFrames, Error: null);
    }

    private static PixelCheck ClearAndCheck(
        OffscreenTarget target, byte[] pixels, byte red, byte green, byte blue, byte alpha)
    {
        target.Clear(red, green, blue, alpha);
        target.ReadPixels(pixels);
        return PixelCheck.OfOneColour($"clear to {red}, {green}, {blue}, {alpha}", pixels, red, green, blue, alpha);
    }

    // Read from the thread's own count, as Economicon.Testing's Allocation.Measure does. That helper is not
    // used here because it brings NUnit into a program that is published with NativeAOT.
    private static long BytesAllocatedByTheFrameLoop(OffscreenTarget target, byte[] pixels)
    {
        for (var frame = 0; frame < WarmUpFrames; frame++)
        {
            ClearAndRead(target, pixels, frame);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var frame = WarmUpFrames; frame < WarmUpFrames + MeasuredFrames; frame++)
        {
            ClearAndRead(target, pixels, frame);
        }

        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    // The frame's number is its blue, so every frame's pixels differ from the frame before.
    private static void ClearAndRead(OffscreenTarget target, byte[] pixels, int frame)
    {
        target.Clear(FrameRed, FrameGreen, (byte)frame, FrameAlpha);
        target.ReadPixels(pixels);
    }
}
