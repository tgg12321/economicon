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
        var bytes = WrittenSnapshot.BytesOf(Advanced(saving, FewTicks), ChunkBytes);
        using var hosts = new DiffHosts();

        var differences = Diff(bytes, bytes, hosts);

        Assert.That(differences.Total, Is.Zero);
    }

    private static StateDifferences Diff(byte[] first, byte[] second, DiffHosts hosts) =>
        SavedWorldStateDiff.Between(
            new MemoryStream(first),
            new MemoryStream(second),
            MaxChunkBytes,
            MaxUncompressedBytes,
            hosts.First,
            hosts.Second,
            Limits.FirstPage);

    private static World Advanced(SnapshotHost host, int ticks)
    {
        var world = host.Build(new TradeModule());
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }

        return world;
    }

    /// <summary>The two worlds a diff restores into, each built from the modules its snapshot was taken from.</summary>
    private sealed class DiffHosts : IDisposable
    {
        private readonly SnapshotHost _first = new();
        private readonly SnapshotHost _second = new();

        public DiffHosts()
        {
            First = _first.Build(new TradeModule());
            Second = _second.Build(new TradeModule());
        }

        public World First { get; }

        public World Second { get; }

        public void Dispose()
        {
            _first.Dispose();
            _second.Dispose();
        }
    }
}
