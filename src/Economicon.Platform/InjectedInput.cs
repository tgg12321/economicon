// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// Puts window, keyboard, mouse and gamepad events into the queue the <see cref="EventPump"/> reads, so a
/// test, a tool or the control API can drive a host with no hand on the keyboard. Each event goes in exactly
/// where the system's own would, and is seen only once the pump has run. It may be used from any thread.
/// </summary>
public sealed unsafe class InjectedInput
{
    private readonly SDL_WindowID _window;

    /// <summary>Creates injection for a window, on the thread that window belongs to.</summary>
    public InjectedInput(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        // Read once, here, so that injecting needs nothing of the window's own thread afterwards: SDL takes
        // a pushed event from any thread, and a frame loop pumping is not a reason for a tool to wait.
        _window = window.Id;
    }

    /// <summary>Injects the window being asked to close, as its close button does.</summary>
    public void RequestClose() => Push(SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED);

    /// <summary>Injects the window losing the keyboard focus, as another application taking it does.</summary>
    public void LoseFocus() => Push(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);

    /// <summary>Injects the window gaining the keyboard focus.</summary>
    public void GainFocus() => Push(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED);

    private void Push(SDL_EventType type)
    {
        // The event SDL's own video backends push for this: nothing of ours stands between it and the pump
        // (work/m4-platform-input/progress.md, T1).
        var injected = new SDL_Event { window = new SDL_WindowEvent { type = type, windowID = _window } };
        if (!SDL_PushEvent(&injected))
        {
            throw new PlatformException($"SDL would not take an injected {type}: {SDL_GetError()}");
        }
    }
}
