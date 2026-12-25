// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Microsoft.Extensions.Logging;
using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// How much of the screen the window fills and which display it is on: the three modes, the move from one to
/// another, and the place it goes back to when it becomes an ordinary window again.
/// </summary>
public sealed unsafe partial class Window
{
    /// <summary>
    /// Which of the three modes it is in now. Fullscreen comes from the window's own flags, which every
    /// system answers for; windowed and maximized are what it was last asked for.
    /// </summary>
    public WindowMode Mode => Fullscreen ? WindowMode.BorderlessFullscreen : _modeWhenNotFullscreen;

    /// <summary>
    /// Where it sits and how big it is, as the system reports it: what a run saves so the next one opens the
    /// window where the player left it.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not read the window's position.</exception>
    public WindowPlace Place
    {
        get
        {
            int left, top;
            if (!SDL_GetWindowPosition(Handle, &left, &top))
            {
                throw new PlatformException($"SDL could not read the window's position: {SDL_GetError()}");
            }

            var (width, height) = LogicalSize();
            return new WindowPlace(left, top, width, height);
        }
    }

    /// <summary>The display it is on: the one a fullscreen window fills, and the one a run saves.</summary>
    /// <exception cref="PlatformException">SDL could not describe the display.</exception>
    public Display Display => Displays.Describe(SDL_GetDisplayForWindow(Handle));

    private bool Fullscreen => (SDL_GetWindowFlags(Handle) & SDL_WindowFlags.SDL_WINDOW_FULLSCREEN) != NoFlag;

    /// <summary>
    /// Puts it in another mode while it runs. Leaving fullscreen or maximized puts it back at the size and
    /// place it last had as an ordinary window.
    /// </summary>
    /// <param name="mode">The mode to put it in; asking for the one it is in already does nothing.</param>
    /// <exception cref="PlatformException">SDL would not take the window in or out of fullscreen.</exception>
    public void ChangeTo(WindowMode mode)
    {
        _app.RequireOwningThread(nameof(ChangeTo));

        if (mode == Mode)
        {
            return;
        }

        if (Mode == WindowMode.Windowed)
        {
            _whereItWasWindowed = Place;
        }

        switch (mode)
        {
            case WindowMode.Windowed:
                BecomeAnOrdinaryWindow();
                break;
            case WindowMode.BorderlessFullscreen:
                FillTheDisplay();
                break;
            case WindowMode.Maximized:
                LeaveFullscreen();
                _modeWhenNotFullscreen = WindowMode.Maximized;
                Maximize();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mode), mode, "There is no such window mode.");
        }
    }

    /// <summary>
    /// Puts it in the middle of a display, keeping its size. A fullscreen window follows: it fills whichever
    /// display it is on.
    /// </summary>
    /// <param name="display">One of the displays <see cref="App.ListDisplays"/> handed out.</param>
    /// <exception cref="ArgumentException">The display has no size, so it is none the system listed.</exception>
    public void MoveTo(Display display)
    {
        _app.RequireOwningThread(nameof(MoveTo));

        var (width, height) = LogicalSize();
        PutAt(WindowPlace.InTheMiddleOf(display, width, height));
    }

    [LogMessage(
        LogLevel.Information,
        "Window \"{Title}\" was last at {Wanted}, which no display covers now, so it opens at {Opening} on display \"{Display}\"")]
    private static partial void OpenedElsewhere(
        JsonLinesLogger log, string title, string wanted, string opening, string display);

    [LogMessage(LogLevel.Warning, "The system would not maximize the window: {Why}")]
    private static partial void NotMaximized(JsonLinesLogger log, string why);

    private static string Describe(WindowPlace place) =>
        string.Create(CultureInfo.InvariantCulture, $"{place.Left},{place.Top} {place.Width} by {place.Height}");

    private void BecomeAnOrdinaryWindow()
    {
        LeaveFullscreen();
        _modeWhenNotFullscreen = WindowMode.Windowed;

        // Only a system that really maximized it has anything to undo here; one that has no window manager
        // refuses, and the place below is the whole of the restore. Either way Place says where it ended up.
        _ = SDL_RestoreWindow(Handle);
        PutAt(_whereItWasWindowed);
    }

    private void FillTheDisplay()
    {
        // Borderless fullscreen at the desktop's own resolution, which is what SDL calls a null mode: no
        // display changes resolution, so coming back out of it is instant (the goal's decision).
        if (!SDL_SetWindowFullscreenMode(Handle, null))
        {
            throw new PlatformException($"SDL would not set the window to borderless fullscreen: {SDL_GetError()}");
        }

        if (!SDL_SetWindowFullscreen(Handle, true))
        {
            throw new PlatformException($"SDL would not put the window into fullscreen: {SDL_GetError()}");
        }

        WaitForTheSystem();
    }

    private void LeaveFullscreen()
    {
        if (!SDL_SetWindowFullscreen(Handle, false))
        {
            throw new PlatformException($"SDL would not take the window out of fullscreen: {SDL_GetError()}");
        }

        WaitForTheSystem();
    }

    // Maximizing is the window manager's own idea of filling the screen - its button, its snapping, the
    // bars it keeps clear - so it is asked for rather than worked out here. A system with no window manager
    // at all, which is every build server, refuses: the window stays the size it was and the log says so,
    // because a mode that was asked for and did not happen must not pass in silence.
    private void Maximize()
    {
        if ((SDL_GetWindowFlags(Handle) & SDL_WindowFlags.SDL_WINDOW_MAXIMIZED) != NoFlag)
        {
            return;
        }

        if (SDL_MaximizeWindow(Handle))
        {
            WaitForTheSystem();
        }
        else if (_log is not null)
        {
            NotMaximized(_log, SDL_GetError() ?? "no reason given");
        }
    }

    // Where a window goes is a request the system may answer differently (SDL_SetWindowPosition), so a
    // refusal is not a failure here: Place reports what the system did with it. The size is not a request,
    // and Resize throws when SDL will not take it.
    private void PutAt(WindowPlace place)
    {
        _ = SDL_SetWindowPosition(Handle, place.Left, place.Top);
        Resize(place.Width, place.Height);
        WaitForTheSystem();
    }

    // A mode change is a request on some systems: SDL answers before the window has changed. Blocking here
    // means the next frame already draws at the new size. A timeout costs the caller nothing - the window is
    // in the mode it was asked for, and Place says what came of it.
    private void WaitForTheSystem() => _ = SDL_SyncWindow(Handle);
}
