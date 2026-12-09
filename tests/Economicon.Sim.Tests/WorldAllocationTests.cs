// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class WorldAllocationTests
{
    private const int WarmUpRuns = 100;
    private const int MeasuredRuns = 10_000;

    // Enough systems to spread over all five phases with chains between them, and small enough that ten
    // thousand ticks of it run inside the fast tier's second.
    private const int Systems = 20;

    /// <summary>
    /// A byte allocated here is a byte every tick of every world allocates: a collection during play, which
    /// is the hitch the performance rule forbids. The tick's own work is what is on the count - the log's
    /// tick and system, the zone each system opens, the two clock readings that time it and the metric
    /// sample that closes the tick - because the systems themselves do nothing.
    /// </summary>
    [Test]
    public void Advance_AfterWarmUp_AllocatesNothing()
    {
        using var host = new WorldHost(timedTicks: 64);
        var world = host.Build([new ScheduleLoadModule(Systems)]);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every run advanced the world, and every tick ran every system.
        Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(world.SystemCount, Is.EqualTo(Systems));
        Assert.That(host.Profiler.ZonesClosed, Is.EqualTo((long)(WarmUpRuns + MeasuredRuns) * Systems));
    }
}
