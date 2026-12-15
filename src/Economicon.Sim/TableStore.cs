// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Binary;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using Economicon.Content;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// Dense world data as struct-of-arrays: a fixed number of rows, and one plain array per column (design
/// section 4.3). A column holds <see cref="long"/>, <see cref="Fixed64"/> or <see cref="ContentRef"/> values,
/// the types whose bytes are eight wide and the same on every machine
/// (work/m1-table-stores-hashing/progress.md, T1; work/m2-snapshots/progress.md, T2).
/// </summary>
/// <remarks>
/// Its byte form, version 1, every number little-endian: the version (4 bytes), the column count (4), the
/// row count (8), one type code per column, zero bytes up to a multiple of 8, then each column's values in
/// row order as they are in memory. The store's ID is not in it.
/// </remarks>
public sealed partial class TableStore : IStateStore, IWorldStore
{
    private const uint FormVersion = 1;
    private const int ColumnCountOffset = 4;
    private const int RowCountOffset = 8;
    private const int TypeCodesOffset = 16;

    // Every column block starts at a multiple of this, so a reader can map a block straight into an array.
    private const int BlockAlignment = 8;

    // What one value of any column type takes: the types a column holds are the eight-byte ones.
    private const int ValueBytes = 8;

    private const byte LongCode = 1;
    private const byte Fixed64Code = 2;
    private const byte ContentRefCode = 3;

    private readonly Type[] _columnTypes;
    private readonly Array[] _columns;

    // The form's header. The row count and the columns never change, so neither does it.
    private readonly byte[] _header;

    // Takes the form piece by piece, so no copy of the columns is made to hash them. One per store, never
    // shared: the world owns its state.
    private readonly XxHash3 _hasher = new();

    // Set whenever a column is handed out to write, one flag per column handed out and never one per value,
    // and from the start: a table nobody has hashed has no hash to give
    // (work/m1-table-stores-hashing/progress.md, T1, "How a store knows it was written").
    private bool _writtenSinceItsLastHash = true;
    private ulong _lastHash;

    // The check of the world that owns the table, when that world checks store access. None for a table
    // outside a world and in a world that does not check, where an access costs this one comparison.
    private SystemStoreAccess? _check;

    // What the system now running declared it does with the table; none between two runs.
    private DeclaredAccess _declared;

    /// <summary>
    /// A table of <paramref name="rowCount"/> rows with one column per type in
    /// <paramref name="columnTypes"/>, numbered from 0 in that order, every value zero.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="rowCount"/> is negative.</exception>
    /// <exception cref="ArgumentException">
    /// A type in <paramref name="columnTypes"/> is not one a column holds.
    /// </exception>
    /// <exception cref="PlatformNotSupportedException">The machine is big-endian.</exception>
    public TableStore(NamespacedId id, int rowCount, params ReadOnlySpan<Type> columnTypes)
        : this(id, rowCount, shape: null, columnTypes)
    {
    }

    /// <summary>
    /// The same table, with <paramref name="shape"/> saying its rows are a grid, so a column of it can be
    /// drawn as a picture. The shape is registration data and in no byte of the table's form: its bytes and
    /// its hash are the same as the same table without one.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="shape"/> has a width or a height under 1, or <paramref name="rowCount"/> is negative.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="shape"/> has cells that are not exactly <paramref name="rowCount"/>, or a type in
    /// <paramref name="columnTypes"/> is not one a column holds.
    /// </exception>
    /// <exception cref="PlatformNotSupportedException">The machine is big-endian.</exception>
    public TableStore(NamespacedId id, int rowCount, GridShape shape, params ReadOnlySpan<Type> columnTypes)
        // Cast so the call is the constructor below and not this one again.
        : this(id, rowCount, (GridShape?)shape, columnTypes)
    {
    }

    private TableStore(NamespacedId id, int rowCount, GridShape? shape, ReadOnlySpan<Type> columnTypes)
    {
        // Here, not where the bytes are written: a table that cannot give the form's bytes is never made, and
        // the tick pays nothing for the check.
        if (!BitConverter.IsLittleEndian)
        {
            throw new PlatformNotSupportedException(
                FormattableString.Invariant(
                    $"Table store '{id}' cannot be made on a big-endian machine: a table's byte form is its columns as they are in memory, and that form is little-endian."));
        }

        if (rowCount < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(rowCount),
                FormattableString.Invariant($"Table store '{id}' cannot have {rowCount} rows."));
        }

        if (shape is { } grid)
        {
            CheckTheShape(id, rowCount, grid);
        }

        Id = id;
        RowCount = rowCount;
        Shape = shape;
        _columnTypes = columnTypes.ToArray();
        _columns = new Array[_columnTypes.Length];
        for (var column = 0; column < _columns.Length; column++)
        {
            _columns[column] = NewColumn(_columnTypes[column], rowCount) ?? throw new ArgumentException(
                FormattableString.Invariant(
                    $"Table store '{id}' cannot have a column of {_columnTypes[column]} (column {column}): a column holds {typeof(long)}, {typeof(Fixed64)} or {typeof(ContentRef)}."),
                nameof(columnTypes));
        }

        _header = Header();
    }

    public NamespacedId Id { get; }

    /// <summary>The number of rows, the length of every column. It never changes.</summary>
    public int RowCount { get; }

    /// <summary>
    /// How many columns the table has, numbered from 0 in the order they were registered. It never changes.
    /// </summary>
    public int ColumnCount => _columns.Length;

    /// <summary>
    /// The grid the table's rows make, or none when it was registered without one. Registration data, not
    /// state: it is in no byte of the table's form and changes no hash.
    /// </summary>
    public GridShape? Shape { get; }

    /// <summary>The values of a column to read, over the table's own memory: nothing is copied.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The table has no such column.</exception>
    /// <exception cref="ArgumentException">The column holds another type than <typeparamref name="T"/>.</exception>
    /// <exception cref="StoreAccessException">
    /// The table is in a world that checks store access, and the system now running did not declare it.
    /// </exception>
    public ReadOnlySpan<T> Read<T>(int column)
        where T : unmanaged
    {
        _check?.Reading(Id, _declared);
        return Column<T>(column);
    }

    /// <summary>
    /// The values of a column to write, over the table's own memory: nothing is copied. Handing them out
    /// marks the table written, so its next <see cref="Hash"/> hashes it again. The span is good until that
    /// hash: a write through it afterwards is not seen, so take the column again after asking for the hash.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The table has no such column.</exception>
    /// <exception cref="ArgumentException">The column holds another type than <typeparamref name="T"/>.</exception>
    /// <exception cref="StoreAccessException">
    /// The table is in a world that checks store access, and no system is running or the one that is did
    /// not declare the table to write.
    /// </exception>
    public Span<T> Write<T>(int column)
        where T : unmanaged
    {
        _check?.Writing(Id, _declared);
        var values = Column<T>(column);
        _writtenSinceItsLastHash = true;
        return values;
    }

    /// <summary>How many times the table was really hashed: a request it answered with the hash it had does not count.</summary>
    public long HashCount { get; private set; }

    public void WriteBytes(IBufferWriter<byte> writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        _check?.Reading(Id, _declared);

        writer.Write(_header);
        for (var column = 0; column < _columns.Length; column++)
        {
            writer.Write(Block(column));
        }
    }

    /// <summary>
    /// xxHash3 with seed 0 over the byte form, hashed where the columns are: nothing is copied. A table no
    /// <see cref="Write{T}"/> call touched since its last hash is not hashed again: it gives the hash it has.
    /// </summary>
    public ulong Hash()
    {
        _check?.Reading(Id, _declared);
        if (_writtenSinceItsLastHash)
        {
            _lastHash = HashOfTheForm();
            _writtenSinceItsLastHash = false;
            HashCount++;
        }

        return _lastHash;
    }

    public bool WrittenSinceItsLastHash => _writtenSinceItsLastHash;

    void IWorldStore.CheckedBy(SystemStoreAccess check) => _check = check;

    void IWorldStore.DeclaredAs(DeclaredAccess access) => _declared = access;

    // As handing a column out to write does.
    void IWorldStore.MarkWritten() => _writtenSinceItsLastHash = true;

    private ulong HashOfTheForm()
    {
        _hasher.Reset();
        _hasher.Append(_header);
        for (var column = 0; column < _columns.Length; column++)
        {
            _hasher.Append(Block(column));
        }

        return _hasher.GetCurrentHashAsUInt64();
    }

    // A shape has to be a grid of exactly the table's rows, so that the cell at (x, y) is the row
    // y * Width + x and every row is a cell. The product is taken as a long: two int dimensions multiply
    // past int, and an overflow that wrapped onto the row count would let a wrong shape through.
    private static void CheckTheShape(NamespacedId id, int rowCount, GridShape shape)
    {
        if (shape.Width < 1 || shape.Height < 1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(shape),
                FormattableString.Invariant(
                    $"Table store '{id}' cannot have a grid shape of {shape.Width} x {shape.Height}: a shape's width and height are at least 1, and together they are the store's {rowCount} rows."));
        }

        var cells = (long)shape.Width * shape.Height;
        if (cells != rowCount)
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"Table store '{id}' cannot have a grid shape of {shape.Width} x {shape.Height}: its {cells} cells are not the store's {rowCount} rows."),
                nameof(shape));
        }
    }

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

        return type == typeof(ContentRef) ? new ContentRef[rowCount] : null;
    }

    // The header in front of the columns: the fixed fields, a type code per column, then zeros up to the
    // next block.
    private static int HeaderBytes(int columns) =>
        (TypeCodesOffset + columns + BlockAlignment - 1) / BlockAlignment * BlockAlignment;

    private byte[] Header()
    {
        var header = new byte[HeaderBytes(_columns.Length)];
        BinaryPrimitives.WriteUInt32LittleEndian(header, FormVersion);
        BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(ColumnCountOffset), (uint)_columns.Length);
        BinaryPrimitives.WriteUInt64LittleEndian(header.AsSpan(RowCountOffset), (ulong)RowCount);
        for (var column = 0; column < _columns.Length; column++)
        {
            header[TypeCodesOffset + column] = CodeOf(_columnTypes[column]);
        }

        return header;
    }

    private static byte CodeOf(Type columnType) =>
        columnType == typeof(long) ? LongCode : columnType == typeof(Fixed64) ? Fixed64Code : ContentRefCode;

    // A column's block of the form: its values' bytes as they are in memory.
    private ReadOnlySpan<byte> Block(int column) => MutableBlock(column);

    // The same block to write, which is where a column's values are read back into.
    private Span<byte> MutableBlock(int column)
    {
        if (_columnTypes[column] == typeof(long))
        {
            return MemoryMarshal.AsBytes(((long[])_columns[column]).AsSpan());
        }

        return _columnTypes[column] == typeof(Fixed64)
            ? MemoryMarshal.AsBytes(((Fixed64[])_columns[column]).AsSpan())
            : MemoryMarshal.AsBytes(((ContentRef[])_columns[column]).AsSpan());
    }

    /// <summary>
    /// The type the values of a column are, for whatever has to pick which kind of read to make before it
    /// makes one (a picture of the column, say, or a scenario's claim about one of its values).
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The table has no such column.</exception>
    public Type ColumnTypeAt(int column)
    {
        if (column < 0 || column >= _columnTypes.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(column),
                FormattableString.Invariant($"Table store '{Id}' has no column {column}: it has {_columns.Length}."));
        }

        return _columnTypes[column];
    }

    private T[] Column<T>(int column)
        where T : unmanaged
    {
        // Compared, not left to the cast: the runtime lets a long[] pass a cast to ulong[], which would hand a
        // column out as a type that is not on the list (work/m1-table-stores-hashing/progress.md, T2).
        if (ColumnTypeAt(column) != typeof(T))
        {
            throw new ArgumentException(
                FormattableString.Invariant(
                    $"Table store '{Id}' holds {_columnTypes[column]} in column {column}, not {typeof(T)}."),
                nameof(column));
        }

        return (T[])_columns[column];
    }
}
