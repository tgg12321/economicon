// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// What the window, the keyboard, the mouse and the gamepads looked like over one frame: the state the
/// <see cref="EventPump"/> built from every event waiting when that frame began.
/// </summary>
public sealed unsafe partial class InputState
{
    // What a four-player machine needs; the array grows if more arrive, which happens when a device does,
    // never in a frame that only reads them.
    private const int PadsAtFirst = 4;

    private const string UnnamedPad = "unnamed";

    private const string NoGamepad = "it is no gamepad";

    private const string WouldNotOpen = "SDL would not open it";

    private readonly KeySet _keysHeld = new();
    private readonly KeySet _keysPressed = new();
    private readonly KeySet _keysReleased = new();

    // The pads this frame carries, the connected ones first; the entries past the count are pads that have
    // gone, kept so that the next one to arrive needs no new object.
    private Gamepad[] _pads = new Gamepad[PadsAtFirst];
    private int _padCount;

    private uint _buttonsHeld;
    private uint _buttonsPressed;
    private uint _buttonsReleased;

    private readonly JsonLinesLogger? _log;

    internal InputState(JsonLinesLogger? log) => _log = log;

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

    /// <summary>
    /// How many gamepads this frame's state carries: every one plugged in, and for the one frame that saw a
    /// pad pulled out, that pad too (<see cref="Gamepad.Connected"/> false).
    /// </summary>
    public int GamepadCount => _padCount;

    /// <summary>The gamepad at a place in this frame's state, from 0 to <see cref="GamepadCount"/> - 1.</summary>
    public Gamepad GamepadAt(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _padCount);

        return _pads[index];
    }

    /// <summary>The gamepad of that id, or null if this frame's state carries none.</summary>
    public Gamepad? FindGamepad(GamepadId id)
    {
        var at = IndexOf(id);
        return at >= 0 ? _pads[at] : null;
    }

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

        ForgetThePadsThatHaveGone();

        for (var pad = 0; pad < _padCount; pad++)
        {
            _pads[pad].BeginFrame();
        }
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
                ApplyGamepadEvent(waiting);
                break;
        }
    }

    // A second switch rather than more cases above: the pads are the one part of the state whose events the
    // engine answers by opening and closing a device, not only by writing down what happened.
    private void ApplyGamepadEvent(SDL_Event* waiting)
    {
        switch ((SDL_EventType)waiting->type)
        {
            case SDL_EventType.SDL_EVENT_JOYSTICK_ADDED:
                IgnoreTheDeviceIfItIsNoGamepad(waiting->jdevice.which);
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_ADDED:
                AddPad(new GamepadId((uint)waiting->gdevice.which));
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_REMOVED:
                UnplugPad(new GamepadId((uint)waiting->gdevice.which));
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_DOWN:
                FindPad(&waiting->gbutton.which)?.PressButton((GamepadButton)waiting->gbutton.button);
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_BUTTON_UP:
                FindPad(&waiting->gbutton.which)?.ReleaseButton((GamepadButton)waiting->gbutton.button);
                break;
            case SDL_EventType.SDL_EVENT_GAMEPAD_AXIS_MOTION:
                FindPad(&waiting->gaxis.which)?.MoveAxis((GamepadAxis)waiting->gaxis.axis, waiting->gaxis.value);
                break;
            default:
                // Every other event kind belongs to a later task of this goal or to no frame state at all.
                break;
        }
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

    // A pad is never already in the state when it arrives: SDL says a device arrived once, and otherwise only
    // when a device that had no gamepad mapping has gained one (SDL_joystick.c, SDL_PrivateJoystickAdded;
    // SDL_gamepad.c, the mapping-change tracker), which is a device this state was carrying no pad for.
    private void AddPad(GamepadId id)
    {
        // SDL sends a pad's button and axis events only to an app that holds it open, and only an open device
        // is read at all (SDL_joystick.c, SDL_UpdateJoysticks).
        var handle = SDL_OpenGamepad((SDL_JoystickID)id.Number);
        if (handle is null)
        {
            SayTheDeviceIsIgnored(id, SDL_GetError() ?? WouldNotOpen);
            return;
        }

        var arriving = TakeAFreePad();
        // The device's own name, not the name of the mapping SDL found for it: SDL keeps mappings in a
        // cache it matches by a GUID that holds only the first nine characters of a name and a checksum
        // it is allowed to ignore (SDL_joystick.c, SDL_CreateJoystickGUID; SDL_gamepad.c,
        // SDL_PrivateGetGamepadMapping), so two pads of nearly the same name read as one
        // (work/m4-platform-input/progress.md, T4). Read once, here: it allocates a string.
        var named = SDL_GetJoystickName(SDL_GetGamepadJoystick(handle)) ?? UnnamedPad;

        arriving.Arrive(id, named, handle);
        _padCount++;
    }

    // Every device arrives as a joystick first, and the system sends a second event for the ones it has a
    // gamepad mapping for (SDL_joystick.c, SDL_PrivateJoystickAdded). One with no mapping is a device the
    // engine does not read - a wheel, a flight stick - so it is said once, as it arrives, and left out of
    // the state; the mapping is written before the event is handed over, so the answer here is final.
    private void IgnoreTheDeviceIfItIsNoGamepad(SDL_JoystickID device)
    {
        if (!SDL_IsGamepad(device))
        {
            SayTheDeviceIsIgnored(new GamepadId((uint)device), NoGamepad);
        }
    }

    // Once, as the device arrives: reading its name and SDL's error text each allocate a string, which is why
    // neither is read in a frame that is only reading input.
    private void SayTheDeviceIsIgnored(GamepadId device, string why)
    {
        if (_log is not null)
        {
            DeviceIgnored(_log, SDL_GetJoystickNameForID((SDL_JoystickID)device.Number) ?? UnnamedPad, device.Number, why);
        }
    }

    [LogMessage(LogLevel.Warning, "Ignoring the device {Device} (id {DeviceId}): {Why}")]
    private static partial void DeviceIgnored(JsonLinesLogger log, string device, long deviceId, string why);

    private void UnplugPad(GamepadId id)
    {
        var at = IndexOf(id);

        // Only a pad still plugged in can go: the one frame that saw a pad go still carries it.
        if (at >= 0 && _pads[at].Connected)
        {
            _pads[at].Unplug();
        }
    }

    private Gamepad TakeAFreePad()
    {
        if (_padCount == _pads.Length)
        {
            Array.Resize(ref _pads, _pads.Length * 2);
        }

        return _pads[_padCount] ??= new Gamepad();
    }

    // A pad is carried for the one frame that saw it go, so whoever reads the state sees it disconnected
    // once; the frame after that drops it, keeping the object for the next pad to arrive.
    private void ForgetThePadsThatHaveGone()
    {
        for (var pad = _padCount - 1; pad >= 0; pad--)
        {
            if (!_pads[pad].Connected)
            {
                Forget(pad);
            }
        }
    }

    private void Forget(int at)
    {
        var gone = _pads[at];

        for (var pad = at; pad < _padCount - 1; pad++)
        {
            _pads[pad] = _pads[pad + 1];
        }

        _pads[--_padCount] = gone;
    }

    private Gamepad? FindPad(SDL_JoystickID* id) => FindGamepad(new GamepadId((uint)*id));

    private int IndexOf(GamepadId id)
    {
        for (var pad = 0; pad < _padCount; pad++)
        {
            if (_pads[pad].Id == id)
            {
                return pad;
            }
        }

        return -1;
    }

    // The button numbers count from one, so bit zero stands for no button and is never set: a button the
    // engine does not name is in no set, as with keys.
    private static uint Bit(MouseButton button) =>
        button > MouseButton.Unknown && button <= MouseButton.Extra2 ? 1u << (int)button : 0;
}
