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

    /// <summary>What a style of either field kind sets, as a def file writes it.</summary>
    private const string Fields = """
        "background": "#010101",
        "disabledSurface": "#020202",
        "refusedSurface": "#090909",
        "foreground": "#030303",
        "disabledForeground": "#040404",
        "accent": "#050505",
        "caret": "#060606",
        "thickness": { "pixels": 1 }
        """;

    /// <summary>The faces this fixture's theme gives a number field, each unlike the others.</summary>
    private static readonly Rgba Face = new(1, 1, 1, 255);

    private static readonly Rgba DisabledFace = new(2, 2, 2, 255);

    private static readonly Rgba RefusedFace = new(9, 9, 9, 255);

    /// <summary>
    /// A theme styling both field kinds the same, and marking no focus, so the quads of a frame are the
    /// fields' own and a plain text field beside a number field is drawn from the same colours.
    /// </summary>
    private static readonly ResolvedTheme Look = Themes.Resolved(
        Themes.Style(WidgetTree.NumberField, Fields),
        Themes.Style(WidgetTree.TextField, Fields),
        Themes.Style(WidgetTree.FocusMark, """
            "thickness": { "pixels": 0 }
            """));

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private NumberFieldWidget _field = null!;
    private int _widget;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        _tree.Restyle(Look);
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

        Assert.That(_list.Quads[0].Tint, Is.EqualTo(Face));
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
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(RefusedFace));
            Assert.That(_list.GlyphRuns[0].GlyphCount, Is.EqualTo("42kg".Length), "what was typed is drawn");
        });
    }

    [Test]
    public void WriteDrawList_AFieldHoldingANumberOverItsHighest_PaintsTheRefusedFace()
    {
        _field.Editable.Show("1001");

        Draw();

        Assert.That(_list.Quads[0].Tint, Is.EqualTo(RefusedFace));
    }

    [Test]
    public void WriteDrawList_ADisabledFieldHoldingNoNumber_PaintsTheDisabledFace()
    {
        _field.Enabled = false;

        Draw();

        Assert.That(
            _list.Quads[0].Tint,
            Is.EqualTo(DisabledFace),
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
        Assert.That(_list.Quads[1].Tint, Is.EqualTo(Face));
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
        _tree.WriteDrawList(_list);
    }
}
