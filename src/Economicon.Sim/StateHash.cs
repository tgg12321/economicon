// SPDX-License-Identifier: AGPL-3.0-only

using System.IO.Hashing;

namespace Economicon.Sim;

/// <summary>
/// The hash the engine compares world state by: a short fingerprint of a store's bytes, the same number on
/// every machine for the same bytes (design section 6).
/// </summary>
public static class StateHash
{
    /// <summary>
    /// The 64-bit hash of <paramref name="bytes"/>: xxHash3 with its default seed of 0, so any xxHash3 tool
    /// reaches the same number from the same bytes (work/m1-table-stores-hashing/progress.md, T1).
    /// </summary>
    public static ulong Of(ReadOnlySpan<byte> bytes) => XxHash3.HashToUInt64(bytes);
}
