// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using Mercator.Render;
using Mercator.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Host.Tests;

public partial class GameHostTests
{
    private const int VideoWidth = 320;
    private const int VideoHeight = 192;
    private const int LostByTheEncoder = 8;

    private static readonly RendererSettings RecordingRenderer = new(2, 64, RendererSettings.DefaultUploadBytesPerFrame);

    private static readonly long[] TicksShownByTenFrames = [1, 1, 2, 3, 3, 4, 6, 8, 10, 12];
    private static readonly long[] TicksTheirOrdersArriveAt = [0, 1, 1, 2, 3, 3, 4, 6, 8, 10];
    private static readonly string[] NamesOfThreePictures = ["frame-000000.png", "frame-000001.png", "frame-000002.png"];

    private static Rgba BackdropAt(TimeSpan time) => new((byte)(40 + (time.TotalSeconds * 150)), 90, 160, 255);

    private static void OpenTheMovingScene(GameHost host) => host.OpenView(Panel, frame =>
    {
        var (width, height) = frame.SizeInPixels;
        frame.Renderer.UseCamera(RenderPass.Overlays, OrthographicCamera.OverPixels(width, height));
        frame.Renderer.DrawRectangle(
            RenderPass.Overlays, Vector2.Zero, new Vector2(width, height), BackdropAt(frame.Time));
        frame.Renderer.DrawRectangle(
            RenderPass.Overlays, Vector2.Zero, new Vector2(width / 2f, height / 2f), Red, sortKey: 1);
    });

    private string VideoPath => Path.Combine(_pictures, "clip.mp4");

    [TestCase(RecordingEncoder.Automatic)]
    [TestCase(RecordingEncoder.Software)]
    [TestCase(RecordingEncoder.Pictures)]
    public void RecordFrames_OfAMovingScene_PlaysEveryFrameAtItsTimeInItsColours(RecordingEncoder encoder)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight);
        OpenTheMovingScene(host);

        var status = host.RecordFrames(new FramesToRecord
        {
            Path = VideoPath,
            Frames = 24,
            Settings = new RecordingSettings { Encoder = encoder, Quality = 90 },
        });

        Assert.That(status.State, Is.EqualTo(RecordingState.Finished), status.Message);
        var video = RecordedVideo.Read(status, (40, 40), (280, 150));
        Assert.Multiple(() =>
        {
            Assert.That(video.Colours, Has.Count.EqualTo(24));
            Assert.That(video.Length.TotalSeconds, Is.EqualTo(0.8).Within(0.002));
            Assert.That(
                video.Times.Select(time => time.TotalSeconds),
                Is.EqualTo(Enumerable.Range(0, 24).Select(number => number / 30.0)).Within(0.002));
            Assert.That(video.Colours.Select(frame => Off(frame[0], Red)), Is.All.LessThanOrEqualTo(LostByTheEncoder));
            Assert.That(
                video.Colours.Select((frame, number) => Off(frame[1], BackdropAt(TimeSpan.FromSeconds(number / 30.0)))),
                Is.All.LessThanOrEqualTo(LostByTheEncoder));
        });
    }

    [Test]
    public void RecordFrames_Twice_GivesTheSamePicturesByteForByte()
    {
        var first = PicturesOf("first");
        var second = PicturesOf("second");

        Assert.Multiple(() =>
        {
            Assert.That(first, Has.Count.EqualTo(12));
            Assert.That(second, Is.EqualTo(first));
        });
    }

    private List<byte[]> PicturesOf(string name)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight);
        var ticks = PublishTheTickIt(host, new RecordingClock(), []);
        host.OpenView(Mark, ticks, () => { }, () => { }, (frame, lease) =>
        {
            var (width, height) = frame.SizeInPixels;
            frame.Renderer.UseCamera(RenderPass.Overlays, OrthographicCamera.OverPixels(width, height));
            frame.Renderer.DrawRectangle(
                RenderPass.Overlays, new Vector2(lease.Tick * 20, 10), new Vector2(15, 15), BackdropAt(frame.Time));
        });
        var status = host.RecordFrames(new FramesToRecord
        {
            Path = Path.Combine(_pictures, name + ".mp4"),
            Frames = 12,
            Settings = new RecordingSettings { Encoder = RecordingEncoder.Pictures },
        });
        return [.. Directory.GetFiles(status.Path).Order(StringComparer.Ordinal).Select(File.ReadAllBytes)];
    }

    /// <summary>A simulation that publishes the tick it reached and notes the tick each order arrived at.</summary>
    private static PublicationHandover<long> PublishTheTickIt(GameHost host, TimeProvider clock, List<long> orders)
    {
        var tick = 0L;
        var publication = new PublicationHandover<long>(3, 1);
        host.StartSimulation(
            1, 16, 4,
            _ => new SessionPort(
                () =>
                {
                    publication.RowsToFill()[0] = ++tick;
                    publication.Publish(tick, 1);
                    return true;
                },
                (_, _, _) =>
                {
                    orders.Add(tick);
                    return tick;
                },
                () => tick,
                () => 0),
            clock);
        return publication;
    }

    [Test]
    public void RecordFrames_OfASimulation_RunsTheTicksEachFramesTimeCallsForAndTakesOrdersBeforeThem()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight);
        var orders = new List<long>();
        var shown = new List<long>();
        var ticks = PublishTheTickIt(host, new RecordingClock(), orders);
        host.OpenView(Mark, ticks, () => { }, () => { }, (_, lease) => shown.Add(lease.Tick));

        host.RecordFrames(new FramesToRecord
        {
            Path = VideoPath,
            Frames = 10,
            Settings = new RecordingSettings { Encoder = RecordingEncoder.Pictures },
            BeforeFrame = (number, _) =>
            {
                host.QueueOrder(0, Panel, []);
                if (number == 6)
                {
                    host.QueueSpeed(60);
                }
            },
        });

        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.EqualTo(TicksShownByTenFrames));
            Assert.That(orders, Is.EqualTo(TicksTheirOrdersArriveAt));
        });
    }

    [Test]
    public void RecordFrames_AtASizeOfItsOwn_DrawsTheViewsAtThatSizeAndGivesTheHostItsOwnBack()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight);
        var sizes = new HashSet<(int, int)>();
        host.OpenView(Panel, frame => sizes.Add(frame.SizeInPixels));

        var status = host.RecordFrames(new FramesToRecord
        {
            Path = VideoPath,
            Frames = 2,
            Settings = new RecordingSettings { Width = 161, Encoder = RecordingEncoder.Pictures },
        });

        Assert.Multiple(() =>
        {
            Assert.That((status.Width, status.Height), Is.EqualTo((160, 96)));
            Assert.That(sizes, Is.EqualTo(new[] { (160, 96) }));
            Assert.That(host.Size, Is.EqualTo((VideoWidth, VideoHeight)));
        });
    }

    [Test]
    public void RecordFrames_WithATextureAndLettersStillComing_DrawsTheFirstFrameAgainUntilItIsWhole()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, new RendererSettings(2, 4, 64 * 1024), VideoWidth, VideoHeight);
        Texture? white = null;
        var draws = 0;
        host.OpenView(Panel, frame =>
        {
            draws++;
            white ??= frame.Renderer.CreateTexture(256, 256, Enumerable.Repeat((byte)255, 256 * 256 * 4).ToArray());
            Fill(frame, white, Red);
        });
        var lettersStillComing = 3;
        var drawsUntilTheTextureWasThere = 0;

        var status = host.RecordFrames(new FramesToRecord
        {
            Path = VideoPath,
            Frames = 3,
            Settings = new RecordingSettings { Encoder = RecordingEncoder.Pictures },
            StillWaitingFor = () =>
            {
                drawsUntilTheTextureWasThere = drawsUntilTheTextureWasThere == 0 ? draws : drawsUntilTheTextureWasThere;
                return lettersStillComing-- > 0 ? "letters" : null;
            },
        });
        white?.Dispose();

        Assert.Multiple(() =>
        {
            Assert.That(RecordedVideo.Read(status, (10, 10)).Colours.Select(frame => frame[0]), Is.All.EqualTo(Red));
            Assert.That(drawsUntilTheTextureWasThere, Is.GreaterThanOrEqualTo(256 * 256 * 4 / (64 * 1024)));
            Assert.That(draws - drawsUntilTheTextureWasThere, Is.EqualTo(3 + 2));
        });
    }

    [Test]
    public void RecordFrames_OfAFrameThatNeverIsWhole_FailsNamingWhatIsMissingAndLeavesNothing()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight);

        var status = host.RecordFrames(new FramesToRecord
        {
            Path = VideoPath,
            Frames = 3,
            Settings = new RecordingSettings { LongestWaitSeconds = 1, Encoder = RecordingEncoder.Software },
            StillWaitingFor = () => "the map is still being made",
        });

        Assert.Multiple(() =>
        {
            Assert.That(status.State, Is.EqualTo(RecordingState.Failed));
            Assert.That(status.Message, Is.EqualTo("Frame 0 was not whole after 1 s: the map is still being made"));
            Assert.That(Directory.EnumerateFileSystemEntries(_pictures), Is.Empty);
        });
    }

    [TestCase(RecordingEncoder.Software)]
    [TestCase(RecordingEncoder.Pictures)]
    public void RecordFrames_Cancelled_LeavesNothingAndKeepsTheVideoThatWasThere(RecordingEncoder encoder)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight);
        using var cancel = new CancellationTokenSource();
        OpenTheMovingScene(host);
        File.WriteAllText(VideoPath, "the last one");
        var seen = new List<long>();

        var status = host.RecordFrames(
            new FramesToRecord
            {
                Path = VideoPath,
                Frames = 1000,
                Settings = new RecordingSettings { Encoder = encoder },
                Progress = now =>
                {
                    seen.Add(now.FramesAskedFor);
                    if (seen.Count == 5)
                    {
                        cancel.Cancel();
                    }
                },
            },
            cancel.Token);

        Assert.Multiple(() =>
        {
            Assert.That(status.State, Is.EqualTo(RecordingState.Cancelled));
            Assert.That(seen, Is.EqualTo(Enumerable.Repeat(1000, 5)));
            Assert.That(Directory.EnumerateFileSystemEntries(_pictures), Is.EqualTo(new[] { VideoPath }));
            Assert.That(File.ReadAllText(VideoPath), Is.EqualTo("the last one"));
        });
    }

    [Test]
    public void RecordFrames_WithNoEncoderHere_MakesAFolderOfPicturesAndSaysHowTheyBecomeAVideo()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight);

        var status = host.RecordFrames(new FramesToRecord
        {
            Path = VideoPath,
            Frames = 3,
            Settings = new RecordingSettings { Encoder = RecordingEncoder.Ffmpeg, FfmpegProgram = "no-such-ffmpeg" },
        });

        Assert.Multiple(() =>
        {
            Assert.That(status.State, Is.EqualTo(RecordingState.Finished));
            Assert.That(status.Path, Is.EqualTo(Path.Combine(_pictures, "clip")));
            Assert.That(status.Message, Does.Contain("no video encoder here").And.Contain("ffmpeg -framerate 30"));
            Assert.That(
                Directory.GetFiles(status.Path).Select(Path.GetFileName),
                Is.EquivalentTo(NamesOfThreePictures));
            Assert.That(Directory.EnumerateFileSystemEntries(_pictures), Is.EqualTo(new[] { status.Path }));
        });
    }

    [Test]
    public void RecordFrames_ToAPathThatCannotBeWritten_FailsWithTheReason()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight);
        var file = Path.Combine(_pictures, "a-file");
        File.WriteAllText(file, string.Empty);

        var status = host.RecordFrames(new FramesToRecord { Path = Path.Combine(file, "clip.mp4"), Frames = 3 });

        Assert.Multiple(() =>
        {
            Assert.That(status.State, Is.EqualTo(RecordingState.Failed));
            Assert.That(status.Message, Does.Contain("a-file"));
            Assert.That(Directory.EnumerateFileSystemEntries(_pictures), Is.EqualTo(new[] { file }));
        });
    }

    [Test]
    public void RecordFrames_OntoADiskThatFills_FailsWithTheReasonAndLeavesNothing()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight)
        {
            OpenEncoder = plan => new HeldEncoder(plan, picturesTheDiskTakes: 4),
        };

        var status = host.RecordFrames(new FramesToRecord { Path = VideoPath, Frames = 1000 });

        Assert.Multiple(() =>
        {
            Assert.That(status.State, Is.EqualTo(RecordingState.Failed));
            Assert.That(status.Message, Is.EqualTo("There is not enough space on the disk."));
            Assert.That(status.FramesWritten, Is.EqualTo(4));
            Assert.That(Directory.EnumerateFileSystemEntries(_pictures), Is.Empty);
        });
    }

    [Test]
    public void RecordFrames_ThroughAnFfmpegThePlayerNamed_FeedsItEveryPictureAndKeepsItsFile()
    {
        var status = RecordedByTheStandIn("clip.mp4");

        Assert.Multiple(() =>
        {
            Assert.That(status.State, Is.EqualTo(RecordingState.Finished), status.Message);
            Assert.That(status.Encoder, Does.StartWith("ffmpeg at "));
            Assert.That(
                new FileInfo(status.Path).Length, Is.EqualTo(5 * Nv12Picture.BytesOf(VideoWidth, VideoHeight)));
        });
    }

    [Test]
    public void RecordFrames_ThroughAnFfmpegThatGivesUp_FailsInItsOwnWordsAndLeavesNothing()
    {
        var status = RecordedByTheStandIn(StandInFfmpeg.NameThatIsRefused + ".mp4");

        Assert.Multiple(() =>
        {
            Assert.That(status.State, Is.EqualTo(RecordingState.Failed));
            Assert.That(status.Message, Is.EqualTo("ffmpeg gave up: Unknown encoder 'h264'"));
            Assert.That(Directory.EnumerateFileSystemEntries(_pictures), Is.Empty);
        });
    }

    private RecordingStatus RecordedByTheStandIn(string name)
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight);
        return host.RecordFrames(new FramesToRecord
        {
            Path = Path.Combine(_pictures, name),
            Frames = 5,
            Settings = new RecordingSettings
            {
                Encoder = RecordingEncoder.Ffmpeg,
                FfmpegProgram = Path.Combine(
                    AppContext.BaseDirectory, "Mercator.Host.Tests" + (OperatingSystem.IsWindows() ? ".exe" : string.Empty)),
            },
        });
    }

    [Test]
    public void RecordFrames_WithASimulationOnThePCsClock_RefusesSayingWhatToStartItWith()
    {
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var host = new GameHost(log, RecordingRenderer, VideoWidth, VideoHeight);
        PublishTheTickIt(host, new Clock(), []);

        Assert.That(
            () => host.RecordFrames(new FramesToRecord { Path = VideoPath, Frames = 1 }),
            Throws.InvalidOperationException.With.Message.Contains("RecordingClock"));
    }

    private static int Off(Rgba seen, Rgba drawn) => Math.Max(
        Math.Abs(seen.Red - drawn.Red),
        Math.Max(Math.Abs(seen.Green - drawn.Green), Math.Abs(seen.Blue - drawn.Blue)));
}
