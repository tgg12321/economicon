// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Persistence;

namespace Economicon.Cli;

/// <summary>
/// What <c>econ inspect &lt;snapshot&gt;</c> prints with <c>--json</c> when it was given no query: the tick
/// the saved world would run next, how many bytes of state it holds, and its three lists - its stores, its
/// chunks and its ID table's sections. Each list is a page at most, with what it holds in all beside it
/// (.claude/rules/visibility.md); the file's own path is left out, so the same snapshot summarizes the same
/// wherever it was read from.
/// </summary>
internal sealed record SnapshotReport(
    long Tick,
    int UncompressedBytes,
    StateListing<SummarizedStore> Stores,
    StateListing<int> Chunks,
    StateListing<SummarizedIdSection> IdSections)
{
    /// <summary>
    /// The summary as a report, with each of its lists cut to the <paramref name="limit"/> entries that
    /// follow the first <paramref name="from"/>. A page starting past the end of a list lists nothing of it
    /// rather than refusing the whole summary: the three lists have three different lengths.
    /// </summary>
    public static SnapshotReport Of(SnapshotSummary summary, int from, int limit)
    {
        ArgumentNullException.ThrowIfNull(summary);

        var stores = new List<SummarizedStore>();
        for (var at = from; at < summary.StoreCount && stores.Count < limit; at++)
        {
            stores.Add(new(
                summary.StoreIdAt(at).ToString(),
                summary.StoreByteCountAt(at),
                StoreHashReport.Text(summary.StoreHashAt(at))));
        }

        var chunks = new List<int>();
        for (var at = from; at < summary.ChunkCount && chunks.Count < limit; at++)
        {
            chunks.Add(summary.ChunkByteCountAt(at));
        }

        var sections = new List<SummarizedIdSection>();
        for (var at = from; at < summary.Ids.SectionCount && sections.Count < limit; at++)
        {
            var section = summary.Ids.SectionAt(at);
            sections.Add(new(section.Id.ToString(), section.Count));
        }

        return new(
            summary.Tick,
            summary.UncompressedByteCount,
            new(summary.StoreCount, from, limit, stores),
            new(summary.ChunkCount, from, limit, chunks),
            new(summary.Ids.SectionCount, from, limit, sections));
    }
}
