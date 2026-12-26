// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The reading behind the goal's second budget for the tools: a metric series costs the same memory after a
/// thousand ticks as after a million (work/m5-inspector-profiler/goal.md, <c>Performance</c>). The sampler
/// merges its older points instead of keeping them, so sampling a series allocates nothing once its first
/// sample is taken, however long the run.
/// </summary>
[TestFixture]
public sealed class MetricSeriesMemoryTests
{
    [Test]
    public void BytesOverTicks_OverAThousandTicks_AllocatesNothing() =>
        Assert.That(MetricSeriesMemory.BytesOverTicks(MetricSeriesMemory.ShortRunTicks), Is.Zero);

    /// <summary>
    /// The reading a series that kept its old points would fail: a thousand times the ticks must still cost
    /// the thread not one byte.
    /// </summary>
    [Test]
    public void BytesOverTicks_OverAMillionTicks_AllocatesNothing() =>
        Assert.That(MetricSeriesMemory.BytesOverTicks(MetricSeriesMemory.LongRunTicks), Is.Zero);

    [Test]
    public void TheRunsItReads_AreTheThousandAndTheMillionTheGoalNames()
    {
        Assert.Multiple(() =>
        {
            Assert.That(MetricSeriesMemory.ShortRunTicks, Is.EqualTo(1_000));
            Assert.That(MetricSeriesMemory.LongRunTicks, Is.EqualTo(1_000_000));
        });
    }
}
