// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One publication from the sim's side: the copy of a tick's columns into the reader's rows, and the
/// hand-over that gives the reader the finished rows (design section 4.2). The sim copies each column the
/// publication names and then publishes, all inside the tick's <see cref="SystemPhase.Publish"/> on the sim
/// thread.
/// </summary>
/// <remarks>
/// The reader's <see cref="IPublicationWriter{T}"/> does the conversion out to the numbers a frame draws
/// from, so no float is named anywhere in this assembly (design section 5). A publication reads the sim's
/// values and writes only the reader's buffers: there is no way through it to write a store.
/// </remarks>
/// <typeparam name="T">The reader's own row, in whatever numbers it draws from.</typeparam>
public sealed class Publication<T> : Publication
    where T : struct
{
    // No column copied since the last publish, which is not a row count of 0: publishing then would hand
    // over whatever the buffer the sim is now filling still held.
    private const int NothingCopied = -1;

    private readonly PublicationHandover<T> _handover;
    private readonly IPublicationWriter<T> _writer;

    private int _rowCount = NothingCopied;

    /// <summary>
    /// Copies into <paramref name="handover"/>'s buffers through <paramref name="writer"/>, the reader's own
    /// code for turning the sim's values into its rows.
    /// </summary>
    public Publication(PublicationHandover<T> handover, IPublicationWriter<T> writer)
    {
        ArgumentNullException.ThrowIfNull(handover);
        ArgumentNullException.ThrowIfNull(writer);
        _handover = handover;
        _writer = writer;
    }

    internal override bool PreviousValues => _handover.PreviousValues;

    /// <summary>
    /// Copies one column of this tick's values into the rows the reader will take, converting them through
    /// the reader's writer. Every column of a publication has the row count the first one copied.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// A different number of values from the columns already copied for this tick.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// More values than a buffer of the hand-over holds.
    /// </exception>
    public override void Copy(int column, ReadOnlySpan<Fixed64> values) =>
        _writer.Write(column, values, this.RowsFor(values.Length));

    /// <summary>The same for a column of counts.</summary>
    /// <exception cref="ArgumentException">
    /// A different number of values from the columns already copied for this tick.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// More values than a buffer of the hand-over holds.
    /// </exception>
    public override void Copy(int column, ReadOnlySpan<long> values) =>
        _writer.Write(column, values, this.RowsFor(values.Length));

    /// <summary>
    /// Hands the rows the copies filled over as the publication of <paramref name="tick"/>, and starts the
    /// next one. Never waits (see <see cref="PublicationHandover{T}"/>).
    /// </summary>
    /// <exception cref="InvalidOperationException">No column was copied for this tick.</exception>
    public override void Publish(long tick)
    {
        if (_rowCount == NothingCopied)
        {
            throw new InvalidOperationException(
                "A publication copies no column of this tick, so there is nothing to hand over: the sim "
                + "copies every column a publication names before it publishes them.");
        }

        _handover.Publish(tick, _rowCount);
        _rowCount = NothingCopied;
    }

    internal override void Subscribed()
    {
        _rowCount = NothingCopied;
        _handover.StartsAfresh();
    }

    // The rows one column writes into: as many as it has values, in the buffer the sim is filling. A column
    // of another length would leave part of a row from this tick and part from an older one, so it is
    // refused rather than published.
    private Span<T> RowsFor(int rowCount)
    {
        if (_rowCount != NothingCopied && rowCount != _rowCount)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"A column of {rowCount} values does not belong to a publication of {_rowCount} rows: ")
                + "every column of one publication has the row count of the first one copied.",
                nameof(rowCount));
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThan(rowCount, _handover.RowCapacity);
        _rowCount = rowCount;

        return _handover.RowsToFill()[..rowCount];
    }
}
