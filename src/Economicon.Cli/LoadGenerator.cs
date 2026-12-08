// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Cli;

/// <summary>
/// The linear congruential generator the engine's benchmark loads draw their arguments from: Knuth's MMIX
/// constants for 64 bits. A load generates its arguments in the loop rather than reading them from an array,
/// so a tick measures the arithmetic and not memory (work/m1-fixed-math/progress.md, T1).
/// </summary>
internal static class LoadGenerator
{
    public const ulong Multiplier = 6364136223846793005;
    public const ulong Increment = 1442695040888963407;

    /// <summary>The state after <paramref name="state"/>. Its high bits are the ones worth drawing from.</summary>
    public static ulong Next(ulong state) => unchecked((state * Multiplier) + Increment);
}
