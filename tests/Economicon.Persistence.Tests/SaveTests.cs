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
    // Everything the writer was given comes back: the identity of the build and the content, the modules and
    // their versions, every store's version, the world at the tick it was taken, the commands waiting for
    // ticks it has not run, and the session's sequence numbers and turn. No scenario file is involved: the
    // world is built in this process.
    [Test]
    public void Write_OfAWorldAtATickBoundary_ReadsBackEveryPartItWasGiven()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        Post(world, tick: Saves.FewTicks + 2, slot: 1, sequence: 9, row: 1, amount: 50);
        var stores = SavedStoreVersion.AllOf(world);
        var bytes = Saves.BytesOf(WorldSnapshot.Of(world), stores, Saves.SessionOfThreeSlots());

        var save = Save.Read(bytes, Saves.Limits);

        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());
        save.World.RestoreInto(loaded);
        Assert.Multiple(() =>
        {
            Assert.That(save.Metadata.FormatVersion, Is.EqualTo(SaveWriter.Format));
            Assert.That(save.Metadata.SimulationVersion, Is.EqualTo(EngineInfo.SimulationVersion));
            Assert.That(save.Metadata.Tick, Is.EqualTo(world.Tick));
            Assert.That(save.Metadata.ContentFingerprint.Length, Is.Zero, "no content packs until M3");
            Assert.That(save.Metadata.PackCount, Is.Zero, "no content packs until M3");
            Assert.That(save.Metadata.Modules, Is.EqualTo(Saves.Modules));
            Assert.That(save.Metadata.Stores, Is.EqualTo(stores));
            Assert.That(save.World.Tick, Is.EqualTo(world.Tick));
            Assert.That(save.World.Seed, Is.EqualTo(world.Seed));
            Assert.That(WorldLook.Queued(loaded), Is.EqualTo(WorldLook.Queued(world)));
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(world.FinalStateHash()));
            Assert.That(save.Session!.SlotCount, Is.EqualTo(Saves.NextSequencePerSlot.Length));
            Assert.That(Saves.SequencesOf(save.Session), Is.EqualTo(Saves.NextSequencePerSlot));
            Assert.That(save.Session.Turn.ToArray(), Is.EqualTo(Saves.Turn));
            Assert.That(
                Saves.CommandsOf(save.Session),
                Is.EqualTo(Saves.CommandsOf(Saves.SessionOfThreeSlots())),
                "the commands the session was holding for ticks to come, in its own order with their bytes");
        });
    }

    // A save written outside a session has no session part, and a reader gives nothing back for one rather
    // than refusing the file.
    [Test]
    public void Write_OfAWorldWithoutASession_ReadsBackNoSessionPart()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var bytes = Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null);

        var save = Save.Read(bytes, Saves.Limits);

        Assert.That(save.Session, Is.Null);
    }

    // The writer starts no thread of its own: the host calls it on the worker it keeps for saving, as it
    // calls the snapshot writer, and the world goes on ticking meanwhile because the snapshot is a copy.
    [Test]
    public void Write_OnTheWorkerTheHostHandsIn_WritesTheBytesThereWhileTheWorldGoesOn()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var snapshot = WorldSnapshot.Of(world);
        var hashAtTheBoundary = world.FinalStateHash();
        using var written = new SaveStream();
        var contents = new SaveContents
        {
            Snapshot = snapshot,
            Modules = Saves.Modules,
            Stores = SavedStoreVersion.AllOf(world),
            Session = Saves.SessionOfThreeSlots(),
        };
        var worker = new Thread(() => SaveWriter.Write(written, contents)) { Name = "test save worker" };

        worker.Start();
        world.Advance();
        world.Advance();
        var joined = worker.Join(SavingThread.LongEnough);

        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());
        Save.Read(written.Bytes, Saves.Limits).World.RestoreInto(loaded);
        Assert.Multiple(() =>
        {
            Assert.That(joined, Is.True, "the save finished on the worker");
            Assert.That(written.WritingThreadId, Is.EqualTo(worker.ManagedThreadId));
            Assert.That(written.WritingThreadName, Is.EqualTo("test save worker"));
            Assert.That(world.Tick, Is.EqualTo(Saves.FewTicks + 2), "the world went on ticking");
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
        var world = Saves.Advanced(host, Saves.FewTicks);

        var bytes = Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), Saves.SessionOfThreeSlots());

        Golden.Verify(DescribedSections(bytes), "Save.Bytes");
    }

    private static string DescribedSections(byte[] save)
    {
        var lines = new StringBuilder("head:\n").Append(FileLook.Described(save[..Saves.HeadBytesOfSuchASave]));
        var chunks = FileLook.ChunksIn(save, Saves.HeadBytesOfSuchASave);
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

    private static void Post(World world, long tick, int slot, long sequence, int row, long amount) =>
        world.Submit(TradeModule.PostId, slot, tick, sequence, new Posting(row, amount), Posting.Write);
}
