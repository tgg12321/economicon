// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using SDL;

namespace Economicon.Platform;

/// <summary>
/// What a key or button is called in a log line and in the input state's JSON. The names are built once per
/// <see cref="App"/>, because asking an enum value for its name allocates a string every call and both a
/// verbose log line and an agent reading a frame's state want the name rather than the number.
/// </summary>
internal sealed class InputNames
{
    private const string Unnamed = "unnamed";

    // Every value the system can report, not only the ones the engine names: a key or button with no name of
    // its own is written as its number, so a line about one still says which it was.
    private readonly string[] _keys = Named((int)SDL_Scancode.SDL_SCANCODE_COUNT, value => Enum.GetName((Key)value));

    private readonly string[] _mouseButtons = Named(byte.MaxValue + 1, value => Enum.GetName((MouseButton)value));

    private readonly string[] _gamepadButtons =
        Named((int)SDL_GamepadButton.SDL_GAMEPAD_BUTTON_COUNT, value => Enum.GetName((GamepadButton)value));

    public string Of(Key key) => In(_keys, (int)key);

    public string Of(MouseButton button) => In(_mouseButtons, (int)button);

    public string Of(GamepadButton button) => In(_gamepadButtons, (int)button);

    // Out of range is only reachable through a cast a caller made up, since every number the system reports
    // is inside the range its own count gives.
    private static string In(string[] names, int value) =>
        (uint)value < (uint)names.Length ? names[value] : Unnamed;

    private static string[] Named(int count, Func<int, string?> name)
    {
        var names = new string[count];
        for (var value = 0; value < count; value++)
        {
            names[value] = name(value) ?? value.ToString(CultureInfo.InvariantCulture);
        }

        return names;
    }
}
