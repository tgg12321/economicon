// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace Economicon.Core;

/// <summary>
/// Writes values as the engine's byte format: every number at its own width, low byte first, whatever the
/// machine's byte order. What it writes, <see cref="ByteReader"/> reads back. It owns a buffer that grows as
/// it is written to, up to a limit its caller sets, and is kept by <see cref="Clear"/> for the next use.
/// </summary>
public sealed class ByteWriter
{
    // The first buffer, unless the limit is smaller: room for a few records, so a small message never grows.
    private const int FirstCapacity = 256;

    private readonly int _limit;
    private byte[] _buffer = [];
    private int _length;

    /// <summary>Makes an empty writer that holds at most <paramref name="limit"/> bytes.</summary>
    /// <param name="limit">The most bytes the writer will hold; a write past it is refused.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="limit"/> is negative or more than <see cref="Array.MaxLength"/>, the longest buffer
    /// there can be.
    /// </exception>
    public ByteWriter(int limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(limit, Array.MaxLength);
        _limit = limit;
    }

    /// <summary>The bytes written so far. Valid until the next write or <see cref="Clear"/>.</summary>
    public ReadOnlySpan<byte> Written => _buffer.AsSpan(0, _length);

    /// <summary>Forgets what was written and keeps the buffer, so writing again allocates nothing.</summary>
    public void Clear() => _length = 0;

    public void WriteByte(byte value) => Reserve(sizeof(byte), "Byte")[0] = value;

    public void WriteSByte(sbyte value) => Reserve(sizeof(sbyte), "SByte")[0] = unchecked((byte)value);

    public void WriteInt16(short value) =>
        BinaryPrimitives.WriteInt16LittleEndian(Reserve(sizeof(short), "Int16"), value);

    public void WriteUInt16(ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(Reserve(sizeof(ushort), "UInt16"), value);

    public void WriteInt32(int value) => BinaryPrimitives.WriteInt32LittleEndian(Reserve(sizeof(int), "Int32"), value);

    public void WriteUInt32(uint value) =>
        BinaryPrimitives.WriteUInt32LittleEndian(Reserve(sizeof(uint), "UInt32"), value);

    public void WriteInt64(long value) =>
        BinaryPrimitives.WriteInt64LittleEndian(Reserve(sizeof(long), "Int64"), value);

    public void WriteUInt64(ulong value) =>
        BinaryPrimitives.WriteUInt64LittleEndian(Reserve(sizeof(ulong), "UInt64"), value);

    /// <summary>One byte: 1 for true, 0 for false.</summary>
    public void WriteBool(bool value) => Reserve(sizeof(byte), "Bool")[0] = value ? (byte)1 : (byte)0;

    /// <summary>The value's raw count of steps, as a 64-bit integer.</summary>
    public void WriteFixed64(Fixed64 value) =>
        BinaryPrimitives.WriteInt64LittleEndian(Reserve(sizeof(long), "Fixed64"), value.Raw);

    /// <summary>The slot as a 32-bit integer, then the reuse counter as an unsigned one.</summary>
    public void WriteEntityId(EntityId value)
    {
        var bytes = Reserve(ByteReader.EntityIdSize, "EntityId");
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value.Slot);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes[sizeof(int)..], value.Reuse);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private Span<byte> Reserve(int size, string kind)
    {
        if (size > _buffer.Length - _length)
        {
            Grow(size, kind);
        }

        var bytes = _buffer.AsSpan(_length, size);
        _length += size;
        return bytes;
    }

    // Every comparison is against room left (limit - length, limit / 2), never against length + size or
    // capacity * 2 before it is known to fit: those are the sums that wrap near the largest limit.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow(int size, string kind)
    {
        if (size > _limit - _length)
        {
            ByteFormatRefusal.WritePastLimit(_length, kind, size, _limit);
        }

        var needed = _length + size;
        var doubled = _buffer.Length > _limit / 2 ? _limit : _buffer.Length * 2;
        var first = int.Min(FirstCapacity, _limit);
        Array.Resize(ref _buffer, int.Max(needed, int.Max(doubled, first)));
    }
}
