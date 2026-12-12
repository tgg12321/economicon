// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// How often a world hashes each of its stores between the checkpoints its trail records (design section 6):
/// every store at every tick in a run that hashes everything, every so many ticks otherwise, and at its own
/// interval for a store a module registered one for. What two runs are compared by is the trail, which holds
/// every store's hash at every checkpoint whatever these say; what these decide is how fresh a store's hash is
/// at the ticks in between, and how much a tick spends on stores that rarely change.
/// </summary>
[NonParallelizable]
public class WorldStoreHashesTests
{
    private const string Ledger = "a:ledger";
    private const string Vault = "a:vault";
    private const string Grid = "a:grid";

    // Far enough apart that tick 0 is the only checkpoint these tests reach, so what they watch is the
    // hashing between checkpoints and nothing else.
    private const int CheckpointsFarApart = 100;

    private const int Ticks = 9;

    // The grid is written at every tick, not at one tick of its own.
    private const long EveryTick = -1;

    [Test]
    public void Advance_OfARunThatHashesEveryStoreEveryTick_HashesAStoreAtEveryTickThoughTheCheckpointsAreFarApart()
    {
        using var host = new WorldHost(checkpointInterval: CheckpointsFarApart);
        var world = host.Build([Bank()]);

        Trail.AdvanceTicks(world, Ticks);

        Assert.That(HashCountOf(world, Ledger), Is.EqualTo(Ticks));
        Assert.That(HashCountOf(world, Grid), Is.EqualTo(Ticks));
    }

    [Test]
    public void Advance_WithAStoreNoSystemWritesWhileTheOthersAreWritten_HashesItOnceAndNoMore()
    {
        using var host = new WorldHost(checkpointInterval: CheckpointsFarApart);
        var world = host.Build([Bank()]);

        Trail.AdvanceTicks(world, Ticks);

        Assert.That(HashCountOf(world, Vault), Is.EqualTo(1));
        Assert.That(HashCountOf(world, Ledger), Is.EqualTo(Ticks));
    }

    [Test]
    public void Advance_OfARunWithAStoreHashIntervalOfThree_HashesAStoreEveryThirdTick()
    {
        using var host = ReleaseStyle(storeHashInterval: 3);
        var world = host.Build([Bank()]);

        Trail.AdvanceTicks(world, Ticks);

        // Ticks 0, 3 and 6 of the nine; the writes of the ticks in between are in the hash that follows them.
        Assert.That(HashCountOf(world, Ledger), Is.EqualTo(3));
    }

    [Test]
    public void Advance_OfAStoreRegisteredWithAnIntervalOfItsOwn_HashesItAtThatIntervalAndTheRestAtTheWorlds()
    {
        using var host = ReleaseStyle(storeHashInterval: 1);
        var world = host.Build([Bank(hashesEvery: [(Grid, 4)])]);

        Trail.AdvanceTicks(world, Ticks);

        Assert.That(HashCountOf(world, Grid), Is.EqualTo(3), "ticks 0, 4 and 8");
        Assert.That(HashCountOf(world, Ledger), Is.EqualTo(Ticks));
    }

    // A store's hash stands still between two of its own hash ticks: the write of tick 5 is in the hash the
    // grid takes at tick 8, the next tick its own interval of four falls on, and in none before it.
    [Test]
    public void Advance_OfAStoreWrittenBetweenTwoOfItsOwnHashes_CatchesTheWriteAtItsNextHash()
    {
        using var host = ReleaseStyle(storeHashInterval: 1);
        var world = host.Build([Bank(gridWrittenAt: 5, hashesEvery: [(Grid, 4)])]);
        var grid = world.GetStore(new NamespacedId(Grid));
        Trail.AdvanceTicks(world, 5);
        var beforeTheWrite = grid.Hash();

        // Ticks 5, 6 and 7: the write lands at tick 5 and no tick of the grid's own closes until tick 8.
        Trail.AdvanceTicks(world, 3);

        Assert.That(grid.WrittenSinceItsLastHash, Is.True, "the write of tick 5 is in no hash yet");
        Assert.That(HashCountOf(world, Grid), Is.EqualTo(2), "hashed at ticks 0 and 4, not since");

        world.Advance();

        Assert.That(HashCountOf(world, Grid), Is.EqualTo(3), "the write of tick 5 is hashed at tick 8");
        Assert.That(grid.Hash(), Is.Not.EqualTo(beforeTheWrite));
    }

    [Test]
    public void Advance_OfARunThatHashesEveryStoreEveryTick_HashesAStoreWithAnIntervalOfItsOwnEveryTickToo()
    {
        using var host = new WorldHost(checkpointInterval: CheckpointsFarApart);
        var world = host.Build([Bank(hashesEvery: [(Grid, 4)])]);

        Trail.AdvanceTicks(world, Ticks);

        Assert.That(HashCountOf(world, Grid), Is.EqualTo(Ticks));
    }

    [Test]
    public void Advance_OfARunThatHashesEveryStoreEveryTickAndOneThatDoesNot_RecordsTheSameHashesAtEveryCheckpoint()
    {
        const int Checkpoints = 4;
        using var everyTick = new WorldHost(checkpointInterval: Checkpoints);
        using var atIntervals = new WorldHost(
            checkpointInterval: Checkpoints, storeHashInterval: 3, hashesEveryStoreEveryTick: false);
        var hashingEveryTick = everyTick.Build([Bank(hashesEvery: [(Grid, 5)])]);
        var hashingAtIntervals = atIntervals.Build([Bank(hashesEvery: [(Grid, 5)])]);

        Trail.AdvanceInTurn(hashingEveryTick, hashingAtIntervals, ticks: 12);

        var recorded = Trail.EntriesOf(hashingEveryTick);
        Assert.That(recorded, Is.Not.Empty);
        Assert.That(Trail.FirstDifference(recorded, Trail.EntriesOf(hashingAtIntervals)), Is.EqualTo(-1));
    }

    [Test]
    public void Build_ByAHostThatNamedNoStoreHashing_GivesAWorldThatHashesEveryStoreEveryTick()
    {
        using var host = new WorldHost();

        var world = host.BuilderNamingNoHashSettings([]).Build();

        Assert.That(world.HashesEveryStoreEveryTick, Is.True);
        Assert.That(world.StoreHashInterval, Is.EqualTo(1));
    }

    [Test]
    public void Build_WithStoreHashingNamed_GivesAWorldThatSaysBoth()
    {
        using var host = ReleaseStyle(storeHashInterval: 7);

        var world = host.Build([]);

        Assert.That(world.HashesEveryStoreEveryTick, Is.False);
        Assert.That(world.StoreHashInterval, Is.EqualTo(7));
    }

    [TestCase(0)]
    [TestCase(-3)]
    public void Build_WithAStoreHashIntervalUnderOne_FailsNamingTheInterval(int interval)
    {
        using var host = new WorldHost(storeHashInterval: interval);

        var failed = Assert.Throws<WorldLoadException>(() => host.Build([]));

        Assert.That(failed!.Message, Does.Contain("hash").And.Contain($"not {interval}"));
    }

    [TestCase(0)]
    [TestCase(-3)]
    public void Build_WithAStoreAskedToBeHashedEveryFewerThanOneTicks_FailsNamingTheStore(int interval)
    {
        using var host = new WorldHost();

        var failed = Assert.Throws<WorldLoadException>(() => host.Build([Bank(hashesEvery: [(Grid, interval)])]));

        Assert.That(failed!.Message, Does.Contain(Grid).And.Contain($"every {interval} ticks"));
    }

    [Test]
    public void Build_WithAnIntervalAskedForAStoreNoModuleRegistered_FailsNamingTheStore()
    {
        using var host = new WorldHost();

        var failed = Assert.Throws<WorldLoadException>(() => host.Build([new StrayStoreModule()]));

        Assert.That(failed!.Message, Does.Contain(StrayStoreModule.Stray).And.Contain("no module registered"));
    }

    [Test]
    public void Build_WithTwoIntervalsAskedForOneStore_FailsNamingTheStore()
    {
        using var host = new WorldHost();

        var failed = Assert.Throws<WorldLoadException>(
            () => host.Build([Bank(hashesEvery: [(Grid, 4), (Grid, 8)])]));

        Assert.That(failed!.Message, Does.Contain(Grid).And.Contain("already"));
    }


    // The hashing between two checkpoints is on the tick path: the intervals are one array the world holds,
    // and a store whose interval falls on the tick answers with the hash it has when nothing wrote it.
    [Test]
    public void Advance_BetweenTwoCheckpoints_AllocatesNothing()
    {
        using var host = ReleaseStyle(storeHashInterval: 2);
        var world = host.Build([Bank(hashesEvery: [(Grid, 3)])]);

        var bytes = Allocation.Measure(warmUpRuns: 8, measuredRuns: 64, _ => world.Advance());

        Assert.That(bytes, Is.Zero);
    }

    private static WorldHost ReleaseStyle(int storeHashInterval) =>
        new(checkpointInterval: CheckpointsFarApart,
            storeHashInterval: storeHashInterval,
            hashesEveryStoreEveryTick: false);

    // The bank of these tests: a ledger its one system writes at every tick, a vault nothing writes, and a
    // grid written at every tick or at the one tick named, with the hash intervals the test asks for.
    private static StoresModule Bank(long gridWrittenAt = EveryTick, (string Store, int Ticks)[]? hashesEvery = null) =>
        new(
            "a:bank",
            [Ledger, Vault, Grid],
            made =>
            [
                StoresModule.System(
                    "a:posting",
                    tick =>
                    {
                        Post(made[0], tick);
                        if (gridWrittenAt is EveryTick || gridWrittenAt == tick)
                        {
                            Post(made[2], tick);
                        }
                    },
                    writes: [Ledger, Grid]),
            ],
            hashesEvery);

    private static void Post(TableStore store, long tick) => store.Write<long>(StoresModule.Column)[0] = tick + 1;

    private static long HashCountOf(World world, string store) => world.GetStore(new NamespacedId(store)).HashCount;

    // A module that asks for the hash interval of a store it never registered, which is the mistake a world
    // refuses at build.
    private sealed class StrayStoreModule : IModule
    {
        internal const string Stray = "a:stray";

        public NamespacedId Id => new("a:strays");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
            builder.HashEvery(new TableStore(new NamespacedId(Stray), rowCount: 1, typeof(long)), ticks: 4);
        }
    }
}
