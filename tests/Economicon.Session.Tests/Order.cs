// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Session.Tests;

/// <summary>
/// The input of the test module's posting action: an amount for one row of its ledger. Marked the way a
/// module marks its own payloads, so the build writes its reader and writer
/// (<see cref="ByteFormatAttribute"/>) and a command's payload is the bytes those two agree on: the row (4)
/// and the amount (8).
/// </summary>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
internal readonly partial record struct Order(int Row, long Amount)
{
    /// <summary>How many bytes one order is as a command's payload.</summary>
    internal const int ByteCount = sizeof(int) + sizeof(long);
}
