// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// An entity component whose values are <typeparamref name="T"/>: what a module gets back when it registers
/// one, and what its systems read and write the values through. It holds one dense column per archetype
/// table that has the component, each in that table's row order.
/// </summary>
public sealed class Component<T> : Component
    where T : unmanaged
{
    // By table number; null for a table whose archetype does not have the component. The staging column of a
    // table holds the values of the entities still to be spawned into it.
    private T[]?[] _columns = [];
    private T[]?[] _staged = [];

    internal Component(NamespacedId id, NamespacedId module, EntityTables tables, ComponentField[] fields)
        : base(id, module, tables, Unsafe.SizeOf<T>(), fields)
    {
    }

    /// <summary>
    /// The value <paramref name="entity"/> has, to read, in the world's own memory: nothing is copied. The
    /// reference is good until the world next applies structural changes, which move rows.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="entity"/> is not alive in this world, or its archetype does not have the component.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks store access, and the system now running did not declare the component.
    /// </exception>
    public ref readonly T Read(EntityId entity)
    {
        CheckRead();
        return ref Value(entity);
    }

    /// <summary>
    /// The value <paramref name="entity"/> has, to write, in the world's own memory. The reference is good
    /// until the world next applies structural changes, which move rows. Handing it out marks the component
    /// written, so its next <see cref="Component.Hash"/> hashes it again.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="entity"/> is not alive in this world, or its archetype does not have the component.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks store access, and no system is running or the one that is did not declare the
    /// component to write.
    /// </exception>
    public ref T Write(EntityId entity)
    {
        CheckWrite();
        ref var value = ref Value(entity);
        MarkWritten();
        return ref value;
    }

    /// <summary>
    /// The values of the entities of <paramref name="rows"/>, to read, in the row order of
    /// <see cref="EntityRows.Ids"/> and in the world's own memory: nothing is copied.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The rows are of another world, or of an archetype that does not have the component.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks store access, and the system now running did not declare the component.
    /// </exception>
    public ReadOnlySpan<T> Read(EntityRows rows)
    {
        CheckRead();
        return Column(rows);
    }

    /// <summary>
    /// The values of the entities of <paramref name="rows"/>, to write, in the row order of
    /// <see cref="EntityRows.Ids"/> and in the world's own memory. Handing them out marks the component
    /// written, so its next <see cref="Component.Hash"/> hashes it again.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The rows are of another world, or of an archetype that does not have the component.
    /// </exception>
    /// <exception cref="StoreAccessException">
    /// The world checks store access, and no system is running or the one that is did not declare the
    /// component to write.
    /// </exception>
    public Span<T> Write(EntityRows rows)
    {
        CheckWrite();
        var values = Column(rows);
        MarkWritten();
        return values;
    }

    /// <summary>Sets the value the entity staged as <paramref name="spawn"/> starts with.</summary>
    /// <exception cref="ArgumentException">The archetype it was staged in does not have the component.</exception>
    internal void Stage(StagedSpawn spawn, in T value)
    {
        var staged = _staged[spawn.Table] ?? throw new ArgumentException(
            $"An entity cannot be spawned with a value for component '{Id}': its archetype does not have it.",
            nameof(spawn));
        staged[spawn.Row] = value;
    }

    internal override void Bind(int tableCount)
    {
        _columns = new T[tableCount][];
        _staged = new T[tableCount][];
    }

    private protected override void AddColumn(int table, int rows)
    {
        _columns[table] = new T[rows];
        _staged[table] = new T[rows];
    }

    private protected override ReadOnlySpan<byte> Bytes(int table, int rows) =>
        MemoryMarshal.AsBytes(_columns[table].AsSpan(0, rows));

    private protected override ReadOnlySpan<byte> ValueBytes(int table, int row) =>
        _columns[table] is { } column ? MemoryMarshal.AsBytes(column.AsSpan(row, 1)) : default;

    private protected override void RestoreColumn(int table, ReadOnlySpan<byte> values) =>
        values.CopyTo(MemoryMarshal.AsBytes(_columns[table].AsSpan(0, values.Length / Unsafe.SizeOf<T>())));

    internal override void Grow(int table, int rows) => Array.Resize(ref _columns[table], rows);

    internal override void GrowStaged(int table, int rows) => Array.Resize(ref _staged[table], rows);

    internal override void Move(int table, RowMerge merge) => merge.Move(_columns[table]!);

    internal override void Place(int table, ReadOnlySpan<SpawnedRow> spawns, ReadOnlySpan<int> rows, int stagedRows)
    {
        var column = _columns[table]!;
        var staged = _staged[table]!;
        for (var i = 0; i < spawns.Length; i++)
        {
            column[rows[i]] = staged[spawns[i].StagedRow];
        }

        Array.Clear(staged, 0, stagedRows);
    }

    private Span<T> Column(EntityRows rows)
    {
        // Checked first: a table number means nothing in another world's columns.
        if (rows.Tables != Tables)
        {
            throw new ArgumentException(
                $"Component '{Id}' has no values for these rows: they are of another world than the one it "
                + "was registered for.",
                nameof(rows));
        }

        var column = _columns[rows.Table] ?? throw new ArgumentException(
            $"Component '{Id}' has no values for these rows: their archetype does not have it.", nameof(rows));
        return column.AsSpan(0, rows.Ids.Length);
    }

    private ref T Value(EntityId entity)
    {
        var at = Tables.Locate(entity);
        var column = _columns[at.Table] ?? throw new ArgumentException(
            $"Entity {entity} has no component '{Id}': its archetype does not have it.", nameof(entity));
        return ref column[at.Row];
    }
}
