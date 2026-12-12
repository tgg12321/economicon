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
/// The whole snapshot is decompressed by the reader and every store's bytes are copied back into the world on
/// each call, so a reader that asks for page after page of a large store pays that each time. At the 32 MB of
/// stores the engine's own autosave scenario holds, a page cost 71 to 92 ms of the 100 ms a query has, nine
/// tenths of it decompression (work/m2-queries-watches/progress.md, T5, has the numbers and what reading only
/// the bytes a page needs would buy).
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
    public static void Write(SavedWorld saved, World into, StateQuery query, StatePage page, Stream output)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(into);
        if (query.Shape == StateQueryShape.Series)
        {
            // The sampler of the world reading the snapshot has the series the modules registered and none
            // of the saved run's samples, so answering from it would report an empty series as the
            // snapshot's own.
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"Query '{query}' cannot be answered: a snapshot holds the world's stores and not the samples of the run it was taken from, so a metric series is read on a running world."),
                nameof(query));
        }

        saved.RestoreInto(into);
        WorldStateJson.Write(into, query, page, output);
    }
}
