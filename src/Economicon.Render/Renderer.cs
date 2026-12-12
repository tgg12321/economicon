// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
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
    private const int FewestFramesInFlight = 1;
    private const int MostFramesInFlight = 3;

    private readonly App _app;
    private readonly JsonLinesLogger _logger;
    private readonly SpriteQueue _sprites;
    private readonly TextureUploads _uploads;

    // The camera each pass draws through, as the transform from world units to clip space the sprite shader
    // takes, and which of the passes this frame has given one. Both are made once, so a frame allocates
    // nothing.
    private readonly Vector4[] _worldToClip = new Vector4[SpriteQueue.PassCount];
    private readonly bool[] _hasCamera = new bool[SpriteQueue.PassCount];

    // The one report every frame of this renderer fills, so a frame allocates nothing, and when the GPU
    // reported the frame before this one finished, which is where a frame time is measured from.
    private readonly FrameReport _report = new();
    private long _previousFinished;
    private bool _hasFinishedAFrame;

    // The frame between BeginFrame and EndFrame: its command buffer, the target it draws into and when it
    // started. No command buffer means no frame is running.
    private SDL_GPUCommandBuffer* _commands;
    private OffscreenTarget? _target;
    private long _started;
    private int _spritesSkipped;

    /// <summary>Creates the renderer on the App's GPU device.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="RendererSettings.FramesInFlight"/> is outside the 1 to 3 SDL allows,
    /// <see cref="RendererSettings.SpritesPerFrame"/> is 0 or below, or
    /// <see cref="RendererSettings.UploadBytesPerFrame"/> is below one row of the largest texture allowed.
    /// </exception>
    /// <exception cref="PlatformException">SDL would not allow that many frames in flight, or the sprite pipeline could not be created.</exception>
    public Renderer(App app, RendererSettings settings, JsonLinesLog log)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(log);
        if (settings.FramesInFlight is < FewestFramesInFlight or > MostFramesInFlight)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.FramesInFlight,
                $"A renderer runs between {FewestFramesInFlight} and {MostFramesInFlight} frames in flight, the range SDL allows.");
        }

        if (settings.SpritesPerFrame < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.SpritesPerFrame,
                "A renderer draws at least one sprite a frame.");
        }

        var bytesOfTheLongestRow = SizeEveryBackendGuarantees * OffscreenTarget.BytesPerPixel;
        if (settings.UploadBytesPerFrame < bytesOfTheLongestRow)
        {
            throw new ArgumentOutOfRangeException(
                nameof(settings),
                settings.UploadBytesPerFrame,
                $"A frame carries at least one row of the largest texture this renderer allows, which is {bytesOfTheLongestRow} bytes.");
        }

        _app = app;
        _logger = log.CreateLogger(LogCategory);

        if (!SDL_SetGPUAllowedFramesInFlight(app.Device, (uint)settings.FramesInFlight))
        {
            throw GpuCommands.Failure($"allow {settings.FramesInFlight} frames in flight");
        }

        _sprites = new SpriteQueue(app, settings.SpritesPerFrame);
        _uploads = new TextureUploads(app, settings.UploadBytesPerFrame);
        RendererCreated(
            _logger,
            app.DeviceBackend,
            app.GpuDevice,
            settings.FramesInFlight,
            settings.SpritesPerFrame,
            settings.UploadBytesPerFrame,
            MaxTargetSize);
    }

    /// <inheritdoc/>
    public int MaxTargetSize => SizeEveryBackendGuarantees;

    /// <summary>
    /// The bytes the renderer's upload thread had allocated when it last finished copying a texture's rows,
    /// so a measurement of a frame counts its bytes beside the frame thread's
    /// (<c>Economicon.Testing.Allocation.MeasureEveryThread</c>). It only ever rises, and a reading taken
    /// between two frames holds whatever the chunks before it allocated.
    /// </summary>
    public long BytesTheUploadThreadAllocated => _uploads.AllocatedOnTheUploadThread;

    /// <inheritdoc/>
    public OffscreenTarget CreateOffscreenTarget(int width, int height)
    {
        ThrowIfOverTheLimit("render target", width, height);
        return new OffscreenTarget(_app, width, height);
    }

    /// <inheritdoc/>
    public Texture CreateTexture(int width, int height, ReadOnlyMemory<byte> pixels)
    {
        ThrowIfOverTheLimit("texture", width, height);
        var byteCount = checked(width * height * OffscreenTarget.BytesPerPixel);
        if (pixels.Length != byteCount)
        {
            throw new ArgumentException(
                $"A {width} by {height} texture is made from {byteCount} bytes, not {pixels.Length}.",
                nameof(pixels));
        }

        // The pixels are read on the upload thread alone, so nothing here touches them.
        var texture = new Texture(_app, width, height, pixels);
        _uploads.Add(texture);
        return texture;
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

        var started = Stopwatch.GetTimestamp();
        var commands = GpuCommands.Acquire(_app.Device);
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
        _started = started;
        _spritesSkipped = 0;

        // A camera belongs to the frame that gave it, so every frame says again where each pass looks.
        _hasCamera.AsSpan().Clear();
    }

    /// <inheritdoc/>
    public void UseCamera(RenderPass pass, in OrthographicCamera camera)
    {
        var target = ThrowIfNoFrameIsRunning();
        ThrowIfThePassDrawsNothing(pass);
        if (camera.Zoom <= 0 || !float.IsFinite(camera.Zoom))
        {
            throw new ArgumentOutOfRangeException(
                nameof(camera),
                camera.Zoom,
                "A camera's zoom is how many pixels one world unit covers, which is a finite number above 0.");
        }

        if (!float.IsFinite(camera.Position.X) || !float.IsFinite(camera.Position.Y))
        {
            throw new ArgumentOutOfRangeException(
                nameof(camera), camera.Position, "A camera's position is a world point of two finite numbers.");
        }

        if (_hasCamera[(int)pass])
        {
            throw new InvalidOperationException(
                $"The {pass} pass was already given this frame's camera: a pass draws with one camera a frame.");
        }

        // World units to clip space, where the target spans -1 to 1 with up positive. The camera's position
        // lands at the middle of the target and its zoom scales both axes, under the convention x to the
        // right and y down (work/m4-render-core/progress.md, T1 and T4).
        var across = camera.Zoom * 2f / target.Width;
        var down = -camera.Zoom * 2f / target.Height;
        _worldToClip[(int)pass] = new Vector4(
            across, down, -camera.Position.X * across, -camera.Position.Y * down);
        _hasCamera[(int)pass] = true;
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

        if (!_hasCamera[(int)pass])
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
    public FrameReport EndFrame()
    {
        var target = ThrowIfNoFrameIsRunning();
        var commands = _commands;
        _commands = null;
        _target = null;

        // On the stack, so the frame's own numbers cost no allocation on the way to the report.
        Span<PassReport> passes = stackalloc PassReport[SpriteQueue.PassCount];
        int uploadedBytes;
        try
        {
            uploadedBytes = Fill(commands, target, passes);
        }
        catch (PlatformException)
        {
            SDL_CancelGPUCommandBuffer(commands);
            _sprites.Reset();
            _uploads.FrameCancelled();
            throw;
        }

        _sprites.Reset();
        var fence = GpuCommands.SubmitWithFence(commands, "a frame");
        var submitted = Stopwatch.GetTimestamp();

        // The wait returns where the GPU has reported the frame finished, so the clock read right after it is
        // that frame's end and the interval between two such reads is the frame time (progress.md, T5).
        GpuCommands.WaitForAndRelease(_app.Device, fence, "a frame");
        var finished = Stopwatch.GetTimestamp();
        var frameTime = Stopwatch.GetElapsedTime(_hasFinishedAFrame ? _previousFinished : _started, finished);
        _previousFinished = finished;
        _hasFinishedAFrame = true;

        // The GPU has run the frame, so the rows it copied in are the textures' own from here on.
        _uploads.FrameFinished();

        _report.Fill(
            frameTime,
            Stopwatch.GetElapsedTime(_started, submitted),
            target.Width,
            target.Height,
            _spritesSkipped,
            uploadedBytes,
            passes);
        return _report;
    }

    // Everything the frame tells the GPU to do, in the order it must be told: the textures' pixels and the
    // frame's sprite records first, then the passes in the order RenderPass declares them (design section
    // 10). The shadow pass runs with nothing drawn in it until there are shadow casters.
    private int Fill(SDL_GPUCommandBuffer* commands, OffscreenTarget target, Span<PassReport> passes)
    {
        var uploadedBytes = _uploads.UploadedBytesOf(commands);
        _sprites.Upload(commands);
        for (var pass = 0; pass < SpriteQueue.PassCount; pass++)
        {
            var drawing = target.BeginLoadedPass(commands);
            passes[pass] = _sprites.Draw(drawing, commands, (RenderPass)pass, _worldToClip[pass]);
            SDL_EndGPURenderPass(drawing);
        }

        return uploadedBytes;
    }

    /// <summary>
    /// Stops the upload thread and releases the GPU objects the renderer's frames draw with, before its
    /// <see cref="App"/>. The textures and targets it made are the caller's to dispose.
    /// </summary>
    public void Dispose()
    {
        _uploads.Dispose();
        _sprites.Dispose();
    }

    // What the renderer chose, so an agent reading the log knows which backend and GPU a run drew on.
    [LogMessage(
        LogLevel.Information,
        "Renderer on GPU backend {GpuBackend} and device {GpuDevice}, with {FramesInFlight} frames in flight, {SpritesPerFrame} sprites a frame, {UploadBytesPerFrame} bytes of texture upload a frame and a render target limit of {MaxTargetSize} pixels on a side")]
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
