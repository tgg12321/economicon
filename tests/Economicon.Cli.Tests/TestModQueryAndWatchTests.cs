// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Core;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What this goal gives a mod, proved on the stand-in mod (testmods/TestMod) through the public API alone:
/// its own table store, grid store and entity components are queried by their <c>pack:name</c>, live and
/// from a snapshot, and answered with the same bytes; and a watch on a field of its store logs the change
/// its own system made, naming that system and the module that registered it
/// (work/m2-queries-watches/goal.md, "A mod can use it"). Nothing of the engine's knows what the mod's
/// stores, systems or components are, so what these tests show of the mod's world is what any mod's gets.
/// </summary>
public class TestModQueryAndWatchTests
{
    /// <summary>
    /// Ticks enough for the mod's systems to have written its stores, and few enough that the entity its
    /// bench placed on tick 0 is still on it: an order is taken off two ticks after it was placed.
    /// </summary>
    private const int FewTicks = 2;

    /// <summary>
    /// The chunk a snapshot of the mod's world is written in and the most uncompressed bytes a read of one
    /// may take: the mod's whole world is a few thousand bytes, so a chunk this size writes it in several.
    /// </summary>
    private const int ChunkSizeBytes = 256;
    private const int LargestChunkBytes = 1 << 28;
    private const int MostUncompressedBytes = 1 << 20;

    /// <summary>The first order the mod's bench placed, which is still on it after these ticks.</summary>
    private const string TheFirstOrder = "0#1";

    /// <summary>The shelf of the mod's stockroom a watch is set on, and its one column.</summary>
    private const string TheFirstShelf = "testmod:stock/0/0";

    /// <summary>What one delivery puts on the first shelf, from the empty store the world starts with.</summary>
    private const long CratesOnTheFirstShelf = 1;

    private static readonly StateLimits Limits = StateLimits.Of(defaultPageSize: 2, largestPageSize: 100);

    // Every shape of the query form on the state the mod brought, by the names the mod gave it. The bug
    // these catch is a query or a snapshot answer that reaches only the stores the engine itself
    // registered, or that reads a mod's store another way on a snapshot than on the live world - another
    // row order, another column kind, another printing of a value - which would differ in a byte.
    [TestCase("testmod:desk", TestName = "A page of the mod's table store")]
    [TestCase("testmod:desk/0", TestName = "One row of the mod's table store")]
    [TestCase("testmod:desk/0/0", TestName = "One field of one row of the mod's table store")]
    [TestCase("testmod:stock", TestName = "A page of the mod's stockroom")]
    [TestCase("testmod:floor", TestName = "A page of the mod's grid store")]
    [TestCase(TheFirstOrder, TestName = "Every component of the mod's entity")]
    [TestCase("testmod:order/" + TheFirstOrder, TestName = "The mod's component of its entity")]
    [TestCase("testmod:order/" + TheFirstOrder + "/0", TestName = "One field of the mod's component")]
    public void Write_AQueryOfTheModsOwnState_GivesTheSameBytesLiveAndFromItsSnapshot(string query)
    {
        using var run = new ModWorld();
        run.Advance(FewTicks);
        var saved = TheSnapshotOf(run.World);
        using var loading = new ModWorld();

        var fromTheSnapshot = JsonOf(saved, loading.World, query);

        Assert.That(fromTheSnapshot, Is.EqualTo(JsonOf(run.World, query)));
    }

    // The mod's own page, pinned: the two tests together say the shared answer holds the mod's own column
    // kinds and values and not only that both sides agree on something.
    [Test]
    public void Write_AQueryOfTheModsStockroom_IsThePageOfItsShelvesWithItsTotalAndNextPage()
    {
        using var run = new ModWorld();
        run.Advance(FewTicks);

        var page = JsonOf(run.World, "testmod:stock");

        Assert.That(
            page,
            Is.EqualTo(
                """
                {"query":"testmod:stock","shape":"store","store":"testmod:stock","columns":["long"],"total":4,"from":0,"rows":[[1],[2]],"next":2}
                """));
    }

    [Test]
    public void Watch_OfAFieldOfTheModsStore_LogsTheChangeItsOwnSystemMadeNamingTheSystemAndItsModule()
    {
        using var run = new ModWorld();
        run.World.Watch(TheQuery(TheFirstShelf));

        run.Advance(1);

        var change = run.World.GetWatchedChange(0);
        Assert.Multiple(() =>
        {
            Assert.That(run.World.WatchedChangeCount, Is.EqualTo(1));
            Assert.That(change.Tick, Is.Zero);
            Assert.That(change.System, Is.EqualTo(StockroomModule.System));
            Assert.That(change.Module, Is.EqualTo(new NamespacedId(StockroomModule.Named)));
            Assert.That(change.Changed, Is.EqualTo(TheQuery(TheFirstShelf)));
            Assert.That(change.Was, Is.EqualTo(StoredValue.OfAWholeNumber(0)));
            Assert.That(change.Now, Is.EqualTo(StoredValue.OfAWholeNumber(CratesOnTheFirstShelf)));
        });
    }

    private static StateQuery TheQuery(string text)
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(text, out var query), Is.Null, text);
        return query;
    }

    private static SavedWorld TheSnapshotOf(World world)
    {
        var written = new MemoryStream();
        WorldSnapshot.Of(world).WriteTo(written, ChunkSizeBytes);
        return SavedWorld.ReadFrom(
            new MemoryStream(written.ToArray(), writable: false), LargestChunkBytes, MostUncompressedBytes);
    }

    private static string JsonOf(SavedWorld saved, World into, string query)
    {
        using var output = new MemoryStream();
        SavedWorldStateJson.Write(saved, into, TheQuery(query), Limits.FirstPage, output);

        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static string JsonOf(World world, string query)
    {
        using var output = new MemoryStream();
        WorldStateJson.Write(world, TheQuery(query), Limits.FirstPage, output);

        return Encoding.UTF8.GetString(output.ToArray());
    }
}
