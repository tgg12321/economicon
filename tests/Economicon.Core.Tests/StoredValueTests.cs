// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using System.Text;
using System.Text.Json;
using NUnit.Framework;

namespace Economicon.Core.Tests;

/// <summary>
/// The one printer a stored value is written through, so a scenario report and a state query print the same
/// eight bytes the same way (work/m2-queries-watches/goal.md, "A query of live state").
/// </summary>
public class StoredValueTests
{
    private static readonly Fixed64 TwoAndAHalf = (Fixed64)2 + (Fixed64.One / (Fixed64)2);

    // The dense ID of a reference that points at no content (Economicon.Content's ContentRef.NoContent,
    // which Core cannot name: content sits after Core in the chain).
    private const int NoContent = -1;

    [Test]
    public void ToString_AWholeNumber_WritesItsDigits() =>
        Assert.That(StoredValue.OfAWholeNumber(-7).ToString(), Is.EqualTo("-7"));

    [Test]
    public void ToString_AnExactFraction_WritesTenDecimalPlaces() =>
        Assert.That(StoredValue.OfAnExactFraction(TwoAndAHalf).ToString(), Is.EqualTo("2.5000000000"));

    [Test]
    public void ToString_AContentReference_WritesTheDenseIdItPointsAt() =>
        Assert.That(StoredValue.OfAContentReference(3).ToString(), Is.EqualTo("3"));

    [Test]
    public void ToString_AReferenceToNoContent_WritesTheIdThatPointsAtNone() =>
        Assert.That(StoredValue.OfAContentReference(NoContent).ToString(), Is.EqualTo("-1"));

    [Test]
    public void ToString_AnEntityReference_WritesTheSlotAndReuseCounterItNames() =>
        Assert.That(StoredValue.OfAnEntity(new EntityId(7, 1)).ToString(), Is.EqualTo("7#1"));

    [Test]
    public void Kind_EachWayOfReadingEightBytes_SaysWhichItWas() =>
        Assert.That(
            new[]
            {
                StoredValue.OfAWholeNumber(1).Kind,
                StoredValue.OfAnExactFraction(Fixed64.One).Kind,
                StoredValue.OfAContentReference(1).Kind,
                StoredValue.OfAnEntity(new EntityId(1, 1)).Kind,
            },
            Is.EqualTo(
                new[]
                {
                    StoredValueKind.WholeNumber,
                    StoredValueKind.ExactFraction,
                    StoredValueKind.ContentReference,
                    StoredValueKind.EntityReference,
                }));

    [TestCase(WhileTheCultureIs.Invariant)]
    [TestCase("en-US")]
    [TestCase("tr-TR")]
    public void WriteTo_EachKind_WritesOneJsonNumberForEach(string culture)
    {
        using var _ = new WhileTheCultureIs(culture);

        var json = JsonOf(
            StoredValue.OfAWholeNumber(-7),
            StoredValue.OfAnExactFraction(TwoAndAHalf),
            StoredValue.OfAContentReference(3),
            StoredValue.OfAContentReference(NoContent));

        Assert.That(json, Is.EqualTo("[-7,2.5000000000,3,-1]"));
    }

    // An entity ID is a slot and the reuse counter that tells a live ID from the dead one that held the slot
    // before it, so it goes out whole as text instead of as the one number its eight bytes pack it into.
    [TestCase(WhileTheCultureIs.Invariant)]
    [TestCase("en-US")]
    [TestCase("tr-TR")]
    public void WriteTo_AnEntityReference_WritesItsSlotAndReuseCounterAsText(string culture)
    {
        using var _ = new WhileTheCultureIs(culture);

        Assert.That(JsonOf(StoredValue.OfAnEntity(new EntityId(7, 1))), Is.EqualTo("[\"7#1\"]"));
    }

    // A Fixed64 written through the thread's culture would come out with that culture's decimal separator and
    // sign, which is not JSON at all.
    [Test]
    public void WriteTo_AnExactFractionWhereNumbersReadDifferently_WritesThePointAndTheMinusAnyway()
    {
        using var _ = new WhileTheCultureIs(WhileTheCultureIs.WhereNumbersReadDifferently());

        Assert.That(JsonOf(StoredValue.OfAnExactFraction(-TwoAndAHalf)), Is.EqualTo("[-2.5000000000]"));
    }

    // A Fixed64 holds fractions no double can round-trip, so the digits go in as number text and never
    // through a floating-point value.
    [Test]
    public void WriteTo_AFractionNoDoubleHolds_WritesEveryDigitOfIt()
    {
        var smallest = Fixed64.FromRaw(1);

        Assert.That(JsonOf(StoredValue.OfAnExactFraction(smallest)), Is.EqualTo("[0.0000000002]"));
    }

    [Test]
    public void WriteTo_AName_WritesTheValueUnderIt()
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            StoredValue.OfAnExactFraction(TwoAndAHalf).WriteTo(writer, "value");
            writer.WriteEndObject();
        }

        Assert.That(Encoding.UTF8.GetString(stream.ToArray()), Is.EqualTo("{\"value\":2.5000000000}"));
    }

    // A decimal number prints as the shortest text it reads back from exactly, and working that text out is
    // arithmetic the lockstep tier is not allowed to do (goal.md, "Looking at it"), so the reader hands the
    // text in beside the bits and the printer only decides whether it is a JSON number or a JSON string.
    [Test]
    public void ToString_ADecimalNumber_WritesTheTextItWasHanded() =>
        Assert.That(
            StoredValue.OfAWiderDecimalNumber(BitConverter.DoubleToInt64Bits(-0.0), "-0").ToString(),
            Is.EqualTo("-0"));

    [Test]
    public void ToString_ANarrowerDecimalNumber_WritesTheTextItWasHanded() =>
        Assert.That(
            StoredValue.OfANarrowerDecimalNumber(BitConverter.SingleToInt32Bits(1.5f), "1.5").ToString(),
            Is.EqualTo("1.5"));

    [TestCase(0.0, "0")]
    [TestCase(-0.0, "-0")]
    [TestCase(double.Epsilon, "5E-324")]
    [TestCase(1.0 / 3.0, "0.3333333333333333")]
    public void WriteTo_ADecimalNumberWithAValue_WritesItsTextAsAJsonNumber(double value, string text) =>
        Assert.That(
            JsonOf(StoredValue.OfAWiderDecimalNumber(BitConverter.DoubleToInt64Bits(value), text)),
            Is.EqualTo("[" + text + "]"));

    [TestCase(0f, "0")]
    [TestCase(-0f, "-0")]
    [TestCase(float.Epsilon, "1E-45")]
    public void WriteTo_ANarrowerDecimalNumberWithAValue_WritesItsTextAsAJsonNumber(float value, string text) =>
        Assert.That(
            JsonOf(StoredValue.OfANarrowerDecimalNumber(BitConverter.SingleToInt32Bits(value), text)),
            Is.EqualTo("[" + text + "]"));

    // JSON has no way of writing these as numbers, so they go out as text; the quotes are what tells a reader
    // it is holding one of them and not a number it can compare.
    [TestCase(double.NaN, "NaN")]
    [TestCase(double.PositiveInfinity, "Infinity")]
    [TestCase(double.NegativeInfinity, "-Infinity")]
    public void WriteTo_ANotANumberOrAnInfinity_WritesItAsJsonText(double value, string text) =>
        Assert.That(
            JsonOf(StoredValue.OfAWiderDecimalNumber(BitConverter.DoubleToInt64Bits(value), text)),
            Is.EqualTo("[\"" + text + "\"]"));

    [TestCase(float.NaN, "NaN")]
    [TestCase(float.PositiveInfinity, "Infinity")]
    [TestCase(float.NegativeInfinity, "-Infinity")]
    public void WriteTo_ANarrowerNotANumberOrAnInfinity_WritesItAsJsonText(float value, string text) =>
        Assert.That(
            JsonOf(StoredValue.OfANarrowerDecimalNumber(BitConverter.SingleToInt32Bits(value), text)),
            Is.EqualTo("[\"" + text + "\"]"));

    // A not-a-number carries a payload in the bits below its exponent, and the sign bit above it: neither may
    // make the printer mistake it for a number it can write bare.
    [Test]
    public void WriteTo_ANotANumberCarryingAPayload_StillWritesItAsJsonText() =>
        Assert.That(
            JsonOf(
                StoredValue.OfAWiderDecimalNumber(unchecked((long)0xFFF8_0000_DEAD_BEEF), "NaN"),
                StoredValue.OfANarrowerDecimalNumber(unchecked((int)0xFFC0_BEEF), "NaN")),
            Is.EqualTo("[\"NaN\",\"NaN\"]"));

    // The highest whole number a column of the narrower decimals can hold sets every bit above the 31st of
    // the eight bytes it is widened into, which must not reach the exponent the printer reads.
    [Test]
    public void WriteTo_ANarrowerDecimalNumberWidenedWithItsSignBitSet_WritesItsTextAsAJsonNumber() =>
        Assert.That(
            JsonOf(StoredValue.OfANarrowerDecimalNumber(BitConverter.SingleToInt32Bits(-1.5f), "-1.5")),
            Is.EqualTo("[-1.5]"));

    [TestCase(StoredValueKind.WholeNumber, "long")]
    [TestCase(StoredValueKind.ExactFraction, "Fixed64")]
    [TestCase(StoredValueKind.ContentReference, "ContentRef")]
    [TestCase(StoredValueKind.EntityReference, "EntityId")]
    [TestCase(StoredValueKind.Binary64, "double")]
    [TestCase(StoredValueKind.Binary32, "float")]
    public void TextOf_EachKind_NamesTheTypeAColumnOfThatKindHolds(StoredValueKind kind, string expected) =>
        Assert.That(StoredValue.TextOf(kind), Is.EqualTo(expected));

    [Test]
    public void TextOf_NoKindAValueCanBe_IsRefusedNamingIt()
    {
        var refusal = Assert.Throws<ArgumentOutOfRangeException>(() => StoredValue.TextOf((StoredValueKind)9));

        Assert.That(refusal.Message, Does.Contain("9"));
    }

    private static string JsonOf(params StoredValue[] values)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartArray();
            foreach (var value in values)
            {
                value.WriteTo(writer);
            }

            writer.WriteEndArray();
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
