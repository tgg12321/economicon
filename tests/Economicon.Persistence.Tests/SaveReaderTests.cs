// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Globalization;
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

    /// <summary>
    /// The modules a save of another build's world names: the one module these tests build worlds of, and two
    /// no build of them has, so a refusal that names only the first missing module fails.
    /// </summary>
    private static readonly SavedModule[] ModulesOfAnotherBuild =
    [
        new(new NamespacedId("a:trade"), new ModuleVersion(1, 0, 0)),
        new(new NamespacedId("c:weather"), new ModuleVersion(2, 3, 4)),
        new(new NamespacedId("d:roads"), new ModuleVersion(1, 5, 0)),
    ];

    /// <summary>The one module these tests build worlds of, at a version no build of them is at.</summary>
    private static readonly SavedModule[] TheModuleAtAnotherVersion =
    [
        new(new NamespacedId("a:trade"), new ModuleVersion(2, 1, 0)),
    ];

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
                Assert.That(metadata.FormatVersion, Is.EqualTo(SaveFormat.VersionBeforeCode));
                Assert.That(metadata.SimulationVersion, Is.EqualTo(EngineInfo.SimulationVersion));
                Assert.That(metadata.Tick, Is.EqualTo(world.Tick));
                Assert.That(metadata.Content, Is.Null, "this save names no content");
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
        var extra = new ExtraStoreModule();

        // The save names both modules, so it is the stores it holds, and not the modules it was made with,
        // that this world disagrees with.
        var modules = new[] { Saves.Modules[0], new SavedModule(extra.Id, extra.Version) };
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), modules, SavedStoreVersion.AllOf(world), session: null));
        using var loading = new SnapshotHost();
        var other = Saves.Advanced(loading.Build(new TradeModule(), extra), Saves.FewTicks);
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

    // A save says which modules built its world, because the snapshot's bytes mean nothing without them: a
    // world missing a module has not got the stores that module registered, nor the systems that run them. A
    // player who moved a save to a build without two of its mods is told about both at once rather than
    // adding one back and being refused again, and the world he was playing is left as it was.
    [Test]
    public void Load_OfASaveNeedingModulesThisWorldHasNot_RefusesNamingEveryOneOfThemWithItsVersion()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var saved = new MemoryStream(Saves.BytesOf(
            WorldSnapshot.Of(world), ModulesOfAnotherBuild, SavedStoreVersion.AllOf(world), session: null));
        using var loading = new SnapshotHost();
        var loaded = Saves.Advanced(loading.Build(new TradeModule()), Saves.FewTicks);
        var hashBefore = loaded.FinalStateHash();

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.Load(saved, loaded, Saves.Limits));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain("c:weather").And.Contain("2.3.4"));
            Assert.That(refusal.Message, Does.Contain("d:roads").And.Contain("1.5.0"));
            Assert.That(loaded.Tick, Is.EqualTo(Saves.FewTicks), "the world was left at its own tick");
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(hashBefore));
        });
    }

    // A module at another version than the save was made with is as much use as no module at all: its stores
    // may hold other fields and its systems may read them differently, and nothing in the save says which.
    // Both versions are named, so a player knows which one to go back to.
    [Test]
    public void Load_OfASaveNeedingAModuleThisWorldHasAtAnotherVersion_RefusesNamingBothVersions()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var saved = new MemoryStream(Saves.BytesOf(
            WorldSnapshot.Of(world), TheModuleAtAnotherVersion, SavedStoreVersion.AllOf(world), session: null));
        using var loading = new SnapshotHost();
        var loaded = Saves.Advanced(loading.Build(new TradeModule()), Saves.FewTicks);
        var hashBefore = loaded.FinalStateHash();

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.Load(saved, loaded, Saves.Limits));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain("a:trade").And.Contain("2.1.0").And.Contain("1.0.0"));
            Assert.That(loaded.Tick, Is.EqualTo(Saves.FewTicks), "the world was left at its own tick");
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(hashBefore));
        });
    }

    // The other way round: the world has a module the save was not made with, so the save holds nothing for
    // the stores that module registered. Loading it anyway would leave those stores at whatever the world had
    // run into them, which is a world no run ever had. (Loading an older save after a mod is added is M3's.)
    [Test]
    public void Load_IntoAWorldOfAModuleTheSaveWasNotMadeWith_RefusesNamingThatModuleAndItsVersion()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        using var saved = new MemoryStream(
            Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null));
        using var loading = new SnapshotHost();
        var extra = new ExtraStoreModule();
        var loaded = Saves.Advanced(loading.Build(new TradeModule(), extra), Saves.FewTicks);
        var hashBefore = loaded.FinalStateHash();

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.Load(saved, loaded, Saves.Limits));

        Assert.Multiple(() =>
        {
            Assert.That(refusal.Message, Does.Contain(extra.Id.ToString()).And.Contain("1.0.0"));
            Assert.That(loaded.Tick, Is.EqualTo(Saves.FewTicks), "the world was left at its own tick");
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(hashBefore));
        });
    }

    // A save written by a later build of the engine is read by no part of this one: the layout version is the
    // first thing in the file for exactly this reason. Both versions are named so a player knows which build
    // of the game to open the save with, and the world he was playing is left as it was.
    [Test]
    public void Load_OfASaveOfALaterFormatVersion_RefusesNamingBothVersionsAndLeavesTheWorldAsItWas()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var bytes = Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null);
        bytes[SaveFormat.Magic.Length] = SaveWriter.Format + 1;
        using var saved = new MemoryStream(bytes);
        using var loading = new SnapshotHost();
        var loaded = Saves.Advanced(loading.Build(new TradeModule()), Saves.FewTicks);
        var hashBefore = loaded.FinalStateHash();

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.Load(saved, loaded, Saves.Limits));

        Assert.Multiple(() =>
        {
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"version {SaveWriter.Format + 1}"))
                    .And.Contain(string.Create(CultureInfo.InvariantCulture, $"version {SaveWriter.Format}")));
            Assert.That(loaded.Tick, Is.EqualTo(Saves.FewTicks), "the world was left at its own tick");
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(hashBefore));
        });
    }

    // What docs/guide/updating-the-engine.md promises a game author whose engine update raised the
    // simulation version: the load refuses the save, names both numbers so he knows which build still reads
    // it, and leaves the world he was playing untouched. Browsing such a save is refused the same way, one
    // test down; this one is the load, which is where a store could have been written before the refusal.
    [Test]
    public void Load_OfASaveOfAnotherSimulationVersion_RefusesNamingBothVersionsAndWritesNoStore()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var bytes = Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null);
        var anotherVersion = (uint)EngineInfo.SimulationVersion + 1;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4 + sizeof(byte)), anotherVersion);
        using var saved = new MemoryStream(bytes);
        using var loading = new SnapshotHost();
        var loaded = Saves.Advanced(loading.Build(new TradeModule()), Saves.FewTicks);
        var hashBefore = loaded.FinalStateHash();

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.Load(saved, loaded, Saves.Limits))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("simulation version"));
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"simulation version {anotherVersion}"))
                    .And.Contain(string.Create(CultureInfo.InvariantCulture, $"version {EngineInfo.SimulationVersion}")));
            Assert.That(loaded.Tick, Is.EqualTo(Saves.FewTicks), "the world was left at its own tick");
            Assert.That(WorldLook.StateHashOf(loaded), Is.EqualTo(hashBefore));
        });
    }

    // A layout this build reads can still carry another engine's behaviour: refuse that at the head so
    // both a save browser and a load judge the simulation version before touching the world.
    [Test]
    public void ReadMetadata_OfASaveOfAnotherSimulationVersion_RefusesNamingBothVersions()
    {
        using var host = new SnapshotHost();
        var world = Saves.Advanced(host, Saves.FewTicks);
        var bytes = Saves.BytesOf(WorldSnapshot.Of(world), SavedStoreVersion.AllOf(world), session: null);
        var anotherVersion = (uint)EngineInfo.SimulationVersion + 1;
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4 + sizeof(byte)), anotherVersion);
        using var saved = new MemoryStream(bytes);

        var refusal = Assert.Throws<ByteFormatException>(() => SaveReader.ReadMetadata(saved, Saves.Limits))!;

        Assert.Multiple(() =>
        {
            Assert.That(refusal.What, Is.EqualTo("simulation version"));
            Assert.That(refusal.Offset, Is.EqualTo(4 + sizeof(byte)));
            Assert.That(
                refusal.Message,
                Does.Contain(string.Create(CultureInfo.InvariantCulture, $"simulation version {anotherVersion}"))
                    .And.Contain(string.Create(CultureInfo.InvariantCulture, $"version {EngineInfo.SimulationVersion}")));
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
