// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The kinds of the byte format whose size never changes, each with what the format calls it, its size in
/// bytes and its read, for the tests that must hold for every one of them.
/// </summary>
internal static class FixedSizeKinds
{
    public static IEnumerable<TestCaseData> All() =>
    [
        Kind("Byte", 1, static (ref reader, name) => reader.ReadByte(name)),
        Kind("SByte", 1, static (ref reader, name) => reader.ReadSByte(name)),
        Kind("Int16", 2, static (ref reader, name) => reader.ReadInt16(name)),
        Kind("UInt16", 2, static (ref reader, name) => reader.ReadUInt16(name)),
        Kind("Int32", 4, static (ref reader, name) => reader.ReadInt32(name)),
        Kind("UInt32", 4, static (ref reader, name) => reader.ReadUInt32(name)),
        Kind("Int64", 8, static (ref reader, name) => reader.ReadInt64(name)),
        Kind("UInt64", 8, static (ref reader, name) => reader.ReadUInt64(name)),
        Kind("Bool", 1, static (ref reader, name) => reader.ReadBool(name)),
        Kind("Fixed64", 8, static (ref reader, name) => reader.ReadFixed64(name)),
        Kind("EntityId", 8, static (ref reader, name) => reader.ReadEntityId(name)),
    ];

    private static TestCaseData Kind(string kind, int size, ReadKind read) =>
        new TestCaseData(kind, size, read).SetArgDisplayNames(kind);
}
