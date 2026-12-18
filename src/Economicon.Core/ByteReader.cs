// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Unicode;

namespace Economicon.Core;

/// <summary>
/// Reads the engine's byte format from bytes already in memory, which may come from anyone: a save, a replay,
/// another player. Every read is handed the name of what it reads, so a refusal can say where the input went
/// wrong; every refusal is a <see cref="ByteFormatException"/>.
/// </summary>
public ref struct ByteReader
{
    internal const int EntityIdSize = sizeof(int) + sizeof(uint);

    // What stands in front of a text or a block, its length in bytes, and in front of a list, its count of
    // elements: an unsigned 32-bit integer.
    internal const int LengthSize = sizeof(uint);

    private readonly ReadOnlySpan<byte> _input;
    private int _position;

    public ByteReader(ReadOnlySpan<byte> input) => _input = input;

    /// <summary>The bytes not read yet.</summary>
    public readonly int Remaining => _input.Length - _position;

    public byte ReadByte(string name) => Take(sizeof(byte), name, "Byte")[0];

    public sbyte ReadSByte(string name) => unchecked((sbyte)Take(sizeof(sbyte), name, "SByte")[0]);

    public short ReadInt16(string name) =>
        BinaryPrimitives.ReadInt16LittleEndian(Take(sizeof(short), name, "Int16"));

    public ushort ReadUInt16(string name) =>
        BinaryPrimitives.ReadUInt16LittleEndian(Take(sizeof(ushort), name, "UInt16"));

    public int ReadInt32(string name) => BinaryPrimitives.ReadInt32LittleEndian(Take(sizeof(int), name, "Int32"));

    public uint ReadUInt32(string name) =>
        BinaryPrimitives.ReadUInt32LittleEndian(Take(sizeof(uint), name, "UInt32"));

    public long ReadInt64(string name) => BinaryPrimitives.ReadInt64LittleEndian(Take(sizeof(long), name, "Int64"));

    public ulong ReadUInt64(string name) =>
        BinaryPrimitives.ReadUInt64LittleEndian(Take(sizeof(ulong), name, "UInt64"));

    /// <summary>Reads one byte, which must be 1 for true or 0 for false.</summary>
    public bool ReadBool(string name)
    {
        // Any other byte is refused, not read as true: a value has one byte form, so equal bytes and equal
        // values are the same question.
        var value = Take(sizeof(byte), name, "Bool")[0];
        if (value > 1)
        {
            ByteFormatRefusal.BadValue(_position - sizeof(byte), name, "Bool", "a bool byte must be 0 or 1", value);
        }

        return value == 1;
    }

    public Fixed64 ReadFixed64(string name) =>
        Fixed64.FromRaw(BinaryPrimitives.ReadInt64LittleEndian(Take(sizeof(long), name, "Fixed64")));

    /// <summary>Reads a slot, which must not be negative, and a reuse counter.</summary>
    public EntityId ReadEntityId(string name)
    {
        var bytes = Take(EntityIdSize, name, "EntityId");
        var slot = BinaryPrimitives.ReadInt32LittleEndian(bytes);
        if (slot < 0)
        {
            ByteFormatRefusal.BadValue(_position - EntityIdSize, name, "EntityId", "a slot cannot be negative", slot);
        }

        return new EntityId(slot, BinaryPrimitives.ReadUInt32LittleEndian(bytes[sizeof(int)..]));
    }

    /// <summary>Reads a length and that many bytes of UTF-8 text.</summary>
    /// <param name="name">What is being read, for the message of a refusal.</param>
    /// <param name="maxBytes">The longest text the caller accepts, in bytes; a longer one is refused.</param>
    public string ReadText(string name, int maxBytes)
    {
        var start = _position;
        var bytes = TakeWithLength(name, "Text", maxBytes);

        // Checked, not repaired: a decoder that put a stand-in character where the bytes were wrong would
        // read two different inputs as one text, and one that took a character spelled the long way would
        // give one text two byte forms.
        if (!Utf8.IsValid(bytes))
        {
            ByteFormatRefusal.Malformed(start, name, "Text", "its bytes are not valid UTF-8");
        }

        return Encoding.UTF8.GetString(bytes);
    }

    /// <summary>
    /// Reads a length and that many bytes, which stay where they are: the block is a view of the input, to
    /// be copied by a caller that keeps it longer.
    /// </summary>
    /// <param name="name">What is being read, for the message of a refusal.</param>
    /// <param name="maxBytes">The longest block the caller accepts; a longer one is refused.</param>
    public ReadOnlySpan<byte> ReadBlock(string name, int maxBytes) => TakeWithLength(name, "Block", maxBytes);

    /// <summary>Reads bytes whose number the caller knows, with no length in front: a view of the input.</summary>
    public ReadOnlySpan<byte> ReadRawBytes(string name, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        return Take(length, name, "RawBytes");
    }

    /// <summary>
    /// Reads how many elements follow, for a caller that then reads them one by one. The count is refused
    /// unless that many elements could be in the bytes left, so a list made for it is never larger than the
    /// input allows.
    /// </summary>
    /// <param name="name">What is being read, for the message of a refusal.</param>
    /// <param name="limit">The most elements the caller accepts.</param>
    /// <param name="smallestElementSize">The fewest bytes one element can take, at least 1.</param>
    public int ReadCount(string name, int limit, int smallestElementSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(smallestElementSize);
        var start = _position;
        var count = BinaryPrimitives.ReadUInt32LittleEndian(Take(LengthSize, name, "Count"));
        if (count > (uint)limit)
        {
            ByteFormatRefusal.OverLimit(start, name, "Count", "count", count, limit);
        }

        // Divided, not multiplied: count * size is the sum that wraps for a count the input chose.
        if (count > (uint)(Remaining / smallestElementSize))
        {
            ByteFormatRefusal.CountPastEnd(start, name, count, smallestElementSize, Remaining);
        }

        return (int)count;
    }

    /// <summary>
    /// Reads an ID as a length and its text, which must follow the ID rule. A length of zero is the default
    /// ID, the one value of the type that has no text.
    /// </summary>
    public NamespacedId ReadNamespacedId(string name)
    {
        var start = _position;
        var bytes = TakeWithLength(name, "NamespacedId", NamespacedId.MaxLength);
        if (bytes.IsEmpty)
        {
            return default;
        }

        // No UTF-8 check of its own: a byte that is not ASCII, valid UTF-8 or not, decodes to a character
        // that is not ASCII, and the ID rule refuses every one of those.
        var text = Encoding.UTF8.GetString(bytes);
        var reason = NamespacedId.ReasonItIsNotAnId(text);
        if (reason is not null)
        {
            ByteFormatRefusal.BadNamespacedId(start, name, text, reason);
        }

        return new NamespacedId(text);
    }

    /// <summary>
    /// Reads a length and that many bytes of text that must be a pack ID: the part of a namespaced ID that
    /// stands before the colon, on its own, which is how a pack is named wherever a run says which packs it
    /// read.
    /// </summary>
    public string ReadPackId(string name)
    {
        var start = _position;
        var text = ReadText(name, NamespacedId.MaxPackIdLength);
        var reason = NamespacedId.ReasonItIsNotAPackId(text);
        if (reason is not null)
        {
            ByteFormatRefusal.BadPackId(start, name, text, reason);
        }

        return text;
    }

    /// <summary>
    /// Reads one part of a version - its major, minor or patch - which must be from zero to
    /// <paramref name="most"/>. A version a program parsed is within what its type holds, but a version read
    /// off bytes anyone may have written need not be, so the bound is checked here and the refusal is the
    /// reader's own rather than whatever the version type would throw.
    /// </summary>
    public int ReadVersionPart(string name, int most)
    {
        var start = _position;
        var part = ReadInt32(name);
        if (part < 0 || part > most)
        {
            ByteFormatRefusal.BadValue(
                start, name, "Int32", FormattableString.Invariant($"a version part is from 0 to {most}"), part);
        }

        return part;
    }

    /// <summary>Refuses input that has bytes left after everything the caller meant to read.</summary>
    public readonly void ExpectEnd()
    {
        if (Remaining != 0)
        {
            ByteFormatRefusal.BytesLeftOver(_position, Remaining);
        }
    }

    private ReadOnlySpan<byte> TakeWithLength(string name, string kind, int maxBytes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        var start = _position;
        var length = BinaryPrimitives.ReadUInt32LittleEndian(Take(LengthSize, name, kind));

        // The length is whatever the input says. It is compared while still unsigned, with the limit and
        // then with the bytes that are really left, so it is known to be small before it becomes an int or
        // a size of anything.
        if (length > (uint)maxBytes)
        {
            ByteFormatRefusal.OverLimit(start, name, kind, "length", length, maxBytes);
        }

        if (length > (uint)Remaining)
        {
            ByteFormatRefusal.LengthPastEnd(start, name, kind, length, Remaining);
        }

        return Take((int)length, name, kind);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ReadOnlySpan<byte> Take(int size, string name, string kind)
    {
        // The position never passes the input's length, so the bytes left cannot wrap; position + size could.
        if (size > Remaining)
        {
            ByteFormatRefusal.InputCutShort(_position, name, kind, size, Remaining);
        }

        var bytes = _input.Slice(_position, size);
        _position += size;
        return bytes;
    }
}
