// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The save a host writes of a world at a tick boundary (design section 6): what the writer puts in it, what
/// a reader gets back, which thread the bytes are written on, and that the bytes are the documented ones.
/// </summary>
public class SaveTests
{
    private const int MaxChunkBytes = 1 << 20;

    private const int MaxUncompressedBytes = 1 << 24;

    private const int FewTicks = 4;

    /// <summary>
    /// Where a save of a world of one module whose id is seven characters long, and the five stores such a
    /// world holds, has its first chunk: what the head's documented bytes come to, written out by hand so a
    /// change to the layout fails a test rather than hiding behind it.
    /// </summary>
    private const int ChunksOfSuchAWorldsSaveAt = 143;

    private static readonly SavedModule[] Modules =
    [
        new(new NamespacedId("a:trade"), new ModuleVersion(1, 0, 0)),
    ];

    /// <summary>The sequence number each slot's next command will carry, as a session hands it over.</summary>
    private static readonly long[] NextSequencePerSlot = [4, 0, 9];

    /// <summary>The turn as a session hands it over: bytes the save carries and gives back unread.</summary>
    private static readonly byte[] Turn = [0x07, 0x00, 0x00, 0x00];

    // Everything the writer was given comes back: the identity of the build and the content, the modules and
    // their versions, every store's version, the world at the tick it was taken, the commands waiting for
    // ticks it has not run, and the session's sequence numbers and turn. No scenario file is involved: the
    // world is built in this process.
    [Test]
    public void Write_OfAWorldAtATickBoundary_ReadsBackEveryPartItWasGiven()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        Post(world, tick: FewTicks + 2, slot: 1, sequence: 9, row: 1, amount: 50);
        var stores = StoresOf(world);
        var bytes = BytesOf(WorldSnapshot.Of(world), stores, SessionOfThreeSlots());

        var save = Save.Read(bytes, MaxChunkBytes, MaxUncompressedBytes);

        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());
        save.World.RestoreInto(loaded);
        Assert.Multiple(() =>
        {
            Assert.That(save.FormatVersion, Is.EqualTo(SaveWriter.Format));
            Assert.That(save.SimulationVersion, Is.EqualTo(EngineInfo.SimulationVersion));
            Assert.That(save.ContentFingerprint.Length, Is.Zero, "no content packs until M3");
            Assert.That(save.PackCount, Is.Zero, "no content packs until M3");
            Assert.That(save.Modules, Is.EqualTo(Modules));
            Assert.That(save.Stores, Is.EqualTo(stores));
            Assert.That(save.World.Tick, Is.EqualTo(world.Tick));
            Assert.That(save.World.Seed, Is.EqualTo(world.Seed));
            Assert.That(WorldLook.Queued(loaded), Is.EqualTo(WorldLook.Queued(world)));
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(world.FinalStateHash()));
            Assert.That(save.Session!.SlotCount, Is.EqualTo(NextSequencePerSlot.Length));
            Assert.That(SequencesOf(save.Session), Is.EqualTo(NextSequencePerSlot));
            Assert.That(save.Session.Turn.ToArray(), Is.EqualTo(Turn));
        });
    }

    // A save written outside a session has no session part, and a reader gives nothing back for one rather
    // than refusing the file.
    [Test]
    public void Write_OfAWorldWithoutASession_ReadsBackNoSessionPart()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        var bytes = BytesOf(WorldSnapshot.Of(world), StoresOf(world), session: null);

        var save = Save.Read(bytes, MaxChunkBytes, MaxUncompressedBytes);

        Assert.That(save.Session, Is.Null);
    }

    // The writer starts no thread of its own: the host calls it on the worker it keeps for saving, as it
    // calls the snapshot writer, and the world goes on ticking meanwhile because the snapshot is a copy.
    [Test]
    public void Write_OnTheWorkerTheHostHandsIn_WritesTheBytesThereWhileTheWorldGoesOn()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);
        var snapshot = WorldSnapshot.Of(world);
        var hashAtTheBoundary = world.FinalStateHash();
        using var written = new SaveStream();
        var contents = new SaveContents
        {
            Snapshot = snapshot,
            Modules = Modules,
            Stores = StoresOf(world),
            Session = SessionOfThreeSlots(),
        };
        var worker = new Thread(() => SaveWriter.Write(written, contents)) { Name = "test save worker" };

        worker.Start();
        world.Advance();
        world.Advance();
        var joined = worker.Join(SavingThread.LongEnough);

        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());
        Save.Read(written.Bytes, MaxChunkBytes, MaxUncompressedBytes).World.RestoreInto(loaded);
        Assert.Multiple(() =>
        {
            Assert.That(joined, Is.True, "the save finished on the worker");
            Assert.That(written.WritingThreadId, Is.EqualTo(worker.ManagedThreadId));
            Assert.That(written.WritingThreadName, Is.EqualTo("test save worker"));
            Assert.That(world.Tick, Is.EqualTo(FewTicks + 2), "the world went on ticking");
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(hashAtTheBoundary));
        });
    }

    // The sections of a save frozen as far as they are this format's own: the head byte for byte, then the
    // snapshot's own form with every chunk by the bytes it holds and their hash, then the session's bytes. A
    // snapshot chunk's compressed bytes are the compressor's choice and could move with a runtime, so they
    // are stepped over and not frozen (work/m2-replays/progress.md, T9).
    [Test]
    public void Write_OfAWorldOfOneModule_WritesTheSectionsOfTheGoldenFile()
    {
        using var host = new SnapshotHost();
        var world = Advanced(host, FewTicks);

        var bytes = BytesOf(WorldSnapshot.Of(world), StoresOf(world), SessionOfThreeSlots());

        Golden.Verify(DescribedSections(bytes), "Save.Bytes");
    }

    private static string DescribedSections(byte[] save)
    {
        var lines = new StringBuilder("head:\n").Append(FileLook.Described(save[..ChunksOfSuchAWorldsSaveAt]));
        var chunks = FileLook.ChunksIn(save, ChunksOfSuchAWorldsSaveAt);
        var snapshotDescribed = false;
        foreach (var (kind, bytes) in chunks)
        {
            if (kind != SaveFormat.SnapshotChunk)
            {
                lines.Append(DescribedChunk(kind, bytes));
            }
            else if (!snapshotDescribed)
            {
                lines.Append(FileLook.DescribedSnapshot(
                    FileLook.BytesOfKind(chunks, SaveFormat.SnapshotChunk)));
                snapshotDescribed = true;
            }
        }

        return lines.ToString();
    }

    private static string DescribedChunk(byte kind, byte[] bytes) => kind == SaveFormat.SessionChunk
        ? "session chunk:\n" + FileLook.Described(bytes)
        : string.Create(CultureInfo.InvariantCulture, $"chunk of kind {kind}: {bytes.Length} bytes\n");

    private static byte[] BytesOf(
        WorldSnapshot snapshot,
        IReadOnlyList<SavedStoreVersion> stores,
        SaveSession? session)
    {
        using var written = new MemoryStream();
        SaveWriter.Write(
            written,
            new SaveContents { Snapshot = snapshot, Modules = Modules, Stores = stores, Session = session });
        return written.ToArray();
    }

    private static SaveSession SessionOfThreeSlots() => new(NextSequencePerSlot, Turn);

    private static long[] SequencesOf(SaveSession session)
    {
        var sequences = new long[session.SlotCount];
        for (var slot = 0; slot < sequences.Length; slot++)
        {
            sequences[slot] = session.NextSequenceFor(slot);
        }

        return sequences;
    }

    // Every store of the world at the version its module declares it at, which is 1 until a module can say
    // otherwise (work/m2-saves, T3).
    private static SavedStoreVersion[] StoresOf(World world)
    {
        var stores = new SavedStoreVersion[world.StoreCount];
        for (var at = 0; at < stores.Length; at++)
        {
            stores[at] = new SavedStoreVersion(world.GetStore(at).Id, Version: 1);
        }

        return stores;
    }

    private static World Advanced(SnapshotHost host, int ticks)
    {
        var world = host.Build(new TradeModule());
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }

        return world;
    }

    private static void Post(World world, long tick, int slot, long sequence, int row, long amount) =>
        world.Submit(TradeModule.PostId, slot, tick, sequence, new Posting(row, amount), Posting.Write);
}
