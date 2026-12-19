// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// Two snapshots compared field by field: every store they both have is walked row by row and entity by
/// entity, a store only one of them has is listed as such, and what comes back is the page of differences the
/// caller asked for with how many there are in all.
/// </summary>
/// <remarks>
/// A snapshot holds each store's byte form and no column types, and a component's field types are
/// registration data in no byte of it, so a difference can only be named by reading both states off worlds
/// built from the same modules, the way a query of a snapshot is answered
/// (<see cref="SavedWorldStateJson"/>). The bytes are still what says whether a store differs at all: two
/// stores whose byte forms and content name tables are equal hold the same state in every field, so the
/// walk skips them, which is why a diff of two runs that parted at one store costs little more than reading
/// both snapshots.
/// </remarks>
public static class SavedWorldStateDiff
{
    /// <summary>Lists how the state in <paramref name="first"/> differs from the state in <paramref name="second"/>.</summary>
    /// <param name="first">The bytes of the first snapshot, which may come from anyone.</param>
    /// <param name="second">The bytes of the second snapshot, which may come from anyone.</param>
    /// <param name="maxChunkBytes">The most uncompressed bytes the caller accepts in one chunk.</param>
    /// <param name="maxUncompressedBytes">The most uncompressed bytes the caller accepts in one snapshot.</param>
    /// <param name="firstWorld">
    /// A world built from the modules the first snapshot's world was built from, between two of its ticks:
    /// the saved state is restored into it, so whatever it held is replaced.
    /// </param>
    /// <param name="secondWorld">The same for the second snapshot. It must be a second world, not the first.</param>
    /// <param name="page">Where the listing of differences starts and how many it may hold.</param>
    /// <exception cref="ArgumentNullException">A stream or a world is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="secondWorld"/> is <paramref name="firstWorld"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="maxChunkBytes"/> is not a chunk size a snapshot can be written at,
    /// <paramref name="maxUncompressedBytes"/> is negative or longer than an array can be, or there is no
    /// difference at the place the page starts at.
    /// </exception>
    /// <exception cref="ByteFormatException">
    /// The bytes of either snapshot are not a snapshot of this form, or a world is not a world of its
    /// snapshot's stores, naming what differs.
    /// </exception>
    public static StateDifferences Between(
        Stream first,
        Stream second,
        int maxChunkBytes,
        int maxUncompressedBytes,
        World firstWorld,
        World secondWorld,
        StatePage page)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxChunkBytes, SnapshotChunks.SmallestChunkBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxChunkBytes, SnapshotChunks.LargestChunkBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maxUncompressedBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxUncompressedBytes, Array.MaxLength);

        return Between(
            SavedWorld.ReadFrom(first, maxChunkBytes, maxUncompressedBytes),
            SavedWorld.ReadFrom(second, maxChunkBytes, maxUncompressedBytes),
            firstWorld,
            secondWorld,
            page);
    }

    /// <summary>
    /// Lists how the state in <paramref name="first"/> differs from the state in <paramref name="second"/>,
    /// where both snapshots have already been read. A caller that has to read a snapshot before it can build
    /// the world its state goes into reads each file once this way.
    /// </summary>
    /// <param name="first">The first snapshot, read from bytes that may come from anyone.</param>
    /// <param name="second">The second snapshot, read from bytes that may come from anyone.</param>
    /// <param name="firstWorld">
    /// A world built from the modules the first snapshot's world was built from, between two of its ticks:
    /// the saved state is restored into it, so whatever it held is replaced.
    /// </param>
    /// <param name="secondWorld">The same for the second snapshot. It must be a second world, not the first.</param>
    /// <param name="page">Where the listing of differences starts and how many it may hold.</param>
    /// <exception cref="ArgumentNullException">A snapshot or a world is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="secondWorld"/> is <paramref name="firstWorld"/>.</exception>
    /// <exception cref="ByteFormatException">
    /// A world is not a world of its snapshot's stores, naming what differs.
    /// </exception>
    public static StateDifferences Between(
        SavedWorld first, SavedWorld second, World firstWorld, World secondWorld, StatePage page)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        ArgumentNullException.ThrowIfNull(firstWorld);
        ArgumentNullException.ThrowIfNull(secondWorld);
        if (ReferenceEquals(firstWorld, secondWorld))
        {
            throw new ArgumentException(
                "A diff restores a state into each world, so the two states need two worlds.",
                nameof(secondWorld));
        }

        first.RestoreInto(firstWorld);
        second.RestoreInto(secondWorld);

        var differences = StateDifferences.On(page);
        Walk(
            first,
            second,
            new Restored(
                firstWorld,
                secondWorld,
                RestoredContentNames.Of(((ISavedWorldState)first).ContentNames, firstWorld),
                RestoredContentNames.Of(((ISavedWorldState)second).ContentNames, secondWorld)),
            differences);
        return differences;
    }

    // Both store lists are in ordinal ID order, so one walk over the two of them pairs the stores they share
    // and names the ones only one snapshot has, without sorting or a lookup table.
    private static void Walk(
        ISavedWorldState first, ISavedWorldState second, Restored restored, StateDifferences into)
    {
        var sameNames = SameContentNames(first.ContentNames, second.ContentNames);
        int at = 0, other = 0;
        while (at < first.StoreCount || other < second.StoreCount)
        {
            var order = TheOrderOf(first, at, second, other);
            if (order < 0)
            {
                into.Add(StateDifference.OfAStoreOnlyIn(first.StoreIdAt(at++), StateDifferenceSide.TheFirst));
            }
            else if (order > 0)
            {
                into.Add(StateDifference.OfAStoreOnlyIn(second.StoreIdAt(other++), StateDifferenceSide.TheSecond));
            }
            else
            {
                Compare(first, at++, second, other++, restored, into, sameNames);
            }
        }
    }

    // Which of the two stores the walk is at comes first in ordinal ID order. A list that has run out comes
    // last, so the stores left in the other one are named as only it has them.
    private static int TheOrderOf(ISavedWorldState first, int at, ISavedWorldState second, int other)
    {
        if (at == first.StoreCount)
        {
            return 1;
        }

        return other == second.StoreCount ? -1 : first.StoreIdAt(at).CompareTo(second.StoreIdAt(other));
    }

    // The bytes say whether the two stores differ at all; the restored worlds say in which field, since the
    // snapshot carries no column or field types. A store the field walk cannot name is listed as one whose
    // form differs, so a difference is never dropped.
    private static void Compare(
        ISavedWorldState first,
        int at,
        ISavedWorldState second,
        int other,
        Restored restored,
        StateDifferences into,
        bool sameNames)
    {
        var sameBytes = first.StoreBytesAt(at).SequenceEqual(second.StoreBytesAt(other));
        if (sameBytes && sameNames)
        {
            return;
        }

        var id = first.StoreIdAt(at);
        var named = into.Total;
        var renumbered = WorldStateDiff.Between(
            restored.First, restored.Second, id, into, restored.FirstNames, restored.SecondNames);

        // Bytes that differ where no field does are a store's own difference, except where the two states
        // number the same content differently: then the numbers in the bytes differ and the state they stand
        // for does not, which is the whole point of comparing references by name.
        if (!sameBytes && into.Total == named && !renumbered)
        {
            into.Add(StateDifference.OfAStoreWhoseFormDiffers(id));
        }
    }

    private static bool SameContentNames(IdTableSection? first, IdTableSection? second)
    {
        if (ReferenceEquals(first, second))
        {
            return true;
        }

        if (first is null || second is null || first.Count != second.Count)
        {
            return false;
        }

        for (var at = 0; at < first.Count; at++)
        {
            if (first.DenseIdAt(at) != second.DenseIdAt(at) || first.NameAt(at) != second.NameAt(at))
            {
                return false;
            }
        }

        return true;
    }

    // The two worlds the two states were restored into and what each state named its content by, carried
    // together because every store of the walk is compared against all four.
    private sealed record Restored(
        World First, World Second, RestoredContentNames FirstNames, RestoredContentNames SecondNames);
}
