// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Testing.BackgroundCollection.Tests;

// Apart from the fixtures that run in parallel, as an allocation test has to be: the background collection is
// then the one thing wrong with this host.
[NonParallelizable]
public class AllocationTests
{
    [Test]
    public void Measure_InAHostThatCollectsInTheBackground_RefusesNamingTheSettingAndRunsNothing()
    {
        var runs = 0;

        Assert.That(
            () => Allocation.Measure(warmUpRuns: 1, measuredRuns: 1, _ => runs++),
            Throws.InvalidOperationException
                .With.Message.Contains("<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>")
                .And.Message.Contains("DOTNET_gcConcurrent"));
        Assert.That(runs, Is.Zero);
    }

    [Test]
    public void MeasureEveryThread_InAHostThatCollectsInTheBackground_RefusesNamingTheSettingAndRunsNothing()
    {
        var runs = 0;

        Assert.That(
            () => Allocation.MeasureEveryThread(warmUpRuns: 1, measuredRuns: 1, _ => runs++, static () => 0),
            Throws.InvalidOperationException
                .With.Message.Contains("<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>")
                .And.Message.Contains("DOTNET_gcConcurrent"));
        Assert.That(runs, Is.Zero);
    }
}
