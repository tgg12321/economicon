// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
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
    private readonly PublicationHandover<T> _handover;
    private readonly IPublicationWriter<T> _writer;

    // A column whose number the publication does not use, which is what the counts below start at: a
    // publication of one column of a reader's row leaves every other column number untouched, and an
    // untouched column is not one that covers no rows.
    private const int NotACopiedColumn = -1;

    // How many rows of each column have been copied for this tick, by column number. A publication of
    // entities copies every column once per archetype table, so a column grows a table at a time, and the
    // publication is the rows every column it uses covers. Grown when a column number first appears, never
    // in a tick of its own.
    private int[] _copied = [];
    private int _rowsPublished;
    private int _columns;
    private int _ids;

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

    internal override int RowCapacity => _handover.RowCapacity;

    internal override int RowByteSize => Unsafe.SizeOf<T>();

    internal override int RowsPublished => _rowsPublished;

    internal override long SimWaits => _handover.SimWaits;

    /// <summary>
    /// Copies values of one column of this tick into the rows the reader will take, converting them through
    /// the reader's writer. Each call appends to the column.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The column would reach past the rows a buffer of the hand-over holds.
    /// </exception>
    public override void Copy(int column, ReadOnlySpan<Fixed64> values) =>
        _writer.Write(column, values, this.RowsFor(column, values.Length));

    /// <summary>The same for a column of counts.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The column would reach past the rows a buffer of the hand-over holds.
    /// </exception>
    public override void Copy(int column, ReadOnlySpan<long> values) =>
        _writer.Write(column, values, this.RowsFor(column, values.Length));

    internal override void CopyIds(ReadOnlySpan<EntityId> ids)
    {
        _writer.Write(ids, this.Rows(_ids, ids.Length));
        _ids += ids.Length;
    }

    /// <summary>Hands the rows over, and the previous values beside them where the reader keeps room.</summary>
    /// <exception cref="InvalidOperationException">
    /// The columns copied for this tick do not cover the same rows.
    /// </exception>
    internal override void Publish(long tick, ReadOnlySpan<int> fromRows)
    {
        var rowCount = this.RowsEveryColumnCovers();
        _handover.Publish(tick, rowCount, fromRows);
        _rowsPublished = rowCount;

        // Also here, and not only where the world starts a tick: Copy and Publish are public, and a caller
        // that drives one publication by hand has no other way to say that a tick is over.
        this.StartTheTick();
    }

    internal override void CheckTheCopy() => _ = this.RowsEveryColumnCovers();

    internal override void Subscribed() => _handover.StartsAfresh();

    internal override void StartTheTick()
    {
        Array.Fill(_copied, NotACopiedColumn);
        _columns = 0;
        _ids = 0;
    }

    // The rows one copy of a column writes into: the ones after what that column already covers, in the
    // buffer the sim is filling.
    private Span<T> RowsFor(int column, int rowCount)
    {
        if (column >= _copied.Length)
        {
            // Once per column number the engine ever uses, which is in the first tick of a publication.
            var was = _copied.Length;
            Array.Resize(ref _copied, column + 1);
            Array.Fill(_copied, NotACopiedColumn, was, _copied.Length - was);
        }

        var copied = int.Max(_copied[column], 0);
        var rows = this.Rows(copied, rowCount);
        _copied[column] = copied + rowCount;
        _columns = int.Max(_columns, column + 1);
        return rows;
    }

    private Span<T> Rows(int firstRow, int rowCount)
    {
        if (firstRow + rowCount > _handover.RowCapacity)
        {
            throw new ArgumentOutOfRangeException(
                nameof(rowCount),
                rowCount,
                FormattableString.Invariant(
                    $"A publication of {firstRow + rowCount} rows does not fit buffers of ")
                + FormattableString.Invariant($"{_handover.RowCapacity} rows."));
        }

        return _handover.RowsToFill().Slice(firstRow, rowCount);
    }

    // What the tick's publication is: the rows every column it copied covers. A column that covers fewer or
    // more would leave part of a row from this tick and part from an older one.
    private int RowsEveryColumnCovers()
    {
        var rowCount = 0;
        var first = NotACopiedColumn;
        for (var column = 0; column < _columns; column++)
        {
            if (_copied[column] == NotACopiedColumn)
            {
                continue;
            }

            if (first == NotACopiedColumn)
            {
                (first, rowCount) = (column, _copied[column]);
            }
            else if (_copied[column] != rowCount)
            {
                throw new InvalidOperationException(FormattableString.Invariant(
                    $"Column {column} of this publication covers {_copied[column]} rows and column {first} covers {rowCount}: ")
                    + "every column of one publication covers the same rows.");
            }
        }

        if (_ids != 0 && _ids != rowCount)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"This publication names the entities of {_ids} rows and copies {rowCount}: ")
                + "every row of a publication of entities carries its own entity.");
        }

        return rowCount;
    }
}
