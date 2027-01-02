// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using SDL;
using static SDL.SDL3;

namespace Mercator.Platform;

/// <summary>
/// The one owner of SDL's process-wide state: SDL itself, the GPU device and, when it is asked for them, the
/// machine's gamepads, with no window. Whoever builds
/// the host creates it and hands it on; nothing reaches it through a static. One may exist in a process at a
/// time.
/// </summary>
public sealed unsafe partial class App : IDisposable
{
    // SDL_WasInit answers for every subsystem when asked about none.
    private const SDL_InitFlags EverySubsystem = default;

    private readonly int _owningThread;

    private SDL_GPUDevice* _device;
    private bool _running;

    // Built when something first wants a key's or a button's name - a verbose log line, or a frame's state
    // as JSON - and kept for the rest of the run. It hangs off the App because the engine holds no static
    // state of its own (design principle 4), and because a run that never logs or serializes input should
    // not pay for the names at all.
    private InputNames? _names;
    private InjectedText? _injectedText;

    /// <summary>Starts SDL and creates the GPU device, with no window.</summary>
    /// <param name="gpuDriver">
    /// SDL's name of the GPU backend to measure on (direct3d12, vulkan, metal), or null for the engine's own
    /// order. It is the backend or nothing: a start that cannot have it throws rather than falling back, so a
    /// benchmark never measures a backend it did not name. A player's choice is
    /// <paramref name="chosenGpuDriver"/>, which does fall back; naming both uses this one.
    /// </param>
    /// <param name="createGpuDevice">
    /// False for an App that only opens a window and reads input: SDL still starts, with video and events,
    /// but no GPU device is created and nothing can be drawn. A device takes a moment to create and needs a
    /// driver the machine may not have, so work that never draws does without one.
    /// </param>
    /// <param name="playSound">
    /// True for an App a <see cref="SystemSoundDevice"/> plays sound through: SDL's audio subsystem starts
    /// with the rest. It is off by default because starting it finds the machine's devices and loads its
    /// audio library, which work that makes no sound should not pay for.
    /// </param>
    /// <param name="audioDriver">
    /// SDL's name of the audio backend to use (wasapi, pulseaudio, coreaudio, dummy), or null for the one SDL
    /// picks. A test names "dummy", SDL's backend that takes samples at a device's pace and plays none, so no
    /// check on anyone's PC opens a real device (goal.md, *Risks and unknowns*). It is only read when
    /// <paramref name="playSound"/> is true.
    /// </param>
    /// <param name="readGamepads">
    /// True for an App that reads gamepads, which a game host wants: with it false the input state carries no
    /// gamepad whatever is plugged in, and no device can be injected. It is off by default because finding
    /// the machine's devices takes SDL about a second even when none is plugged in (measured on the owner's
    /// PC, work/m4-platform-input/progress.md, T4), which work that only draws, or only reads the keyboard
    /// and mouse, should not pay.
    /// </param>
    /// <param name="videoDriver">
    /// SDL's name of the video driver to use (windows, x11, wayland, cocoa, offscreen), or null for a window
    /// that is nowhere on screen and so needs no display. A window a person is to look at needs the system's
    /// own driver, which SDL lists first in SDL_GetVideoDriver.
    /// </param>
    /// <param name="chosenGpuDriver">
    /// SDL's name of the GPU backend a player chose, or null for none. It is asked for first and the
    /// platform's own order follows it, so a choice this system cannot start, or does not have at all, never
    /// keeps the game from starting; <see cref="GpuStart"/> says what was asked for and what was used. SDL's
    /// own SDL_GPU_DRIVER environment variable comes before it.
    /// </param>
    /// <exception cref="PlatformException">SDL could not start or could not create a GPU device.</exception>
    public App(
        string? gpuDriver = null,
        bool createGpuDevice = true,
        string? videoDriver = null,
        bool readGamepads = false,
        bool playSound = false,
        string? audioDriver = null,
        string? chosenGpuDriver = null)
        : this(
            gpuDriver,
            chosenGpuDriver,
            gpuDriverOrder: null,
            createGpuDevice,
            videoDriver,
            readGamepads,
            playSound,
            audioDriver)
    {
    }

    // The drivers to walk rather than the ones this platform names, for the tests: a fallback over a driver
    // SDL cannot prepare, and a start where no driver works, happen on no machine on demand, so the order is
    // what a test stands a failing driver in.
    internal App(ImmutableArray<string?> gpuDriverOrder)
        : this(
            gpuDriver: null,
            chosenGpuDriver: null,
            gpuDriverOrder,
            createGpuDevice: true,
            videoDriver: null,
            readGamepads: false,
            playSound: false,
            audioDriver: null)
    {
    }

    private App(
        string? gpuDriver,
        string? chosenGpuDriver,
        ImmutableArray<string?>? gpuDriverOrder,
        bool createGpuDevice,
        string? videoDriver,
        bool readGamepads,
        bool playSound,
        string? audioDriver)
    {
        // Dispose shuts all of SDL down, so a second App would lose SDL when the first is disposed.
        if (SDL_WasInit(EverySubsystem) != default)
        {
            throw new InvalidOperationException(
                "SDL is already running in this process: only one App may exist at a time. Dispose the other first.");
        }

        StartSdl(videoDriver, readGamepads, playSound, audioDriver);

        // SDL's window and event functions belong to the thread that started its video subsystem, which SDL
        // itself calls the main thread (SDL_IsMainThread). A host that called them from another thread would
        // behave differently on each system, so this App holds every caller to the one it was created on
        // (work/m4-platform-input/progress.md, T1).
        _owningThread = Environment.CurrentManagedThreadId;
        _running = true;

        if (createGpuDevice)
        {
            (GpuBackend, GpuDevice, DriverDiagnostics, GpuStart) =
                CreateDevice(gpuDriver, chosenGpuDriver, gpuDriverOrder);
        }
    }

    /// <summary>
    /// The SDL this process loaded, as "major.minor.micro (revision)", for reports. It can be read with no
    /// App: a report of why SDL could not start still says which SDL it was.
    /// </summary>
    public static string SdlVersion
    {
        get
        {
            var version = SDL_GetVersion();
            return $"{SDL_VERSIONNUM_MAJOR(version)}.{SDL_VERSIONNUM_MINOR(version)}.{SDL_VERSIONNUM_MICRO(version)} ({SDL_GetRevision()})";
        }
    }

    /// <summary>
    /// SDL's names for the GPU backends the SDL in use was built with, in the order SDL itself tries them:
    /// direct3d12 before vulkan on Windows. It can be read with no App and no GPU device, because SDL answers
    /// out of a table it compiled in, so a start-up that has to offer a player a driver, or check the one he
    /// chose, needs nothing running to do it.
    /// </summary>
    public static ImmutableArray<string> GpuDrivers
    {
        get
        {
            var count = SDL_GetNumGPUDrivers();
            var drivers = ImmutableArray.CreateBuilder<string>(count);
            for (var index = 0; index < count; index++)
            {
                drivers.Add(
                    SDL_GetGPUDriver(index)
                    ?? throw new PlatformException($"SDL did not name its GPU driver {index} of {count}: {SDL_GetError()}"));
            }

            return drivers.MoveToImmutable();
        }
    }

    /// <summary>
    /// SDL's name for the GPU backend the device runs on: direct3d12, vulkan or metal. Null in an App created
    /// without a GPU device.
    /// </summary>
    public string? GpuBackend { get; }

    /// <summary>
    /// The name the driver gives the device, for reports only: its form differs by driver. Null in an App
    /// created without a GPU device.
    /// </summary>
    public string? GpuDevice { get; }

    /// <summary>
    /// True when this App's device was created in SDL's debug mode and its driver's messages are being
    /// written to standard error, which <see cref="DriverDiagnosticsHint"/> asks for. False in an App created
    /// without a GPU device.
    /// </summary>
    public bool DriverDiagnostics { get; }

    /// <summary>
    /// How this App reached its GPU device: the driver it asked for, the driver it got, and every driver it
    /// tried on the way with the reason each failed. Null in an App created without a GPU device.
    /// </summary>
    public GpuStart? GpuStart { get; }

    // How many frames have begun through this App: 0 until the pump runs its first. It belongs to the App
    // rather than to the pump because the window is created before the first frame and its log line carries
    // the frame number too, which is what puts every line of a run in order.
    internal long Frame { get; private set; }

    // For Mercator.Render alone (InternalsVisibleTo in the project file): drawing needs the device, and no
    // SDL type may show in a public signature.
    internal SDL_GPUDevice* Device => _device is not null ? _device : throw NothingToDrawOn();

    // The backend a shader has to have been compiled for, for Mercator.Render alone. Set with the device,
    // so it is there whenever the device is.
    internal string DeviceBackend => GpuBackend ?? throw NothingToDrawOn();

    /// <summary>
    /// The displays the system is showing, in the order it lists them, which is the order a window with
    /// nowhere to go falls back to. A fresh list every call: a player plugs a display in and takes one away
    /// while the game runs.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not list the displays or describe one of them.</exception>
    public Display[] ListDisplays()
    {
        RequireOwningThread(nameof(ListDisplays));
        return Displays.OnTheSystem();
    }

    /// <summary>Releases the GPU device and shuts SDL down.</summary>
    public void Dispose()
    {
        // Only once: by a second call SDL may belong to a later App.
        if (_running)
        {
            ShutDown();
        }
    }

    internal InputNames Names => _names ??= new InputNames();

    // The pump begins a frame: every line the window and the input state write from here on carries this
    // number.
    internal void BeginFrame() => Frame++;

    // An injected text event carries a pointer SDL neither copies nor frees, so the text lives in an arena of
    // the App's own until the pump has copied it out (work/m5-keyboard-text-entry/progress.md, T1). Made on
    // the first injection, so an App that never injects pins nothing.
    internal InjectedText InjectedText => _injectedText ??= new InjectedText();

    internal void ReleaseInjectedText(byte* text) => _injectedText?.Release(text);

    // SDL's window and event functions belong to the thread that started its video subsystem (T1's decision
    // record). Nothing but an integer comparison when the thread is right, so a frame that pumps pays nothing.
    internal void RequireOwningThread(string call)
    {
        if (Environment.CurrentManagedThreadId != _owningThread)
        {
            throw new InvalidOperationException(
                $"{call} belongs to the thread this App was created on ({_owningThread}), and was called on "
                + $"thread {Environment.CurrentManagedThreadId}. SDL's window and event functions belong to "
                + "the thread that started its video subsystem.");
        }
    }

    // A GPU device needs SDL's video subsystem even with no window (SDL_GPUSelectBackend). With no window,
    // SDL's offscreen video driver is enough, and unlike the system's it needs no display (a build server has
    // none). macOS is the exception: Metal draws only through the Cocoa driver (METAL_PrepareDriver), which
    // exists only there and only on the main thread, so it is tried first. A driver the caller names wins
    // over the environment, the way a named GPU driver does; with no name, a driver in SDL's SDL_VIDEO_DRIVER
    // environment variable still wins over the two below (measured: that variable set to windows puts a
    // window on screen on the owner's PC, where this default would have given the offscreen driver).
    private void StartSdl(string? videoDriver, bool readGamepads, bool playSound, string? audioDriver)
    {
        if (videoDriver is not null)
        {
            SDL_SetHintWithPriority(SDL_HINT_VIDEO_DRIVER, videoDriver, SDL_HintPriority.SDL_HINT_OVERRIDE);
        }
        else
        {
            SDL_SetHint(SDL_HINT_VIDEO_DRIVER, "cocoa,offscreen"u8);
        }

        var subsystems = SDL_InitFlags.SDL_INIT_VIDEO;

        if (playSound)
        {
            // SDL reads the backend from this hint as its audio subsystem starts, and an overriding hint wins
            // over its own SDL_AUDIO_DRIVER environment variable, the way a named video driver does: that is
            // what holds a test to the dummy backend whatever the machine it runs on has.
            if (audioDriver is not null)
            {
                SDL_SetHintWithPriority(SDL_HINT_AUDIO_DRIVER, audioDriver, SDL_HintPriority.SDL_HINT_OVERRIDE);
            }

            subsystems |= SDL_InitFlags.SDL_INIT_AUDIO;
        }

        if (readGamepads)
        {
            // Without this, SDL drops every gamepad button going down while the process has a window that
            // does not hold the keyboard, and keeps the ones coming up: a hidden window never holds it, so no
            // press would be seen at all. It has to be set before the gamepad subsystem starts, which reads
            // it through a callback registered at its own start (work/m4-platform-input/progress.md, T1). Set
            // at the normal priority, so SDL's own environment variable for it still wins (SDL_hints.c,
            // SDL_GetHint).
            SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, "1"u8);
            subsystems |= SDL_InitFlags.SDL_INIT_GAMEPAD;
        }

        if (!SDL_InitSubSystem(subsystems))
        {
            throw ShutDownAfter($"SDL could not start its {Named(subsystems)}");
        }
    }

    // The subsystems asked for, named as a person reads them, so a failure says which one SDL would not
    // start. Only the failure path builds this, so what it allocates costs a run nothing.
    private static string Named(SDL_InitFlags subsystems)
    {
        var names = new List<string>(3);
        if (subsystems.HasFlag(SDL_InitFlags.SDL_INIT_VIDEO))
        {
            names.Add("video");
        }

        if (subsystems.HasFlag(SDL_InitFlags.SDL_INIT_AUDIO))
        {
            names.Add("audio");
        }

        if (subsystems.HasFlag(SDL_InitFlags.SDL_INIT_GAMEPAD))
        {
            names.Add("gamepad");
        }

        return names.Count == 1
            ? $"{names[0]} subsystem"
            : $"{string.Join(" and ", names)} subsystems";
    }

    private Exception NothingToDrawOn() =>
        _running
            ? new InvalidOperationException("This App was created without a GPU device, so nothing can be drawn with it.")
            : new ObjectDisposedException(nameof(App));

    private PlatformException ShutDownAfter(string failure)
    {
        // Read first: shutting SDL down clears its error text.
        var error = SDL_GetError();
        ShutDown();
        return new PlatformException($"{failure}: {error}");
    }

    private void ShutDown()
    {
        if (_device is not null)
        {
            if (string.Equals(GpuBackend, GpuStart.Vulkan, StringComparison.Ordinal))
            {
                // NVIDIA's driver can free what its own thread starts with before that thread has begun.
                ThreadStarts.WaitUntilEveryThreadHasBegun(ThreadStarts.LongestWait);
            }

            SDL_DestroyGPUDevice(_device);
            _device = null;
        }

        _running = false;
        SDL_Quit();
    }
}
