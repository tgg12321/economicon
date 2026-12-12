// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// The gamepads of a frame's input state: the ones plugged in, the one a frame saw pulled out, and the
/// devices SDL has no gamepad mapping for. The pads are the one part of the state whose events the engine
/// answers by opening and closing a device, not only by writing down what happened.
/// </summary>
public sealed unsafe partial class InputState
{
    // What a four-player machine needs; the array grows if more arrive, which happens when a device does,
    // never in a frame that only reads them.
    private const int PadsAtFirst = 4;

    private const string UnnamedPad = "unnamed";

    private const string NoGamepad = "it is no gamepad";

    private const string WouldNotOpen = "SDL would not open it";

    // The pads this frame carries, the connected ones first; the entries past the count are pads that have
    // gone, kept so that the next one to arrive needs no new object.
    private Gamepad[] _pads = new Gamepad[PadsAtFirst];
    private int _padCount;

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

        if (_log is not null)
        {
            GamepadPluggedIn(_log, id.Number, named, Frame);
        }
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

    private void UnplugPad(GamepadId id)
    {
        var at = IndexOf(id);

        // Only a pad still plugged in can go: the one frame that saw a pad go still carries it.
        if (at >= 0 && _pads[at].Connected)
        {
            _pads[at].Unplug();

            if (_log is not null)
            {
                GamepadPulledOut(_log, id.Number, Frame);
            }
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
}
