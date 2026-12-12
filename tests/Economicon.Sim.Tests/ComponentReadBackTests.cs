// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// An entity component reads its own byte form back, which brings its entities' rows with it: a component's
/// bytes say which entity sits in which archetype table and in which row, so a world loaded from a snapshot
/// holds the entities the saved world held (work/m2-snapshots/progress.md, T3).
/// </summary>
// Apart from the fixtures that run in parallel: this one measures allocation (Allocation.Measure).
[NonParallelizable]
public class ComponentReadBackTests
{
    private const long AgeOfTheFirstTree = 7;
    private const long AgeOfTheMule = 0x0102030405060708;
    private const long AgeOfTheLastTree = -2;

    // The small herd's age bytes: the version, 8 bytes a value, 2 tables, then the mules' table (1 row) and
    // the trees' (2 rows) - see ComponentStoreTests for the form laid out by hand.
    private const int VersionOffset = 0;
    private const int ValueBytesOffset = 4;
    private const int TableCountOffset = 8;
    private const int MulesRowCountOffset = 16;
    private const int MulesFirstIdOffset = 24;

    // Enough runs that a byte allocated once a call shows.
    private const int WarmUpRuns = 2;
    private const int MeasuredRuns = 100;

    // A refused read allocates its exception and the text of its message and nothing else: no row of the
    // count the bytes claimed. Measured at 1,544 B a refusal on the owner's PC.
    private const long RefusalBytesBound = 2_048;

    [TestCase("a:age")]
    [TestCase("a:load")]
    [TestCase("a:place")]
    public void ReadBytes_OfTheComponentsOfASavedWorld_LeavesEachHashingAsItDidThere(string component)
    {
        using var savedHost = new WorldHost();
        using var loadedHost = new WorldHost();
        var saved = SmallHerd(savedHost);
        var loaded = new HerdModule();
        _ = loadedHost.Build([loaded]);
        var id = new NamespacedId(component);

        RestoreEvery(saved, loaded);

        Assert.That(Of(loaded, id).Hash(), Is.EqualTo(Of(saved, id).Hash()));
        Assert.That(
            Convert.ToHexString(BytesOf(Of(loaded, id))),
            Is.EqualTo(Convert.ToHexString(BytesOf(Of(saved, id)))));
    }

    // The bug this catches: a loaded world that holds the saved values but not the entities that had them,
    // so nothing can be read by entity ID and the next spawn lands on a row an entity is in.
    [Test]
    public void ReadBytes_OfTheComponentsOfASavedWorld_PutsEveryEntityBackInItsOwnArchetypeAndRow()
    {
        using var savedHost = new WorldHost();
        using var loadedHost = new WorldHost();
        var saved = SmallHerd(savedHost);
        var loaded = new HerdModule();
        var loadedWorld = loadedHost.Build([loaded]);

        RestoreEvery(saved, loaded);

        // The mule is the second entity spawned, 1#1, and the trees are 0#1 and 2#1.
        Assert.That(loaded.Age.Read(EntityId.Parse("0#1")), Is.EqualTo(AgeOfTheFirstTree));
        Assert.That(loaded.Age.Read(EntityId.Parse("1#1")), Is.EqualTo(AgeOfTheMule));
        Assert.That(loaded.Age.Read(EntityId.Parse("2#1")), Is.EqualTo(AgeOfTheLastTree));
        Assert.That(loaded.Load.Read(EntityId.Parse("1#1")), Is.EqualTo(new Load(Tons: 3, Crates: 2, Hold: 1)));

        // The mule alone has a load: it is back in the mules' table, not the trees'.
        Assert.That(loadedWorld.EntityTables.ComponentsOf(EntityId.Parse("1#1")).Length, Is.EqualTo(3));
        Assert.That(loadedWorld.EntityTables.ComponentsOf(EntityId.Parse("0#1")).Length, Is.EqualTo(2));
    }

    [Test]
    public void ReadBytes_OfAComponentOfAWorldWithNoEntities_EmptiesTheTablesOfTheWorldReadInto()
    {
        using var savedHost = new WorldHost();
        using var loadedHost = new WorldHost();
        var saved = new HerdModule();
        _ = savedHost.Build([saved]);
        var loaded = SmallHerd(loadedHost);

        RestoreEvery(saved, loaded);

        Assert.That(loaded.Age.Hash(), Is.EqualTo(saved.Age.Hash()));
        Assert.That(Herding.AgesVisited(loaded), Is.Empty);
    }

    // The bug this catches: a read that leaves the component believing nothing wrote it, so a loaded world
    // reports the hash of the world it was built as.
    [Test]
    public void ReadBytes_IntoAComponentAlreadyHashed_MakesItsNextHashTheHashOfTheBytesRead()
    {
        using var savedHost = new WorldHost();
        using var loadedHost = new WorldHost();
        var saved = SmallHerd(savedHost);
        var loaded = new HerdModule();
        _ = loadedHost.Build([loaded]);
        var before = loaded.Age.Hash();

        loaded.Age.ReadBytes(BytesOf(saved.Age));

        Assert.That(loaded.Age.Hash(), Is.Not.EqualTo(before));
        Assert.That(loaded.Age.Hash(), Is.EqualTo(saved.Age.Hash()));
    }

    // The bug this catches: a read that restores each table as it reads it, so bytes that go wrong at the
    // last table leave the component holding some of the saved world's rows and some of its own.
    [Test]
    public void ReadBytes_OfBytesThatGoWrongAtTheLastTable_LeavesTheComponentAsItWas()
    {
        using var host = new WorldHost();
        var loaded = SmallHerd(host);
        var before = loaded.Age.Hash();
        var bytes = SmallHerdAges();

        // The trees are the second of the ages' two tables: the first is read whole before this goes wrong.
        bytes[^32] = 1;
        bytes[^24] = 0;

        Assert.Throws<ByteFormatException>(() => loaded.Age.ReadBytes(bytes));

        Assert.That(loaded.Age.Hash(), Is.EqualTo(before));
        Assert.That(Herding.AgesVisited(loaded), Is.EqualTo(new[] { AgeOfTheMule, AgeOfTheFirstTree, AgeOfTheLastTree }));
    }

    // More rows than a table of the loaded world started with: the read grows every column of the table it
    // brings the rows to, as a batch of spawns does.
    [Test]
    public void ReadBytes_OfMoreRowsThanTheLoadedWorldsTableStartedWith_GrowsItAndHashesTheSame()
    {
        using var savedHost = new WorldHost();
        using var loadedHost = new WorldHost(startingEntityRows: 4);
        var saved = new HerdModule();
        var savedWorld = savedHost.Build([saved]);
        var ages = new long[20];
        for (var i = 0; i < ages.Length; i++)
        {
            ages[i] = 1_000 + i;
        }

        Herding.SpawnTrees(savedWorld, saved, ages);
        var loaded = new HerdModule();
        _ = loadedHost.Build([loaded]);

        RestoreEvery(saved, loaded);

        Assert.That(loaded.Age.Hash(), Is.EqualTo(saved.Age.Hash()));
        Assert.That(Herding.AgesVisited(loaded), Is.EqualTo(ages));
    }

    [Test]
    public void ReadBytes_OfBytesWithAnotherFormVersion_IsRefusedNamingTheComponentAndBothVersions()
    {
        var bytes = SmallHerdAges();
        bytes[VersionOffset] = 2;

        var failure = Refusal(bytes);

        Assert.That(failure.Message, Does.Contain("'a:age'").And.Contain("version 1").And.Contain("version 2"));
    }

    // The bug this catches: a component of another type's values read as this one's, which would lay a row
    // of one width over a column of another.
    [Test]
    public void ReadBytes_OfBytesWhoseValuesAreAnotherWidth_IsRefusedNamingTheComponentAndBothWidths()
    {
        var bytes = SmallHerdAges();
        bytes[ValueBytesOffset] = 4;

        var failure = Refusal(bytes);

        Assert.That(failure.Message, Does.Contain("'a:age'").And.Contain("8 bytes").And.Contain("4"));
    }

    [Test]
    public void ReadBytes_OfBytesWithAnotherTableCount_IsRefusedNamingTheComponentAndBothCounts()
    {
        var bytes = SmallHerdAges();
        bytes[TableCountOffset] = 3;

        var failure = Refusal(bytes);

        Assert.That(failure.Message, Does.Contain("'a:age'").And.Contain("2 archetype").And.Contain("of 3"));
    }

    // The bug this catches: a world sizing a table by the row count the bytes claim, so a corrupt save asks
    // for gigabytes before anything looks at the number.
    [Test]
    public void ReadBytes_OfBytesClaimingMoreRowsThanTheWorldMayHold_IsRefusedNamingTheMaximum()
    {
        var bytes = SmallHerdAges();
        BitConverter.TryWriteBytes(bytes.AsSpan(MulesRowCountOffset), 1_000_000_000L);

        var failure = Refusal(bytes);

        Assert.That(
            failure.Message,
            Does.Contain("'a:age'").And.Contain($"{WorldHost.MaximumLiveEntityIds}").And.Contain("1000000000"));
    }

    [Test]
    public void ReadBytes_OfBytesCutShort_IsRefusedNamingTheComponent()
    {
        var bytes = SmallHerdAges();

        var failure = Refusal(bytes.AsSpan()[..^8].ToArray());

        Assert.That(failure.Message, Does.Contain("'a:age'"));
    }

    [Test]
    public void ReadBytes_OfBytesWithMoreAfterTheComponent_IsRefusedNamingTheComponentAndHowManyAreLeft()
    {
        var bytes = SmallHerdAges();

        var failure = Refusal([.. bytes, 0, 0, 0, 0, 0, 0, 0, 0]);

        Assert.That(failure.Message, Does.Contain("'a:age'").And.Contain("8 left over"));
    }

    // Rows are in ascending entity ID order, which is what lets a system find a row by a search over slots.
    [Test]
    public void ReadBytes_OfBytesWhoseRowsAreNotInAscendingEntityIdOrder_IsRefusedNamingTheRow()
    {
        var bytes = SmallHerdTwoTreesAges();

        // The trees' table holds slots 0 and 1; swapping them leaves the rows out of order.
        bytes[^32] = 1;
        bytes[^24] = 0;

        var failure = Refusal(bytes);

        Assert.That(failure.Message, Does.Contain("'a:age'").And.Contain("ascending"));
    }

    // The bug this catches: a row under an ID whose reuse counter says the entity is dead, which no live
    // entity has, and which the allocator would hand out again to another entity.
    [Test]
    public void ReadBytes_OfBytesWithARowUnderADeadEntityId_IsRefusedNamingTheRow()
    {
        var bytes = SmallHerdAges();
        bytes[MulesFirstIdOffset + 4] = 2;

        var failure = Refusal(bytes);

        Assert.That(failure.Message, Does.Contain("'a:age'").And.Contain("1#2"));
    }

    [Test]
    public void ReadBytes_OfBytesWithARowUnderASlotPastWhatTheWorldMayHold_IsRefusedNamingTheSlot()
    {
        var bytes = SmallHerdAges();
        bytes[MulesFirstIdOffset] = 200;

        var failure = Refusal(bytes);

        Assert.That(failure.Message, Does.Contain("'a:age'").And.Contain("200"));
    }

    // The bug this catches: two different inputs reading back as one component, which would make equal bytes
    // and equal values two different questions. A byte component's three values leave five zero bytes.
    [Test]
    public void ReadBytes_OfBytesWithSomethingInATablesValuePadding_IsRefused()
    {
        using var host = new WorldHost();
        Component<byte> mark = null!;
        Archetype marked = null!;
        var world = host.Build([new RegisteringModule("a:marks", builder =>
        {
            mark = builder.AddComponent<byte>(new NamespacedId("a:mark"));
            marked = builder.AddArchetype(mark);
        })]);
        StructuralChanges.Apply(
            world, [], world.EntityTables.Stage(marked), world.EntityTables.Stage(marked), world.EntityTables.Stage(marked));
        var bytes = BytesOf(mark);
        bytes[^1] = 1;

        var failure = Assert.Throws<ByteFormatException>(() => mark.ReadBytes(bytes));

        Assert.That(failure.Message, Does.Contain("'a:mark'").And.Contain("zero"));
    }

    [Test]
    public void ReadBytes_OfBytesClaimingFarMoreRowsThanTheWorldMayHold_AllocatesOnlyItsRefusal()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        _ = host.Build([herd]);
        var bytes = SmallHerdAges();
        BitConverter.TryWriteBytes(bytes.AsSpan(MulesRowCountOffset), 1_000_000_000L);
        var refusals = 0;

        var allocated = Allocation.Measure(
            WarmUpRuns, MeasuredRuns, _ => refusals += Refused(herd.Age, bytes) ? 1 : 0);

        Assert.That(refusals, Is.EqualTo(WarmUpRuns + MeasuredRuns));
        Assert.That(allocated / MeasuredRuns, Is.LessThan(RefusalBytesBound));
    }

    // A tree, a mule and a tree, spawned in that order, so their IDs are 0#1, 1#1 and 2#1
    // (ComponentStoreTests).
    private static HerdModule SmallHerd(WorldHost host)
    {
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var staged = new[]
        {
            world.EntityTables.Stage(herd.Trees),
            world.EntityTables.Stage(herd.Mules),
            world.EntityTables.Stage(herd.Trees),
        };
        herd.Age.Stage(staged[0], AgeOfTheFirstTree);
        herd.Age.Stage(staged[1], AgeOfTheMule);
        herd.Age.Stage(staged[2], AgeOfTheLastTree);
        herd.Load.Stage(staged[1], new Load(Tons: 3, Crates: 2, Hold: 1));
        for (var i = 0; i < staged.Length; i++)
        {
            herd.Place.Stage(staged[i], new Place(i, -i));
        }

        StructuralChanges.Apply(world, [], staged);
        return herd;
    }

    private static byte[] SmallHerdAges()
    {
        using var host = new WorldHost();
        return BytesOf(SmallHerd(host).Age);
    }

    // Two trees and no mule: one table of the ages with two rows, which is where a row order can be wrong.
    private static byte[] SmallHerdTwoTreesAges()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        Herding.SpawnTrees(world, herd, AgeOfTheFirstTree, AgeOfTheLastTree);
        return BytesOf(herd.Age);
    }

    private static void RestoreEvery(HerdModule saved, HerdModule loaded)
    {
        loaded.Age.ReadBytes(BytesOf(saved.Age));
        loaded.Load.ReadBytes(BytesOf(saved.Load));
        loaded.Place.ReadBytes(BytesOf(saved.Place));
    }

    private static ByteFormatException Refusal(byte[] bytes)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        _ = host.Build([herd]);

        return Assert.Throws<ByteFormatException>(() => herd.Age.ReadBytes(bytes))!;
    }

    // The read's own allocation, with none of NUnit's assertion machinery on the count.
    private static bool Refused(Component component, byte[] bytes)
    {
        try
        {
            component.ReadBytes(bytes);
        }
        catch (ByteFormatException)
        {
            return true;
        }

        return false;
    }

    private static Component Of(HerdModule herd, NamespacedId component) =>
        component == HerdModule.AgeId ? herd.Age : component == HerdModule.LoadId ? herd.Load : herd.Place;

    private static byte[] BytesOf(Component component)
    {
        var writer = new ArrayBufferWriter<byte>();
        component.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }
}
