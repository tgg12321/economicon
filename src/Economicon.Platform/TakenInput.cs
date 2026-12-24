// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Platform;

/// <summary>
/// What an interface took of a frame's input before the game behind it saw any. A host asks its interface
/// once a frame, after the pump, and resolves its bindings against the answer: a pointer the interface is
/// using does not also act on the game.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct TakenInput
{
    /// <summary>
    /// Whether the interface is using the pointer over this frame. While it is, bindings on a mouse button
    /// or on the wheel read as though nothing touched them, and bindings on anything else are untouched.
    /// </summary>
    public bool PointerIsTaken { get; init; }

    /// <summary>
    /// Which keys the interface is using over this frame, or nothing at all when it is using none. Bindings
    /// on those keys read as though nothing touched them; every other key reaches the game as before. A
    /// field being typed in takes the whole keyboard (<see cref="KeySet.AddEveryKey"/>) and a widget the
    /// keyboard only navigates takes the keys navigation itself used. The set belongs to whatever filled it
    /// and is read only while the frame is resolved, so an interface keeps one and clears it each frame.
    /// </summary>
    /// <remarks>
    /// A key held since before the interface took the keyboard is left with the game until it is released,
    /// which <see cref="InputBindings.Resolve"/> sees to: naming a key here never takes a press the game was
    /// already acting on out of its hands.
    /// </remarks>
    public KeySet? KeysTaken { get; init; }

    /// <summary>
    /// Whether the interface is having text typed into it this frame, which is true exactly while a field
    /// holds the keyboard. The system sends text only after text input is started for a window, and an input
    /// method opens its composition window wherever text input is on, so a host starts it while this is true
    /// and stops it again the moment the player leaves the field. A host with no window has nothing to start.
    /// </summary>
    public bool TextIsBeingTyped { get; init; }
}
