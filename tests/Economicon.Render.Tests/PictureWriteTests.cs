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

    private const int SpritesPerFrame = 1;

    // Enough measured frames that an allocation of a few bytes a frame could not be missed.
    private const int WarmUpFrames = 3;
    private const int MeasuredFrames = 12;

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;
    private string _folder;

    private static Rgba DrawnColour => new(200, 100, 50, 25);

    [OneTimeSetUp]
    public void CreateTheAppTheTargetsAndTheFolder()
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
            _folder = Path.Combine(Path.GetTempPath(), $"economicon-pictures-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_folder);
        }
        catch
        {
            DisposeTheTargetsAndTheAppAndDeleteTheFolder();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheTargetsAndTheAppAndDeleteTheFolder()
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
        if (_folder is not null && Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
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

    // The write is held open by the destination the test gives the writer, so the frames below are measured
    // while the picture is provably still being written, however fast or slow this machine's frames are. A
    // margin of encoding time over frame time cannot do that: on a GPU-less CI runner the frames are the slow
    // side and the write finished first (work/m4-pack-art/progress.md, T9).
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Frames_WhileAPictureIsStillBeingWritten_AllocateNothingOnTheFrameThread(int depth)
    {
        using var renderer = new Renderer(_app, new RendererSettings(depth, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        using var held = new HeldPicture();
        using var writes = new PictureWrites(_ => held.Open());
        try
        {
            DrawnFrame(_target);
            _target.ReadPixels(_pixels);
            writes.Save(_target, Path.Combine(_folder, "held.png"));
            held.WaitUntilTheWriteHasStarted();

            var bytes = Allocation.MeasureEveryThread(
                WarmUpFrames, MeasuredFrames, _ => ClearedFrame(renderer), () => writes.BytesTheWriteThreadAllocated);

            Assert.Multiple(() =>
            {
                Assert.That(writes.PicturesWritten, Is.Zero, "the picture was written, so the frames measured nothing");
                Assert.That(bytes.OnTheCallingThread, Is.Zero, "the frame thread");
            });
        }
        finally
        {
            // Release before disposing writes, including when setup or an assertion failed.
            held.Release();
            writes.WaitForEveryPicture();
        }

        var read = new PngDecoder().Read(held.Written, "held.png");
        Assert.Multiple(() =>
        {
            Assert.That(writes.PicturesWritten, Is.EqualTo(1));
            Assert.That(read.Pixels.ToArray(), Is.EqualTo(_pixels));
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

    private void ClearedFrame(Renderer renderer)
    {
        renderer.BeginFrame(_target, DrawnColour, clears: 1);
        renderer.EndFrame();
    }
}
