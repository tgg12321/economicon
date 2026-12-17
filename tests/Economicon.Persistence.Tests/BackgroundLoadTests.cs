// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// Loading a save on the thread the host hands in (design section 6, work/m2-saves/goal.md): the reading,
/// decompressing, checking and remapping happen there, the world is put back between two ticks on the
/// thread that advances it, and the load says how far it has got while it runs.
/// </summary>
public class BackgroundLoadTests
{
    /// <summary>The name every thread of the tick pool is given, which no stage of a load may run on.</summary>
    private const string TickWorkerThreadName = "Economicon job worker";

    /// <summary>Bytes per read of the save, small so that a load of a test's save reports progress as it goes.</summary>
    private const int BytesPerRead = 64;

    /// <summary>Long enough that a load left to itself would have read the save, were it to read it.</summary>
    private static readonly TimeSpan ShortEnoughThatNothingRanIt = TimeSpan.FromMilliseconds(250);

    /// <summary>Another random root than the worlds of these tests are built with.</summary>
    private const ulong AnotherRandomRoot = 20_261_211;

    // The whole point of the division: a game loads while it draws, so the file read, the decompression, the
    // checks and the remap go to the thread the host hands in and the world is put back on the thread that
    // advances it. The bug this catches is a load that reads the save on the sim thread or on a tick worker,
    // which would hitch the frame or run beside a tick.
    [Test]
    public void ReadTheSave_OnTheThreadTheHostHandedIn_ReadsTheSaveThereAndNotOnTheSimThread()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var saved = WorldLook.StateHashOf(world);
        using var from = new LoadStream(ASaveOf(world));
        using var into = new SnapshotHost();
        var loaded = into.Build(new TradeModule());
        var load = new SaveLoad(from, loaded, Saves.Limits);
        using var loading = new LoadingThread(load);

        Assert.That(loading.WaitUntilItHasRead(), Is.True, $"the save was read ({loading.Failure})");
        var untouched = WorldLook.StateHashOf(loaded);
        var read = load.RestoreTheWorld();

        Assert.Multiple(() =>
        {
            Assert.That(loading.Failure, Is.Null, "the read went through");
            Assert.That(from.ReadingThreadId, Is.EqualTo(loading.ThreadId), "read on the thread handed in");
            Assert.That(from.ReadOnMoreThanOneThread, Is.False, "one thread read the save");
            Assert.That(
                from.ReadingThreadId,
                Is.Not.EqualTo(Environment.CurrentManagedThreadId),
                "not the thread that advances the world");
            Assert.That(
                from.ReadingThreadName,
                Does.Not.StartWith(TickWorkerThreadName),
                "not one of the tick pool's workers");
            Assert.That(untouched, Is.Not.EqualTo(saved), "the world was not touched by the read itself");
            Assert.That(loaded.Tick, Is.EqualTo(Saves.FewTicks), "the tick the save was taken at");
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(saved), "the state of that tick");
            Assert.That(read.Metadata.Tick, Is.EqualTo(Saves.FewTicks), "what the save says about itself");
            Assert.That(read.Session, Is.Not.Null, "the session the save carries");
        });
    }

    // The chunk hashes are checked where the bytes are read, so a damaged save costs the sim thread nothing
    // at all: the refusal comes out of the host's own thread and the world is left exactly as it was.
    [Test]
    public void ReadTheSave_OfASaveWithABitFlipped_IsRefusedOnThatThreadWithTheWorldUntouched()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var bytes = ASaveOf(world);
        bytes[bytes.Length / 2] ^= 0b0000_0001;
        using var from = new LoadStream(bytes);
        using var into = new SnapshotHost();
        var loaded = into.Build(new TradeModule());
        var before = WorldLook.StateHashOf(loaded);
        var load = new SaveLoad(from, loaded, Saves.Limits);
        using var loading = new LoadingThread(load);

        Assert.That(loading.WaitUntilItHasRead(), Is.True, "the read ended");

        Assert.Multiple(() =>
        {
            Assert.That(loading.Failure, Is.InstanceOf<ByteFormatException>(), "the save was refused");
            Assert.That(from.ReadingThreadId, Is.EqualTo(loading.ThreadId), "refused on the thread handed in");
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(before), "the world was left as it was");
            Assert.That(loaded.Tick, Is.Zero, "no tick of the save reached the world");
        });
    }

    // Everything the world itself refuses - its random root, its stores, the commands its queue can take,
    // the rows of its archetypes - is weighed where the bytes are, not where the ticks are. The bug this
    // catches is a check left in the restore, which would put the cost of judging a save on the sim thread.
    [Test]
    public void ReadTheSave_OfAWorldBuiltWithAnotherRandomRoot_IsRefusedOnThatThreadWithTheWorldUntouched()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var from = new LoadStream(ASaveOf(world));
        using var into = new SnapshotHost(seed: AnotherRandomRoot);
        var loaded = into.Build(new TradeModule());
        var before = WorldLook.StateHashOf(loaded);
        var load = new SaveLoad(from, loaded, Saves.Limits);
        using var loading = new LoadingThread(load);

        Assert.That(loading.WaitUntilItHasRead(), Is.True, "the read ended");

        Assert.Multiple(() =>
        {
            Assert.That(loading.Failure, Is.InstanceOf<ByteFormatException>(), "the save was refused");
            Assert.That(from.ReadingThreadId, Is.EqualTo(loading.ThreadId), "refused on the thread handed in");
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(before), "the world was left as it was");
        });
    }

    // A host draws a loading screen from these numbers, so they only rise and they end at the total.
    [Test]
    public void Progress_ReadWhileASaveIsLoaded_RisesToTheSavesOwnBytesAndChunks()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var bytes = ASaveOf(world);
        using var from = new LoadStream(bytes, BytesPerRead);
        using var into = new SnapshotHost();
        var loaded = into.Build(new TradeModule());
        var load = new SaveLoad(from, loaded, Saves.Limits);
        var seen = new List<SaveProgress>();
        from.AtEachRead = () => seen.Add(load.Progress);

        load.ReadTheSave();
        var done = load.Progress;

        Assert.Multiple(() =>
        {
            Assert.That(seen, Has.Count.GreaterThan(2), "progress readings while the save was read");
            Assert.That(seen.Select(progress => progress.DoneBytes), Is.Ordered, "the bytes done only rise");
            Assert.That(seen[0].DoneBytes, Is.Zero, "nothing read at the first reading");
            Assert.That(seen[^1].DoneBytes, Is.GreaterThan(0), "something read at the last reading");
            Assert.That(
                seen[0].TotalBytes,
                Is.EqualTo(bytes.Length),
                "a stream that says its length gives the total from the first reading");
            Assert.That(done.DoneBytes, Is.EqualTo(bytes.Length), "every byte of the save was read");
            Assert.That(done.TotalBytes, Is.EqualTo(bytes.Length), "the bytes done came to the total");
            Assert.That(done.TotalChunks, Is.GreaterThan(0), "the save holds chunks");
            Assert.That(done.DoneChunks, Is.EqualTo(done.TotalChunks), "every chunk of the save was taken");
        });
    }

    // Nothing in a load starts a thread or picks a moment of its own: the host says when each part runs, so
    // a loader nothing drives has read nothing at all.
    [Test]
    public void ReadTheSave_WithNothingDrivingTheLoad_ReadsNothingOfItsOwnAccord()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var from = new LoadStream(ASaveOf(world));
        using var into = new SnapshotHost();
        var loaded = into.Build(new TradeModule());
        var load = new SaveLoad(from, loaded, Saves.Limits);

        Assert.That(from.WaitUntilItIsRead(ShortEnoughThatNothingRanIt), Is.False, "nothing read it");

        Assert.Multiple(() =>
        {
            Assert.That(from.ReadingThreadId, Is.Zero, "no thread read the save");
            Assert.That(load.Progress, Is.EqualTo(default(SaveProgress)), "nothing done and no total known");
            Assert.That(loaded.Tick, Is.Zero, "the world was left as it was");
        });
    }

    // Restoring is the one part that has to wait for the host to park the world between two ticks, so a
    // world asked to take a save nobody has read yet is told so rather than left half loaded.
    [Test]
    public void RestoreTheWorld_BeforeTheSaveWasRead_SaysTheSaveHasNotBeenReadYet()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var from = new LoadStream(ASaveOf(world));
        using var into = new SnapshotHost();
        var loaded = into.Build(new TradeModule());
        var load = new SaveLoad(from, loaded, Saves.Limits);

        Assert.That(load.RestoreTheWorld, Throws.InvalidOperationException);
    }

    // A host that draws a load's cost, and econ bench that holds it to the load budget (work/m2-saves/goal.md,
    // *Performance*), need each stage of a load timed, and only the loader can see where one stage ends and
    // the next begins. Each is a zone of the world's own profiler. The bug this catches is a stage whose zone
    // was never opened: its time would disappear into a neighbour's and the report would name four stages.
    [Test]
    public void ReadTheSave_IntoAWorldWhoseProfilerCaptures_RecordsEveryStageOfTheLoadAsAZoneOfItsOwn()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var from = new LoadStream(ASaveOf(world));
        using var into = new SnapshotHost();
        var loaded = into.Build(new TradeModule());
        loaded.Profiler.Capturing = true;
        var load = new SaveLoad(from, loaded, Saves.Limits);

        load.ReadTheSave();
        load.RestoreTheWorld();

        Assert.That(
            ZoneNamesOf(loaded.Profiler),
            Is.EquivalentTo(
                new[]
                {
                    SaveZones.Read,
                    SaveZones.Decompress,
                    SaveZones.Check,
                    SaveZones.Remap,
                    SaveZones.Restore,
                }),
            "every stage of the load, and nothing else, was recorded");
    }

    private static byte[] ASaveOf(World world) =>
        Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), Saves.SessionOfThreeSlots());

    // The names the profiler holds, each once: the checking is done where each thing to check is read, so one
    // stage is recorded more than once in a load and a reader of the report sums the records of a name.
    private static IReadOnlyList<string> ZoneNamesOf(Profiler profiler)
    {
        var names = new SortedSet<string>(StringComparer.Ordinal);
        for (var record = 0; record < profiler.RecordCount; record++)
        {
            names.Add(profiler.GetRecord(record).Name);
        }

        return [.. names];
    }
}
