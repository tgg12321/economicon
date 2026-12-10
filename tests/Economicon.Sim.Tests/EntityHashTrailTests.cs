// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// Entity state is in the world's hash trail (design section 6): every component under its ID and the
/// world's own store of its entity IDs, so two runs that spawn, remove or write differently differ in the
/// trail at the tick they first do, and a store nothing touched is not hashed again.
/// </summary>
public class EntityHashTrailTests
{
    private const int Ticks = 100;

    // The three components of the herd and the world's own store of its entity IDs.
    private const int StoresOfTheWorld = 4;

    private const string Age = "a:age";
    private const string Load = "a:load";
    private const string Place = "a:place";
    private const string EntityIds = "engine:entity-ids";

    // The kept world's final state hash after its hundred ticks, as this test first gave it: the same number
    // in every run and on every machine, so CI holds Windows x64, Linux x64 and macOS ARM64 to it.
    private const ulong FinalStateHashOfTheKeptWorld = 0xA0307C9C0D54D940;

    private static readonly string[] StoresInIdOrder = [Age, Load, Place, EntityIds];

    /// <summary>What one world does at one tick that the other does not.</summary>
    public enum Difference
    {
        /// <summary>The ages of two mules change places.</summary>
        ValueMoved,

        /// <summary>One stone more is spawned: an entity with a place alone.</summary>
        SpawnMore,

        /// <summary>One mule more is removed.</summary>
        RemovalMore,
    }

    [Test]
    public void Advance_OfAWorldWithEntities_RecordsEveryComponentAndTheEntityIdsUnderTheirIdsInIdOrder()
    {
        using var host = new WorldHost();
        var world = KeptWorld(host);

        Trail.AdvanceTicks(world, 2);

        var entries = Trail.EntriesOf(world);
        Assert.That(
            entries.Select(static entry => (entry.Tick, entry.Store.ToString())),
            Is.EqualTo(new long[] { 0, 1 }.SelectMany(static tick => StoresInIdOrder.Select(store => (tick, store)))));

        // Each entry is the store's own hash: the trail takes it through the store interface.
        Assert.That(
            entries[StoresOfTheWorld..].Select(static entry => entry.Hash),
            Is.EqualTo(StoresInIdOrder.Select(store => world.GetStore(new NamespacedId(store)).Hash())));
    }

    /// <summary>
    /// Worlds from the same seed, modules and commands leave the same trail, whether one runs after the
    /// other or they take turns tick by tick, through a hundred ticks of spawns, removals and updates. A
    /// world whose entity storage shared anything with another's, or whose rows or IDs depended on what ran
    /// before it in the process, would differ here.
    /// </summary>
    [Test]
    public void Advance_OfWorldsGivenTheSameSeedAndCommands_LeavesTheSameTrailRunOneAfterAnotherOrInTurn()
    {
        using var aloneHost = new WorldHost();
        using var afterHost = new WorldHost();
        using var firstHost = new WorldHost();
        using var secondHost = new WorldHost();
        var alone = KeptWorld(aloneHost);
        var after = KeptWorld(afterHost);
        var first = KeptWorld(firstHost);
        var second = KeptWorld(secondHost);

        Trail.AdvanceTicks(alone, Ticks);
        Trail.AdvanceTicks(after, Ticks);
        Trail.AdvanceInTurn(first, second, Ticks);

        var wanted = Trail.EntriesOf(alone);
        Assert.That(Trail.EntriesOf(after), Is.EqualTo(wanted));
        Assert.That(Trail.EntriesOf(first), Is.EqualTo(wanted));
        Assert.That(Trail.EntriesOf(second), Is.EqualTo(wanted));

        // Worlds that had recorded nothing, or the same hash at every tick, would pass every comparison
        // above: each store has another hash at every tick, because every tick wrote, removed and spawned.
        Assert.That(wanted, Has.Length.EqualTo(Ticks * StoresOfTheWorld));
        Assert.That(wanted.Select(static entry => entry.Hash).Distinct().Count(), Is.EqualTo(wanted.Length));

        // And the same in any two runs of this test.
        Assert.That(alone.FinalStateHash(), Is.EqualTo(FinalStateHashOfTheKeptWorld));
    }

    /// <summary>
    /// What a desync hunt needs: when one world moves one value to another entity, spawns one entity more or
    /// removes one more at one tick, the trails first differ at that tick, in the first store by ID order
    /// that the difference reached, and the entity IDs' store differs exactly when an ID came or went. The
    /// stone is in no table that has an age or a load, so those two stores stay equal at that tick.
    /// </summary>
    [TestCase(Difference.ValueMoved, Age, false)]
    [TestCase(Difference.SpawnMore, Place, true)]
    [TestCase(Difference.RemovalMore, Age, true)]
    public void Advance_WhenOneWorldDoesOneThingMoreAtOneTick_FirstDiffersInTheTrailAtThatTickInTheStoreItReached(
        Difference difference, string firstStoreToDiffer, bool entityIdsDiffer)
    {
        const int TickOfTheDifference = 6;
        using var host = new WorldHost();
        using var otherHost = new WorldHost();
        var world = KeptWorld(host);
        var otherHerd = new HerdModule();
        var other = otherHost.Build([otherHerd, new SystemsModule("b:keepers",
        [
            Herding.Keeping(otherHerd, (in SystemContext context) =>
            {
                if (context.Tick == TickOfTheDifference)
                {
                    Do(difference, otherHerd, in context);
                }
            }),
        ])]);

        Trail.AdvanceTicks(world, Ticks);
        Trail.AdvanceTicks(other, Ticks);

        var trail = Trail.EntriesOf(world);
        var otherTrail = Trail.EntriesOf(other);
        var firstDifference = Trail.FirstDifference(trail, otherTrail);
        var entityIdsAtThatTick = (TickOfTheDifference * StoresOfTheWorld) + Array.IndexOf(StoresInIdOrder, EntityIds);
        Assert.That(
            firstDifference,
            Is.EqualTo((TickOfTheDifference * StoresOfTheWorld) + Array.IndexOf(StoresInIdOrder, firstStoreToDiffer)));
        Assert.That(otherTrail[firstDifference].Tick, Is.EqualTo(TickOfTheDifference));
        Assert.That(otherTrail[firstDifference].Store, Is.EqualTo(new NamespacedId(firstStoreToDiffer)));
        Assert.That(otherTrail[entityIdsAtThatTick] != trail[entityIdsAtThatTick], Is.EqualTo(entityIdsDiffer));
    }

    [Test]
    public void Advance_WithEntitiesNoSystemWritesSpawnsOrRemoves_HashesEachOfTheirStoresOnceInAHundredTicks()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var agesRead = 0L;
        var world = host.Build([herd, new SystemsModule("b:readers",
        [
            new SystemDeclaration(new NamespacedId("b:reading"), SystemPhase.Update, new ContextSystem(
                (in SystemContext _) => agesRead += Herding.AgesVisited(herd).Length))
            {
                Reads = [HerdModule.AgeId, HerdModule.PlaceId],
            },
        ])]);
        Herding.SpawnTrees(world, herd, 1, 2, 3);

        Trail.AdvanceTicks(world, Ticks);

        Assert.That(StoresInIdOrder.Select(store => world.GetStore(new NamespacedId(store)).HashCount), Is.All.EqualTo(1));

        // The count is not still because nothing ran: the system read the three ages at every tick, and
        // every tick recorded the stores' hashes.
        Assert.That(agesRead, Is.EqualTo(3 * Ticks));
        Assert.That(world.HashTrail.Count, Is.EqualTo(Ticks * StoresOfTheWorld));
    }

    /// <summary>
    /// A spawn or a removal counts as a write to every component of that entity's archetype and to the
    /// entity IDs, and to nothing else: a tree has an age and a place and no load. The system declares no
    /// write and the world does not check, so the hashes taken again are the command's doing alone.
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void Advance_WithOneSpawnOrOneRemoval_HashesAgainTheComponentsOfThatArchetypeAndTheEntityIdsAndNoOther(
        bool spawns)
    {
        const int TickOfTheCommand = 2;
        using var host = new WorldHost(checksStoreAccess: false);
        var herd = new HerdModule();
        var trees = Array.Empty<EntityId>();
        var world = host.Build([herd, new SystemsModule("b:foresters",
        [
            Herding.DeclaringNothing("b:forestry", SystemPhase.Update, (in SystemContext context) =>
            {
                if (context.Tick == TickOfTheCommand && spawns)
                {
                    context.Spawn(herd.Trees);
                }
                else if (context.Tick == TickOfTheCommand)
                {
                    context.Remove(trees[0]);
                }
            }),
        ])]);
        trees = Herding.SpawnTrees(world, herd, 1, 2, 3);

        Trail.AdvanceTicks(world, Ticks);

        Assert.That(
            StoresInIdOrder.Select(store => world.GetStore(new NamespacedId(store)).HashCount),
            Is.EqualTo(new long[] { 2, 1, 2, 2 }));
    }

    // Design section 6: the world marks every store a system declared to write once that system has run,
    // whatever the system did. The load is declared and never touched; the age is not declared.
    [Test]
    public void Advance_WithASystemThatDeclaredAComponentToWrite_HashesThatComponentAgainAfterEveryRun()
    {
        const int FewTicks = 5;
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd, new SystemsModule("b:loaders",
        [
            new SystemDeclaration(new NamespacedId("b:loading"), SystemPhase.Update, new NothingSystem())
            {
                Writes = [HerdModule.LoadId],
            },
        ])]);

        Trail.AdvanceTicks(world, FewTicks);

        Assert.That(world.GetStore(HerdModule.LoadId).HashCount, Is.EqualTo(FewTicks));
        Assert.That(world.GetStore(HerdModule.AgeId).HashCount, Is.EqualTo(1));
    }

    // A component and the entity IDs are stores like a table is: a system that asks one for its hash or
    // its bytes reads it, and a world that checks fails a read the system did not declare.
    [TestCase(Age, false)]
    [TestCase(Age, true)]
    [TestCase(EntityIds, false)]
    [TestCase(EntityIds, true)]
    public void Advance_WhenASystemReadsAnEntityStoreItDidNotDeclare_FailsNamingTheSystemAndTheStore(
        string store, bool asBytes)
    {
        using var host = new WorldHost();
        World? world = null;
        world = host.Build([new HerdModule(), new SystemsModule("b:auditors",
        [
            Herding.DeclaringNothing("b:audit", SystemPhase.Update, (in SystemContext _) => Read(world!, store, asBytes)),
        ])]);

        var failure = Assert.Throws<StoreAccessException>(world.Advance);

        Assert.That(failure.Message, Does.Contain("'b:audit'").And.Contain($"'{store}'").And.Contain("reads"));
    }

    [TestCase(Age)]
    [TestCase(EntityIds)]
    public void Advance_WhenASystemReadsAnEntityStoreItDeclaredToRead_Runs(string store)
    {
        using var host = new WorldHost();
        World? world = null;
        var hashesTaken = 0;
        world = host.Build([new HerdModule(), new SystemsModule("b:auditors",
        [
            new SystemDeclaration(new NamespacedId("b:audit"), SystemPhase.Update, new ContextSystem(
                (in SystemContext _) =>
                {
                    Read(world!, store, asBytes: false);
                    Read(world!, store, asBytes: true);
                    hashesTaken++;
                }))
            {
                Reads = [new NamespacedId(store)],
            },
        ])]);

        world.Advance();

        Assert.That(hashesTaken, Is.EqualTo(1));
    }

    private static World KeptWorld(WorldHost host)
    {
        var herd = new HerdModule();
        return host.Build([herd, new SystemsModule("b:keepers", [Herding.Keeping(herd)])]);
    }

    private static void Do(Difference difference, HerdModule herd, in SystemContext context)
    {
        // The mules: the first table a query of the aged visits.
        var mules = herd.Aged.GetEnumerator();
        mules.MoveNext();
        switch (difference)
        {
            case Difference.ValueMoved:
                var ages = herd.Age.Write(mules.Current);
                (ages[0], ages[1]) = (ages[1], ages[0]);
                break;
            case Difference.SpawnMore:
                context.Spawn(herd.Stones);
                break;
            default:
                context.Remove(mules.Current.Ids[^1]);
                break;
        }
    }

    private static void Read(World world, string store, bool asBytes)
    {
        if (asBytes)
        {
            world.GetStore(new NamespacedId(store)).WriteBytes(new System.Buffers.ArrayBufferWriter<byte>());
        }
        else
        {
            _ = world.GetStore(new NamespacedId(store)).Hash();
        }
    }
}
