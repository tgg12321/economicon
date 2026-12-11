// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// One publication a reader took from a <see cref="PublicationHandover{T}"/>: the tick the sim copied it on
/// and the rows it copied. The rows live in a buffer the reader's side owns and stay the reader's until it
/// releases them (design section 4.2: rendering and UI read only these buffers).
/// </summary>
public readonly ref struct PublishedRows<T>(long tick, ReadOnlySpan<T> rows)
    where T : struct
{
    /// <summary>
    /// The tick the sim copied these rows on, or <see cref="PublicationHandover{T}.NothingPublished"/> for
    /// what a take that found nothing hands back.
    /// </summary>
    public long Tick { get; } = tick;

    /// <summary>The rows of the publication, in the order the sim copied them.</summary>
    public ReadOnlySpan<T> Rows { get; } = rows;
}
