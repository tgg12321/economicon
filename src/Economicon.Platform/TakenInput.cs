// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Platform;

/// <summary>
/// What an interface took of a frame's input before the game behind it saw any. A host asks its interface
/// once a frame, after the pump, and resolves its bindings against the answer: a pointer the interface is
/// using does not also act on the game.
/// </summary>
/// <remarks>
/// The pointer is the only thing claimed so far, so it is the only member. The keyboard joins it as a member
/// of its own when text entry arrives, and nothing that sets or reads one of these changes for that.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
public readonly record struct TakenInput
{
    /// <summary>
    /// Whether the interface is using the pointer over this frame. While it is, bindings on a mouse button
    /// or on the wheel read as though nothing touched them, and bindings on anything else are untouched.
    /// </summary>
    public bool PointerIsTaken { get; init; }
}
