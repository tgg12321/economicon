// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Render;
using Microsoft.Extensions.Logging;

namespace Mercator.Host;

/// <summary>Construct, run and dispose on the program's main thread. The caller owns the log.</summary>
public sealed partial class GameHost : IDisposable
{
    // What the log calls a start-up that named no driver at all and left SDL to pick, which is every start-up
    // outside Windows (GpuStart.OrderOn).
    private const string NoDriverInParticular = "no driver in particular";

    private readonly int _owner = Environment.CurrentManagedThreadId;
    private readonly JsonLinesLogger _logger;
    private readonly App _app;
    private readonly Renderer _renderer;
    private readonly EventPump _events;
    private readonly Window? _window;
    private readonly WindowTarget? _screen;
    private OffscreenTarget? _offscreen;
    private readonly float _displayScale;
    private readonly List<(NamespacedId Id, DrawView Draw, Action? Close)> _views = [];
    private TakeInput? _inputStep;
    private SimulationDriver? _driver;
    private ActionCommands? _commands;

    private readonly long[] _pumpStarts;
    private readonly bool[] _carriedResponse;
    private long _attributed;
    private bool _drawing;
    private bool _disposed;

    /// <summary>The host and renderer report, reused on every submission.</summary>
    public HostFrameReport Report { get; } = new();

    /// <summary>Queue input for the next pump while the host is alive.</summary>
    public InjectedInput Injection { get; }

    /// <summary>
    /// Whether the host has asked the system for text on its window, which it does while the interface says
    /// a field is being typed in (<see cref="TakenInput.TextIsBeingTyped"/>). A host with no window has
    /// nothing to ask, and reads false whatever its interface says.
    /// </summary>
    public bool TextInputStarted => _window?.TextInputStarted ?? false;

    /// <summary>Load game bindings between frames. The host resolves them after every pump.</summary>
    public InputBindings Bindings { get; }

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
    /// <paramref name="displayScale"/> is for offscreen hosts alone. A host that is to open the machine's
    /// own sound device is built with <paramref name="playsSound"/> set, which starts the audio side of the
    /// platform with the rest of it; a host that makes no sound should not pay for that and does not
    /// (<see cref="OpenSound(Mercator.Audio.Mixer)"/>). A game whose player may move an action onto a key
    /// of their own hands over the run's registry as <paramref name="playerSettings"/>, which is where
    /// <see cref="InputBindings.Rebind"/> keeps the change; a host given none has the packs' bindings and
    /// refuses a rebinding. A game whose player has chosen a graphics driver hands it over as
    /// <paramref name="chosenGpuDriver"/>, one of <see cref="GpuDrivers"/>; a choice this system cannot start
    /// falls back to the drivers behind it, and <see cref="GpuStart"/> says what happened.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The display scale is not a positive number.</exception>
    /// <exception cref="ArgumentException">A window was asked for with a display scale of its own.</exception>
    public GameHost(
        JsonLinesLog log, RendererSettings settings, int width, int height,
        string? windowTitle = null, bool visible = false, bool focusable = true, ArtSource? art = null,
        float displayScale = 1, bool playsSound = false, PlayerSettings? playerSettings = null,
        string? chosenGpuDriver = null)
    {
        ArgumentNullException.ThrowIfNull(log);
        Bindings = new InputBindings(playerSettings);
        CheckTheDisplayScale(displayScale, windowTitle);
        _displayScale = displayScale;
        _logger = log.CreateLogger("Host");
        // App defaults to offscreen on Windows and Linux, which cannot supply a swapchain.
        _app = new App(
            videoDriver: windowTitle is null ? null : "windows,cocoa,wayland,x11", playSound: playsSound,
            chosenGpuDriver: chosenGpuDriver);
        _playsSound = playsSound;
        try
        {
            // Before the renderer, which is the first thing a driver that came up and then misbehaves breaks:
            // the log of such a run still says which driver it was and what it was asked for.
            LogTheGpuStart();
            _events = new EventPump(_app, _logger);
            _renderer = new Renderer(_app, settings, log, art);
            if (windowTitle is null)
            {
                _offscreen = _renderer.CreateOffscreenTarget(width, height);
            }
            else
            {
                _window = new Window(_app, windowTitle, width, height, visible: visible, focusable: focusable, log: _logger);
                _screen = _renderer.CreateWindowTarget(_window);
            }

            // One slot more than the frames in flight: the renderer retires a submission before that many newer
            // ones exist, so a pump start is never overwritten before its completion has been attributed.
            _pumpStarts = new long[settings.FramesInFlight + 1];
            _carriedResponse = new bool[settings.FramesInFlight + 1];
            Injection = _window is null ? new InjectedInput(_app) : new InjectedInput(_window);
            _logger.Write(LogLevel.Information, "Host started on thread {Thread}", _owner);
        }
        catch
        {
            Release();
            throw;
        }
    }

    private static void CheckTheDisplayScale(float displayScale, string? windowTitle)
    {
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

    // What a view is told about the display: the window's own reading where there is a window, and otherwise
    // what the host was told at construction. A picture of a view is drawn for the same display as a frame.
    private float DisplayScale => _screen is null ? _displayScale : _screen.DisplayScale;

    /// <summary>Requests a new logical window size. The next frame uses the actual pixel size.</summary>
    public void Resize(int width, int height)
    {
        RequireOwner();
        (_window ?? throw new InvalidOperationException("An offscreen host has no window.")).Resize(width, height);
    }

    /// <summary>The graphics driver selected by SDL.</summary>
    public string? GpuBackend => _app.GpuBackend;

    /// <summary>
    /// SDL's names for the graphics drivers this system offers, in the order SDL itself tries them, which is
    /// what a game offers a player to choose from. It can be read before a host exists, so the choice is in
    /// hand by the time the device is created.
    /// </summary>
    public static ImmutableArray<string> GpuDrivers => App.GpuDrivers;

    /// <summary>
    /// How this host reached its graphics device: the driver it asked for, the driver the device runs on and
    /// every driver it tried on the way with the reason each failed. A game shows it to a player whose chosen
    /// driver did not start.
    /// </summary>
    // Every host creates a GPU device, so its App always has the record.
    public GpuStart GpuStart => _app.GpuStart!;

    /// <summary>The name the graphics driver gives the device, for reports only: its form differs by driver.</summary>
    public string? GpuDevice => _app.GpuDevice;

    // One line per run: the driver asked for, the driver the device runs on and the reason every driver that
    // failed gave, because a player whose game came up on his second driver has only this to say why
    // (goal.md, *Done when*).
    private void LogTheGpuStart()
    {
        var start = GpuStart;
        _logger.Write(
            LogLevel.Information,
            "GPU device on {Driver}, asked for {AskedFor}{Fallback}",
            start.Used,
            start.AskedFor ?? NoDriverInParticular,
            FallbackReasons(start));
    }

    private static string FallbackReasons(GpuStart start) =>
        start.FellBack
            ? ", after "
                + string.Join(
                    "; ",
                    start.Tried
                        .Where(attempt => attempt.Failure is not null)
                        .Select(attempt => $"{attempt.Driver ?? NoDriverInParticular} failed: {attempt.Failure}"))
            : string.Empty;

    /// <summary>
    /// How many textures this host carried to the GPU on a thread that was not running its frames. The frame
    /// never waits for a load (docs, design section 4.2) and since the handover takes no lock there is no wait
    /// of a frame's left to count, so a host that loads while it draws reports instead that the work stayed
    /// off its frames (work/frame-handoff/questions.md, A3).
    /// </summary>
    public long TexturesCarriedOffTheFrameThread => _renderer.TexturesCarriedOffTheFrameThread;

    /// <summary>
    /// The bytes the threads this host loads on have allocated: the one that reads and decodes art files and
    /// the one that carries pixels to the GPU. A measurement of a frame counts them apart from the frame
    /// thread's own, which allocates nothing (work/m4-frame-bench/goal.md).
    /// </summary>
    public long BytesTheLoadingThreadsAllocated =>
        _renderer.BytesTheLoadingThreadAllocated + _renderer.BytesTheUploadThreadAllocated;

    /// <summary>Where each frame's time goes, off unless a diagnostic sets a trace before the first frame.</summary>
    public FenceTrace? Fences
    {
        get => _renderer.Fences;
        set => _renderer.Fences = value;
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
            FinishTheRecordingBeforeClosing();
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
        // Captures first: one still being written reads the target it was taken from and the device itself.
        _recording?.Dispose();
        _captures?.Dispose();

        // Drain GPU submissions before releasing the target. Construction may have failed partway.
        _renderer?.Dispose();
        _screen?.Dispose();
        _offscreen?.Dispose();
        _viewPicture?.Dispose();
        _window?.Dispose();

        // Before the App, which owns the SDL the device was opened through. Only a host that opened one of
        // its own has anything to close, and the call is kept out of this body so that releasing a host that
        // made no sound names no type of the audio assembly (PumpTheSound says why).
        if (_sounding)
        {
            CloseWhateverDeviceItOpened();
        }

        _app.Dispose();
    }
}
