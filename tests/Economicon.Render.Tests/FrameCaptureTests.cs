// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Testing;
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

    // Enough measured frames that an allocation of a few bytes a frame could not be missed.
    private const int WarmUpFrames = 3;
    private const int MeasuredFrames = 12;

    // Long enough that a busy PC cannot fail a wait that is going to be released, short enough that a test
    // which deadlocked fails instead of hanging the suite.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private byte[] _pixels;
    private string _folder;

    private static Rgba DrawnColour => new(200, 100, 50, 25);

    // What the frames drawn while a capture is held use, so a capture that read its target live instead of
    // the pixels the GPU copied would hold this colour and not the one above.
    private static Rgba LaterColour => new(10, 220, 130, 255);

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
        DrawnFrame(DrawnColour);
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

    [Test]
    public void TryCapture_ACapture_FinishesItOnAThreadThatIsNotTheOneRunningFrames()
    {
        using var captures = new FrameCaptures(_app, Slots);
        DrawnFrame(DrawnColour);

        captures.TryCapture(_target, Path.Combine(_folder, "elsewhere.png"));
        captures.WaitForEveryCapture();

        Assert.That(captures.ThreadThatWroteTheLastCapture, Is.Not.EqualTo(Environment.CurrentManagedThreadId));
    }

    // Starting a thread allocates on it, once, and until the thread has counted that an allocation test whose
    // frames began first would be charged for it (PictureWrites, after adversary round 2 of m4-pack-art).
    [Test]
    public void BytesTheCaptureThreadAllocated_OfCapturesJustCreated_AlreadyHoldWhatStartingTheThreadCost()
    {
        using var captures = new FrameCaptures(_app, Slots);

        Assert.That(captures.BytesTheCaptureThreadAllocated, Is.Positive);
    }

    [Test]
    public void FrameCaptures_WithNoSlots_ThrowsNamingTheCapacity() =>
        Assert.That(
            () => new FrameCaptures(_app, capacity: 0),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("capacity"));

    // The download is held unfinished while the frames below draw another colour over the very target the
    // capture came from: a capture that read its target when it encoded, rather than the pixels the GPU had
    // already copied, would write those later frames instead.
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Frames_WhileACapturesDownloadIsUnfinished_GoOn_AndTheCaptureStillHoldsItsOwnPixels(int depth)
    {
        var path = Path.Combine(_folder, $"held-download-{depth}.png");
        using var renderer = new Renderer(
            _app, new RendererSettings(depth, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        using var reached = new ManualResetEventSlim(false);
        using var release = new ManualResetEventSlim(false);
        using var captures = new FrameCaptures(_app, Slots, destination: null, wait: copy =>
        {
            reached.Set();
            release.Wait(Patience);
            copy();
        });
        try
        {
            DrawnFrame(DrawnColour);
            _target.ReadPixels(_pixels);
            captures.TryCapture(_target, path);
            Assert.That(reached.Wait(Patience), Is.True, "the capture thread reached the wait for the GPU copy");

            var bytes = Allocation.MeasureEveryThread(
                WarmUpFrames,
                MeasuredFrames,
                _ => DrawnFrame(renderer, LaterColour),
                () => captures.BytesTheCaptureThreadAllocated);

            Assert.Multiple(() =>
            {
                Assert.That(captures.CapturesWritten, Is.Zero, "the capture finished, so the frames measured nothing");
                Assert.That(captures.CapturesInFlight, Is.EqualTo(1));
                Assert.That(bytes.OnTheCallingThread, Is.Zero, "the frame thread");
            });
        }
        finally
        {
            release.Set();
            captures.WaitForEveryCapture();
        }

        var read = new PngDecoder().Read(File.ReadAllBytes(path), path);
        Assert.Multiple(() =>
        {
            Assert.That(captures.CapturesWritten, Is.EqualTo(1));
            Assert.That(read.Pixels.ToArray(), Is.EqualTo(_pixels));
        });
    }

    // The same, held one step later: the GPU copy has finished and the encoding has not, which is the half a
    // capture spends deflating and writing.
    [Test]
    public void Frames_WhileACapturesEncodingIsUnfinished_GoOn_AndTheCaptureStillHoldsItsOwnPixels()
    {
        using var held = new HeldPicture();
        using var captures = new FrameCaptures(_app, Slots, _ => held.Open());
        try
        {
            DrawnFrame(DrawnColour);
            _target.ReadPixels(_pixels);
            captures.TryCapture(_target, Path.Combine(_folder, "held-encoding.png"));
            held.WaitUntilTheWriteHasStarted();

            var bytes = Allocation.MeasureEveryThread(
                WarmUpFrames,
                MeasuredFrames,
                _ => DrawnFrame(LaterColour),
                () => captures.BytesTheCaptureThreadAllocated);

            Assert.Multiple(() =>
            {
                Assert.That(captures.CapturesWritten, Is.Zero, "the capture finished, so the frames measured nothing");
                Assert.That(bytes.OnTheCallingThread, Is.Zero, "the frame thread");
            });
        }
        finally
        {
            held.Release();
            captures.WaitForEveryCapture();
        }

        var read = new PngDecoder().Read(held.Written, "held-encoding.png");
        Assert.That(read.Pixels.ToArray(), Is.EqualTo(_pixels));
    }

    [Test]
    public void TryCapture_WhenEverySlotIsBusy_IsRefused_AndTheFramesAndTheCaptureBeforeItGoOn()
    {
        var path = Path.Combine(_folder, "the-only-slot.png");
        using var held = new HeldPicture();
        using var captures = new FrameCaptures(_app, capacity: 1, _ => held.Open());
        bool refused;
        try
        {
            DrawnFrame(DrawnColour);
            _target.ReadPixels(_pixels);
            captures.TryCapture(_target, path);
            held.WaitUntilTheWriteHasStarted();

            refused = captures.TryCapture(_target, Path.Combine(_folder, "no-slot-left.png"));
            DrawnFrame(LaterColour);
        }
        finally
        {
            held.Release();
            captures.WaitForEveryCapture();
        }

        Assert.Multiple(() =>
        {
            Assert.That(refused, Is.False);
            Assert.That(captures.CapturesWritten, Is.EqualTo(1));
            Assert.That(File.Exists(Path.Combine(_folder, "no-slot-left.png")), Is.False);
            Assert.That(new PngDecoder().Read(held.Written, path).Pixels.ToArray(), Is.EqualTo(_pixels));
        });
    }

    [Test]
    public void WaitForEveryCapture_AfterACaptureWhereNoFolderExists_ThrowsNamingThePath_AndTheNextOneIsWritten()
    {
        var missing = Path.Combine(_folder, "no-such-folder", "capture.png");
        var next = Path.Combine(_folder, "after-the-failure.png");
        using var captures = new FrameCaptures(_app, Slots);
        DrawnFrame(DrawnColour);
        _target.ReadPixels(_pixels);
        captures.TryCapture(_target, missing);

        Assert.That(
            captures.WaitForEveryCapture,
            Throws.InstanceOf<IOException>().With.Message.Contains(missing));

        captures.TryCapture(_target, next);
        captures.WaitForEveryCapture();
        Assert.That(new PngDecoder().Read(File.ReadAllBytes(next), next).Pixels.ToArray(), Is.EqualTo(_pixels));
    }

    // A caller that cannot be told its capture is ready, the way a control client that hung up cannot: the
    // capture thread must survive it, since a dropped connection is ordinary and the slots still have to be
    // freed afterwards.
    [Test]
    public void WaitForEveryCapture_WhenTheCallerCannotBeTold_ThrowsNamingThePath_AndTheNextCaptureIsWritten()
    {
        var hungUp = Path.Combine(_folder, "hung-up.png");
        var next = Path.Combine(_folder, "after-the-hang-up.png");
        using var captures = new FrameCaptures(_app, Slots);
        DrawnFrame(DrawnColour);
        _target.ReadPixels(_pixels);
        captures.TryCapture(_target, hungUp, _ => throw new IOException("the client hung up"));

        Assert.That(
            captures.WaitForEveryCapture,
            Throws.InstanceOf<IOException>().With.Message.Contains(hungUp));

        captures.TryCapture(_target, next);
        captures.WaitForEveryCapture();
        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(hungUp), Is.True, "the picture was written before the caller was told");
            Assert.That(new PngDecoder().Read(File.ReadAllBytes(next), next).Pixels.ToArray(), Is.EqualTo(_pixels));
        });
    }

    [Test]
    public void TryCapture_ACapture_TellsItsCallerThePathAndTheSizeItWasBegunAt()
    {
        var path = Path.Combine(_folder, "told.png");
        using var captures = new FrameCaptures(_app, Slots);
        var told = default(CapturedFrame);
        DrawnFrame(DrawnColour);

        captures.TryCapture(_target, path, frame => told = frame);
        captures.WaitForEveryCapture();

        Assert.That(told, Is.EqualTo(new CapturedFrame(path, SmallWidth, SmallHeight, null)));
    }

    // Disposing with a capture still in flight finishes it: a half written PNG is not a picture, and the
    // slots' download buffers cannot be freed while the capture thread may still be reading one.
    [Test]
    public void Dispose_WithACaptureInFlight_LeavesACompleteReadablePng()
    {
        var path = Path.Combine(_folder, "disposed.png");
        DrawnFrame(DrawnColour);
        _target.ReadPixels(_pixels);
        using (var captures = new FrameCaptures(_app, Slots))
        {
            captures.TryCapture(_target, path);
        }

        Assert.That(new PngDecoder().Read(File.ReadAllBytes(path), path).Pixels.ToArray(), Is.EqualTo(_pixels));
    }

    [Test]
    public void TryCapture_AfterDisposing_ThrowsRatherThanTakingASlot()
    {
        var captures = new FrameCaptures(_app, Slots);
        captures.Dispose();

        Assert.That(
            () => captures.TryCapture(_target, Path.Combine(_folder, "after-dispose.png")),
            Throws.InstanceOf<ObjectDisposedException>());
    }

    // The frame path with captures around but none asked for is the one every frame of a game takes.
    [Test]
    public void Frames_WithNoCaptureAsked_AllocateNothingOnTheFrameThread()
    {
        using var captures = new FrameCaptures(_app, Slots);

        var bytes = Allocation.MeasureEveryThread(
            WarmUpFrames,
            MeasuredFrames,
            _ => DrawnFrame(DrawnColour),
            () => captures.BytesTheCaptureThreadAllocated);

        Assert.Multiple(() =>
        {
            Assert.That(bytes.OnTheCallingThread, Is.Zero, "the frame thread");
            Assert.That(bytes.OnOtherThreads, Is.Zero, "the capture thread");
        });
    }

    private void DrawnFrame(Rgba colour) => DrawnFrame(_renderer, colour);

    private void DrawnFrame(Renderer renderer, Rgba colour)
    {
        renderer.BeginFrame(_target, colour, clears: 1);
        renderer.EndFrame();
    }
}
