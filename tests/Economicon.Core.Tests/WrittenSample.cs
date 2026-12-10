// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core.Tests;

/// <summary>
/// Bytes the writer gave, and where in them each length and count stands, so a fuzz test can set exactly
/// those four bytes to a value that matters.
/// </summary>
public sealed record WrittenSample(byte[] Bytes, int[] Prefixes)
{
    /// <summary>This sample with another written after it.</summary>
    public static WrittenSample Then(WrittenSample first, WrittenSample next) =>
        new(
            [.. first.Bytes, .. next.Bytes],
            [.. first.Prefixes, .. next.Prefixes.Select(prefix => first.Bytes.Length + prefix)]);
}
