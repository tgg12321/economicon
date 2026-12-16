// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// Two snapshots compared field by field (work/m2-diff-bisect/goal.md, "What a difference reads like"): each
/// difference names the store, the row or the entity, the field and both values; a store only one snapshot
/// has is listed as such; and two snapshots of the same world list nothing.
/// </summary>
public class SnapshotDiffTests
{
    private const int FewTicks = 4;

    /// <summary>Small enough that the snapshot of a trade world takes several chunks.</summary>
    private const int ChunkBytes = 64;

    private const int MaxChunkBytes = 4096;
    private const int MaxUncompressedBytes = 1 << 20;

    /// <summary>What a test writes over one field, apart from anything the trade module writes.</summary>
    private const long ChangedTo = 99;

    /// <summary>Fewer rows than the trade module's ledger has, for a store of another form.</summary>
    private const int FewerRows = 2;

    /// <summary>The cart the trade module's system spawns in the world's first tick.</summary>
    private const string FirstCart = "0#1";

    /// <summary>The cart a world spawns after the trade module's own, in the slot after theirs.</summary>
    private const string LastCart = "3#1";

    /// <summary>Ticks enough for a cart spawned after the trade module's own to be removed again.</summary>
    private const int MoreTicks = 6;

    /// <summary>The tick a world spawns that cart in, after the trade module has spawned all of its own.</summary>
    private const int SpawnTick = 4;

    private static readonly StateLimits Limits = StateLimits.Of(defaultPageSize: 20, largestPageSize: 100);

    [Test]
    public void Between_TwoSnapshotsOfTheSameWorld_ListsNothing()
    {
        using var saving = new SnapshotHost();
        var bytes = WrittenSnapshot.BytesOf(Advanced(saving, new TradeModule()), ChunkBytes);
        using var first = new SnapshotHost();
        using var second = new SnapshotHost();

        var differences = Diff(
            bytes, bytes, first.Build(new TradeModule()), second.Build(new TradeModule()));

        Assert.That(differences.Total, Is.Zero);
    }

    [Test]
    public void Between_ASnapshotWhoseWorldHasAStoreTheOtherHasNot_ListsThatStoreAsOnlyInIt()
    {
        using var savingWithout = new SnapshotHost();
        using var savingWith = new SnapshotHost();
        var without = WrittenSnapshot.BytesOf(Advanced(savingWithout, new TradeModule()), ChunkBytes);
        var with = WrittenSnapshot.BytesOf(
            Advanced(savingWith, new TradeModule(), new ExtraStoreModule()), ChunkBytes);
        using var first = new SnapshotHost();
        using var second = new SnapshotHost();

        var differences = Diff(
            without,
            with,
            first.Build(new TradeModule()),
            second.Build(new TradeModule(), new ExtraStoreModule()));

        Assert.That(differences.Total, Is.EqualTo(1));
        Assert.That(differences[0].ToString(), Is.EqualTo("b:stock: only in the second"));
    }

    [Test]
    public void Between_ASnapshotWhoseTableStoreHoldsAnotherNumber_ListsThatRowAndColumn()
    {
        using var savingFirst = new SnapshotHost();
        using var savingSecond = new SnapshotHost();
        var first = WrittenSnapshot.BytesOf(Posted(savingFirst, amount: 0), ChunkBytes);
        var second = WrittenSnapshot.BytesOf(Posted(savingSecond, ChangedTo), ChunkBytes);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var differences = Diff(first, second, firstHost.Build(LedgerByCommand()), secondHost.Build(LedgerByCommand()));

        Assert.That(differences.Total, Is.EqualTo(1));
        Assert.That(differences[0].ToString(), Is.EqualTo("a:ledger row 0 field 0: 0 and 99"));
    }

    [Test]
    public void Between_ASnapshotWhoseTableStoreHasFewerRows_ListsThatStoreAsHeldInAnotherForm()
    {
        using var savingWide = new SnapshotHost();
        using var savingNarrow = new SnapshotHost();
        var wide = WrittenSnapshot.BytesOf(Advanced(savingWide, new TradeModule()), ChunkBytes);
        var narrow = WrittenSnapshot.BytesOf(Advanced(savingNarrow, Narrow()), ChunkBytes);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var differences = Diff(wide, narrow, firstHost.Build(new TradeModule()), secondHost.Build(Narrow()));

        Assert.That(differences.Total, Is.EqualTo(1));
        Assert.That(differences[0].ToString(), Is.EqualTo("a:ledger: held in another form"));
    }

    [Test]
    public void Between_ASnapshotWhoseTableStoreHoldsAnotherColumnType_ListsThatStoreAsHeldInAnotherForm()
    {
        using var savingFirst = new SnapshotHost();
        using var savingSecond = new SnapshotHost();
        var first = WrittenSnapshot.BytesOf(Posted(savingFirst, amount: 0), ChunkBytes);
        var second = WrittenSnapshot.BytesOf(Posted(savingSecond, ChangedTo, typeof(long)), ChunkBytes);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var differences = Diff(
            first,
            second,
            firstHost.Build(LedgerByCommand()),
            secondHost.Build(LedgerByCommand(typeof(long))));

        Assert.That(differences.Total, Is.EqualTo(1));
        Assert.That(differences[0].ToString(), Is.EqualTo("a:ledger: held in another form"));
    }

    [Test]
    public void Between_ASnapshotWhoseComponentHoldsAnotherNumber_ListsThatEntityAndField()
    {
        using var savingPlain = new SnapshotHost();
        using var savingRetonned = new SnapshotHost();
        var plain = WrittenSnapshot.BytesOf(Advanced(savingPlain, new TradeModule()), ChunkBytes);
        var retonned = WrittenSnapshot.BytesOf(Retonned(savingRetonned, ChangedTo), ChunkBytes);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var differences = Diff(
            plain, retonned, firstHost.Build(new TradeModule()), secondHost.Build(new TradeModule()));

        Assert.That(differences.Total, Is.EqualTo(1));
        Assert.That(differences[0].ToString(), Is.EqualTo("a:tons entity 0#1 field 0: 10 and 99"));
    }

    [Test]
    public void Between_ASnapshotWhoseWorldSpawnedAnotherEntity_ListsThatEntityAsOnlyInIt()
    {
        using var savingPlain = new SnapshotHost();
        using var savingCarted = new SnapshotHost();
        var plain = WrittenSnapshot.BytesOf(Advanced(savingPlain, new TradeModule()), ChunkBytes);
        var carted = WrittenSnapshot.BytesOf(Carted(savingCarted, spawns: true), ChunkBytes);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var differences = Diff(
            plain, carted, firstHost.Build(new TradeModule()), secondHost.Build(new TradeModule()));

        Assert.That(
            Lines(differences),
            Is.EqualTo(new[]
            {
                "a:tons entity " + LastCart + ": only in the second",
                "engine:entity-ids entity " + LastCart + ": only in the second",
            }));
    }

    [Test]
    public void Between_ASnapshotWhoseWorldRemovedAnEntity_ListsThatEntityAsOnlyInTheOther()
    {
        using var savingPlain = new SnapshotHost();
        using var savingShorthanded = new SnapshotHost();
        var plain = WrittenSnapshot.BytesOf(Advanced(savingPlain, new TradeModule()), ChunkBytes);
        var shorthanded = WrittenSnapshot.BytesOf(Carted(savingShorthanded, spawns: false), ChunkBytes);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var differences = Diff(
            plain, shorthanded, firstHost.Build(new TradeModule()), secondHost.Build(new TradeModule()));

        Assert.That(
            Lines(differences),
            Is.EqualTo(new[]
            {
                "a:tons entity " + FirstCart + ": only in the first",
                "engine:entity-ids entity " + FirstCart + ": only in the first",
            }));
    }

    [Test]
    public void Between_ASnapshotWhoseWorldUsedAndFreedAnEntitySlot_ListsTheEntityIdStoreAsHeldInAnotherForm()
    {
        using var savingPlain = new SnapshotHost();
        using var savingRecarted = new SnapshotHost();
        var plain = WrittenSnapshot.BytesOf(
            Advanced(savingPlain.Build(new TradeModule()), MoreTicks), ChunkBytes);
        var recarted = WrittenSnapshot.BytesOf(CartedThenUncarted(savingRecarted), ChunkBytes);
        using var firstHost = new SnapshotHost();
        using var secondHost = new SnapshotHost();

        var differences = Diff(
            plain, recarted, firstHost.Build(new TradeModule()), secondHost.Build(new TradeModule()));

        Assert.That(differences.Total, Is.EqualTo(1));
        Assert.That(differences[0].ToString(), Is.EqualTo("engine:entity-ids: held in another form"));
    }

    private static StateDifferences Diff(byte[] first, byte[] second, World firstWorld, World secondWorld) =>
        SavedWorldStateDiff.Between(
            new MemoryStream(first),
            new MemoryStream(second),
            MaxChunkBytes,
            MaxUncompressedBytes,
            firstWorld,
            secondWorld,
            Limits.FirstPage);

    private static World Advanced(SnapshotHost host, params IReadOnlyList<IModule> modules) =>
        Advanced(host.Build(modules));

    private static World Advanced(World world, int ticks = FewTicks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }

        return world;
    }

    /// <summary>
    /// The trade module with its system off the ledger, so the only number in the ledger is what a command
    /// posted: how two worlds of the same modules and the same ticks differ in exactly one field.
    /// <paramref name="rate"/> is the type of the ledger's second column, which a test varies to compare two
    /// stores of the same ID whose columns hold different types.
    /// </summary>
    private static TradeModule LedgerByCommand(Type? rate = null) =>
        new(ledgerRate: rate, leavesTheLedgerToCommands: true);

    /// <summary>The trade module with a shorter ledger: a world whose store of that ID has another form.</summary>
    private static TradeModule Narrow() => new(ledgerRows: FewerRows);

    /// <summary>
    /// A trade world whose first cart carries another number of tons: a world one component field apart from
    /// a plain trade world, which only a system may write.
    /// </summary>
    private static World Retonned(SnapshotHost host, long tons)
    {
        var trade = new TradeModule();
        var acting = new ActingModule((in SystemContext _) => Reton(trade.Tons, tons), TradeModule.TonsId);
        return Advanced(host.Build(trade, acting));
    }

    private static void Reton(Component<long> tons, long amount)
    {
        var cart = EntityId.Parse(FirstCart);
        if (tons.TryReadField(cart, TradeModule.Column, out _))
        {
            tons.Write(cart) = amount;
        }
    }

    private static World Posted(SnapshotHost host, long amount, Type? rate = null)
    {
        var world = host.Build(LedgerByCommand(rate));
        world.Submit(
            TradeModule.PostId, playerSlot: 0, targetTick: 0, sequence: 0, new Posting(0, amount), Posting.Write);
        return Advanced(world);
    }

    /// <summary>
    /// A trade world with one cart more or one cart fewer than a plain one: the acting module spawns or
    /// removes a cart in the last tick, after the trade module has spawned all of its own, so the carts both
    /// worlds hold sit in the same slots and the diff is the one entity.
    /// </summary>
    private static World Carted(SnapshotHost host, bool spawns)
    {
        var trade = new TradeModule();
        var acting = new ActingModule(
            (in SystemContext context) => Recart(context, trade, spawns), TradeModule.TonsId);
        return Advanced(host.Build(trade, acting));
    }

    private static void Recart(in SystemContext context, TradeModule trade, bool spawns)
    {
        if (context.Tick != FewTicks - 1)
        {
            return;
        }

        if (spawns)
        {
            context.Spawn(trade.Cart).Set(trade.Tons, ChangedTo);
        }
        else
        {
            context.Remove(EntityId.Parse(FirstCart));
        }
    }

    /// <summary>
    /// A trade world that spawned a cart after the trade module's own and removed it again, both after the
    /// module had spawned all of its own: a world holding the live entities a plain trade world holds, whose
    /// allocator differs in one dead slot's reuse counter and in the free slot that removal left behind. No
    /// field walk can name that, since a dead slot is nobody's entity, so only the stored bytes say the two
    /// worlds parted.
    /// </summary>
    private static World CartedThenUncarted(SnapshotHost host)
    {
        var trade = new TradeModule();
        var acting = new ActingModule(
            (in SystemContext context) => CartThenUncart(context, trade), TradeModule.TonsId);
        return Advanced(host.Build(trade, acting), MoreTicks);
    }

    private static void CartThenUncart(in SystemContext context, TradeModule trade)
    {
        if (context.Tick == SpawnTick)
        {
            context.Spawn(trade.Cart).Set(trade.Tons, ChangedTo);
        }
        else if (context.Tick == SpawnTick + 1)
        {
            context.Remove(EntityId.Parse(LastCart));
        }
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
