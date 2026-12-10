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
public sealed unsafe partial class Renderer : IRenderer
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

    // The frame between BeginFrame and EndFrame: its command buffer, the target it draws into and when it
    // started. No command buffer means no frame is running.
    private SDL_GPUCommandBuffer* _commands;
    private OffscreenTarget? _target;
    private long _started;

    /// <summary>Creates the renderer on the App's GPU device.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="RendererSettings.FramesInFlight"/> is outside the 1 to 3 SDL allows.
    /// </exception>
    /// <exception cref="PlatformException">SDL would not allow that many frames in flight.</exception>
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

        _app = app;
        _logger = log.CreateLogger(LogCategory);

        if (!SDL_SetGPUAllowedFramesInFlight(app.Device, (uint)settings.FramesInFlight))
        {
            throw GpuCommands.Failure($"allow {settings.FramesInFlight} frames in flight");
        }

        RendererCreated(_logger, app.GpuBackend, app.GpuDevice, settings.FramesInFlight, MaxTargetSize);
    }

    /// <inheritdoc/>
    public int MaxTargetSize => SizeEveryBackendGuarantees;

    /// <inheritdoc/>
    public OffscreenTarget CreateOffscreenTarget(int width, int height)
    {
        if (width < 1 || height < 1)
        {
            throw Refused(
                width,
                height,
                $"A render target of {width} by {height} pixels is not a size: every side must be at least 1 and at most this renderer's limit of {MaxTargetSize} pixels.");
        }

        if (width > MaxTargetSize || height > MaxTargetSize)
        {
            throw Refused(
                width,
                height,
                $"A render target of {width} by {height} pixels is over this renderer's limit of {MaxTargetSize} pixels on a side.");
        }

        return new OffscreenTarget(_app, width, height);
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

        // A render pass with nothing drawn in it: the clear is what the pass does when it begins. Each clear
        // past the first is work for the GPU and next to none for the CPU.
        for (var clear = 0; clear < clears; clear++)
        {
            SDL_EndGPURenderPass(target.BeginClearedPass(commands, clearColour));
        }

        _commands = commands;
        _target = target;
        _started = started;
    }

    /// <inheritdoc/>
    public void DrawQuad(TexturedQuad quad)
    {
        ArgumentNullException.ThrowIfNull(quad);
        quad.ThrowIfDisposed();
        var target = ThrowIfNoFrameIsRunning();

        var pass = target.BeginLoadedPass(_commands);
        quad.Draw(pass);
        SDL_EndGPURenderPass(pass);
    }

    /// <inheritdoc/>
    public FrameStamps EndFrame()
    {
        ThrowIfNoFrameIsRunning();
        var commands = _commands;
        _commands = null;
        _target = null;

        var fence = GpuCommands.SubmitWithFence(commands, "a frame");
        var submitted = Stopwatch.GetTimestamp();
        GpuCommands.WaitForAndRelease(_app.Device, fence, "a frame");
        return new(_started, submitted, Stopwatch.GetTimestamp());
    }

    // What the renderer chose, so an agent reading the log knows which backend and GPU a run drew on.
    [LogMessage(
        LogLevel.Information,
        "Renderer on GPU backend {GpuBackend} and device {GpuDevice}, with {FramesInFlight} frames in flight and a render target limit of {MaxTargetSize} pixels on a side")]
    private static partial void RendererCreated(
        JsonLinesLogger logger, string gpuBackend, string gpuDevice, long framesInFlight, long maxTargetSize);

    // Every target the renderer refuses, with the size asked for and the limit, so an agent sees why.
    [LogMessage(
        LogLevel.Error,
        "Refused a render target of {Width} by {Height} pixels: this renderer's limit is {MaxTargetSize} pixels on a side")]
    private static partial void TargetRefused(JsonLinesLogger logger, long width, long height, long maxTargetSize);

    private ArgumentOutOfRangeException Refused(int width, int height, string message)
    {
        TargetRefused(_logger, width, height, MaxTargetSize);
        return new ArgumentOutOfRangeException(width < 1 || width > MaxTargetSize ? nameof(width) : nameof(height), message);
    }

    private OffscreenTarget ThrowIfNoFrameIsRunning() =>
        _target ?? throw new InvalidOperationException("No frame is running: begin one before drawing or ending it.");
}
