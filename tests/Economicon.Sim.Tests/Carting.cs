// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// The input of the test module's cart actions: the cart they act on and an amount of tons. Marked the way a
/// module marks its own payloads, so the build writes its writer and reader
/// (<see cref="ByteFormatAttribute"/>) and a command's payload is the bytes those two agree on: the cart's
/// slot and reuse counter (8) and the tons (8).
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
internal readonly partial record struct Carting(EntityId Cart, long Tons)
{
    /// <summary>How many bytes one carting is as a command's payload.</summary>
    internal const int ByteCount = sizeof(int) + sizeof(uint) + sizeof(long);
}
