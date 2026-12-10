// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// A kind of the byte format whose size never changes: what the format calls it, its size in bytes, and a
/// read of one value followed by a write of it, for the tests that must hold for every kind.
/// </summary>
public sealed record FixedSizeKind(string Name, int Size, CopyKind Copy)
{
    public static readonly FixedSizeKind OfByte = new(
        "Byte", 1, static (ref reader, name, writer) => writer.WriteByte(reader.ReadByte(name)));

    public static readonly FixedSizeKind OfSByte = new(
        "SByte", 1, static (ref reader, name, writer) => writer.WriteSByte(reader.ReadSByte(name)));

    public static readonly FixedSizeKind OfInt16 = new(
        "Int16", 2, static (ref reader, name, writer) => writer.WriteInt16(reader.ReadInt16(name)));

    public static readonly FixedSizeKind OfUInt16 = new(
        "UInt16", 2, static (ref reader, name, writer) => writer.WriteUInt16(reader.ReadUInt16(name)));

    public static readonly FixedSizeKind OfInt32 = new(
        "Int32", 4, static (ref reader, name, writer) => writer.WriteInt32(reader.ReadInt32(name)));

    public static readonly FixedSizeKind OfUInt32 = new(
        "UInt32", 4, static (ref reader, name, writer) => writer.WriteUInt32(reader.ReadUInt32(name)));

    public static readonly FixedSizeKind OfInt64 = new(
        "Int64", 8, static (ref reader, name, writer) => writer.WriteInt64(reader.ReadInt64(name)));

    public static readonly FixedSizeKind OfUInt64 = new(
        "UInt64", 8, static (ref reader, name, writer) => writer.WriteUInt64(reader.ReadUInt64(name)));

    public static readonly FixedSizeKind OfBool = new(
        "Bool", 1, static (ref reader, name, writer) => writer.WriteBool(reader.ReadBool(name)));

    public static readonly FixedSizeKind OfFixed64 = new(
        "Fixed64", 8, static (ref reader, name, writer) => writer.WriteFixed64(reader.ReadFixed64(name)));

    public static readonly FixedSizeKind OfEntityId = new(
        "EntityId", 8, static (ref reader, name, writer) => writer.WriteEntityId(reader.ReadEntityId(name)));

    public static IEnumerable<TestCaseData> All() =>
        new[] { OfByte, OfSByte, OfInt16, OfUInt16, OfInt32, OfUInt32, OfInt64, OfUInt64, OfBool, OfFixed64, OfEntityId }
            .Select(static kind => new TestCaseData(kind).SetArgDisplayNames(kind.Name));

    public override string ToString() => Name;
}
