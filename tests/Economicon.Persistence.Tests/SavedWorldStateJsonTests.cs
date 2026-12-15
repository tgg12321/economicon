// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The same state query answered on a snapshot read back from bytes as on the world it was taken from
/// (work/m2-queries-watches/goal.md, "The same answer from a snapshot"): byte-equal JSON for a table store,
/// a grid store and an entity, bounded the same way, and refused in the same words for what the snapshot
/// has not.
/// </summary>
public class SavedWorldStateJsonTests
{
    private const int FewTicks = 4;

    /// <summary>Small enough that the snapshot of a trade world takes several chunks.</summary>
    private const int ChunkBytes = 64;

    private const int MaxChunkBytes = 4096;
    private const int MaxUncompressedBytes = 1 << 20;

    /// <summary>A cart of the saved world, and the component it holds: a query of an entity names these.</summary>
    private const string Cart = "0#1";

    private static readonly StateLimits Limits = StateLimits.Of(defaultPageSize: 2, largestPageSize: 100);

    // Every shape of the form on each kind of store the trade world holds. The bug these catch is a snapshot
    // answer that reads a store's values another way than the live one does - another row order, another
    // column kind, another printing of a value - which would make the two JSONs differ in a byte.
    [TestCase("a:ledger", TestName = "A page of a table store")]
    [TestCase("a:ledger/1", TestName = "One row of a table store")]
    [TestCase("a:ledger/1/0", TestName = "One field of one row")]
    [TestCase("a:heights", TestName = "A page of a grid store")]
    [TestCase("a:heights/2", TestName = "One row of a grid store")]
    [TestCase(Cart, TestName = "Every component of an entity")]
    [TestCase("a:tons/" + Cart, TestName = "One component of an entity")]
    [TestCase("a:tons/" + Cart + "/0", TestName = "One field of one component")]
    public void Write_AQueryOfASnapshotReadBack_GivesTheSameBytesAsTheLiveWorld(string query)
    {
        using var saving = new SnapshotHost();
        var live = Advanced(saving, FewTicks);
        var saved = ReadBack(live);
        using var loading = new SnapshotHost();

        var fromTheSnapshot = JsonOf(saved, loading.Build(new TradeModule()), query, Limits.FirstPage);

        Assert.That(fromTheSnapshot, Is.EqualTo(JsonOf(live, query, Limits.FirstPage)));
    }

    // What the live answer is pinned to in Economicon.Sim's own tests, pinned here too: the two tests
    // together say the shared JSON is this and not only that both sides agree.
    [Test]
    public void Write_APageOfATableStoreOfASnapshot_IsThePageWithItsTotalAndTheRowTheNextPageStartsAt()
    {
        using var saving = new SnapshotHost();
        var saved = ReadBack(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost();

        var page = JsonOf(saved, loading.Build(new TradeModule()), "a:ledger", Limits.FirstPage);

        Assert.That(
            page,
            Is.EqualTo(
                """
                {"query":"a:ledger","shape":"store","store":"a:ledger","columns":["long","Fixed64"],"total":4,"from":0,"rows":[[400,0.0000000000],[401,0.0000000000]],"next":2}
                """));
    }

    // A caller's own limit, and the page the last answer pointed at: the rows of the store come back once
    // each, in their order, however the pages are cut.
    [Test]
    public void Write_ASnapshotPageAtACallersLimit_HoldsThatManyRowsAndPointsAtTheRowAfterThem()
    {
        using var saving = new SnapshotHost();
        var saved = ReadBack(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule());

        var first = JsonOf(saved, world, "a:ledger", StatePage.Of(Limits, from: 0, limit: 3));
        var rest = JsonOf(saved, world, "a:ledger", StatePage.Of(Limits, from: 3, limit: 3));

        Assert.Multiple(() =>
        {
            Assert.That(FirstColumnOf(first), Is.EqualTo(new long[] { 400, 401, 402 }), "the rows of the first page");
            Assert.That(NextOf(first), Is.EqualTo(3), "the row the next page starts at");
            Assert.That(FirstColumnOf(rest), Is.EqualTo(new long[] { 403 }), "the rows of the last page");
            Assert.That(NextOf(rest), Is.Null, "no page after the last");
        });
    }

    [Test]
    public void Write_AQueryNamingAStoreTheSnapshotHasNot_IsRefusedNamingThatStore()
    {
        using var saving = new SnapshotHost();
        var saved = ReadBack(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule());

        var failure = Assert.Throws<ArgumentException>(
            () => JsonOf(saved, world, "a:missing", Limits.FirstPage));

        Assert.That(failure!.Message, Does.Contain("'a:missing'").And.Contain("a:ledger"));
    }

    [Test]
    public void Write_AQueryNamingARowTheSnapshotsStoreHasNot_IsRefusedNamingTheStoreAndItsRows()
    {
        using var saving = new SnapshotHost();
        var saved = ReadBack(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule());

        var failure = Assert.Throws<ArgumentOutOfRangeException>(
            () => JsonOf(saved, world, "a:ledger/9", Limits.FirstPage));

        Assert.That(failure!.Message, Does.Contain("'a:ledger'").And.Contain("row 9").And.Contain("4 rows"));
    }

    [Test]
    public void Write_AQueryNamingAnEntityTheSnapshotHasNot_IsRefusedNamingThatEntity()
    {
        using var saving = new SnapshotHost();
        var saved = ReadBack(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule());

        var failure = Assert.Throws<ArgumentException>(
            () => JsonOf(saved, world, "7#1", Limits.FirstPage));

        Assert.That(failure!.Message, Does.Contain("7#1").And.Contain("not alive"));
    }

    [Test]
    public void Write_AQueryNamingAFieldTheSnapshotsComponentHasNot_IsRefusedNamingTheField()
    {
        using var saving = new SnapshotHost();
        var saved = ReadBack(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule());

        var failure = Assert.Throws<ArgumentOutOfRangeException>(
            () => JsonOf(saved, world, "a:tons/" + Cart + "/3", Limits.FirstPage));

        Assert.That(failure!.Message, Does.Contain("3"));
    }

    // The samples of a run are not in a snapshot, and a world built to read one holds its own sampler with
    // none: answering from it would report an empty series as the snapshot's own.
    [Test]
    public void Write_AQueryOfAMetricSeriesOfASnapshot_IsRefusedSayingASnapshotHoldsNoSamples()
    {
        using var saving = new SnapshotHost();
        var saved = ReadBack(Advanced(saving, FewTicks));
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule());

        var failure = Assert.Throws<ArgumentException>(
            () => JsonOf(saved, world, "metric/a:posted", Limits.FirstPage));

        Assert.That(failure!.Message, Does.Contain("snapshot").And.Contain("samples"));
    }

    // Bytes no snapshot writer produced, read through the bounded reader: the refusal is the reader's own,
    // naming where in the bytes it stopped, and no query is answered from them.
    [Test]
    public void ReadFrom_BytesThatAreNotASnapshotOfThisForm_IsRefusedNamingWhereInTheBytes()
    {
        using var saving = new SnapshotHost();
        var bytes = WrittenSnapshot.BytesOf(Advanced(saving, FewTicks), ChunkBytes);
        var changed = WrittenSnapshot.WithTheNumberAt(bytes, offset: 0, value: 99);

        var failure = Assert.Throws<ByteFormatException>(
            () => WrittenSnapshot.ReadBack(changed, MaxChunkBytes, MaxUncompressedBytes));

        Assert.That(failure!.Offset, Is.EqualTo(0));
    }

    private static SavedWorld ReadBack(World world) =>
        WrittenSnapshot.ReadBack(WrittenSnapshot.BytesOf(world, ChunkBytes), MaxChunkBytes, MaxUncompressedBytes);

    private static string JsonOf(SavedWorld saved, World into, string query, StatePage page)
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(query, out var parsed), Is.Null, query);
        using var output = new MemoryStream();
        SavedWorldStateJson.Write(saved, into, parsed, page, output);

        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static string JsonOf(World world, string query, StatePage page)
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(query, out var parsed), Is.Null, query);
        using var output = new MemoryStream();
        WorldStateJson.Write(world, parsed, page, output);

        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static long[] FirstColumnOf(string json)
    {
        using var page = JsonDocument.Parse(json);

        return [.. page.RootElement.GetProperty("rows").EnumerateArray().Select(row => row[0].GetInt64())];
    }

    private static int? NextOf(string json)
    {
        using var page = JsonDocument.Parse(json);
        var next = page.RootElement.GetProperty("next");

        return next.ValueKind == JsonValueKind.Null ? null : next.GetInt32();
    }

    private static World Advanced(SnapshotHost host, int ticks)
    {
        var world = host.Build(new TradeModule());
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }

        return world;
    }
}
