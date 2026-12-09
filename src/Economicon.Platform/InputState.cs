// SPDX-License-Identifier: AGPL-3.0-only

using SDL;

namespace Economicon.Platform;

/// <summary>
/// What the window, the keyboard, the mouse and the gamepads looked like over one frame: the state the
/// <see cref="EventPump"/> built from every event waiting when that frame began.
/// </summary>
public sealed unsafe class InputState
{
    internal InputState()
    {
    }

    /// <summary>
    /// Whether the window was asked to close during this frame, by its close button or the system. True in
    /// that one frame only; a host that means to quit remembers it itself.
    /// </summary>
    public bool WindowCloseRequested { get; private set; }

    /// <summary>
    /// Whether the window holds the keyboard focus. It starts out unfocused and follows the focus events the
    /// pump reads, so a window that never gained focus reads false.
    /// </summary>
    public bool WindowFocused { get; private set; }

    // What belongs to one frame alone is cleared; what is held carries over.
    internal void BeginFrame() => WindowCloseRequested = false;

    internal void Apply(SDL_Event* waiting)
    {
        switch ((SDL_EventType)waiting->type)
        {
            case SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED:
                WindowCloseRequested = true;
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED:
                WindowFocused = true;
                break;
            case SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST:
                WindowFocused = false;
                break;
            default:
                // Every other event kind belongs to a later task of this goal or to no frame state at all.
                break;
        }
    }
}
