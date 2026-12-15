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

    [TestCase(StoredValueKind.WholeNumber, "long")]
    [TestCase(StoredValueKind.ExactFraction, "Fixed64")]
    [TestCase(StoredValueKind.ContentReference, "ContentRef")]
    [TestCase(StoredValueKind.EntityReference, "EntityId")]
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
