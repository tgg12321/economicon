// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers.Binary;
using System.Runtime.CompilerServices;

namespace Economicon.Core;

/// <summary>
/// Reads the engine's byte format from bytes already in memory, which may come from anyone: a save, a replay,
/// another player. Every read is handed the name of what it reads, so a refusal can say where the input went
/// wrong; every refusal is a <see cref="ByteFormatException"/>.
/// </summary>
public ref struct ByteReader
{
    internal const int EntityIdSize = sizeof(int) + sizeof(uint);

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

    /// <summary>Refuses input that has bytes left after everything the caller meant to read.</summary>
    public readonly void ExpectEnd()
    {
        if (Remaining != 0)
        {
            ByteFormatRefusal.BytesLeftOver(_position, Remaining);
        }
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
