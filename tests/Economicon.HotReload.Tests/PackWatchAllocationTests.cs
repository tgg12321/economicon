// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.HotReload.Tests;

/// <summary>
/// The host asks for an edit once a tick, and almost every tick there is none, so asking has to cost nothing:
/// a collection in the middle of a tick is a hitch.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class PackWatchAllocationTests
{
    [Test]
    public void TryTakeEdit_WithNoEditToTakeAfterWarmUp_AllocatesNothing()
    {
        using var folder = WatchFolder.Create();
        var clock = new FakeTime();
        using var watch = PackWatch.Over("base", folder.Path, clock);

        var allocated = Allocation.Measure(warmUpRuns: 2, measuredRuns: 3, run => watch.TryTakeEdit(out _));

        Assert.That(allocated, Is.Zero);
    }
}
