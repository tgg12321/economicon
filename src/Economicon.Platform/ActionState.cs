// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Platform;

/// <summary>
/// What one bound action looked like over one frame, from every binding that names it: whether it is on,
/// whether it came on or went off during the frame, and how far whatever is bound to it is pushed. An action
/// nothing is bound to reads all of this as off and zero. Read out of <see cref="InputBindings.Action"/>;
/// nothing outside the engine makes one.
/// </summary>
public readonly struct ActionState
{
    internal ActionState(bool held, bool pressed, bool released, float value)
    {
        IsHeld = held;
        WasPressed = pressed;
        WasReleased = released;
        Value = value;
    }

    /// <summary>
    /// Whether any key or button bound to the action is down, however many frames ago it went down. A stick
    /// or trigger is read by <see cref="Value"/> instead: how far one must move to count is the host's to
    /// decide, as a dead zone is (progress.md, T4), so an axis alone never makes an action held.
    /// </summary>
    public bool IsHeld { get; }

    /// <summary>
    /// Whether the action came on during this frame. A key pushed and let go inside one frame pressed the
    /// action in it and did not hold it; a second key going down while the first is already held presses
    /// nothing.
    /// </summary>
    public bool WasPressed { get; }

    /// <summary>
    /// Whether the action went off during this frame: something bound to it came up, and nothing else bound
    /// to it is still down.
    /// </summary>
    public bool WasReleased { get; }

    /// <summary>
    /// How far the furthest thing bound to the action is pushed: a stick or trigger as the pad reports it,
    /// with no dead zone taken out, and 1 while a key or button bound to it is held. Negative when a stick
    /// is held left or up.
    /// </summary>
    public float Value { get; }
}
