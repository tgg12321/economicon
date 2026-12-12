// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.IO.Hashing;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// The world's final state hash: the hashes its stores had when its latest hash tick closed, combined in the
/// trail's order into the one number two runs compare first (design section 6). Equal numbers say the two
/// worlds held the same stores' hashes at that tick; the trail then says where two worlds that differ split.
/// </summary>
public class WorldFinalStateHashTests
{
    private const string Ledger = "a:ledger";
    private const string Vault = "a:vault";

    // The bank's two and the world's own store of its entity IDs, which comes last in the trail's order.
    private const int StoresOfTheWorld = 3;

    // What the bank's system adds to the tick's number for each of its two stores, unless a test says other.
    private const long LedgerOffset = 1;
    private const long VaultOffset = 100;

    /// <summary>
    /// The number is not the engine's own invention: any xxHash3 tool reaches it from the store hashes the
    /// trail gives for the latest hash tick, each as eight little-endian bytes, in the trail's order. With a
    /// trail that keeps two hash ticks, four ticks leave the newest in the ring's last place and five in its
    /// first, so the newest tick is found wherever the ring has turned to.
    /// </summary>
    [TestCase(128, 3)]
    [TestCase(2, 4)]
    [TestCase(2, 5)]
    public void FinalStateHash_AfterSomeTicks_IsXxHash3OfTheLatestHashTicksStoreHashesInTheTrailsOrder(
        int hashTicks, int ticks)
    {
        using var host = new WorldHost(hashTicks: hashTicks);
        var world = host.Build([Bank()]);

        AdvanceTicks(world, ticks);

        Assert.That(world.FinalStateHash(), Is.EqualTo(HashOfTheLatestEntries(world, StoresOfTheWorld)));
    }

    [Test]
    public void FinalStateHash_OfTwoWorldsWithTheSameTrail_IsTheSame()
    {
        using var host = new WorldHost();
        using var otherHost = new WorldHost();
        var world = host.Build([Bank()]);
        var other = otherHost.Build([Bank()]);

        AdvanceTicks(world, 5);
        AdvanceTicks(other, 5);

        Assert.That(other.FinalStateHash(), Is.EqualTo(world.FinalStateHash()));
    }

    [Test]
    public void FinalStateHash_WhenOneStoresHashDiffers_Differs()
    {
        using var host = new WorldHost();
        using var otherHost = new WorldHost();
        var world = host.Build([Bank()]);
        var other = otherHost.Build([Bank(vaultOffset: VaultOffset + 1)]);

        AdvanceTicks(world, 5);
        AdvanceTicks(other, 5);

        Assert.That(other.FinalStateHash(), Is.Not.EqualTo(world.FinalStateHash()));
    }

    /// <summary>
    /// The order is part of the number. A store's ID is not in its hash, so two worlds whose two stores hold
    /// each other's values have the same two store hashes the other way round: a sum or an exclusive-or of
    /// them would call the two worlds equal.
    /// </summary>
    [Test]
    public void FinalStateHash_WhenTwoStoresHoldEachOthersValues_Differs()
    {
        using var host = new WorldHost();
        using var otherHost = new WorldHost();
        var world = host.Build([Bank()]);
        var other = otherHost.Build([Bank(ledgerOffset: VaultOffset, vaultOffset: LedgerOffset)]);

        AdvanceTicks(world, 5);
        AdvanceTicks(other, 5);

        Assert.That(other.HashTrail[other.HashTrail.Count - 2].Hash, Is.EqualTo(world.HashTrail[world.HashTrail.Count - 3].Hash));
        Assert.That(other.FinalStateHash(), Is.Not.EqualTo(world.FinalStateHash()));
    }

    /// <summary>
    /// With an interval of four, tick 4 is a hash tick and tick 5 is not: what tick 5 wrote is in no hash
    /// yet, so the number stays the one tick 4 left until the next hash tick closes.
    /// </summary>
    [Test]
    public void FinalStateHash_AfterATickThatIsNoHashTick_IsStillTheLatestHashTicks()
    {
        using var host = new WorldHost(checkpointInterval: 4);
        var world = host.Build([Bank()]);
        AdvanceTicks(world, 5);
        var afterTickFour = world.FinalStateHash();

        world.Advance();

        Assert.That(world.FinalStateHash(), Is.EqualTo(afterTickFour));
        Assert.That(afterTickFour, Is.EqualTo(HashOfTheLatestEntries(world, StoresOfTheWorld)));
    }

    [Test]
    public void FinalStateHash_OfAWorldThatHasClosedNoHashTick_FailsSayingSo()
    {
        using var host = new WorldHost();
        var world = host.Build([Bank()]);

        var failure = Assert.Throws<InvalidOperationException>(() => world.FinalStateHash());

        Assert.That(failure.Message, Does.Contain("no hash tick"));
    }

    [Test]
    public void FinalStateHash_OfAWorldWithNoModules_IsTheHashOfItsEntityIdStoresHashAlone()
    {
        using var host = new WorldHost();
        var world = host.Build([]);

        world.Advance();

        Assert.That(world.FinalStateHash(), Is.EqualTo(HashOfTheLatestEntries(world, stores: 1)));
    }

    [Test]
    public void StoreCount_OfAWorldsTrail_IsHowManyStoresEachHashTickHasAnEntryFor()
    {
        using var host = new WorldHost();
        using var emptyHost = new WorldHost();

        var world = host.Build([Bank()]);
        var empty = emptyHost.Build([]);

        Assert.That(world.HashTrail.StoreCount, Is.EqualTo(StoresOfTheWorld));
        Assert.That(empty.HashTrail.StoreCount, Is.EqualTo(1));
    }

    // A bank of a ledger and a vault whose one system writes both every tick: the tick's number plus the
    // store's own offset, so the two stores never hold the same value and every tick changes both hashes.
    private static StoresModule Bank(long ledgerOffset = LedgerOffset, long vaultOffset = VaultOffset) =>
        new("a:bank", [Ledger, Vault], made =>
        [
            StoresModule.System(
                "a:posting",
                tick =>
                {
                    made[0].Write<long>(StoresModule.Column)[0] = tick + ledgerOffset;
                    made[1].Write<long>(StoresModule.Column)[0] = tick + vaultOffset;
                },
                writes: [Ledger, Vault]),
        ]);

    // xxHash3, by the package itself, of the hashes the trail's last entries hold, each written out as eight
    // little-endian bytes: the number is worked out here from the trail's public read, not by the world.
    private static ulong HashOfTheLatestEntries(World world, int stores)
    {
        var bytes = new byte[stores * sizeof(ulong)];
        for (var store = 0; store < stores; store++)
        {
            var entry = world.HashTrail[world.HashTrail.Count - stores + store];
            BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(store * sizeof(ulong)), entry.Hash);
        }

        return XxHash3.HashToUInt64(bytes);
    }

    private static void AdvanceTicks(World world, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            world.Advance();
        }
    }
}
