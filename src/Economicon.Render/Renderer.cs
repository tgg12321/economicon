// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Platform;
using Microsoft.Extensions.Logging;
using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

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
    private readonly SpriteQueue _sprites;
    private readonly TextureUploads _uploads;

    internal bool UploadsStopped { get; private set; }

    // Null when the renderer was given no art source: then it has no textures by ID to load.
    private readonly TextureLoads? _loads;

    private readonly PassCameras _cameras = new();

    private readonly FrameReport _report = new();

    // The frame between BeginFrame and EndFrame: its command buffer, the target it draws into and when it
    // started. No command buffer means no frame is running.
    private SDL_GPUCommandBuffer* _commands;
    private OffscreenTarget? _target;
    private WindowTarget? _presentTo;
    private long _started;
    private long _acquired;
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
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(log);
        CheckTheSettings(settings);

        _app = app;
        _logger = log.CreateLogger(LogCategory);

        if (!SDL_SetGPUAllowedFramesInFlight(app.Device, (uint)settings.FramesInFlight))
        {
            throw GpuCommands.Failure($"allow {settings.FramesInFlight} frames in flight");
        }

        _sprites = new SpriteQueue(app, settings.SpritesPerFrame, settings.MeshInstancesPerFrame);
        _uploads = new TextureUploads(app, settings.UploadBytesPerFrame, settings.FramesInFlight);
        if (art is not null)
        {
            _loads = new TextureLoads(app, art, _uploads, MaxTargetSize, _logger);
        }

        _slots = new Slot[settings.FramesInFlight];
        _watcher = new Thread(Watch) { IsBackground = true, Name = "GPU fence watcher" };
        _watcher.Start();
        RendererCreated(
            _logger,
            app.DeviceBackend,
            app.GpuDevice,
            settings.FramesInFlight,
            settings.SpritesPerFrame,
            settings.UploadBytesPerFrame,
            MaxTargetSize);
    }

    private static void CheckTheSettings(RendererSettings settings)
    {
        if (settings.FramesInFlight is < RendererSettings.FewestFramesInFlight
            or > RendererSettings.MostFramesInFlight)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.FramesInFlight,
                $"A renderer runs between {RendererSettings.FewestFramesInFlight} and "
                + $"{RendererSettings.MostFramesInFlight} frames in flight, the range SDL allows.");
        }

        if (settings.SpritesPerFrame < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.SpritesPerFrame,
                "A renderer draws at least one sprite a frame.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(settings.MeshInstancesPerFrame, nameof(settings));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(settings.MeshInstancesPerFrame, int.MaxValue / sizeof(MeshInstance), nameof(settings));
        var bytesOfTheLongestRow = SizeEveryBackendGuarantees * OffscreenTarget.BytesPerPixel;
        if (settings.UploadBytesPerFrame < bytesOfTheLongestRow)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.UploadBytesPerFrame,
                $"A frame carries at least one row of the largest texture this renderer allows, which is {bytesOfTheLongestRow} bytes.");
        }
    }

    /// <inheritdoc/>
    public int MaxTargetSize => SizeEveryBackendGuarantees;

    /// <inheritdoc/>
    public OffscreenTarget CreateOffscreenTarget(int width, int height)
    {
        ThrowIfOverTheLimit("render target", width, height);
        return new OffscreenTarget(_app, width, height, copiedOn: false);
    }

    /// <inheritdoc/>
    public WindowTarget CreateWindowTarget(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        ThrowIfOverTheLimit("window", window.WidthInPixels, window.HeightInPixels);
        return new WindowTarget(_app, window);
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

        RetireThrough(_submitted - _slots.Length + 1);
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
        _target = target;
        _presentTo = null;
        _started = started;
        _acquired = acquired;
        _spritesSkipped = 0;
        _meshesSkipped = 0;

        // A camera belongs to the frame that gave it, so every frame says again where each pass looks.
        _cameras.Forget();
    }

    /// <inheritdoc/>
    public void UseCamera(RenderPass pass, in OrthographicCamera camera)
    {
        var target = ThrowIfNoFrameIsRunning();
        ThrowIfThePassDrawsNothing(pass);
        _cameras.Give(pass, camera, target.Width, target.Height);
    }

    /// <inheritdoc/>
    public void DrawSprite(RenderPass pass, Texture texture, Material material, in Sprite sprite)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ThrowIfNoFrameIsRunning();
        ThrowIfThePassDrawsNothing(pass);
        if (material.Filter is < TextureFilter.Nearest or > TextureFilter.Linear)
        {
            throw new ArgumentOutOfRangeException(
                nameof(material), material.Filter, "A material's filter is one the engine has a sampler for.");
        }

        texture.ThrowIfDisposed();
        if (!texture.Holds(sprite.Source))
        {
            throw new ArgumentOutOfRangeException(
                nameof(sprite),
                $"A sprite's part of its texture, {sprite.Source.Left}, {sprite.Source.Top}, {sprite.Source.Width} by {sprite.Source.Height} texels, is not inside a texture of {texture.Width} by {texture.Height}.");
        }

        if (!_cameras.Has(pass))
        {
            throw new InvalidOperationException(
                $"The {pass} pass was given no camera this frame: a pass is given its camera before the first sprite drawn into it.");
        }

        // A texture whose pixels have not all reached the GPU would draw rows of whatever its memory held,
        // and waiting for them would be the frame waiting for an upload (design section 4.2).
        if (!texture.IsReady)
        {
            _spritesSkipped++;
            return;
        }

        _sprites.Add(pass, texture, material, sprite);
    }

    /// <inheritdoc/>
    public FrameReport EndFrame() => EndFrame(SDL_SubmitGPUCommandBufferAndAcquireFence);

    private FrameReport RecordAndSubmit(SubmitFrame submit)
    {
        var target = ThrowIfNoFrameIsRunning();
        var commands = _commands;
        var presentTo = _presentTo;
        _commands = null;
        _target = null;
        _presentTo = null;

        // On the stack, so the frame's own numbers cost no allocation on the way to the report.
        Span<PassReport> passes = stackalloc PassReport[SpriteQueue.PassCount];
        int uploadedBytes;
        try
        {
            uploadedBytes = Fill(commands, target, passes);
            presentTo?.Present(commands);
        }
        catch
        {
            SDL_CancelGPUCommandBuffer(commands);
            _sprites.Reset();
            _uploads.FrameCancelled(Index(_submitted));
            throw;
        }

        _sprites.Reset();

        var cpuTimeToSubmit = Submit(commands, submit);
        _report.Fill(
            cpuTimeToSubmit,
            target.Width,
            target.Height,
            _spritesSkipped,
            uploadedBytes,
            _loads?.TexturesPending ?? 0,
            _loads?.TexturesLoaded ?? 0,
            _loads?.TexturesFailed ?? 0,
            passes);
        return _report;
    }

    // Everything the frame tells the GPU to do, in the order it must be told: the textures' pixels and the
    // frame's sprite records first, then the passes in the order RenderPass declares them (design section
    // 10). The shadow pass runs with nothing drawn in it until there are shadow casters.
    private int Fill(SDL_GPUCommandBuffer* commands, OffscreenTarget target, Span<PassReport> passes)
    {
        int uploadedBytes;
        try
        {
            uploadedBytes = _uploads.UploadedBytesOf(commands, Index(_submitted));
        }
        catch (PlatformException error)
        {
            MeshFailed(error.Message);
            throw;
        }

        _sprites.Upload(commands);
        for (var pass = 0; pass < SpriteQueue.PassCount; pass++)
        {
            var drawing = pass == (int)RenderPass.Scene ? target.BeginScene(commands) : target.BeginLoadedPass(commands);
            passes[pass] = _sprites.Draw(drawing, commands, (RenderPass)pass, _cameras.WorldToClip((RenderPass)pass));
            SDL_EndGPURenderPass(drawing);
        }

        ReportMeshes(passes);
        return uploadedBytes;
    }

    /// <summary>
    /// Stops the loading and upload threads and releases the GPU objects the renderer's frames draw with,
    /// before its <see cref="App"/>. The textures it loaded by ID go with it; the textures and targets it was
    /// asked to make are the caller's to dispose.
    /// </summary>
    public void Dispose()
    {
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
        _uploads.Dispose();
        UploadsStopped = true;
        _loads?.ReleaseEveryTexture();
        _sprites.Dispose();
    }

    // What the renderer chose, so an agent reading the log knows which backend and GPU a run drew on.
    [LogMessage(
        LogLevel.Information,
        "Renderer on GPU backend {GpuBackend} and device {GpuDevice}, with {FramesInFlight} frames in flight, {SpritesPerFrame} sprites a frame, {UploadBytesPerFrame} bytes of texture and mesh upload a frame and a render target limit of {MaxTargetSize} pixels on a side")]
    private static partial void RendererCreated(
        JsonLinesLogger logger,
        string gpuBackend,
        string? gpuDevice,
        long framesInFlight,
        long spritesPerFrame,
        long uploadBytesPerFrame,
        long maxTargetSize);

    // Every target or texture the renderer refuses, with the size asked for and the limit, so an agent sees why.
    [LogMessage(
        LogLevel.Error,
        "Refused a {What} of {Width} by {Height} pixels: this renderer's limit is {MaxTargetSize} pixels on a side")]
    private static partial void SizeRefused(
        JsonLinesLogger logger, string what, long width, long height, long maxTargetSize);

    private void ThrowIfOverTheLimit(string what, int width, int height)
    {
        if (width >= 1 && height >= 1 && width <= MaxTargetSize && height <= MaxTargetSize)
        {
            return;
        }

        SizeRefused(_logger, what, width, height, MaxTargetSize);
        var message = width < 1 || height < 1
            ? $"A {what} of {width} by {height} pixels is not a size: every side must be at least 1 and at most this renderer's limit of {MaxTargetSize} pixels."
            : $"A {what} of {width} by {height} pixels is over this renderer's limit of {MaxTargetSize} pixels on a side.";
        throw new ArgumentOutOfRangeException(
            width < 1 || width > MaxTargetSize ? nameof(width) : nameof(height), message);
    }

    private static void ThrowIfThePassDrawsNothing(RenderPass pass)
    {
        if (pass is < RenderPass.Scene or > RenderPass.Ui)
        {
            throw new ArgumentOutOfRangeException(
                nameof(pass),
                pass,
                $"The {nameof(RenderPass.Scene)}, {nameof(RenderPass.Overlays)} and {nameof(RenderPass.Ui)} passes draw sprites; the {nameof(RenderPass.Shadows)} pass draws shadow casters, of which there are none yet, so it takes neither a camera nor a sprite.");
        }
    }

    private OffscreenTarget ThrowIfNoFrameIsRunning() =>
        _target ?? throw new InvalidOperationException("No frame is running: begin one before drawing or ending it.");
}
