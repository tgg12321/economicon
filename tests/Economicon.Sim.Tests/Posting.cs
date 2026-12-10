// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim.Tests;

/// <summary>
/// The input of the test module's posting action: an amount for one row of the ledger, and whether it is
/// taken out of that row rather than put into it. Marked the way a module marks its own payloads, so the
/// build writes its writer and reader (<see cref="ByteFormatAttribute"/>) and a command's payload is the
/// bytes those two agree on: the row (4), the amount (8) and the flag (1).
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
internal readonly partial record struct Posting(int Row, long Amount, bool Negated = false)
{
    /// <summary>How many bytes one posting is as a command's payload.</summary>
    internal const int ByteCount = sizeof(int) + sizeof(long) + sizeof(bool);

    /// <summary>What the posting adds to its row: the amount, or the amount taken out again.</summary>
    internal long Change => Negated ? -Amount : Amount;
}
