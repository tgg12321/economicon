// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Microsoft.Extensions.Logging;

namespace Economicon.Host;

/// <summary>Construct, run and dispose on the program's main thread. The caller owns the log.</summary>
public sealed partial class GameHost : IDisposable
{
    private readonly int _owner = Environment.CurrentManagedThreadId;
    private readonly JsonLinesLogger _logger;
    private readonly App _app;
    private readonly Renderer _renderer;
    private readonly EventPump _events;
    private readonly Window? _window;
    private readonly WindowTarget? _screen;
    private readonly OffscreenTarget? _offscreen;
    private readonly float _displayScale;
    private readonly List<(NamespacedId Id, DrawView Draw, Action? Close)> _views = [];
    private TakeInput? _inputStep;
    private SimulationDriver? _driver;
    private ActionCommands? _commands;

    private bool _drawing;
    private bool _disposed;

    /// <summary>The host and renderer report, reused on every submission.</summary>
    public HostFrameReport Report { get; } = new();

    /// <summary>Queue input for the next pump while the host is alive.</summary>
    public InjectedInput Injection { get; }

    /// <summary>Load game bindings between frames. The host resolves them after every pump.</summary>
    public InputBindings Bindings { get; } = new();

    /// <summary>
    /// The interface's one say over input, set between frames, run on every frame after the pump and before
    /// the bindings resolve. With none set the host resolves and submits exactly as it would without an
    /// interface at all.
    /// </summary>
    public TakeInput? InputStep
    {
        get => _inputStep;

        set
        {
            RequireOwner();
            _inputStep = value;
        }
    }

    /// <summary>
    /// Use a null title for offscreen rendering. Windows start hidden unless requested. A game hands
    /// <paramref name="art"/> so the pictures its views name come out of its packs; with none, a view can
    /// only draw textures it made itself. A window reports its own display scale, so
    /// <paramref name="displayScale"/> is for offscreen hosts alone.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The display scale is not a positive number.</exception>
    /// <exception cref="ArgumentException">A window was asked for with a display scale of its own.</exception>
    public GameHost(
        JsonLinesLog log, RendererSettings settings, int width, int height,
        string? windowTitle = null, bool visible = false, bool focusable = true, ArtSource? art = null,
        float displayScale = 1)
    {
        ArgumentNullException.ThrowIfNull(log);
        // Not ThrowIfNegativeOrZero: a scale of "not a number" would pass or fail by the sign bit alone.
        if (!(displayScale > 0))
        {
            throw new ArgumentOutOfRangeException(
                nameof(displayScale), displayScale, "A display scale is a positive number of pixels per point.");
        }

        if (windowTitle is not null && displayScale != 1)
        {
            throw new ArgumentException(
                "A window takes its display scale from the display it is on.", nameof(displayScale));
        }

        _displayScale = displayScale;
        _logger = log.CreateLogger("Host");
        // App defaults to offscreen on Windows and Linux, which cannot supply a swapchain.
        _app = new App(videoDriver: windowTitle is null ? null : "windows,cocoa,wayland,x11");
        try
        {
            _events = new EventPump(_app, _logger);
            _renderer = new Renderer(_app, settings, log, art);
            if (windowTitle is null)
            {
                _offscreen = _renderer.CreateOffscreenTarget(width, height);
            }
            else
            {
                _window = new Window(_app, windowTitle, width, height, visible, focusable, log: _logger);
                _screen = _renderer.CreateWindowTarget(_window);
            }

            Injection = _window is null ? new InjectedInput() : new InjectedInput(_window);
            _logger.Write(LogLevel.Information, "Host started on thread {Thread}", _owner);
        }
        catch
        {
            Release();
            throw;
        }
    }

    /// <summary>Register a caller-owned view between frames. Draw order follows registration.</summary>
    public void OpenView(NamespacedId id, DrawView draw)
    {
        RequireOwner();
        ArgumentNullException.ThrowIfNull(draw);
        ValidateId(id);
        Register(id, draw, null);
    }

    private void ValidateId(NamespacedId id)
    {
        if (id == default)
        {
            throw new ArgumentException("A view needs an ID.", nameof(id));
        }

        foreach (var view in _views)
        {
            if (view.Id == id)
            {
                throw new ArgumentException($"View {id} is already open.", nameof(id));
            }
        }
    }

    private void Register(NamespacedId id, DrawView draw, Action? close)
    {
        _views.Add((id, draw, close));
        _logger.Write(LogLevel.Information, "Opened view {View}", id.ToString());
    }

    /// <summary>Open a fresh reader bound to one world and publication. Draw receives a frame-only lease.</summary>
    public void OpenView<T>(
        NamespacedId id, IViewBuffer<T> buffer, Action subscribe, Action unsubscribe,
        Action<ViewFrame, ViewLease<T>> draw, bool interpolate = false)
        where T : struct
    {
        RequireOwner();
        ValidateId(id);
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentNullException.ThrowIfNull(subscribe);
        ArgumentNullException.ThrowIfNull(unsubscribe);
        ArgumentNullException.ThrowIfNull(draw);
        buffer.ClaimReader();
        var reader = new ViewReader<T>(buffer, interpolate, draw, Report, id);
        Report.Shown.EnsureCapacity(_views.Count + 1);
        subscribe();
        Register(id, reader.Draw, unsubscribe);
    }

    /// <summary>Unregister between frames. The caller still owns the view and its resources.</summary>
    public bool CloseView(NamespacedId id)
    {
        RequireOwner();
        for (var i = 0; i < _views.Count; i++)
        {
            if (_views[i].Id == id)
            {
                _views[i].Close?.Invoke();
                _views.RemoveAt(i);
                _logger.Write(LogLevel.Information, "Closed view {View}", id.ToString());
                return true;
            }
        }

        return false;
    }

    /// <summary>Width and height in pixels of the last picture.</summary>
    public (int Width, int Height) Size
    {
        get
        {
            RequireOwner();
            return PixelSize;
        }
    }

    // The same size, readable while a view is drawing, which the public one is not.
    private (int Width, int Height) PixelSize =>
        _screen is null ? (_offscreen!.Width, _offscreen.Height) : (_screen.Width, _screen.Height);

    /// <summary>Requests a new logical window size. The next frame uses the actual pixel size.</summary>
    public void Resize(int width, int height)
    {
        RequireOwner();
        (_window ?? throw new InvalidOperationException("An offscreen host has no window.")).Resize(width, height);
    }

    /// <summary>Pumps events and submits a picture. The report is reused on the next frame.</summary>
    public FrameReport NextFrame(Rgba clear)
    {
        RequireOwner();
        _driver?.CheckFault();
        Report.ResponseLatency = null;
        Report.RefusedOrders = 0;
        _pumpStart = Stopwatch.GetTimestamp();
        _events.NextFrame();
        Bindings.Resolve(_events.Input, WhatTheInterfaceTook());
        Report.HostFrame = _events.Input.Frame;
        Report.PumpedFrame = _events.Input.HasPress ? Report.HostFrame : null;
        Report.ResponseFrame = null;
        Report.Shown.Clear();
        if (_events.Input.WindowCloseRequested)
        {
            RequestStop();
        }

        if (!StopRequested)
        {
            _commands?.SubmitWhatWasPressed(Bindings);
        }

        return DrawEveryView(clear);
    }

    // Each view draws into one frame, over a picture cleared to the same colour.
    private FrameReport DrawEveryView(Rgba clear)
    {
        if (_screen is null)
        {
            _renderer.BeginFrame(_offscreen!, clear, clears: 1);
        }
        else
        {
            _renderer.BeginFrame(_screen, clear, clears: 1);
        }

        _drawing = true;
        FrameReport report;
        try
        {
            var frame = new ViewFrame(
                _renderer, _events.Input, Bindings, Report,
                _screen is null ? _displayScale : _screen.DisplayScale,
                PixelSize);
            foreach (var view in _views)
            {
                view.Draw(frame);
            }
        }
        finally
        {
            _drawing = false;
            // Finish even a partial picture so a failed draw never strands an open command buffer.
            report = _renderer.EndFrame();
            Report.Render = report;
        }

        return report;
    }

    // A press that began on the game stays with the game until the button comes up, however far over the
    // interface the pointer travels meanwhile (goal.md of work/m5-widgets, "Claiming input").
    private bool _pressedOnTheGame;

    private TakenInput WhatTheInterfaceTook()
    {
        if (_inputStep is null)
        {
            return default;
        }

        var taken = _inputStep(_events.Input);
        if (_pressedOnTheGame)
        {
            // The frame the button comes up in is still the game's: it is the release of its own press.
            _pressedOnTheGame = AnyMouseButtonHeld(_events.Input);
            return taken with { PointerIsTaken = false };
        }

        if (!taken.PointerIsTaken && AnyMouseButtonHeld(_events.Input))
        {
            _pressedOnTheGame = true;
        }

        return taken;
    }

    // Which buttons a mouse has is the machine's and not content, so naming all of them is naming the set.
    private static bool AnyMouseButtonHeld(InputState input) =>
        input.IsMouseButtonHeld(MouseButton.Left)
        || input.IsMouseButtonHeld(MouseButton.Middle)
        || input.IsMouseButtonHeld(MouseButton.Right)
        || input.IsMouseButtonHeld(MouseButton.Extra1)
        || input.IsMouseButtonHeld(MouseButton.Extra2);

    private long _pumpStart;

    /// <summary>The graphics driver selected by SDL.</summary>
    public string? GpuBackend => _app.GpuBackend;

    /// <summary>Drain GPU work between frames and attribute the last submission's response. For measurement only.</summary>
    public void WaitForFrame()
    {
        RequireOwner();
        _renderer.WaitForSubmittedFrames();
        if (Report.Render is { } render && render.CompletedFrame == render.SubmittedFrame &&
            Report.ResponseFrame == Report.HostFrame && Report.PumpedFrame == Report.HostFrame)
        {
            Report.ResponseLatency = Stopwatch.GetElapsedTime(_pumpStart, _renderer.CompletedTimestamp);
        }
    }

    /// <summary>Downloads the last picture into an exactly sized RGBA buffer.</summary>
    public void ReadPixels(Span<byte> pixels)
    {
        RequireOwner();
        if (_screen is null)
        {
            _offscreen!.ReadPixels(pixels);
        }
        else
        {
            _screen.ReadPixels(pixels);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        RequireOwner();
        _disposed = true;
        try
        {
            _driver?.Dispose();
            foreach (var view in _views)
            {
                view.Close?.Invoke();
                _logger.Write(LogLevel.Information, "Closed view {View}", view.Id.ToString());
            }

            _views.Clear();
        }
        finally
        {
            Release();
        }

        _logger.Write(LogLevel.Information, "Host stopped on thread {Thread}", _owner);
        _driver?.CheckFault(stopping: true);
    }

    private void RequireOwner(bool duringDraw = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_drawing && !duringDraw)
        {
            throw new InvalidOperationException("This host operation must run between frames.");
        }

        if (_owner != Environment.CurrentManagedThreadId)
        {
            throw new InvalidOperationException($"This host belongs to thread {_owner}.");
        }
    }

    private void Release()
    {
        // Drain GPU submissions before releasing the target. Construction may have failed partway.
        _renderer?.Dispose();
        _screen?.Dispose();
        _offscreen?.Dispose();
        _window?.Dispose();
        _app.Dispose();
    }
}
