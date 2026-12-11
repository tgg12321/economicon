// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Cli;

/// <summary>
/// What a report says about one metric series over a whole run: the value of its last sample, and the least
/// and greatest it was sampled at. Three numbers and not the samples themselves, so a run of any length
/// costs the same memory; the samples of the latest ticks stay the sampler's own ring.
/// </summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct MetricRange(long Last, long Least, long Greatest)
{
    /// <summary>The range a series has once <paramref name="value"/> is the first sample taken of it.</summary>
    public static MetricRange Of(long value) => new(value, value, value);

    /// <summary>The range this one becomes once <paramref name="value"/> is the latest sample taken.</summary>
    public MetricRange And(long value) =>
        new(value, long.Min(Least, value), long.Max(Greatest, value));
}
