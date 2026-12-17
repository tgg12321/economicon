// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another. It
// shares one App and one renderer: creating a GPU device was seen to take seconds on a loaded PC, and the
// fixture's set-up does not count towards a fast test's 1 s.
[NonParallelizable]
public class OffscreenTargetTests
{
    // A width whose rows are not a multiple of 256 bytes, the row size Direct3D 12 wants on older hardware:
    // SDL then realigns the rows itself, and the pixels must come back the same.
    private const int SmallWidth = 160;
    private const int SmallHeight = 90;

    // These fixtures draw no sprite or one, so the frame's sprite buffers stay small.
    private const int SpritesPerFrame = 1;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;

    [OneTimeSetUp]
    public void CreateTheAppAndASmallTarget()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(_app, new RendererSettings(RendererSettings.DefaultFramesInFlight, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
            _target = _renderer.CreateOffscreenTarget(SmallWidth, SmallHeight);
            _pixels = new byte[SmallWidth * SmallHeight * OffscreenTarget.BytesPerPixel];
        }
        catch
        {
            DisposeTheTargetAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheTargetAndTheApp()
    {
        try
        {
            try
            {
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

    [Test]
    public void ReadPixels_IntoABufferOfAnotherSize_ThrowsNamingTheSizeItNeeds()
    {
        var tooSmall = new byte[_pixels.Length - 1];

        Assert.That(
            () => _target.ReadPixels(tooSmall),
            Throws.ArgumentException.With.Message.Contains($"{_pixels.Length} bytes"));
    }

    [Test]
    public void ReadPixels_OfADisposedTarget_ThrowsObjectDisposed()
    {
        var target = _renderer.CreateOffscreenTarget(SmallWidth, SmallHeight);
        target.Dispose();

        Assert.That(() => target.ReadPixels(_pixels), Throws.InstanceOf<ObjectDisposedException>());
    }

    [Test]
    public void BeginFrame_OnADisposedTarget_ThrowsObjectDisposed()
    {
        var target = _renderer.CreateOffscreenTarget(SmallWidth, SmallHeight);
        target.Dispose();

        Assert.That(
            () => _renderer.BeginFrame(target, new Rgba(32, 64, 128, 255), clears: 1),
            Throws.InstanceOf<ObjectDisposedException>());
    }

    [Test]
    public void ReadPixels_AfterTwoFramesOfDifferentColours_GivesTheSecondFramesColour()
    {
        TestContext.Out.WriteLine($"GPU backend: {_app.GpuBackend}, device: {_app.GpuDevice}");

        _renderer.BeginFrame(_target, new Rgba(200, 100, 50, 25), clears: 1);
        _renderer.EndFrame();
        _renderer.BeginFrame(_target, new Rgba(32, 64, 128, 255), clears: 1);
        _renderer.EndFrame();
        _target.ReadPixels(_pixels);

        Assert.That(Pixels.CountOtherThan(_pixels, 32, 64, 128, 255), Is.Zero);
    }
}
