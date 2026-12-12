// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Unicode;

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

    /// <summary>
    /// Makes an empty writer that holds at most <paramref name="limit"/> bytes and has room for
    /// <paramref name="firstCapacity"/> of them from the start, rather than growing into them as it is
    /// written to: what a writer on a tick path is built with, where a buffer that grows is a tick that
    /// allocates.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="limit"/> is negative or more than <see cref="Array.MaxLength"/>, or
    /// <paramref name="firstCapacity"/> is negative or more than <paramref name="limit"/>.
    /// </exception>
    public ByteWriter(int limit, int firstCapacity)
        : this(limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(firstCapacity);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(firstCapacity, limit);
        _buffer = new byte[firstCapacity];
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

    /// <summary>The text's length in bytes as an unsigned 32-bit integer, then its UTF-8 bytes.</summary>
    /// <exception cref="ArgumentException">
    /// <paramref name="value"/> holds half of a surrogate pair, which is not a character and has no UTF-8
    /// bytes.
    /// </exception>
    public void WriteText(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var start = _length;
        var bytes = ReserveWithLength(Encoding.UTF8.GetByteCount(value), "Text");

        // Refused, not replaced by a stand-in character: what is read back must be the text that was written.
        if (Utf8.FromUtf16(value, bytes, out _, out _, replaceInvalidSequences: false) != OperationStatus.Done)
        {
            _length = start;
            throw new ArgumentException(
                "The text holds half of a surrogate pair, which is not a character and cannot be written as UTF-8.",
                nameof(value));
        }
    }

    /// <summary>The block's length as an unsigned 32-bit integer, then its bytes.</summary>
    public void WriteBlock(ReadOnlySpan<byte> value) => value.CopyTo(ReserveWithLength(value.Length, "Block"));

    /// <summary>The bytes alone, with no length in front: the reader has to know how many there are.</summary>
    public void WriteRawBytes(ReadOnlySpan<byte> value) => value.CopyTo(Reserve(value.Length, "RawBytes"));

    /// <summary>How many elements follow, as an unsigned 32-bit integer; the caller writes them next.</summary>
    public void WriteCount(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        BinaryPrimitives.WriteUInt32LittleEndian(Reserve(ByteReader.LengthSize, "Count"), (uint)count);
    }

    /// <summary>
    /// The ID's text, as a length and its bytes. The default ID has no text and is written as a length of
    /// zero, which reads back as the default.
    /// </summary>
    public void WriteNamespacedId(NamespacedId value)
    {
        // The ID rule keeps the text to ASCII, so it has as many bytes as characters.
        var text = value.ToString();
        Encoding.ASCII.GetBytes(text, ReserveWithLength(text.Length, "NamespacedId"));
    }

    // Room for a length and that many bytes, reserved together so a refusal leaves neither behind.
    private Span<byte> ReserveWithLength(int length, string kind)
    {
        // Added as a 64-bit number: the largest length an array has, plus its prefix, is more than an int holds.
        var needed = (long)length + ByteReader.LengthSize;
        if (needed > _limit - _length)
        {
            ByteFormatRefusal.WritePastLimit(_length, kind, needed, _limit);
        }

        var bytes = Reserve((int)needed, kind);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)length);
        return bytes[ByteReader.LengthSize..];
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
