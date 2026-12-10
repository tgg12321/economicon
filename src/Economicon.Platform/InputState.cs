// SPDX-License-Identifier: AGPL-3.0-only

using SDL;

namespace Economicon.Platform;

/// <summary>
/// What the window, the keyboard, the mouse and the gamepads looked like over one frame: the state the
/// <see cref="EventPump"/> built from every event waiting when that frame began.
/// </summary>
public sealed unsafe class InputState
{
    private readonly KeySet _keysHeld = new();
    private readonly KeySet _keysPressed = new();
    private readonly KeySet _keysReleased = new();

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

    /// <summary>Whether the key is down, however many frames ago it went down.</summary>
    public bool IsKeyHeld(Key key) => _keysHeld.Contains(key);

    /// <summary>
    /// Whether the key went down during this frame. A key pushed and let go inside one frame was both
    /// pressed and released in it, and is not held.
    /// </summary>
    public bool WasKeyPressed(Key key) => _keysPressed.Contains(key);

    /// <summary>Whether the key came up during this frame.</summary>
    public bool WasKeyReleased(Key key) => _keysReleased.Contains(key);

    // What belongs to one frame alone is cleared; what is held carries over.
    internal void BeginFrame()
    {
        WindowCloseRequested = false;
        _keysPressed.Clear();
        _keysReleased.Clear();
    }

    private void ApplyKeyDown(SDL_KeyboardEvent* key)
    {
        // The system repeats a key it sees held down, at its own pace. Those are not new presses: an action
        // that fires once a press would fire again and again while the player holds the key.
        if (!key->repeat)
        {
            _keysPressed.Add((Key)key->scancode);
        }

        _keysHeld.Add((Key)key->scancode);
    }

    private void ApplyKeyUp(SDL_KeyboardEvent* key)
    {
        _keysReleased.Add((Key)key->scancode);
        _keysHeld.Remove((Key)key->scancode);
    }

    // The window lost the keyboard, so the system sends no up event for what was down: whoever reads the
    // state would otherwise walk a character into a wall while the player works in another application.
    private void LetGoOfEverythingHeld()
    {
        _keysReleased.AddAllOf(_keysHeld);
        _keysHeld.Clear();
    }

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
                LetGoOfEverythingHeld();
                break;
            case SDL_EventType.SDL_EVENT_KEY_DOWN:
                ApplyKeyDown(&waiting->key);
                break;
            case SDL_EventType.SDL_EVENT_KEY_UP:
                ApplyKeyUp(&waiting->key);
                break;
            default:
                // Every other event kind belongs to a later task of this goal or to no frame state at all.
                break;
        }
    }
}
