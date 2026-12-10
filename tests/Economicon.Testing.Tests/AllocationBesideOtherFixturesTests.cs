// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Testing.Tests;

// Not apart, on purpose: NUnit runs this fixture on a worker that serves the fixtures running in parallel,
// which is where the helper must refuse to measure.
public class AllocationBesideOtherFixturesTests
{
    [Test]
    public void Measure_InAFixtureThatRunsBesideOthers_RefusesNamingNonParallelizableAndRunsNothing()
    {
        var runs = 0;

        Assert.That(
            () => Allocation.Measure(warmUpRuns: 1, measuredRuns: 1, _ => runs++),
            Throws.InvalidOperationException.With.Message.Contains("[NonParallelizable]"));
        Assert.That(runs, Is.Zero);
    }

    // The reading of the other threads is no reason to measure where a count cannot be exact: both members
    // refuse the same host and the same fixture.
    [Test]
    public void MeasureEveryThread_InAFixtureThatRunsBesideOthers_RefusesNamingNonParallelizableAndRunsNothing()
    {
        var runs = 0;

        Assert.That(
            () => Allocation.MeasureEveryThread(warmUpRuns: 1, measuredRuns: 1, _ => runs++, static () => 0),
            Throws.InvalidOperationException.With.Message.Contains("[NonParallelizable]"));
        Assert.That(runs, Is.Zero);
    }

    // Code NUnit did not start has no worker to ask about, so the helper measures there without that check
    // (work/m1-measurement/questions.md, A7). The test's own worker would have been refused, as above.
    [Test]
    public async Task Measure_OnAThreadNUnitDidNotStart_RunsTheCode()
    {
        var runs = 0;
        Task<long> measured;
        using (ExecutionContext.SuppressFlow())
        {
            measured = Task.Run(() => Allocation.Measure(warmUpRuns: 1, measuredRuns: 1, _ => runs++));
        }

        await measured;

        Assert.That(runs, Is.EqualTo(2));
    }
}
