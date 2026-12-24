// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// Puts window, keyboard and mouse events into the queue the <see cref="EventPump"/> reads, so a test, a tool
/// or the control API can drive a host with no hand on the keyboard. Each event goes in exactly where the
/// system's own would, and is seen only once the pump has run. It may be used from any thread. A gamepad is
/// plugged in as an <see cref="InjectedDevice"/>, because it belongs to the process rather than to a window.
/// </summary>
public sealed unsafe class InjectedInput
{
    private readonly SDL_WindowID _window;

    // Text's memory lives in an arena the App owns, whether or not there is a window to send it to.
    private readonly App _app;

    /// <summary>
    /// Targets the process event queue without a window, which is what an offscreen host has. Text injected
    /// this way names no window and so reaches the frame whatever the system would have done with it: there
    /// is no window for the system to start text input on, and the interface decides where the text lands.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="app"/> is null.</exception>
    public InjectedInput(App app)
    {
        ArgumentNullException.ThrowIfNull(app);

        _app = app;
    }

    /// <summary>Creates injection for a window, on the thread that window belongs to.</summary>
    public InjectedInput(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);

        // Read once, here, so that injecting needs nothing of the window's own thread afterwards: SDL takes
        // a pushed event from any thread, and a frame loop pumping is not a reason for a tool to wait.
        _window = window.Id;
        _app = window.Owner;
    }

    /// <summary>Injects the window being asked to close, as its close button does.</summary>
    public void RequestClose() => Push(SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED);

    /// <summary>Injects the window losing the keyboard focus, as another application taking it does.</summary>
    public void LoseFocus() => Push(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_LOST);

    /// <summary>Injects the window gaining the keyboard focus.</summary>
    public void GainFocus() => Push(SDL_EventType.SDL_EVENT_WINDOW_FOCUS_GAINED);

    /// <summary>
    /// Injects the window reporting that the display it is on is scaled differently, as moving it to another
    /// display does. The event carries no scale of its own, so what is logged is the scale the window reads:
    /// nothing here pretends the display changed.
    /// </summary>
    public void ChangeDisplayScale() => Push(SDL_EventType.SDL_EVENT_WINDOW_DISPLAY_SCALE_CHANGED);

    /// <summary>Injects a key going down, as pushing it does.</summary>
    public void PressKey(Key key) => PushKey(key, SDL_EventType.SDL_EVENT_KEY_DOWN, repeat: false);

    /// <summary>Injects a key coming up, as letting go of it does.</summary>
    public void ReleaseKey(Key key) => PushKey(key, SDL_EventType.SDL_EVENT_KEY_UP, repeat: false);

    /// <summary>
    /// Injects the system's own repeat of a key already down, as holding a key does: the system sends these
    /// at its own pace while a key stays down, and they are not new presses.
    /// </summary>
    public void RepeatKey(Key key) => PushKey(key, SDL_EventType.SDL_EVENT_KEY_DOWN, repeat: true);

    /// <summary>
    /// Injects text the system made of the keys, as typing with text input started does. The window only
    /// carries it while it is taking text, as it does for the system's own.
    /// </summary>
    /// <param name="text">What was typed, which may be one character or a whole input method's commit.</param>
    /// <exception cref="PlatformException">
    /// The text is longer than a text slot holds, or every slot is still waiting for the pump.
    /// </exception>
    public void TypeText(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        var injected = new SDL_Event
        {
            text = new SDL_TextInputEvent
            {
                type = SDL_EventType.SDL_EVENT_TEXT_INPUT,
                windowID = _window,
                text = TheArena.Claim(text),
            },
        };

        Push(&injected, SDL_EventType.SDL_EVENT_TEXT_INPUT);
    }

    /// <summary>
    /// Injects an input method's text in progress, as composing with text input started does. The caret and
    /// what new typing replaces are what the method would say; -1 for either says it said nothing.
    /// </summary>
    /// <param name="text">The composition so far, which replaces whatever the last one said.</param>
    /// <param name="caret">Where in it new typing goes, in characters, or -1.</param>
    /// <param name="replaced">How many characters new typing replaces, or -1.</param>
    /// <exception cref="PlatformException">
    /// The text is longer than a text slot holds, or every slot is still waiting for the pump.
    /// </exception>
    public void ComposeText(string text, int caret, int replaced)
    {
        ArgumentNullException.ThrowIfNull(text);

        var injected = new SDL_Event
        {
            edit = new SDL_TextEditingEvent
            {
                type = SDL_EventType.SDL_EVENT_TEXT_EDITING,
                windowID = _window,
                text = TheArena.Claim(text),
                start = caret,
                length = replaced,
            },
        };

        Push(&injected, SDL_EventType.SDL_EVENT_TEXT_EDITING);
    }

    /// <summary>
    /// Injects the mouse arriving at a place in the window, having moved there by the given amount. The
    /// movement is given rather than worked out from the last place because that is how a mouse reports
    /// itself: the system sends where the pointer now is together with how far it travelled, and the two
    /// differ when something held the pointer at an edge of the window.
    /// </summary>
    public void MoveMouse(float x, float y, float movementX, float movementY)
    {
        var injected = new SDL_Event
        {
            motion = new SDL_MouseMotionEvent
            {
                type = SDL_EventType.SDL_EVENT_MOUSE_MOTION,
                windowID = _window,
                x = x,
                y = y,
                xrel = movementX,
                yrel = movementY,
            },
        };

        Push(&injected, SDL_EventType.SDL_EVENT_MOUSE_MOTION);
    }

    /// <summary>Injects a mouse button going down at a place in the window.</summary>
    public void PressMouseButton(MouseButton button, float x, float y) =>
        PushMouseButton(button, x, y, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN);

    /// <summary>Injects a mouse button coming up at a place in the window.</summary>
    public void ReleaseMouseButton(MouseButton button, float x, float y) =>
        PushMouseButton(button, x, y, SDL_EventType.SDL_EVENT_MOUSE_BUTTON_UP);

    /// <summary>
    /// Injects the wheel turning, in notches, right and away from the player positive. A mouse reports both
    /// the exact amount and the whole notches it has turned through, and so does this: the whole part of
    /// what is given here. A real mouse carries the fraction over to its next event
    /// (SDL_mouse.c, SDL_SendMouseWheel), which injection does not, so a fraction injected twice is two
    /// events of no whole notches rather than one of a notch.
    /// </summary>
    public void ScrollWheel(float x, float y)
    {
        var injected = new SDL_Event
        {
            wheel = new SDL_MouseWheelEvent
            {
                type = SDL_EventType.SDL_EVENT_MOUSE_WHEEL,
                windowID = _window,
                x = x,
                y = y,
                integer_x = (int)x,
                integer_y = (int)y,
            },
        };

        Push(&injected, SDL_EventType.SDL_EVENT_MOUSE_WHEEL);
    }

    // Text is the one injection whose event points at memory rather than carrying it, so it is the one that
    // needs the App the queue belongs to.
    private InjectedText TheArena => _app.InjectedText;

    private void PushKey(Key key, SDL_EventType type, bool repeat)
    {
        var injected = new SDL_Event
        {
            key = new SDL_KeyboardEvent
            {
                type = type,
                windowID = _window,
                scancode = (SDL_Scancode)key,
                down = type == SDL_EventType.SDL_EVENT_KEY_DOWN,
                repeat = repeat,
            },
        };

        Push(&injected, type);
    }

    private void PushMouseButton(MouseButton button, float x, float y, SDL_EventType type)
    {
        var injected = new SDL_Event
        {
            button = new SDL_MouseButtonEvent
            {
                type = type,
                windowID = _window,
                button = (byte)button,
                down = type == SDL_EventType.SDL_EVENT_MOUSE_BUTTON_DOWN,
                clicks = 1,
                x = x,
                y = y,
            },
        };

        Push(&injected, type);
    }

    private void Push(SDL_EventType type)
    {
        var injected = new SDL_Event { window = new SDL_WindowEvent { type = type, windowID = _window } };

        Push(&injected, type);
    }

    // The event SDL's own backends push for this: nothing of ours stands between it and the pump
    // (work/m4-platform-input/progress.md, T1).
    private static void Push(SDL_Event* injected, SDL_EventType type)
    {
        if (!SDL_PushEvent(injected))
        {
            throw new PlatformException($"SDL would not take an injected {type}: {SDL_GetError()}");
        }
    }
}
