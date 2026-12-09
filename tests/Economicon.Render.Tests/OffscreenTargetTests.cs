// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Platform;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another;
// it also measures allocation (Allocation.Measure). It shares one App and one small target: creating a GPU
// device was seen to take seconds on a loaded PC, and the fixture's set-up does not count towards a fast
// test's 1 s.
[NonParallelizable]
public class OffscreenTargetTests
{
    // A width whose rows are not a multiple of 256 bytes, the row size Direct3D 12 wants on older hardware:
    // SDL then realigns the rows itself, and the pixels must come back the same.
    private const int SmallWidth = 160;
    private const int SmallHeight = 90;

    // The size the engine's frame budget is stated at.
    private const int FullWidth = 2560;
    private const int FullHeight = 1440;

    private App _app;
    private OffscreenTarget _target;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void CreateTheAppAndASmallTarget()
    {
        _app = new App();
        _target = new OffscreenTarget(_app, SmallWidth, SmallHeight);
        _pixels = new byte[SmallWidth * SmallHeight * OffscreenTarget.BytesPerPixel];
    }

    [OneTimeTearDown]
    public void DisposeTheTargetAndTheApp()
    {
        _target.Dispose();
        _app.Dispose();
    }

    // Two colours, each with four different channel values: a buffer left over from the other case, a
    // zeroed one, or channels in another order cannot pass.
    [TestCase(32, 64, 128, 255)]
    [TestCase(200, 100, 50, 25)]
    public void ReadPixels_AfterAClear_GivesTheClearColourInEveryPixel(byte red, byte green, byte blue, byte alpha)
    {
        TestContext.Out.WriteLine($"GPU backend: {_app.GpuBackend}, device: {_app.GpuDevice}");

        _target.Clear(red, green, blue, alpha);
        _target.ReadPixels(_pixels);

        Assert.That(Pixels.CountOtherThan(_pixels, red, green, blue, alpha), Is.Zero);
    }

    [Test]
    [Category("Slow")]
    public void ReadPixels_OfA2560By1440TargetAfterAClear_GivesTheClearColourInEveryPixel()
    {
        TestContext.Out.WriteLine($"GPU backend: {_app.GpuBackend}, device: {_app.GpuDevice}");
        using var target = new OffscreenTarget(_app, FullWidth, FullHeight);
        var pixels = new byte[FullWidth * FullHeight * OffscreenTarget.BytesPerPixel];

        target.Clear(32, 64, 128, 255);
        target.ReadPixels(pixels);

        Assert.That(Pixels.CountOtherThan(pixels, 32, 64, 128, 255), Is.Zero);
    }

    [Test]
    public void ClearAndReadPixels_FrameAfterFrame_AllocatesNothing()
    {
        // Few, because a frame is slow where the GPU is software: on the Windows build server 72 frames took
        // 1.1 to 1.4 s inside a loaded gate, over a fast test's 1 s. Nothing is lost: over 10,000 frames only
        // the very first allocated, on Direct3D 12 and on Vulkan (work/m4-gpu-spike/progress.md, T4).
        const int WarmUpFrames = 4;
        const int MeasuredFrames = 16;

        // The frame's blue is its number, so every frame's pixels differ from the frame before.
        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            frame =>
            {
                _target.Clear(32, 64, (byte)frame, 255);
                _target.ReadPixels(_pixels);
            });

        Assert.That(allocated, Is.Zero);

        // The last frame's pixels: proof the measured loop really cleared and read back.
        Assert.That(Pixels.CountOtherThan(_pixels, 32, 64, WarmUpFrames + MeasuredFrames - 1, 255), Is.Zero);
    }

    // Another colour first: a frame that drew nothing, or did not read back, cannot pass. One clear and
    // several: a frame that left one out would keep the other colour in the first case.
    [TestCase(1)]
    [TestCase(3)]
    public void ClearAndReadFrame_AfterAnotherColour_GivesTheFramesColourInEveryPixel(int clears)
    {
        _target.Clear(200, 100, 50, 25);

        _target.ClearAndReadFrame(32, 64, 128, 255, clears, _pixels);

        Assert.That(Pixels.CountOtherThan(_pixels, 32, 64, 128, 255), Is.Zero);
    }

    // The order holds on any machine: the stamps are readings of one clock that never runs backwards.
    [Test]
    public void ClearAndReadFrame_StampsItsStartThenItsSubmitThenTheGpuFinishing_AllInsideTheCall()
    {
        var before = Stopwatch.GetTimestamp();
        var frame = _target.ClearAndReadFrame(32, 64, 128, 255, clears: 1, _pixels);
        var after = Stopwatch.GetTimestamp();

        Assert.That(new[] { before, frame.Started, frame.Submitted, frame.Finished, after }, Is.Ordered);
    }

    [Test]
    public void ClearAndReadFrame_FrameAfterFrame_AllocatesNothing()
    {
        // As few as the untimed loop above, for the same reason.
        const int WarmUpFrames = 4;
        const int MeasuredFrames = 16;

        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            frame => _target.ClearAndReadFrame(32, 64, (byte)frame, 255, clears: 2, _pixels));

        Assert.That(allocated, Is.Zero);
        Assert.That(Pixels.CountOtherThan(_pixels, 32, 64, WarmUpFrames + MeasuredFrames - 1, 255), Is.Zero);
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void ClearAndReadFrame_WithoutAClear_ThrowsArgumentOutOfRange(int clears)
    {
        Assert.That(
            () => _target.ClearAndReadFrame(32, 64, 128, 255, clears, _pixels),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void ClearAndReadFrame_IntoABufferOfAnotherSize_ThrowsNamingTheSizeItNeeds()
    {
        var tooSmall = new byte[_pixels.Length - 1];

        Assert.That(
            () => _target.ClearAndReadFrame(32, 64, 128, 255, clears: 1, tooSmall),
            Throws.ArgumentException.With.Message.Contains($"{_pixels.Length} bytes"));
    }

    [Test]
    public void ClearAndReadFrame_OfADisposedTarget_ThrowsObjectDisposed()
    {
        var target = new OffscreenTarget(_app, SmallWidth, SmallHeight);
        target.Dispose();

        Assert.That(
            () => target.ClearAndReadFrame(32, 64, 128, 255, clears: 1, _pixels),
            Throws.InstanceOf<ObjectDisposedException>());
    }

    [Test]
    public void ReadPixels_IntoABufferOfAnotherSize_ThrowsNamingTheSizeItNeeds()
    {
        var tooSmall = new byte[_pixels.Length - 1];

        Assert.That(
            () => _target.ReadPixels(tooSmall),
            Throws.ArgumentException.With.Message.Contains($"{_pixels.Length} bytes"));
    }

    [Test]
    public void Clear_OfADisposedTarget_ThrowsObjectDisposed()
    {
        var target = new OffscreenTarget(_app, SmallWidth, SmallHeight);
        target.Dispose();

        Assert.That(() => target.Clear(32, 64, 128, 255), Throws.InstanceOf<ObjectDisposedException>());
    }

    [Test]
    public void ReadPixels_OfADisposedTarget_ThrowsObjectDisposed()
    {
        var target = new OffscreenTarget(_app, SmallWidth, SmallHeight);
        target.Dispose();

        Assert.That(() => target.ReadPixels(_pixels), Throws.InstanceOf<ObjectDisposedException>());
    }

    [TestCase(0, 90)]
    [TestCase(160, 0)]
    public void Create_WithASizeOfZero_ThrowsArgumentOutOfRange(int width, int height)
    {
        Assert.That(() => new OffscreenTarget(_app, width, height), Throws.InstanceOf<ArgumentOutOfRangeException>());
    }
}
