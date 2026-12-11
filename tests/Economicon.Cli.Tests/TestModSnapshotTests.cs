// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.IO.Hashing;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A snapshot of a world of the stand-in mod's modules (testmods/TestMod): the mod registers its table
/// stores, its grid store, its component and its tunable through the public API of Economicon.Core and
/// Economicon.Sim alone, and a snapshot keeps all of them with no registration beyond those stores
/// themselves (work/m2-snapshots/goal.md, "A mod can use it"). Nothing of the engine's knows what the mod's
/// stores are, so what these tests show of the mod's world is what a snapshot gives any mod's.
/// </summary>
public class TestModSnapshotTests
{
    /// <summary>The tick the snapshot is taken at, and the tick both runs end at, as goal.md words it.</summary>
    private const int SavedAt = 300;
    private const int RunTo = 600;

    /// <summary>Ticks enough for the mod's own systems to have left every one of its stores written.</summary>
    private const int FewTicks = 4;

    /// <summary>A lane of the mod's desk no command of its own system fills, so a test's dispatch is its own.</summary>
    private const int Lane = 2;

    private const long Crates = 3;

    /// <summary>
    /// The chunk a snapshot of the mod's world is written in, and the most uncompressed bytes a read of one
    /// may take: the mod's whole world is a few thousand bytes, so a chunk this size writes it in several
    /// and the bound is far above it. The bounds a save of a game-sized world uses are the writer's
    /// (SnapshotChunks).
    /// </summary>
    private const int ChunkSizeBytes = 1024;
    private const int MostUncompressedBytes = 1 << 20;

    /// <summary>
    /// The mod's own stores in the order a world has them, beside the two the engine brings: three table
    /// stores, the grid store of its floor and the component of its orders.
    /// </summary>
    private static readonly string[] TheModsStoresAndTheEngines =
    [
        "engine:entity-ids",
        "engine:tunables",
        "testmod:desk",
        "testmod:floor",
        "testmod:order",
        "testmod:stock",
        "testmod:tally",
    ];

    /// <summary>
    /// The item goal.md calls "its stores' snapshot bytes hash to their trail hashes": every store the mod
    /// brought is in the snapshot, and the bytes the snapshot holds for it are the bytes the world hashed
    /// into its trail. The bug this catches is a snapshot that keeps only the stores the engine itself knows
    /// about, or one that copies a mod's store any other way than through its own byte form.
    /// </summary>
    [Test]
    public void GetStore_OfASnapshotOfTheModsWorld_HoldsTheModsOwnStoresBytesThatHashToTheirTrailHashes()
    {
        using var run = new ModWorld();
        run.Advance(FewTicks);

        var snapshot = WorldSnapshot.Of(run.World);

        var hashed = new (string Store, ulong Hash)[snapshot.StoreCount];
        for (var at = 0; at < hashed.Length; at++)
        {
            var store = snapshot.GetStore(at);
            hashed[at] = (store.Id.ToString(), XxHash3.HashToUInt64(store.Bytes));
        }

        Assert.Multiple(() =>
        {
            Assert.That(hashed.Select(entry => entry.Store), Is.EqualTo(TheModsStoresAndTheEngines));
            Assert.That(hashed, Is.EqualTo(TrailOfTheLatestHashTick(run.World)));
        });
    }

    /// <summary>
    /// A restored world's grid store of the mod's holds the cells the mod's own heating had left, cell for
    /// cell, read against what the mod computes for that many ticks with no world in sight. The hash checks
    /// above compare two worlds of the same code, which a byte order wrong in the same way on both sides
    /// would pass; this names the values, so the bug it catches is a restore that puts a mod's bytes back in
    /// the wrong order or the wrong store.
    /// </summary>
    [Test]
    public void RestoreInto_OfTheModsWorld_GivesBackEveryCellOfTheModsGridStore()
    {
        using var saved = new ModWorld();
        saved.Advance(FewTicks);
        var snapshot = WorldSnapshot.Of(saved.World);
        using var loading = new ModWorld();

        snapshot.RestoreInto(loading.World);

        var floor = (TableStore)loading.World.GetStore(FloorModule.Floor);
        Assert.That(
            floor.Read<long>(FloorModule.WarmthColumn).ToArray(),
            Is.EqualTo(FloorModule.WarmthAfter(FewTicks)));
    }

    /// <summary>
    /// The item goal.md calls "a TestMod command queued for a later tick survives the snapshot and applies
    /// after the restore": the mod's dispatch, submitted for a tick the saved world had not reached, is in
    /// the snapshot and lands on the restored world's desk in that tick without the host submitting it
    /// again. The bug this catches is a restore that drops the queued commands of a type only a mod knows.
    /// </summary>
    [Test]
    public void RestoreInto_OfASnapshotHoldingTheModsQueuedCommand_AppliesItAtItsOwnTick()
    {
        using var saved = new ModWorld();
        saved.Advance(FewTicks);
        saved.Dispatch(tick: FewTicks + 1, Lane, Crates);
        var snapshot = WorldSnapshot.Of(saved.World);
        using var loading = new ModWorld();

        snapshot.RestoreInto(loading.World);
        loading.Advance(1);
        var beforeItsTick = loading.Dispatched(Lane);
        loading.Advance(1);

        Assert.Multiple(() =>
        {
            Assert.That(snapshot.QueuedCommandCount, Is.EqualTo(1), "queued at the snapshot");
            Assert.That(beforeItsTick, Is.Zero, "the tick before the command's own");
            Assert.That(loading.Dispatched(Lane), Is.EqualTo(Crates));
        });
    }

    /// <summary>
    /// The item goal.md calls "its tunable comes back as it was": the mod's own tunable, set to a value that
    /// is not its default, is in the snapshot and reads back with the range and the value the mod's world
    /// had. The bug this catches is a restored world whose tunables fall back to the defaults the modules
    /// declared.
    /// </summary>
    [Test]
    public void RestoreInto_OfASnapshotOfTheModsWorld_GivesBackTheModsTunableAsItWasSet()
    {
        using var saved = new ModWorld();
        saved.SetCratesATick(tick: 0, DispatchModule.MostCratesATick);
        saved.Advance(FewTicks);
        var snapshot = WorldSnapshot.Of(saved.World);
        using var loading = new ModWorld();

        snapshot.RestoreInto(loading.World);

        Assert.That(TunablesOf(loading.World), Is.EqualTo(new[]
        {
            new TunableSetting(
                DispatchModule.CratesATick,
                TunableValueType.Whole,
                DispatchModule.FewestCratesATick,
                DispatchModule.MostCratesATick,
                DispatchModule.MostCratesATick),
        }));
    }

    /// <summary>
    /// The item goal.md calls "the continuation check of Restore and carrying on holds" for a mod's world:
    /// restored mid-run and advanced to the same tick, the loaded world gives the same hash trail for every
    /// tick after the snapshot as the run the snapshot came from, whatever the worker threads on either
    /// side. The mod's orders spawn and remove entities every tick, reusing the IDs the world hands back,
    /// so this also shows a mod's entities and the ID allocator's own state carry across the save. Taken at
    /// tick 300 and run to 600, which is goal.md's own span: the mod's world is a few hundred rows and six
    /// entities, so six hundred ticks of it twice over is tens of milliseconds and the span belongs in the
    /// fast tier (tests/Economicon.Persistence.Tests/RestoredWorldContinuationTests keeps the same span of
    /// the engine's hundred-thousand entity world in the slow tier, where it costs seconds).
    /// </summary>
    [TestCase(1, 1)]
    [TestCase(8, 8)]
    [TestCase(1, 8)]
    [TestCase(8, 1)]
    public void Advance_AfterARestoreOfTheModsWorldAtTick300_GivesTheSameHashTrailAsTheUninterruptedRunTo600(
        int threadsWhenSaved, int threadsWhenLoaded)
    {
        using var saving = new ModWorld(threadsWhenSaved, RunTo + 1);
        saving.AdvanceTo(SavedAt);
        var snapshot = WorldSnapshot.Of(saving.World);
        saving.AdvanceTo(RunTo);
        using var loading = new ModWorld(threadsWhenLoaded, RunTo + 1);

        snapshot.RestoreInto(loading.World);
        loading.AdvanceTo(RunTo);

        Assert.Multiple(() =>
        {
            Assert.That(TrailFrom(loading.World, SavedAt), Is.EqualTo(TrailFrom(saving.World, SavedAt)));
            Assert.That(loading.World.FinalStateHash(), Is.EqualTo(saving.World.FinalStateHash()));
        });
    }

    /// <summary>
    /// The whole way a host saves and loads, for a mod's world: the snapshot written as compressed chunks,
    /// read back from those bytes alone and restored, leaves a world the mod's own systems carry on from as
    /// the saved run did. The checks above restore from the copy in memory; the bug this catches is a mod's
    /// store that survives that copy but not the chunked form a save is written as.
    /// </summary>
    [Test]
    public void ReadFrom_OfTheModsWorldWrittenAsChunks_RestoresAWorldThatCarriesOnAsTheSavedRunDid()
    {
        using var saving = new ModWorld(hashTickCapacity: RunTo + 1);
        saving.AdvanceTo(SavedAt);
        using var written = new MemoryStream();
        WorldSnapshot.Of(saving.World).WriteTo(written, ChunkSizeBytes);
        saving.AdvanceTo(RunTo);
        using var loading = new ModWorld(hashTickCapacity: RunTo + 1);
        using var readingBack = new MemoryStream(written.ToArray(), writable: false);

        var saved = SavedWorld.ReadFrom(readingBack, ChunkSizeBytes, MostUncompressedBytes);
        saved.RestoreInto(loading.World);
        loading.AdvanceTo(RunTo);

        Assert.Multiple(() =>
        {
            Assert.That(saved.Summary().Tick, Is.EqualTo(SavedAt));
            Assert.That(StoreIdsOf(saved.Summary()), Is.EqualTo(TheModsStoresAndTheEngines));
            Assert.That(TrailFrom(loading.World, SavedAt), Is.EqualTo(TrailFrom(saving.World, SavedAt)));
            Assert.That(loading.World.FinalStateHash(), Is.EqualTo(saving.World.FinalStateHash()));
        });
    }

    /// <summary>
    /// The item goal.md calls "restoring into a world without TestMod is refused naming TestMod's missing
    /// store": a world of the game's own pack with no mod loaded beside it cannot take a snapshot of the
    /// mod's world, and is told which store it has not rather than being left half restored. The bug this
    /// catches is a restore that writes the stores both worlds share and leaves the rest, so a world without
    /// the mod would carry on from a state that is partly another world's.
    /// </summary>
    [Test]
    public void RestoreInto_AWorldBuiltWithoutTheMod_IsRefusedNamingTheModsMissingStore()
    {
        using var saved = new ModWorld();
        saved.Advance(FewTicks);
        var snapshot = WorldSnapshot.Of(saved.World);
        using var withoutTheMod = new ModWorld(withTheMod: false);

        var failure = Assert.Throws<ByteFormatException>(() => snapshot.RestoreInto(withoutTheMod.World));

        Assert.That(
            failure!.Message,
            Does.Contain("'" + DispatchModule.Desk + "'").And.Contain("this world has not"));
    }

    private static string[] StoreIdsOf(SnapshotSummary summary)
    {
        var ids = new string[summary.StoreCount];
        for (var at = 0; at < ids.Length; at++)
        {
            ids[at] = summary.StoreIdAt(at).ToString();
        }

        return ids;
    }

    private static TunableSetting[] TunablesOf(World world)
    {
        var listed = new TunableSetting[world.TunableCount];
        for (var at = 0; at < listed.Length; at++)
        {
            listed[at] = world.GetTunable(at);
        }

        return listed;
    }

    private static (string Store, ulong Hash)[] TrailOfTheLatestHashTick(World world)
    {
        var trail = world.HashTrail;
        var latest = trail[trail.Count - 1].Tick;
        var entries = new List<(string, ulong)>();
        for (var at = 0; at < trail.Count; at++)
        {
            if (trail[at].Tick == latest)
            {
                entries.Add((trail[at].Store.ToString(), trail[at].Hash));
            }
        }

        return [.. entries];
    }

    // Every store's hash at every hash tick from the given tick on, in the trail's own order.
    private static string[] TrailFrom(World world, long tick)
    {
        var entries = new List<string>();
        for (var at = 0; at < world.HashTrail.Count; at++)
        {
            var entry = world.HashTrail[at];
            if (entry.Tick >= tick)
            {
                entries.Add(string.Create(
                    CultureInfo.InvariantCulture, $"tick {entry.Tick} {entry.Store} {entry.Hash:X16}"));
            }
        }

        return [.. entries];
    }
}
