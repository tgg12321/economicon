// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Persistence;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// A save of the stand-in mod's stockroom outliving an update of the mod (testmods/TestMod,
/// StockroomModule): the save is written of a world whose mod registers its store at the first version, and
/// loads into a world whose mod registers it at the second, through the migration the mod itself registered.
/// Everything here goes through the public API of Economicon.Core, Economicon.Sim and Economicon.Persistence
/// alone, which is all a mod and its host have.
/// </summary>
public class StockroomSaveTests
{
    /// <summary>Ticks enough for three of the mod's deliveries, the last in the tick before the save.</summary>
    private const int Ticks = 7;

    /// <summary>What the mod's deliveries leave on its shelves in that many ticks.</summary>
    private static readonly long[] CratesAfterThreeDeliveries = [3, 6, 9, 12];

    /// <summary>
    /// The second version's column as the mod's own step works it out of a save that has no such column:
    /// what a shelf holds is all it is known to have taken in.
    /// </summary>
    private static readonly long[] TakenInAfterTheMigration = CratesAfterThreeDeliveries;

    // The item goal.md calls "a mod gives its store a version and registers its own migrations through the
    // same public call the engine uses": the engine knows nothing of the mod's stockroom or of what its
    // second version holds, so the only way the loaded world can hold the migrated column is by running the
    // step the mod registered. The bug this catches is a load that writes a save's bytes into a store of
    // another shape, or one that reaches a mod's migration only through an engine-side registration.
    [Test]
    public void Load_OfASaveOfTheModsStockroomAVersionBehind_RunsTheModsOwnMigration()
    {
        using var wroteWith = new MetricSampler(capacity: 1);
        var atTheFirstVersion = new StockroomModule();
        var saved = WorldOf(wroteWith, atTheFirstVersion);
        Advance(saved, Ticks);
        var bytes = SaveOf(saved, atTheFirstVersion);
        using var loadsWith = new MetricSampler(capacity: 1);
        var into = WorldOf(
            loadsWith, new StockroomModule { StoreVersion = StockroomModule.SecondVersion });
        using var from = new MemoryStream(bytes, writable: false);

        var loaded = SaveReader.Load(from, into, new SaveReadLimits());

        var stock = (TableStore)into.GetStore(StockroomModule.Stock);
        Assert.Multiple(() =>
        {
            Assert.That(
                stock.Read<long>(StockroomModule.CratesColumn).ToArray(),
                Is.EqualTo(CratesAfterThreeDeliveries),
                "the crates the save was written with are carried over by the mod's step");
            Assert.That(
                stock.Read<long>(StockroomModule.TakenInColumn).ToArray(),
                Is.EqualTo(TakenInAfterTheMigration),
                "the column the second version adds holds what the mod's step defines");
            Assert.That(
                loaded.Metadata.Stores,
                Does.Contain(new SavedStoreVersion(StockroomModule.Stock, StockroomModule.FirstVersion)),
                "the head says the version the mod's store was saved at");
            Assert.That(into.Tick, Is.EqualTo(Ticks), "the loaded world stands where the save was taken");
        });
    }

    // A world the mod brought up carries on from the save: the mod's own system keeps both columns of the
    // version it is now at, over the values the migration put there. The bug this catches is a migration
    // whose table the world keeps instead of its own store, which would leave the system writing a store
    // nothing reads.
    [Test]
    public void Advance_OfAWorldLoadedFromASaveAVersionBehind_DeliversIntoTheMigratedStore()
    {
        using var wroteWith = new MetricSampler(capacity: 1);
        var atTheFirstVersion = new StockroomModule();
        var saved = WorldOf(wroteWith, atTheFirstVersion);
        Advance(saved, Ticks);
        using var loadsWith = new MetricSampler(capacity: 1);
        var into = WorldOf(
            loadsWith, new StockroomModule { StoreVersion = StockroomModule.SecondVersion });
        using var from = new MemoryStream(SaveOf(saved, atTheFirstVersion), writable: false);
        SaveReader.Load(from, into, new SaveReadLimits());

        // Tick 7 and 8 bring nothing; tick 9 is the next delivery.
        Advance(into, ticks: 3);

        var stock = (TableStore)into.GetStore(StockroomModule.Stock);
        Assert.Multiple(() =>
        {
            Assert.That(
                stock.Read<long>(StockroomModule.CratesColumn).ToArray(),
                Is.EqualTo(CratesAfterThreeDeliveries.Select((crates, shelf) => crates + shelf + 1)));
            Assert.That(
                stock.Read<long>(StockroomModule.TakenInColumn).ToArray(),
                Is.EqualTo(TakenInAfterTheMigration.Select((takenIn, shelf) => takenIn + shelf + 1)));
        });
    }

    // A save says which modules made it, and a program that has not got one of them cannot load it: the mod's
    // store and the system that fills it do not exist in a world built without the mod. The refusal names the
    // mod and the version the save was made with, which is what a player has to put back. The bug this
    // catches is a load that reads a save's stores into whatever stores the world happens to have, which
    // would leave a world the mod never built holding the mod's bytes.
    [Test]
    public void Load_OfASaveOfTheModsWorldIntoAWorldOfAProgramWithoutTheMod_RefusesNamingTheModAndItsVersion()
    {
        using var wroteWith = new MetricSampler(capacity: 1);
        var mod = new StockroomModule();
        var saved = WorldOf(wroteWith, mod);
        Advance(saved, Ticks);
        var bytes = SaveOf(saved, mod);

        // A catalog of the engine's load alone: the program the save is carried to has no module of the mod,
        // as a player who removed the mod would have none.
        var withoutTheMod = new ModuleCatalog(() => new DiagModule());
        using var loadsWith = new MetricSampler(capacity: 1);
        var into = WorldOf(loadsWith, withoutTheMod.MadeWithWhatTheyDependOn(withoutTheMod.Ids));
        using var from = new MemoryStream(bytes, writable: false);

        var refusal = Assert.Throws<ByteFormatException>(
            () => SaveReader.Load(from, into, new SaveReadLimits()));

        Assert.Multiple(() =>
        {
            Assert.That(
                refusal.Message,
                Does.Contain(mod.Id.ToString()).And.Contain(mod.Version.ToString()),
                "the mod the save was made with is named with the version it was made at");
            Assert.That(into.Tick, Is.Zero, "nothing was restored into the world");
        });
    }

    // A save of the mod's world as its host writes one: the snapshot of the world, the mod as the head names
    // it, and every store at the version its module declared.
    private static byte[] SaveOf(World world, StockroomModule mod)
    {
        using var written = new MemoryStream();
        SaveWriter.Write(
            written,
            new SaveContents
            {
                Snapshot = WorldSnapshot.Of(world),
                Modules = [new SavedModule(mod.Id, mod.Version)],
                Stores = SavedStoreVersion.AllOf(world),
            });
        return written.ToArray();
    }

    private static void Advance(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }

    // A world of the mod's module alone, built the way any host builds one and checking store access as
    // every world does unless its host says not to (StockroomTests, which builds the same world).
    private static World WorldOf(MetricSampler metrics, StockroomModule stockroom) =>
        WorldOf(metrics, [stockroom]);

    private static World WorldOf(MetricSampler metrics, IReadOnlyList<IModule> modules)
    {
        var time = TimeProvider.System;
        return new WorldBuilder(modules)
        {
            Seed = new WorldSeed(7),
            Time = time,
            Log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information),
            Metrics = metrics,
            Profiler = new Profiler(time, capacity: 64),

            // No system of this world splits its work: a scheduler of the calling thread alone makes no
            // thread, so nothing is left to dispose.
            Jobs = new JobScheduler(threadCount: 1),
            ChunkSize = 1,
            MaximumLiveEntityIds = 1,
            TimedTickCapacity = 8,
        }.Build();
    }
}
