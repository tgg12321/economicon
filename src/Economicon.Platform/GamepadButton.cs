// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// A button on a gamepad, in the places a standard pad has them rather than by the symbol printed on it:
/// <see cref="South"/> is the bottom face button, which is A on an Xbox pad, B on a Nintendo one and cross on
/// a PlayStation one. The values are the system's own, so a binding saved by button keeps its place on any pad.
/// </summary>
public enum GamepadButton
{
    /// <summary>No button, and the button the pump reports for one it does not name.</summary>
    Unknown = -1,

    /// <summary>The bottom face button: A on an Xbox pad, B on a Nintendo one, cross on a PlayStation one.</summary>
    South = 0,

    /// <summary>The right face button: B, A, circle.</summary>
    East = 1,

    /// <summary>The left face button: X, Y, square.</summary>
    West = 2,

    /// <summary>The top face button: Y, X, triangle.</summary>
    North = 3,

    Back = 4,
    Guide = 5,
    Start = 6,

    /// <summary>The left stick pushed in.</summary>
    LeftStick = 7,

    /// <summary>The right stick pushed in.</summary>
    RightStick = 8,

    LeftShoulder = 9,
    RightShoulder = 10,
    DpadUp = 11,
    DpadDown = 12,
    DpadLeft = 13,
    DpadRight = 14,
}
