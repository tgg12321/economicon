// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Globalization;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What a load of a world of real size costs on each of the two threads it runs on: the reading, checking
/// and remapping on the worker the host hands in, and the restore on the thread that advances the world,
/// where a tick waits for it (work/m2-saves/progress.md, T7). The split is only worth having if the part
/// the sim thread pays for is the smaller one, which is what this measures.
/// </summary>
// One load at a time, so the two halves are timed on a machine this fixture is the only load on.
[NonParallelizable]
[Category("Slow")]
public class LoadCostTests
{
    /// <summary>
    /// Loads timed, over one warm-up load that pays for the assembly's own first run. Few, because each one
    /// reads a save of tens of megabytes; the slowest and the fastest of five differ by far less than the
    /// gap the test asserts.
    /// </summary>
    private const int MeasuredLoads = 5;

    [Test]
    public void RestoreTheWorld_OfASaveOfTheFullSizedWorld_CostsLessThanReadingItOnTheWorker()
    {
        using var saving = new FullSizeCommandLoadHost(threads: 8, hashTickCapacity: 8);
        var saved = saving.BuildAndFill();
        var snapshot = WorldSnapshot.Of(saved);
        var bytes = Saves.BytesOf(
            snapshot, Saves.ModulesOf(saved), SavedStoreVersion.AllOf(saved), session: null);
        using var loading = new FullSizeCommandLoadHost(threads: 8, hashTickCapacity: 8);
        var into = loading.BuildAndFill();

        var read = new double[MeasuredLoads];
        var restored = new double[MeasuredLoads];
        for (var load = -1; load < MeasuredLoads; load++)
        {
            var (readMs, restoreMs) = OneLoadOf(bytes, into);
            if (load >= 0)
            {
                read[load] = readMs;
                restored[load] = restoreMs;
            }
        }

        var readMedian = MedianOf(read);
        var restoreMedian = MedianOf(restored);
        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"save {bytes.Length:N0} bytes of {StoreBytesOf(snapshot):N0} uncompressed: "
            + $"read {readMedian:N1} ms, restore {restoreMedian:N1} ms"));

        Assert.That(restoreMedian, Is.LessThan(readMedian), "the restore against the read");
    }

    // What the restore copies back into the stores, which is what its cost grows with: the save's own bytes
    // are the compressed ones.
    private static long StoreBytesOf(WorldSnapshot snapshot)
    {
        var bytes = 0L;
        for (var store = 0; store < snapshot.StoreCount; store++)
        {
            bytes += snapshot.GetStore(store).Bytes.Length;
        }

        return bytes;
    }

    private static (double ReadMs, double RestoreMs) OneLoadOf(byte[] bytes, World into)
    {
        using var from = new MemoryStream(bytes, writable: false);
        var load = new SaveLoad(from, into, Saves.Limits);

        var started = Stopwatch.GetTimestamp();
        load.ReadTheSave();
        var wasRead = Stopwatch.GetTimestamp();
        load.RestoreTheWorld();
        var wasRestored = Stopwatch.GetTimestamp();

        return (Stopwatch.GetElapsedTime(started, wasRead).TotalMilliseconds,
            Stopwatch.GetElapsedTime(wasRead, wasRestored).TotalMilliseconds);
    }

    private static double MedianOf(double[] times)
    {
        var sorted = (double[])times.Clone();
        Array.Sort(sorted);
        return sorted[sorted.Length / 2];
    }
}
