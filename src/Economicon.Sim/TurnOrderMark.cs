// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What one command of the <c>turn-order</c> world tells its action: the mark to write onto the end of the
/// world's trail. Synthetic, with no game meaning: the world exists so that the order a tick applies its
/// commands in can be read straight off its state. Marked the way a module marks its own payloads, so the
/// build writes its writer and reader (<see cref="ByteFormatAttribute"/>).
/// </summary>
/// <param name="Mark">
/// The digit the trail keeps, from <see cref="TurnOrderModule.LowestMark"/> to
/// <see cref="TurnOrderModule.HighestMark"/>; the action refuses any other.
/// </param>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct TurnOrderMark(int Mark)
{
    /// <summary>How many bytes one mark is as a command's payload.</summary>
    public const int ByteCount = sizeof(int);
}
