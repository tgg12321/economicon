// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>
/// The engine's renderer on the GPU device of one <see cref="App"/>. Whoever builds the host creates it with
/// the numbers a game or a mod tunes (<see cref="RendererSettings"/>) and the log an agent reads.
/// </summary>
public sealed unsafe partial class Renderer : IRenderer, IDisposable
{
    /// <summary>The log category every line the renderer writes carries.</summary>
    private const string LogCategory = "engine:render";

    // SDL's GPU API names no maximum texture size at the version the engine binds, so the limit is the
    // largest size all three of its backends guarantee, which is Vulkan's: SDL's Vulkan backend asks only for
    // Vulkan 1.0, whose required maxImageDimension2D and maxFramebufferWidth and Height are all 4096
    // (work/m4-render-core/progress.md, T2).
    private const int SizeEveryBackendGuarantees = 4096;

    // The range SDL documents for frames in flight. SDL was seen to accept 99 without complaint, so the
    // range is judged here rather than left to it (work/m4-render-core/progress.md, T2).

    private readonly App _app;
    private readonly JsonLinesLogger _logger;

    /// <summary>The depth format every scene pipeline and every target's depth texture of this renderer takes.</summary>
    internal SDL_GPUTextureFormat SceneDepthFormat { get; }

    private readonly SpriteQueue _sprites;
    private readonly TextureUploads _uploads;

    internal bool UploadsStopped { get; private set; }

    // Null when the renderer was given no art source: then it has no textures by ID to load.
    private readonly TextureLoads? _loads;

    // One opaque white texel, which every DrawRectangle is a sprite of: the sprite shader multiplies the
    // texel by the tint, so the rectangle shows the tint and nothing else.
    private readonly Texture _rectangles;

    private readonly PassCameras _cameras = new();
    private readonly PassLights _lights = new();

    private readonly FrameReport _report;

    // The frame between BeginFrame and EndFrame: its command buffer, the target it draws into and when it
    // started. No command buffer means no frame is running.
    private SDL_GPUCommandBuffer* _commands;

    private OffscreenTarget? _target;
    private WindowTarget? _presentTo;
    private long _started;
    private long _acquired;
    private TimeSpan _waited;
    private int _spritesSkipped;

    internal SDL_GPUCommandBuffer* FrameCommands => _commands;

    /// <summary>Creates the renderer on the App's GPU device.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="RendererSettings.FramesInFlight"/> is outside the 1 to 3 SDL allows,
    /// <see cref="RendererSettings.SpritesPerFrame"/> is 0 or below, or
    /// <see cref="RendererSettings.UploadBytesPerFrame"/> is below one row of the largest texture allowed.
    /// </exception>
    /// <exception cref="PlatformException">SDL would not allow that many frames in flight, or the sprite pipeline could not be created.</exception>
    public Renderer(App app, RendererSettings settings, JsonLinesLog log, ArtSource? art = null)
        : this(app, settings, log, art, offered: null)
    {
    }

    // The same renderer, told what depth formats to believe the device offers, so a test can drive the
    // fallback a device without the precise one takes (SceneDepthTests).
    internal Renderer(
        App app, RendererSettings settings, JsonLinesLog log, ArtSource? art, SceneDepth.Offered? offered,
        SceneColour.Offered? brightOffered = null, bool? mayReadSamples = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(log);
        CheckTheSettings(settings);

        _app = app;
        VertexBuffers = new(app, this);
        IndexBuffers = new(app, this);
        _logger = log.CreateLogger(LogCategory);
        SceneDepthFormat = SceneDepth.Choose(offered ?? SceneDepth.OfferedBy(app));
        _brightColour = SceneColour.Choose(brightOffered ?? SceneColour.OfferedBy(app));
        SceneSamples = ChooseSamples(settings.SamplesPerPixel);
        var brightPicture = _brightColour is null ? null : SceneColour.SceneName;
        _report = new FrameReport(app.GpuBackend, app.GpuDevice, SceneDepth.Name(SceneDepthFormat), brightPicture);

        if (!SDL_SetGPUAllowedFramesInFlight(app.Device, (uint)settings.FramesInFlight))
        {
            throw GpuCommands.Failure($"allow {settings.FramesInFlight} frames in flight");
        }

        _sprites = new SpriteQueue(
            app, SceneDepthFormat, settings.SpritesPerFrame, settings.MeshInstancesPerFrame, settings.LineSegmentsPerFrame, SceneSamples, mayReadSamples);
        _uploads = new TextureUploads(app, settings.UploadBytesPerFrame, settings.FramesInFlight);

        // A renderer is created on the thread that will run its frames, and a set of cell records is made on
        // that thread before the first frame: said here as well as at every frame's start, the packing those
        // records do knows which thread it ran on without waiting for a frame (CellRecords.ThreadThatPacked).
        _uploads.FramesRunOn(Environment.CurrentManagedThreadId);
        if (art is not null)
        {
            _loads = new TextureLoads(app, art, _uploads, MaxTargetSize, _logger);
        }

        // Carried at once: a sprite whose texture has not arrived is skipped, and the first pictures need theirs.
        _rectangles = new Texture(app, 1, 1, new byte[] { 255, 255, 255, 255 }, this);
        _uploads.CarryAtOnce(_rectangles);
        KeepAFinishedFence();
        _slots = new Slot[settings.FramesInFlight];
        _finished = new nint[settings.FramesInFlight + 1];
        _watcher = new Thread(Watch) { IsBackground = true, Name = "GPU fence watcher" };
        _watcher.Start();
        RendererCreated(
            _logger,
            app.DeviceBackend,
            app.GpuDevice,
            SceneDepth.Name(SceneDepthFormat),
            settings.FramesInFlight,
            settings.SpritesPerFrame,
            settings.UploadBytesPerFrame,
            MaxTargetSize);
    }

    /// <inheritdoc/>
    public int MaxTargetSize => SizeEveryBackendGuarantees;

    /// <inheritdoc/>
    public OffscreenTarget CreateOffscreenTarget(int width, int height)
    {
        ThrowIfOverTheLimit("render target", width, height);
        return new OffscreenTarget(_app, width, height, copiedOn: true, SceneDepthFormat);
    }

    /// <inheritdoc/>
    public WindowTarget CreateWindowTarget(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        ThrowIfOverTheLimit("window", window.WidthInPixels, window.HeightInPixels);
        return new WindowTarget(_app, window, SceneDepthFormat);
    }

    /// <inheritdoc/>
    public void BeginFrame(WindowTarget target, Rgba clearColour, int clears)
    {
        ArgumentNullException.ThrowIfNull(target);

        // The window's pixel size is read once a frame, here, so the frame's picture, the frame report and
        // what is shown all speak of the size the window is now (progress.md, T10).
        ThrowIfOverTheLimit("window", target.WidthInPixels, target.HeightInPixels);
        BeginFrame(target.PictureOfTheWindow(), clearColour, clears);
        _presentTo = target;
    }

    /// <inheritdoc/>
    public void BeginFrame(OffscreenTarget target, Rgba clearColour, int clears)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(clears);
        target.ThrowIfDisposed();
        if (_commands is not null)
        {
            throw new InvalidOperationException("A frame is already running: end it before beginning another.");
        }

        // The block that frees a slot is the GPU's time, spent inside the caller's CPU frame, so it is kept
        // apart: a run that judges the CPU frame takes it out (FrameReport.WaitedForAFrameInFlight).
        _waited = RetireThrough(_submitted - _slots.Length + 1);
        ThrowIfTheDeviceIsLost();
        var started = Stopwatch.GetTimestamp();
        var commands = GpuCommands.Acquire(_app);
        var acquired = Stopwatch.GetTimestamp();
        try
        {
            // A render pass with nothing drawn in it: the clear is what the pass does when it begins. Each
            // clear past the first is work for the GPU and next to none for the CPU.
            for (var clear = 0; clear < clears; clear++)
            {
                SDL_EndGPURenderPass(target.BeginClearedPass(commands, clearColour));
            }
        }
        catch (PlatformException)
        {
            // Nothing is submitted, so the buffer would be held by SDL for good.
            SDL_CancelGPUCommandBuffer(commands);
            throw;
        }

        _commands = commands;

        // The handoff counts the textures it carried away from this thread, which is how a scenario sees that
        // the copying stayed off the frames (Renderer.TexturesCarriedOffTheFrameThread).
        _uploads.FramesRunOn(Environment.CurrentManagedThreadId);
        _target = target;
        _clearColour = clearColour;
        _brightScene = null;
        _presentTo = null;
        _started = started;
        _acquired = acquired;
        StartWithOneView(target);
        StartCountingWhatThisFrameDraws();
    }

    // What every frame counts from nothing again, and what it forgets: a camera and a light belong to the
    // frame that gave them, so every frame says again where each pass looks and what lights it.
    private void StartCountingWhatThisFrameDraws()
    {
        _spritesSkipped = 0;
        _meshesSkipped = 0;

        // Numbered from one, so a record set no frame has counted yet (CountedInFrame zero) is never mistaken
        // for one this frame already counted.
        _frames++;
        _cellsInRecordSets = 0;
        _recordsCheckedOnTheFrameThread = 0;
        _cameras.Forget();
        _lights.Forget();
        _seconds = 0;
    }

    /// <inheritdoc/>
    public void UseCamera(RenderPass pass, in OrthographicCamera camera)
    {
        var target = ThrowIfNoFrameIsRunning();
        ThrowIfThePassDrawsNothing(pass);
        var area = AreaOf(pass, target);
        _cameras.Give(pass, camera, area.Width, area.Height);
    }

    /// <inheritdoc/>
    public void UseCamera(RenderPass pass, in PerspectiveCamera camera)
    {
        var target = ThrowIfNoFrameIsRunning();
        ThrowIfThePassDrawsNothing(pass);
        var area = AreaOf(pass, target);
        _cameras.Give(pass, camera, area.Width, area.Height);
    }

    /// <inheritdoc/>
    public void UseLight(RenderPass pass, in SceneLight light)
    {
        ThrowIfNoFrameIsRunning();
        ThrowIfThePassDrawsNothing(pass);
        _lights.Give(pass, light);
    }

    /// <inheritdoc/>
    public void ClipTo(RenderPass pass, in ClipRect clip)
    {
        ThrowIfNoFrameIsRunning();
        ThrowIfThePassDrawsNothing(pass);
        _sprites.ClipTo(pass, clip);
    }

    /// <inheritdoc/>
    public FrameReport EndFrame() => EndFrame(SDL_SubmitGPUCommandBufferAndAcquireFence);

    /// <summary>
    /// Stops the loading and upload threads and releases the GPU objects the renderer's frames draw with,
    /// before its <see cref="App"/>. The textures it loaded by ID go with it; the textures and targets it was
    /// asked to make are the caller's to dispose.
    /// </summary>
    public void Dispose()
    {
        WaitForWhatIsBeingPrepared();

        // In this order: no load may hand the uploader a texture after it has stopped, and no texture is
        // released while a staging copy or a submitted frame could still be reading its pixels.
        _loads?.Dispose();
        if (_commands is not null)
        {
            SDL_CancelGPUCommandBuffer(_commands);
            ReleaseRetiredMeshes();
            _commands = null;
        }

        WaitForSubmittedFrames();
        lock (_gate)
        {
            _stopping = true;
            Monitor.PulseAll(_gate);
        }

        _watcher.Join();

        // No frame follows the drain above, so the fences it retired have no later submission to be released
        // with (Renderer.Frames.cs, ReleaseFinishedFences).
        ReleaseFinishedFences();
        if (_longFinished is not null)
        {
            SDL_ReleaseGPUFence(_app.Device, _longFinished);
            _longFinished = null;
        }

        _uploads.Dispose();
        _spareGeometry = null;
        VertexBuffers.Dispose();
        IndexBuffers.Dispose();
        UploadsStopped = true;
        _rectangles.Dispose();
        _loads?.ReleaseEveryTexture();
        ReleaseShaders();
        _sprites.Dispose();
    }

    // What the renderer chose, so an agent reading the log knows which backend and GPU a run drew on.
    [LogMessage(
        LogLevel.Information,
        "Renderer on GPU backend {GpuBackend} and device {GpuDevice}, drawing scenes against depth format {SceneDepth}, with {FramesInFlight} frames in flight, {SpritesPerFrame} sprites a frame, {UploadBytesPerFrame} bytes of texture and mesh upload a frame and a render target limit of {MaxTargetSize} pixels on a side")]
    private static partial void RendererCreated(
        JsonLinesLogger logger,
        string gpuBackend,
        string? gpuDevice,
        string sceneDepth,
        long framesInFlight,
        long spritesPerFrame,
        long uploadBytesPerFrame,
        long maxTargetSize);

}
