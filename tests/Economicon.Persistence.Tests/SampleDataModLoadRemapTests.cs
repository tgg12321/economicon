// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Sim.Tests;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Persistence.Tests;

/// <summary>
/// What a load does with the commands a save's session was holding for ticks that have not come
/// (work/m3-save-pack-changes/goal.md, "Command log remapped"): their payloads were written as the saving run
/// numbered its content, so they are put on this run's numbering alongside the world's own references, before
/// the host is given the session back to play on with.
/// </summary>
public class SampleDataModLoadRemapTests
{
    private const int Rows = 3;

    /// <summary>The row of the stock store the session's command puts its thing in.</summary>
    private const int StockedRow = 1;

    /// <summary>How many ticks the world a save is written of has run.</summary>
    private const int FewTicks = 3;

    /// <summary>The pack the mod's own defs are under.</summary>
    private const string ModPack = "sample.mod";

    private static readonly NamespacedId StockId = new("remap:stock");

    private static readonly NamespacedId StockingId = new("remap:stocking");

    /// <summary>A def the mod moves the dense ID of, by dropping one whose name sorts before it.</summary>
    private static readonly NamespacedId Moved = new("sample:thing-swap");

    /// <summary>A def the mod brings in under its own pack, which a load of the base pack alone has not.</summary>
    private static readonly NamespacedId Added = new("sample.mod:thing-added");

    private static string ModFolder =>
        Path.Combine(AppContext.BaseDirectory, "samplepacks", "SampleDataMod", "pack");

    // A session hands its commands back to the host after the load, which submits them for the ticks they
    // were sent for. The bug this catches is a load that remaps the world's own references and gives the
    // session's commands back as they were written, so the first one to replay acts on whatever this run
    // gives the saving run's number.
    [Test]
    public void RestoreTheWorld_OfASaveWhoseSessionHoldsACommandForATickToCome_GivesItBackOnThisRunsNumbering()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        using var from = new LoadStream(ASaveWhoseSessionStocks(saved, SampleContent.ReferenceTo(saved, Moved)));
        using var intoHost = new SnapshotHost(defs: now, checksStoreAccess: false);
        var into = Built(intoHost, out var stock);
        var load = new SaveLoad(from, into, Saves.Limits);

        Assert.That(load.ReadTheSave(), Is.Null);
        var loaded = load.RestoreTheWorld();
        into.Submit(loaded.Session!.GetCommand(0));
        into.Advance();

        Assert.Multiple(() =>
        {
            Assert.That(
                SampleContent.SlotOf(now, Moved),
                Is.Not.EqualTo(SampleContent.SlotOf(saved, Moved)),
                "The two loads give the thing the same dense ID, so this test proves no remap.");
            Assert.That(into.RejectedCommandCount, Is.Zero);
            Assert.That(
                stock.Read<ContentRef>(0)[StockedRow],
                Is.EqualTo(SampleContent.ReferenceTo(now, Moved)));
        });
    }

    // A command the session holds is as much a reference to content as a store's bytes are, and a load that
    // cannot put it right must refuse rather than replay it against nothing. The bug this catches is a load
    // that weighs only the world's own references, letting a save through whose next command names a def no
    // pack loaded here holds.
    [Test]
    public void ReadTheSave_OfASaveWhoseSessionNeedsContentOfAPackThatIsGone_ListsItAsACommandsReference()
    {
        var saved = SampleContent.Of(BasePack.Folder, ModFolder);
        using var from = new LoadStream(ASaveWhoseSessionStocks(saved, SampleContent.ReferenceTo(saved, Added)));
        using var intoHost = new SnapshotHost(defs: SampleContent.Loaded(), checksStoreAccess: false);
        var load = new SaveLoad(from, Built(intoHost, out _), Saves.Limits);

        var missing = load.ReadTheSave();

        Assert.That(missing, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(missing!.Packs, Is.EqualTo(new[] { ModPack }));
            Assert.That(missing.Ids, Is.EqualTo(new[] { new MissingContentId(Added, 0, 1) }));
            Assert.That(missing.Reason, Does.Contain(ModPack).And.Contain("1 in commands"));
        });
    }

    [Test]
    public void RestoreTheWorld_WithContentInTheSavedTurn_RemapsItsPayload()
    {
        var saved = SampleContent.Loaded();
        var now = SampleContent.Of(BasePack.Folder, ModFolder);
        using var from = new LoadStream(ASaveWhoseSessionStocks(saved, SampleContent.ReferenceTo(saved, Moved), inTurn: true));
        using var host = new SnapshotHost(defs: now, checksStoreAccess: false);
        var load = new SaveLoad(from, Built(host, out _), Saves.Limits);
        Assert.That(load.ReadTheSave(), Is.Null);
        var turn = new ByteReader(load.RestoreTheWorld().Session!.Turn);
        turn.ReadByte("kind");
        turn.ReadInt64("tick");
        turn.ReadCount("count", 1, 24);
        turn.ReadUInt64("type");
        turn.ReadInt32("slot");
        turn.ReadInt64("sequence");
        var payload = turn.ReadBlock("payload", SnapshotHost.CommandPayloadByteLimit);
        var expected = new ByteWriter(limit: SnapshotHost.CommandPayloadByteLimit);
        Stocking.Write(expected, new Stocking(StockedRow, SampleContent.ReferenceTo(now, Moved)));
        Assert.That(SampleContent.SlotOf(now, Moved), Is.Not.EqualTo(SampleContent.SlotOf(saved, Moved)));
        Assert.That(payload.ToArray(), Is.EqualTo(expected.Written.ToArray()));
    }

    [Test]
    public void ReadTheSave_WithMissingContentInTheSavedTurn_RefusesAndCountsItsReference()
    {
        var saved = SampleContent.Of(BasePack.Folder, ModFolder);
        using var from = new LoadStream(ASaveWhoseSessionStocks(saved, SampleContent.ReferenceTo(saved, Added), inTurn: true));
        using var host = new SnapshotHost(defs: SampleContent.Loaded(), checksStoreAccess: false);
        var load = new SaveLoad(from, Built(host, out _), Saves.Limits);
        var missing = load.ReadTheSave();
        Assert.That(missing, Is.Not.Null);
        Assert.That(missing!.Ids, Is.EqualTo(new[] { new MissingContentId(Added, 0, 1) }));
        Assert.Throws<InvalidOperationException>(() => load.RestoreTheWorld());
    }

    /// <summary>
    /// A save of a world over <paramref name="defs"/> whose session holds one command for a tick that has not
    /// come, stocking <paramref name="good"/>: the payload as that run numbered its content.
    /// </summary>
    private static byte[] ASaveWhoseSessionStocks(DefDatabase defs, ContentRef good, bool inTurn = false)
    {
        using var host = new SnapshotHost(defs: defs, checksStoreAccess: false);
        var world = Built(host, out _);
        for (var tick = 0; tick < FewTicks; tick++)
        {
            world.Advance();
        }

        var payload = new ByteWriter(limit: SnapshotHost.CommandPayloadByteLimit);
        Stocking.Write(payload, new Stocking(StockedRow, good));
        var turn = new ByteWriter(limit: SnapshotHost.CommandPayloadByteLimit);
        if (inTurn)
        {
            turn.WriteByte(2);
            turn.WriteInt64(world.Tick);
            turn.WriteCount(1);
            turn.WriteUInt64(StockingId.Key);
            turn.WriteInt32(0);
            turn.WriteInt64(0);
            turn.WriteBlock(payload.Written);
        }

        var session = new SaveSession(Saves.NextSequencePerSlot, turn.Written);
        if (!inTurn)
        {
            session.Add(new Command(StockingId, playerSlot: 0, world.Tick, sequence: 0, payload.Written));
        }
        return Saves.BytesOf(
            WorldSnapshot.Of(world), Saves.ModulesOf(world), SavedStoreVersion.AllOf(world), session);
    }

    private static World Built(SnapshotHost host, out TableStore stock)
    {
        TableStore built = null!;
        var world = host.Build([new RegisteringModule("remap:stores", builder =>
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
}
