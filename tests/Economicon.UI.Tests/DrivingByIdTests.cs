// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Driving a screen by widget ID with no window anywhere: a click put at the centre of what is visible of a
/// widget and reported as a real mouse's frame, the keyboard moved to a widget by name, text typed into the
/// widget that holds it, and each reason an input by ID is refused.
/// </summary>
[TestFixture]
internal sealed class DrivingByIdTests
{
    private const int Screen = 100;
    private const int Half = Screen / 2;
    private const int PixelSize = 2;
    private const int RowHeight = 20;
    private const int Rows = 10;
    private const long Frame = 7;
    private const long At = 1_000;

    /// <summary>How long the pointer rests between two frames of it, which a note's delay is read against.</summary>
    private const long Rested = 250;


    private WidgetTree _tree = null!;
    private ScreenCopy _copy = null!;

    [SetUp]
    public void SetUp()
    {
        _tree = new WidgetTree();
        _copy = new ScreenCopy();
    }

    [Test]
    public void Click_AButtonById_LeavesItPressedInTheNextTree()
    {
        var button = Added(WidgetTree.Button, Button(), "save");
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Click("save", At), Is.EqualTo(InputRefusal.None));
            Assert.That(TheStateOf(button), Is.EqualTo("pressed=true labelFits=true"));
        });
    }

    [Test]
    public void Click_ACheckboxById_TurnsItOnInTheNextTree()
    {
        var widget = Added(
            WidgetTree.Checkbox, new CheckboxWidget("pause", new FixedAdvanceFontFace(), PixelSize), "pause");
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Click("pause", At), Is.EqualTo(InputRefusal.None));
            Assert.That(TheStateOf(widget), Does.Contain("checked=true"));
        });
    }

    [Test]
    public void Click_AWidgetNamedByItsPlaceInTheTree_ClicksIt()
    {
        var checkbox = new CheckboxWidget("pause", new FixedAdvanceFontFace(), PixelSize);
        Added(WidgetTree.Checkbox, checkbox, id: null);
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Click("/0", At), Is.EqualTo(InputRefusal.None));
            Assert.That(checkbox.Checked, Is.True);
        });
    }

    [Test]
    public void Click_AListAScrollContainerShowsTheTopHalfOf_PicksTheRowAtTheCentreOfWhatIsVisible()
    {
        var list = ListInAScrollContainer();
        _tree.LayOut(Screen, Screen);

        // The list is 100 tall inside a container showing its top 50, so the pointer goes to 25 and picks the
        // second row, not the third one the middle of the whole list would land in.
        Assert.Multiple(() =>
        {
            Assert.That(_tree.Click("rows", At), Is.EqualTo(InputRefusal.None));
            Assert.That(list.SelectedRow, Is.EqualTo(1));
        });
    }

    [Test]
    public void Click_AWidgetTheScreenDoesNotKnow_IsRefusedAsNoSuchWidget()
    {
        Added(WidgetTree.Button, Button(), "save");
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.Click("cancel", At), Is.EqualTo(InputRefusal.NoSuchWidget));
    }

    [Test]
    public void Click_AButtonUnderATabThatIsNotChosen_IsRefusedAsHidden()
    {
        AddTabs();
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.Click("second", At), Is.EqualTo(InputRefusal.Hidden));
    }

    [Test]
    public void Click_ADisabledButton_IsRefusedAsDisabledRatherThanAsCovered()
    {
        var button = Button();
        button.Enabled = false;
        Added(WidgetTree.Button, button, "save");
        _tree.LayOut(Screen, Screen);

        // A disabled button takes no pointer, so what the pointer hits says nothing about why: the refusal
        // comes from the widget's own state.
        Assert.That(_tree.Click("save", At), Is.EqualTo(InputRefusal.Disabled));
    }

    [Test]
    public void Click_AButtonAnotherWidgetIsDrawnOver_IsRefusedAsCovered()
    {
        var column = _tree.KindFor(WidgetTree.Column);
        var top = _tree.Add(WidgetTree.Root, column, new WidgetLayout { Height = RowHeight });
        _tree.Add(WidgetTree.Root, column, new WidgetLayout { Width = Screen, Height = Half + RowHeight });
        _tree.Add(
            top,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Width = Screen, Height = Screen },
            Button(),
            id: "save");
        _tree.LayOut(Screen, Screen);

        // Nothing clips the button down to the row holding it, so it reaches under the sibling drawn after
        // it, and that sibling holds the middle of the button.
        Assert.That(_tree.Click("save", At), Is.EqualTo(InputRefusal.Covered));
    }

    [Test]
    public void Click_AButtonAScrollContainerHasClippedAway_IsRefusedAsCovered()
    {
        var scroll = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = Half });
        var kind = _tree.KindFor(WidgetTree.Button);
        _tree.Add(scroll, kind, new WidgetLayout { Width = Screen, Height = Half }, Button(), id: "first");
        _tree.Add(scroll, kind, new WidgetLayout { Width = Screen, Height = Half }, Button(), id: "second");
        _tree.LayOut(Screen, Screen);
        _tree.ScrollTo(scroll, Half);
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.Click("first", At), Is.EqualTo(InputRefusal.Covered));
    }

    [Test]
    public void Click_ALabel_IsRefusedAsTakingNoPointer()
    {
        Added(WidgetTree.Text, new TextWidget("warmth", new FixedAdvanceFontFace(), PixelSize), "title");
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.Click("title", At), Is.EqualTo(InputRefusal.TakesNoPointer));
    }

    [Test]
    public void Focus_AFieldById_GivesItTheKeyboard()
    {
        var widget = Added(WidgetTree.TextField, Field(), "name");
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Focus("name"), Is.EqualTo(InputRefusal.None));
            Assert.That(_tree.Focused, Is.EqualTo(widget));
            Assert.That(IsFocusedInTheNextTree(widget), Is.True);
        });
    }

    [Test]
    public void Focus_ALabel_IsRefusedAsTakingNoFocus()
    {
        Added(WidgetTree.Text, new TextWidget("warmth", new FixedAdvanceFontFace(), PixelSize), "title");
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.Focus("title"), Is.EqualTo(InputRefusal.TakesNoFocus));
    }

    [Test]
    public void Focus_ADisabledField_IsRefusedAsDisabled()
    {
        var field = Field();
        field.Enabled = false;
        Added(WidgetTree.TextField, field, "name");
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.Focus("name"), Is.EqualTo(InputRefusal.Disabled));
    }

    [Test]
    public void Focus_AWidgetUnderATabThatIsNotChosen_IsRefusedAsHidden()
    {
        AddTabs();
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.Focus("second"), Is.EqualTo(InputRefusal.Hidden));
    }

    [Test]
    public void Focus_AWidgetTheScreenDoesNotKnow_IsRefusedAsNoSuchWidget()
    {
        Added(WidgetTree.TextField, Field(), "name");
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.Focus("age"), Is.EqualTo(InputRefusal.NoSuchWidget));
    }

    [Test]
    public void TypeInto_AFieldById_PutsTheTextInItForTheNextTreeAndLeavesItFocused()
    {
        var widget = Added(WidgetTree.TextField, Field(), "name");
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.TypeInto("name", "Anna"), Is.EqualTo(InputRefusal.None));
            Assert.That(_tree.Focused, Is.EqualTo(widget));
            Assert.That(TheTextOf(widget), Is.EqualTo("Anna"));
        });
    }

    [Test]
    public void TypeInto_AButtonById_IsRefusedAsTakingNoKeyboardAndLeavesTheFocusWhereItWas()
    {
        Added(WidgetTree.Button, Button(), "save");
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.TypeInto("save", "Anna"), Is.EqualTo(InputRefusal.TakesNoKeyboard));
            Assert.That(_tree.Focused, Is.EqualTo(WidgetTree.NoWidget));
        });
    }

    [Test]
    public void TypeInto_AWidgetTheScreenDoesNotKnow_IsRefusedAsNoSuchWidget()
    {
        Added(WidgetTree.TextField, Field(), "name");
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.TypeInto("age", "Anna"), Is.EqualTo(InputRefusal.NoSuchWidget));
    }

    [Test]
    public void PointAt_AWidgetById_LeavesThePointerRestingOnItInTheNextTree()
    {
        var button = Added(WidgetTree.Button, Button(), "save");
        _tree.LayOut(Screen, Screen);

        Assert.Multiple(() =>
        {
            Assert.That(_tree.PointAt("save", At), Is.EqualTo(InputRefusal.None));
            Assert.That(_tree.IsHovered(button), Is.True);
            Assert.That(
                TheStateOf(button), Is.EqualTo("pressed=false labelFits=true"), "a pointer that rests presses nothing");
        });
    }

    [Test]
    public void PointAt_TheSameWidgetTwice_RestsThePointerForTheTimeBetweenTheTwoFrames()
    {
        Added(WidgetTree.Button, Button(), "save");
        _tree.LayOut(Screen, Screen);

        _tree.PointAt("save", At);
        _tree.PointAt("save", At + Rested);

        Assert.That(
            _tree.MillisecondsHovered,
            Is.EqualTo(Rested),
            "what a note's own delay is measured against");
    }

    [Test]
    public void PointAt_AWidgetUnderATabThatIsNotChosen_IsRefusedAsHidden()
    {
        AddTabs();
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.PointAt("second", At), Is.EqualTo(InputRefusal.Hidden));
    }

    [Test]
    public void PointAt_AWidgetTheScreenDoesNotKnow_IsRefusedAsNoSuchWidget()
    {
        Added(WidgetTree.Button, Button(), "save");
        _tree.LayOut(Screen, Screen);

        Assert.That(_tree.PointAt("age", At), Is.EqualTo(InputRefusal.NoSuchWidget));
    }

    private static ButtonWidget Button() => new("save", new FixedAdvanceFontFace(), PixelSize);

    private static TextFieldWidget Field() => new(new FixedAdvanceFontFace(), PixelSize);

    private int Added(NamespacedId kind, object? state, string? id) =>
        _tree.Add(WidgetTree.Root, _tree.KindFor(kind), new WidgetLayout { Grow = 1 }, state, id: id);

    // A list of ten rows of twenty, twice as tall as the container showing it, so that the middle of what is
    // visible of it and the middle of the whole of it are different rows.
    private ListWidget ListInAScrollContainer()
    {
        var names = new string[Rows];
        for (var row = 0; row < Rows; row++)
        {
            names[row] = row.ToString(CultureInfo.InvariantCulture);
        }

        var list = new ListWidget(new WrittenRows([names]), RowHeight, new FixedAdvanceFontFace(), PixelSize);
        var scroll = _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Height = Half });
        _tree.Add(
            scroll, _tree.KindFor(WidgetTree.List), new WidgetLayout { Height = Screen }, list, id: "rows");
        return list;
    }

    // Two tabs of one button each, with the first chosen, so the second button is on the screen and not shown.
    private void AddTabs()
    {
        var tabs = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Tabs),
            new WidgetLayout { Grow = 1 },
            new TabsWidget(["one", "two"], RowHeight, 2, new FixedAdvanceFontFace(), PixelSize));
        var kind = _tree.KindFor(WidgetTree.Button);
        _tree.Add(tabs, kind, new WidgetLayout { Grow = 1 }, Button(), id: "first");
        _tree.Add(tabs, kind, new WidgetLayout { Grow = 1 }, Button(), id: "second");
    }

    private bool IsFocusedInTheNextTree(int widget)
    {
        _copy.Take(_tree, Frame);
        return _copy.IsFocused(widget);
    }

    private string TheTextOf(int widget)
    {
        _copy.Take(_tree, Frame);
        return new string(_copy.TextOf(widget));
    }

    // Every field one widget's kind reported about it, as "name=value", read from a copy taken after the
    // input: the tree an agent reads next.
    private string TheStateOf(int widget)
    {
        _copy.Take(_tree, Frame);
        return Fields.Of(_copy, widget);
    }
}
