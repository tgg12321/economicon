// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// Which way the wheel turned, as a binding def names it. The wheel is on the mouse but is none of its
/// buttons: it gives notches, not a thing held down, so a binding on it fires in each frame it turned.
/// </summary>
public enum MouseWheel
{
    /// <summary>Whatever the system reported is no turn the engine names.</summary>
    Unknown = 0,

    /// <summary>Turned away from the player, which moves content back towards its top.</summary>
    WheelUp = 1,

    /// <summary>Turned towards the player.</summary>
    WheelDown = 2,
}
