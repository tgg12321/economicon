// SPDX-License-Identifier: AGPL-3.0-only

using CsCheck;

namespace Economicon.Core.Tests;

/// <summary>Generated values of the byte format's kinds and of a marked struct, shared by its property tests.</summary>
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

    public static readonly Gen<EntityId> AnyEntity = WithEdges(
        Gen.Select(Gen.Int[0, int.MaxValue], Gen.UInt, static (slot, reuse) => EntityId.Parse($"{slot}#{reuse}")),
        default,
        EntityId.Parse("2147483647#4294967295"));

    /// <summary>Any value of the marked struct the tests declare, each member with its kind's edges.</summary>
    public static readonly Gen<Order> AnyOrder =
        from lane in WithEdges(Gen.Byte, byte.MinValue, byte.MaxValue)
        from shift in WithEdges<sbyte>(Gen.SByte, 0, sbyte.MinValue, sbyte.MaxValue, -1)
        from floor in WithEdges<short>(Gen.Short, 0, short.MinValue, short.MaxValue, -1)
        from bench in WithEdges(Gen.UShort, ushort.MinValue, ushort.MaxValue)
        from batch in WithEdges(Gen.Int, 0, int.MinValue, int.MaxValue, -1)
        from serial in WithEdges(Gen.UInt, uint.MinValue, uint.MaxValue)
        from quantity in WithEdges(Gen.Long, 0, long.MinValue, long.MaxValue, -1)
        from stamp in WithEdges(Gen.ULong, ulong.MinValue, ulong.MaxValue)
        from rush in Gen.Bool
        from price in WithEdges(
            Gen.Long.Select(Fixed64.FromRaw), Fixed64.Zero, Fixed64.MinValue, Fixed64.MaxValue, Fixed64.Epsilon)
        from buyer in AnyEntity
        from holder in AnyEntity
        from weight in WithEdges(Gen.Long, 0, long.MinValue, long.MaxValue, -1)
        select new Order
        {
            Lane = lane,
            Shift = shift,
            Floor = floor,
            Bench = bench,
            Batch = batch,
            Serial = serial,
            Quantity = quantity,
            Stamp = stamp,
            Rush = rush,
            Price = price,
            Buyer = buyer,
            Crate = new Crate(holder, weight),
        };

    /// <summary>
    /// Left to chance a generator may never draw the values where a width or a sign goes wrong, so they are
    /// drawn as often as everything else together.
    /// </summary>
    public static Gen<T> WithEdges<T>(Gen<T> any, params T[] edges) => Gen.OneOf<T>(Gen.OneOf(edges), any);

    /// <summary>The bytes the writer gives for each generated value.</summary>
    public static Gen<byte[]> Written<T>(Gen<T> values, Action<ByteWriter, T> write) =>
        values.Select(value =>
        {
            var writer = new ByteWriter(WriterLimit);
            write(writer, value);
            return writer.Written.ToArray();
        });
}
