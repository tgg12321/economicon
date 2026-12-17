// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;

namespace Economicon.Persistence;

/// <summary>
/// One <see cref="StateQuery"/> answered on a saved world, as the same JSON a running world of that state
/// gives: a page of a table store's rows, one row, one field, every component an entity is in, or one
/// component of one entity. A snapshot holds each store's byte form and no column types, and a grid's shape
/// is registration data in no byte of it, so the answer is read off a world built from the same modules with
/// the saved state restored into it, and written by the one writer a live world's answer goes through.
/// </summary>
/// <remarks>
/// <see cref="Write"/> works from a snapshot already read back in full, which costs the decompression of
/// every store whatever the query asked for: at the 32 MB of stores the engine's own autosave scenario holds,
/// a page cost 71 to 92 ms of the 100 ms a query has, nine tenths of it decompression
/// (work/m2-queries-watches/progress.md, T5). <see cref="WriteFrom"/> reads the snapshot itself and copies
/// back only the rows the page names, out of the chunks they sit in, so what it costs follows the page and
/// not the world (questions.md, Q26).
/// </remarks>
public static class SavedWorldStateJson
{
    /// <summary>Writes the answer to <paramref name="query"/>, read off <paramref name="saved"/>, as JSON.</summary>
    /// <param name="saved">The saved world to read, as the bounded reader read it back.</param>
    /// <param name="into">
    /// A world built from the modules the saved world was built from, between two of its ticks: the saved
    /// state is restored into it, so whatever it held is replaced.
    /// </param>
    /// <param name="query">What to read: see <see cref="StateQuery.Forms"/>, less a metric series.</param>
    /// <param name="page">Where a listing starts and how many rows or components it may hold.</param>
    /// <param name="output">Where the JSON is written.</param>
    /// <param name="asText">
    /// How a decimal number prints, which is the reader's own: see
    /// <see cref="WorldStateJson.Write(World, StateQuery, StatePage, Stream, DecimalNumberText?)"/>.
    /// </param>
    /// <exception cref="ArgumentException">
    /// The query names a metric series, which a snapshot does not hold; the saved world has no such store or
    /// live entity; the store is of the other kind to what the query names; or the entity is in no such
    /// component.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The store has no such row or column, the component no such field, or the listing nothing at the place
    /// the page starts at.
    /// </exception>
    /// <exception cref="ByteFormatException">
    /// <paramref name="into"/> is not a world of the saved world's stores, naming the store and what differs.
    /// </exception>
    public static void Write(
        SavedWorld saved,
        World into,
        StateQuery query,
        StatePage page,
        Stream output,
        DecimalNumberText? asText = null)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(into);
        RefuseASeries(query);
        saved.RestoreInto(into);
        WorldStateJson.Write(into, query, page, output, asText);
    }

    /// <summary>
    /// Writes the answer to <paramref name="query"/> read straight out of the snapshot in
    /// <paramref name="snapshot"/>, and gives how many of its bytes that took.
    /// </summary>
    /// <remarks>
    /// A page of a table store's rows is copied into <paramref name="into"/> by itself, which leaves that
    /// store holding the page's rows over whatever it held and every other store of the world untouched: the
    /// world is a place to read the answer from, not the saved world restored. Every other query - an entity,
    /// a component, a store the snapshot or the world has not, a row outside the store - is answered from the
    /// whole snapshot, restored as <see cref="Write"/> restores it and refused in the same words.
    /// </remarks>
    /// <param name="snapshot">The bytes, which may come from anyone, standing at the snapshot's version.</param>
    /// <param name="maxChunkBytes">The most uncompressed bytes the caller accepts in one chunk.</param>
    /// <param name="maxUncompressedBytes">The most uncompressed bytes the caller accepts in the snapshot.</param>
    /// <param name="into">A world built from the modules the saved world was built from, between two ticks.</param>
    /// <param name="query">What to read: see <see cref="StateQuery.Forms"/>, less a metric series.</param>
    /// <param name="page">Where a listing starts and how many rows or components it may hold.</param>
    /// <param name="output">Where the JSON is written.</param>
    /// <param name="asText">
    /// How a decimal number prints, which is the reader's own: see
    /// <see cref="WorldStateJson.Write(World, StateQuery, StatePage, Stream, DecimalNumberText?)"/>.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="snapshot"/> or <paramref name="into"/> is null.</exception>
    /// <exception cref="ArgumentException">
    /// The query names a metric series, which a snapshot does not hold; the saved world has no such store or
    /// live entity; the store is of the other kind to what the query names; or the entity is in no such
    /// component.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="maxChunkBytes"/> is not a chunk size a snapshot can be written at,
    /// <paramref name="maxUncompressedBytes"/> is negative or longer than an array can be, the store has no
    /// such row or column, the component no such field, or the listing nothing at the place the page starts at.
    /// </exception>
    /// <exception cref="ByteFormatException">
    /// The bytes are not a snapshot of this form, or <paramref name="into"/> is not a world of the store the
    /// query names, naming what differs.
    /// </exception>
    public static long WriteFrom(
        Stream snapshot,
        int maxChunkBytes,
        int maxUncompressedBytes,
        World into,
        StateQuery query,
        StatePage page,
        Stream output,
        DecimalNumberText? asText = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(into);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxChunkBytes, SnapshotChunks.SmallestChunkBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxChunkBytes, SnapshotChunks.LargestChunkBytes);
        ArgumentOutOfRangeException.ThrowIfNegative(maxUncompressedBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxUncompressedBytes, Array.MaxLength);
        RefuseASeries(query);

        var began = snapshot.Position;
        var index = new SnapshotChunkIndex(snapshot, maxChunkBytes, maxUncompressedBytes);
        index.Read();
        if (ThePagesRowsAreIn(index, into, query, page))
        {
            WorldStateJson.Write(into, query, page, output, asText);
            return index.BytesRead;
        }

        snapshot.Position = began;
        Write(SavedWorld.ReadFrom(snapshot, maxChunkBytes, maxUncompressedBytes), into, query, page, output, asText);
        return index.BytesRead + (snapshot.Position - began);
    }

    // The sampler of the world reading the snapshot has the series the modules registered and none of the
    // saved run's samples, so answering from it would report an empty series as the snapshot's own.
    private static void RefuseASeries(StateQuery query)
    {
        if (query.Shape == StateQueryShape.Series)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"Query '{query}' cannot be answered: a snapshot holds the world's stores and not the samples of the run it was taken from, so a metric series is read on a running world."),
                nameof(query));
        }
    }

    // The rows the page names, copied into the world's own store out of the chunks of the snapshot they sit
    // in. False when the snapshot or the world cannot answer the query this way, which leaves it to the read
    // of the whole snapshot: everything the directory says is then checked against the stores themselves.
    private static bool ThePagesRowsAreIn(
        SnapshotChunkIndex index, World into, StateQuery query, StatePage page)
    {
        if (query.NamesAnEntity
            || SnapshotOpening.ReadFrom(index) is not { } opening
            || !opening.Stores.TryGetDenseId(query.Id, out var dense)
            || !SavedWorld.StoreDirectoryIsChecked(index, opening, dense)
            || WorldState.WhatAnswers(into, query, page.Size, out _) is not TableStore table
            || !TheRowsOf(query, page, table, out var from, out var count))
        {
            return false;
        }

        var store = opening.Directory[dense];
        table.ReadRowsOfBytes(from, count, store.Length, (at, bytes) => index.CopyRange(store.At + at, bytes));
        return true;
    }

    // Where in the store the answer's rows begin and how many of them it holds: the page's own for a listing,
    // and the one row a query of a row or a field names. False when that is no row of the store, which is a
    // refusal rather than an answer.
    private static bool TheRowsOf(
        StateQuery query, StatePage page, TableStore table, out int from, out int count)
    {
        var listing = query.Shape == StateQueryShape.Store;
        from = listing ? page.From : query.Row;
        count = listing ? (int)DMath.Min(page.Size, (long)table.RowCount - from) : 1;
        return from >= 0 && from < table.RowCount && count > 0;
    }
}
