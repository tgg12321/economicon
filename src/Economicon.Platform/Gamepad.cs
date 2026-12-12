// SPDX-License-Identifier: AGPL-3.0-only

using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// One gamepad as a frame saw it: which of its buttons are down, which went down and came up over the frame,
/// and where its sticks and triggers stand. Like <see cref="InputState"/> itself, it is one object the pump
/// keeps and rewrites, not an object per frame, so a frame allocates nothing.
/// </summary>
public sealed unsafe class Gamepad
{
    private const int AxisCount = (int)GamepadAxis.RightTrigger + 1;

    // The largest and smallest value the system reports for an axis. A stick's travel is reported over the
    // whole range and a trigger's over the positive half (SDL_gamepad.h, SDL_GetGamepadAxis).
    private const float AxisFullTravel = 32767f;

    private readonly float[] _axes = new float[AxisCount];

    private uint _held;
    private uint _pressed;
    private uint _released;

    internal Gamepad()
    {
        Name = "";
    }

    /// <summary>Which gamepad this is.</summary>
    public GamepadId Id { get; private set; }

    /// <summary>
    /// The name its driver gives it, read once when it arrived: "Xbox Series X Controller". For a person to
    /// read, not to compare - two pads of the same model carry the same name.
    /// </summary>
    public string Name { get; private set; }

    /// <summary>
    /// Whether it is still plugged in. A pad pulled out reads false for the one frame that saw it go, with
    /// every button released and every axis at zero, and is gone from the state after that frame.
    /// </summary>
    public bool Connected { get; private set; }

    /// <summary>
    /// Whether it arrived during this frame. A pad pulled out and plugged in again arrives again, under a new
    /// <see cref="Id"/>.
    /// </summary>
    public bool WasAdded { get; private set; }

    // SDL sends a pad's button and axis events only while the app holds it open, and only an open pad can be
    // closed, so the handle lives with the pad's state.
    internal SDL_Gamepad* Handle { get; private set; }

    /// <summary>Whether the button is down, however many frames ago it went down.</summary>
    public bool IsButtonHeld(GamepadButton button) => (_held & Bit(button)) != 0;

    /// <summary>
    /// Whether the button went down during this frame. A button pushed and let go inside one frame was both
    /// pressed and released in it, and is not held.
    /// </summary>
    public bool WasButtonPressed(GamepadButton button) => (_pressed & Bit(button)) != 0;

    /// <summary>Whether the button came up during this frame.</summary>
    public bool WasButtonReleased(GamepadButton button) => (_released & Bit(button)) != 0;

    /// <summary>
    /// Where the stick or trigger last stood this frame: -1 to 1 for a stick, with -1 left and up, and 0 to 1
    /// for a trigger. It is what the pad reported, with no dead zone taken out: whoever builds the host
    /// decides how far a stick must move to count (work/m4-platform-input/progress.md, T4).
    /// </summary>
    public float Axis(GamepadAxis axis) => IsAnAxis(axis) ? _axes[(int)axis] : 0;

    internal void Arrive(GamepadId id, string name, SDL_Gamepad* handle)
    {
        Id = id;
        Name = name;
        Handle = handle;
        Connected = true;
        WasAdded = true;
        _held = 0;
        _pressed = 0;
        _released = 0;
        Array.Clear(_axes);
    }

    // What belongs to one frame alone is cleared; what is held carries over.
    internal void BeginFrame()
    {
        WasAdded = false;
        _pressed = 0;
        _released = 0;
    }

    internal void PressButton(GamepadButton button)
    {
        _pressed |= Bit(button);
        _held |= Bit(button);
    }

    internal void ReleaseButton(GamepadButton button)
    {
        _released |= Bit(button);
        _held &= ~Bit(button);
    }

    internal void MoveAxis(GamepadAxis axis, short reported)
    {
        if (IsAnAxis(axis))
        {
            // The negative end reaches one step further than the positive one, so the travel is clamped
            // rather than divided by two different numbers: a stick's extremes read exactly -1 and 1.
            _axes[(int)axis] = Math.Max(reported / AxisFullTravel, -1f);
        }
    }

    // The pad is gone: nothing may read a button as still down, and its handle is no longer ours to close.
    internal void Unplug()
    {
        Connected = false;
        _released |= _held;
        _held = 0;
        Array.Clear(_axes);

        SDL_CloseGamepad(Handle);
        Handle = null;
    }

    // A pad can carry buttons the engine does not name - paddles, a touchpad, a share button - and a game
    // binds none of those, so they are in no set: held, pressed and released all read false for them.
    private static uint Bit(GamepadButton button) =>
        button >= GamepadButton.South && button <= GamepadButton.DpadRight ? 1u << (int)button : 0;

    private static bool IsAnAxis(GamepadAxis axis) => axis >= GamepadAxis.LeftX && axis <= GamepadAxis.RightTrigger;
}
