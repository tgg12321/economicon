// SPDX-License-Identifier: AGPL-3.0-only

using CsCheck;

namespace Economicon.Core.Tests;

/// <summary>Generated values of the byte format's variable-size kinds, shared by its property tests.</summary>
internal static class ByteFormatGens
{
    /// <summary>The most bytes a generated text or block has.</summary>
    public const int LengthLimit = 64;

    private const int MostBytesInACharacter = 4;

    private const int WriterLimit = 1024;

    /// <summary>
    /// Any text .NET can hold that is also Unicode: characters of one, two, three and four bytes, and never
    /// half of a surrogate pair.
    /// </summary>
    public static readonly Gen<string> AnyText =
        Gen.OneOf(Gen.Int[0x00, 0x7F], Gen.Int[0x80, 0x7FF], Gen.Int[0x800, 0xD7FF], Gen.Int[0xE000, 0x10FFFF])
            .Array[0, LengthLimit / MostBytesInACharacter]
            .Select(static characters => string.Concat(characters.Select(char.ConvertFromUtf32)));

    public static readonly Gen<byte[]> AnyBytes = Gen.Byte.Array[0, LengthLimit];

    // One side of an ID, from the characters the ID rule allows.
    private static readonly Gen<string> IdPart =
        Gen.Char["abcdefghijklmnopqrstuvwxyz0123456789_-."].Array[1, 20].Select(static part => new string(part));

    public static readonly Gen<NamespacedId> AnyId =
        Gen.Select(IdPart, IdPart, static (pack, name) => new NamespacedId($"{pack}:{name}"));

    /// <summary>The bytes the writer gives for each generated value.</summary>
    public static Gen<byte[]> Written<T>(Gen<T> values, Action<ByteWriter, T> write) =>
        values.Select(value =>
        {
            var writer = new ByteWriter(WriterLimit);
            write(writer, value);
            return writer.Written.ToArray();
        });
}
