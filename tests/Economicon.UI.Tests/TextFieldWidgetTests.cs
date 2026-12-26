// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Render;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// The <c>engine:text-field</c> kind, read by its own state and by what it writes to a draw list, with no
/// window anywhere: the face it paints, the text inside it, the caret while it holds the keyboard, the
/// selection behind the text, and the value the game's view puts in and reads back out.
/// </summary>
[TestFixture]
internal sealed class TextFieldWidgetTests
{
    private const int Screen = 100;
    private const int PixelSize = 2;
    private const int CaretThickness = 1;

    /// <summary>Every glyph of the test face advances one pixel size, so a word is as wide as it is long.</summary>
    private const int Advance = PixelSize;

    /// <summary>
    /// The colours this fixture's theme gives a field, each unlike every other, so a quad read out of the
    /// list says which part of the field drew it.
    /// </summary>
    private static readonly Rgba Face = new(1, 1, 1, 255);

    private static readonly Rgba DisabledFace = new(2, 2, 2, 255);

    private static readonly Rgba Ink = new(3, 3, 3, 255);

    private static readonly Rgba DisabledInk = new(4, 4, 4, 255);

    private static readonly Rgba Selection = new(5, 5, 5, 255);

    private static readonly Rgba Caret = new(6, 6, 6, 255);

    private static readonly Rgba Composing = new(7, 7, 7, 255);

    private static readonly Rgba PickedInk = new(8, 8, 8, 255);

    /// <summary>
    /// A theme styling the field kind in those colours and marking no focus at all, so the quads of a frame
    /// are the field's own: the mark round a focused widget is the screen's and has its own tests.
    /// </summary>
    private static readonly ResolvedTheme Look = Themes.Resolved(
        Themes.Style(
            WidgetTree.TextField,
            $$"""
            "background": "#010101",
            "disabledSurface": "#020202",
            "foreground": "#030303",
            "disabledForeground": "#040404",
            "accent": "#050505",
            "caret": "#060606",
            "composition": "#070707",
            "selectedForeground": "#080808",
            "thickness": { "pixels": {{CaretThickness}} }
            """),
        Themes.Style(WidgetTree.FocusMark, """
            "thickness": { "pixels": 0 }
            """));

    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private TextFieldWidget _field = null!;
    private int _widget;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        _tree.Restyle(Look);
        _field = new TextFieldWidget(new FixedAdvanceFontFace(), PixelSize);
        _widget = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.TextField), new WidgetLayout { Grow = 1 }, _field);
        _list = new UiDrawList(new DrawQuad[8], new DrawGlyphRun[8], new LaidOutGlyph[512]);
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void WriteDrawList_AFieldShowingText_PaintsItsFaceAndThenTheText()
    {
        _field.Editable.Show("grain");

        Draw();

        var box = _tree.ContentBoxOf(_widget);
        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0].Rectangle, Is.EqualTo(_tree.RectangleOf(_widget)), "the field's face");
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(Face));
            Assert.That(_list.GlyphRuns.Length, Is.EqualTo(1));
            Assert.That(_list.GlyphRuns[0].X, Is.EqualTo(box.X), "the text starts at the field's left edge");
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(Ink));
            Assert.That(_list.GlyphRuns[0].GlyphCount, Is.EqualTo("grain".Length));
        });
    }

    [Test]
    public void WriteDrawList_ADisabledField_PaintsItInTheDisabledColours()
    {
        _field.Editable.Show("grain");
        _field.Enabled = false;

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(DisabledFace));
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(DisabledInk));
        });
    }

    [Test]
    public void WriteDrawList_AFieldHoldingTheKeyboard_PaintsACaretWhereTheCaretStands()
    {
        _field.Editable.Show("grain");
        _tree.Focus(_widget);

        Draw();

        var box = _tree.ContentBoxOf(_widget);
        var caret = TheQuadTinted(Caret);
        Assert.Multiple(() =>
        {
            Assert.That(caret.X, Is.EqualTo(box.X + ("grain".Length * Advance)), "after the last character");
            Assert.That(caret.Width, Is.EqualTo(CaretThickness));
            Assert.That(caret.Height, Is.EqualTo(box.Height));
        });
    }

    [Test]
    public void WriteDrawList_AFieldWithoutTheKeyboard_PaintsNoCaret()
    {
        _field.Editable.Show("grain");

        Draw();

        Assert.That(ThereIsAQuadTinted(Caret), Is.False);
    }

    [Test]
    public void WriteDrawList_AFieldWithSomethingSelected_PaintsTheSelectionUnderThoseCharacters()
    {
        _field.Editable.Show("grain depot");
        _tree.Focus(_widget);
        _field.Editable.Move(CaretStep.WordLeft, extendingTheSelection: true);

        Draw();

        var box = _tree.ContentBoxOf(_widget);
        var selection = TheQuadTinted(Selection);
        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("depot"));
            Assert.That(selection.X, Is.EqualTo(box.X + ("grain ".Length * Advance)));
            Assert.That(selection.Width, Is.EqualTo("depot".Length * Advance));
            Assert.That(selection.Height, Is.EqualTo(box.Height));
        });
    }

    /// <summary>
    /// The characters inside the selection are drawn in the ink the style keeps for picked text, so they
    /// are read against the accent the selection is filled with. Drawn in the field's plain ink they all but
    /// disappeared on a pale accent, which is what the settings screen's size field showed as it opened with
    /// the whole size selected (work/idle-game-polish/goal.md, <i>Readable at a glance</i>).
    /// </summary>
    [Test]
    public void WriteDrawList_AFieldWithSomethingSelected_DrawsThoseCharactersInTheInkKeptForPickedText()
    {
        _field.Editable.Show("grain depot");
        _tree.Focus(_widget);
        _field.Editable.Move(CaretStep.WordLeft, extendingTheSelection: true);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("depot"));
            Assert.That(_list.GlyphRuns.Length, Is.EqualTo(2), "what is before the selection, and it");
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(Ink), "the plain ink before the selection");
            Assert.That(
                _list.GlyphRuns[0].GlyphCount,
                Is.EqualTo("grain".Length),
                "the space before the selection draws nothing");
            Assert.That(_list.GlyphRuns[1].Tint, Is.EqualTo(PickedInk), "the picked ink inside it");
            Assert.That(_list.GlyphRuns[1].GlyphCount, Is.EqualTo("depot".Length));
        });
    }

    /// <summary>
    /// A selection with text on both sides of it is three runs, each placed from the start of the text, so
    /// every glyph stands where the one layout put it whichever run it is drawn in.
    /// </summary>
    [Test]
    public void WriteDrawList_AFieldWithAWordSelectedInTheMiddle_DrawsWhatIsEitherSideOfItInThePlainInk()
    {
        _field.Editable.Show("grain depot yard");
        _tree.Focus(_widget);
        _field.Editable.Move(CaretStep.WordLeft, extendingTheSelection: false);
        _field.Editable.Move(CaretStep.WordLeft, extendingTheSelection: true);

        Draw();

        var box = _tree.ContentBoxOf(_widget);
        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("depot "));
            Assert.That(_list.GlyphRuns.Length, Is.EqualTo(3), "before the selection, inside it, and after");
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(Ink));
            Assert.That(_list.GlyphRuns[0].GlyphCount, Is.EqualTo("grain".Length));
            Assert.That(_list.GlyphRuns[1].Tint, Is.EqualTo(PickedInk));
            Assert.That(_list.GlyphRuns[1].GlyphCount, Is.EqualTo("depot".Length));
            Assert.That(_list.GlyphRuns[2].Tint, Is.EqualTo(Ink));
            Assert.That(_list.GlyphRuns[2].GlyphCount, Is.EqualTo("yard".Length));
            Assert.That(_list.GlyphRuns[0].X, Is.EqualTo(box.X), "placed from the start of the text");
            Assert.That(_list.GlyphRuns[1].X, Is.EqualTo(box.X), "and so is the selection's run");
            Assert.That(_list.GlyphRuns[2].X, Is.EqualTo(box.X), "and the one after it");
        });
    }

    /// <summary>
    /// A style naming no ink for picked text leaves the selection's characters in the field's plain ink, as
    /// one run, which is what every theme written before that field said.
    /// </summary>
    [Test]
    public void WriteDrawList_AFieldStyledWithNoInkForPickedText_DrawsTheWholeTextInThePlainInk()
    {
        _tree.Restyle(Themes.Resolved(Themes.Style(WidgetTree.TextField, """
            "foreground": "#030303",
            "accent": "#050505"
            """)));
        _field.Editable.Show("grain depot");
        _tree.Focus(_widget);
        _field.Editable.Move(CaretStep.WordLeft, extendingTheSelection: true);

        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_list.GlyphRuns.Length, Is.EqualTo(1), "one run for the whole text");
            Assert.That(_list.GlyphRuns[0].Tint, Is.EqualTo(Ink));
            Assert.That(
                _list.GlyphRuns[0].GlyphCount, Is.EqualTo("grain".Length + "depot".Length));
        });
    }

    [Test]
    public void WriteDrawList_AFieldWithNothingSelected_PaintsNoSelection()
    {
        _field.Editable.Show("grain");
        _tree.Focus(_widget);

        Draw();

        Assert.That(ThereIsAQuadTinted(Selection), Is.False);
    }

    /// <summary>
    /// A theme switched under a field the player is typing in keeps what he was doing: the text, the caret,
    /// the selection and the keyboard are all still his, and the very next frame is drawn in the new look.
    /// A switch that lost a half-typed line would cost a player his work (goal.md, <i>Switching while
    /// running is smooth and complete</i>).
    /// </summary>
    [Test]
    public void Restyle_AThemeSwitchedWhileAFieldHoldsTheKeyboard_KeepsWhatWasTypedAndDrawsItInTheNewLook()
    {
        _field.Editable.Show("grain depot");
        _tree.Focus(_widget);
        _field.Editable.Move(CaretStep.WordLeft, extendingTheSelection: true);
        Draw();

        _tree.Restyle(Themes.Resolved(Themes.Style(WidgetTree.TextField, """
            "background": "#0a0a0a",
            "foreground": "#0b0b0b",
            "accent": "#0c0c0c",
            "caret": "#0d0d0d",
            "thickness": { "pixels": 1 }
            """)));
        Draw();

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("grain depot"), "the text he typed");
            Assert.That(_field.Editable.SelectedText.ToString(), Is.EqualTo("depot"), "and what he selected");
            Assert.That(_field.Editable.Caret, Is.EqualTo("grain ".Length), "and where his caret stands");
            Assert.That(_tree.IsFocused(_widget), Is.True, "and the keyboard is still the field's");
            Assert.That(_list.Quads[0].Tint, Is.EqualTo(new Rgba(10, 10, 10, 255)), "the new theme's face");
            Assert.That(ThereIsAQuadTinted(new Rgba(12, 12, 12, 255)), Is.True, "its selection");
            Assert.That(ThereIsAQuadTinted(new Rgba(13, 13, 13, 255)), Is.True, "and its caret");
            Assert.That(ThereIsAQuadTinted(Face), Is.False, "and nothing left of the theme before it");
        });
    }

    /// <summary>
    /// What an input method is still composing is marked with a line under exactly those characters, in the
    /// colour the theme gives it: a player typing Japanese, Chinese or Korean sees which characters are not
    /// his text yet, and a theme says what that line looks like.
    /// </summary>
    [Test]
    public void WriteDrawList_AFieldAnInputMethodIsComposingIn_MarksTheComposedCharactersUnderTheText()
    {
        _field.Editable.Show("grain ");
        _tree.Focus(_widget);
        _field.Editable.Compose("de", -1);

        Draw();

        var box = _tree.ContentBoxOf(_widget);
        var mark = TheQuadTinted(Composing);
        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("grain de"));
            Assert.That(mark.X, Is.EqualTo(box.X + ("grain ".Length * Advance)), "where the composition starts");
            Assert.That(mark.Width, Is.EqualTo("de".Length * Advance), "as wide as what is composed");
            Assert.That(mark.Height, Is.EqualTo(CaretThickness), "as thick as the field's own lines");
            Assert.That(mark.Y, Is.EqualTo(box.Y + box.Height - CaretThickness), "under the text");
        });
    }

    [Test]
    public void WriteDrawList_AFieldNothingIsComposingIn_MarksNothingUnderTheText()
    {
        _field.Editable.Show("grain");
        _tree.Focus(_widget);

        Draw();

        Assert.That(ThereIsAQuadTinted(Composing), Is.False);
    }

    /// <summary>
    /// Text wider than the field is scrolled so the caret shows, and the run is placed that far left of the
    /// field's edge: the clip the field draws under is what cuts off whatever hangs outside it.
    /// </summary>
    [Test]
    public void WriteDrawList_TextWiderThanTheFieldWithTheCaretAtItsEnd_PlacesTheRunLeftOfTheFieldsEdge()
    {
        _tree.SetLayout(_widget, new WidgetLayout { Width = 10 * Advance, Height = 10 });
        _tree.LayOut(Screen, Screen);
        _field.Editable.Show("grain depot and more");
        _tree.Focus(_widget);
        _tree.LayOut(Screen, Screen);

        Draw();

        var box = _tree.ContentBoxOf(_widget);
        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.ScrollInPixels, Is.GreaterThan(0), "the text was scrolled");
            Assert.That(
                _list.GlyphRuns[0].X,
                Is.EqualTo(box.X - _field.Editable.ScrollInPixels),
                "the run starts as far left of the field as the text is scrolled");
            Assert.That(
                TheQuadTinted(Caret).X,
                Is.LessThanOrEqualTo(box.X + box.Width - CaretThickness),
                "the caret is drawn inside the field");
        });
    }

    /// <summary>
    /// The caret moving in text wider than the field scrolls the text back: the tree lays a widget out again
    /// only while it reads as stale, so a field whose caret moved but whose text did not has to say it is
    /// (adversary round 1, finding 2).
    /// </summary>
    [Test]
    public void LayOut_TheCaretMovedToTheStartOfTextWiderThanTheField_ScrollsItBackIntoView()
    {
        _tree.SetLayout(_widget, new WidgetLayout { Width = 10 * Advance, Height = 10 });
        _field.Editable.Show("grain depot and more");
        _tree.Focus(_widget);
        _tree.LayOut(Screen, Screen);
        Assert.That(
            _field.Editable.ScrollInPixels, Is.GreaterThan(0), "the text starts scrolled off to the left");

        _field.Editable.Move(CaretStep.ToTheStart, extendingTheSelection: false);
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.ScrollInPixels, Is.Zero, "the field scrolled back to the text's start");
            Assert.That(
                _field.Editable.CaretInPixels(new FixedAdvanceFontFace(), PixelSize)
                    - _field.Editable.ScrollInPixels,
                Is.InRange(0, _tree.ContentBoxOf(_widget).Width),
                "the caret stands inside the field's box");
        });
    }

    [Test]
    public void TakesFocus_AnEnabledFieldAndADisabledOne_AnswersOnlyForTheEnabledOne()
    {
        Assert.That(_tree.TakesFocus(_widget), Is.True, "an enabled field");

        _field.Enabled = false;

        Assert.That(_tree.TakesFocus(_widget), Is.False, "a disabled field");
    }

    [Test]
    public void Show_AValueFromTheGamesView_LeavesTheFieldReadingAsUnchanged()
    {
        _field.Editable.Show("grain");

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("grain"));
            Assert.That(_field.Editable.Caret, Is.EqualTo("grain".Length), "the caret is left at the end");
            Assert.That(_field.Editable.Changed, Is.False, "the view put it there, not the player");
        });
    }

    [Test]
    public void Insert_TypedTextAfterAValueWasShown_MarksTheFieldChangedUntilTheChangeIsTaken()
    {
        _field.Editable.Show("grain");

        _field.Editable.Insert("s");

        Assert.That(_field.Editable.Changed, Is.True, "the player typed");

        _field.Editable.TakeTheChange();

        Assert.Multiple(() =>
        {
            Assert.That(_field.Editable.Changed, Is.False, "the view has submitted it");
            Assert.That(_field.Editable.Text.ToString(), Is.EqualTo("grains"), "the text stays as it is");
        });
    }

    private void Draw()
    {
        _tree.LayOut(Screen, Screen);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list);
    }

    private bool ThereIsAQuadTinted(Rgba tint)
    {
        foreach (var quad in _list.Quads)
        {
            if (quad.Tint == tint)
            {
                return true;
            }
        }

        return false;
    }

    private LaidOutRect TheQuadTinted(Rgba tint)
    {
        foreach (var quad in _list.Quads)
        {
            if (quad.Tint == tint)
            {
                return quad.Rectangle;
            }
        }

        Assert.Fail(FormattableString.Invariant($"No quad of the frame is tinted {tint}."));
        return default;
    }
}
