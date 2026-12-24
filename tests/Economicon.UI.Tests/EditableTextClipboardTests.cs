// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Platform;
using NUnit.Framework;
using static Economicon.UI.Tests.EditableTextTests;

namespace Economicon.UI.Tests;

/// <summary>
/// Copy, cut and paste, which go through the host's clipboard object. Every test here holds an
/// <see cref="InMemoryClipboard"/>, so none of them touches the clipboard the person at the PC is using.
/// </summary>
internal sealed class EditableTextClipboardTests
{
    [Test]
    public void Copy_WithSomethingSelected_PutsTheSelectionOnTheClipboardAndLeavesTheTextAlone()
    {
        var clipboard = new InMemoryClipboard();
        var field = FieldHolding("abcd", 1);
        field.Move(CaretStep.Right, extendingTheSelection: true);
        field.Move(CaretStep.Right, extendingTheSelection: true);

        field.Copy(clipboard);

        Assert.Multiple(() =>
        {
            Assert.That(clipboard.ReadText(), Is.EqualTo("bc"));
            Assert.That(field.Text.ToString(), Is.EqualTo("abcd"));
            Assert.That(field.HasSelection, Is.True);
        });
    }

    [Test]
    public void Copy_WithNothingSelected_LeavesTheClipboardAsItWas()
    {
        var clipboard = new InMemoryClipboard();
        clipboard.WriteText("what was there");
        var field = FieldHolding("abcd", 1);

        field.Copy(clipboard);

        Assert.That(clipboard.ReadText(), Is.EqualTo("what was there"));
    }

    [Test]
    public void Cut_WithSomethingSelected_PutsItOnTheClipboardAndTakesItOutOfTheField()
    {
        var clipboard = new InMemoryClipboard();
        var field = FieldHolding("abcd", 1);
        field.Move(CaretStep.Right, extendingTheSelection: true);
        field.Move(CaretStep.Right, extendingTheSelection: true);

        field.Cut(clipboard);

        Assert.Multiple(() =>
        {
            Assert.That(clipboard.ReadText(), Is.EqualTo("bc"));
            Assert.That(field.Text.ToString(), Is.EqualTo("ad"));
            Assert.That(field.Caret, Is.EqualTo(1));
            Assert.That(field.HasSelection, Is.False);
        });
    }

    [Test]
    public void Cut_WithNothingSelected_TakesNothingAndLeavesTheClipboardAsItWas()
    {
        var clipboard = new InMemoryClipboard();
        clipboard.WriteText("what was there");
        var field = FieldHolding("abcd", 1);

        field.Cut(clipboard);

        Assert.Multiple(() =>
        {
            Assert.That(clipboard.ReadText(), Is.EqualTo("what was there"));
            Assert.That(field.Text.ToString(), Is.EqualTo("abcd"));
        });
    }

    [Test]
    public void Paste_WhereTheCaretStands_PutsTheClipboardsTextIn()
    {
        var clipboard = new InMemoryClipboard();
        clipboard.WriteText("XY");
        var field = FieldHolding("abcd", 2);

        var refused = field.Paste(clipboard);

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("abXYcd"));
            Assert.That(field.Caret, Is.EqualTo(4));
            Assert.That(refused, Is.Zero);
        });
    }

    [Test]
    public void Paste_OverASelection_ReplacesIt()
    {
        var clipboard = new InMemoryClipboard();
        clipboard.WriteText("XY");
        var field = FieldHolding("abcd", 0);
        field.SelectAll();

        field.Paste(clipboard);

        Assert.That(field.Text.ToString(), Is.EqualTo("XY"));
    }

    [Test]
    public void Paste_MoreThanTheFieldHolds_KeepsWhatFitsAndRefusesTheRest()
    {
        var clipboard = new InMemoryClipboard();
        clipboard.WriteText("abcdefgh");
        var field = new EditableText(5);
        field.Insert("ab");

        var refused = field.Paste(clipboard);

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("ababc"));
            Assert.That(refused, Is.EqualTo(5));
            Assert.That(field.Caret, Is.EqualTo(5));
        });
    }

    [Test]
    public void Paste_TextWithLineBreaks_PutsNoSecondLineInTheField()
    {
        var clipboard = new InMemoryClipboard();
        clipboard.WriteText("one\r\ntwo");
        var field = new EditableText(32);

        field.Paste(clipboard);

        Assert.That(field.Text.ToString(), Is.EqualTo("onetwo"));
    }

    [Test]
    public void Paste_FromAnEmptyClipboard_ChangesNothing()
    {
        var field = FieldHolding("abcd", 2);

        var refused = field.Paste(new InMemoryClipboard());

        Assert.Multiple(() =>
        {
            Assert.That(field.Text.ToString(), Is.EqualTo("abcd"));
            Assert.That(field.Caret, Is.EqualTo(2));
            Assert.That(refused, Is.Zero);
        });
    }

    [Test]
    public void Copy_WithNoClipboard_IsRefused()
    {
        var field = FieldHolding("abcd", 0);
        field.SelectAll();

        Assert.Multiple(() =>
        {
            Assert.That(() => field.Copy(null!), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => field.Cut(null!), Throws.TypeOf<ArgumentNullException>());
            Assert.That(() => field.Paste(null!), Throws.TypeOf<ArgumentNullException>());
        });
    }
}
