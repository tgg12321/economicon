// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// The modifier half of the binding table: the names a def may write, the keys each of them stands for, and
/// whether a frame held them. Nothing here allocates, so a frame's resolve may ask it per binding.
/// </summary>
public sealed partial class InputBindings
{
    /// <summary>
    /// The modifiers a binding def may name, as a def file writes them. Which keys a keyboard has is a part
    /// of the machine rather than content, so a closed set of them is the whole set. They are lower case as
    /// the device names are, because both are a closed engine set and not a name read off an input enum.
    /// </summary>
    private readonly (string Name, KeyModifier Modifier)[] _modifierNames =
    [
        ("alt", KeyModifier.Alt),
        ("control", KeyModifier.Control),
        ("gui", KeyModifier.Gui),
        ("shift", KeyModifier.Shift),

        // The one name that is not a key of its own: it stands for whichever modifier the machine's own
        // shortcuts use, so one binding file gives a player the shortcut he expects on every system.
        ("shortcut", TheShortcutModifier),
    ];

    /// <summary>
    /// Which modifier a machine's own shortcuts are on: the Command key on macOS, where every system
    /// shortcut uses it, and the Control key on Windows and Linux.
    /// </summary>
    private static KeyModifier TheShortcutModifier =>
        OperatingSystem.IsMacOS() ? KeyModifier.Gui : KeyModifier.Control;

    /// <summary>
    /// Whether the frame held every modifier the binding names. The left and right key of a pair count the
    /// same, as SDL's own folded masks do (SDL_KMOD_SHIFT is either Shift key), because a player who rebinds
    /// a shortcut does not mean one side of his keyboard.
    /// </summary>
    private static bool Held(KeyModifier modifiers, InputState input)
    {
        if (modifiers == KeyModifier.None)
        {
            return true;
        }

        return Held(modifiers, KeyModifier.Shift, input, Key.LeftShift, Key.RightShift)
            && Held(modifiers, KeyModifier.Control, input, Key.LeftControl, Key.RightControl)
            && Held(modifiers, KeyModifier.Alt, input, Key.LeftAlt, Key.RightAlt)
            && Held(modifiers, KeyModifier.Gui, input, Key.LeftGui, Key.RightGui);
    }

    private static bool Held(
        KeyModifier modifiers, KeyModifier one, InputState input, Key left, Key right) =>
        (modifiers & one) == KeyModifier.None || input.IsKeyHeld(left) || input.IsKeyHeld(right);

    // How many modifiers a binding names, which is what decides the input between two bindings on it.
    private static int Count(KeyModifier modifiers) => System.Numerics.BitOperations.PopCount((uint)modifiers);

    /// <summary>
    /// The modifier keys a binding may name, folded so that the left and right key of a pair are one. Not
    /// public: a def names them by the text in <see cref="_modifierNames"/>, which is the only way in.
    /// </summary>
    [Flags]
    private enum KeyModifier
    {
        None = 0,
        Shift = 1,
        Control = 2,
        Alt = 4,

        /// <summary>The Windows key, and the Command key on an Apple keyboard: SDL's GUI modifier.</summary>
        Gui = 8,
    }
}
