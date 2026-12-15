// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// Reading a save back (design section 6): the metadata a save browser needs without restoring anything, and
/// the load that puts the world back into a built world, including what it refuses.
/// </summary>
public class SaveReaderTests
{
    /// <summary>
    /// Which byte of a save says what tick its world is at: the eight right after the opening bytes, the
    /// layout version and the simulation version, written out by hand so a change to the layout fails a test.
    /// </summary>
    private const int TickAt = 4 + sizeof(byte) + sizeof(uint);

    /// <summary>A tick no world of these tests is at, for a head that disagrees with its world.</summary>
    private const long AnotherTick = 77;

    // Everything a save browser shows comes out of the head alone: a reader that has read the metadata has
    // not gone past the head, so the compressed world is never touched and no world is built to ask. The bug
    // this catches is a metadata read that gets the tick by restoring the world, which would make listing
    // twenty saves cost twenty loads.
    [Test]
    public void ReadMetadata_OfASaveOnDisk_GivesEveryPartOfTheHeadAndReadsNothingOfTheWorld()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var stores = SavedStoreVersion.AllOf(world);
        var folder = Directory.CreateTempSubdirectory("economicon-save-reader-tests-");
        try
        {
            var path = Path.Combine(folder.FullName, "save.esav");
            File.WriteAllBytes(path, Saves.BytesOf(WorldSnapshot.Of(world), stores, Saves.SessionOfThreeSlots()));

            using var file = File.OpenRead(path);
            var metadata = SaveReader.ReadMetadata(file, Saves.Limits);

            Assert.Multiple(() =>
            {
                Assert.That(metadata.FormatVersion, Is.EqualTo(SaveWriter.Format));
                Assert.That(metadata.SimulationVersion, Is.EqualTo(EngineInfo.SimulationVersion));
                Assert.That(metadata.Tick, Is.EqualTo(world.Tick));
                Assert.That(metadata.ContentFingerprint.Length, Is.Zero, "no content packs until M3");
                Assert.That(metadata.PackCount, Is.Zero, "no content packs until M3");
                Assert.That(metadata.Modules, Is.EqualTo(Saves.Modules));
                Assert.That(metadata.Stores, Is.EqualTo(stores));
                Assert.That(
                    file.Position,
                    Is.EqualTo(Saves.HeadBytesOfSuchASave),
                    "the read stopped where the world's bytes begin");
                Assert.That(file.Length, Is.GreaterThan(file.Position * 2), "the world's bytes are most of it");
            });
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    // A world loaded from a save is the world that was saved: the same state hash and the same hash store for
    // store, taken right after the load and before the loaded world runs a tick of its own. The stores are
    // paired with the save's by the names its ID table carries, so the per-store check is what catches a load
    // that reads a store's bytes into another store of the same shape (work/m2-saves, T4).
    [Test]
    public void Load_IntoAFreshlyBuiltWorldOfTheSameModules_GivesTheSavedWorldsStateHash()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        Post(world, tick: Saves.FewTicks + 2, slot: 1, sequence: 9, row: 1, amount: 50);
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), Saves.SessionOfThreeSlots()));
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());

        var load = SaveReader.Load(saved, loaded, Saves.Limits);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Tick, Is.EqualTo(world.Tick));
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(world.FinalStateHash()));
            Assert.That(
                WorldLook.HashesOfTheStores(loaded),
                Is.EqualTo(WorldLook.HashesOfTheStores(world)),
                "every store is left at the hash it was saved under");
            Assert.That(WorldLook.Queued(loaded), Is.EqualTo(WorldLook.Queued(world)));
            Assert.That(load.Metadata.Tick, Is.EqualTo(world.Tick));
            Assert.That(Saves.SequencesOf(load.Session!), Is.EqualTo(Saves.NextSequencePerSlot));
            Assert.That(load.Session!.Turn.ToArray(), Is.EqualTo(Saves.Turn));
        });
    }

    // A world the player has already run ticks in takes a save of an earlier tick and carries on from it, as
    // loading from the main menu of a game already in play does. The bug this catches is a load that leaves
    // anything of the world it loaded into behind, which would show up as a different hash trail from the
    // saved run's (work/m2-snapshots, the follow-up no committed test covered).
    [Test]
    public void Load_IntoAWorldThatHasAlreadyRunTicks_RestoresTheSavedStateAndCarriesOnFromIt()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null));
        var trailOfTheSavedRun = TrailOf(world, Saves.FewTicks);
        using var loading = new SnapshotHost();
        var loaded = Saves.Advanced(loading.Build(new TradeModule()), Saves.FewTicks * 3);

        SaveReader.Load(saved, loaded, Saves.Limits);

        Assert.Multiple(() =>
        {
            Assert.That(loaded.Tick, Is.EqualTo(Saves.FewTicks), "the world is back at the saved tick");
            Assert.That(TrailOf(loaded, Saves.FewTicks), Is.EqualTo(trailOfTheSavedRun));
        });
    }

    // A save of a world of other stores cannot be restored, and saying so is all it does: the world it was
    // loaded into is at the tick and the state it was at before, because nothing was written into it.
    [Test]
    public void Load_OfASaveOfOtherStores_RefusesNamingTheStoreAndLeavesTheWorldAsItWas()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null));
        using var loading = new SnapshotHost();
        var other = Saves.Advanced(loading.Build(new TradeModule(), new ExtraStoreModule()), Saves.FewTicks);
        var hashBefore = other.FinalStateHash();

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.Load(saved, other, Saves.Limits));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain(ExtraStoreModule.StockId.ToString()));
            Assert.That(other.Tick, Is.EqualTo(Saves.FewTicks), "the world was left at its own tick");
            Assert.That(WorldLook.StateHashOf(other), Is.EqualTo(hashBefore));
        });
    }

    // The head names the tick so that a browser needs no more than the head, and the world carries it too, so
    // a reader checks the two agree rather than trusting the cheaper one. The bug this catches is a save
    // whose head was edited to show a tick the world is not at, which a save browser would then list wrongly.
    [Test]
    public void Load_OfASaveWhoseHeadAndWorldDisagreeOnTheTick_RefusesNamingBothTicks()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var bytes = Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null);
        BinaryPrimitives.WriteInt64LittleEndian(bytes.AsSpan(TickAt), AnotherTick);
        using var saved = new MemoryStream(bytes);
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new TradeModule());

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.Load(saved, loaded, Saves.Limits));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain("77").And.Contain("4"));
            Assert.That(loaded.Tick, Is.Zero, "nothing was restored into the world");
        });
    }

    /// <summary>The state hash of each of the next <paramref name="ticks"/> ticks of a world.</summary>
    private static ulong[] TrailOf(World world, int ticks)
    {
        var trail = new ulong[ticks];
        for (var at = 0; at < ticks; at++)
        {
            world.Advance();
            trail[at] = WorldLook.StateHashOf(world);
        }

        return trail;
    }

    private static void Post(World world, long tick, int slot, long sequence, int row, long amount) =>
        world.Submit(TradeModule.PostId, slot, tick, sequence, new Posting(row, amount), Posting.Write);
}
