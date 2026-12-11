// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What one command of the <c>command-load</c> world tells its action: an amount for one row of the load's
/// orders. Synthetic, with no game meaning: the scenario measures what a thousand commands a tick cost, not
/// what they mean. Marked the way a module marks its own payloads, so the build writes its writer and reader
/// (<see cref="ByteFormatAttribute"/>) and a command's payload is the bytes those two agree on.
/// </summary>
/// <param name="Row">The row of <c>CommandLoadModule.OrdersId</c> the amount goes to.</param>
/// <param name="Amount">How much, which the action refuses when it is not positive.</param>
[ByteFormat]
[StructLayout(LayoutKind.Auto)]
public readonly partial record struct CommandLoadOrder(int Row, long Amount)
{
    /// <summary>How many bytes one order is as a command's payload.</summary>
    public const int ByteCount = sizeof(int) + sizeof(long);
}
