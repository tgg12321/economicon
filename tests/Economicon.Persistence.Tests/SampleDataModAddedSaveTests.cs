// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Sim.Tests;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A game saved over the sample base pack and played on with the sample data mod added
/// (work/m3-save-pack-changes/goal.md, "Save after a mod is added"): the whole way through the public load
/// call, with the mod reaching the load as one pack source among the others. The mod moves the dense ID of
/// content the save's state and its session both refer to, so every part of the load that puts a saved number
/// back on this run's numbering is exercised at once.
/// </summary>
public class SampleDataModAddedSaveTests
{
    private const int Rows = 4;

    /// <summary>The column of the stock store the references sit in; the other holds a plain number.</summary>
    private const int StockedColumn = 0;

    /// <summary>The row the session's first command stocks, and the row its second stocks.</summary>
    private const int FirstCommandRow = 1;
    private const int SecondCommandRow = 3;

    /// <summary>How many ticks the world a save is written of has run.</summary>
    private const int FewTicks = 3;

    /// <summary>Small enough that the snapshot of a stocking world takes several chunks.</summary>
    private const int ChunkBytes = 64;

    private const int MaxChunkBytes = 4096;
    private const int MaxUncompressedBytes = 1 << 20;

    private static readonly NamespacedId StockId = new("added:stock");

    private static readonly NamespacedId StockingId = new("added:stocking");

    /// <summary>A def the mod moves the dense ID of, by bringing in defs whose names sort before it.</summary>
    private static readonly NamespacedId Moved = new("sample:thing-swap");

    /// <summary>A def the mod brings in under its own pack: content the saving run could not have named.</summary>
    private static readonly NamespacedId OfTheMod = new("sample.mod:thing-added");

    /// <summary>What the stock store holds in the save, row by row, as the base pack names the content.</summary>
    private static readonly NamespacedId?[] Stocked =
    [
        new NamespacedId("sample:thing-parent"),
        null,
        Moved,
        null,
    ];

    /// <summary>The row of the stock store <see cref="Moved"/> sits in, in <see cref="Stocked"/>.</summary>
    private const int MovedRow = 2;

    /// <summary>What the two commands the session was holding stock, in the order it holds them.</summary>
    private static readonly NamespacedId[] StockedByTheCommands = [Moved, new NamespacedId("sample:thing-001")];

    private static readonly StateLimits Limits = StateLimits.Of(defaultPageSize: 20, largestPageSize: 100);

    private static string ModFolder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    // What the goal asks of a load after a mod is added: the state comes back naming the same content, not
    // the same numbers. The bug this catches is a load that restores the saved bytes as they lie, so every
    // reference in the save now names whatever this run gave the saving run's number.
    [Test]
    public void ReadAndRestore_OfABaseWorldsSaveWithTheDataModAdded_LeavesEveryReferenceOnTheContentItNamed()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        var save = ASaveOfAStockingWorld(saved);
        using var from = new LoadStream(save.Bytes);
        using var intoHost = new SnapshotHost(defs: now, checksStoreAccess: false);
        var into = Built(intoHost, out var stock);
        var load = new SaveLoad(from, into, Saves.Limits);

        Assert.That(load.ReadTheSave(), Is.Null);
        load.RestoreTheWorld();

        Assert.Multiple(() =>
        {
            Assert.That(
                SampleContent.SlotOf(now, Moved),
                Is.Not.EqualTo(SampleContent.SlotOf(saved, Moved)),
                "Adding the mod gives the thing the same dense ID, so this test proves no remap.");
            Assert.That(ReferencesIn(stock), Is.EqualTo(ReferencesTo(now, Stocked)));
            Assert.That(into.Tick, Is.EqualTo(FewTicks));
        });
    }

    // The same state read as content and not as bytes: what the save held and what the loaded world holds are
    // the same content, however differently the two runs number it. The bug this catches is a remap that
    // leaves a reference naming something else, which the diff by pack:name is what shows.
    [Test]
    public void Between_ABaseWorldsSaveAndTheWorldItLoadedIntoWithTheModAdded_ListsNoDifference()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        var save = ASaveOfAStockingWorld(saved);
        using var intoHost = new SnapshotHost(defs: now, checksStoreAccess: false);
        var into = Built(intoHost, out var stock);
        using var from = new LoadStream(save.Bytes);
        var load = new SaveLoad(from, into, Saves.Limits);
        Assert.That(load.ReadTheSave(), Is.Null);
        load.RestoreTheWorld();

        // Two snapshots whose bytes are equal are equal without a field ever being read by name, so the diff
        // below says nothing unless the load has put a different number in this row than the save holds.
        Assert.That(
            stock.Read<ContentRef>(StockedColumn)[MovedRow],
            Is.Not.EqualTo(SampleContent.ReferenceTo(saved, Moved)),
            "The load left the saving run's number in place, so the diff compares bytes and not names.");
        var loaded = WrittenSnapshot.BytesOf(into, ChunkBytes);

        using var savedHost = new SnapshotHost(defs: saved, checksStoreAccess: false);
        using var loadedHost = new SnapshotHost(defs: now, checksStoreAccess: false);
        var differences = SavedWorldStateDiff.Between(
            new MemoryStream(save.Snapshot),
            new MemoryStream(loaded),
            MaxChunkBytes,
            MaxUncompressedBytes,
            Built(savedHost, out _),
            Built(loadedHost, out _),
            Limits.FirstPage);

        Assert.That(Lines(differences), Is.Empty);
    }

    // The commands the session was holding for ticks that had not come are the rest of the save's references:
    // they were written as the saving run numbered its content and are played on this run's. The bug this
    // catches is a load that remaps the stores and hands the session's commands back as written, so the first
    // one to replay stocks whatever this run gives the saving run's number.
    [Test]
    public void Advance_AfterReplayingTheSessionsCommandsWithTheModAdded_StocksTheContentTheyNamed()
    {
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        var save = ASaveOfAStockingWorld(SampleContent.Loaded());
        using var from = new LoadStream(save.Bytes);
        using var intoHost = new SnapshotHost(defs: now, checksStoreAccess: false);
        var into = Built(intoHost, out var stock);
        var load = new SaveLoad(from, into, Saves.Limits);

        Assert.That(load.ReadTheSave(), Is.Null);
        var session = load.RestoreTheWorld().Session!;
        into.Submit(session.GetCommand(0));
        into.Submit(session.GetCommand(1));
        into.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(into.RejectedCommandCount, Is.Zero);
            Assert.That(
                stock.Read<ContentRef>(StockedColumn)[FirstCommandRow],
                Is.EqualTo(SampleContent.ReferenceTo(now, StockedByTheCommands[0])));
            Assert.That(
                stock.Read<ContentRef>(StockedColumn)[SecondCommandRow],
                Is.EqualTo(SampleContent.ReferenceTo(now, StockedByTheCommands[1])));
        });
    }

    // The world plays on as a world of the content this run loaded, the mod's own defs included: a save
    // written before the mod existed is not a world the mod's content is kept out of. The bug this catches is
    // a load that leaves the world on the saved run's content, where a command naming the mod's own def has
    // no number to be given.
    [Test]
    public void Advance_OfALoadedWorldCommandedToStockTheModsOwnContent_HoldsThatContent()
    {
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        var save = ASaveOfAStockingWorld(SampleContent.Loaded());
        using var from = new LoadStream(save.Bytes);
        using var intoHost = new SnapshotHost(defs: now, checksStoreAccess: false);
        var into = Built(intoHost, out var stock);
        var load = new SaveLoad(from, into, Saves.Limits);
        Assert.That(load.ReadTheSave(), Is.Null);
        load.RestoreTheWorld();

        into.Submit(ACommandStocking(into.Tick, sequence: 0, FirstCommandRow, ReferenceTo(now, OfTheMod)));
        into.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(into.RejectedCommandCount, Is.Zero);
            Assert.That(
                stock.Read<ContentRef>(StockedColumn)[FirstCommandRow],
                Is.EqualTo(SampleContent.ReferenceTo(now, OfTheMod)));
            Assert.That(
                stock.Read<ContentRef>(StockedColumn)[MovedRow],
                Is.EqualTo(SampleContent.ReferenceTo(now, Moved)),
                "The mod's own content took the number the save used, so the two are one thing in this world.");
            Assert.That(into.Tick, Is.EqualTo(FewTicks + 1));
        });
    }

    [Test]
    public void Between_IdenticalStoreBytesWithDifferentContentNames_ReportsTheNamedDifference()
    {
        var firstDefs = SampleContent.Loaded();
        var secondDefs = SampleContent.Of(BasePack.Folder, ModFolder);
        using var firstHost = new SnapshotHost(defs: firstDefs, checksStoreAccess: false);
        using var secondHost = new SnapshotHost(defs: secondDefs, checksStoreAccess: false);
        var first = Built(firstHost, out var firstStock);
        var second = Built(secondHost, out var secondStock);
        var reference = SampleContent.ReferenceTo(firstDefs, Moved);
        firstStock.Write<ContentRef>(StockedColumn)[MovedRow] = reference;
        secondStock.Write<ContentRef>(StockedColumn)[MovedRow] = reference;
        var differences = SavedWorldStateDiff.Between(
            new MemoryStream(WrittenSnapshot.BytesOf(first, ChunkBytes)),
            new MemoryStream(WrittenSnapshot.BytesOf(second, ChunkBytes)),
            MaxChunkBytes, MaxUncompressedBytes, first, second, Limits.FirstPage);
        Assert.That(differences.Total, Is.EqualTo(1));
        Assert.That(Lines(differences)[0], Does.Contain(Moved.ToString()));
    }

    /// <summary>The save of a stocking world, and the bare snapshot of the same world for a diff.</summary>
    private sealed record SaveOfAWorld(byte[] Bytes, byte[] Snapshot);

    /// <summary>
    /// A save of a world over <paramref name="defs"/> that has run its ticks with <see cref="Stocked"/> in
    /// its stock store, whose session holds the two commands of <see cref="StockedByTheCommands"/> for the
    /// tick that has not come: every reference in it numbered as that run numbered its content.
    /// </summary>
    private static SaveOfAWorld ASaveOfAStockingWorld(DefDatabase defs)
    {
        using var host = new SnapshotHost(defs: defs, checksStoreAccess: false);
        var world = Built(host, out var stock);
        var column = stock.Write<ContentRef>(StockedColumn);
        var stocked = ReferencesTo(defs, Stocked);
        for (var row = 0; row < stocked.Length; row++)
        {
            column[row] = stocked[row];
        }

        for (var tick = 0; tick < FewTicks; tick++)
        {
            world.Advance();
        }

        var session = new SaveSession(Saves.NextSequencePerSlot, []);
        session.Add(ACommandStocking(
            world.Tick, sequence: 0, FirstCommandRow, ReferenceTo(defs, StockedByTheCommands[0])));
        session.Add(ACommandStocking(
            world.Tick, sequence: 1, SecondCommandRow, ReferenceTo(defs, StockedByTheCommands[1])));
        return new SaveOfAWorld(
            Saves.BytesOf(
                WorldSnapshot.Of(world), Saves.ModulesOf(world), SavedStoreVersion.AllOf(world), session),
            WrittenSnapshot.BytesOf(world, ChunkBytes));
    }

    private static Command ACommandStocking(long targetTick, long sequence, int row, ContentRef good)
    {
        var payload = new ByteWriter(limit: SnapshotHost.CommandPayloadByteLimit);
        Stocking.Write(payload, new Stocking(row, good));
        return new Command(StockingId, playerSlot: 0, targetTick, sequence, payload.Written);
    }

    private static ContentRef ReferenceTo(DefDatabase defs, NamespacedId id) =>
        SampleContent.ReferenceTo(defs, id);

    /// <summary>
    /// <paramref name="names"/> as <paramref name="defs"/> numbers them, a row that names nothing holding
    /// no reference: what the stock store of a world over that content is expected to read back as.
    /// </summary>
    private static ContentRef[] ReferencesTo(DefDatabase defs, NamespacedId?[] names)
    {
        var references = new ContentRef[names.Length];
        for (var at = 0; at < references.Length; at++)
        {
            references[at] = names[at] is { } name ? ReferenceTo(defs, name) : ContentRef.None;
        }

        return references;
    }

    private static ContentRef[] ReferencesIn(TableStore stock)
    {
        var column = stock.Read<ContentRef>(StockedColumn);
        var references = new ContentRef[Rows];
        for (var row = 0; row < references.Length; row++)
        {
            references[row] = column[row];
        }

        return references;
    }

    private static World Built(SnapshotHost host, out TableStore stock)
    {
        TableStore built = null!;
        var world = host.Build([new RegisteringModule("added:stores", builder =>
        {
            built = builder.AddTableStore(StockId, Rows, typeof(ContentRef), typeof(long));
            var stocking = builder.AddAction(
                new ActionDeclaration<Stocking>(StockingId, new StockingAction(built, Rows))
                {
                    Writes = [StockId],
                });

            builder.AddCommandType(StockingId, stocking, Stocking.Read);
        })]);
        stock = built;
        return world;
    }

    private static string[] Lines(StateDifferences differences)
    {
        var lines = new string[differences.Count];
        for (var at = 0; at < lines.Length; at++)
        {
            lines[at] = differences[at].ToString();
        }

        return lines;
    }
}
