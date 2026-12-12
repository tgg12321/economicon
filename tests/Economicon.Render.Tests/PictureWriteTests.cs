// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// One App at a time in a process, and allocation is measured here, so this fixture never runs beside another.
[NonParallelizable]
public class PictureWriteTests
{
    // A target small enough that reading it back and encoding it stay well inside a fast test, and whose rows
    // are not a multiple of 256 bytes, the row size Direct3D 12 wants on older hardware.
    private const int SmallWidth = 160;
    private const int SmallHeight = 90;

    // A target whose encoding takes long enough to still be running after the measured frames: 4 MB of
    // pixels, which deflate in tens of milliseconds, against frames that clear a small target in well under
    // one (the numbers are in work/m4-pack-art/progress.md, T5).
    private const int SlowSide = 1024;

    private const int SpritesPerFrame = 1;

    // Enough measured frames that an allocation of a few bytes a frame could not be missed, and few enough
    // that the slow picture is still being written when the last one ends.
    private const int WarmUpFrames = 3;
    private const int MeasuredFrames = 12;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private OffscreenTarget _slowTarget;
    private byte[] _pixels;
    private string _folder;

    private static Rgba DrawnColour => new(200, 100, 50, 25);

    [OneTimeSetUp]
    public void CreateTheAppTheTargetsAndTheFolder()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        _renderer = new Renderer(
            _app,
            new RendererSettings(
                RendererSettings.DefaultFramesInFlight, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame),
            _log);
        _target = _renderer.CreateOffscreenTarget(SmallWidth, SmallHeight);
        _slowTarget = _renderer.CreateOffscreenTarget(SlowSide, SlowSide);
        _pixels = new byte[SmallWidth * SmallHeight * OffscreenTarget.BytesPerPixel];
        _folder = Path.Combine(Path.GetTempPath(), $"economicon-pictures-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
    }

    [OneTimeTearDown]
    public void DisposeTheTargetsAndTheAppAndDeleteTheFolder()
    {
        _slowTarget.Dispose();
        _target.Dispose();
        _renderer.Dispose();
        _log.Dispose();
        _app.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public void Save_ATargetJustDrawn_WritesAPngWhoseEveryPixelIsTheTargets()
    {
        TestContext.Out.WriteLine($"GPU backend: {_app.GpuBackend}, device: {_app.GpuDevice}");
        var path = Path.Combine(_folder, "drawn.png");
        DrawnFrame(_target);
        _target.ReadPixels(_pixels);
        using var writes = new PictureWrites();

        writes.Save(_target, path);
        writes.WaitForEveryPicture();

        var read = new PngDecoder().Read(File.ReadAllBytes(path), path);
        Assert.Multiple(() =>
        {
            Assert.That(read.Width, Is.EqualTo(SmallWidth));
            Assert.That(read.Height, Is.EqualTo(SmallHeight));
            Assert.That(read.Pixels.ToArray(), Is.EqualTo(_pixels));
        });
    }

    // The alpha a frame drew is in the file, not a 255 the encoder put there: without it a picture of a
    // target drawn with transparency would not be the pixels the target held.
    [Test]
    public void Save_ATargetDrawnWithTransparency_WritesThatAlphaAndNotAnOpaqueOne()
    {
        var path = Path.Combine(_folder, "transparent.png");
        DrawnFrame(_target);
        using var writes = new PictureWrites();

        writes.Save(_target, path);
        writes.WaitForEveryPicture();

        var read = new PngDecoder().Read(File.ReadAllBytes(path), path);
        Assert.That(
            Pixels.CountOtherThan(
                read.Pixels.Span, DrawnColour.Red, DrawnColour.Green, DrawnColour.Blue, DrawnColour.Alpha),
            Is.Zero);
    }

    [Test]
    public void Save_APicture_EncodesItOnAThreadThatIsNotTheOneRunningFrames()
    {
        using var writes = new PictureWrites();
        DrawnFrame(_target);

        writes.Save(_target, Path.Combine(_folder, "elsewhere.png"));
        writes.WaitForEveryPicture();

        Assert.That(writes.ThreadThatWroteTheLastPicture, Is.Not.EqualTo(Environment.CurrentManagedThreadId));
    }

    // Starting a thread allocates on it, once, and until the thread has counted that an allocation test whose
    // frames began first would be charged for it (TextureUploads, and CI after adversary round 2).
    [Test]
    public void BytesTheWriteThreadAllocated_OfWritesJustCreated_AlreadyHoldWhatStartingTheThreadCost()
    {
        using var writes = new PictureWrites();

        Assert.That(writes.BytesTheWriteThreadAllocated, Is.Positive);
    }

    [Test]
    public void Frames_WhileAPictureIsStillBeingWritten_AllocateNothingOnTheFrameThread()
    {
        using var writes = new PictureWrites();
        DrawnFrame(_slowTarget);
        writes.Save(_slowTarget, Path.Combine(_folder, "slow.png"));

        var bytes = Allocation.MeasureEveryThread(
            WarmUpFrames, MeasuredFrames, _ => ClearedFrame(), () => writes.BytesTheWriteThreadAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(writes.PicturesWritten, Is.Zero, "the picture was written, so the frames measured nothing");
            Assert.That(bytes.OnTheCallingThread, Is.Zero, "the frame thread");
        });
    }

    // The renderer refuses a larger target than this, naming its size and the limit
    // (RendererTests.CreateOffscreenTarget_LargerThanTheLimit_ThrowsNamingTheSizeAndTheLimit), so no target
    // that exists can be over the encoder's own limit, which refuses one in turn
    // (PngEncoderErrorTests.WriteRgba_MorePixelsThanTheLimit_ThrowsNamingTheCountAndTheLimit).
    [Test]
    public void Save_TheLargestTargetTheRendererWillMake_IsWithinThePngEncodersLimit() =>
        Assert.That((long)_renderer.MaxTargetSize * _renderer.MaxTargetSize, Is.LessThanOrEqualTo(PngEncoder.MaxPixels));

    [Test]
    public void WaitForEveryPicture_AfterSavingWhereNoFolderExists_ThrowsNamingThePath()
    {
        var path = Path.Combine(_folder, "no-such-folder", "picture.png");
        using var writes = new PictureWrites();
        DrawnFrame(_target);
        writes.Save(_target, path);

        Assert.That(
            writes.WaitForEveryPicture,
            Throws.InstanceOf<IOException>().With.Message.Contains(path));
    }

    private void DrawnFrame(OffscreenTarget target)
    {
        _renderer.BeginFrame(target, DrawnColour, clears: 1);
        _renderer.EndFrame();
    }

    private void ClearedFrame()
    {
        _renderer.BeginFrame(_target, DrawnColour, clears: 1);
        _renderer.EndFrame();
    }
}
