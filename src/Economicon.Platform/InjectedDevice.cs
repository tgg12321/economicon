// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using SDL;
using static SDL.SDL3;

namespace Economicon.Platform;

/// <summary>
/// A gamepad plugged in by a test, a tool or the control API: a device the system really has, whose buttons
/// and sticks this process moves. It arrives in the input state of the first frame the pump runs after it was
/// made, and <see cref="Unplug"/> takes it away the same way, so a host sees exactly what it would see of a
/// pad someone plugged in and pulled out. Moving one may be done from any thread.
/// </summary>
/// <remarks>
/// Keyboard, mouse and window events are injected through <see cref="InjectedInput"/>: those belong to a
/// window, while a gamepad belongs to the process, as the <see cref="App"/> parameter says. The system has no
/// virtual keyboard or mouse to plug in, but it does have a virtual joystick, which is the one way an injected
/// pad can take the same path through the system as a real one (work/m4-platform-input/progress.md, T1).
/// </remarks>
public sealed unsafe class InjectedDevice
{
    // The buttons and axes the engine names, declared on the device in the system's own order, so that the
    // mapping the system writes for it gives each the number the engine uses for it
    // (work/m4-platform-input/progress.md, T4).
    private const ushort ButtonCount = (int)GamepadButton.DpadRight + 1;
    private const ushort AxisCount = (int)GamepadAxis.RightTrigger + 1;
    private const uint EveryButton = (1u << ButtonCount) - 1;
    private const uint EveryAxis = (1u << AxisCount) - 1;

    // The largest value the system reports for an axis, matching Gamepad's own travel.
    private const float AxisFullTravel = 32767f;

    // What SDL answers with when it could not plug the device in.
    private const SDL_JoystickID NotPluggedIn = default;

    private SDL_Joystick* _device;

    /// <summary>Plugs the device in, under the <see cref="App"/> whose SDL holds the machine's devices.</summary>
    /// <param name="app">The App whose SDL the device is plugged in to.</param>
    /// <param name="name">The name the device reports, which the input state carries as the pad's name.</param>
    /// <param name="asGamepad">
    /// False for a device the engine does not read - a wheel, which the system has no gamepad mapping for. The
    /// engine logs such a device once and leaves it out of the input state.
    /// </param>
    /// <exception cref="PlatformException">SDL could not plug the device in.</exception>
    public InjectedDevice(App app, string name, bool asGamepad = true)
    {
        // The device goes into the list SDL keeps for the whole process, which only a running App has.
        ArgumentNullException.ThrowIfNull(app);
        ArgumentException.ThrowIfNullOrEmpty(name);

        // SDL takes a virtual device whether or not its gamepad subsystem is running, and then tells nobody
        // it arrived, so a host that forgot to ask for gamepads would see a pad that never appears. Said
        // here instead.
        if (SDL_WasInit(SDL_InitFlags.SDL_INIT_GAMEPAD) == default)
        {
            throw new InvalidOperationException(
                "This App reads no gamepads, so no device can be plugged in. Create it with readGamepads true.");
        }

        _device = PlugIn(name, asGamepad, out var id);
        Id = id;
    }

    /// <summary>
    /// The id the system gave the device. For a gamepad it is the <see cref="Gamepad.Id"/> the input state
    /// carries; a device the engine ignores is under no id there.
    /// </summary>
    public GamepadId Id { get; }

    /// <summary>Injects the button going down, as pushing it does.</summary>
    public void PressButton(GamepadButton button) => SetButton(button, down: true);

    /// <summary>Injects the button coming up, as letting go of it does.</summary>
    public void ReleaseButton(GamepadButton button) => SetButton(button, down: false);

    /// <summary>
    /// Injects the stick or trigger standing at <paramref name="value"/>: -1 to 1 for a stick, 0 to 1 for a
    /// trigger, which is where <see cref="Gamepad.Axis"/> then reads it.
    /// </summary>
    public void MoveAxis(GamepadAxis axis, float value)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(value, IsATrigger(axis) ? 0f : -1f);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 1f);

        if (!SDL_SetJoystickVirtualAxis(Handle, AxisNumber(axis), DeviceValue(axis, value)))
        {
            throw new PlatformException($"SDL would not move an injected pad's {axis}: {SDL_GetError()}");
        }
    }

    /// <summary>Injects the device being pulled out, as unplugging it does.</summary>
    public void Unplug()
    {
        // Taken out of SDL's list first: its own removal runs while the device is still there to be found.
        if (!SDL_DetachVirtualJoystick((SDL_JoystickID)Id.Number))
        {
            throw new PlatformException($"SDL would not unplug an injected device: {SDL_GetError()}");
        }

        SDL_CloseJoystick(Handle);
        _device = null;
    }

    private SDL_Joystick* Handle =>
        _device is not null ? _device : throw new InvalidOperationException("This injected device was unplugged.");

    private static bool IsATrigger(GamepadAxis axis) =>
        axis is GamepadAxis.LeftTrigger or GamepadAxis.RightTrigger;

    // A pad's mapping puts a trigger's whole travel onto 0 to 1 (SDL_gamepad.c, SDL_PrivateParseGamepadElement:
    // a trigger output runs from 0 to the axis maximum), so the device has to be moved to the other end of its
    // own travel for the state to read 0. Whatever is injected is what the frame then reports.
    private static short DeviceValue(GamepadAxis axis, float value) =>
        (short)((IsATrigger(axis) ? (value * 2f) - 1f : value) * AxisFullTravel);

    private static int AxisNumber(GamepadAxis axis) =>
        axis is >= GamepadAxis.LeftX and <= GamepadAxis.RightTrigger
            ? (int)axis
            : throw new ArgumentOutOfRangeException(
                nameof(axis), axis, "An injected pad carries the sticks and triggers the engine names and no other axis.");

    // A device of the gamepad type gets a mapping written for it from the buttons and axes declared here; one
    // of any other type gets none, which is what a device the engine ignores is
    // (SDL_virtualjoystick.c, VIRTUAL_JoystickGetGamepadMapping).
    private static SDL_Joystick* PlugIn(string name, bool asGamepad, out GamepadId id)
    {
        var described = default(SDL_VirtualJoystickDesc);
        described.version = (uint)sizeof(SDL_VirtualJoystickDesc);
        described.type = (ushort)(asGamepad
            ? SDL_JoystickType.SDL_JOYSTICK_TYPE_GAMEPAD
            : SDL_JoystickType.SDL_JOYSTICK_TYPE_WHEEL);
        described.nbuttons = ButtonCount;
        described.naxes = AxisCount;
        described.button_mask = EveryButton;
        described.axis_mask = EveryAxis;

        // SDL copies the name into its own device (SDL_virtualjoystick.c, SDL_strdup), so these bytes only
        // have to outlive the call.
        var named = Encoding.UTF8.GetBytes(name);
        var text = stackalloc byte[named.Length + 1];
        named.CopyTo(new Span<byte>(text, named.Length));
        described.name = text;

        var plugged = SDL_AttachVirtualJoystick(&described);
        if (plugged == NotPluggedIn)
        {
            throw new PlatformException($"SDL would not plug in an injected device: {SDL_GetError()}");
        }

        // Held open for as long as the device is plugged in: the system takes a virtual device's buttons and
        // axes only through an open handle, and reads an open device alone (SDL_joystick.c, SDL_UpdateJoysticks).
        var device = SDL_OpenJoystick(plugged);
        if (device is null)
        {
            var refused = SDL_GetError();
            SDL_DetachVirtualJoystick(plugged);
            throw new PlatformException($"SDL plugged in an injected device but would not open it: {refused}");
        }

        id = new GamepadId((uint)plugged);
        return device;
    }

    private void SetButton(GamepadButton button, bool down)
    {
        if (button is < GamepadButton.South or > GamepadButton.DpadRight)
        {
            throw new ArgumentOutOfRangeException(
                nameof(button), button, "An injected pad carries the buttons the engine names and no other button.");
        }

        if (!SDL_SetJoystickVirtualButton(Handle, (int)button, down))
        {
            throw new PlatformException($"SDL would not push an injected pad's {button}: {SDL_GetError()}");
        }
    }
}
