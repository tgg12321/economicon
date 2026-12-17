// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A content reference is what a world's state points at content by (design section 4.3), so it has to sit
/// in the state a world keeps: a table store column, an entity component, and a component struct that holds
/// one beside its own numbers. What goes into a store comes back out of that store's bytes, which are the
/// bytes a snapshot and a hash are made of.
/// </summary>
public class ContentRefInStateTests
{
    private const int Rows = 3;

    // A table's header: the version, the column count, the row count and a code per column, zero-filled up
    // to a multiple of 8, which is 24 bytes for one to eight columns.
    private const int TableHeaderBytes = 24;

    // A component's header: the version, the bytes one value takes, and how many tables hold the component.
    private const int ComponentHeaderBytes = 16;

    private const int RowCountBytes = 8;

    private const int EntityIdBytes = 8;

    private static readonly NamespacedId Terrain = new("test:terrain");

    private static readonly NamespacedId GrowsId = new("a:grows");

    private static readonly NamespacedId StockedId = new("a:stocked");

    // Three ticks of stocking: the first spawns the entities and fills the store, the second is the first
    // the components hold a reference at, and the third shifts every row along to the group's other member.
    private const int TicksStocked = 3;

    private const string EntityIdsStore = "engine:entity-ids";
    private const string HeldComponent = "stock:held";
    private const string StockStore = "stock:stock";

    // Every store a stocking world hashes, in the ID order the trail records them in.
    private static readonly string[] StoresStocking = [EntityIdsStore, HeldComponent, StockStore];

    [Test]
    public void Read_OfATableStoreColumnOfReferences_GivesBackWhatWasWritten()
    {
        var table = new TableStore(Terrain, Rows, typeof(ContentRef), typeof(long));

        var column = table.Write<ContentRef>(0);
        column[0] = ContentRef.None;
        column[1] = ContentRef.Of(0);
        column[2] = ContentRef.Of(int.MaxValue);

        Assert.That(
            table.Read<ContentRef>(0).ToArray(),
            Is.EqualTo(new[] { ContentRef.None, ContentRef.Of(0), ContentRef.Of(int.MaxValue) }));
    }

    // The column's block of the store's byte form: eight bytes a row, each the reference's own byte form, so
    // a reader of a snapshot maps the block straight back into a column of references.
    [Test]
    public void WriteBytes_OfATableStoreColumnOfReferences_HoldEachReferencesOwnBytes()
    {
        var table = new TableStore(Terrain, Rows, typeof(ContentRef));
        var written = new[] { ContentRef.None, ContentRef.Of(1), ContentRef.Of(0x0102_0304) };
        written.CopyTo(table.Write<ContentRef>(0));

        var bytes = BytesOfAnyStore(table);

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Has.Length.EqualTo(TableHeaderBytes + (Rows * sizeof(long))));
            Assert.That(ReferencesIn(bytes, TableHeaderBytes, Rows), Is.EqualTo(written));
        });
    }

    // The type code of a reference column, so a table's byte form says which of its columns hold references.
    [Test]
    public void WriteBytes_OfATableOfEveryColumnType_NamesEachColumnsTypeInItsHeader()
    {
        var table = new TableStore(Terrain, 0, typeof(long), typeof(Fixed64), typeof(ContentRef));

        Assert.That(Convert.ToHexString(BytesOfAnyStore(table)), Does.Contain("010203"));
    }

    [Test]
    public void WriteBytes_OfAComponentOfReferences_HoldTheReferencesThatWereStaged()
    {
        using var host = new WorldHost();
        Component<ContentRef> grows = null!;
        Archetype growing = null!;
        var world = host.Build([new RegisteringModule("a:terrain", builder =>
        {
            grows = builder.AddComponent<ContentRef>(GrowsId);
            growing = builder.AddArchetype(grows);
        })]);
        var staged = new[] { world.EntityTables.Stage(growing), world.EntityTables.Stage(growing) };
        grows.Stage(staged[0], ContentRef.Of(9));
        grows.Stage(staged[1], ContentRef.None);
        StructuralChanges.Apply(world, [], staged);

        var bytes = BytesOfAnyStore(grows);

        Assert.That(
            ReferencesIn(bytes, ValuesStartOfOneTable(rows: 2), 2),
            Is.EqualTo(new[] { ContentRef.Of(9), ContentRef.None }));
    }

    // A reference beside the numbers of the thing that holds it: the shape a game's own component takes.
    [Test]
    public void WriteBytes_OfAComponentStructThatHoldsAReference_HoldTheReferenceAndItsNumber()
    {
        using var host = new WorldHost();
        Component<Stocked> stocked = null!;
        Archetype stocking = null!;
        var world = host.Build([new RegisteringModule("a:stores", builder =>
        {
            stocked = builder.AddComponent<Stocked>(StockedId);
            stocking = builder.AddArchetype(stocked);
        })]);
        var staged = world.EntityTables.Stage(stocking);
        stocked.Stage(staged, new Stocked(ContentRef.Of(12), 40));
        StructuralChanges.Apply(world, [], [staged]);

        var bytes = BytesOfAnyStore(stocked);
        var values = MemoryMarshal
            .Cast<byte, Stocked>(bytes.AsSpan(ValuesStartOfOneTable(rows: 1)))
            .ToArray();

        Assert.That(values, Is.EqualTo(new[] { new Stocked(ContentRef.Of(12), 40) }));
    }

    /// <summary>
    /// The references a world stocks are in its hash trail: two worlds that stock the same way leave the
    /// same trail, and a world that stocks one other good in its store's first row and on its first entity
    /// differs in both of those stores and in neither the other stores nor the earlier ticks. A reference a
    /// hash did not cover would let two worlds pointing at different content pass for the same state, which
    /// is a desync nothing would catch.
    /// </summary>
    [Test]
    public void Advance_OfWorldsStockingOneOtherGood_DiffersInTheTrailAtTheStoreAndTheComponentThatHoldIt()
    {
        var defs = SampleContent.Loaded();
        using var host = new WorldHost { Defs = defs };
        using var sameHost = new WorldHost { Defs = defs };
        using var otherHost = new WorldHost { Defs = defs };
        var world = host.Build([new StockModule(Rows)]);
        var same = sameHost.Build([new StockModule(Rows)]);
        var other = otherHost.Build(
            [new StockModule(Rows) { Instead = SampleContent.ReferenceTo(defs, SampleContent.Spare) }]);

        Trail.AdvanceTicks(world, TicksStocked);
        Trail.AdvanceTicks(same, TicksStocked);
        Trail.AdvanceTicks(other, TicksStocked);

        var trail = Trail.EntriesOf(world);
        var otherTrail = Trail.EntriesOf(other);
        Assert.Multiple(() =>
        {
            // Two runs that do not differ hash the same, and the trail is of every store at every tick.
            Assert.That(Trail.EntriesOf(same), Is.EqualTo(trail));
            Assert.That(trail, Has.Length.EqualTo(TicksStocked * StoresStocking.Length));

            // The store holds a reference from the first tick; the entities are spawned in it, so the
            // component first holds one at the tick after.
            Assert.That(Trail.FirstDifference(trail, otherTrail), Is.EqualTo(EntryOf(0, StockStore)));
            Assert.That(otherTrail[EntryOf(1, HeldComponent)], Is.Not.EqualTo(trail[EntryOf(1, HeldComponent)]));

            // And nothing else: the entity IDs are the same IDs in the same rows in both worlds.
            Assert.That(
                EntriesUnder(otherTrail, EntityIdsStore),
                Is.EqualTo(EntriesUnder(trail, EntityIdsStore)));
        });
    }

    // Where a component's values begin in its byte form: after the header, the one table's row count and
    // that table's entity IDs.
    private static int ValuesStartOfOneTable(int rows) =>
        ComponentHeaderBytes + RowCountBytes + (rows * EntityIdBytes);

    private static ContentRef[] ReferencesIn(byte[] bytes, int from, int count) =>
        MemoryMarshal.Cast<byte, ContentRef>(bytes.AsSpan(from, count * sizeof(long))).ToArray();

    // Where one store's hash at one tick sits in the trail: the stores of a tick in ID order, tick by tick.
    private static int EntryOf(long tick, string store) =>
        (int)(tick * StoresStocking.Length) + Array.IndexOf(StoresStocking, store);

    private static HashTrailEntry[] EntriesUnder(HashTrailEntry[] trail, string store) =>
        [.. trail.Where(entry => entry.Store == new NamespacedId(store))];

    private static byte[] BytesOfAnyStore(IStateStore store)
    {
        var writer = new ArrayBufferWriter<byte>();
        store.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }

    /// <summary>What one store of a game holds: the good it stocks and how much of it.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Stocked(ContentRef Good, long Count);
}
