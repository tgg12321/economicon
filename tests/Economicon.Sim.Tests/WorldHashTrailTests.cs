// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// When a hash tick closes, the world records every store's hash in its trail (design sections 4.4 and 6):
/// what two runs compare to see whether they hold the same world and, when they do not, the tick and the
/// store they first differ in.
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class WorldHashTrailTests
{
    private const string Coins = "a:coins";
    private const string Ledger = "a:ledger";
    private const string Vault = "a:vault";

    [TestCase(Ledger, Vault)]
    [TestCase(Vault, Ledger)]
    public void Advance_AtEveryTick_RecordsEveryStoresHashOldestTickFirstAndInStoreIdOrder(
        string registeredFirst, string registeredSecond)
    {
        using var host = new WorldHost();
        var world = host.Build([Bank([registeredFirst, registeredSecond])]);

        world.Advance();
        world.Advance();

        // The same entries whichever store the module registered first: the order is the stores' IDs'.
        Assert.That(Trail.EntriesOf(world), Is.EqualTo(new[]
        {
            new HashTrailEntry(0, Id(Ledger), HashOfATableWhoseFirstValueIs(1)),
            new HashTrailEntry(0, Id(Vault), HashOfATableWhoseFirstValueIs(0)),
            new HashTrailEntry(0, NoEntities.StoreId, NoEntities.Hash()),
            new HashTrailEntry(1, Id(Ledger), HashOfATableWhoseFirstValueIs(2)),
            new HashTrailEntry(1, Id(Vault), HashOfATableWhoseFirstValueIs(0)),
            new HashTrailEntry(1, NoEntities.StoreId, NoEntities.Hash()),
        }));
    }

    /// <summary>
    /// The equality every later check rests on: two worlds from the same seed, modules and inputs leave the
    /// same trail, whether one runs after the other or they take turns tick by tick. A world that shared
    /// anything with another, or whose hashes depended on what ran before it, would differ here.
    /// </summary>
    [Test]
    public void Advance_OfWorldsBuiltFromTheSameInputs_LeavesTheSameTrailRunOneAfterAnotherOrInTurn()
    {
        const int Ticks = 100;
        using var aloneHost = new WorldHost();
        using var afterHost = new WorldHost();
        using var firstHost = new WorldHost();
        using var secondHost = new WorldHost();
        var alone = aloneHost.Build([Bank([Ledger, Vault]), Mint()]);
        var after = afterHost.Build([Bank([Ledger, Vault]), Mint()]);
        var first = firstHost.Build([Bank([Ledger, Vault]), Mint()]);
        var second = secondHost.Build([Bank([Ledger, Vault]), Mint()]);

        Trail.AdvanceTicks(alone, Ticks);
        Trail.AdvanceTicks(after, Ticks);
        Trail.AdvanceInTurn(first, second, Ticks);

        var wanted = Trail.EntriesOf(alone);
        Assert.That(Trail.EntriesOf(after), Is.EqualTo(wanted));
        Assert.That(Trail.EntriesOf(first), Is.EqualTo(wanted));
        Assert.That(Trail.EntriesOf(second), Is.EqualTo(wanted));

        // A world that had recorded nothing would pass every comparison above: the modules' three stores
        // and the world's own store of its entity IDs, at every tick.
        Assert.That(wanted, Has.Length.EqualTo(Ticks * 4));
    }

    /// <summary>
    /// The trail has to be able to tell two worlds apart at all: the mint's coins are drawn from the world's
    /// seed, so another seed is another trail from the first tick on.
    /// </summary>
    [Test]
    public void Advance_OfAWorldBuiltFromAnotherSeed_LeavesAnotherTrailFromTheFirstTickOn()
    {
        using var host = new WorldHost(seed: 1);
        using var otherHost = new WorldHost(seed: 2);
        var world = host.Build([Mint()]);
        var other = otherHost.Build([Mint()]);

        world.Advance();
        other.Advance();

        Assert.That(world.HashTrail[0].Hash, Is.Not.EqualTo(other.HashTrail[0].Hash));
    }

    /// <summary>
    /// What a desync hunt needs from the trail: when one value of one store differs from one tick on, the
    /// first entry that differs is that tick's, and that store's, with every entry before it equal.
    /// </summary>
    [Test]
    public void Advance_WhenOneStoreGetsOneOtherValueAtOneTick_FirstDiffersInTheTrailAtThatTickOnThatStore()
    {
        const int Ticks = 10;
        const int TickOfTheOtherValue = 6;

        // The bank's three and the world's own store of its entity IDs.
        const int StoresOfTheWorld = 4;
        const int LedgerAmongTheStores = 1;
        using var host = new WorldHost();
        using var otherHost = new WorldHost();
        var world = host.Build([Bank([Coins, Ledger, Vault])]);
        var other = otherHost.Build([Bank([Coins, Ledger, Vault], post: static (ledger, tick) =>
        {
            PostTheTick(ledger, tick);
            if (tick == TickOfTheOtherValue)
            {
                ledger.Write<long>(StoresModule.Column)[StoresModule.Rows - 1] = 1;
            }
        })]);

        Trail.AdvanceTicks(world, Ticks);
        Trail.AdvanceTicks(other, Ticks);

        var firstDifference = Trail.FirstDifference(Trail.EntriesOf(world), Trail.EntriesOf(other));
        Assert.That(firstDifference, Is.EqualTo((TickOfTheOtherValue * StoresOfTheWorld) + LedgerAmongTheStores));
        Assert.That(other.HashTrail[firstDifference].Tick, Is.EqualTo(TickOfTheOtherValue));
        Assert.That(other.HashTrail[firstDifference].Store, Is.EqualTo(Id(Ledger)));
    }

    [Test]
    public void Advance_WithAStoreNoSystemWrites_RecordsItsOneHashAtEveryTickAndHashesItOnce()
    {
        const int Ticks = 10;
        using var host = new WorldHost();
        var world = host.Build([Bank([Ledger, Vault])]);

        Trail.AdvanceTicks(world, Ticks);

        var ofTheVault = Array.FindAll(Trail.EntriesOf(world), static entry => entry.Store == Id(Vault));
        Assert.That(ofTheVault, Has.Length.EqualTo(Ticks));
        Assert.That(ofTheVault, Is.All.Property(nameof(HashTrailEntry.Hash)).EqualTo(HashOfATableWhoseFirstValueIs(0)));
        Assert.That(world.GetStore(Id(Vault)).HashCount, Is.EqualTo(1));

        // The count is not still because nothing is hashed: the store that is written is hashed every tick.
        Assert.That(world.GetStore(Id(Ledger)).HashCount, Is.EqualTo(Ticks));
    }

    /// <summary>
    /// With an interval of four, ticks 0, 4 and 8 are hash ticks. The ledger is written at every tick, so
    /// the hash recorded at tick 4 is of what ticks 1 to 4 left there, not the hash tick 0 took; and the
    /// ticks in between hash nothing, which is what the interval is for.
    /// </summary>
    [Test]
    public void Advance_WithAHashIntervalOfFour_RecordsOnlyEveryFourthTickAndHashesWhatWasWrittenInBetween()
    {
        const int Ticks = 9;
        using var host = new WorldHost(hashInterval: 4);
        var world = host.Build([Bank([Ledger])]);

        Trail.AdvanceTicks(world, Ticks);

        Assert.That(Trail.EntriesOf(world), Is.EqualTo(new[]
        {
            new HashTrailEntry(0, Id(Ledger), HashOfATableWhoseFirstValueIs(1)),
            new HashTrailEntry(0, NoEntities.StoreId, NoEntities.Hash()),
            new HashTrailEntry(4, Id(Ledger), HashOfATableWhoseFirstValueIs(5)),
            new HashTrailEntry(4, NoEntities.StoreId, NoEntities.Hash()),
            new HashTrailEntry(8, Id(Ledger), HashOfATableWhoseFirstValueIs(9)),
            new HashTrailEntry(8, NoEntities.StoreId, NoEntities.Hash()),
        }));
        Assert.That(world.GetStore(Id(Ledger)).HashCount, Is.EqualTo(3));
    }

    [Test]
    public void Advance_PastTheHashTicksTheTrailKeeps_DropsTheOldestTickAndStaysOldestFirstInStoreIdOrder()
    {
        using var host = new WorldHost(hashTicks: 2);
        var world = host.Build([Bank([Ledger, Vault])]);

        Trail.AdvanceTicks(world, 5);

        Assert.That(Trail.EntriesOf(world), Is.EqualTo(new[]
        {
            new HashTrailEntry(3, Id(Ledger), HashOfATableWhoseFirstValueIs(4)),
            new HashTrailEntry(3, Id(Vault), HashOfATableWhoseFirstValueIs(0)),
            new HashTrailEntry(3, NoEntities.StoreId, NoEntities.Hash()),
            new HashTrailEntry(4, Id(Ledger), HashOfATableWhoseFirstValueIs(5)),
            new HashTrailEntry(4, Id(Vault), HashOfATableWhoseFirstValueIs(0)),
            new HashTrailEntry(4, NoEntities.StoreId, NoEntities.Hash()),
        }));
    }

    // Every world has entity IDs, whether or not a module registered anything to carry.
    [Test]
    public void Advance_OfAWorldWithNoModules_RecordsItsOwnStoreOfItsEntityIdsAlone()
    {
        using var host = new WorldHost();
        var world = host.Build([]);

        world.Advance();

        Assert.That(Trail.EntriesOf(world), Is.EqualTo(new[] { new HashTrailEntry(0, NoEntities.StoreId, NoEntities.Hash()) }));
    }

    /// <summary>
    /// What a run's report needs for the tick its checkpoint interval does not hash - its last tick, and a
    /// tick an assertion names: the number that tick would have recorded. Two worlds from the same inputs,
    /// one hashing every tick and one every fourth, agree at tick 2, which only the first records.
    /// </summary>
    [Test]
    public void StateHashNow_AtATickTheIntervalDoesNotHash_GivesWhatThatTickWouldHaveRecorded()
    {
        using var everyTickHost = new WorldHost();
        using var everyFourthHost = new WorldHost(hashInterval: 4);
        var everyTick = everyTickHost.Build([Bank([Ledger, Vault])]);
        var everyFourth = everyFourthHost.Build([Bank([Ledger, Vault])]);

        Trail.AdvanceTicks(everyTick, 3);
        Trail.AdvanceTicks(everyFourth, 3);

        Assert.That(everyFourth.StateHashNow(), Is.EqualTo(everyTick.FinalStateHash()));
    }

    [Test]
    public void StateHashNow_OfAWorldThatHasNotAdvanced_GivesTheHashOfTheStateItWasBuiltWith()
    {
        using var host = new WorldHost();
        var world = host.Build([Bank([Ledger, Vault])]);

        var before = world.StateHashNow();

        Assert.That(before, Is.Not.Zero);
        Assert.That(world.HashTrail.Count, Is.Zero, "asking for the hash records nothing");
    }

    [Test]
    public void StateHashNow_Called_LeavesTheTrailAsItWas()
    {
        using var host = new WorldHost(hashInterval: 4);
        var world = host.Build([Bank([Ledger, Vault])]);
        Trail.AdvanceTicks(world, 3);
        var recorded = Trail.EntriesOf(world);

        world.StateHashNow();

        Assert.That(Trail.EntriesOf(world), Is.EqualTo(recorded));
    }

    // A report takes it every tick when the checkpoint interval is 1, so it belongs on the tick path: the
    // run of store hashes it gathers and combines is taken once with the trail's own ring.
    [Test]
    public void StateHashNow_AfterWarmUp_AllocatesNothing()
    {
        using var host = new WorldHost(hashInterval: 4);
        var world = host.Build([Bank([Ledger, Vault])]);
        world.Advance();

        var bytes = Allocation.Measure(warmUpRuns: 8, measuredRuns: 64, _ => world.StateHashNow());

        Assert.That(bytes, Is.Zero);
    }

    [TestCase(-1)]
    [TestCase(3)]
    public void HashTrail_ReadAtAnEntryItDoesNotHold_Throws(int index)
    {
        using var host = new WorldHost();
        var world = host.Build([Bank([Ledger, Vault])]);
        world.Advance();

        Assert.That(() => world.HashTrail[index], Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    [Test]
    public void Build_ByAHostThatNamedNoHashInterval_GivesAWorldThatHashesEveryTick()
    {
        using var host = new WorldHost();

        var world = NamingNoHashSettings(host).Build();

        Assert.That(world.HashInterval, Is.EqualTo(1));
    }

    [Test]
    public void Build_ByAHostThatNamedNoHashTickCapacity_GivesAWorldWhoseTrailKeeps256HashTicks()
    {
        using var host = new WorldHost();

        var world = NamingNoHashSettings(host).Build();

        Assert.That(world.HashTrail.TickCapacity, Is.EqualTo(256));
    }

    [Test]
    public void Build_WithAHashIntervalAndCapacity_GivesAWorldThatSaysBoth()
    {
        using var host = new WorldHost(hashInterval: 6, hashTicks: 30);

        var world = host.Build([]);

        Assert.That(world.HashInterval, Is.EqualTo(6));
        Assert.That(world.HashTrail.TickCapacity, Is.EqualTo(30));
    }

    [TestCase(0)]
    [TestCase(-3)]
    public void Build_WithAHashIntervalUnderOne_FailsNamingTheInterval(int interval)
    {
        using var host = new WorldHost(hashInterval: interval);

        var failure = Assert.Throws<WorldLoadException>(() => host.Build([]));

        Assert.That(failure.Message, Does.Contain("hash").And.Contain($"not {interval}"));
    }

    [TestCase(0)]
    [TestCase(-3)]
    public void Build_WithAHashTickCapacityUnderOne_FailsNamingTheCapacity(int capacity)
    {
        using var host = new WorldHost(hashTicks: capacity);

        var failure = Assert.Throws<WorldLoadException>(() => host.Build([]));

        Assert.That(failure.Message, Does.Contain("hash tick").And.Contain($"not {capacity}"));
    }

    [Test]
    public void Build_WithMoreHashTicksThanOneArrayHolds_FailsNamingTheStoresAndTheCapacity()
    {
        using var host = new WorldHost(hashTicks: int.MaxValue);

        var failure = Assert.Throws<WorldLoadException>(() => host.Build([Bank([Ledger, Vault])]));

        Assert.That(failure.Message, Does.Contain("3 stores").And.Contain("2147483647 hash ticks"));
    }

    // A bank of the stores named, registered in that order, whose one system posts to the ledger every tick
    // and to the coins when the bank has them; a vault is never written.
    private static StoresModule Bank(string[] stores, Action<TableStore, long>? post = null) =>
        new("a:bank", stores, made =>
        [
            StoresModule.System(
                "a:posting",
                tick =>
                {
                    (post ?? PostTheTick)(Named(made, Ledger), tick);
                    if (Array.IndexOf(stores, Coins) >= 0)
                    {
                        PostTheTick(Named(made, Coins), tick);
                    }
                },
                writes: Array.FindAll(stores, static store => !string.Equals(store, Vault, StringComparison.Ordinal))),
        ]);

    // A module of one store whose values are drawn from the world's seed at every tick.
    private static StoresModule Mint() =>
        new("b:mint", ["b:minted"], static made =>
        [
            new SystemDeclaration(new NamespacedId("b:minting"), SystemPhase.Update, new MintingSystem(made[0]))
            {
                Writes = [made[0].Id],
            },
        ]);

    private static void PostTheTick(TableStore store, long tick) =>
        store.Write<long>(StoresModule.Column)[0] = tick + 1;

    private static TableStore Named(TableStore[] made, string id) =>
        Array.Find(made, store => store.Id == Id(id))!;

    private static NamespacedId Id(string id) => new(id);

    // The hash a store of the bank has when its first value is the one given and the rest are zero: of a
    // table built for the comparison, so no hash is copied into the test from the code it tests.
    private static ulong HashOfATableWhoseFirstValueIs(long value)
    {
        var table = new TableStore(Id("x:fresh"), StoresModule.Rows, typeof(long));
        table.Write<long>(StoresModule.Column)[0] = value;
        return table.Hash();
    }


    // A builder with everything a world must be given and neither of the two hash settings.
    private static WorldBuilder NamingNoHashSettings(WorldHost host) =>
        new([])
        {
            Seed = host.Seed,
            Time = host.Time,
            Log = host.Log,
            Metrics = host.Metrics,
            Profiler = host.Profiler,
            Jobs = host.Jobs,
            ChunkSize = 1,
            MaximumLiveEntityIds = WorldHost.MaximumLiveEntityIds,
            TimedTickCapacity = 1,
        };

    private sealed class MintingSystem(TableStore minted) : ISystem
    {
        public void Run(in SystemContext context)
        {
            var coins = minted.Write<long>(StoresModule.Column);
            for (var row = 0; row < coins.Length; row++)
            {
                coins[row] = RandomSource.ForEntity(context.Seed, context.System, row, context.Tick)
                    .NextLong(0, 1_000_000);
            }
        }
    }
}
