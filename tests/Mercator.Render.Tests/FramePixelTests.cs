// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Platform;
using Mercator.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

[NonParallelizable]
public class FramePixelTests
{
    private const int Width = 64;
    private const int Height = 32;
    private const int UploadBytesPerFrame = 64 * 1024;

    private static readonly Rgba Drawn = new(200, 100, 50, 255);
    private static readonly Rgba Black = new(0, 0, 0, 255);

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;

    [OneTimeSetUp]
    public void CreateTheRenderer()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _renderer = new Renderer(_app, new RendererSettings(2, 4, UploadBytesPerFrame), _log);
        _target = _renderer.CreateOffscreenTarget(Width, Height);
    }

    [OneTimeTearDown]
    public void DisposeTheRenderer()
    {
        _target?.Dispose();
        _renderer?.Dispose();
        _log?.Dispose();
        _app?.Dispose();
    }

    [Test]
    public void TryCapturePixels_OfSeveralFramesOnTheirWayAtOnce_HandsEachOverInOrderWithItsOwnPixels()
    {
        using var captures = new FrameCaptures(_app, capacity: 4);
        var arrived = new List<(long Number, byte Red, int Bytes)>();
        for (var number = 0; number < 12; number++)
        {
            Draw(new Rgba((byte)(number * 20), 0, 0, 255));
            captures.WaitForASlot();
            captures.TryCapturePixels(_target, number, (rgba, _, _, of) => arrived.Add((of, rgba[0], rgba.Length)));
        }

        captures.WaitForEveryCapture();

        Assert.That(
            arrived,
            Is.EqualTo(Enumerable.Range(0, 12).Select(number => ((long)number, (byte)(number * 20), Width * Height * 4))));
    }

    [Test]
    public void TryCapturePixels_WithEverySlotBusy_IsRefusedAndNothingWaits()
    {
        using var held = new ManualResetEventSlim();
        using var captures = new FrameCaptures(_app, 1, destination: null, wait: copy =>
        {
            held.Wait();
            copy();
        });
        Draw(Drawn);

        var first = captures.TryCapturePixels(_target, 0, (_, _, _, _) => { });
        var second = captures.TryCapturePixels(_target, 1, (_, _, _, _) => { });
        held.Set();

        Assert.That((first, second), Is.EqualTo((true, false)));
    }

    [Test]
    public void TryCapturePixels_ScaledOntoAnotherShape_KeepsThePicturesOwnShapeBetweenBlackBars()
    {
        using var square = _renderer.CreateOffscreenTarget(Width, Width);
        using var captures = new FrameCaptures(_app, 1);
        byte[] pixels = [];
        Draw(Drawn);

        captures.TryCapturePixels(_target, 0, (rgba, _, _, _) => pixels = rgba.ToArray(), square);
        captures.WaitForEveryCapture();

        Assert.Multiple(() =>
        {
            Assert.That(At(pixels, Width, 0, 0), Is.EqualTo(Black));
            Assert.That(At(pixels, Width, 5, 14), Is.EqualTo(Black));
            Assert.That(At(pixels, Width, 0, 18), Is.EqualTo(Drawn));
            Assert.That(At(pixels, Width, 63, 45), Is.EqualTo(Drawn));
            Assert.That(At(pixels, Width, 63, 63), Is.EqualTo(Black));
        });
    }

    [Test]
    public void TryCapturePixels_FrameAfterFrame_AllocatesNothingOnEitherThread()
    {
        using var captures = new FrameCaptures(_app, 3);
        FramePixelsArrived arrived = (_, _, _, _) => { };

        var bytes = Allocation.MeasureEveryThread(
            6,
            24,
            number =>
            {
                Draw(Drawn);
                captures.WaitForASlot();
                captures.TryCapturePixels(_target, number, arrived);
            },
            () => captures.BytesTheCaptureThreadAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(bytes.OnTheCallingThread, Is.Zero);
            Assert.That(bytes.OnOtherThreads, Is.Zero);
        });
    }

    [Test]
    public void IsAnythingArriving_OfATextureOfManyFramesUploads_IsTrueUntilItIsOnTheCard()
    {
        const int Side = 256;
        using var texture = _renderer.CreateTexture(Side, Side, new byte[Side * Side * 4]);
        var draws = 0;
        while (_renderer.IsAnythingArriving)
        {
            _renderer.WaitForArrivals(TimeSpan.FromSeconds(10));
            Draw(Drawn);
            draws++;
        }

        Assert.Multiple(() =>
        {
            Assert.That(texture.IsReady, Is.True);
            Assert.That(draws, Is.InRange(Side * Side * 4 / UploadBytesPerFrame, 12));
        });
    }

    private void Draw(Rgba colour)
    {
        _renderer.BeginFrame(_target, colour, 1);
        _renderer.EndFrame();
    }

    private static Rgba At(byte[] pixels, int width, int x, int y)
    {
        var at = ((y * width) + x) * 4;
        return new Rgba(pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]);
    }
}
