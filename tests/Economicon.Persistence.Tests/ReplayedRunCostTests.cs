// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What playing a replay back costs: nothing per tick. The commands and their payloads are read out of the
/// replay once, when the playback is built, so a tick of a playback allocates no more than a tick of the run
/// it was recorded from - on the thread the world ticks on or on the tick workers.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else NUnit starts may run beside this fixture.
[NonParallelizable]
public class ReplayedRunCostTests
{
    private const int Threads = 8;
    private const int WarmUpRuns = 4;
    private const int MeasuredRuns = 20;

    // One tick per run, so the recording must reach as far as the last run plays.
    private const int Ticks = WarmUpRuns + MeasuredRuns;

    [Test]
    public void PlayTo_TickAfterTick_AllocatesNothingOnTheSimThreadOrTheTickWorkers()
    {
        var replay = RecordedRuns.ReplayOf(Ticks, Threads);
        using var host = new SnapshotHost(Threads, RecordedRuns.CheckpointInterval);
        var played = ReplayedRun.Of(replay, RecordedRuns.TheTradeModule, RecordedRuns.HostOf(host));

        var allocated = Allocation.MeasureEveryThread(
            WarmUpRuns, MeasuredRuns, run => played.PlayTo(run), host.Workers.Read);

        Assert.Multiple(() =>
        {
            Assert.That(allocated.OnTheCallingThread, Is.Zero, "bytes on the thread the world ticks on");
            Assert.That(allocated.OnOtherThreads, Is.Zero, "bytes on the tick workers");
            Assert.That(played.FirstDifference, Is.Null, "the first checkpoint that differs");
            Assert.That(played.World.Tick, Is.EqualTo(Ticks), "the ticks played");
        });
    }
}
