// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// A button on the mouse. The values are the button numbers the system reports, counting from one, so the
/// two extra buttons of a five-button mouse keep the numbers their driver gives them.
/// </summary>
public enum MouseButton
{
    /// <summary>No button, and the button the pump reports for one it does not name.</summary>
    Unknown = 0,
    Left = 1,
    Middle = 2,
    Right = 3,

    /// <summary>The first extra button, usually "back" under the thumb.</summary>
    Extra1 = 4,

    /// <summary>The second extra button, usually "forward" under the thumb.</summary>
    Extra2 = 5,
}
