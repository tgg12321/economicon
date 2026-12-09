// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Testing;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

// The stand-in mod marks a struct of its own, and the build writes its writer and reader the way it writes
// the engine's: a mod's saved data gets the same bytes on every machine and the same refusals as the engine's.
public class WidgetSaleTests
{
    private const int Limit = 64;

    // A sale whose bytes count up from 01, so the golden line shows each member where the mod declares it,
    // low byte first. Each member is named, so one that moves in the declaration moves in the bytes here.
    private static readonly WidgetSale CountingUp = new(
        Buyer: EntityId.Parse("67305985#134678021"),
        Widgets: 0x100F_0E0D_0C0B_0A09,
        Price: Fixed64.FromRaw(0x1817_1615_1413_1211),
        Earned: 0x201F_1E1D_1C1B_1A19);

    [Test]
    public void Read_OfASaleTheModWrote_IsTheSaleWithNothingLeftOver()
    {
        var sale = new WidgetSale(Buyer: EntityId.Parse("3#1"), Widgets: 4, Price: WidgetPricing.PriceOf(4), Earned: 100);
        var writer = new ByteWriter(Limit);

        WidgetSale.Write(writer, sale);
        var reader = new ByteReader(writer.Written);
        var readBack = WidgetSale.Read(ref reader);
        reader.ExpectEnd();

        Assert.That(readBack, Is.EqualTo(sale));
    }

    [Test]
    public void Write_OfASale_GivesTheBytesOfTheGoldenFile() =>
        Golden.Verify(
            "WidgetSale default: " + Hex(Written(default)) + "\n"
            + "WidgetSale bytes counting up from 01 (0x04030201#0x08070605 buys): " + Hex(Written(CountingUp)) + "\n",
            "WidgetSale");

    // A refusal inside a mod's struct names that struct and its member, as one inside an engine struct does.
    [Test]
    public void Read_OfASaleCutShortInsideAMember_IsRefusedNamingTheModsStructAndMember()
    {
        var written = Written(CountingUp);

        var refusal = Assert.Throws<ByteFormatException>(() => ReadSale(written.AsSpan(0, 19)));

        Assert.That(refusal.Message, Is.EqualTo("At byte 16, reading WidgetSale.Price (Fixed64): needs 8 bytes, 3 left."));
    }

    private static byte[] Written(WidgetSale sale)
    {
        var writer = new ByteWriter(Limit);
        WidgetSale.Write(writer, sale);
        return writer.Written.ToArray();
    }

    private static WidgetSale ReadSale(ReadOnlySpan<byte> input)
    {
        var reader = new ByteReader(input);
        return WidgetSale.Read(ref reader);
    }

    private static string Hex(byte[] bytes) =>
        string.Join(' ', bytes.Select(static one => one.ToString("x2", CultureInfo.InvariantCulture)));
}
