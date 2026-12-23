// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// What the pointer did over one frame, as a screen is told it: where it is, what its button did, and how far
/// the wheel turned. A host builds one of these per frame from the platform's input; a test builds one by
/// hand, which is how every widget's answer to the pointer is checked without a window.
/// </summary>
/// <remarks>
/// One button only, the one the host treats as the pointer's: which button that is belongs to bindings, not
/// to a screen. A pointer that is not over this screen at all is not a frame of this, it is
/// <see cref="WidgetTree.ReportThePointerLeft"/>.
/// </remarks>
/// <param name="XInPixels">Where the pointer is across the window, in the pixels the screen was laid out for.</param>
/// <param name="YInPixels">Where the pointer is down the window, in the same pixels.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct PointerFrame(int XInPixels, int YInPixels)
{
    /// <summary>Whether the button went down during this frame.</summary>
    public bool WentDown { get; init; }

    /// <summary>
    /// Whether the button came up during this frame. A button pushed and let go inside one frame both went
    /// down and came up in it, and that is still one click.
    /// </summary>
    public bool WentUp { get; init; }

    /// <summary>Whether the button is down as the frame ends, however many frames ago it went down.</summary>
    public bool IsDown { get; init; }

    /// <summary>
    /// How far the wheel was turned over this frame, in notches, away from the player positive, which moves
    /// content back towards its top.
    /// </summary>
    public int WheelNotches { get; init; }

    /// <summary>
    /// When this frame was, in milliseconds of whatever clock the host times its frames by. Only the
    /// distance between two frames is read, by a widget that waits for the pointer to rest somewhere - a
    /// tooltip - so the clock may start wherever the host likes as long as it only goes forwards.
    /// </summary>
    public long AtMilliseconds { get; init; }
}
