// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.HotReload.Tests;

/// <summary>
/// The host asks for a finished attempt once a tick, and almost every tick there is none, so asking has to
/// cost nothing: a collection in the middle of a tick is a hitch.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class ReloadPreparationAllocationTests
{
    [Test]
    public void TryTakeAttempt_WithNoAttemptToTakeAfterWarmUp_AllocatesNothing()
    {
        using var folder = WatchFolder.Create();
        folder.CopyFrom("base", BasePack.Folder);
        var preparation = ReloadPreparationTests.PreparationOver(folder, new HeldBackground());

        var allocated = Allocation.Measure(
            warmUpRuns: 2, measuredRuns: 3, run => preparation.TryTakeAttempt(out _));

        Assert.That(allocated, Is.Zero);
    }
}
