// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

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
    private const int OverdrawnSide = 1024;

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
        var report = FrameOfSpritesInEveryDrawingPass();

        // The GPU cannot finish a frame before the CPU has handed it over, so a frame's own CPU time is
        // always a part of the interval between it and the frame before it.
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
        FrameOfSpritesInEveryDrawingPass();
        var unhurried = FrameOfSpritesInEveryDrawingPass().FrameTime;
        var waitStarted = Stopwatch.GetTimestamp();
        SpinWait.SpinUntil(() => Stopwatch.GetElapsedTime(waitStarted) >= Delay);

        var delayed = FrameOfSpritesInEveryDrawingPass().FrameTime;
        var after = FrameOfSpritesInEveryDrawingPass().FrameTime;

        // A frame time is the interval between the GPU finishing one frame and finishing the next, so a frame
        // thread that idled reports the whole idle; a submit-to-finish duration would not. The frames either
        // side of it are back to their own pace, so the interval is not a running total. Only the delayed
        // frame is held to a wall-clock figure, and load can only push that one further up; the other two are
        // compared with it rather than with the clock.
        Assert.Multiple(() =>
        {
            Assert.That(delayed, Is.GreaterThanOrEqualTo(Delay));
            Assert.That(unhurried, Is.LessThan(delayed));
            Assert.That(after, Is.LessThan(delayed));
        });
    }

    [Test]
    public void EndFrame_OfTheFirstFrameARendererRuns_CountsThatFramesOwnSpanAsTheFrameTime()
    {
        using var renderer = new Renderer(_app, new RendererSettings(1, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        using var target = renderer.CreateOffscreenTarget(TargetWidth, TargetHeight);

        renderer.BeginFrame(target, new Rgba(32, 64, 128, 255), clears: 1);
        var report = renderer.EndFrame();

        // There is no frame before the first, so its own start stands in for the previous frame's finish.
        Assert.Multiple(() =>
        {
            Assert.That(report.FrameTime, Is.GreaterThan(TimeSpan.Zero));
            Assert.That(report.FrameTime, Is.GreaterThan(report.CpuTimeToSubmit));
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
        });
    }

    [Test]
    public void EndFrame_FrameAfterFrameWithTheReportReadAndNoJsonAsked_AllocatesNothing()
    {
        // The report is read every frame, so a frame that built its JSON, or a report object of its own,
        // would be caught here: the JSON is written only where ToJson is called.
        var drawn = 0;
        var allocated = Allocation.Measure(
            warmUpRuns: 4,
            measuredRuns: 16,
            _ =>
            {
                var report = FrameOfSpritesInEveryDrawingPass();
                drawn += report.SpritesDrawn + report.Passes[(int)RenderPass.Ui].DrawCalls + report.TargetWidth;
            });

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(drawn, Is.Positive);
        });
    }

    [Test]
    [Category("Slow")]
    public void EndFrame_OfAFrameWhoseGpuWorkIsHeavy_ReportsAFrameTimeFarAboveItsCpuTime()
    {
        // Eight, which the measurement on this PC clears twice over: 300 full-target sprites over a
        // 1024 by 1024 target are 314 million blended pixels for the GPU and 2.56 ms of frame against 0.14 ms
        // of CPU, a factor of 18 (work/m4-render-core/progress.md, T5). A frame time taken from the submit, or
        // from the CPU's clock alone, could not be 8 times the CPU's own part.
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
        OverdrawnFrame(target);
        var quietest = (FrameMilliseconds: 0.0, CpuMilliseconds: double.MaxValue);
        for (var reading = 0; reading < OverdrawnReadings; reading++)
        {
            // Read out as each frame ends: the renderer hands back the same report object every frame.
            var frame = OverdrawnFrame(target);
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

    // A frame whose three drawing passes each draw a different number of sprites in a different number of
    // batches: the scene one sprite, the overlays two of one texture (one batch), the interface three that
    // change texture every time (three batches). Each covers a quarter of the target.
    private FrameReport FrameOfSpritesInEveryDrawingPass()
    {
        var pointSampled = new Material(TextureFilter.Nearest);
        _renderer.BeginFrame(_target, new Rgba(32, 64, 128, 255), clears: 1);
        foreach (var pass in DrawingPasses)
        {
            _renderer.UseCamera(pass, OrthographicCamera.OverPixels(TargetWidth, TargetHeight));
        }

        _renderer.DrawSprite(RenderPass.Scene, _white, pointSampled, FillingAQuarter());
        _renderer.DrawSprite(RenderPass.Overlays, _white, pointSampled, FillingAQuarter());
        _renderer.DrawSprite(RenderPass.Overlays, _white, pointSampled, FillingAQuarter());
        _renderer.DrawSprite(RenderPass.Ui, _white, pointSampled, FillingAQuarter());
        _renderer.DrawSprite(RenderPass.Ui, _grey, pointSampled, FillingAQuarter());
        _renderer.DrawSprite(RenderPass.Ui, _white, pointSampled, FillingAQuarter());
        return _renderer.EndFrame();
    }

    // Every sprite covers the whole target, so the GPU blends every pixel once per sprite while the CPU does
    // nothing but record them, all in one batch.
    private FrameReport OverdrawnFrame(OffscreenTarget target)
    {
        _renderer.BeginFrame(target, new Rgba(32, 64, 128, 255), clears: 1);
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(target.Width, target.Height));
        var wholeTarget = new Sprite(
            Vector2.Zero, new Vector2(target.Width, target.Height), new TexelRect(0, 0, 1, 1), White);
        for (var sprite = 0; sprite < Overdraws; sprite++)
        {
            _renderer.DrawSprite(RenderPass.Scene, _white, new Material(TextureFilter.Nearest), wholeTarget);
        }

        return _renderer.EndFrame();
    }

    private static Sprite FillingAQuarter() =>
        new(Vector2.Zero, new Vector2(TargetWidth / 2f, TargetHeight / 2f), new TexelRect(0, 0, 1, 1), White);
}
