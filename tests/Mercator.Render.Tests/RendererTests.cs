// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

// SDL's state is process-wide and one App may exist at a time, so this fixture never runs beside another. It
// shares one App and one renderer: creating a GPU device was seen to take seconds on a loaded PC, and the
// fixture's set-up does not count towards a fast test's 1 s.
[NonParallelizable]
public class RendererTests
{
    // Three sizes a frame's geometry must survive: one pixel, an odd width whose rows are not a multiple of
    // the 256 bytes Direct3D 12 wants on older hardware, and a square.
    private const int OddWidth = 1001;
    private const int OddHeight = 37;

    // The size the engine's frame budget is stated at.
    private const int FullWidth = 2560;
    private const int FullHeight = 1440;

    // These fixtures draw no sprite or one, so the frame's sprite buffers stay small.
    private const int SpritesPerFrame = 1;

    private App _app;
    private MemoryStream _logLines;
    private JsonLinesLog _log;
    private Renderer _renderer;

    [OneTimeSetUp]
    public void CreateTheAppAndTheRenderer()
    {
        try
        {
            _app = new App();
            _logLines = new MemoryStream();
            _log = new JsonLinesLog(_logLines, world: 0, LogLevel.Information);
            _renderer = new Renderer(_app, new RendererSettings(RendererSettings.DefaultFramesInFlight, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        }
        catch
        {
            DisposeTheRendererTheLogAndTheApp();
            throw;
        }
    }

    [OneTimeTearDown]
    public void DisposeTheRendererTheLogAndTheApp()
    {
        try
        {
            try
            {
                _renderer?.Dispose();
            }
            finally
            {
                _log?.Dispose();
                _logLines?.Dispose();
            }
        }
        finally
        {
            _app?.Dispose();
        }
    }

    // Two colours, each with four different channel values: a buffer left over from the other case, a zeroed
    // one, or channels in another order cannot pass. One clear and three: a frame that left a pass out would
    // keep the colour the target held before.
    [TestCase(1, 1, 1)]
    [TestCase(OddWidth, OddHeight, 1)]
    [TestCase(256, 256, 3)]
    public void EndFrame_AfterAFrameThatOnlyClears_ReadsBackTheClearColourInEveryPixel(int width, int height, int clears)
    {
        using var target = _renderer.CreateOffscreenTarget(width, height);
        var pixels = new byte[width * height * OffscreenTarget.BytesPerPixel];

        // Another colour first, so a frame that drew nothing cannot pass.
        _renderer.BeginFrame(target, new Rgba(200, 100, 50, 25), clears: 1);
        _renderer.EndFrame();
        _renderer.BeginFrame(target, new Rgba(32, 64, 128, 255), clears);
        _renderer.EndFrame();
        target.ReadPixels(pixels);

        Assert.That(Pixels.CountOtherThan(pixels, 32, 64, 128, 255), Is.Zero);
    }

    // A frame's fence is SDL's own way of knowing the frame is over: its Direct3D 12 backend reads the fence
    // of every submitted command buffer when the next one is submitted, and a fence this renderer has already
    // released has gone back to SDL's pool, where the next submission resets it to unsignalled. SDL then
    // never recognises that frame as finished, keeps its command buffer and everything it drew with, and a
    // driver that keeps its pictures in main memory runs out of it (progress.md, T11). So a finished frame's
    // fence is kept until the submission after it.
    [Test]
    public void EndFrame_AfterTheFramesBeforeItFinished_ReleasesTheirFencesOnlyWithItsOwnSubmission()
    {
        using var target = _renderer.CreateOffscreenTarget(OddWidth, OddHeight);

        // A fence the watcher is asking about is held longer (FenceWatcherTests), so here it asks about none.
        var watcherMayGoOn = new ManualResetEventSlim();
        _renderer.BeforeWatching = watcherMayGoOn.Wait;
        for (var frame = 0; frame < RendererSettings.DefaultFramesInFlight + 1; frame++)
        {
            _renderer.BeginFrame(target, new Rgba(0, 0, 0, 255), clears: 1);
            _renderer.EndFrame();
        }

        _renderer.WaitForSubmittedFrames();
        var held = _renderer.HeldFinishedFences;
        _renderer.BeginFrame(target, new Rgba(0, 0, 0, 255), clears: 1);
        _renderer.EndFrame();
        var heldAfterwards = _renderer.HeldFinishedFences;
        watcherMayGoOn.Set();

        Assert.Multiple(() =>
        {
            Assert.That(held, Is.GreaterThan(0), "a finished frame's fence is held for the next submission");
            Assert.That(heldAfterwards, Is.Zero, "the next submission releases what was held");
        });
    }

    [Test]
    [Category("Slow")]
    public void EndFrame_OfA2560By1440TargetThatOnlyClears_ReadsBackTheClearColourInEveryPixel()
    {
        using var target = _renderer.CreateOffscreenTarget(FullWidth, FullHeight);
        var pixels = new byte[FullWidth * FullHeight * OffscreenTarget.BytesPerPixel];

        _renderer.BeginFrame(target, new Rgba(32, 64, 128, 255), clears: 1);
        _renderer.EndFrame();
        target.ReadPixels(pixels);

        Assert.That(Pixels.CountOtherThan(pixels, 32, 64, 128, 255), Is.Zero);
    }

    [Test]
    public void CreateOffscreenTarget_OfTheSizeItWasAskedFor_GivesATargetOfThatSize()
    {
        using var target = _renderer.CreateOffscreenTarget(OddWidth, OddHeight);

        Assert.That((target.Width, target.Height), Is.EqualTo((OddWidth, OddHeight)));
    }

    // The limit has to leave room for the size the engine's own frame budget is stated at, or no game could
    // draw a frame at it.
    [Test]
    public void MaxTargetSize_OfARenderer_LeavesRoomForTheSizeTheFrameBudgetIsStatedAt()
    {
        Assert.That(_renderer.MaxTargetSize, Is.GreaterThanOrEqualTo(FullWidth));
    }

    [TestCase(0, OddHeight)]
    [TestCase(OddWidth, 0)]
    [TestCase(-1, OddHeight)]
    [TestCase(OddWidth, -1)]
    public void CreateOffscreenTarget_WithASideOfZeroOrBelow_ThrowsNamingTheSizeAndTheLimit(int width, int height)
    {
        Assert.That(
            () => _renderer.CreateOffscreenTarget(width, height),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message
                .Contains($"{width} by {height}").And.Message
                .Contains($"{_renderer.MaxTargetSize}"));
    }

    [Test]
    public void CreateOffscreenTarget_OverTheSizeLimit_ThrowsNamingTheSizeAndTheLimit()
    {
        var tooLong = _renderer.MaxTargetSize + 1;

        Assert.That(
            () => _renderer.CreateOffscreenTarget(tooLong, OddHeight),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message
                .Contains($"{tooLong} by {OddHeight}").And.Message
                .Contains($"{_renderer.MaxTargetSize}"));
    }

    [Test]
    public void Create_OfARenderer_LogsTheBackendAndTheGpuItChose()
    {
        // The line the fixture's own renderer wrote when it was created, read back from the log's stream.
        Assert.That(
            MessagesLogged(),
            Has.One.Contains(_app.GpuBackend).And.One.Contains(_app.GpuDevice));
    }

    // Both kinds of picture the renderer makes are judged against the same limit, and both refusals say
    // which kind, the size asked for and the limit, so an agent reading the log sees why.
    [Test]
    public void CreateTexture_OverTheSizeLimit_LogsThatItWasATextureWithTheSizeAndTheLimit()
    {
        var tooLong = _renderer.MaxTargetSize + 1;

        Assert.That(() => _renderer.CreateTexture(tooLong, 1, Array.Empty<byte>()), Throws.Exception);

        var logged = MessagesLogged();
        foreach (var message in logged)
        {
            TestContext.Out.WriteLine(message);
        }

        // One line that names both, rather than two lines: other cases of the fixture have refused targets
        // at the same limit, and the kind is what tells this refusal from theirs.
        Assert.That(
            logged,
            Has.One.Contains($"texture of {tooLong} by 1").And.Contains($"limit is {_renderer.MaxTargetSize} pixels"));
    }

    [Test]
    public void CreateOffscreenTarget_OverTheSizeLimit_LogsTheSizeAndTheLimit()
    {
        var tooLong = _renderer.MaxTargetSize + 1;

        Assert.That(() => _renderer.CreateOffscreenTarget(tooLong, OddHeight), Throws.Exception);

        Assert.That(
            MessagesLogged(),
            Has.One.Contains($"{tooLong} by {OddHeight}")
                .And.One.Contains($"limit is {_renderer.MaxTargetSize} pixels"));
    }

    // SDL documents 1 to 3 and was seen to accept 99 without complaint, so the renderer judges the range.
    [TestCase(-1)]
    [TestCase(0)]
    [TestCase(4)]
    [TestCase(99)]
    public void Create_WithFramesInFlightOutsideWhatSdlAllows_ThrowsNamingTheNumberAndTheRange(int framesInFlight)
    {
        Assert.That(
            () => new Renderer(_app, new RendererSettings(framesInFlight, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message
                .Contains($"{framesInFlight}").And.Message.Contains("between 1 and 3 frames in flight"));
    }

    // The order holds on any machine: the stamps are readings of one clock that never runs backwards.
    [Test]
    public void EndFrame_OfAFrameThatOnlyClears_CountsItsCpuTimeToSubmitInsideTheCallItself()
    {
        using var target = _renderer.CreateOffscreenTarget(16, 16);

        var before = Stopwatch.GetTimestamp();
        _renderer.BeginFrame(target, new Rgba(32, 64, 128, 255), clears: 1);
        var frame = _renderer.EndFrame();
        var wholeCall = Stopwatch.GetElapsedTime(before);

        // The CPU's part of the frame is measured inside the frame, so it is real and it is a part of what the
        // two calls together took.
        Assert.That(frame.CpuTimeToSubmit, Is.GreaterThan(TimeSpan.Zero).And.LessThan(wholeCall));
    }

    [Test]
    public void BeginFrame_WhileAFrameIsRunning_ThrowsInvalidOperation()
    {
        using var target = _renderer.CreateOffscreenTarget(16, 16);
        _renderer.BeginFrame(target, new Rgba(32, 64, 128, 255), clears: 1);

        try
        {
            Assert.That(
                () => _renderer.BeginFrame(target, new Rgba(32, 64, 128, 255), clears: 1),
                Throws.InstanceOf<InvalidOperationException>());
        }
        finally
        {
            _renderer.EndFrame();
        }
    }

    [Test]
    public void EndFrame_WithNoFrameRunning_ThrowsInvalidOperation()
    {
        Assert.That(() => _renderer.EndFrame(), Throws.InstanceOf<InvalidOperationException>());
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void BeginFrame_WithoutAClear_ThrowsArgumentOutOfRange(int clears)
    {
        using var target = _renderer.CreateOffscreenTarget(16, 16);

        Assert.That(
            () => _renderer.BeginFrame(target, new Rgba(32, 64, 128, 255), clears),
            Throws.InstanceOf<ArgumentOutOfRangeException>());
    }

    [TestCase(1, false)]
    [TestCase(2, false)]
    [TestCase(3, false)]
    [TestCase(1, true)]
    [TestCase(2, true)]
    public void Frame_AfterFrameOnTheSameTarget_AllocatesNothing(int depth, bool traced)
    {
        using var renderer = new Renderer(_app, new RendererSettings(depth, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        // Few, because a frame is slow where the GPU is software: on the Windows build server 72 frames took
        // 1.1 to 1.4 s inside a loaded gate, over a fast test's 1 s. Nothing is lost: over 10,000 frames only
        // the very first allocated, on Direct3D 12 and on Vulkan (work/m4-gpu-spike/progress.md, T4).
        const int WarmUpFrames = 4;
        const int MeasuredFrames = 16;
        using var target = renderer.CreateOffscreenTarget(160, 90);
        var pixels = new byte[160 * 90 * OffscreenTarget.BytesPerPixel];
        // A traced frame stamps five timestamps into arrays the trace already holds, so it allocates nothing.
        renderer.Fences = traced ? new FenceTrace(WarmUpFrames + MeasuredFrames) : null;

        // The frame's blue is its number, so every frame's pixels differ from the frame before.
        var allocated = Allocation.Measure(
            WarmUpFrames,
            MeasuredFrames,
            frame =>
            {
                renderer.BeginFrame(target, new Rgba(32, 64, (byte)frame, 255), clears: 2);
                renderer.EndFrame();
                target.ReadPixels(pixels);
            });

        Assert.That(allocated, Is.Zero);

        // The last frame's pixels: proof the measured loop really drew and read back.
        Assert.That(Pixels.CountOtherThan(pixels, 32, 64, WarmUpFrames + MeasuredFrames - 1, 255), Is.Zero);
    }

    // Where a frame's time goes between the hand-over and the engine seeing it finish, at the two queue depths
    // the host rows are measured at (work/m4-d3d12-frame-budget, T2).
    [TestCase(1)]
    [TestCase(2)]
    public void Frame_WithAFenceTrace_StampsSubmitPollAndWatcherForEveryFrame(int depth)
    {
        const int Frames = 8;
        using var renderer = new Renderer(_app, new RendererSettings(depth, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        var fences = new FenceTrace(Frames);
        renderer.Fences = fences;
        using var target = renderer.CreateOffscreenTarget(160, 90);
        DrainEveryFrame(renderer, target, Frames);

        using var json = JsonDocument.Parse(fences.ToJson());
        var rows = json.RootElement.GetProperty("frames").EnumerateArray().ToArray();

        Assert.That(fences.Stamped, Is.EqualTo(Frames));
        Assert.That(rows.Select(row => row.GetProperty("frame").GetInt32()), Is.EqualTo(Enumerable.Range(1, Frames)));
        Assert.That(rows.Select(row => row.GetProperty("startMilliseconds").GetDouble()), Is.Ordered);
        Assert.That(rows.Select(row => row.GetProperty("completeMilliseconds").GetDouble()), Is.Ordered);
        Assert.That(rows.Select(row => row.GetProperty("acquireMilliseconds").GetDouble()), Is.All.GreaterThanOrEqualTo(0));
        Assert.That(rows.Select(row => row.GetProperty("recordMilliseconds").GetDouble()), Is.All.GreaterThanOrEqualTo(0));
        Assert.That(rows.Select(row => row.GetProperty("submitMilliseconds").GetDouble()), Is.All.GreaterThanOrEqualTo(0));
        Assert.That(rows.Select(row => row.GetProperty("executeMilliseconds").GetDouble()), Is.All.GreaterThanOrEqualTo(0));
    }

    // Which call in the frame spends the record span, so T3 can aim a remedy at one of them rather than at
    // "recording" as a whole (work/m4-d3d12-frame-budget, T3).
    [Test]
    public void Frame_WithAFenceTrace_SplitsTheRecordSpanAcrossQueueingUploadsSpritesAndPasses()
    {
        const int Frames = 4;
        using var renderer = new Renderer(_app, new RendererSettings(2, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        var fences = new FenceTrace(Frames);
        renderer.Fences = fences;
        using var target = renderer.CreateOffscreenTarget(160, 90);
        DrainEveryFrame(renderer, target, Frames);

        using var json = JsonDocument.Parse(fences.ToJson());
        var rows = json.RootElement.GetProperty("frames").EnumerateArray().ToArray();
        double Span(JsonElement row, string name) => row.GetProperty(name).GetDouble();

        Assert.That(rows.Select(row => Span(row, "queueMilliseconds")), Is.All.GreaterThanOrEqualTo(0));
        Assert.That(rows.Select(row => Span(row, "uploadMilliseconds")), Is.All.GreaterThanOrEqualTo(0));
        Assert.That(rows.Select(row => Span(row, "spriteMilliseconds")), Is.All.GreaterThanOrEqualTo(0));
        Assert.That(rows.Select(row => Span(row, "passMilliseconds")), Is.All.GreaterThanOrEqualTo(0));
        Assert.That(
            rows.Select(row =>
                Span(row, "queueMilliseconds") + Span(row, "uploadMilliseconds")
                + Span(row, "spriteMilliseconds") + Span(row, "passMilliseconds")),
            Is.EqualTo(rows.Select(row => Span(row, "recordMilliseconds"))).Within(0.001));
    }

    // Which of the calls a pass is made of spends the pass span: beginning the pass, the draws inside it, or
    // ending it (work/m4-d3d12-frame-budget, T3).
    [Test]
    public void Frame_WithAFenceTrace_SplitsThePassSpanAcrossBeginningPassesAndDrawing()
    {
        const int Frames = 4;
        using var renderer = new Renderer(_app, new RendererSettings(2, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        var fences = new FenceTrace(Frames);
        renderer.Fences = fences;
        using var target = renderer.CreateOffscreenTarget(160, 90);
        DrainEveryFrame(renderer, target, Frames);

        using var json = JsonDocument.Parse(fences.ToJson());
        var rows = json.RootElement.GetProperty("frames").EnumerateArray().ToArray();
        double Span(JsonElement row, string name) => row.GetProperty(name).GetDouble();

        Assert.That(rows.Select(row => Span(row, "passBeginMilliseconds")), Is.All.GreaterThanOrEqualTo(0));
        Assert.That(rows.Select(row => Span(row, "passDrawMilliseconds")), Is.All.GreaterThanOrEqualTo(0));
        Assert.That(
            rows.Select(row => Span(row, "passBeginMilliseconds") + Span(row, "passDrawMilliseconds")),
            Is.All.LessThanOrEqualTo(rows.Max(row => Span(row, "passMilliseconds")) + 0.001));
    }

    // A pass nothing was drawn into would load and store the whole target, and clear the scene's depth, for a
    // picture that stays as it was: the frame leaves it out, so the time spent beginning passes is exactly none.
    [Test]
    public void Frame_WithNothingDrawnInIt_BeginsNoPass()
    {
        const int Frames = 4;
        using var renderer = new Renderer(_app, new RendererSettings(2, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        var fences = new FenceTrace(Frames);
        renderer.Fences = fences;
        using var target = renderer.CreateOffscreenTarget(160, 90);
        DrainEveryFrame(renderer, target, Frames);

        using var json = JsonDocument.Parse(fences.ToJson());
        var rows = json.RootElement.GetProperty("frames").EnumerateArray().ToArray();

        Assert.That(rows.Select(row => row.GetProperty("passBeginMilliseconds").GetDouble()), Is.All.Zero);
        var pixels = new byte[160 * 90 * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);
        Assert.That(Pixels.CountOtherThan(pixels, 32, 64, Frames - 1, 255), Is.Zero, "pixels the clear did not leave");
    }

    // Which SDL calls inside the draws spend the pass: binding the sprite pipeline and its uniforms, or the
    // draw calls themselves (work/m4-d3d12-frame-budget, T3).
    [Test]
    public void Frame_WithAFenceTrace_SplitsTheDrawSpanAcrossBindingAndDrawCalls()
    {
        const int Frames = 4;
        using var renderer = new Renderer(_app, new RendererSettings(2, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        var fences = new FenceTrace(Frames);
        renderer.Fences = fences;
        using var target = renderer.CreateOffscreenTarget(160, 90);
        DrainEveryFrame(renderer, target, Frames);

        using var json = JsonDocument.Parse(fences.ToJson());
        var rows = json.RootElement.GetProperty("frames").EnumerateArray().ToArray();
        double Span(JsonElement row, string name) => row.GetProperty(name).GetDouble();

        Assert.That(rows.Select(row => Span(row, "bindMilliseconds")), Is.All.GreaterThanOrEqualTo(0));
        Assert.That(rows.Select(row => Span(row, "drawCallMilliseconds")), Is.All.GreaterThanOrEqualTo(0));
        Assert.That(
            rows.Select(row => Span(row, "bindMilliseconds") + Span(row, "drawCallMilliseconds")),
            Is.All.LessThanOrEqualTo(rows.Max(row => Span(row, "passDrawMilliseconds")) + 0.001));
        Assert.That(
            rows.Select(row => Span(row, "primitiveMilliseconds")),
            Is.All.LessThanOrEqualTo(rows.Max(row => Span(row, "drawCallMilliseconds")) + 0.001));
    }

    // The host rows wait for every frame they submit, which is what gives each frame a poll of its own fence.
    private static void DrainEveryFrame(Renderer renderer, OffscreenTarget target, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            renderer.BeginFrame(target, new Rgba(32, 64, (byte)frame, 255), clears: 2);
            renderer.EndFrame();
            renderer.WaitForSubmittedFrames();
        }
    }

    // The message of every line the log holds so far, as an agent reads them.
    private List<string> MessagesLogged()
    {
        _log.Flush();
        var messages = new List<string>();
        foreach (var line in Encoding.UTF8.GetString(_logLines.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            using var parsed = JsonDocument.Parse(line);
            messages.Add(parsed.RootElement.GetProperty("message").GetString() ?? "");
        }

        return messages;
    }
}
