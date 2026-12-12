// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class WatchAllocationTests
{
    private const int WarmUpRuns = 100;
    private const int MeasuredRuns = 10_000;

    private const int LedgerRows = 8;

    /// <summary>
    /// A watch sets everything it needs up when it is set: the values it compares, what each of them was,
    /// and which systems write them. A tick then compares and logs into arrays the watch already holds, so a
    /// byte here would mean the comparison, the log of a change or the walk over the watches allocates on
    /// the tick path (the performance rule). Measured with a watch on one field and with one on a whole row,
    /// so the per-value walk is measured too, and the ring is full and dropping its oldest change long
    /// before the measured ticks begin.
    /// </summary>
    [TestCase("a:ledger/0/0")]
    [TestCase("a:ledger/0")]
    public void Advance_OfAWatchedWorldAfterWarmUp_AllocatesNothing(string watched)
    {
        using var host = new WorldHost(timedTicks: 64, watchedChanges: 16);
        var bank = new LedgerModule("a:bank", "a:ledger", LedgerRows);
        var world = host.Build([bank]);
        Assert.That(StateQuery.ReasonItIsNotAQuery(watched, out var query), Is.Null, watched);
        world.Watch(query);

        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => world.Advance());

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every tick moved the watched value, so every tick logged a change.
        Assert.That(world.Tick, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(world.WatchedChangesLogged, Is.EqualTo(WarmUpRuns + MeasuredRuns));
    }
}
