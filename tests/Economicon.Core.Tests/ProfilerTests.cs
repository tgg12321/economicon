// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

// Apart from the fixtures that run in parallel: this one measures allocation, and the runtime charges a table
// it shares between threads to whichever thread is calling when another thread's calls fill it (progress.md, T16).
[NonParallelizable]
public class ProfilerTests
{
    [Test]
    public void OpenZone_Closed_RecordsNameStartAndDuration()
    {
        var time = new FakeTime { Timestamp = 100 };
        var profiler = new Profiler(time, capacity: 4);

        var zone = profiler.OpenZone("pathfinding");
        time.Timestamp = 130;
        zone.Dispose();

        Assert.That(profiler.RecordCount, Is.EqualTo(1));
        Assert.That(profiler.GetRecord(0), Is.EqualTo(new ZoneRecord("pathfinding", Start: 100, Duration: 30)));
    }

    [Test]
    public void OpenZone_NestedInAnother_RecordsEachWhenItCloses()
    {
        var time = new FakeTime { Timestamp = 10 };
        var profiler = new Profiler(time, capacity: 4);

        using (profiler.OpenZone("market"))
        {
            time.Timestamp = 12;
            using (profiler.OpenZone("bids"))
            {
                time.Timestamp = 15;
            }

            time.Timestamp = 20;
            using (profiler.OpenZone("asks"))
            {
                time.Timestamp = 21;
            }

            time.Timestamp = 30;
        }

        Assert.That(RecordsOf(profiler), Is.EqualTo(new[]
        {
            new ZoneRecord("bids", Start: 12, Duration: 3),
            new ZoneRecord("asks", Start: 20, Duration: 1),
            new ZoneRecord("market", Start: 10, Duration: 20),
        }));
    }

    [Test]
    public void OpenZone_MoreClosedThanCapacity_KeepsTheLatestOldestFirst()
    {
        var time = new FakeTime();
        var profiler = new Profiler(time, capacity: 3);

        CloseZones(profiler, time, "a", "b", "c", "d", "e");

        Assert.That(RecordsOf(profiler), Is.EqualTo(new[]
        {
            new ZoneRecord("c", Start: 2, Duration: 1),
            new ZoneRecord("d", Start: 3, Duration: 1),
            new ZoneRecord("e", Start: 4, Duration: 1),
        }));
    }

    [Test]
    public void ZonesClosed_MoreClosedThanCapacity_CountsTheOverwrittenToo()
    {
        var time = new FakeTime();
        var profiler = new Profiler(time, capacity: 3);

        CloseZones(profiler, time, "a", "b", "c", "d", "e");

        Assert.That(profiler.ZonesClosed, Is.EqualTo(5));
        Assert.That(profiler.RecordCount, Is.EqualTo(3));
    }

    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_CapacityNotPositive_ThrowsNamingCapacity(int capacity)
    {
        Assert.That(
            () => new Profiler(new FakeTime(), capacity),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("capacity"));
    }

    [Test]
    public void Constructor_NoTimeSource_ThrowsNamingTime()
    {
        Assert.That(
            () => new Profiler(null!, capacity: 4),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("time"));
    }

    [Test]
    public void OpenZone_NoName_ThrowsNamingName()
    {
        var profiler = new Profiler(new FakeTime(), capacity: 4);

        Assert.That(
            () => profiler.OpenZone(null!).Dispose(),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("name"));
    }

    [TestCase(-1)]
    [TestCase(2)]
    public void GetRecord_IndexOutsideTheRecordsHeld_ThrowsNamingIndex(int index)
    {
        var time = new FakeTime();
        var profiler = new Profiler(time, capacity: 4);
        CloseZones(profiler, time, "a", "b");

        Assert.That(
            () => profiler.GetRecord(index),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("index"));
    }

    [Test]
    public void OpenZone_AfterWarmUp_AllocatesNothingPerZone()
    {
        // The real time source, as a host passes it; the capacity is far below the zone count so the ring wraps.
        var profiler = new Profiler(TimeProvider.System, capacity: 64);
        CloseNestedZonePairs(profiler, pairs: 1_000);

        var before = GC.GetAllocatedBytesForCurrentThread();
        CloseNestedZonePairs(profiler, pairs: 10_000);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.That(allocated, Is.Zero);
        Assert.That(profiler.ZonesClosed, Is.EqualTo(22_000));
    }

    private static void CloseNestedZonePairs(Profiler profiler, int pairs)
    {
        for (var i = 0; i < pairs; i++)
        {
            using (profiler.OpenZone("outer"))
            using (profiler.OpenZone("inner"))
            {
            }
        }
    }

    /// <summary>Opens and closes one zone per name, each one timestamp unit long, back to back from the current time.</summary>
    private static void CloseZones(Profiler profiler, FakeTime time, params string[] names)
    {
        foreach (var name in names)
        {
            using (profiler.OpenZone(name))
            {
                time.Timestamp++;
            }
        }
    }

    private static ZoneRecord[] RecordsOf(Profiler profiler)
    {
        var records = new ZoneRecord[profiler.RecordCount];
        for (var i = 0; i < records.Length; i++)
        {
            records[i] = profiler.GetRecord(i);
        }

        return records;
    }
}
