// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// One App at a time in a process, and allocation is measured here, so this fixture never runs beside another.
[NonParallelizable]
public class FrameCaptureTests
{
    // Small enough that a capture and its encoding stay well inside a fast test, and whose rows are not a
    // multiple of 256 bytes, the row size Direct3D 12 wants on older hardware.
    private const int SmallWidth = 160;
    private const int SmallHeight = 90;

    private const int SpritesPerFrame = 1;
    private const int Slots = 2;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;
    private string _folder;

    private static Rgba DrawnColour => new(200, 100, 50, 25);

    [OneTimeSetUp]
    public void CreateTheAppTheTargetAndTheFolder()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(
                _app,
                new RendererSettings(
                    RendererSettings.DefaultFramesInFlight, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame),
                _log);
            _target = _renderer.CreateOffscreenTarget(SmallWidth, SmallHeight);
            _pixels = new byte[SmallWidth * SmallHeight * OffscreenTarget.BytesPerPixel];
            _folder = Path.Combine(Path.GetTempPath(), $"economicon-captures-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_folder);
        }
        catch
        {
            DisposeTheTargetAndTheAppAndDeleteTheFolder();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheTargetAndTheAppAndDeleteTheFolder()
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
                    _app?.Dispose();
                }
            }
        }
        finally
        {
            if (_folder is not null && Directory.Exists(_folder))
            {
                Directory.Delete(_folder, recursive: true);
            }
        }
    }

    [Test]
    public void TryCapture_ATargetJustDrawn_WritesAPngWhoseEveryPixelIsTheTargets()
    {
        var path = Path.Combine(_folder, "captured.png");
        using var captures = new FrameCaptures(_app, Slots);
        DrawnFrame();
        _target.ReadPixels(_pixels);

        var begun = captures.TryCapture(_target, path);
        captures.WaitForEveryCapture();

        var read = new PngDecoder().Read(File.ReadAllBytes(path), path);
        Assert.Multiple(() =>
        {
            Assert.That(begun, Is.True);
            Assert.That(read.Width, Is.EqualTo(SmallWidth));
            Assert.That(read.Height, Is.EqualTo(SmallHeight));
            Assert.That(read.Pixels.ToArray(), Is.EqualTo(_pixels));
        });
    }

    private void DrawnFrame()
    {
        _renderer.BeginFrame(_target, DrawnColour, clears: 1);
        _renderer.EndFrame();
    }
}
