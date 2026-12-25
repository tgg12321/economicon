// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Core;

/// <summary>
/// What one point of a metric series says about the samples it covers: the ticks of its first and last
/// sample, and the least, greatest and average value sampled over them. A point of level 0 is one sample, so
/// its least, greatest and average are that sample's own value. An average is a whole number: the sum of the
/// samples divided by how many there are, which the division truncates.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct MergedSample(
    long FirstTick, long LastTick, long Least, long Greatest, long Average)
{
    /// <summary>
    /// Whether the point is one sample of one tick rather than samples merged over a span of ticks, which
    /// its least, greatest and average therefore say nothing more than its value does. Every level above
    /// the samples merges ten points of the level below, so only a sample spans the one tick.
    /// </summary>
    public bool IsOfOneTick => FirstTick == LastTick;
}
