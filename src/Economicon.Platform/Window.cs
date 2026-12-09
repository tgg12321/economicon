// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// A window on screen: the surface a host draws in and reads input from. It is created through the
/// <see cref="App"/> that owns SDL and used from the thread that App was created on. Dispose it before the App.
/// </summary>
public sealed unsafe class Window : IDisposable
{
    private const SDL_WindowFlags NoFlag = default;

    private readonly App _app;

    private SDL_Window* _window;

    /// <summary>
    /// Creates the window at a size in logical units, which the display scale turns into pixels, hidden
    /// unless <paramref name="visible"/> says otherwise. A window that is not <paramref name="focusable"/>
    /// never takes the keyboard from whatever the person is doing, which is what a window shown beside
    /// another application wants.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not create the window.</exception>
    public Window(App app, string title, int width, int height, bool visible = false, bool focusable = true)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentException.ThrowIfNullOrEmpty(title);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        app.RequireOwningThread(nameof(Window));

        var flags = (visible ? NoFlag : SDL_WindowFlags.SDL_WINDOW_HIDDEN)
            | (focusable ? NoFlag : SDL_WindowFlags.SDL_WINDOW_NOT_FOCUSABLE);

        _app = app;
        _window = SDL_CreateWindow(title, width, height, flags);
        if (_window is null)
        {
            throw new PlatformException(
                $"SDL could not create a {width} by {height} window titled \"{title}\": {SDL_GetError()}");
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
    internal SDL_WindowID Id => SDL_GetWindowID(Handle);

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
