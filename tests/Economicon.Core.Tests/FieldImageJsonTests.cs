// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Core.Tests;

public class FieldImageJsonTests
{
    // The 3 x 2 grid of FieldRasterizerTests: six distinct values spanning 0..8.
    private static readonly long[] Orientation = [8, 1, 2, 3, 4, 0];

    private const string Stops =
        "[\"#440154\",\"#472D7B\",\"#3B528B\",\"#2C728E\",\"#21918C\",\"#28AE80\",\"#5EC962\",\"#ADDC30\",\"#FDE725\"]";

    [TestCase(WhileTheCultureIs.Invariant)]
    [TestCase("en-US")]
    [TestCase("tr-TR")]
    public void Write_AWholeNumberGrid_WritesTheWholeDescription(string culture)
    {
        using var _ = new WhileTheCultureIs(culture);

        var json = JsonOf(new FieldRasterizer().Render(width: 3, height: 2, Orientation).Description);

        Assert.That(
            json,
            Is.EqualTo(
                "{\"width\":3,\"height\":2,\"elementType\":\"long\",\"minimum\":0,\"maximum\":8,"
                + "\"mapping\":\"viridis-9\",\"stops\":" + Stops + "}"));
    }

    [TestCase(WhileTheCultureIs.Invariant)]
    [TestCase("en-US")]
    [TestCase("tr-TR")]
    public void Write_AFixed64Grid_WritesItsRangeToTenDecimalPlaces(string culture)
    {
        using var _ = new WhileTheCultureIs(culture);
        Fixed64[] values = [(Fixed64)7, Fixed64.Zero, Fixed64.One / (Fixed64)2, -Fixed64.One - Fixed64.One / (Fixed64)2];

        var json = JsonOf(new FieldRasterizer().Render(width: 2, height: 2, values).Description);

        Assert.That(
            json,
            Is.EqualTo(
                "{\"width\":2,\"height\":2,\"elementType\":\"Fixed64\","
                + "\"minimum\":-1.5000000000,\"maximum\":7.0000000000,"
                + "\"mapping\":\"viridis-9\",\"stops\":" + Stops + "}"));
    }

    [Test]
    public void Write_TheWholeLongRange_WritesBothEndsDigitForDigit()
    {
        var json = JsonOf(
            new FieldRasterizer().Render(width: 2, height: 1, new[] { long.MinValue, long.MaxValue }).Description);

        Assert.That(json, Does.Contain("\"minimum\":-9223372036854775808,\"maximum\":9223372036854775807"));
    }

    [Test]
    public void Write_TheWholeFixed64Range_WritesBothEndsToTenDecimalPlaces()
    {
        var json = JsonOf(
            new FieldRasterizer()
                .Render(width: 2, height: 1, new[] { Fixed64.MinValue, Fixed64.MaxValue })
                .Description);

        Assert.That(
            json,
            Does.Contain("\"minimum\":-2147483648.0000000000,\"maximum\":2147483647.9999999998"));
    }

    // A decimal grid's range is text the drawer supplies, so the culture it was drawn under may not show in
    // it, and the cells the range leaves out are counted beside it (goal.md, "Looking at it").
    [TestCase(WhileTheCultureIs.Invariant)]
    [TestCase("en-US")]
    [TestCase("tr-TR")]
    public void Write_ADecimalGrid_WritesItsRangeAsTextAndCountsTheCellsLeftOut(string culture)
    {
        using var _ = new WhileTheCultureIs(culture);

        var json = JsonOf(DecimalGrid(FieldElementType.Binary64) with
        {
            MinimumText = "-1.5",
            MaximumText = "7.25",
            NotANumberCells = 2,
            InfiniteCells = 1,
        });

        Assert.That(
            json,
            Is.EqualTo(
                "{\"width\":2,\"height\":2,\"elementType\":\"double\","
                + "\"minimum\":-1.5,\"maximum\":7.25,\"notANumberCells\":2,\"infiniteCells\":1,"
                + "\"mapping\":\"viridis-9\",\"stops\":" + Stops + "}"));
    }

    [Test]
    public void Write_AGridOfNarrowDecimals_SaysWhichWidthItHeld()
    {
        var json = JsonOf(DecimalGrid(FieldElementType.Binary32) with { MinimumText = "0", MaximumText = "1" });

        Assert.That(json, Does.Contain("\"elementType\":\"float\",\"minimum\":0,\"maximum\":1"));
    }

    // Every cell no number or endless: there is no range to show, and a reader is told that rather than
    // being handed a made-up zero.
    [Test]
    public void Write_ADecimalGridWithNoFiniteCell_WritesNoRangeAndCountsEveryCell()
    {
        var json = JsonOf(DecimalGrid(FieldElementType.Binary64) with { NotANumberCells = 1, InfiniteCells = 3 });

        Assert.That(
            json,
            Does.Contain("\"minimum\":null,\"maximum\":null,\"notANumberCells\":1,\"infiniteCells\":3"));
    }

    // The counts belong to a decimal grid alone: a whole-number grid has no cell a ramp cannot colour, so
    // whoever reads its JSON is shown no field that could only ever be zero.
    [Test]
    public void Write_AWholeNumberGrid_CountsNoCellsLeftOut()
    {
        var json = JsonOf(new FieldRasterizer().Render(width: 3, height: 2, Orientation).Description);

        Assert.That(json, Does.Not.Contain("notANumberCells"));
        Assert.That(json, Does.Not.Contain("infiniteCells"));
    }

    [Test]
    public void Write_ADescriptionWithNoMapping_ThrowsNamingTheReason() =>
        Assert.That(
            () => JsonOf(default),
            Throws.ArgumentException.With.Message.Contains("mapping"));

    [Test]
    public void Write_ADescriptionWithAnUnknownElementType_ThrowsNamingTheReason() =>
        Assert.That(
            () => JsonOf(new FieldImageDescription(
                Width: 1,
                Height: 1,
                ElementType: (FieldElementType)7,
                Minimum: 0,
                Maximum: 0,
                Mapping: FieldRamp.Name,
                Stops: FieldRamp.Stops.ToArray())),
            Throws.InstanceOf<ArgumentOutOfRangeException>().With.Message.Contains("7"));

    [Test]
    public void Write_ADescriptionWithAnUnknownElementType_WritesNothingToTheStream()
    {
        using var output = new MemoryStream();
        var description = new FieldImageDescription(
            Width: 1,
            Height: 1,
            ElementType: (FieldElementType)7,
            Minimum: 0,
            Maximum: 0,
            Mapping: FieldRamp.Name,
            Stops: FieldRamp.Stops.ToArray());

        Assert.That(() => FieldImageJson.Write(description, output), Throws.InstanceOf<ArgumentOutOfRangeException>());
        Assert.That(output.Length, Is.Zero);
    }

    [Test]
    public void Write_ADescription_LeavesTheStreamOpenAndPositionedAfterTheLastByteItWrote()
    {
        using var output = new MemoryStream();
        var description = new FieldRasterizer().Render(width: 3, height: 2, Orientation).Description;

        FieldImageJson.Write(description, output);

        Assert.That(output.CanWrite, Is.True);
        Assert.That(output.Position, Is.EqualTo(output.Length));
    }

    // What a picture of a store's column reports beyond a plain grid's: whoever reads the JSON is told what
    // the picture is of before its size (work/m2-field-images/goal.md, "A grid store to a picture").
    [Test]
    public void Write_ADescriptionOfAStoresColumn_NamesTheStoreAndTheColumnBeforeTheSize()
    {
        var drawn = new FieldRasterizer().Render(width: 3, height: 2, Orientation).Description;

        var json = JsonOf(drawn with { Store = new NamespacedId("test:heights"), Column = 2 });

        Assert.That(
            json,
            Is.EqualTo(
                "{\"store\":\"test:heights\",\"column\":2,"
                + "\"width\":3,\"height\":2,\"elementType\":\"long\",\"minimum\":0,\"maximum\":8,"
                + "\"mapping\":\"viridis-9\",\"stops\":" + Stops + "}"));
    }

    private static FieldImageDescription DecimalGrid(FieldElementType elementType) => new(
        Width: 2,
        Height: 2,
        ElementType: elementType,
        Minimum: 0,
        Maximum: 0,
        Mapping: FieldRamp.Name,
        Stops: FieldRamp.Stops.ToArray());

    private static string JsonOf(FieldImageDescription description)
    {
        using var output = new MemoryStream();
        FieldImageJson.Write(description, output);
        return Encoding.UTF8.GetString(output.ToArray());
    }
}
