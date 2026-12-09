// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Dense world data as struct-of-arrays: a fixed number of rows, and one plain array per column (design
/// section 4.3). A column holds <see cref="long"/> or <see cref="Fixed64"/> values, the two types whose bytes
/// are the same on every machine (work/m1-table-stores-hashing/progress.md, T1).
/// </summary>
public sealed class TableStore : IStateStore
{
    private readonly Type[] _columnTypes;
    private readonly Array[] _columns;

    /// <summary>
    /// A table of <paramref name="rowCount"/> rows with one column per type in
    /// <paramref name="columnTypes"/>, numbered from 0 in that order, every value zero.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rowCount"/> is negative.</exception>
    /// <exception cref="ArgumentException">
    /// A type in <paramref name="columnTypes"/> is neither <see cref="long"/> nor <see cref="Fixed64"/>.
    /// </exception>
    public TableStore(NamespacedId id, int rowCount, params ReadOnlySpan<Type> columnTypes)
    {
        if (rowCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(rowCount),
                FormattableString.Invariant($"Table store '{id}' cannot have {rowCount} rows."));
        }

        Id = id;
        RowCount = rowCount;
        _columnTypes = columnTypes.ToArray();
        _columns = new Array[_columnTypes.Length];
        for (var column = 0; column < _columns.Length; column++)
        {
            _columns[column] = NewColumn(_columnTypes[column], rowCount) ?? throw new ArgumentException(
                FormattableString.Invariant(
                    $"Table store '{id}' cannot have a column of {_columnTypes[column]} (column {column}): a column holds {typeof(long)} or {typeof(Fixed64)}."),
                nameof(columnTypes));
        }
    }

    public NamespacedId Id { get; }

    /// <summary>The number of rows, the length of every column. It never changes.</summary>
    public int RowCount { get; }

    /// <summary>The values of a column to read, over the table's own memory: nothing is copied.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The table has no such column.</exception>
    /// <exception cref="ArgumentException">The column holds another type than <typeparamref name="T"/>.</exception>
    public ReadOnlySpan<T> Read<T>(int column)
        where T : unmanaged => Column<T>(column);

    /// <summary>The values of a column to write, over the table's own memory: nothing is copied.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The table has no such column.</exception>
    /// <exception cref="ArgumentException">The column holds another type than <typeparamref name="T"/>.</exception>
    public Span<T> Write<T>(int column)
        where T : unmanaged => Column<T>(column);

    // Null for a type that is not on the list. One array per column, exactly as long as the table has rows.
    private static Array? NewColumn(Type type, int rowCount)
    {
        if (type == typeof(long))
        {
            return new long[rowCount];
        }

        if (type == typeof(Fixed64))
        {
            return new Fixed64[rowCount];
        }

        return null;
    }

    private T[] Column<T>(int column)
        where T : unmanaged
    {
        if (column < 0 || column >= _columns.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(column),
                FormattableString.Invariant($"Table store '{Id}' has no column {column}: it has {_columns.Length}."));
        }

        // Compared, not left to the cast: the runtime lets a long[] pass a cast to ulong[], which would hand a
        // column out as a type that is not on the list (work/m1-table-stores-hashing/progress.md, T2).
        if (_columnTypes[column] != typeof(T))
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"Table store '{Id}' holds {_columnTypes[column]} in column {column}, not {typeof(T)}."),
                nameof(column));
        }

        return (T[])_columns[column];
    }
}
