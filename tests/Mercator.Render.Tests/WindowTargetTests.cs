// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Testing;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

// One App at a time in a process, and a presented frame waits on the display, so these never run beside
// another fixture and never in the fast tier.
[NonParallelizable]
[Category("Slow")]
public class WindowTargetTests
{
    private const string Title = "Mercator window target test";

    // A window small enough that a frame on a software GPU is quick, and whose pixel size stays divisible by
    // four at any display scale the owner's PC reports, so the sprite below covers whole pixels.
    private const int WindowWidth = 64;
    private const int WindowHeight = 32;

    // Frames enough that the swapchain cycles through every one of its images many times over.
    private const int FramesPresented = 100;

    // What a test holds the window's next image back by: far longer than a refresh of any display here, so
    // the wait a frame reports cannot be the display's own pacing mistaken for the block the test set.
    private static readonly TimeSpan HeldBack = TimeSpan.FromMilliseconds(40);

    // Long enough for the slowest display server here to answer a resize (the owner's PC answers within the
    // call), short enough that a resize that never arrives fails the test instead of hanging the suite.
    private static readonly TimeSpan ResizeAnswer = TimeSpan.FromSeconds(5);

    private App _app;
    private EventPump _pump;
    private JsonLinesLog _log;
    private Renderer _renderer;
    private OffscreenTarget _offscreen;
    private Texture _white;

    [OneTimeSetUp]
    public void CreateTheAppTheRendererAndTheTexture()
    {
        try
        {
            // A window shown on screen must not take the keyboard from whatever the owner is doing.
            SDL.SDL3.SDL_SetHint(SDL.SDL3.SDL_HINT_WINDOW_ACTIVATE_WHEN_SHOWN, "0"u8);

            // A swapchain needs the display's own window, which SDL's offscreen driver has none of: measured on
            // the owner's PC, claiming a window there fails on both the Direct3D 12 and the Vulkan backend
            // (progress.md, T10). So this fixture asks for the drivers of the display itself.
            var drivers = TheDisplaysOwnDrivers();
            TestContext.Out.WriteLine($"video drivers asked for: {drivers}");
            _app = new App(videoDriver: drivers);
            _pump = new EventPump(_app);
            _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            _renderer = new Renderer(_app, Settings, _log);

            // The frames that carry the texture's pixels to the GPU run against a target of their own, so no test
            // below has its first frames spent waiting for an upload.
            _offscreen = _renderer.CreateOffscreenTarget(WindowWidth, WindowHeight);
            _white = _renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
            Uploads.Finish(_renderer, _offscreen, _white);
        }
        catch
        {
            DisposeTheTextureTheRendererAndTheApp();
            throw;
        }
    }

    // Every video driver SDL lists for this system, in its own order, leaving out the two that have no
    // display. SDL starts the first of the list that works, so a system whose first driver wants a
    // compositor that is not running (wayland on a build machine) still reaches its own display through the
    // next one (x11). Leaving offscreen out matters: in the list it would swallow the failure and the window
    // would then be refused a swapchain instead, which says far less about what went wrong.
    private static string TheDisplaysOwnDrivers()
    {
        var names = new List<string>();
        for (var i = 0; i < SDL.SDL3.SDL_GetNumVideoDrivers(); i++)
        {
            var name = SDL.SDL3.SDL_GetVideoDriver(i);
            if (name is not (null or "offscreen" or "dummy"))
            {
                names.Add(name);
            }
        }

        return string.Join(',', names);
    }

    [OneTimeTearDown]
    public void DisposeTheTextureTheRendererAndTheApp()
    {
        try
        {
            try
            {
                _white?.Dispose();
                _offscreen?.Dispose();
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

    private static RendererSettings Settings =>
        new(
            RendererSettings.DefaultFramesInFlight,
            RendererSettings.DefaultSpritesPerFrame,
            RendererSettings.DefaultUploadBytesPerFrame);

    private static Rgba ClearColour => new(32, 64, 128, 255);

    private static Rgba SpriteColour => new(200, 100, 50, 255);

    private static Material PointSampled => new(TextureFilter.Nearest);

    // The four steps of a frame of a window, in the order the renderer runs them.
    private static readonly string[] TheOrderAWindowFrameRunsIn =
    [
        "waited for the oldest frame in flight",
        "drew the frame",
        "asked the window for its next image",
        "handed the frame over",
    ];

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(3)]
    public void PresentSprites_AfterWarmup_AllocatesNothing(int depth)
    {
        using var renderer = new Renderer(_app, Settings with { FramesInFlight = depth }, _log);
        using var window = new Window(_app, Title, WindowWidth, WindowHeight);
        using var target = renderer.CreateWindowTarget(window);

        var bytes = Allocation.Measure(4, 16, _ => PresentSprites(renderer, target, 1));

        Assert.That(bytes, Is.Zero);
    }

    [Test]
    public unsafe void WaitedForTheWindowsNextImage_WhenTheWindowHeldTheFrameBack_IsThatBlockAndNotTheFramesOwnWork()
    {
        // The wait for the window's next image sits inside the submission, so until it was timed on its own a
        // frame the display paced read as slow engine work and nothing could be put down to a cause
        // (work/even-frames/goal.md, "The causes are named with evidence"). The block is set here instead of
        // being taken off a real vblank, so the test knows what the wait was without a quiet PC.
        using var window = new Window(_app, Title, WindowWidth, WindowHeight);
        using var target = new WindowTarget(_app, window, _renderer.SceneDepthFormat, (commands, handle, image, width, height) =>
        {
            // Spun rather than slept: sleeping is banned here, and the acquire has to be held on the frame's
            // own thread, which is the thread this test runs on and so cannot signal itself.
            var held = Stopwatch.GetTimestamp();
            while (Stopwatch.GetElapsedTime(held) < HeldBack)
            {
            }

            return SDL.SDL3.SDL_WaitAndAcquireGPUSwapchainTexture(commands, handle, image, width, height);
        });
        using var renderer = new Renderer(_app, Settings, _log);

        var report = PresentSprites(renderer, target, frames: 1);

        TestContext.Out.WriteLine(
            $"waited {report.WaitedForTheWindowsNextImage.TotalMilliseconds:F3} ms for the window's next image, "
                + $"CPU to submit {report.CpuTimeToSubmit.TotalMilliseconds:F3} ms");
        Assert.Multiple(() =>
        {
            Assert.That(report.WaitedForTheWindowsNextImage, Is.GreaterThanOrEqualTo(HeldBack));

            // The wait happens inside the span the frame is submitted in, so it cannot be longer than it: a
            // wait measured around the wrong call, or over the whole frame, would fail here.
            Assert.That(report.WaitedForTheWindowsNextImage, Is.LessThanOrEqualTo(report.CpuTimeToSubmit));
        });
    }

    // The order a frame of a window runs in: it waits for the oldest frame in flight before it records
    // anything, records every draw of the frame, then asks the window for its next image, puts the frame it
    // drew onto that image and only then hands the frame over. Asking for the image earlier would hold one of
    // the window's own images through the frame's recording, and handing over before the blit would show the
    // window a picture this frame never drew (work/even-frames/plan.json, T5). The window's own images cannot
    // be read back, so the test hands the frame a stand-in image of its own and reads that: the picture a
    // window would have been shown. Nothing here is timed, so a busy PC changes none of it.
    [Test]
    public unsafe void EndFrame_OfAWindowFrame_AsksForTheWindowsNextImageAfterItsDrawsAndHandsOverAfterTheBlit()
    {
        using var window = new Window(_app, Title, WindowWidth, WindowHeight);
        using var standIn = _renderer.CreateOffscreenTarget(WindowWidth, WindowHeight);
        var steps = new List<string>();
        using var target = new WindowTarget(_app, window, _renderer.SceneDepthFormat, (_, _, image, width, height) =>
        {
            steps.Add("asked the window for its next image");
            *image = standIn.Texture;
            *width = (uint)standIn.Width;
            *height = (uint)standIn.Height;
            return true;
        });

        // The wait for the oldest frame in flight is taken inside BeginFrame, which
        // FrameReportTests.WaitedForAFrameInFlight_WithOneFrameInFlightAndHeavyGpuWork_... holds to, so a
        // step recorded where it returns is a step after that wait and before anything this frame draws.
        _renderer.BeginFrame(target, ClearColour, clears: 1);
        steps.Add("waited for the oldest frame in flight");
        _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(target.Width, target.Height));
        var block = SpriteBlock(target);
        _renderer.DrawSprite(
            RenderPass.Scene,
            _white,
            PointSampled,
            new Sprite(
                new Vector2(block.Left, block.Top),
                new Vector2(block.Width, block.Height),
                new TexelRect(0, 0, 1, 1),
                SpriteColour));
        steps.Add("drew the frame");
        _renderer.EndFrame(commands =>
        {
            steps.Add("handed the frame over");
            return SDL.SDL3.SDL_SubmitGPUCommandBufferAndAcquireFence(commands);
        });
        _renderer.WaitForSubmittedFrames();

        var pixels = new byte[standIn.Width * standIn.Height * OffscreenTarget.BytesPerPixel];
        standIn.ReadPixels(pixels);
        Assert.Multiple(() =>
        {
            Assert.That(steps, Is.EqualTo(TheOrderAWindowFrameRunsIn));
            Assert.That(
                Pixels.CountOtherThan(
                    pixels,
                    standIn.Width,
                    new PixelBlock(
                        standIn.Width / 4, standIn.Height / 4, standIn.Width / 2, standIn.Height / 2),
                    SpriteColour.Red,
                    SpriteColour.Green,
                    SpriteColour.Blue,
                    SpriteColour.Alpha),
                Is.Zero,
                "pixels of the image the window was given, under the sprite");
            Assert.That(
                Pixels.CountNeitherOf(
                    pixels,
                    standIn.Width,
                    new PixelBlock(0, 0, standIn.Width, standIn.Height),
                    SpriteColour,
                    ClearColour),
                Is.Zero,
                "pixels of the image the window was given that are neither the sprite nor the clear colour");
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public unsafe void Recovery_RetriesOnlyTheFailedFrameAndCountsAnUnavailableImage(bool failAtSubmit)
    {
        using var window = new Window(_app, Title, WindowWidth, WindowHeight);
        var acquisitionSucceeded = failAtSubmit;
        using var target = new WindowTarget(_app, window, _renderer.SceneDepthFormat, (_, _, image, _, _) =>
        {
            *image = null;
            return acquisitionSucceeded;
        });
        var renderer = new Renderer(_app, Settings, _log);
        using var picture = renderer.CreateOffscreenTarget(1, 1);
        using var texture = renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
        Texture? retry = null;
        try
        {
            renderer.BeginFrame(picture, ClearColour, clears: 1);
            // Submit a real copy, then record the next one before waiting for any result. One chunk: the four
            // bytes of this test's texture are all a frame of this renderer has to carry, the texel it fills
            // rectangles from having reached the GPU before any frame was begun (progress.md, T6).
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(3), drain: false), Is.True);
            var prior = renderer.EndFrame();
            Assert.That(prior.UploadedBytes, Is.EqualTo(4));
            renderer.BeginFrame(target, ClearColour, clears: 1);
            retry = renderer.CreateTexture(1, 1, new byte[] { 200, 100, 50, 255 });
            Assert.That(renderer.WaitUntilATextureChunkIsStaged(TimeSpan.FromSeconds(3), drain: false), Is.True);
            var unfinished = prior.UnfinishedFrames;
            if (failAtSubmit)
            {
                Assert.Throws<PlatformException>(() => renderer.EndFrame(Reject));
            }
            else
            {
                Assert.Throws<PlatformException>(() => renderer.EndFrame());
            }

            Assert.That(prior.SubmittedFrame, Is.EqualTo(1));
            Assert.That(prior.UnfinishedFrames, Is.EqualTo(unfinished));
            Assert.That(retry.IsReady, Is.False);
            acquisitionSucceeded = true;
            renderer.BeginFrame(target, ClearColour, clears: 1);
            var recovered = renderer.EndFrame();
            Assert.That(recovered.SubmittedFrame, Is.EqualTo(2));
            Assert.That(recovered.UploadedBytes, Is.EqualTo(4));
            renderer.WaitForSubmittedFrames();
            Assert.That(texture.IsReady && retry.IsReady, Is.True);

            renderer.BeginFrame(picture, ClearColour, clears: 1);
            renderer.EndFrame();
            renderer.BeginFrame(picture, ClearColour, clears: 1);
            renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(1, 1));
            renderer.DrawSprite(RenderPass.Scene, retry, PointSampled,
                new Sprite(Vector2.Zero, Vector2.One, new TexelRect(0, 0, 1, 1), new Rgba(255, 255, 255, 255)));
            renderer.EndFrame();
            retry.Dispose();
            var pixels = new byte[4];
            picture.ReadPixels(pixels);
            Assert.That(pixels, Is.EqualTo(new byte[] { 200, 100, 50, 255 }));
            Assert.That(recovered.SubmittedFrame, Is.EqualTo(4));
            renderer.BeginFrame(picture, ClearColour, clears: 1);
            renderer.EndFrame();
            picture.Dispose();
            renderer.BeginFrame(target, ClearColour, clears: 1);
            renderer.EndFrame();
        }
        finally
        {
            renderer.Dispose();
            retry?.Dispose();
        }

        // Emulate a consumed command buffer with no returned fence without losing a native handle.
        static SDL.SDL_GPUFence* Reject(SDL.SDL_GPUCommandBuffer* commands)
        {
            Assert.That((bool)SDL.SDL3.SDL_CancelGPUCommandBuffer(commands), Is.True);
            return null;
        }
    }

    // A mesh vertex is a position, a normal, texture coordinates and a cell number (MeshVertex).
    private const int BytesPerVertex = Mesh.BytesPerVertex;

    [Test]
    public void MeshScene_WindowClearsAndResizesDepth()
    {
        using var mesh = _renderer.CreateMesh(3, 3);
        Vector3[] points = [new(0, 0, 0), new(1024, 0, 0), new(0, 1024, 0)];
        Uploads.FinishMesh(_renderer, mesh,
            () => mesh.UpdateAsync(points, new Vector3[3], new Vector2[3], new uint[] { 0, 1, 2 }),
            () =>
            {
                _renderer.BeginFrame(_offscreen, default, 1);
                return _renderer.EndFrame();
            }, vertices: 3 * BytesPerVertex, indices: 12, skipped: 0);
        using var window = new Window(_app, Title, WindowWidth, WindowHeight);
        using var target = _renderer.CreateWindowTarget(window);
        Check(.1f);
        Check(.6f);
        Resized(window, WindowWidth * 2, WindowHeight * 2);
        Check(.3f);

        void Check(float depth)
        {
            _renderer.BeginFrame(target, default, 1);
            _renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(target.Width, target.Height));
            var white = new MeshMaterial(new Rgba(255, 255, 255, 255));
            _renderer.DrawMesh(mesh, white, Matrix4x4.CreateTranslation(0, 0, depth), SpriteColour);
            _renderer.DrawMesh(mesh, white, Matrix4x4.CreateTranslation(0, 0, .9f), white.Colour);
            _renderer.EndFrame();
            var pixels = new byte[target.Width * target.Height * 4];
            target.ReadPixels(pixels);
            Assert.That(pixels[^4], Is.EqualTo(SpriteColour.Red));
            Assert.That(pixels[^3], Is.EqualTo(SpriteColour.Green));
        }
    }

    [Test]
    public void BrightScene_InAWindowMadeBiggerAndSmaller_LooksAsItDoesInATargetOfThatSize()
    {
        using var stage = new BrightStage(_app, _log);
        using var window = new Window(_app, Title, WindowWidth, WindowHeight);
        using var target = stage.Renderer.CreateWindowTarget(window);
        Check();
        Resized(window, WindowWidth * 4, WindowHeight * 4);
        Check();
        Resized(window, WindowWidth * 2, WindowHeight * 2);
        Check();

        void Check()
        {
            stage.Renderer.BeginFrame(target, BrightStage.Dark, clears: 1);
            DrawTheLamp();
            var shown = new byte[target.Width * target.Height * OffscreenTarget.BytesPerPixel];
            target.ReadPixels(shown);

            using var alike = stage.Renderer.CreateOffscreenTarget(target.Width, target.Height);
            stage.Renderer.BeginFrame(alike, BrightStage.Dark, clears: 1);
            DrawTheLamp();

            Assert.That(Pixels.CountDifferingFrom(shown, BrightStage.Read(alike)), Is.Zero);
            Assert.That(shown[0], Is.GreaterThan(BrightStage.Dark.Red), "the lamp's light in the corner");
        }

        void DrawTheLamp()
        {
            stage.UseTheCameras(target.Width, target.Height);
            stage.Renderer.UseBrightScene(BrightStage.Look);
            stage.Glowing(new PixelBlock(4, 4, 8, 8), BrightStage.White, 20);
            stage.Renderer.EndFrame();
        }
    }

    // A window keeps presenting after it is resized, and the frame report says the size the window's pixels
    // now are, not the size it was created at.
    [Test]
    public void PresentFrames_ToAWindowThatIsThenResized_ReportsTheWindowsNewPixelSize()
    {
        using var window = new Window(_app, Title, WindowWidth, WindowHeight);
        using var target = _renderer.CreateWindowTarget(window);
        TestContext.Out.WriteLine(
            $"video driver: {SDL.SDL3.SDL_GetCurrentVideoDriver()}, GPU backend: {_app.GpuBackend}");

        var before = PresentSprites(target, FramesPresented);
        var sizeBefore = (before.TargetWidth, before.TargetHeight);
        Resized(window, WindowWidth * 2, WindowHeight * 2);
        var after = PresentSprites(target, FramesPresented);
        TestContext.Out.WriteLine(
            $"{FramesPresented} frames at {sizeBefore.TargetWidth} by {sizeBefore.TargetHeight} pixels, then "
                + $"{FramesPresented} at {after.TargetWidth} by {after.TargetHeight}; the window asked for "
                + $"{window.Width} by {window.Height} logical, display scale {window.DisplayScale}");

        Assert.Multiple(() =>
        {
            Assert.That(sizeBefore, Is.EqualTo((window.WidthInPixels / 2, window.HeightInPixels / 2)));
            Assert.That((after.TargetWidth, after.TargetHeight), Is.Not.EqualTo(sizeBefore));
            Assert.That(
                (after.TargetWidth, after.TargetHeight),
                Is.EqualTo((window.WidthInPixels, window.HeightInPixels)));
        });
    }

    // A capture of the window's frame fixes its pixels and its size together. While the capture's GPU copy is
    // still unfinished the window is resized and goes on presenting at its new size, reusing its own frame
    // slots; the PNG must still hold the frame that was on the window, at the size that frame was, never the
    // new dimensions over the old pixels or the reverse.
    [Test]
    public void TryCapture_AWindowResizedWhileItsCaptureIsUnfinished_WritesThePresentedFrameAtItsOwnSize()
    {
        using var window = new Window(_app, Title, WindowWidth, WindowHeight);
        using var target = _renderer.CreateWindowTarget(window);
        var folder = Directory.CreateTempSubdirectory("mercator-window-capture-");
        var path = Path.Combine(folder.FullName, "presented.png");
        using var reachedTheCopy = new ManualResetEventSlim(false);
        using var letTheCopyFinish = new ManualResetEventSlim(false);
        var captures = new FrameCaptures(_app, capacity: 1, destination: null, wait: waitForTheCopy =>
        {
            reachedTheCopy.Set();
            letTheCopyFinish.Wait(ResizeAnswer);
            waitForTheCopy();
        });
        try
        {
            var presented = PresentSprites(target, FramesPresented);

            // The renderer keeps one frame report and writes each frame into it, so the size presented now is
            // read out before the resize rather than from the report afterwards.
            var sizePresented = (presented.TargetWidth, presented.TargetHeight);
            var shown = new byte[target.Width * target.Height * OffscreenTarget.BytesPerPixel];
            target.ReadPixels(shown);

            Assert.That(captures.TryCaptureTheFrameShown(target, path), Is.True);
            Assert.That(
                reachedTheCopy.Wait(ResizeAnswer), Is.True, "the capture reached its wait for the GPU copy");
            Resized(window, WindowWidth * 2, WindowHeight * 2);
            var after = PresentSprites(target, FramesPresented);
            var sizeNow = (after.TargetWidth, after.TargetHeight);
            letTheCopyFinish.Set();
            captures.WaitForEveryCapture();

            var written = new PngDecoder().Read(File.ReadAllBytes(path), path);
            TestContext.Out.WriteLine(
                $"presented at {sizePresented}, captured {written.Width} by {written.Height}, then presented "
                    + $"at {sizeNow}");
            Assert.Multiple(() =>
            {
                Assert.That(
                    sizeNow,
                    Is.Not.EqualTo(sizePresented),
                    "the window presented at a new size while the capture was unfinished");
                Assert.That((written.Width, written.Height), Is.EqualTo(sizePresented));
                Assert.That(Pixels.CountDifferingFrom(written.Pixels.Span, shown), Is.Zero, "captured pixels");
            });
        }
        finally
        {
            letTheCopyFinish.Set();
            captures.Dispose();
            folder.Delete(recursive: true);
        }
    }

    // The frame the window last presented, read back from the picture the swapchain was given (the decision
    // record, T10): the sprite's pixels where the sprite was drawn and the clear colour everywhere else. On a
    // PC with a display, name the system's driver in SDL's own SDL_VIDEO_DRIVER environment variable and this
    // very test puts a window on screen: that is the run the owner makes.
    [Test]
    public void ReadPixels_AfterPresentingASpriteToAWindow_GivesThePixelsThatWereDrawn()
    {
        using var window = new Window(_app, Title, WindowWidth, WindowHeight, visible: true, focusable: false);
        using var target = _renderer.CreateWindowTarget(window);
        TestContext.Out.WriteLine(
            $"video driver: {SDL.SDL3.SDL_GetCurrentVideoDriver()}, GPU backend: {_app.GpuBackend}, "
                + $"window: {target.Width} by {target.Height} pixels");

        PresentSprites(target, FramesPresented);

        var pixels = new byte[target.Width * target.Height * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);
        var drawn = SpriteBlock(target);
        Assert.Multiple(() =>
        {
            Assert.That(
                Pixels.CountOtherThan(
                    pixels,
                    target.Width,
                    drawn,
                    SpriteColour.Red,
                    SpriteColour.Green,
                    SpriteColour.Blue,
                    SpriteColour.Alpha),
                Is.Zero,
                "pixels under the sprite");
            Assert.That(
                Pixels.CountNeitherOf(
                    pixels,
                    target.Width,
                    new PixelBlock(0, 0, target.Width, target.Height),
                    SpriteColour,
                    ClearColour),
                Is.Zero,
                "pixels that are neither the sprite nor the clear colour");
        });
    }

    // A window resized past what the renderer allows is caught where the frame reads the window's new size,
    // not left to SDL as a failure to make a picture that big.
    [Test]
    public void BeginFrame_ForAWindowResizedPastTheSizeLimit_ThrowsNamingTheSizeAndTheLimit()
    {
        // A renderer of its own: the frame this test begins is meant to be refused, and a renderer whose
        // frame was begun after all would carry that open frame into the next test (seen on the Linux build
        // machine, run 48974869698).
        using var renderer = new Renderer(_app, Settings, _log);
        using var window = new Window(_app, Title, WindowWidth, WindowHeight);
        using var target = renderer.CreateWindowTarget(window);
        var tooWide = renderer.MaxTargetSize + 1;

        Resized(window, tooWide, WindowHeight);
        TestContext.Out.WriteLine(
            $"asked for {tooWide} by {WindowHeight} logical, got "
                + $"{window.WidthInPixels} by {window.HeightInPixels} pixels");

        var thrown = Assert.Throws<ArgumentOutOfRangeException>(
            () => renderer.BeginFrame(target, ClearColour, clears: 1));
        Assert.That(
            thrown.Message,
            Does.Contain(window.WidthInPixels.ToString(CultureInfo.InvariantCulture))
                .And.Contain(renderer.MaxTargetSize.ToString(CultureInfo.InvariantCulture)));
    }

    // A resize is a request to the display server, which answers with an event: on X11 and Wayland the size
    // SDL reports right after the call is still the old one (the decision record in progress.md), so a test
    // that read it straight away would judge the frame against a size the window no longer has. Draining
    // events until the window says it is the size asked for is what a game's own frame loop does.
    private void Resized(Window window, int width, int height)
    {
        window.Resize(width, height);

        var waited = Stopwatch.StartNew();
        while (window.Width != width || window.Height != height)
        {
            Assert.That(
                waited.Elapsed,
                Is.LessThan(ResizeAnswer),
                $"the window was still {window.Width} by {window.Height} logical after being asked for "
                    + $"{width} by {height}");
            _pump.NextFrame();
        }
    }

    // The sprite covers the middle half of the window in both directions, so a frame presented at the wrong
    // size, flipped or scaled shows up in the pixels read back.
    private static PixelBlock SpriteBlock(WindowTarget target) =>
        new(target.Width / 4, target.Height / 4, target.Width / 2, target.Height / 2);

    private FrameReport PresentSprites(WindowTarget target, int frames) => PresentSprites(_renderer, target, frames);

    private FrameReport PresentSprites(Renderer renderer, WindowTarget target, int frames)
    {
        FrameReport report = null!;
        for (var frame = 0; frame < frames; frame++)
        {
            renderer.BeginFrame(target, ClearColour, clears: 1);
            renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(target.Width, target.Height));
            var block = SpriteBlock(target);
            renderer.DrawSprite(
                RenderPass.Scene,
                _white,
                PointSampled,
                new Sprite(
                    new Vector2(block.Left, block.Top),
                    new Vector2(block.Width, block.Height),
                    new TexelRect(0, 0, 1, 1),
                    SpriteColour));
            report = renderer.EndFrame();
        }

        return report;
    }
}
