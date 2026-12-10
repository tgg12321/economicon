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
    public static void Write(InputState state, Stream output)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(output);

        using var writer = new Utf8JsonWriter(output);
        writer.WriteStartObject();
        writer.WriteNumber("frame", state.Frame);
        WriteWindow(writer, state);
        WriteKeys(writer, state);
        WriteMouse(writer, state);
        WriteGamepads(writer, state);
        writer.WriteEndObject();
    }

    private static void WriteWindow(Utf8JsonWriter writer, InputState state)
    {
        writer.WriteStartObject("window");
        writer.WriteBoolean("focused", state.WindowFocused);
        writer.WriteBoolean("closeRequested", state.WindowCloseRequested);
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
