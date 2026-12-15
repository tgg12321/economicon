// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>A restore reports the same history whatever the world ran before it was restored.</summary>
public class RestoredHashTrailTests
{
    private const int SavedAt = 10;
    private const int AbandonedAt = 20;
    private const int RunTo = 30;

    [TestCase(false, 1)]
    [TestCase(true, 1)]
    [TestCase(false, 4)]
    [TestCase(true, 4)]
    public void RestoreInto_AWorldPastTheSavedTick_ReportsTheSameHistoryAsAFreshRestore(
        bool fromBytes, int checkpointInterval)
    {
        using var saving = new SnapshotHost(checkpointInterval: checkpointInterval, hashTickCapacity: 8);
        using var loading = new SnapshotHost(checkpointInterval: checkpointInterval, hashTickCapacity: 8);
        using var freshLoading = new SnapshotHost(checkpointInterval: checkpointInterval, hashTickCapacity: 8);
        var source = saving.Build(new TradeModule());
        AdvanceTo(source, SavedAt);
        var saved = SavedState(source, fromBytes);
        var expectedHash = source.StateHashNow();
        var world = loading.Build(new TradeModule());
        AdvanceTo(world, AbandonedAt);
        var fresh = freshLoading.Build(new TradeModule());

        world.Restore(saved);
        fresh.Restore(saved);

        Assert.Multiple(() =>
        {
            Assert.That(Entries(world), Is.EqualTo(Entries(fresh)));
            Assert.That(world.HashTrail.Count, Is.Zero);
            Assert.That(world.FinalStateHash(), Is.EqualTo(expectedHash));
            Assert.That(fresh.FinalStateHash(), Is.EqualTo(expectedHash));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Advance_AfterRestoringAPreviouslyRunWorld_MatchesAFreshRestoresTrailAtEveryTick(bool fromBytes)
    {
        using var saving = new SnapshotHost(hashTickCapacity: 8);
        using var loading = new SnapshotHost(hashTickCapacity: 8);
        using var freshLoading = new SnapshotHost(hashTickCapacity: 8);
        var source = saving.Build(new TradeModule());
        AdvanceTo(source, SavedAt);
        var saved = SavedState(source, fromBytes);
        var world = loading.Build(new TradeModule());
        AdvanceTo(world, AbandonedAt);
        var fresh = freshLoading.Build(new TradeModule());
        world.Restore(saved);
        fresh.Restore(saved);

        var actual = ContinueTo(world, RunTo);
        var expected = ContinueTo(fresh, RunTo);

        Assert.Multiple(() =>
        {
            Assert.That(actual, Is.EqualTo(expected));
            Assert.That(world.FinalStateHash(), Is.EqualTo(fresh.FinalStateHash()));
        });
    }

    [TestCase(false)]
    [TestCase(true)]
    public void RestoreInto_ARefusedState_LeavesTheTrailAndFinalStateHashUntouched(bool fromBytes)
    {
        using var saving = new SnapshotHost();
        using var loading = new SnapshotHost(hashTickCapacity: 8);
        var source = saving.Build(new TradeModule(ledgerRows: TradeModule.LedgerRows * 2));
        AdvanceTo(source, SavedAt);
        var saved = SavedState(source, fromBytes);
        var world = loading.Build(new TradeModule());
        AdvanceTo(world, AbandonedAt);
        var trail = Entries(world);
        var hash = world.FinalStateHash();

        Assert.Throws<ByteFormatException>(() => world.Restore(saved));

        Assert.Multiple(() =>
        {
            Assert.That(Entries(world), Is.EqualTo(trail));
            Assert.That(world.FinalStateHash(), Is.EqualTo(hash));
        });
    }

    private static ISavedWorldState SavedState(World world, bool fromBytes) =>
        fromBytes
            ? WrittenSnapshot.ReadBack(WrittenSnapshot.BytesOf(world, 1024), 1024, 1 << 20)
            : WorldSnapshot.Of(world);

    private static void AdvanceTo(World world, int tick)
    {
        while (world.Tick < tick)
        {
            world.Advance();
        }
    }

    private static HashTrailEntry[] Entries(World world)
    {
        var entries = new HashTrailEntry[world.HashTrail.Count];
        for (var at = 0; at < entries.Length; at++)
        {
            entries[at] = world.HashTrail[at];
        }

        return entries;
    }

    private static HashTrailEntry[][] ContinueTo(World world, int tick)
    {
        var history = new List<HashTrailEntry[]>();
        while (world.Tick < tick)
        {
            world.Advance();
            history.Add(Entries(world));
        }

        return [.. history];
    }
}
