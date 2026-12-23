// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;
using static Economicon.UI.Tests.EditableTextTests;

namespace Economicon.UI.Tests;

/// <summary>
/// Where the caret sits in pixels and how far text wider than the field is scrolled to keep it in view. The
/// face advances one pixel size a character and kerns nothing, so every number here is characters times the
/// pixel size.
/// </summary>
internal sealed class EditableTextScrollTests
{
    private const int PixelSize = 8;

    /// <summary>Four characters of this face fit a field this wide.</summary>
    private const int FieldWidth = 4 * PixelSize;

    [Test]
    public void CaretInPixels_AtTheStartOfTheText_IsTheLeftEdge()
    {
        var field = FieldHolding("abcdef", 0);

        Assert.That(field.CaretInPixels(TheFace(), PixelSize), Is.Zero);
    }

    [Test]
    public void CaretInPixels_AfterSomeCharacters_IsThePenAfterThem()
    {
        var field = FieldHolding("abcdef", 3);

        Assert.That(field.CaretInPixels(TheFace(), PixelSize), Is.EqualTo(3 * PixelSize));
    }

    [Test]
    public void ScrollToShowTheCaret_TextNarrowerThanTheField_ScrollsNothing()
    {
        var field = FieldHolding("ab", 2);

        field.ScrollToShowTheCaret(TheFace(), PixelSize, FieldWidth);

        Assert.That(field.ScrollInPixels, Is.Zero);
    }

    [Test]
    public void ScrollToShowTheCaret_TextWiderThanTheFieldWithTheCaretAtItsEnd_ScrollsTheCaretIntoView()
    {
        var field = FieldHolding("abcdefgh", 8);

        field.ScrollToShowTheCaret(TheFace(), PixelSize, FieldWidth);

        Assert.Multiple(() =>
        {
            // Eight characters at this size, four of which fit: the four before the caret are on screen.
            Assert.That(field.ScrollInPixels, Is.EqualTo(4 * PixelSize));
            Assert.That(
                field.CaretInPixels(TheFace(), PixelSize) - field.ScrollInPixels, Is.EqualTo(FieldWidth));
        });
    }

    [Test]
    public void ScrollToShowTheCaret_TheCaretBackAtTheStartOfWideText_ScrollsBackToTheLeftEdge()
    {
        var field = FieldHolding("abcdefgh", 8);
        field.ScrollToShowTheCaret(TheFace(), PixelSize, FieldWidth);

        field.Move(CaretStep.ToTheStart, extendingTheSelection: false);
        field.ScrollToShowTheCaret(TheFace(), PixelSize, FieldWidth);

        Assert.That(field.ScrollInPixels, Is.Zero);
    }

    [Test]
    public void ScrollToShowTheCaret_ACaretAlreadyInView_LeavesTheScrollWhereItWas()
    {
        var field = FieldHolding("abcdefgh", 8);
        field.ScrollToShowTheCaret(TheFace(), PixelSize, FieldWidth);
        var scrolled = field.ScrollInPixels;

        field.Move(CaretStep.Left, extendingTheSelection: false);
        field.ScrollToShowTheCaret(TheFace(), PixelSize, FieldWidth);

        Assert.That(field.ScrollInPixels, Is.EqualTo(scrolled));
    }

    [Test]
    public void ScrollToShowTheCaret_TextCutBackToLessThanTheField_LeavesNoEmptyGapOnTheRight()
    {
        var field = FieldHolding("abcdefgh", 8);
        field.ScrollToShowTheCaret(TheFace(), PixelSize, FieldWidth);
        field.SelectAll();

        field.Insert("ab");
        field.ScrollToShowTheCaret(TheFace(), PixelSize, FieldWidth);

        Assert.That(field.ScrollInPixels, Is.Zero);
    }

    [Test]
    public void ScrollToShowTheCaret_AFieldOfNoWidth_IsRefused()
    {
        var field = FieldHolding("abcdefgh", 8);

        Assert.That(
            () => field.ScrollToShowTheCaret(TheFace(), PixelSize, 0),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    private static FixedAdvanceFontFace TheFace() => new();
}
