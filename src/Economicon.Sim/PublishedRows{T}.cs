// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Sim;

/// <summary>
/// One publication a reader took from a <see cref="PublicationHandover{T}"/>: the tick the sim copied it on
/// and the rows it copied, and for a publication that opted into interpolation the same rows as the tick
/// before left them. The rows live in a buffer the reader's side owns and stay the reader's until it
/// releases them (design section 4.2: rendering and UI read only these buffers).
/// </summary>
public readonly ref struct PublishedRows<T>(
    long tick, ReadOnlySpan<T> rows, long previousTick, ReadOnlySpan<T> previous)
    where T : struct
{
    /// <summary>
    /// The tick the sim copied these rows on, or <see cref="PublicationHandover{T}.NothingPublished"/> for
    /// what a take that found nothing hands back.
    /// </summary>
    public long Tick { get; } = tick;

    /// <summary>The rows of the publication, in the order the sim copied them.</summary>
    public ReadOnlySpan<T> Rows { get; } = rows;

    /// <summary>
    /// The tick <see cref="Previous"/> was the current one on, which is
    /// <see cref="PublicationHandover{T}.NothingPublished"/> for a publication that did not opt into
    /// interpolation, and <see cref="Tick"/> itself for the first publication of a subscription, which has
    /// no earlier tick to blend from.
    /// </summary>
    public long PreviousTick { get; } = previousTick;

    /// <summary>
    /// What <see cref="PreviousTick"/> left in the same rows, row for row with <see cref="Rows"/>: what a
    /// frame between the two ticks blends from towards the current value (design section 4.2). Empty for a
    /// publication that did not opt into interpolation.
    /// </summary>
    public ReadOnlySpan<T> Previous { get; } = previous;
}
