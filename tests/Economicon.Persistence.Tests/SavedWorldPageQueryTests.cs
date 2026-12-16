// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Text;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// The same state query answered from a snapshot on disk without reading the whole of it: the page's rows
/// are copied out of the chunks they sit in and nothing else is decompressed
/// (work/m2-queries-watches/goal.md, "The same answer from a snapshot"; questions.md, Q26). The answer is
/// byte-for-byte the live world's, and every query the shortcut cannot take is answered from the whole
/// snapshot, in the words it always was.
/// </summary>
public class SavedWorldPageQueryTests
{
    [Test]
    public void WriteFrom_SwappedStoreDirectoryOffsets_RefusesWithTheFullReadersError()
    {
        using var saving = new SnapshotHost();
        var live = saving.Build(new PairedStoresModule());
        var state = WrittenSnapshot.Uncompressed(WrittenSnapshot.BytesOf(live, ChunkBytes));
        var directory = WrittenSnapshot.StoreDirectoryIn(state);
        Assert.That(directory[0].Length, Is.EqualTo(directory[1].Length));
        const int entryBytes = sizeof(long) + sizeof(int);
        BinaryPrimitives.WriteInt64LittleEndian(state.AsSpan(sizeof(uint)), directory[1].At);
        BinaryPrimitives.WriteInt64LittleEndian(state.AsSpan(sizeof(uint) + entryBytes), directory[0].At);
        var changed = WrittenSnapshot.ChunkedFrom(state, ChunkBytes);
        var full = Assert.Throws<ByteFormatException>(
            () => WrittenSnapshot.ReadBack(changed, MaxChunkBytes, MaxUncompressedBytes));
        using var loading = new SnapshotHost();
        var world = loading.Build(new PairedStoresModule());

        var shortcut = Assert.Throws<ByteFormatException>(
            () => JsonOf(changed, world, "a:first", Limits.FirstPage));

        Assert.That(shortcut.Message, Is.EqualTo(full.Message));
    }

    [Test]
    public void WriteFrom_ContiguousStoreDirectoryWithWrongLength_RefusesWithTheFullReadersError()
    {
        using var saving = new SnapshotHost();
        var live = saving.Build(new PairedStoresModule());
        var state = WrittenSnapshot.Uncompressed(WrittenSnapshot.BytesOf(live, ChunkBytes));
        var directory = WrittenSnapshot.StoreDirectoryIn(state);
        const int entryBytes = sizeof(long) + sizeof(int);
        BinaryPrimitives.WriteInt32LittleEndian(
            state.AsSpan(sizeof(uint) + sizeof(long)), directory[0].Length + 1);
        BinaryPrimitives.WriteInt64LittleEndian(
            state.AsSpan(sizeof(uint) + entryBytes), directory[1].At + 1);
        BinaryPrimitives.WriteInt32LittleEndian(
            state.AsSpan(sizeof(uint) + entryBytes + sizeof(long)), directory[1].Length - 1);
        var changed = WrittenSnapshot.ChunkedFrom(state, ChunkBytes);
        var full = Assert.Throws<ByteFormatException>(
            () => WrittenSnapshot.ReadBack(changed, MaxChunkBytes, MaxUncompressedBytes));
        using var loading = new SnapshotHost();
        var world = loading.Build(new PairedStoresModule());

        var shortcut = Assert.Throws<ByteFormatException>(
            () => JsonOf(changed, world, "a:first", Limits.FirstPage));

        Assert.That(shortcut.Message, Is.EqualTo(full.Message));
    }

    private sealed class PairedStoresModule : IModule
    {
        public NamespacedId Id { get; } = new("a:paired");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
            builder.AddTableStore(new NamespacedId("a:first"), 2, typeof(long)).Write<long>(0)[0] = 11;
            builder.AddTableStore(new NamespacedId("a:second"), 2, typeof(long)).Write<long>(0)[0] = 22;
        }
    }

    private const int FewTicks = 4;
    private const int ChunkBytes = 4_096;
    private const int MaxChunkBytes = 1 << 20;
    private const int MaxUncompressedBytes = 1 << 24;

    /// <summary>Enough rows that the ledger spans many chunks, so a page of it is a small part of them.</summary>
    private const int ManyLedgerRows = 20_000;

    /// <summary>A cart of the saved world, and the component it holds: a query of an entity names these.</summary>
    private const string Cart = "0#1";

    private static readonly StateLimits Limits = StateLimits.Of(defaultPageSize: 2, largestPageSize: 100);

    // Every shape of the form, on each kind of store and on an entity: the shapes a page read answers from
    // the chunks of one store, and the ones it hands to the whole snapshot. The bug these catch is a page
    // read that puts other rows, other columns or other stores' bytes into the world than the rows the
    // answer names, which would make the two JSONs differ in a byte.
    [TestCase("a:ledger", TestName = "A page of a table store")]
    [TestCase("a:ledger/1", TestName = "One row of a table store")]
    [TestCase("a:ledger/1/0", TestName = "One field of one row")]
    [TestCase("a:ledger/3/1", TestName = "One field of a row past the page")]
    [TestCase("a:heights", TestName = "A page of a grid store")]
    [TestCase("a:heights/2", TestName = "One row of a grid store")]
    [TestCase(Cart, TestName = "Every component of an entity")]
    [TestCase("a:tons/" + Cart, TestName = "One component of an entity")]
    [TestCase("a:tons/" + Cart + "/0", TestName = "One field of one component")]
    public void WriteFrom_AQueryOfASnapshotOnDisk_GivesTheSameBytesAsTheLiveWorld(string query)
    {
        using var saving = new SnapshotHost();
        var live = Advanced(saving, new TradeModule());
        var bytes = WrittenSnapshot.BytesOf(live, ChunkBytes);
        using var loading = new SnapshotHost();

        var fromTheFile = JsonOf(bytes, loading.Build(new TradeModule()), query, Limits.FirstPage);

        Assert.That(fromTheFile, Is.EqualTo(JsonOf(live, query, Limits.FirstPage)));
    }

    // The rows of a page come back once each, in their order, however the pages are cut: a page that starts
    // part way into a store reads the rows at its own offset and not the store's first.
    [Test]
    public void WriteFrom_ThePagesOfATableStoreOfASnapshotOnDisk_GiveItsRowsOnceEachInOrder()
    {
        using var saving = new SnapshotHost();
        var bytes = WrittenSnapshot.BytesOf(Advanced(saving, new TradeModule()), ChunkBytes);
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule());

        var first = JsonOf(bytes, world, "a:ledger", StatePage.Of(Limits, from: 0, limit: 3));
        var rest = JsonOf(bytes, world, "a:ledger", StatePage.Of(Limits, from: 3, limit: 3));

        Assert.Multiple(() =>
        {
            Assert.That(first, Does.Contain("[400,").And.Contain("[402,"), "the rows of the first page");
            Assert.That(rest, Does.Contain("[403,").And.Not.Contain("[402,"), "the rows of the last page");
        });
    }

    /// <summary>
    /// A page read pays for the chunks its own rows sit in, so a store of many rows costs no more than a
    /// store of few: what it reads of a file is the chunk headers and a handful of chunks. The bug it
    /// catches is a query that decompresses the whole snapshot to answer one page of it.
    /// </summary>
    [Test]
    public void WriteFrom_APageOfAStoreOfManyRows_ReadsLittleMoreOfTheFileThanTheWholeSnapshotsHeaders()
    {
        using var saving = new SnapshotHost();
        var bytes = WrittenSnapshot.BytesOf(
            Advanced(saving, new TradeModule(ledgerRows: ManyLedgerRows)), ChunkBytes);
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule(ledgerRows: ManyLedgerRows));
        using var from = new MemoryStream(bytes);
        using var output = new MemoryStream();

        var read = SavedWorldStateJson.WriteFrom(
            from, MaxChunkBytes, MaxUncompressedBytes, world, QueryOf("a:ledger"), Limits.FirstPage, output);

        Assert.That(read, Is.LessThan(bytes.Length / 2), "the bytes of the file it read");
    }

    // The samples of a run are not in a snapshot, and a world built to read one holds its own sampler with
    // none: a page read refuses a series in the same words the whole snapshot's read does, and reads
    // nothing of the file for it.
    [Test]
    public void WriteFrom_AQueryOfAMetricSeries_IsRefusedSayingASnapshotHoldsNoSamples()
    {
        using var saving = new SnapshotHost();
        var bytes = WrittenSnapshot.BytesOf(Advanced(saving, new TradeModule()), ChunkBytes);
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule());

        var failure = Assert.Throws<ArgumentException>(
            () => JsonOf(bytes, world, "metric/a:posted", Limits.FirstPage));

        Assert.That(failure!.Message, Does.Contain("snapshot").And.Contain("samples"));
    }

    // A store the snapshot has not: the shortcut cannot take it, so the whole snapshot answers and refuses
    // it naming that store, as a query of a saved world always has.
    [Test]
    public void WriteFrom_AQueryNamingAStoreTheSnapshotHasNot_IsRefusedNamingThatStore()
    {
        using var saving = new SnapshotHost();
        var bytes = WrittenSnapshot.BytesOf(Advanced(saving, new TradeModule()), ChunkBytes);
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule());

        var failure = Assert.Throws<ArgumentException>(
            () => JsonOf(bytes, world, "a:missing", Limits.FirstPage));

        Assert.That(failure!.Message, Does.Contain("no store 'a:missing'"));
    }

    // A row outside the store, which a page read must not read bytes for: refused naming the store and its
    // rows, as the whole snapshot's read refuses it.
    [Test]
    public void WriteFrom_AQueryNamingARowTheStoreHasNot_IsRefusedNamingTheStoreAndItsRows()
    {
        using var saving = new SnapshotHost();
        var bytes = WrittenSnapshot.BytesOf(Advanced(saving, new TradeModule()), ChunkBytes);
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule());

        var failure = Assert.Throws<ArgumentOutOfRangeException>(
            () => JsonOf(bytes, world, "a:ledger/9", Limits.FirstPage));

        Assert.That(failure!.Message, Does.Contain("'a:ledger'").And.Contain("row 9").And.Contain("4 rows"));
    }

    // A page start past the end of the store is a page token the listing cannot take, whichever read
    // answers it.
    [Test]
    public void WriteFrom_APageStartingPastTheStoresLastRow_IsRefusedSayingTheStoreHasNoSuchRow()
    {
        using var saving = new SnapshotHost();
        var bytes = WrittenSnapshot.BytesOf(Advanced(saving, new TradeModule()), ChunkBytes);
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule());

        var failure = Assert.Throws<ArgumentOutOfRangeException>(
            () => JsonOf(bytes, world, "a:ledger", StatePage.Of(Limits, from: 9, limit: 2)));

        Assert.That(failure!.Message, Does.Contain("row 9").And.Contain("4"));
    }

    // A world of another shape than the snapshot's store: the page read holds the store's recorded length
    // to what a table of the world's shape writes, before it asks the file for a row.
    [Test]
    public void WriteFrom_IntoAWorldWhoseStoreIsOfAnotherShape_IsRefusedNamingTheStore()
    {
        using var saving = new SnapshotHost();
        var bytes = WrittenSnapshot.BytesOf(Advanced(saving, new TradeModule()), ChunkBytes);
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule(ledgerRows: TradeModule.LedgerRows + 1));

        var failure = Assert.Throws<ByteFormatException>(
            () => JsonOf(bytes, world, "a:ledger", Limits.FirstPage));

        Assert.That(failure!.Message, Does.Contain("a:ledger"));
    }

    // A chunk whose bytes were changed after it was written: the page read checks the hash of every chunk
    // it decompresses, so a damaged page is refused rather than answered with whatever came out.
    [Test]
    public void WriteFrom_APageInADamagedChunk_IsRefusedNamingTheChunksBytes()
    {
        using var saving = new SnapshotHost();
        var bytes = WrittenSnapshot.BytesOf(Advanced(saving, new TradeModule()), ChunkBytes);
        using var loading = new SnapshotHost();
        var world = loading.Build(new TradeModule());
        var damaged = WrittenSnapshot.WithABitFlippedAt(bytes, WrittenSnapshot.ChunkAt(bytes, index: 0).At);

        var failure = Assert.Throws<ByteFormatException>(
            () => JsonOf(damaged, world, "a:ledger", Limits.FirstPage));

        Assert.That(failure!.Message, Does.Contain("chunk"));
    }

    private static StateQuery QueryOf(string query)
    {
        Assert.That(StateQuery.ReasonItIsNotAQuery(query, out var parsed), Is.Null, query);

        return parsed;
    }

    private static string JsonOf(byte[] snapshot, World into, string query, StatePage page)
    {
        using var from = new MemoryStream(snapshot);
        using var output = new MemoryStream();
        _ = SavedWorldStateJson.WriteFrom(
            from, MaxChunkBytes, MaxUncompressedBytes, into, QueryOf(query), page, output);

        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static string JsonOf(World world, string query, StatePage page)
    {
        using var output = new MemoryStream();
        WorldStateJson.Write(world, QueryOf(query), page, output);

        return Encoding.UTF8.GetString(output.ToArray());
    }

    private static World Advanced(SnapshotHost host, TradeModule module)
    {
        var world = host.Build(module);
        for (var tick = 0; tick < FewTicks; tick++)
        {
            world.Advance();
        }

        return world;
    }
}
