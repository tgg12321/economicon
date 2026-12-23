// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// One binding as a pack writes it: which action a key, a mouse button, a gamepad button or a gamepad axis
/// stands for. It is the engine's own def type, loaded through the content loader's def registry under
/// <see cref="InputBindings.DefType"/>, so a player's or a mod's pack rebinds by adding, patching or
/// removing one of these and nothing else (design section 10).
/// </summary>
public sealed record InputBindingDef
{
    /// <summary>
    /// The action this input stands for, named <c>pack:name</c> so a mod's actions are its own. Several
    /// bindings may name one action, which is how an action sits under two keys at once. Text rather than an
    /// ID, because an action is no def for the loader to resolve a reference to: the bindings' own stage
    /// checks it is named <c>pack:name</c> (<see cref="InputBindings.Load"/>).
    /// </summary>
    public required string Action { get; init; }

    /// <summary>
    /// Which device the input is on: <c>keyboard</c>, <c>mouse</c> or <c>gamepad</c>. A device is a part of
    /// the machine rather than content, so these three are all there are.
    /// </summary>
    public required string Device { get; init; }

    /// <summary>
    /// Which input on that device, under the name the frame's input state writes for it in its JSON:
    /// <c>W</c> or <c>LeftShift</c> on the keyboard, <c>Left</c> on the mouse, <c>South</c> or
    /// <c>LeftX</c> on a gamepad, where a gamepad's buttons and its sticks and triggers are named together.
    /// </summary>
    public required string Input { get; init; }

    /// <summary>
    /// Which modifier keys must be down with the input, from <c>shift</c>, <c>control</c>, <c>alt</c>,
    /// <c>gui</c> (the Windows or Command key) and <c>shortcut</c>, which is the key a machine's own
    /// shortcuts use: Command on macOS and Control everywhere else. The left and right key of a pair count
    /// the same. On one input the binding naming the most of them that are held is the only one that acts,
    /// so Shift+Tab does not also fire what Tab is bound to; a binding that leaves the field out acts
    /// whatever else is held.
    /// </summary>
    public string[]? Modifiers { get; init; }
}
