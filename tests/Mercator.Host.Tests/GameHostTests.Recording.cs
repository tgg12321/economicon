// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Host.Tests;

public partial class GameHostTests
{
    private const int MillisecondsAFrame = 10;

    private static void DrawUntilItTakesPictures(GameHost host, int framesHeldAtOnce)
    {
        Assert.That(
            SpinWait.SpinUntil(
                () =>
                {
                    host.NextFrame(default);
                    return host.Recording!.Value.State == RecordingState.Recording;
                },
                60_000),
            Is.True);
        for (var piece = 0; piece < framesHeldAtOnce + 3; piece++)
        {
            host.NextFrame(default);
        }
    }

    private static void Play(GameHost host, Clock clock, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            clock.Add(MillisecondsAFrame);
            host.NextFrame(default);
        }
    }

    [Test]
    public void StartRecording_WithAnEncoderThatKeepsUp_TakesOneFrameForEachPictureOfTheVideo()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        HeldEncoder encoder = null!;
        var clock = new Clock();
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight)
        {
            PlayersClock = clock,
            OpenEncoder = plan => encoder = new HeldEncoder(plan),
        };

        host.StartRecording(VideoPath, new RecordingSettings { FramesHeldAtOnce = 16 });
        DrawUntilItTakesPictures(host, 16);
        Play(host, clock, 35);
        host.StopRecording();
        var status = host.WaitForTheRecording();

        Assert.Multiple(() =>
        {
            Assert.That(encoder.Numbers, Is.EqualTo(Enumerable.Range(0, 11)));
            Assert.That(status.State, Is.EqualTo(RecordingState.Finished));
            Assert.That((status.FramesWritten, status.FramesDropped), Is.EqualTo((11L, 0L)));
            Assert.That(status.Length.TotalSeconds, Is.EqualTo(11 / 30.0).Within(0.001));
        });
    }

    [Test]
    public void StartRecording_WithAnEncoderThatIsStuck_DropsAndCountsTheFramesItCannotTakeAndKeepsDrawing()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        HeldEncoder encoder = null!;
        var clock = new Clock();
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight)
        {
            PlayersClock = clock,
            OpenEncoder = plan =>
            {
                encoder = new HeldEncoder(plan);
                encoder.Free.Reset();
                return encoder;
            },
        };

        host.StartRecording(VideoPath, new RecordingSettings { FramesHeldAtOnce = 2 });
        DrawUntilItTakesPictures(host, 2);
        Play(host, clock, 31);
        host.StopRecording();
        encoder.Free.Set();
        var status = host.WaitForTheRecording();

        Assert.Multiple(() =>
        {
            Assert.That(encoder.Numbers, Is.EqualTo(Enumerable.Range(0, 2)));
            Assert.That(encoder.End, Is.EqualTo(10), "the last picture stays on screen over the ones left out");
            Assert.That((status.FramesWritten, status.FramesDropped), Is.EqualTo((2L, 8L)));
        });
    }

    [Test]
    public void StartRecording_FrameAfterFrame_AllocatesNothingOnTheFrameThread()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var clock = new Clock();
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight)
        {
            PlayersClock = clock,
            OpenEncoder = plan => new HeldEncoder(plan),
        };
        OpenTheMovingScene(host);
        host.StartRecording(VideoPath);
        DrawUntilItTakesPictures(host, 6);

        var bytes = Allocation.Measure(6, 30, _ =>
        {
            clock.Add(40);
            host.NextFrame(default);
        });
        host.CancelRecording();

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);
            Assert.That(host.WaitForTheRecording().State, Is.EqualTo(RecordingState.Cancelled));
            Assert.That(Directory.EnumerateFileSystemEntries(_pictures), Is.Empty);
        });
    }

    [Test]
    public void StartRecording_OfFramesWithGaps_PlaysEachForAsLongAsItWasOnScreen()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var clock = new Clock();
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight) { PlayersClock = clock };
        host.StartRecording(VideoPath, new RecordingSettings { Encoder = RecordingEncoder.Software });
        DrawUntilItTakesPictures(host, 6);
        clock.Add(500);
        host.NextFrame(Red);
        host.StopRecording();

        var status = host.WaitForTheRecording();
        var video = RecordedVideo.Read(status, (40, 40));

        Assert.Multiple(() =>
        {
            Assert.That(video.Length.TotalSeconds, Is.EqualTo(16 / 30.0).Within(0.002));
            Assert.That(video.Times[^1].TotalSeconds, Is.EqualTo(0.5).Within(0.002));
            Assert.That(Off(video.Colours[^1][0], Red), Is.LessThanOrEqualTo(LostByTheEncoder));
            Assert.That(Off(video.Colours[^2][0], default), Is.LessThanOrEqualTo(LostByTheEncoder));
        });
    }

    [Test]
    public void StartRecording_OfAWindowThatIsResized_KeepsTheVideosSizeAndTheWholePicture()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var clock = new Clock();
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight, "recording test")
        {
            PlayersClock = clock,
        };
        host.StartRecording(
            VideoPath, new RecordingSettings { Width = 320, Height = 192, Encoder = RecordingEncoder.Pictures });
        DrawUntilItTakesPictures(host, 6);
        host.Resize(192, 192);
        Assert.That(SpinWait.SpinUntil(() => host.NextFrame(Red).TargetWidth != host.Recording!.Value.Width, 60_000), Is.True);
        clock.Add(100);
        host.NextFrame(Red);
        host.StopRecording();

        var status = host.WaitForTheRecording();
        var last = RecordedVideo.Read(status, (2, 96), (160, 2), (160, 190), (317, 96)).Colours[^1];

        Assert.Multiple(() =>
        {
            Assert.That((status.Width, status.Height), Is.EqualTo((320, 192)));
            Assert.That(last, Is.EqualTo(new[] { new Render.Rgba(0, 0, 0, 255), Red, Red, new Render.Rgba(0, 0, 0, 255) }));
        });
    }

    [Test]
    public void StopRecording_BeforeItsFirstPicture_LeavesNoFileAndSaysSo()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight);

        host.StartRecording(VideoPath, new RecordingSettings { Encoder = RecordingEncoder.Software });
        host.StopRecording();
        var status = host.WaitForTheRecording();

        Assert.Multiple(() =>
        {
            Assert.That(status.State, Is.EqualTo(RecordingState.Cancelled));
            Assert.That(status.Message, Does.Contain("before its first picture"));
            Assert.That(Directory.EnumerateFileSystemEntries(_pictures), Is.Empty);
        });
    }

    [Test]
    public void Dispose_WithARecordingUnderWay_FinishesItsFile()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using (var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight))
        {
            host.StartRecording(VideoPath, new RecordingSettings { Encoder = RecordingEncoder.Pictures });
            DrawUntilItTakesPictures(host, 6);
            Assert.That(host.Report.ToJson(), Does.Contain("\"recording\":{\"state\":\"Recording\""));
        }

        Assert.That(Directory.EnumerateFileSystemEntries(_pictures).Single(), Is.EqualTo(Path.Combine(_pictures, "clip")));
    }

    [Test]
    public void StartRecording_WithOneUnderWay_Refuses()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight)
        {
            OpenEncoder = plan => new HeldEncoder(plan),
        };
        host.StartRecording(VideoPath);

        Assert.That(() => host.StartRecording(VideoPath), Throws.InvalidOperationException);
    }

    [Test]
    public void VideoRecorder_OfPicturesThatHardlyCompress_EndsTheFileBeforeItsLargestSize()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        var logger = log.CreateLogger("test");
        var settings = new RecordingSettings { LargestFileMegabytes = 1, Quality = 100, Encoder = RecordingEncoder.Software };
        using var recorder = new VideoRecorder(
            RecordingPlan.For(VideoPath, settings, (640, 384), 0), plan => VideoEncoders.Open(plan, logger), () => { }, logger);
        recorder.WaitUntilItTakesPictures();
        var noise = new byte[640 * 384 * 4];
        var random = new Random(3);
        for (var number = 0; number < 120 && !recorder.EndedByItself; number++)
        {
            random.NextBytes(noise);
            recorder.Write(noise, number);
        }

        recorder.Finish(120);
        recorder.WaitUntilItIsOver();

        var status = recorder.Status;
        Assert.Multiple(() =>
        {
            Assert.That(status.State, Is.EqualTo(RecordingState.Finished));
            Assert.That(
                Directory.Exists(status.Path) || status.Message?.Contains("largest size, 1 MB", StringComparison.Ordinal) == true,
                status.ToString());
            Assert.That(Directory.Exists(status.Path) || status.Bytes is > 400_000 and <= 1_000_000, status.ToString());
        });
    }
}
