// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime;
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
/// A garbage collection that lands in a save puts bytes on the writing thread's count that are the runtime's
/// and not the save's: the runtime makes a compressor's handle through a cache it holds weakly
/// (<c>RuntimeTypeCache</c>), so a collection drops the cache and the next chunk makes it again, 224 bytes each
/// time. The macOS machine once counted 7, 9 and 13 of them in a run's three saves. So no collection is let
/// land while the saves are measured, but for one save deliberately collected through to show that the count
/// sees what a collection adds.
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

    /// <summary>
    /// What the whole process may allocate over a run's saves before the runtime collects after all: hundreds of
    /// times what the saves do, for whatever another fixture left running, and far below a machine's memory.
    /// </summary>
    private const long RoomWithNoCollection = 64 * 1024 * 1024;

    /// <summary>
    /// The runs a world's saves are measured over before the test gives up holding collections off. The runtime
    /// may collect in spite of being asked not to, which it did once on a hosted Linux machine. The bytes
    /// of that run say nothing about a save, so they are not judged and the run is made again.
    /// </summary>
    private const int RunsToHoldCollectionsOffIn = 5;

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

    // The bug this catches is a save that allocates with the world rather than with its chunks: a buffer or a
    // copy of a chunk's bytes, or a second object for every chunk, each of which passes the bound at the
    // larger world even though the smaller world's save stays under it. The smaller world's last save is
    // collected through on purpose, which proves the other half of the reading in the run itself: that save
    // counts more bytes than the same save counts over a window no collection landed in, which is why
    // collections are held off everywhere else.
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
                Lowest(small.Saves),
                Is.LessThanOrEqualTo(BoundFor(small.UncompressedBytes)),
                Told(small.UncompressedBytes, small.Saves));
            Assert.That(
                Lowest(large.Saves),
                Is.LessThanOrEqualTo(BoundFor(large.UncompressedBytes)),
                Told(large.UncompressedBytes, large.Saves));
            Assert.That(
                Highest(small.Saves),
                Is.GreaterThan(Lowest(small.Saves)),
                "the save the smaller world collected through counts more bytes than the same save counts "
                + "over a window no collection landed in, which is why collections are held off for the others. "
                + Told(small.UncompressedBytes, small.Saves));
        });
    }

    // A compressor for every chunk the save's bytes fill, and room for nothing else that grows with them.
    private static long BoundFor(long uncompressedBytes) =>
        BytesASaveAllocatesBesides + (BytesAChunksCompressorAllocates * ChunksOf(uncompressedBytes));

    private static long ChunksOf(long uncompressedBytes) =>
        (uncompressedBytes + SaveChunkBytes - 1) / SaveChunkBytes;

    private static long Lowest(IReadOnlyList<long> allocatedBytes)
    {
        var lowest = long.MaxValue;
        foreach (var bytes in allocatedBytes)
        {
            lowest = Math.Min(lowest, bytes);
        }

        return lowest;
    }

    private static long Highest(IReadOnlyList<long> allocatedBytes)
    {
        var highest = 0L;
        foreach (var bytes in allocatedBytes)
        {
            highest = Math.Max(highest, bytes);
        }

        return highest;
    }

    private static string Told(long uncompressedBytes, IReadOnlyList<long> allocatedBytes)
    {
        var told = new StringBuilder();
        told.Append(FormattableString.Invariant(
            $"a save of {uncompressedBytes} bytes in {ChunksOf(uncompressedBytes)} chunks has {BoundFor(uncompressedBytes)} bytes to allocate, a compressor a chunk; its saves counted"));
        foreach (var bytes in allocatedBytes)
        {
            told.Append(FormattableString.Invariant($" [{bytes} bytes]"));
        }

        return told.ToString();
    }

    // What the writing thread counted for each measured save at a grid of that width and height, over the first
    // run no collection landed in.
    private static (long UncompressedBytes, List<long> Saves) SavesOfAGridOf(
        int side,
        bool collectThroughTheLastSave)
    {
        for (var run = 0; run < RunsToHoldCollectionsOffIn; run++)
        {
            if (TryMeasureSavesOfAGridOf(side, collectThroughTheLastSave) is { } saves)
            {
                return saves;
            }
        }

        throw new AssertionException(FormattableString.Invariant(
            $"A collection landed in each of {RunsToHoldCollectionsOffIn} runs, with room for {RoomWithNoCollection} bytes without one."));
    }

    // One run, or none when a collection landed in it.
    private static (long UncompressedBytes, List<long> Saves)? TryMeasureSavesOfAGridOf(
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
        if (!TryRunTicksWithNoCollection(load, collectThroughTheLastSave ? LastSaveTick : LastSaveTick + 1))
        {
            return null;
        }

        if (collectThroughTheLastSave)
        {
            RunTheLastTickCollectingThroughItsSave(load);
        }

        var measured = new List<long>();
        var uncompressed = 0L;
        foreach (var save in load.Saves())
        {
            measured.Add(save.BackgroundAllocatedBytes);
            uncompressed = save.UncompressedBytes;
        }

        return (uncompressed, measured);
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

    // The run's first ticks, answering whether no collection landed in them, each waiting for the save it takes. Collections are held off from before the
    // warm-up's save, because holding them off starts with one, whose bytes are then the warm-up's.
    private static bool TryRunTicksWithNoCollection(AutosaveLoad load, int ticks)
    {
        Assert.That(GC.TryStartNoGCRegion(RoomWithNoCollection), Is.True, "the runtime held collections off");
        bool heldOff;
        try
        {
            for (var tick = 0; tick < ticks; tick++)
            {
                load.RunTick(tick);
                WaitForTheSaveToBeWritten(load);
            }
        }
        finally
        {
            // The runtime leaves the mode by itself when it has to collect, and ending it then throws.
            heldOff = GCSettings.LatencyMode == GCLatencyMode.NoGCRegion;
            if (heldOff)
            {
                GC.EndNoGCRegion();
            }
        }

        return heldOff;
    }

    // The last tick, with collections landing in the window the writing thread counts over, which is what
    // shows the count sees what a collection adds. The collecting starts before the tick because the window
    // opens inside it, when the tick hands the writing thread its copy.
    private static void RunTheLastTickCollectingThroughItsSave(AutosaveLoad load)
    {
        using var stop = new CancellationTokenSource();
        var collecting = new Thread(() => CollectUntilStopped(stop.Token)) { IsBackground = true };
        collecting.Start();
        load.RunTick(LastSaveTick);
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
