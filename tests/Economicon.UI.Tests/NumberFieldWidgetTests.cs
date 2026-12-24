// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The <c>engine:number-field</c> kind on a screen: typed in through the keyboard like any field, and drawn
/// in a face of its own while what it holds is not a number its range takes, so the player sees which field
/// he has to put right.
/// </summary>
[TestFixture]
internal sealed class NumberFieldWidgetTests
{
    private const int Screen = 100;
    private const int PixelSize = 2;

    private static readonly TextFieldLooks Fields = new()
    {
        Background = new Rgba(1, 1, 1, 255),
        DisabledBackground = new Rgba(2, 2, 2, 255),
        RefusedBackground = new Rgba(9, 9, 9, 255),
        Text = new Rgba(3, 3, 3, 255),
        DisabledText = new Rgba(4, 4, 4, 255),
        Selection = new Rgba(5, 5, 5, 255),
        Caret = new Rgba(6, 6, 6, 255),
        CaretThickness = 1,
        DoubleClickMilliseconds = 400,
    };

    private static readonly WidgetLooks Looks =
        WidgetLooks.Neutral with { TextField = Fields, FocusMarkThickness = 0 };

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private NumberFieldWidget _field = null!;
    private int _widget;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        _field = new NumberFieldWidget(
            new FixedAdvanceFontFace(), PixelSize, NumberRange.OfWholeNumbers(0, 1000));
        _widget = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.NumberField), new WidgetLayout { Grow = 1 }, _field);
        _list = new UiDrawList(new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[512]);
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void WriteDrawList_AFieldHoldingANumberItsRangeTakes_PaintsTheUsualFace()
    {
        _field.ShowTheWholeNumber(42);

        Draw();

        Assert.That(_list.Quads[0].Tint, Is.EqualTo(Fields.Background));
    }

    // A number field shows its value through the same call a text field does, so the composition a view
    // overwrites must be forgotten here too (adversary round 1, finding 1).
    [Test]
    public void ShowTheWholeNumber_WhileAMethodIsComposing_LeavesTheCommitOnTheEndOfTheNumber()
    {
        _tree.Focus(_widget);
        _tree.Compose("\u306b\u307b", caret: -1);

        _field.ShowTheWholeNumber(42);
        _tree.Type("7");

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("427"));
            Assert.That(_field.Editable.IsComposing, Is.False);
        });
    }

    [Test]
    public void WriteDrawList_AFieldHoldingSomethingThatIsNoNumber_PaintsTheRefusedFace()
    {
        _field.ShowTheWholeNumber(42);
        _field.Editable.Insert("kg");

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(Fields.RefusedBackground));
            Assert.That(_list.GlyphRuns[0].GlyphCount, Is.EqualTo("42kg".Length), "what was typed is drawn");
        });
    }

    [Test]
    public void WriteDrawList_AFieldHoldingANumberOverItsHighest_PaintsTheRefusedFace()
    {
        _field.Editable.Show("1001");

        Draw();

        Assert.That(_list.Quads[0].Tint, Is.EqualTo(Fields.RefusedBackground));
    }

    [Test]
    public void WriteDrawList_ADisabledFieldHoldingNoNumber_PaintsTheDisabledFace()
    {
        _field.Enabled = false;

        Draw();

        Assert.That(
            _list.Quads[0].Tint,
            Is.EqualTo(Fields.DisabledBackground),
            "a field nobody can type in is drawn as disabled, whatever it holds");
    }

    [Test]
    public void WriteDrawList_APlainTextField_IsNeverPaintedTheRefusedFace()
    {
        var text = new TextFieldWidget(new FixedAdvanceFontFace(), PixelSize);
        _ = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.TextField), new WidgetLayout { Grow = 1 }, text);
        text.Editable.Show("kg");

        Draw();

        // Neither field holds the keyboard or a selection, so each wrote one quad: its own face.
        Assert.That(_list.Quads[1].Tint, Is.EqualTo(Fields.Background));
    }

    [Test]
    public void Type_LettersIntoANumberField_KeepsThemAndRefusesTheNumber()
    {
        _field.ShowTheWholeNumber(7);
        _tree.Focus(_widget);

        var typed = _tree.Type("x");

        Assert.Multiple(() =>
        {
            Assert.That(typed, Is.EqualTo(_widget), "the field takes the keyboard like any other");
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("7x"));
            Assert.That(_field.Refusal, Is.EqualTo(NumberRefusal.NotANumber));
            Assert.That(_field.WholeNumber, Is.EqualTo(7));
        });
    }

    [Test]
    public void Type_ADigitThatTakesTheNumberOverItsHighest_KeepsItAndRefusesTheNumber()
    {
        _field.ShowTheWholeNumber(100);
        _tree.Focus(_widget);

        _ = _tree.Type("0");
        _ = _tree.Type("0");

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("10000"));
            Assert.That(_field.Refusal, Is.EqualTo(NumberRefusal.AboveTheHighest));
        });
    }

    [Test]
    public void Edit_BackspaceOverTheDigitThatWasTooMuch_LeavesTheNumberRead()
    {
        _field.ShowTheWholeNumber(1000);
        _tree.Focus(_widget);
        _ = _tree.Type("0");

        _ = _tree.Edit(EditAction.DeleteBack, new InMemoryClipboard());

        Assert.Multiple(() =>
        {
            Assert.That(_field.Refusal, Is.EqualTo(NumberRefusal.None));
            Assert.That(_field.WholeNumber, Is.EqualTo(1000));
        });
    }

    [Test]
    public void KindFor_TheNumberFieldAndTheTextField_AreTwoKindsOfTheirOwn()
    {
        Assert.That(
            _tree.KindFor(WidgetTree.NumberField), Is.Not.EqualTo(_tree.KindFor(WidgetTree.TextField)));
    }

    private void Draw()
    {
        _tree.LayOut(Screen, Screen);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, Looks);
    }
}
