// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace TestMod;

/// <summary>
/// What one dispatch from the stand-in mod's desk is told: the lane and how many crates go down it. Marked
/// the way a mod marks its own data, so the build writes its writer and reader
/// (<see cref="ByteFormatAttribute"/>) and the same bytes stand for it on every machine. As a command's
/// payload it is those bytes: the lane (4) then the crates (8). The mod registers the generated
/// <c>Read</c> as its command type's payload reader and hands the generated <c>Write</c> to the engine's
/// typed submit, so nothing hand-written stands between the bytes and the action.
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct Dispatch(int Lane, long Crates)
{
    /// <summary>How many bytes one dispatch is as a command's payload.</summary>
    public const int ByteCount = sizeof(int) + sizeof(long);
}
