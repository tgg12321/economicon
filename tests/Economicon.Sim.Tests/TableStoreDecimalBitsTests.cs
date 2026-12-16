// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>
/// A table store's decimal columns hold, write and hash the bits of the values put in them, whatever those
/// bits mean: the two zeros, the two infinities, a NaN with a payload and a subnormal value come back as they
/// went in (work/m2-tier-a-stores/goal.md, "Saved and hashed as they lie").
/// </summary>
public class TableStoreDecimalBitsTests
{
    private const int WideColumn = 0;
    private const int NarrowColumn = 1;

    // Version, two columns, six rows, then a type code per column padded to a multiple of eight bytes.
    private const string HeaderHex = "01000000" + "02000000" + "0600000000000000" + "0405000000000000";

    // The special values' bits, little-endian: +0, -0, +infinity, -infinity, the NaN with its payload, and
    // the smallest subnormal value.
    private const string WideValuesHex =
        "0000000000000000"
        + "0000000000000080"
        + "000000000000F07F"
        + "000000000000F0FF"
        + "EFBEADDE0000F87F"
        + "0100000000000000";

    private const string NarrowValuesHex =
        "00000000"
        + "00000080"
        + "0000807F"
        + "000080FF"
        + "EFBEC07F"
        + "01000000";

    private static readonly NamespacedId Drift = new("test:drift");

    /// <summary>
    /// Catches a column that normalises what is put in it: a quiet NaN whose payload is dropped, a negative
    /// zero turned positive or a subnormal value flushed to zero would read back as another value's bits.
    /// </summary>
    [Test]
    public void ReadAndWrite_ADecimalColumnOfTheSpecialValues_GiveBackTheSameBits()
    {
        var table = Filled(NewTableOfBothWidths());

        Assert.Multiple(() =>
        {
            Assert.That(WideBitsOf(table), Is.EqualTo(WideBits()));
            Assert.That(NarrowBitsOf(table), Is.EqualTo(NarrowBits()));
        });
    }

    /// <summary>
    /// Catches a byte form that writes a decimal value as anything but its IEEE 754 bits, little-endian: the
    /// value a save, a replay or another machine's snapshot reads back is these bytes and nothing else.
    /// </summary>
    [Test]
    public void WriteBytes_OfTheSpecialValues_IsTheirBitsLittleEndian() =>
        Assert.That(
            Convert.ToHexString(BytesOf(Filled(NewTableOfBothWidths()))),
            Is.EqualTo(HeaderHex + WideValuesHex + NarrowValuesHex));

    /// <summary>
    /// Catches a read back that reconstructs a decimal value from its bytes instead of taking the bytes as
    /// they lie, which would give a table that hashes differently from the one it was saved from.
    /// </summary>
    [Test]
    public void ReadBytes_OfTheBytesOfTheSpecialValues_IsTheSameBitsAndTheSameHash()
    {
        var written = Filled(NewTableOfBothWidths());
        var read = NewTableOfBothWidths();

        read.ReadBytes(BytesOf(written));

        Assert.Multiple(() =>
        {
            Assert.That(WideBitsOf(read), Is.EqualTo(WideBits()));
            Assert.That(NarrowBitsOf(read), Is.EqualTo(NarrowBits()));
            Assert.That(read.Hash(), Is.EqualTo(written.Hash()));
        });
    }

    /// <summary>
    /// Catches a hash taken over values rather than bits: the two zeros compare equal as numbers, so a store
    /// that hashed them as numbers would call a world holding one equal to a world holding the other.
    /// </summary>
    [Test]
    public void Hash_OfTablesDifferingOnlyInTheSignOfAZero_Differs()
    {
        var positive = Filled(NewTableOfBothWidths());
        var negative = Filled(NewTableOfBothWidths());

        negative.Write<double>(WideColumn)[0] = -0.0;
        negative.Write<float>(NarrowColumn)[0] = -0f;

        Assert.That(negative.Hash(), Is.Not.EqualTo(positive.Hash()));
    }

    /// <summary>
    /// Catches a hash taken over values rather than bits the other way round: NaN compares equal to no
    /// number at all, so a store that compared numbers could not tell two payloads apart either.
    /// </summary>
    [Test]
    public void Hash_OfTablesDifferingOnlyInANaNsPayload_Differs()
    {
        var one = Filled(NewTableOfBothWidths());
        var other = Filled(NewTableOfBothWidths());

        other.Write<double>(WideColumn)[NaNRow] = BitConverter.UInt64BitsToDouble(SpecialDecimals.OtherNaNBits);
        other.Write<float>(NarrowColumn)[NaNRow] = BitConverter.UInt32BitsToSingle(SpecialDecimals.OtherNarrowNaNBits);

        Assert.That(other.Hash(), Is.Not.EqualTo(one.Hash()));
    }

    private static int NaNRow => SpecialDecimals.Count - 2;

    private static TableStore NewTableOfBothWidths() =>
        new(Drift, SpecialDecimals.Count, typeof(double), typeof(float));

    private static TableStore Filled(TableStore table)
    {
        SpecialDecimals.Binary64.CopyTo(table.Write<double>(WideColumn));
        SpecialDecimals.Binary32.CopyTo(table.Write<float>(NarrowColumn));
        return table;
    }

    private static ulong[] WideBitsOf(TableStore table) =>
        [.. table.Read<double>(WideColumn).ToArray().Select(BitConverter.DoubleToUInt64Bits)];

    private static uint[] NarrowBitsOf(TableStore table) =>
        [.. table.Read<float>(NarrowColumn).ToArray().Select(BitConverter.SingleToUInt32Bits)];

    private static ulong[] WideBits() =>
        [.. SpecialDecimals.Binary64.Select(BitConverter.DoubleToUInt64Bits)];

    private static uint[] NarrowBits() =>
        [.. SpecialDecimals.Binary32.Select(BitConverter.SingleToUInt32Bits)];

    private static byte[] BytesOf(TableStore store)
    {
        var writer = new ArrayBufferWriter<byte>();
        store.WriteBytes(writer);
        return writer.WrittenSpan.ToArray();
    }
}
