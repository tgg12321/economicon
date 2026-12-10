// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Binary;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One kind of data the entities of a world carry, known by its ID (design section 4.3). What an archetype is
/// made of, and a store of the world like a table is; the values are reached through the typed
/// <see cref="Component{T}"/> a module was handed.
/// </summary>
/// <remarks>
/// Its byte form, version 1, every number little-endian: the version (4 bytes), the bytes one value takes
/// (4), the number of archetype tables that have the component (8); then for each of those tables, in the
/// one order tables are visited in: its row count (8), the entity ID of each row in row order (8 each: the
/// slot, then the reuse counter), each row's value in row order as it is in memory, and zero bytes up to a
/// multiple of 8. The component's ID is not in it (work/m1-entities/progress.md, T6).
/// </remarks>
public abstract class Component : IStateStore, IWorldStore
{
    private const uint FormVersion = 1;
    private const int ValueBytesOffset = 4;
    private const int TableCountOffset = 8;
    private const int HeaderBytes = 16;

    private readonly int _valueBytes;

    // The tables whose archetype has the component, in the order tables are visited in.
    private readonly List<ArchetypeTable> _tables = [];

    // Takes the form piece by piece, so no copy of the columns is made to hash them. One per component,
    // never shared: the world owns its state.
    private readonly XxHash3 _hasher = new();

    // From the start: a component nobody has hashed has no hash to give.
    private bool _writtenSinceItsLastHash = true;
    private ulong _lastHash;

    // The check of the world that owns the component, when that world checks store access.
    private SystemStoreAccess? _check;

    // What the system now running declared it does with the component; none between two runs.
    private DeclaredAccess _declared;

    private protected Component(NamespacedId id, NamespacedId module, EntityTables tables, int valueBytes)
    {
        Id = id;
        Module = module;
        Tables = tables;
        _valueBytes = valueBytes;
    }

    /// <summary>The component's identity, <c>pack:name</c>, the same in every run.</summary>
    public NamespacedId Id { get; }

    /// <summary>How many times the component was really hashed: a request it answered with the hash it had does not count.</summary>
    public long HashCount { get; private set; }

    /// <summary>The module that registered the component: the one a load error about it names.</summary>
    internal NamespacedId Module { get; }

    /// <summary>The tables of the one world the component was registered for.</summary>
    internal EntityTables Tables { get; }

    public void WriteBytes(IBufferWriter<byte> writer)
    {
        ArgumentNullException.ThrowIfNull(writer);
        CheckRead();

        Span<byte> number = stackalloc byte[HeaderBytes];
        writer.Write(Header(number));
        foreach (var table in _tables)
        {
            var ids = table.Ids;
            var values = Bytes(table.Number, ids.Length);
            writer.Write(RowCount(number, ids.Length));
            writer.Write(MemoryMarshal.AsBytes(ids));
            writer.Write(values);
            writer.Write(ByteForm.ZerosAfter(values.Length));
        }
    }

    /// <summary>
    /// xxHash3 with seed 0 over the byte form, hashed where the columns are: nothing is copied. A component
    /// nothing wrote since its last hash, and whose tables no entity came to or left, is not hashed again:
    /// it gives the hash it has.
    /// </summary>
    public ulong Hash()
    {
        CheckRead();
        if (_writtenSinceItsLastHash)
        {
            _lastHash = HashOfTheForm();
            _writtenSinceItsLastHash = false;
            HashCount++;
        }

        return _lastHash;
    }

    void IWorldStore.CheckedBy(SystemStoreAccess check) => _check = check;

    void IWorldStore.DeclaredAs(DeclaredAccess access) => _declared = access;

    void IWorldStore.MarkWritten() => MarkWritten();

    /// <summary>
    /// Marks the component written, so its next hash hashes it again: when a value is handed out to write,
    /// and when an entity comes to or leaves one of its tables, because the entity IDs are in its bytes.
    /// </summary>
    internal void MarkWritten() => _writtenSinceItsLastHash = true;

    /// <summary>
    /// A system is recording a spawn or a removal (<paramref name="act"/>: "spawns" or "removes") of an
    /// entity that has the component.
    /// </summary>
    /// <exception cref="StoreAccessException">The world checks, and the system did not declare the component to write.</exception>
    internal void CheckRecording(string act) => _check?.Recording(act, Id, _declared);

    /// <summary>Gives <paramref name="table"/> a column and a staging column of <paramref name="rows"/> rows.</summary>
    internal void AddTable(ArchetypeTable table, int rows)
    {
        _tables.Add(table);
        AddColumn(table.Number, rows);
    }

    // What a table asks of each of its columns without knowing the type of the values: one call per column
    // for a whole batch, never one per entity.

    /// <summary>Before any column is added: the world has <paramref name="tableCount"/> tables.</summary>
    internal abstract void Bind(int tableCount);

    internal abstract void Grow(int table, int rows);

    internal abstract void GrowStaged(int table, int rows);

    /// <summary>Moves the rows of the table's column as <paramref name="merge"/> planned.</summary>
    internal abstract void Move(int table, RowMerge merge);

    /// <summary>
    /// Copies each spawn's staged value to the row it landed on, then zeroes the table's
    /// <paramref name="stagedRows"/> staged rows, so the next spawn staged there starts from zeros.
    /// </summary>
    internal abstract void Place(int table, ReadOnlySpan<SpawnedRow> spawns, ReadOnlySpan<int> rows, int stagedRows);

    private protected abstract void AddColumn(int table, int rows);

    /// <summary>The first <paramref name="rows"/> values of the table's column, as they are in memory.</summary>
    private protected abstract ReadOnlySpan<byte> Bytes(int table, int rows);

    /// <summary>The component's values, hash or bytes are being read.</summary>
    /// <exception cref="StoreAccessException">The world checks, and the system now running did not declare the component.</exception>
    private protected void CheckRead() => _check?.Reading(Id, _declared);

    /// <summary>A value of the component is being handed out to write.</summary>
    /// <exception cref="StoreAccessException">
    /// The world checks, and no system is running or the one that is did not declare the component to write.
    /// </exception>
    private protected void CheckWrite() => _check?.Writing(Id, _declared);

    private ulong HashOfTheForm()
    {
        Span<byte> number = stackalloc byte[HeaderBytes];
        _hasher.Reset();
        _hasher.Append(Header(number));
        foreach (var table in _tables)
        {
            var ids = table.Ids;
            var values = Bytes(table.Number, ids.Length);
            _hasher.Append(RowCount(number, ids.Length));
            _hasher.Append(MemoryMarshal.AsBytes(ids));
            _hasher.Append(values);
            _hasher.Append(ByteForm.ZerosAfter(values.Length));
        }

        return _hasher.GetCurrentHashAsUInt64();
    }

    private ReadOnlySpan<byte> Header(Span<byte> header)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(header, FormVersion);
        BinaryPrimitives.WriteUInt32LittleEndian(header[ValueBytesOffset..], (uint)_valueBytes);
        BinaryPrimitives.WriteUInt64LittleEndian(header[TableCountOffset..], (ulong)_tables.Count);
        return header;
    }

    private static ReadOnlySpan<byte> RowCount(Span<byte> number, int rows)
    {
        BinaryPrimitives.WriteUInt64LittleEndian(number, (ulong)rows);
        return number[..sizeof(ulong)];
    }
}
