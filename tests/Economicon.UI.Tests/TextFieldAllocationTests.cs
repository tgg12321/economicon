// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a frame of a screen holding a text field costs: a press placing the caret, a drag extending the
/// selection, the release, then a layout and a draw of the text, the selection and the caret. Nothing on
/// that path may allocate, because a collection in the middle of a frame is a hitch. A number field is here
/// too: it reads its text as a number on the same path, which the face it is drawn in depends on.
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
internal sealed class TextFieldAllocationTests
{
    private const int Screen = 200;
    private const int PixelSize = 2;
    private const int FieldHeight = 20;
    private const int WarmUpFrames = 20;
    private const int MeasuredFrames = 1_000;

    /// <summary>A point inside the field, which sits at the top of the screen.</summary>
    private const int DownTheField = 10;

    /// <summary>A clipboard no edit of these frames reaches, because none of them copies, cuts or pastes.</summary>
    private static readonly Clipboard Nothing = new InMemoryClipboard();

    private WidgetTree _tree = null!;
    private UiDrawList _drawList = null!;
    private TextFieldWidget _field = null!;
    private NumberFieldWidget _number = null!;
    private int _numberWidget;
    private int _frames;

    [SetUp]
    public void BuildTheScreen()
    {
        _tree = new WidgetTree();
        _field = new TextFieldWidget(new FixedAdvanceFontFace(), PixelSize);
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.TextField),
            new WidgetLayout { Height = FieldHeight },
            _field);
        _field.Editable.Show("grain depot and a good deal more text than the field is wide");
        _number = new NumberFieldWidget(
            new FixedAdvanceFontFace(), PixelSize, NumberRange.OfWholeNumbers(0, 1000));
        _numberWidget = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.NumberField),
            new WidgetLayout { Height = FieldHeight },
            _number);
        _number.ShowTheWholeNumber(500);
        _drawList = new UiDrawList(new DrawQuad[64], new DrawGlyphRun[8], new LaidOutGlyph[512]);
        _tree.LayOut(Screen, Screen);
    }

    [Test]
    public void RunFrame_PressingDraggingAndDrawingATextField_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => RunFrame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_field.Editable.HasSelection, Is.True, "the drags reached the field");
            Assert.That(_field.IsSelecting, Is.False, "and each of them ended");
        });
    }

    /// <summary>
    /// Typing a digit into the number field and taking it out again, every frame: the text moves both ways,
    /// so the number is read afresh and the field is drawn refused on the frames the digit is in it.
    /// </summary>
    [Test]
    public void RunFrame_TypingIntoANumberFieldAndDrawingIt_AllocatesNothing()
    {
        _tree.Focus(_numberWidget);

        var allocated = Allocation.Measure(WarmUpFrames, MeasuredFrames, _ => RunNumberFrame());

        Assert.Multiple(() =>
        {
            Assert.That(allocated, Is.Zero);
            Assert.That(_number.Editable.Text.ToString(), Is.EqualTo("500"), "the digits typed came back off");
            Assert.That(_number.Refusal, Is.EqualTo(NumberRefusal.None));
        });
    }

    // A digit typed and taken back off, then the layout and draw of the whole screen: the number field is
    // refused halfway through, which is the face the second draw asks for.
    private void RunNumberFrame()
    {
        _ = _tree.Type("0");
        DrawTheScreen();
        _ = _tree.Edit(EditAction.DeleteBack, Nothing);
        DrawTheScreen();
    }

    private void DrawTheScreen()
    {
        _tree.LayOut(Screen, Screen);
        _drawList.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_drawList, WidgetLooks.Neutral);
    }

    // A whole press, drag and release over the field, with the drag landing somewhere else each frame so
    // that the selection and the scroll really move.
    private void RunFrame()
    {
        var to = 4 + (_frames++ % 32);
        _tree.ReportPointer(
            new PointerFrame(2, DownTheField) { WentDown = true, IsDown = true }, WidgetLooks.Neutral);
        _tree.ReportPointer(new PointerFrame(to, DownTheField) { IsDown = true }, WidgetLooks.Neutral);
        _tree.ReportPointer(new PointerFrame(to, DownTheField) { WentUp = true }, WidgetLooks.Neutral);
        DrawTheScreen();
    }
}
