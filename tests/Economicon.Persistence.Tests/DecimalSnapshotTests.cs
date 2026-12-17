// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using Economicon.Sim.Tests;
using NUnit.Framework;

namespace Economicon.Persistence.Tests;

/// <summary>
/// A world whose state is decimal, carried through a snapshot: the values nothing may normalise come back
/// with the bits and the hashes they went in with, taken in memory and read back from bytes
/// (work/m2-tier-a-stores/goal.md, "Saved and hashed as they lie").
/// </summary>
public class DecimalSnapshotTests
{
    /// <summary>Enough ticks that the world has spawned its drifting entities and written its columns again.</summary>
    private const int FewTicks = 3;

    [Test]
    public void RestoreInto_AWorldOfDecimalColumnsAndComponents_GivesEveryStoreTheSavedWorldsHash()
    {
        using var saving = new SnapshotHost();
        var saved = Drifted(saving);
        var snapshot = WorldSnapshot.Of(saved);
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new DriftModule());

        snapshot.RestoreInto(loaded);

        Assert.Multiple(() =>
        {
            Assert.That(
                WorldLook.HashesOfTheStores(loaded),
                Is.EqualTo(WorldLook.HashesOfTheStores(saved)),
                "every store's hash");
            Assert.That(
                WorldLook.HexOfTheStores(loaded), Is.EqualTo(WorldLook.HexOfTheStores(saved)), "every store's bytes");
        });
    }

    [Test]
    public void ReadFrom_TheBytesOfASnapshotOfDecimalColumnsAndComponents_RestoresEveryStoresHash()
    {
        using var saving = new SnapshotHost();
        var saved = Drifted(saving);
        var bytes = WrittenSnapshot.BytesOf(saved, chunkSizeBytes: 64);
        using var loading = new SnapshotHost();
        var loaded = loading.Build(new DriftModule());

        WrittenSnapshot.ReadBack(bytes, maxChunkBytes: 4096, maxUncompressedBytes: 65_536).RestoreInto(loaded);

        Assert.Multiple(() =>
        {
            Assert.That(
                WorldLook.HashesOfTheStores(loaded),
                Is.EqualTo(WorldLook.HashesOfTheStores(saved)),
                "every store's hash");
            Assert.That(
                WorldLook.HexOfTheStores(loaded), Is.EqualTo(WorldLook.HexOfTheStores(saved)), "every store's bytes");
        });
    }

    // The bytes a snapshot carries are the values' own bits, so a save that normalised a zero's sign or a
    // NaN's payload would show here even if it normalised them on both sides of the round trip.
    [Test]
    public void Of_AWorldOfDecimalColumnsAndComponents_HoldsTheValuesBitsLittleEndian()
    {
        using var saving = new SnapshotHost();
        var saved = Drifted(saving);

        var hex = WorldLook.HexOfTheStores(WorldSnapshot.Of(saved));

        Assert.Multiple(() =>
        {
            Assert.That(
                Store(hex, DriftModule.DriftId),
                Does.EndWith(SpecialDecimals.Binary64Hex + SpecialDecimals.Binary32Hex),
                "the table store's columns");
            Assert.That(Store(hex, DriftModule.RateId), Does.EndWith(SpecialDecimals.Binary64Hex), "the wide component");
            Assert.That(
                Store(hex, DriftModule.NarrowRateId), Does.EndWith(SpecialDecimals.Binary32Hex), "the narrow component");
        });
    }

    private static World Drifted(SnapshotHost host)
    {
        var world = host.Build(new DriftModule());
        for (var tick = 0; tick < FewTicks; tick++)
        {
            world.Advance();
        }

        return world;
    }

    private static string Store(string[] hex, Economicon.Core.NamespacedId id) =>
        hex.Single(line => line.StartsWith(id + " ", StringComparison.Ordinal));
}
