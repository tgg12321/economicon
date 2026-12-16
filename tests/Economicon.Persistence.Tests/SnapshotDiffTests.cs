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

    private static StateDifferences Diff(byte[] first, byte[] second, World firstWorld, World secondWorld) =>
        SavedWorldStateDiff.Between(
            new MemoryStream(first),
            new MemoryStream(second),
            MaxChunkBytes,
            MaxUncompressedBytes,
            firstWorld,
            secondWorld,
            Limits.FirstPage);

    private static World Advanced(SnapshotHost host, params IReadOnlyList<IModule> modules)
    {
        var world = host.Build(modules);
        for (var tick = 0; tick < FewTicks; tick++)
        {
            world.Advance();
        }

        return world;
    }
}
