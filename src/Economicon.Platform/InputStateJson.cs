// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;

namespace Economicon.Platform;

/// <summary>
/// Writes a frame's <see cref="InputState"/> as one compact line of JSON, for a frame report, the control
/// API or an agent with no window to look at. It is written when it is asked for and never while frames run:
/// a frame allocates nothing, and serializing allocates.
/// </summary>
public static class InputStateJson
{
    /// <summary>The frame's keyboard, mouse, gamepads and window, with no bindings loaded to read.</summary>
    public static void Write(InputState state, Stream output) => WriteState(state, null, output);

    /// <summary>
    /// The same, with the actions <paramref name="bindings"/> resolved from this frame: every action that is
    /// on, came on or went off in it, or whose stick or trigger is pushed. The ones that are off are left
    /// out, so a line stays short however many a game binds.
    /// </summary>
    public static void Write(InputState state, InputBindings bindings, Stream output)
    {
        ArgumentNullException.ThrowIfNull(bindings);

        WriteState(state, bindings, output);
    }

    private static void WriteState(InputState state, InputBindings? bindings, Stream output)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteNumber("frame", state.Frame);
        WriteWindow(writer, state);
        WriteKeys(writer, state);
        WriteEvents(writer, state);
        WriteMouse(writer, state);
        WriteGamepads(writer, state);
        if (bindings is not null)
        {
            WriteActions(writer, bindings);
        }

        writer.WriteEndObject();
    }

    // Only the actions this frame did something with: an agent reading a line is looking for what is going
    // on, and a game may bind hundreds (visibility rule: output is bounded).
    private static void WriteActions(Utf8JsonWriter writer, InputBindings bindings)
    {
        writer.WriteStartArray("actions");
        for (var at = 0; at < bindings.ActionCount; at++)
        {
            var id = bindings.ActionAt(at);
            var action = bindings.Action(id);
            if (!action.IsHeld && !action.WasPressed && !action.WasReleased && action.Value == 0)
            {
                continue;
            }

            writer.WriteStartObject();
            writer.WriteString("id", id.ToString());
            writer.WriteBoolean("held", action.IsHeld);
            writer.WriteBoolean("pressed", action.WasPressed);
            writer.WriteBoolean("released", action.WasReleased);
            writer.WriteNumber("value", action.Value);
            writer.WriteEndObject();
        }

        writer.WriteEndArray();
    }

    private static void WriteWindow(Utf8JsonWriter writer, InputState state)
    {
        writer.WriteStartObject("window");
        writer.WriteBoolean("focused", state.WindowFocused);
        writer.WriteBoolean("closeRequested", state.WindowCloseRequested);
        writer.WriteEndObject();
    }

    // How many things the keyboard did over the frame and how many of them the buffer had no room for, and
    // never the text itself: a frame report or the control API is read and kept where what somebody typed has
    // no business being (work/m5-keyboard-text-entry/goal.md, *Performance*).
    private static void WriteEvents(Utf8JsonWriter writer, InputState state)
    {
        writer.WriteStartObject("events");
        writer.WriteNumber("received", state.EventCount + state.EventsDropped);
        writer.WriteNumber("dropped", state.EventsDropped);
        writer.WriteEndObject();
    }

    private static void WriteKeys(Utf8JsonWriter writer, InputState state)
    {
        writer.WriteStartObject("keys");
        WriteKeySet(writer, state, "held", state.IsKeyHeld);
        WriteKeySet(writer, state, "pressed", state.WasKeyPressed);
        WriteKeySet(writer, state, "released", state.WasKeyReleased);
        writer.WriteEndObject();
    }

    // Every key the engine names, in the order of the numbers the USB standard gives them, so two states
    // written on two machines read the same way round.
    private static void WriteKeySet(Utf8JsonWriter writer, InputState state, string set, Func<Key, bool> isIn)
    {
        writer.WriteStartArray(set);
        for (var key = Key.Unknown + 1; key <= Key.RightGui; key++)
        {
            if (isIn(key))
            {
                writer.WriteStringValue(state.Names.Of(key));
            }
        }

        writer.WriteEndArray();
    }

    private static void WriteMouse(Utf8JsonWriter writer, InputState state)
    {
        writer.WriteStartObject("mouse");
        writer.WriteNumber("x", state.MouseX);
        writer.WriteNumber("y", state.MouseY);
        writer.WriteNumber("movementX", state.MouseMovementX);
        writer.WriteNumber("movementY", state.MouseMovementY);
        writer.WriteNumber("wheelX", state.WheelX);
        writer.WriteNumber("wheelY", state.WheelY);
        WriteMouseButtons(writer, state.Names, "held", state.IsMouseButtonHeld);
        WriteMouseButtons(writer, state.Names, "pressed", state.WasMouseButtonPressed);
        WriteMouseButtons(writer, state.Names, "released", state.WasMouseButtonReleased);
        writer.WriteEndObject();
    }

    private static void WriteMouseButtons(Utf8JsonWriter writer, InputNames names, string set, Func<MouseButton, bool> isIn)
    {
        writer.WriteStartArray(set);
        for (var button = MouseButton.Left; button <= MouseButton.Extra2; button++)
        {
            if (isIn(button))
            {
                writer.WriteStringValue(names.Of(button));
            }
        }

        writer.WriteEndArray();
    }

    private static void WriteGamepads(Utf8JsonWriter writer, InputState state)
    {
        writer.WriteStartArray("gamepads");
        for (var pad = 0; pad < state.GamepadCount; pad++)
        {
            WriteGamepad(writer, state.Names, state.GamepadAt(pad));
        }

        writer.WriteEndArray();
    }

    private static void WriteGamepad(Utf8JsonWriter writer, InputNames names, Gamepad pad)
    {
        writer.WriteStartObject();
        writer.WriteNumber("id", pad.Id.Number);
        writer.WriteString("name", pad.Name);
        writer.WriteBoolean("connected", pad.Connected);
        writer.WriteBoolean("added", pad.WasAdded);
        writer.WriteStartObject("buttons");
        WriteGamepadButtons(writer, names, "held", pad.IsButtonHeld);
        WriteGamepadButtons(writer, names, "pressed", pad.WasButtonPressed);
        WriteGamepadButtons(writer, names, "released", pad.WasButtonReleased);
        writer.WriteEndObject();
        WriteAxes(writer, pad);
        writer.WriteEndObject();
    }

    private static void WriteGamepadButtons(Utf8JsonWriter writer, InputNames names, string set, Func<GamepadButton, bool> isIn)
    {
        writer.WriteStartArray(set);
        for (var button = GamepadButton.South; button <= GamepadButton.DpadRight; button++)
        {
            if (isIn(button))
            {
                writer.WriteStringValue(names.Of(button));
            }
        }

        writer.WriteEndArray();
    }

    // Each axis by name rather than a list of six numbers: whoever reads the state is looking for one stick,
    // and a name says which without counting.
    private static void WriteAxes(Utf8JsonWriter writer, Gamepad pad)
    {
        writer.WriteStartObject("axes");
        writer.WriteNumber("leftX", pad.Axis(GamepadAxis.LeftX));
        writer.WriteNumber("leftY", pad.Axis(GamepadAxis.LeftY));
        writer.WriteNumber("rightX", pad.Axis(GamepadAxis.RightX));
        writer.WriteNumber("rightY", pad.Axis(GamepadAxis.RightY));
        writer.WriteNumber("leftTrigger", pad.Axis(GamepadAxis.LeftTrigger));
        writer.WriteNumber("rightTrigger", pad.Axis(GamepadAxis.RightTrigger));
        writer.WriteEndObject();
    }
}
