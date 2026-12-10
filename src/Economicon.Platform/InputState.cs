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

    private uint _buttonsHeld;
    private uint _buttonsPressed;
    private uint _buttonsReleased;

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

    /// <summary>
    /// Where the mouse last was this frame, across the window from its left edge, in the same units as
    /// <see cref="Window.Width"/>. Multiply by <see cref="Window.WidthInPixels"/> over
    /// <see cref="Window.Width"/> for a position in pixels.
    /// </summary>
    public float MouseX { get; private set; }

    /// <summary>Where the mouse last was this frame, down the window from its top edge.</summary>
    public float MouseY { get; private set; }

    /// <summary>
    /// How far the mouse moved across the window over this frame, in the units of <see cref="MouseX"/>. It
    /// is what the mouse reported moving, which is not always where it ended up: something may have held
    /// the pointer at an edge of the window.
    /// </summary>
    public float MouseMovementX { get; private set; }

    /// <summary>How far the mouse moved down the window over this frame.</summary>
    public float MouseMovementY { get; private set; }

    /// <summary>How far the wheel was pushed sideways over this frame, in notches, right positive.</summary>
    public float WheelX { get; private set; }

    /// <summary>
    /// How far the wheel was turned over this frame, in notches, away from the player positive.
    /// </summary>
    public float WheelY { get; private set; }

    /// <summary>Whether the key is down, however many frames ago it went down.</summary>
    public bool IsKeyHeld(Key key) => _keysHeld.Contains(key);

    /// <summary>
    /// Whether the key went down during this frame. A key pushed and let go inside one frame was both
    /// pressed and released in it, and is not held.
    /// </summary>
    public bool WasKeyPressed(Key key) => _keysPressed.Contains(key);

    /// <summary>Whether the key came up during this frame.</summary>
    public bool WasKeyReleased(Key key) => _keysReleased.Contains(key);

    /// <summary>Whether the mouse button is down, however many frames ago it went down.</summary>
    public bool IsMouseButtonHeld(MouseButton button) => (_buttonsHeld & Bit(button)) != 0;

    /// <summary>
    /// Whether the mouse button went down during this frame. A button clicked and let go inside one frame
    /// was both pressed and released in it, and is not held.
    /// </summary>
    public bool WasMouseButtonPressed(MouseButton button) => (_buttonsPressed & Bit(button)) != 0;

    /// <summary>Whether the mouse button came up during this frame.</summary>
    public bool WasMouseButtonReleased(MouseButton button) => (_buttonsReleased & Bit(button)) != 0;

    // What belongs to one frame alone is cleared; what is held carries over.
    internal void BeginFrame()
    {
        WindowCloseRequested = false;
        _keysPressed.Clear();
        _keysReleased.Clear();
        _buttonsPressed = 0;
        _buttonsReleased = 0;
        MouseMovementX = 0;
        MouseMovementY = 0;
        WheelX = 0;
        WheelY = 0;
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

    private void ApplyMouseMotion(SDL_MouseMotionEvent* motion)
    {
        MouseX = motion->x;
        MouseY = motion->y;

        // A mouse sends many motions a frame: the frame moved as far as all of them together.
        MouseMovementX += motion->xrel;
        MouseMovementY += motion->yrel;
    }

    private void ApplyMouseButtonDown(SDL_MouseButtonEvent* click)
    {
        var pressed = Bit((MouseButton)click->button);

        _buttonsPressed |= pressed;
        _buttonsHeld |= pressed;
    }

    private void ApplyMouseButtonUp(SDL_MouseButtonEvent* click)
    {
        var released = Bit((MouseButton)click->button);

        _buttonsReleased |= released;
        _buttonsHeld &= ~released;
    }

    // The window lost the keyboard, so the system sends no up event for what was down: whoever reads the
    // state would otherwise walk a character into a wall while the player works in another application.
    private void LetGoOfEverythingHeld()
    {
        _keysReleased.AddAllOf(_keysHeld);
        _keysHeld.Clear();
        _buttonsReleased |= _buttonsHeld;
        _buttonsHeld = 0;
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
            case SDL_EventType.SDL_EVENT_MOUSE_MOTION:
                ApplyMouseMotion(&waiting->motion);
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN:
                ApplyMouseButtonDown(&waiting->button);
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP:
                ApplyMouseButtonUp(&waiting->button);
                break;
            case SDL_EventType.SDL_EVENT_MOUSE_WHEEL:
                WheelX += waiting->wheel.x;
                WheelY += waiting->wheel.y;
                break;
            default:
                // Every other event kind belongs to a later task of this goal or to no frame state at all.
                break;
        }
    }

    // The button numbers count from one, so bit zero stands for no button and is never set: a button the
    // engine does not name is in no set, as with keys.
    private static uint Bit(MouseButton button) =>
        button > MouseButton.Unknown && button <= MouseButton.Extra2 ? 1u << (int)button : 0;
}
