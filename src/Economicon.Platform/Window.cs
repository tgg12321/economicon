// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// A window on screen: the surface a host draws in and reads input from. It is created through the
/// <see cref="App"/> that owns SDL and used from the thread that App was created on. Dispose it before the App.
/// </summary>
public sealed unsafe partial class Window : IDisposable
{
    private const SDL_WindowFlags NoFlag = default;

    private readonly App _app;
    private readonly JsonLinesLogger? _log;

    private SDL_Window* _window;

    // Where the window sat the last time it was an ordinary window, so that leaving fullscreen or maximized
    // puts it back there: no system promises to do that itself (SDL_SetWindowFullscreen says nothing about
    // it), so the window remembers.
    private WindowPlace _whereItWasWindowed;

    // Windowed or maximized, whichever it was last asked for. Fullscreen is not kept here: SDL answers for
    // that one itself through the window's flags, on every video driver, so Mode reads it there.
    private WindowMode _modeWhenNotFullscreen;

    /// <summary>
    /// Creates the window at a size in logical units, which the display scale turns into pixels, hidden
    /// unless <paramref name="visible"/> says otherwise. A window that is not <paramref name="focusable"/>
    /// never takes the keyboard from whatever the person is doing, which is what a window shown beside
    /// another application wants.
    /// </summary>
    /// <param name="app">The App whose SDL the window belongs to.</param>
    /// <param name="title">What the window is called, which its bar shows when it is on screen.</param>
    /// <param name="width">Its width in logical units, unless <paramref name="place"/> gives one.</param>
    /// <param name="height">Its height in logical units, unless <paramref name="place"/> gives one.</param>
    /// <param name="mode">
    /// How it fills the screen from the moment it opens, so a game that starts fullscreen never shows a
    /// window first.
    /// </param>
    /// <param name="place">
    /// Where it opens and how big it is, as a previous run saved it, instead of <paramref name="width"/> and
    /// <paramref name="height"/>; or null to open in the middle of the display the system lists first. A
    /// place no display covers any more is not used: the window opens in the middle of the first display,
    /// cut down to what that display holds, and the log says so.
    /// </param>
    /// <param name="visible">True for a window on screen; false for one nobody sees, which tests use.</param>
    /// <param name="focusable">False for a window that never takes the keyboard from another application.</param>
    /// <param name="log">
    /// Where the window says it was created, or null for a window that says nothing. What becomes of it
    /// afterwards - resized, scaled, focused, asked to close - is read from the events the
    /// <see cref="EventPump"/> drains, so the pump's log is where those lines are.
    /// </param>
    /// <exception cref="PlatformException">
    /// SDL could not create the window, or the system lists no display to open one on.
    /// </exception>
    public Window(
        App app,
        string title,
        int width,
        int height,
        WindowMode mode = WindowMode.Windowed,
        WindowPlace? place = null,
        bool visible = false,
        bool focusable = true,
        JsonLinesLogger? log = null)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentException.ThrowIfNullOrEmpty(title);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        app.RequireOwningThread(nameof(Window));

        var displays = app.ListDisplays();
        if (displays.Length == 0)
        {
            throw new PlatformException("The system lists no display at all, so there is nowhere to open a window.");
        }

        var opening = place is null
            ? WindowPlace.InTheMiddleOf(displays[0], width, height)
            : place.Value.MovedOnto(displays);

        _app = app;
        _log = log;
        _whereItWasWindowed = opening;
        _modeWhenNotFullscreen = mode == WindowMode.Maximized ? WindowMode.Maximized : WindowMode.Windowed;
        _window = Create(title, opening, mode, visible, focusable);

        if (log is not null)
        {
            Created(log, title, opening.Width, opening.Height, app.Frame);

            if (place is not null && place.Value != opening)
            {
                OpenedElsewhere(log, title, Describe(place.Value), Describe(opening), Display.Name);
            }
        }

        if (mode == WindowMode.Maximized)
        {
            Maximize();
        }
    }

    /// <summary>Its width in logical units: what a caller asked for, until something resizes it.</summary>
    public int Width => LogicalSize().Width;

    /// <summary>Its height in logical units.</summary>
    public int Height => LogicalSize().Height;

    /// <summary>
    /// Its width in pixels, which is its logical width times <see cref="DisplayScale"/>: the two differ on a
    /// display whose contents the system scales up.
    /// </summary>
    public int WidthInPixels => PixelSize().Width;

    /// <summary>Its height in pixels.</summary>
    public int HeightInPixels => PixelSize().Height;

    /// <summary>Whether it is on screen: false for a window created hidden.</summary>
    public bool Visible => (SDL_GetWindowFlags(Handle) & SDL_WindowFlags.SDL_WINDOW_HIDDEN) == NoFlag;

    /// <summary>Whether it may hold the keyboard focus.</summary>
    public bool Focusable => (SDL_GetWindowFlags(Handle) & SDL_WindowFlags.SDL_WINDOW_NOT_FOCUSABLE) == NoFlag;

    /// <summary>
    /// How many pixels the display it is on puts on one logical unit: 1 where nothing is scaled, 1.5 on a
    /// display the system scales to 150%.
    /// </summary>
    public float DisplayScale
    {
        get
        {
            var scale = SDL_GetWindowDisplayScale(Handle);
            return scale > 0 ? scale : throw new PlatformException($"SDL could not read the window's display scale: {SDL_GetError()}");
        }
    }

    // For the pump and for injected events, which name the window an event belongs to.
    /// <summary>
    /// Whether the window is taking text: true between <see cref="StartTextInput"/> and
    /// <see cref="StopTextInput"/>, and false to begin with.
    /// </summary>
    public bool TextInputStarted => SDL_TextInputActive(Handle);

    internal SDL_WindowID Id => SDL_GetWindowID(Handle);

    internal App Owner => _app;

    /// <summary>
    /// Asks the system for text: the keys the player presses now also arrive as the text they make and as an
    /// input method's composition, which <see cref="InputState.EventAt"/> reads back. Nothing takes text
    /// until this is called, and on some systems calling it opens an input method's window over the game,
    /// which is why a game asks only while a field has the keyboard.
    /// </summary>
    /// <exception cref="PlatformException">SDL would not start text input.</exception>
    public void StartTextInput()
    {
        _app.RequireOwningThread(nameof(StartTextInput));

        if (!SDL_StartTextInput(Handle))
        {
            throw new PlatformException($"SDL would not start text input for the window: {SDL_GetError()}");
        }
    }

    /// <summary>Stops taking text, so no later frame carries any until it is started again.</summary>
    /// <exception cref="PlatformException">SDL would not stop text input.</exception>
    public void StopTextInput()
    {
        _app.RequireOwningThread(nameof(StopTextInput));

        if (!SDL_StopTextInput(Handle))
        {
            throw new PlatformException($"SDL would not stop text input for the window: {SDL_GetError()}");
        }
    }

    // For Economicon.Render alone (InternalsVisibleTo in this project's file): a swapchain is claimed on the
    // window itself, and no SDL type belongs in the engine's public API (design section 11).
    internal SDL_Window* ForTheGpu => Handle;

    private SDL_Window* Handle
    {
        get
        {
            _app.RequireOwningThread(nameof(Window));
            ObjectDisposedException.ThrowIf(_window is null, this);
            return _window;
        }
    }

    /// <summary>Resizes it to a new logical size.</summary>
    /// <exception cref="PlatformException">SDL could not resize the window.</exception>
    public void Resize(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        if (!SDL_SetWindowSize(Handle, width, height))
        {
            throw new PlatformException($"SDL could not resize the window to {width} by {height}: {SDL_GetError()}");
        }
    }

    /// <summary>Closes the window and frees it. The App it was created through stays up.</summary>
    public void Dispose()
    {
        if (_window is not null)
        {
            _app.RequireOwningThread(nameof(Window));
            SDL_DestroyWindow(_window);
            _window = null;
        }
    }

    [LogMessage(LogLevel.Information, "Window \"{Title}\" created, {Width} by {Height}, in frame {Frame}")]
    private static partial void Created(JsonLinesLogger log, string title, long width, long height, long frame);

    private static SDL_Window* Create(string title, WindowPlace place, WindowMode mode, bool visible, bool focusable)
    {
        var wanted = SDL_CreateProperties();
        try
        {
            SDL_SetStringProperty(wanted, SDL_PROP_WINDOW_CREATE_TITLE_STRING, title);
            SDL_SetNumberProperty(wanted, SDL_PROP_WINDOW_CREATE_WIDTH_NUMBER, place.Width);
            SDL_SetNumberProperty(wanted, SDL_PROP_WINDOW_CREATE_HEIGHT_NUMBER, place.Height);
            SDL_SetNumberProperty(wanted, SDL_PROP_WINDOW_CREATE_X_NUMBER, place.Left);
            SDL_SetNumberProperty(wanted, SDL_PROP_WINDOW_CREATE_Y_NUMBER, place.Top);
            SDL_SetBooleanProperty(wanted, SDL_PROP_WINDOW_CREATE_HIDDEN_BOOLEAN, !visible);
            SDL_SetBooleanProperty(wanted, SDL_PROP_WINDOW_CREATE_FOCUSABLE_BOOLEAN, focusable);

            // Asked for from the start, so a game that opens fullscreen or maximized never shows an
            // ordinary window first.
            SDL_SetBooleanProperty(
                wanted, SDL_PROP_WINDOW_CREATE_FULLSCREEN_BOOLEAN, mode == WindowMode.BorderlessFullscreen);
            SDL_SetBooleanProperty(wanted, SDL_PROP_WINDOW_CREATE_MAXIMIZED_BOOLEAN, mode == WindowMode.Maximized);

            // SDL refuses to maximize a window that may not be resized (SDL_MaximizeWindow), and a game
            // window is one a player drags the edge of anyway.
            SDL_SetBooleanProperty(wanted, SDL_PROP_WINDOW_CREATE_RESIZABLE_BOOLEAN, true);

            // Said outright, because a window that says nothing gets its platform's default graphics context:
            // on macOS that is OpenGL (SDL_video.c:290-296 and :2513), which SDL then loads a library for.
            // The engine draws through SDL's GPU device and never wants a context of SDL's making, and the
            // macOS build server has no OpenGL library to load at all - every window failed there without
            // this line (run 48381462346).
            SDL_SetBooleanProperty(wanted, SDL_PROP_WINDOW_CREATE_EXTERNAL_GRAPHICS_CONTEXT_BOOLEAN, true);

            var window = SDL_CreateWindowWithProperties(wanted);
            return window is not null
                ? window
                : throw new PlatformException(
                    $"SDL could not create a {place.Width} by {place.Height} window titled \"{title}\": {SDL_GetError()}");
        }
        finally
        {
            SDL_DestroyProperties(wanted);
        }
    }

    private (int Width, int Height) LogicalSize()
    {
        int width, height;
        if (!SDL_GetWindowSize(Handle, &width, &height))
        {
            throw new PlatformException($"SDL could not read the window's size: {SDL_GetError()}");
        }

        return (width, height);
    }

    private (int Width, int Height) PixelSize()
    {
        int width, height;
        if (!SDL_GetWindowSizeInPixels(Handle, &width, &height))
        {
            throw new PlatformException($"SDL could not read the window's size in pixels: {SDL_GetError()}");
        }

        return (width, height);
    }
}
