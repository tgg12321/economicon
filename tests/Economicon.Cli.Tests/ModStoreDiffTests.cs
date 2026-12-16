// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Persistence;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a mod gets from a diff with no command line in it: two worlds of the mod's own modules, a snapshot
/// of each, and the engine's public comparison naming the store the two parted at by its <c>pack:name</c>
/// with the row and the field. No verb and no catalog of the binary takes part, so what passes here is what
/// a game or a mod reaches through the engine's API alone (goal.md, <c>A mod can use it</c>).
/// </summary>
[TestFixture]
internal sealed class ModStoreDiffTests
{
    private const int ChunkSizeBytes = 256;

    /// <summary>Room for the mod's small world, whose snapshot is a few kilobytes.</summary>
    private const int MostUncompressedBytes = 1 << 20;

    private const int FewTicks = 4;

    /// <summary>The lane the mod's own system does not fill, so an order down it is the one difference.</summary>
    private const int OtherLane = 1;

    /// <summary>How many crates that order sends, which is what the second state holds there.</summary>
    private const long OtherCrates = 7;

    /// <summary>The tick the order is submitted for, which the snapshotted ticks reach.</summary>
    private const long TheOrdersTick = 1;

    /// <summary>The page a mod that names no limit of its own gets, the size the engine's CLI pages at.</summary>
    private static readonly StateLimits TwentyARead = StateLimits.Of(defaultPageSize: 20, largestPageSize: 1_000);

    [Test]
    public void Between_TwoModWorldsPartedAtOneFieldOfAModStore_NamesTheStoreByItsPackAndNameTheRowAndTheField()
    {
        using var first = SnapshotOfTheModsWorld(ordering: false);
        using var second = SnapshotOfTheModsWorld(ordering: true);
        using var intoFirst = new ModWorld();
        using var intoSecond = new ModWorld();

        var differences = SavedWorldStateDiff.Between(
            first,
            second,
            ChunkSizeBytes,
            MostUncompressedBytes,
            intoFirst.World,
            intoSecond.World,
            TwentyARead.FirstPage);

        Assert.That(differences.Total, Is.EqualTo(1));
        var parted = differences[0];
        Assert.Multiple(() =>
        {
            Assert.That(parted.Store.ToString(), Is.EqualTo(DispatchModule.Desk.ToString()));
            Assert.That(parted.Store.ToString(), Is.EqualTo("testmod:desk"));
            Assert.That(parted.Row, Is.EqualTo(OtherLane));
            Assert.That(parted.Field, Is.EqualTo(DispatchModule.CratesColumn));
            Assert.That(parted.First, Is.EqualTo(StoredValue.OfAWholeNumber(0)));
            Assert.That(parted.Second, Is.EqualTo(StoredValue.OfAWholeNumber(OtherCrates)));
        });
    }

    // Four ticks of the mod's world, with the order down the other lane submitted first when the test asks
    // for it: every other store of the two worlds holds the same bytes, so the desk is the whole difference.
    private static MemoryStream SnapshotOfTheModsWorld(bool ordering)
    {
        using var world = new ModWorld();
        if (ordering)
        {
            world.Dispatch(TheOrdersTick, OtherLane, OtherCrates);
        }

        world.Advance(FewTicks);

        var written = new MemoryStream();
        WorldSnapshot.Of(world.World).WriteTo(written, ChunkSizeBytes);
        written.Position = 0;
        return written;
    }
}
