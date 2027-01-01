// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

// One App at a time in a process, and allocation and frame times are measured here, so this fixture never
// runs beside another.
[NonParallelizable]
public class FrameReportTests
{
    // Small enough that a frame on a software GPU stays well inside a fast test's 1 s, and big enough that a
    // sprite covering it is real work.
    private const int TargetWidth = 64;
    private const int TargetHeight = 32;

    // The heavy-GPU test draws the most of any test here: this many full-target sprites over one another.
    private const int Overdraws = 300;

    // The side of the target the heavy-GPU test overdraws. Big enough that the overdraw is real work for the
    // GPU and small enough that a few frames of it stay brief on a shared GPU.
    private const int OverdrawnSide = 1536;

    // Five readings past the warm-up frame: enough that one busy moment on the owner's PC does not decide
    // the measurement, and five more overdrawn frames cost this slow test a few milliseconds.
    private const int OverdrawnReadings = 5;

    private const int SpritesPerFrame = Overdraws;

    // How long the delay test holds the frame thread between two frames. It has to be far above how long a
    // frame of this fixture takes on the slowest machine the test runs on, or an ordinary frame there looks
    // like a delayed one. A frame here is under a millisecond on the owner's PC and 15 to 59 ms on the
    // Windows build server, whose gate runs nested inside another gate on a software GPU, so 30 ms was not
    // enough (CI runs 48690775665 and 48693721480): this is four times the worst frame measured there.
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(250);

    private static readonly TimeSpan WatcherDeadline = TimeSpan.FromSeconds(10);

    // Made once: a frame of the allocation test may allocate nothing, not even the passes it walks.
    private static readonly RenderPass[] DrawingPasses = [RenderPass.Scene, RenderPass.Overlays, RenderPass.Ui];

    // What the frame below must report, pass by pass in the order they run. Every pass's three numbers
    // differ from its neighbours', so a report that confused batches with sprites, or one pass with another,
    // cannot pass.
    private static readonly string[] PassNamesInOrder = ["shadows", "scene", "overlays", "ui"];
    private static readonly int[] DrawCallsPerPass = [0, 1, 1, 3];
    private static readonly int[] BatchesPerPass = [0, 1, 1, 3];
    private static readonly int[] SpritesPerPass = [0, 1, 2, 3];

    private App _app;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _target;
    private Texture _white;
    private Texture _grey;

    [OneTimeSetUp]
    public void CreateTheAppTheRendererAndTheTarget()
    {
        try
        {
            _app = new App();
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(_app, new RendererSettings(RendererSettings.DefaultFramesInFlight, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
            _target = _renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
            _white = _renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });

            // A second texture, so a pass can be made to cut a batch between sprites of one material.
            _grey = _renderer.CreateTexture(1, 1, new byte[] { 128, 128, 128, 255 });

            // The frames that carry both textures' pixels to the GPU, so the frames below draw them rather than
            // having them skipped (T7).
            Uploads.Finish(_renderer, _target, _white, _grey);
        }
        catch
        {
            DisposeTheTexturesTheTargetTheRendererAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheTexturesTheTargetTheRendererAndTheApp()
    {
        try
        {
            try
            {
                _grey?.Dispose();
                _white?.Dispose();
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

    private static Rgba White => new(255, 255, 255, 255);

    [Test]
    [Category("Slow")]
    public void HeavySubmissions_AtTwo_OverlapAnUnfinishedFence()
    {
        using var renderer = new Renderer(_app, new RendererSettings(2, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        using var target = renderer.CreateOffscreenTarget(OverdrawnSide, OverdrawnSide);
        const int Frames = 20;
        var overlaps = 0;
        for (var frame = 0; frame < Frames; frame++)
        {
            var report = OverdrawnFrame(target, renderer);
            if (report.UnfinishedFrames == 2)
            {
                overlaps++;
            }
        }

        TestContext.Out.WriteLine($"Submissions with both fences unsignalled: {overlaps}");
        Assert.That(overlaps, Is.Positive);
    }

    [Test]
    [Category("Slow")]
    public void HeavySubmissions_AtThree_OverlapThreeUnfinishedFencesAfterSlotReuse()
    {
        const int Depth = 3;
        using var renderer = new Renderer(_app, new RendererSettings(Depth, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        using var target = renderer.CreateOffscreenTarget(OverdrawnSide, OverdrawnSide);
        const int Frames = 20;
        var peak = 0;
        for (var frame = 1; frame <= Frames && peak < Depth; frame++)
        {
            var report = OverdrawnFrame(target, renderer);
            // Only count submissions that had to reuse a slot from a previous frame.
            if (frame > Depth)
            {
                peak = Math.Max(peak, report.UnfinishedFrames);
            }
        }

        Assert.That(peak, Is.EqualTo(Depth));
    }

    [Test]
    public void CompletedFrameTime_AfterSlotReuse_ReturnsEachRetainedInterval()
    {
        using var renderer = new Renderer(_app, new RendererSettings(3, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        using var target = renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        var times = new TimeSpan[4];
        for (var frame = 1; frame <= times.Length; frame++)
        {
            // Space the completions apart without assuming any particular GPU speed.
            var delay = TimeSpan.FromMilliseconds((frame - 1) * 10);
            var start = Stopwatch.GetTimestamp();
            SpinWait.SpinUntil(() => Stopwatch.GetElapsedTime(start) >= delay);
            renderer.BeginFrame(target, White, clears: 1);
            var report = renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
            Assert.That(report.CompletedFrame, Is.EqualTo(frame));
            times[frame - 1] = report.FrameTime;
        }

        Assert.That(times, Is.Unique);
        Assert.That(() => renderer.CompletedFrameTime(1), Throws.TypeOf<ArgumentOutOfRangeException>());
        for (var frame = 2; frame <= times.Length; frame++)
        {
            Assert.That(renderer.CompletedFrameTime(frame), Is.EqualTo(times[frame - 1]), $"Frame {frame}");
        }

        Assert.That(() => renderer.CompletedFrameTime(5), Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void CompletedFrameTime_OfEveryFrameAfterTheFirst_EqualsTheGapBetweenGpuCompletions()
    {
        using var renderer = new Renderer(_app, new RendererSettings(3, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        using var target = renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        var times = new TimeSpan[6];
        var completions = new long[times.Length];
        var submits = new TimeSpan[times.Length];
        for (var frame = 1; frame <= times.Length; frame++)
        {
            renderer.BeginFrame(target, White, clears: 1);
            var report = renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
            times[frame - 1] = renderer.CompletedFrameTime(frame);
            completions[frame - 1] = renderer.CompletedTimestamp(frame);
            submits[frame - 1] = report.CpuTimeToSubmit;
        }

        // Exact, not approximate: a frame time is the interval between two GPU completions and nothing else,
        // so reporting the time the CPU spent submitting the frame in its place fails here on every frame.
        for (var frame = 2; frame <= times.Length; frame++)
        {
            Assert.That(times[frame - 1],
                Is.EqualTo(Stopwatch.GetElapsedTime(completions[frame - 2], completions[frame - 1])),
                $"Frame {frame}");
            Assert.That(times[frame - 1], Is.Not.EqualTo(submits[frame - 1]), $"Frame {frame}");
        }
    }

    [Test]
    public void Recovery_ShutdownReleasesUnsubmittedRowsOnlyAfterTheUploaderStops()
    {
        var renderer = new Renderer(_app, new RendererSettings(3, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        Texture pending;
        using var target = renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        try
        {
            renderer.BeginFrame(target, White, clears: 1);
            renderer.EndFrame();
            pending = renderer.CreateTexture(1, 1, new byte[4]);
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(3), drain: false), Is.True);
            Assert.That(pending.Dispose, Throws.InvalidOperationException);
        }
        finally
        {
            renderer.Dispose();
        }

        Assert.That(pending.IsReady, Is.False);
        Assert.That(pending.Dispose, Throws.Nothing);
    }

    [Test]
    public void Recovery_DisposalRetiresTheWriterEvenWhenAnotherRendererCreatedTheTexture()
    {
        using var writer = new Renderer(_app, new RendererSettings(3, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        var texture = _renderer.CreateTexture(1, 1, new byte[4]);
        Uploads.Finish(_renderer, _target, texture);
        writer.WriteTexture(texture, 0, 1, new byte[4]);
        Assert.That(writer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(3)), Is.True);
        writer.BeginFrame(_target, White, clears: 1);
        var report = writer.EndFrame();
        try
        {
            Assert.That(texture.Dispose, Throws.Nothing);
            Assert.That(report.CompletedFrame, Is.EqualTo(report.SubmittedFrame));
        }
        finally
        {
            writer.WaitForSubmittedFrames();
            texture.Dispose();
        }
    }

    [TestCase(2)]
    [TestCase(3)]
    [Category("Slow")]
    public void ConsecutiveSubmissions_KeepEachSpritesPixelsAndTextureWrite(int depth)
    {
        const int Side = 1024;
        const int Half = Side / 2;
        using var renderer = new Renderer(_app, new RendererSettings(depth, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        using var first = renderer.CreateOffscreenTarget(Side, Side);
        using var second = renderer.CreateOffscreenTarget(Side, Side);
        using var red = renderer.CreateTexture(1, 1, new byte[4]);
        using var green = renderer.CreateTexture(1, 1, new byte[4]);
        Uploads.Finish(renderer, first, red, green);
        Draw(first, red, 0, [255, 0, 0, 255]);
        Draw(second, green, Half, [0, 255, 0, 255]);
        Check(first, 0, 0);
        Check(second, Half, 1);

        void Draw(OffscreenTarget target, Texture texture, int left, byte[] colour)
        {
            renderer.WriteTexture(texture, 0, 1, colour);
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(3), drain: false), Is.True);
            renderer.BeginFrame(target, White, clears: 1);
            renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(Side, Side));
            var sprite = new Sprite(new Vector2(left, 0), new Vector2(Half, Side), new TexelRect(0, 0, 1, 1), White);
            for (var i = 0; i < Overdraws; i++)
            {
                renderer.DrawSprite(RenderPass.Scene, texture, new Material(TextureFilter.Nearest), sprite);
            }

            var report = renderer.EndFrame();
            Assert.That(report.UploadedBytes, Is.EqualTo(colour.Length));
            Assert.That(report.SpritesDrawn, Is.EqualTo(Overdraws));
        }

        static void Check(OffscreenTarget target, int left, int channel)
        {
            var pixels = new byte[Side * Side * OffscreenTarget.BytesPerPixel];
            target.ReadPixels(pixels);
            for (var i = 0; i < pixels.Length; i++)
            {
                var x = i / OffscreenTarget.BytesPerPixel % Side;
                var component = i % OffscreenTarget.BytesPerPixel;
                var expected = x < left || x >= left + Half || component == channel || component == 3 ? 255 : 0;
                if (pixels[i] != expected)
                {
                    Assert.Fail($"Byte {i} expected {expected}, read {pixels[i]}");
                }
            }
        }
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Submissions_KeepTheConfiguredBound(int depth)
    {
        using var renderer = new Renderer(_app, new RendererSettings(depth, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        using var target = renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        const int Frames = 50;
        const int Warmup = 8;
        long watcherBytes = 0;
        long previous = 0;
        var watched = 0;
        renderer.BeforeWatching = () => Interlocked.Increment(ref watched);
        for (var submission = 1; submission <= Frames; submission++)
        {
            renderer.BeginFrame(target, White, clears: 1);
            var frame = renderer.EndFrame();
            Assert.That(frame.CompletedFrame, Is.GreaterThanOrEqualTo(previous));
            previous = frame.CompletedFrame;
            using var json = JsonDocument.Parse(frame.ToJson());
            var report = json.RootElement;
            if (depth == 1)
            {
                Assert.That(report.GetProperty("completedFrame").GetInt64(), Is.EqualTo(submission - 1));
            }

            Assert.That(report.GetProperty("submittedFrame").GetInt64(), Is.EqualTo(submission));
            Assert.That(report.GetProperty("unfinishedFrames").GetInt32(), Is.InRange(0, depth));
            Assert.That(report.GetProperty("completedFrame").GetInt64(), Is.InRange(Math.Max(0, submission - depth), submission - 1));
            // The frame thread may see a frame finished first, so the warm-up waits for the watcher's own turns.
            if (submission <= Warmup)
            {
                Assert.That(SpinWait.SpinUntil(() => Volatile.Read(ref watched) >= submission, WatcherDeadline), Is.True);
                watcherBytes = renderer.WatcherBytes;
            }
        }

        renderer.WaitForSubmittedFrames();
        Assert.That(renderer.WatcherBytes - watcherBytes, Is.Zero);
    }

    [Test]
    public void EndFrame_AfterAFrameOfSprites_ReportsThePassesInTheOrderTheyRan()
    {
        var report = FrameOfSpritesInEveryDrawingPass();

        Assert.That(
            report.Passes.ToArray().Select(pass => pass.Pass.ToString().ToLowerInvariant()),
            Is.EqualTo(PassNamesInOrder));
    }

    [Test]
    public void EndFrame_AfterAFrameOfSprites_ReportsEachPassesDrawCallsBatchesAndSprites()
    {
        var report = FrameOfSpritesInEveryDrawingPass();

        Assert.Multiple(() =>
        {
            Assert.That(report.Passes.ToArray().Select(pass => pass.DrawCalls), Is.EqualTo(DrawCallsPerPass));
            Assert.That(report.Passes.ToArray().Select(pass => pass.Batches), Is.EqualTo(BatchesPerPass));
            Assert.That(report.Passes.ToArray().Select(pass => pass.SpritesDrawn), Is.EqualTo(SpritesPerPass));
        });
    }

    [Test]
    public void EndFrame_AfterAFrameOfSprites_ReportsWhatEachPassCostTheFrameThreadToRecord()
    {
        var report = FrameOfSpritesInEveryDrawingPass();

        var passes = report.Passes.ToArray();
        Assert.Multiple(() =>
        {
            // A pass costs the frame thread whatever beginning it, recording its draws and ending it took, so
            // one that drew something cost something, and one that drew nothing was never begun and cost nothing.
            Assert.That(
                passes.Where(pass => pass.DrawCalls > 0).Select(pass => pass.CpuTimeToRecord),
                Is.Not.Empty.And.All.GreaterThan(TimeSpan.Zero),
                "every pass that drew something was timed");
            Assert.That(
                passes.Where(pass => pass.DrawCalls == 0).Select(pass => pass.CpuTimeToRecord),
                Is.Not.Empty.And.All.EqualTo(TimeSpan.Zero),
                "a pass that drew nothing was begun all the same");
            Assert.That(
                passes.Sum(pass => pass.CpuTimeToRecord.Ticks),
                Is.LessThanOrEqualTo(report.CpuTimeToSubmit.Ticks),
                "the passes are recorded inside the frame's own CPU time");
        });
    }

    [Test]
    public void EndFrame_AfterAFrameOfSprites_ReportsTheFramesTotalsAndItsTargetsPixelSize()
    {
        var report = FrameOfSpritesInEveryDrawingPass();

        Assert.Multiple(() =>
        {
            Assert.That(report.DrawCalls, Is.EqualTo(5));
            Assert.That(report.Batches, Is.EqualTo(5));
            Assert.That(report.SpritesDrawn, Is.EqualTo(6));
            Assert.That(report.SpritesSkipped, Is.Zero);
            Assert.That(report.TargetWidth, Is.EqualTo(TargetWidth));
            Assert.That(report.TargetHeight, Is.EqualTo(TargetHeight));
        });
    }

    [Test]
    public void EndFrame_AfterAFrameOfSprites_ReportsACpuTimeToSubmitInsideTheFrameTime()
    {
        FrameOfSpritesInEveryDrawingPass();
        _renderer.WaitForSubmittedFrames();
        var report = FrameOfSpritesInEveryDrawingPass();

        _renderer.WaitForSubmittedFrames();
        Assert.That(report.CompletedFrame, Is.EqualTo(report.SubmittedFrame));
        Assert.Multiple(() =>
        {
            Assert.That(report.CpuTimeToSubmit, Is.GreaterThan(TimeSpan.Zero));
            Assert.That(report.FrameTime, Is.GreaterThan(report.CpuTimeToSubmit));
        });
    }

    // Slow, not because it is long but because a quarter second of deliberate idling plus four frames on a
    // loaded build server comes close enough to the fast tier's 1 s ceiling to go red on the machine rather
    // than on the renderer. The full gate and CI run it; the TDD loop has no use for it.
    [Test]
    [Category("Slow")]
    public void EndFrame_WhenTheFrameBeforeItWasLongAgo_CountsTheWholeIntervalBetweenThemAsTheFrameTime()
    {
        var beforeTheFirstTwoFrames = Stopwatch.GetTimestamp();
        FrameOfSpritesInEveryDrawingPass();
        _renderer.WaitForSubmittedFrames();
        var unhurried = CompletedSpriteTime();
        var theFirstTwoFrames = Stopwatch.GetElapsedTime(beforeTheFirstTwoFrames);
        var idleStarted = Stopwatch.GetTimestamp();
        SpinWait.SpinUntil(() => Stopwatch.GetElapsedTime(idleStarted) >= Delay);

        var beforeTheLastTwoFrames = Stopwatch.GetTimestamp();
        var delayed = CompletedSpriteTime();
        var after = CompletedSpriteTime();
        var theLastTwoFrames = Stopwatch.GetElapsedTime(beforeTheLastTwoFrames);

        // A frame time is the interval between the GPU finishing one frame and finishing the next, so a frame
        // thread that idled reports the whole idle; a submit-to-finish duration would not. It is that one
        // interval and nothing carried forward, so each of the other two reports fits inside the span this
        // test itself drove its frames in, and neither span holds any idling: a running total would put the
        // quarter second into the frame after the delayed one as well. Only the deliberate idle is held to the
        // clock, and load can only make that one longer; every other figure here is a span this test measured
        // around the frames it drove, which load lifts together with the report inside it.
        Assert.Multiple(() =>
        {
            Assert.That(delayed, Is.GreaterThanOrEqualTo(Delay));
            Assert.That(unhurried, Is.LessThanOrEqualTo(theFirstTwoFrames));
            Assert.That(after, Is.LessThanOrEqualTo(theLastTwoFrames));
        });
    }

    [Test]
    public void EndFrame_OfTheFirstFrameARendererRuns_CountsThatFramesOwnSpanAsTheFrameTime()
    {
        using var renderer = new Renderer(_app, new RendererSettings(1, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        using var target = renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);

        renderer.BeginFrame(target, new Rgba(32, 64, 128, 255), clears: 1);
        var report = renderer.EndFrame();

        Assert.That(report.CompletedFrame, Is.Zero);
        Assert.That(report.FrameTime, Is.EqualTo(TimeSpan.Zero));
        renderer.WaitForSubmittedFrames();
        Assert.That(report.CompletedFrame, Is.EqualTo(1));

        // There is no frame before the first, so its own start stands in for the previous frame's finish.
        Assert.Multiple(() =>
        {
            Assert.That(report.FrameTime, Is.GreaterThan(TimeSpan.Zero));
            Assert.That(report.FrameTime, Is.GreaterThan(report.CpuTimeToSubmit));
        });
    }

    [Test]
    public void Observation_OfEveryRetiredFrame_IsNoLongerThanThatFrameTimeAndSumsOverThePass()
    {
        using var renderer = new Renderer(_app, new RendererSettings(3, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        using var target = renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        var total = TimeSpan.Zero;
        var longest = TimeSpan.Zero;
        var frames = 6;
        FrameReport? last = null;
        for (var frame = 1; frame <= frames; frame++)
        {
            renderer.BeginFrame(target, White, clears: 1);
            var report = renderer.EndFrame();
            last = report;
            renderer.WaitForSubmittedFrames();
            var observation = report.Observation;
            total += observation.Delay;
            longest = observation.Delay > longest ? observation.Delay : longest;
            // The watcher only starts on a frame once it has seen the frame before it, so whatever the
            // observer adds is inside the frame time it would inflate.
            Assert.Multiple(() =>
            {
                Assert.That(observation.Frames, Is.EqualTo(frame), $"Frame {frame}");
                Assert.That(observation.Delay, Is.GreaterThanOrEqualTo(TimeSpan.Zero), $"Frame {frame}");
                Assert.That(observation.Delay, Is.LessThanOrEqualTo(report.FrameTime), $"Frame {frame}");
                Assert.That(observation.Total, Is.EqualTo(total), $"Frame {frame}");
                Assert.That(observation.Longest, Is.EqualTo(longest), $"Frame {frame}");
            });
        }

        TestContext.Out.WriteLine($"observation delay (us) mean {total.TotalMicroseconds / frames:F2}, longest {longest.TotalMicroseconds:F2}");
        Assert.That(total, Is.GreaterThan(TimeSpan.Zero));
        Assert.That(last!.Observation.Mean, Is.EqualTo(total / frames));
    }

    [Test]
    public void CompletedFrameTime_OfAPipelinedFrame_IsTheWholeSpanBetweenItsOwnObservedCompletions()
    {
        // A measuring pass reads each frame's interval by that frame's own number, because a completion
        // arrives long after its submission (work/m4-d3d12-frame-budget/progress.md, T4). Each interval is
        // the whole span between the stamps the watcher took, so the delay it reports for a frame is inside
        // that frame's time and is never taken out of it to make a budget.
        using var renderer = new Renderer(
            _app,
            new RendererSettings(RendererSettings.MostFramesInFlight, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame),
            _log);
        using var target = renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);
        FrameReport? last = null;
        for (var frame = 1; frame <= RendererSettings.MostFramesInFlight; frame++)
        {
            renderer.BeginFrame(target, White, clears: 1);
            last = renderer.EndFrame();
        }

        renderer.WaitForSubmittedFrames();

        Assert.Multiple(() =>
        {
            for (var frame = 2; frame <= RendererSettings.MostFramesInFlight; frame++)
            {
                Assert.That(
                    renderer.CompletedFrameTime(frame),
                    Is.EqualTo(Stopwatch.GetElapsedTime(
                        renderer.CompletedTimestamp(frame - 1), renderer.CompletedTimestamp(frame))),
                    $"Frame {frame}");
            }

            Assert.That(last!.Observation.Frames, Is.EqualTo(RendererSettings.MostFramesInFlight));

            // Not a positive delay: a completion the watcher saw inside one stamp of the performance counter
            // reports none, which a CI machine did (work/m4-frame-bench/progress.md, T3). That the delays are
            // really measured is the sum over many frames above, where a clock tick is certain to fall.
            Assert.That(last.Observation.Delay, Is.GreaterThanOrEqualTo(TimeSpan.Zero));
            Assert.That(last.Observation.Delay, Is.LessThanOrEqualTo(last.FrameTime));
        });
    }

    [Test]
    public void WaitedForAFrameInFlight_OnTheFirstFrameOfARenderer_IsNoWaitAtAll()
    {
        // Nothing is in flight before the first frame, so its CPU frame holds no wait for the GPU: the
        // number a nightly run subtracts from the CPU frame has to be zero where there was nothing to wait
        // for, or every such frame reads as faster than it was (work/m4-frame-bench/goal.md, nightly CPU
        // statistics).
        using var renderer = new Renderer(
            _app,
            new RendererSettings(
                RendererSettings.FewestFramesInFlight, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame),
            _log);
        using var target = renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);

        renderer.BeginFrame(target, White, clears: 1);
        var report = renderer.EndFrame();

        Assert.That(report.WaitedForAFrameInFlight, Is.EqualTo(TimeSpan.Zero));
    }

    [Test]
    public void WaitedForTheWindowsNextImage_OnAFrameDrawnIntoAPictureOfItsOwn_IsNoWaitAtAll()
    {
        // Only a window makes a frame wait on a display. A frame with no window must charge nothing for it,
        // or every offscreen frame a run judges would read as having been held up by a screen it never had
        // (work/even-frames/goal.md, "A late frame says why").
        using var renderer = new Renderer(
            _app,
            new RendererSettings(
                RendererSettings.FewestFramesInFlight, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame),
            _log);
        using var target = renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);

        renderer.BeginFrame(target, White, clears: 1);
        var report = renderer.EndFrame();

        Assert.That(report.WaitedForTheWindowsNextImage, Is.EqualTo(TimeSpan.Zero));
    }

    [Test]
    public void SpentInsideTheSubmission_OfAnyFrame_IsSomeOfTheCpuTimeItTookToSubmit()
    {
        // A run that judges the engine's own frame takes this span out of the CPU frame, because a window's
        // pacing blocks inside the submission. It must therefore be a part of the frame and never the whole
        // of it: a report that charged the frame's drawing to its submission would hide that drawing from
        // every judged time (work/moment-report-frame/progress.md, T6).
        using var renderer = new Renderer(
            _app,
            new RendererSettings(
                RendererSettings.FewestFramesInFlight, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame),
            _log);
        using var target = renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);

        renderer.BeginFrame(target, White, clears: 1);
        var report = renderer.EndFrame();

        Assert.Multiple(() =>
        {
            Assert.That(report.SpentInsideTheSubmission, Is.GreaterThan(TimeSpan.Zero));
            Assert.That(report.SpentInsideTheSubmission, Is.LessThanOrEqualTo(report.CpuTimeToSubmit));
        });
    }

    [Test]
    [Category("Slow")]
    public void WaitedForAFrameInFlight_WithOneFrameInFlightAndHeavyGpuWork_IsTheWaitTheCpuTimeToSubmitLeavesOut()
    {
        // With one frame allowed in flight, every frame after the first blocks in BeginFrame until the frame
        // before it has completed, and that block is GPU time charged to the CPU frame. A nightly run on a
        // software driver judges the CPU frame less this wait, so the renderer has to report it and keep it
        // out of its own CPU time to submit (goal.md, "Judge CPU frame-start-to-submit statistics").
        using var renderer = new Renderer(
            _app,
            new RendererSettings(
                RendererSettings.FewestFramesInFlight, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame),
            _log);
        using var target = renderer.CreateOffscreenTarget(OverdrawnSide, OverdrawnSide);
        OverdrawnFrame(target, renderer);

        var beforeTheSecond = Stopwatch.GetTimestamp();
        var second = OverdrawnFrame(target, renderer);
        var wholeFrame = Stopwatch.GetElapsedTime(beforeTheSecond);
        var waited = second.WaitedForAFrameInFlight;
        var cpu = second.CpuTimeToSubmit;

        TestContext.Out.WriteLine(
            $"waited {waited.TotalMilliseconds:F3} ms for the frame in flight, CPU to submit {cpu.TotalMilliseconds:F3} ms, the whole frame {wholeFrame.TotalMilliseconds:F3} ms");
        Assert.Multiple(() =>
        {
            Assert.That(waited, Is.GreaterThan(TimeSpan.Zero));

            // The wait and the CPU time to submit are two parts of the one frame and not the same part twice,
            // so together they fit in the span this test drove the frame in. A CPU time that still held the
            // wait would be nearly the whole span by itself and the two would not fit. Which of the two is the
            // larger is the machine's business and not the renderer's: on a busy PC the recording of 300
            // overdraws has run longer than the wait (progress.md, T18).
            Assert.That(waited + cpu, Is.LessThanOrEqualTo(wholeFrame));
        });
    }

    [Test]
    public void ToJson_OfAFrameReport_IsOneObjectThatParsesBackIntoEveryField()
    {
        var report = FrameOfSpritesInEveryDrawingPass();
        var frameTime = report.FrameTime.TotalMilliseconds;
        var cpuTime = report.CpuTimeToSubmit.TotalMilliseconds;

        var json = report.ToJson();
        using var parsed = JsonDocument.Parse(json);

        // Written out so a run's log shows the shape an agent reads, not only that it parsed.
        TestContext.Out.WriteLine(json);

        var root = parsed.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(root.ValueKind, Is.EqualTo(JsonValueKind.Object));
            Assert.That(root.GetProperty("frameTimeMilliseconds").GetDouble(), Is.EqualTo(frameTime).Within(1e-9));
            Assert.That(root.GetProperty("cpuTimeToSubmitMilliseconds").GetDouble(), Is.EqualTo(cpuTime).Within(1e-9));
            Assert.That(
                root.GetProperty("waitedForAFrameInFlightMilliseconds").GetDouble(),
                Is.EqualTo(report.WaitedForAFrameInFlight.TotalMilliseconds).Within(1e-9));
            Assert.That(
                root.GetProperty("waitedForTheWindowsNextImageMilliseconds").GetDouble(),
                Is.EqualTo(report.WaitedForTheWindowsNextImage.TotalMilliseconds).Within(1e-9));
            Assert.That(
                root.GetProperty("spentInsideTheSubmissionMilliseconds").GetDouble(),
                Is.EqualTo(report.SpentInsideTheSubmission.TotalMilliseconds).Within(1e-9));
            var observation = root.GetProperty("fenceObservation");
            Assert.That(observation.GetProperty("frames").GetInt64(), Is.EqualTo(report.Observation.Frames));
            Assert.That(observation.GetProperty("delayMilliseconds").GetDouble(),
                Is.EqualTo(report.Observation.Delay.TotalMilliseconds).Within(1e-9));
            Assert.That(observation.GetProperty("meanDelayMilliseconds").GetDouble(),
                Is.EqualTo(report.Observation.Mean.TotalMilliseconds).Within(1e-9));
            Assert.That(observation.GetProperty("longestDelayMilliseconds").GetDouble(),
                Is.EqualTo(report.Observation.Longest.TotalMilliseconds).Within(1e-9));
            Assert.That(root.GetProperty("targetWidth").GetInt32(), Is.EqualTo(TargetWidth));
            Assert.That(root.GetProperty("targetHeight").GetInt32(), Is.EqualTo(TargetHeight));
            Assert.That(root.GetProperty("drawCalls").GetInt32(), Is.EqualTo(5));
            Assert.That(root.GetProperty("batches").GetInt32(), Is.EqualTo(5));
            Assert.That(root.GetProperty("spritesDrawn").GetInt32(), Is.EqualTo(6));
            Assert.That(root.GetProperty("spritesSkipped").GetInt32(), Is.Zero);
            Assert.That(
                root.GetProperty("passes").EnumerateArray().Select(pass => pass.GetProperty("pass").GetString()),
                Is.EqualTo(PassNamesInOrder));
            Assert.That(
                root.GetProperty("passes").EnumerateArray().Select(pass => pass.GetProperty("drawCalls").GetInt32()),
                Is.EqualTo(DrawCallsPerPass));
            Assert.That(
                root.GetProperty("passes").EnumerateArray().Select(pass => pass.GetProperty("batches").GetInt32()),
                Is.EqualTo(BatchesPerPass));
            Assert.That(
                root.GetProperty("passes").EnumerateArray().Select(pass => pass.GetProperty("spritesDrawn").GetInt32()),
                Is.EqualTo(SpritesPerPass));
            Assert.That(
                root.GetProperty("passes").EnumerateArray()
                    .Select(pass => pass.GetProperty("cpuTimeToRecordMilliseconds").GetDouble()),
                Is.EqualTo(report.Passes.ToArray().Select(pass => pass.CpuTimeToRecord.TotalMilliseconds)));
        });
    }

    [Test]
    public void ToJson_OfAFrameReport_NamesTheBackendAndTheDeviceTheFrameWasDrawnOn()
    {
        var report = FrameOfSpritesInEveryDrawingPass();

        using var parsed = JsonDocument.Parse(report.ToJson());

        var root = parsed.RootElement;
        Assert.Multiple(() =>
        {
            // The acceptance run of a drawn benchmark row has to show which driver drew it, and the only
            // report a drawn row writes is this one (work/m4-d3d12-frame-budget/goal.md, *Visibility*).
            Assert.That(root.GetProperty("backend").GetString(), Is.EqualTo(_app.GpuBackend));
            Assert.That(root.GetProperty("device").GetString(), Is.EqualTo(_app.GpuDevice));
            Assert.That(_app.GpuBackend, Is.Not.Null.And.Not.Empty);
        });
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void EndFrame_FrameAfterFrameWithTheReportReadAndNoJsonAsked_AllocatesNothing(int depth)
    {
        using var renderer = new Renderer(_app, new RendererSettings(depth, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        // The report is read every frame, so a frame that built its JSON, or a report object of its own,
        // would be caught here: the JSON is written only where ToJson is called. The frame's two waits are
        // read as well, so timing them never costs a frame a boxed TimeSpan either.
        var drawn = 0;
        var waited = TimeSpan.Zero;
        var allocated = Allocation.Measure(
            warmUpRuns: 4,
            measuredRuns: 16,
            _ =>
            {
                var report = FrameOfSpritesInEveryDrawingPass(renderer);
                if (report.CompletedFrame > 0)
                {
                    renderer.CompletedFrameTime(report.CompletedFrame);
                }
                drawn += report.SpritesDrawn + report.Passes[(int)RenderPass.Ui].DrawCalls + report.TargetWidth;
                waited += report.WaitedForAFrameInFlight + report.WaitedForTheWindowsNextImage;
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(drawn, Is.Positive);
            Assert.That(waited, Is.GreaterThanOrEqualTo(TimeSpan.Zero));
        });
    }

    [Test]
    [Category("Slow")]
    public void EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime()
    {
        // More than double the blended pixels of the original workload while keeping the same CPU work.
        const int AtLeastTimesTheCpuTime = 8;
        using var overdrawn = _renderer.CreateOffscreenTarget(OverdrawnSide, OverdrawnSide);

        var heavy = TheQuietestOverdrawnFrame(overdrawn);

        Assert.That(
            heavy.FrameMilliseconds,
            Is.GreaterThan(AtLeastTimesTheCpuTime * heavy.CpuMilliseconds));
    }

    // The quietest of several overdrawn frames, as the two times the factor above is read from. The GPU's
    // part of this frame does not move on a busy machine, but the CPU's own part does: it was measured at
    // 0.14 ms when the factor was chosen and read 0.30 and 0.33 ms in two full gates on the owner's PC while
    // he was using it, which made the frame look only 7 times its CPU part and reddened the gate over a
    // renderer that was working (work/m3-acceptance/questions.md, A5). The smallest of several readings is
    // the estimator for a time inflated by other work, so the measurement moves and the factor does not.
    private (double FrameMilliseconds, double CpuMilliseconds) TheQuietestOverdrawnFrame(OffscreenTarget target)
    {
        // The first frame has no frame before it to measure against, so it is drawn and thrown away.
        OverdrawnFrame(target, _renderer);
        _renderer.WaitForSubmittedFrames();
        var quietest = (FrameMilliseconds: 0.0, CpuMilliseconds: double.MaxValue);
        for (var reading = 0; reading < OverdrawnReadings; reading++)
        {
            // Read out as each frame ends: the renderer hands back the same report object every frame.
            var frame = OverdrawnFrame(target, _renderer);
            _renderer.WaitForSubmittedFrames();
            Assert.That(frame.CompletedFrame, Is.EqualTo(frame.SubmittedFrame));
            var cpu = frame.CpuTimeToSubmit.TotalMilliseconds;

            // Written out whether the test passes or not: these are the evidence for the factor above.
            TestContext.Out.WriteLine(
                $"{Overdraws} sprites over {target.Width}x{target.Height}: frame {frame.FrameTime.TotalMilliseconds:F3} ms, CPU to submit {cpu:F3} ms");
            if (cpu < quietest.CpuMilliseconds)
            {
                quietest = (frame.FrameTime.TotalMilliseconds, cpu);
            }
        }

        return quietest;
    }

    private TimeSpan CompletedSpriteTime()
    {
        var report = FrameOfSpritesInEveryDrawingPass();
        _renderer.WaitForSubmittedFrames();
        return report.FrameTime;
    }

    // A frame whose three drawing passes each draw a different number of sprites in a different number of
    // batches: the scene one sprite, the overlays two of one texture (one batch), the interface three that
    // change texture every time (three batches). Each covers a quarter of the target.
    private FrameReport FrameOfSpritesInEveryDrawingPass() => FrameOfSpritesInEveryDrawingPass(_renderer);

    private FrameReport FrameOfSpritesInEveryDrawingPass(Renderer renderer)
    {
        var pointSampled = new Material(TextureFilter.Nearest);
        renderer.BeginFrame(_target, new Rgba(32, 64, 128, 255), clears: 1);
        foreach (var pass in DrawingPasses)
        {
            renderer.UseCamera(pass, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        }

        renderer.DrawSprite(RenderPass.Scene, _white, pointSampled, FillingAQuarter());
        renderer.DrawSprite(RenderPass.Overlays, _white, pointSampled, FillingAQuarter());
        renderer.DrawSprite(RenderPass.Overlays, _white, pointSampled, FillingAQuarter());
        renderer.DrawSprite(RenderPass.Ui, _white, pointSampled, FillingAQuarter());
        renderer.DrawSprite(RenderPass.Ui, _grey, pointSampled, FillingAQuarter());
        renderer.DrawSprite(RenderPass.Ui, _white, pointSampled, FillingAQuarter());
        return renderer.EndFrame();
    }

    // Every sprite covers the whole target, so the GPU blends every pixel once per sprite while the CPU does
    // nothing but record them, all in one batch.
    private FrameReport OverdrawnFrame(OffscreenTarget target, Renderer renderer)
    {
        renderer.BeginFrame(target, new Rgba(32, 64, 128, 255), clears: 1);
        renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(target.Width, target.Height));
        var wholeTarget = new Sprite(
            Vector2.Zero, new Vector2(target.Width, target.Height), new TexelRect(0, 0, 1, 1), White);
        for (var sprite = 0; sprite < Overdraws; sprite++)
        {
            renderer.DrawSprite(RenderPass.Scene, _white, new Material(TextureFilter.Nearest), wholeTarget);
        }

        return renderer.EndFrame();
    }

    private static Sprite FillingAQuarter() =>
        new(Vector2.Zero, new Vector2(TargetWidth / 2f, TargetHeight / 2f), new TexelRect(0, 0, 1, 1), White);
}
