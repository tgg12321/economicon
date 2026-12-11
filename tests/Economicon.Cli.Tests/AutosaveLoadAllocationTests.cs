// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core.Jobs;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a save costs the thread it is written on as the world grows: the managed bytes a save allocates there
/// must not grow with the world, which is what one compressor a save buys (questions.md, A3;
/// work/m2-snapshots/goal.md, <c>autosave-load</c>, "Background cost").
/// </summary>
// Apart from the fixtures that run in parallel: both runs read their own threads' byte counts.
[NonParallelizable]
public class AutosaveLoadAllocationTests
{
    private const int Entities = 400;
    private const int ChurnPerTick = 40;
    private const int FieldRows = 64;
    private const int ChunkSize = 16;
    private const int Threads = 2;

    // The two sizes of the large store: the second's grid holds sixteen times the cells of the first, so its
    // snapshot is well past the four times the item asks for.
    private const int SmallGrid = 200;
    private const int LargeGrid = 800;

    // One warm-up save and then three measured ones, all through one pooled copy, with the run waiting for
    // each save to be written before it ticks on. A copy takes its chunk buffers on its first save, so the
    // warm-up's save is what makes the measured ones measure a save rather than those buffers
    // (progress.md, T8); and the wait is what lets a world this small, whose ten ticks are far quicker than
    // a save of twenty megabytes, take every save it asks for instead of having them refused.
    private const int WarmUpTicks = 10;
    private const int MeasuredTicks = 30;
    private const int SaveEveryTicks = 10;
    private const int PooledCopies = 1;

    /// <summary>Long enough that only a save that is never written runs it out.</summary>
    private static readonly TimeSpan LongEnoughForASave = TimeSpan.FromSeconds(30);

    private static readonly AutosaveSaving Saving = new(
        EveryTicks: SaveEveryTicks,
        PooledCopies: PooledCopies,
        ChunkSizeBytes: 64 * 1024,
        MaxChunkBytes: 64 * 1024,
        MaxUncompressedBytes: 1 << 24);

    // The bug this catches is a compressor made for every chunk of a save instead of one for the save: the
    // allocation per save would then rise with the chunks, and so with the world (questions.md, A3).
    [Test]
    [Category("Slow")]
    public void Saves_OfAWorldSixteenTimesTheSize_AllocateNoMoreOnTheWritingThreadPerSave()
    {
        var small = SavesOfAGridOf(SmallGrid);
        var large = SavesOfAGridOf(LargeGrid);

        Assert.Multiple(() =>
        {
            Assert.That(small.Saves, Is.GreaterThan(0), "the smaller world took a measured save");
            Assert.That(large.Saves, Is.GreaterThan(0), "the larger world took a measured save");
            Assert.That(
                large.UncompressedBytes,
                Is.GreaterThan(4 * small.UncompressedBytes),
                "the larger world's snapshot is more than four times the smaller's");
            Assert.That(
                large.MostAllocatedPerSave,
                Is.LessThanOrEqualTo(small.MostAllocatedPerSave),
                FormattableString.Invariant(
                    $"a save of {large.UncompressedBytes} bytes allocated {large.MostAllocatedPerSave} bytes where one of {small.UncompressedBytes} allocated {small.MostAllocatedPerSave}"));
        });
    }

    // One run at a grid of that width and height, and what its measured saves cost the writing thread.
    private static (long UncompressedBytes, long MostAllocatedPerSave, int Saves) SavesOfAGridOf(int side)
    {
        using var jobs = new JobScheduler(Threads);
        using var load = new AutosaveLoad(
            TimeProvider.System,
            jobs,
            new AutosaveLoadRun(
                new CoreLoadModule(Entities, ChurnPerTick, FieldRows),
                new AutosaveLoadModule(side, side),
                Threads,
                ChunkSize,
                WarmUpTicks,
                MeasuredTicks),
            Saving,
            static () => new SaveToNowhereStream());
        for (var tick = 0; tick < WarmUpTicks + MeasuredTicks; tick++)
        {
            load.RunTick(tick);
            WaitForTheSaveToBeWritten(load);
        }

        var most = 0L;
        var uncompressed = 0L;
        var saves = load.Saves();
        foreach (var save in saves)
        {
            most = Math.Max(most, save.BackgroundAllocatedBytes);
            uncompressed = save.UncompressedBytes;
        }

        return (uncompressed, most, saves.Count);
    }

    // The writing thread catching up with what has been asked for, so the next save is never refused. A real
    // pass never waits on the sim thread; this test does, to measure one save at a time.
    private static void WaitForTheSaveToBeWritten(AutosaveLoad load)
    {
        if (!SpinWait.SpinUntil(() => load.SavesWritten == load.SavesTaken, LongEnoughForASave))
        {
            Assert.Fail(FormattableString.Invariant(
                $"{load.SavesWritten} of {load.SavesTaken} saves were written within {LongEnoughForASave}."));
        }
    }
}
