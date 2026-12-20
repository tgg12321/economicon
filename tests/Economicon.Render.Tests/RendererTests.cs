// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Render.Tests;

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

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void Frame_AfterFrameOnTheSameTarget_AllocatesNothing(int depth)
    {
        using var renderer = new Renderer(_app, new RendererSettings(depth, SpritesPerFrame, RendererSettings.DefaultUploadBytesPerFrame), _log);
        // Few, because a frame is slow where the GPU is software: on the Windows build server 72 frames took
        // 1.1 to 1.4 s inside a loaded gate, over a fast test's 1 s. Nothing is lost: over 10,000 frames only
        // the very first allocated, on Direct3D 12 and on Vulkan (work/m4-gpu-spike/progress.md, T4).
        const int WarmUpFrames = 4;
        const int MeasuredFrames = 16;
        using var target = renderer.CreateOffscreenTarget(160, 90);
        var pixels = new byte[160 * 90 * OffscreenTarget.BytesPerPixel];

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
