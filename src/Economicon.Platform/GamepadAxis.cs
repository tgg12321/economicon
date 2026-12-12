// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// A stick direction or a trigger on a gamepad. Values run from -1 to 1 for a stick, with -1 left and up, and
/// from 0 to 1 for a trigger. The values are the system's own.
/// </summary>
public enum GamepadAxis
{
    /// <summary>No axis, and the axis the pump reports for one it does not name.</summary>
    Unknown = -1,

    LeftX = 0,
    LeftY = 1,
    RightX = 2,
    RightY = 3,
    LeftTrigger = 4,
    RightTrigger = 5,
}
