// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Core;

/// <summary>
/// Limits for a reader with no better number of its own. Every read of a text, a block or a count is handed
/// its limit by its caller; these are what a caller passes until it knows what its own data needs. Where the
/// numbers come from is in work/m2-binary-format/progress.md (T3).
/// </summary>
public static class ByteLimits
{
    /// <summary>4 KiB of UTF-8: a name, a label, a line someone typed.</summary>
    public const int DefaultTextBytes = 4 * 1024;

    /// <summary>4 MiB: one whole message, the size gRPC accepts by default.</summary>
    public const int DefaultBlockBytes = 4 * 1024 * 1024;

    /// <summary>
    /// 65,536 elements: a list made for a count this large is, at 64 bytes an element in memory, the size of
    /// the largest default block.
    /// </summary>
    public const int DefaultCount = 65_536;
}
