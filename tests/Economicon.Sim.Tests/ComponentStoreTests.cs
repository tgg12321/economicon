// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.IO.Hashing;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// An entity component is a store of its world (design section 4.3): it gives a fixed byte form that says
/// which entity each value belongs to, and a hash of exactly those bytes that it takes again only after it
/// was written (work/m1-entities/progress.md, T6, "The component byte form, version 1").
/// </summary>
public class ComponentStoreTests
{
    // The ages of a small herd, laid out by hand from the form's table, every number little-endian. CI
    // holds Windows x64, Linux x64 and macOS ARM64 to these bytes. The mules' table comes first: tables are
    // in the order of their components' IDs, and {age, load, place} is before {age, place}.
    private const string BytesOfTheSmallHerdsAges =
        "01000000" // the form's version, 1
        + "08000000" // 8 bytes a value
        + "0200000000000000" // 2 tables have the component
        + "0100000000000000" // the mules: 1 row
        + "01000000" + "01000000" // entity 1#1: the slot, then the reuse counter
        + "0807060504030201" // its age, 0x0102030405060708
        + "0200000000000000" // the trees: 2 rows
        + "00000000" + "01000000" + "02000000" + "01000000" // entities 0#1 and 2#1
        + "0700000000000000" + "FEFFFFFFFFFFFFFF"; // their ages, 7 and -2

    // xxHash3 (64 bits, seed 0) of those bytes, computed by the package in a scratch program from the text
    // above, never through the component (progress.md, T6).
    private const ulong HashOfTheSmallHerdsAges = 0xD57DEB0FE5D626FA;

    // Three marks of one byte each: the values take 3 bytes, and zeros fill the block up to 8.
    private const string BytesOfThreeMarks =
        "01000000" + "01000000" + "0100000000000000"
        + "0300000000000000"
        + "00000000" + "01000000" + "01000000" + "01000000" + "02000000" + "01000000"
        + "0A0B0C" + "0000000000";

    private const long AgeOfTheFirstTree = 7;
    private const long AgeOfTheMule = 0x0102030405060708;
    private const long AgeOfTheLastTree = -2;

    [Test]
    public void WriteBytes_OfASmallComponent_AreTheFormsBytesOnEveryMachine()
    {
        using var host = new WorldHost();
        var herd = SmallHerd(host);

        Assert.That(Convert.ToHexString(BytesOfAnyStore(herd.Age)), Is.EqualTo(BytesOfTheSmallHerdsAges));
    }

    [Test]
    public void Hash_OfASmallComponent_IsTheSameNumberOnEveryMachine()
    {
        using var host = new WorldHost();
        var herd = SmallHerd(host);

        Assert.That(herd.Age.Hash(), Is.EqualTo(HashOfTheSmallHerdsAges));
    }

    [Test]
    public void WriteBytes_OfValuesThatDoNotFillEightBytes_FillsEachTablesValuesUpWithZerosAndTheyAreHashed()
    {
        using var host = new WorldHost();
        Component<byte> mark = null!;
        Archetype marked = null!;
        var world = host.Build([new RegisteringModule("a:marks", builder =>
        {
            mark = builder.AddComponent<byte>(new NamespacedId("a:mark"));
            marked = builder.AddArchetype(mark);
        })]);
        var staged = new[] { world.EntityTables.Stage(marked), world.EntityTables.Stage(marked), world.EntityTables.Stage(marked) };
        mark.Stage(staged[0], 0x0A);
        mark.Stage(staged[1], 0x0B);
        mark.Stage(staged[2], 0x0C);
        StructuralChanges.Apply(world, [], staged);

        Assert.That(Convert.ToHexString(BytesOfAnyStore(mark)), Is.EqualTo(BytesOfThreeMarks));

        // The zeros are hashed too: the hash is of exactly the bytes written.
        Assert.That(mark.Hash(), Is.EqualTo(XxHash3.HashToUInt64(BytesOfAnyStore(mark))));
    }

    // The place has a table with no entity in it (the stones), the load one table, the age two.
    [TestCase("a:age")]
    [TestCase("a:load")]
    [TestCase("a:place")]
    public void Hash_OfAComponent_IsXxHash3OfExactlyTheBytesItWrites(string component)
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);
        SmallHerdOf(world, herd);
        var store = world.GetStore(new NamespacedId(component));

        Assert.That(store.Hash(), Is.EqualTo(XxHash3.HashToUInt64(BytesOfAnyStore(store))));
    }

    [Test]
    public void GetStore_OfAComponentsId_GivesTheComponentTheModuleWasHanded()
    {
        using var host = new WorldHost();
        var herd = new HerdModule();
        var world = host.Build([herd]);

        Assert.That(world.GetStore(HerdModule.AgeId), Is.SameAs(herd.Age));
    }

    // The same values in the same rows, under another entity ID: the tree is the second entity spawned in
    // one world and the first in the other.
    [Test]
    public void Hash_OfTheSameValuesUnderAnotherEntityId_IsAnotherHash()
    {
        using var host = new WorldHost();
        using var otherHost = new WorldHost();
        var herd = new HerdModule();
        var otherHerd = new HerdModule();
        var world = host.Build([herd]);
        var other = otherHost.Build([otherHerd]);
        Herding.SpawnTrees(world, herd, AgeOfTheFirstTree);
        var spawned = Herding.SpawnTrees(other, otherHerd, 0, AgeOfTheFirstTree);
        StructuralChanges.Apply(other, [spawned[0]]);

        Assert.That(Herding.AgesVisited(otherHerd), Is.EqualTo(Herding.AgesVisited(herd)));
        Assert.That(otherHerd.Age.Hash(), Is.Not.EqualTo(herd.Age.Hash()));
    }

    [Test]
    public void Hash_WithTwoEntitiesValuesSwapped_IsAnotherHash()
    {
        // Not checked: the test writes the values itself, between two ticks, as no system of a world does.
        using var host = new WorldHost(checksStoreAccess: false);
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var trees = Herding.SpawnTrees(world, herd, AgeOfTheFirstTree, AgeOfTheLastTree);
        var before = herd.Age.Hash();

        herd.Age.Write(trees[0]) = AgeOfTheLastTree;
        herd.Age.Write(trees[1]) = AgeOfTheFirstTree;

        Assert.That(herd.Age.Hash(), Is.Not.EqualTo(before));
    }

    [Test]
    public void HashCount_OfAComponentNobodyAskedForAHashOf_IsZero()
    {
        using var host = new WorldHost();
        var herd = SmallHerd(host);

        Assert.That(herd.Age.HashCount, Is.Zero);
    }

    [Test]
    public void Hash_OfAComponentNotWrittenSinceItsLastHash_IsThatHashAgainAndItIsNotHashedAgain()
    {
        using var host = new WorldHost();
        var herd = SmallHerd(host);
        var first = herd.Age.Hash();

        _ = Herding.AgesVisited(herd);
        _ = BytesOfAnyStore(herd.Age);
        var second = herd.Age.Hash();

        Assert.That(second, Is.EqualTo(first));
        Assert.That(herd.Age.HashCount, Is.EqualTo(1));
    }

    [Test]
    public void Hash_AfterOneEntitysValueWasHandedOutToWrite_IsHashedOnceMoreAndSeesTheValue()
    {
        // Not checked: the test writes the values itself, between two ticks, as no system of a world does.
        using var host = new WorldHost(checksStoreAccess: false);
        var herd = new HerdModule();
        var world = host.Build([herd]);
        var trees = Herding.SpawnTrees(world, herd, AgeOfTheFirstTree);
        var before = herd.Age.Hash();

        herd.Age.Write(trees[0]) = AgeOfTheLastTree;

        Assert.That(herd.Age.Hash(), Is.Not.EqualTo(before));
        Assert.That(herd.Age.HashCount, Is.EqualTo(2));
    }

    [Test]
    public void Hash_AfterATablesValuesWereHandedOutToWrite_IsHashedOnceMoreAndSeesTheValues()
    {
        // Not checked: the test writes the values itself, between two ticks, as no system of a world does.
        using var host = new WorldHost(checksStoreAccess: false);
        var herd = new HerdModule();
        var world = host.Build([herd]);
        Herding.SpawnTrees(world, herd, AgeOfTheFirstTree);
        var before = herd.Age.Hash();

        foreach (var rows in herd.Aged)
        {
            herd.Age.Write(rows)[0] = AgeOfTheLastTree;
        }

        Assert.That(herd.Age.Hash(), Is.Not.EqualTo(before));
        Assert.That(herd.Age.HashCount, Is.EqualTo(2));
    }

    // A tree, a mule and a tree, spawned in that order, so their IDs are 0#1, 1#1 and 2#1.
    private static HerdModule SmallHerd(WorldHost host)
    {
        var herd = new HerdModule();
        SmallHerdOf(host.Build([herd]), herd);
        return herd;
    }

    private static void SmallHerdOf(World world, HerdModule herd)
    {
        var staged = new[]
        {
            world.EntityTables.Stage(herd.Trees), world.EntityTables.Stage(herd.Mules), world.EntityTables.Stage(herd.Trees),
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
    }

    // What the trail and a snapshot see of a store: only the store interface.
    private static byte[] BytesOfAnyStore(IStateStore store)
    {
        var writer = new ArrayBufferWriter<byte>();
        store.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }
}
