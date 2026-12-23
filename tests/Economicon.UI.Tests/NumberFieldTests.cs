// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a number field holds: the plain text it shows a whole number and a fixed-point step in, the number it
/// reads back out of what was typed, and why it refuses a text while keeping every character of it. The
/// system's language never reaches any of it.
/// </summary>
[TestFixture]
internal sealed class NumberFieldTests
{
    private const int PixelSize = 2;

    /// <summary>A count a field of this goal's size would hold: nothing under nothing, nothing over a thousand.</summary>
    private static NumberRange Counts => NumberRange.OfWholeNumbers(0, 1000);

    /// <summary>A rate from zero to two, which is a range of fixed-point steps and not of whole numbers.</summary>
    private static NumberRange Rates => NumberRange.OfSteps(Fixed64.Zero, (Fixed64)2);

    /// <summary>Three halves, as the step count a <see cref="Fixed64"/> is: 1.5 exactly.</summary>
    private static Fixed64 AndAHalf => Fixed64.FromRaw(3L << 31);

    [Test]
    public void ShowTheWholeNumber_AValueTheRangeHolds_ShowsItsPlainTextAndReadsItBack()
    {
        var field = AFieldOf(Counts);

        field.ShowTheWholeNumber(42);

        Assert.Multiple(() =>
        {
            Assert.That(field.Editable.Text.ToString(), Is.EqualTo("42"));
            Assert.That(field.WholeNumber, Is.EqualTo(42));
            Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.None));
            Assert.That(field.Editable.Changed, Is.False, "a value the view put in is not the player's edit");
        });
    }

    [Test]
    public void ShowTheWholeNumber_TheLowestLong_ShowsEveryDigitOfIt()
    {
        var field = AFieldOf(NumberRange.OfWholeNumbers(long.MinValue, long.MaxValue));

        field.ShowTheWholeNumber(long.MinValue);

        Assert.That(field.Editable.Text.ToString(), Is.EqualTo("-9223372036854775808"));
        Assert.That(field.WholeNumber, Is.EqualTo(long.MinValue));
    }

    [Test]
    public void ShowTheStep_AValueWithAFraction_ShowsTheShortestTextThatReadsBackAsIt()
    {
        var field = AFieldOf(Rates);

        field.ShowTheStep(AndAHalf);

        Assert.Multiple(() =>
        {
            Assert.That(field.Editable.Text.ToString(), Is.EqualTo("1.5"));
            Assert.That(field.Step, Is.EqualTo(AndAHalf));
            Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.None));
        });
    }

    [Test]
    public void ShowTheStep_AWholeValue_ShowsNoPointAndNoPlaces()
    {
        var field = AFieldOf(Rates);

        field.ShowTheStep((Fixed64)2);

        Assert.That(field.Editable.Text.ToString(), Is.EqualTo("2"));
        Assert.That(field.Step, Is.EqualTo((Fixed64)2));
    }

    [Test]
    public void ShowTheStep_Zero_ShowsOneDigit()
    {
        var field = AFieldOf(Rates);

        field.ShowTheStep(Fixed64.Zero);

        Assert.That(field.Editable.Text.ToString(), Is.EqualTo("0"));
    }

    /// <summary>
    /// The one thing the system's language could change is the point and the sign, so a field is shown and
    /// read under a culture that writes a comma for the point, a point for the group and its own sign.
    /// </summary>
    [Test]
    public void ShowTheStep_UnderACultureThatWritesADecimalComma_ShowsTheSameTextAndReadsTheSameValue()
    {
        var field = AFieldOf(NumberRange.OfSteps((Fixed64)(-2000), (Fixed64)2000));
        var was = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = ACultureThatWritesADecimalComma();

            var value = Fixed64.FromRaw(-(1234L << 32) - (1L << 31));
            field.ShowTheStep(value);

            Assert.That(field.Editable.Text.ToString(), Is.EqualTo("-1234.5"));
            Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.None));
            Assert.That(field.Step, Is.EqualTo(value), "the text read back as the value it was written from");
        }
        finally
        {
            CultureInfo.CurrentCulture = was;
        }
    }

    [Test]
    public void ShowTheWholeNumber_UnderACultureThatGroupsItsDigits_ShowsNoGroupSeparator()
    {
        var field = AFieldOf(NumberRange.OfWholeNumbers(0, 10_000_000));
        var was = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = ACultureThatWritesADecimalComma();

            field.ShowTheWholeNumber(1_234_567);

            Assert.That(field.Editable.Text.ToString(), Is.EqualTo("1234567"));
            Assert.That(field.WholeNumber, Is.EqualTo(1_234_567));
        }
        finally
        {
            CultureInfo.CurrentCulture = was;
        }
    }

    [Test]
    public void Refusal_TextTypedWithACommaForThePoint_IsRefusedUnderEveryCulture()
    {
        var field = AFieldOf(Rates);
        var was = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = ACultureThatWritesADecimalComma();
            field.Editable.Show("1,5");

            Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.NotANumber));
        }
        finally
        {
            CultureInfo.CurrentCulture = was;
        }
    }

    [Test]
    public void Refusal_LettersInTheText_IsNotANumberAndKeepsEveryCharacter()
    {
        var field = AFieldOf(Counts);
        field.ShowTheWholeNumber(12);

        field.Editable.Insert("kg");

        Assert.Multiple(() =>
        {
            Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.NotANumber));
            Assert.That(field.Editable.Text.ToString(), Is.EqualTo("12kg"), "what was typed stays in the field");
            Assert.That(field.WholeNumber, Is.EqualTo(12), "and the last number that read is still there");
        });
    }

    [Test]
    public void Refusal_AnEmptyField_IsNotANumber()
    {
        Assert.That(AFieldOf(Counts).Refusal, Is.EqualTo(NumberRefusal.NotANumber));
    }

    [Test]
    public void Refusal_AMinusSignOnItsOwn_IsNotANumberUntilTheDigitLands()
    {
        var field = AFieldOf(NumberRange.OfWholeNumbers(-100, 100));
        field.Editable.Insert("-");
        var halfway = field.Refusal;

        field.Editable.Insert("5");

        Assert.Multiple(() =>
        {
            Assert.That(halfway, Is.EqualTo(NumberRefusal.NotANumber));
            Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.None));
            Assert.That(field.WholeNumber, Is.EqualTo(-5));
        });
    }

    [Test]
    public void Refusal_AWholeNumberFieldHoldingADecimalPoint_IsNotANumber()
    {
        var field = AFieldOf(Counts);

        field.Editable.Show("12.5");

        Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.NotANumber));
    }

    [Test]
    public void Refusal_AWholeNumberPastEveryLongThereIs_IsPastWhatItsTypeHolds()
    {
        var field = AFieldOf(NumberRange.OfWholeNumbers(long.MinValue, long.MaxValue));

        field.Editable.Show("99999999999999999999");

        Assert.Multiple(() =>
        {
            Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.PastWhatItsTypeHolds));
            Assert.That(field.Editable.Text.ToString(), Is.EqualTo("99999999999999999999"));
        });
    }

    [Test]
    public void Refusal_AStepPastEveryFixed64ThereIs_IsPastWhatItsTypeHolds()
    {
        var field = AFieldOf(NumberRange.OfSteps(Fixed64.MinValue, Fixed64.MaxValue));

        field.Editable.Show("3000000000");

        Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.PastWhatItsTypeHolds));
    }

    [Test]
    public void Refusal_ANumberUnderTheLowestTheRangeHolds_IsBelowTheLowest()
    {
        var field = AFieldOf(NumberRange.OfWholeNumbers(10, 20));

        field.Editable.Show("9");

        Assert.Multiple(() =>
        {
            Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.BelowTheLowest));
            Assert.That(field.Editable.Text.ToString(), Is.EqualTo("9"));
        });
    }

    [Test]
    public void Refusal_ANumberOverTheHighestTheRangeHolds_IsAboveTheHighest()
    {
        var field = AFieldOf(Counts);
        field.ShowTheWholeNumber(1000);

        field.Editable.Insert("0");

        Assert.Multiple(() =>
        {
            Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.AboveTheHighest));
            Assert.That(field.Editable.Text.ToString(), Is.EqualTo("10000"));
            Assert.That(field.WholeNumber, Is.EqualTo(1000), "the last number the range held");
        });
    }

    [Test]
    public void Refusal_AStepOverTheHighestTheRangeHolds_IsAboveTheHighest()
    {
        var field = AFieldOf(Rates);

        field.Editable.Show("2.000000001");

        Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.AboveTheHighest));
    }

    /// <summary>
    /// A step is 2^-32, about two ten-thousand-millionths, so a text finer than that names a value between
    /// two steps: it is read as the nearer of them, exactly as a content file's number is, and not refused.
    /// </summary>
    [Test]
    public void Refusal_AStepFinerThanOneStepOverTheHighest_IsTheHighestItselfAndNotRefused()
    {
        var field = AFieldOf(Rates);

        field.Editable.Show("2.0000000001");

        Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.None));
        Assert.That(field.Step, Is.EqualTo((Fixed64)2));
    }

    [Test]
    public void Refusal_TheLowestAndTheHighestOfTheRangeThemselves_IsNone()
    {
        var field = AFieldOf(NumberRange.OfWholeNumbers(10, 20));
        field.Editable.Show("10");
        var lowest = field.Refusal;

        field.Editable.Show("20");

        Assert.That(lowest, Is.EqualTo(NumberRefusal.None));
        Assert.That(field.Refusal, Is.EqualTo(NumberRefusal.None));
    }

    [Test]
    public void WholeNumber_AFieldOfSteps_SaysWhichKindItHolds()
    {
        var field = AFieldOf(Rates);

        var refused = Assert.Throws<InvalidOperationException>(() => _ = field.WholeNumber);

        Assert.That(refused.Message, Does.Contain("Step").And.Contains("WholeNumber"));
    }

    [Test]
    public void ShowTheStep_AFieldOfWholeNumbers_SaysWhichKindItHolds()
    {
        var field = AFieldOf(Counts);

        Assert.Throws<InvalidOperationException>(() => field.ShowTheStep(Fixed64.One));
    }

    [Test]
    public void OfWholeNumbers_AHighestUnderTheLowest_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NumberRange.OfWholeNumbers(10, 9));
    }

    [Test]
    public void OfSteps_AHighestUnderTheLowest_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NumberRange.OfSteps(Fixed64.One, Fixed64.Zero));
    }

    [Test]
    public void Constructor_AFieldShorterThanTheLongestValue_IsRefused()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new NumberFieldWidget(
                new FixedAdvanceFontFace(), PixelSize, Counts, NumberRange.LongestText - 1));
    }

    private static NumberFieldWidget AFieldOf(NumberRange range) =>
        new(new FixedAdvanceFontFace(), PixelSize, range);

    // A culture that writes numbers as differently from the invariant one as a culture can: a comma for the
    // point, a point for the group separator and a sign of its own, as Economicon.Core's own display tests do.
    private static CultureInfo ACultureThatWritesADecimalComma()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NumberDecimalSeparator = ",";
        culture.NumberFormat.NumberGroupSeparator = ".";
        culture.NumberFormat.NegativeSign = "!";
        return culture;
    }
}
