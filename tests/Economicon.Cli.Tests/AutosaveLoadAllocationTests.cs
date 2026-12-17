// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Text;
using Economicon.Core.Jobs;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a save costs the thread it is written on as the world grows: the managed bytes a save allocates there
/// are a compressor for each of its chunks and nothing besides, since every chunk is compressed on its own so
/// that a query can read one store's page (questions.md, Q26's answer, which reverses A3's flat bound;
/// work/m2-snapshots/goal.md, <c>autosave-load</c>, "Background cost").
///
/// The reading is only exact over a window no garbage collection landed in: a collection retires the writing
/// thread's allocation context, and the thread's own byte counter then reads bytes it never allocated. So each
/// save here is measured with the collections that landed in its window beside it, and the bound is held
/// against the quiet windows (progress.md, T14).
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

    /// <summary>The run's last measured save, which is the one a run may deliberately collect through.</summary>
    private const int LastSaveTick = WarmUpTicks + MeasuredTicks - 1;

    /// <summary>Long enough that only a save that is never written runs it out.</summary>
    private static readonly TimeSpan LongEnoughForASave = TimeSpan.FromSeconds(30);

    private const int SaveChunkBytes = 64 * 1024;

    private static readonly AutosaveSaving Saving = new(
        EveryTicks: SaveEveryTicks,
        PooledCopies: PooledCopies,
        ChunkSizeBytes: SaveChunkBytes,
        MaxChunkBytes: SaveChunkBytes,
        MaxUncompressedBytes: 1 << 24);

    /// <summary>
    /// What one chunk's compressor costs the writing thread: the handle Brotli keeps its state behind, which
    /// came to exactly this for both world sizes on the owner's PC and on Linux at four processors and at
    /// sixteen (progress.md, T9 and T14).
    /// </summary>
    private const long BytesAChunksCompressorAllocates = 32;

    /// <summary>
    /// Room for whatever a save allocates once whatever the world, which measured as none. Small enough that
    /// a second object for every chunk still passes the bound at the larger world.
    /// </summary>
    private const long BytesASaveAllocatesBesides = 256;

    /// <summary>One save as it was measured: what the writing thread counted, and what that count is worth.</summary>
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct MeasuredSave(long AllocatedBytes, long Collections);

    // The bug this catches is a save that allocates with the world rather than with its chunks: a buffer or a
    // copy of a chunk's bytes, or a second object for every chunk, each of which passes the bound at the
    // larger world even though the smaller world's save stays under it. The smaller world's last save is
    // collected through on purpose, so the run proves both halves of the reading: a quiet window counts the
    // save's own bytes exactly, and a window a collection landed in counts more than the save ever allocated.
    [Test]
    [Category("Slow")]
    public void Saves_OfAWorldSixteenTimesTheSize_AllocateOnTheWritingThreadOnlyForTheirChunks()
    {
        var small = SavesOfAGridOf(SmallGrid, collectThroughTheLastSave: true);
        var large = SavesOfAGridOf(LargeGrid, collectThroughTheLastSave: false);

        Assert.Multiple(() =>
        {
            Assert.That(small.Saves, Is.Not.Empty, "the smaller world took a measured save");
            Assert.That(large.Saves, Is.Not.Empty, "the larger world took a measured save");
            Assert.That(
                large.UncompressedBytes,
                Is.GreaterThan(4 * small.UncompressedBytes),
                "the larger world's snapshot is more than four times the smaller's");
            Assert.That(
                QuietWindows(small.Saves),
                Is.GreaterThan(0),
                Told(small.UncompressedBytes, small.Saves));
            Assert.That(
                QuietWindows(large.Saves),
                Is.GreaterThan(0),
                Told(large.UncompressedBytes, large.Saves));
            Assert.That(
                MostAllocatedOverAQuietWindow(small.Saves),
                Is.LessThanOrEqualTo(BoundFor(small.UncompressedBytes)),
                Told(small.UncompressedBytes, small.Saves));
            Assert.That(
                MostAllocatedOverAQuietWindow(large.Saves),
                Is.LessThanOrEqualTo(BoundFor(large.UncompressedBytes)),
                Told(large.UncompressedBytes, large.Saves));
            Assert.That(
                MostAllocatedOverAllWindows(small.Saves),
                Is.GreaterThan(MostAllocatedOverAQuietWindow(small.Saves)),
                "the save the smaller world collected through counts more bytes than the same save counts "
                + "over a quiet window, which is why the bound is held against the quiet windows only. "
                + Told(small.UncompressedBytes, small.Saves));
        });
    }

    // A compressor for every chunk the save's bytes fill, and room for nothing else that grows with them.
    private static long BoundFor(long uncompressedBytes) =>
        BytesASaveAllocatesBesides + (BytesAChunksCompressorAllocates * ChunksOf(uncompressedBytes));

    private static long ChunksOf(long uncompressedBytes) =>
        (uncompressedBytes + SaveChunkBytes - 1) / SaveChunkBytes;

    private static int QuietWindows(IReadOnlyList<MeasuredSave> saves)
    {
        var quiet = 0;
        foreach (var save in saves)
        {
            if (save.Collections == 0)
            {
                quiet++;
            }
        }

        return quiet;
    }

    private static long MostAllocatedOverAQuietWindow(IReadOnlyList<MeasuredSave> saves)
    {
        var most = 0L;
        foreach (var save in saves)
        {
            if (save.Collections == 0)
            {
                most = Math.Max(most, save.AllocatedBytes);
            }
        }

        return most;
    }

    private static long MostAllocatedOverAllWindows(IReadOnlyList<MeasuredSave> saves)
    {
        var most = 0L;
        foreach (var save in saves)
        {
            most = Math.Max(most, save.AllocatedBytes);
        }

        return most;
    }

    private static string Told(long uncompressedBytes, IReadOnlyList<MeasuredSave> saves)
    {
        var told = new StringBuilder();
        told.Append(FormattableString.Invariant(
            $"a save of {uncompressedBytes} bytes in {ChunksOf(uncompressedBytes)} chunks has {BoundFor(uncompressedBytes)} bytes to allocate, a compressor a chunk; its saves counted"));
        foreach (var save in saves)
        {
            told.Append(FormattableString.Invariant(
                $" [{save.AllocatedBytes} bytes over a window {save.Collections} collections landed in]"));
        }

        return told.ToString();
    }

    // One run at a grid of that width and height, and what its measured saves cost the writing thread, each
    // with the collections that landed in its window. The window bracketed here holds the writing thread's
    // own, so a save no collection landed in here had none in the window it counted.
    private static (long UncompressedBytes, List<MeasuredSave> Saves) SavesOfAGridOf(
        int side,
        bool collectThroughTheLastSave)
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
        var collectionsAtSave = new List<long>();
        for (var tick = 0; tick < WarmUpTicks + MeasuredTicks; tick++)
        {
            var taken = load.SavesTaken;
            var collections = CollectionsSoFar();
            RunTheTickAndWaitForItsSave(load, tick, collectThroughTheLastSave && tick == LastSaveTick);
            if (tick >= WarmUpTicks && load.SavesTaken > taken)
            {
                collectionsAtSave.Add(CollectionsSoFar() - collections);
            }
        }

        var measured = new List<MeasuredSave>();
        var uncompressed = 0L;
        var at = 0;
        foreach (var save in load.Saves())
        {
            measured.Add(new MeasuredSave(
                save.BackgroundAllocatedBytes,
                at < collectionsAtSave.Count ? collectionsAtSave[at] : 0));
            uncompressed = save.UncompressedBytes;
            at++;
        }

        return (uncompressed, measured);
    }

    /// <summary>Every collection of every generation, which is what a window is quiet when none of landed in.</summary>
    private static long CollectionsSoFar() =>
        GC.CollectionCount(0) + GC.CollectionCount(1) + GC.CollectionCount(2);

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

    // One tick and the wait for the save it takes. Collecting through it puts collections in the window the
    // writing thread counts over, which is what the run needs one save measured through to show what the
    // count over such a window is worth. The collecting starts before the tick because the window opens
    // inside it, when the tick hands the writing thread its copy.
    private static void RunTheTickAndWaitForItsSave(AutosaveLoad load, long tick, bool collectThrough)
    {
        if (!collectThrough)
        {
            load.RunTick(tick);
            WaitForTheSaveToBeWritten(load);
            return;
        }

        using var stop = new CancellationTokenSource();
        var collecting = new Thread(() => CollectUntilStopped(stop.Token)) { IsBackground = true };
        collecting.Start();
        load.RunTick(tick);
        WaitForTheSaveToBeWritten(load);
        stop.Cancel();
        collecting.Join();
    }

    private static void CollectUntilStopped(CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            GC.Collect(0, GCCollectionMode.Forced, blocking: true);
        }
    }
}
