// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.UI;
using NUnit.Framework;

namespace SampleScreen.Run.Tests;

/// <summary>
/// A person at the window using the sample's screen: the mouse at pixel positions, the wheel, the keys the
/// loaded packs bind and the characters the system makes of them all reach the screen over the engine's one
/// connection from a window's input to a screen of widgets, which the sample sets and writes nothing of
/// (goal.md, <i>The screen runs</i>). Nothing here names a widget to the screen: every press is a position in
/// the window's own pixels and every key is a key, so a screen laid out somewhere else answers nowhere.
/// </summary>
/// <remarks>
/// The window is hidden, unfocusable and asks for no graphics device: these tests are about what the window's
/// events do to the screen, not about what it draws, and the owner games on the machine the tests run on
/// (docs/agents/workflow.md). The frames are this fixture's own, driving the sample's connection exactly as
/// the host drives an input step: the frame's events are pumped, handed to the screen, and what a press asked
/// the game for is run between frames.
/// </remarks>
[NonParallelizable]
internal sealed class SampleScreenWindowInputTests
{
    /// <summary>The size the screen is written at, which it is laid out at here so a unit is a pixel.</summary>
    private const int Width = 1920;

    private const int Height = 1080;

    private const string Title = "Economicon sample screen input test";

    private const string StepButton = "samplescreen:step";

    private const string Tabs = "samplescreen:sheets";

    private const string Table = "samplescreen:entries";

    private const string NoteField = "samplescreen:note";

    /// <summary>What a test types into the field, which is not what any frame put there.</summary>
    private const string Typed = "note";

    /// <summary>Which column a test sorts the table by: its readings, which are not its starting order.</summary>
    private const int ReadingColumn = 2;

    /// <summary>The tab a test chooses, which is not the one the screen opens on.</summary>
    private const int TheSecondTab = 1;

    /// <summary>How many notches a test turns the wheel, which is more rows than the table shows at once.</summary>
    private const int ARollOfTheWheel = -4;

    private App _app = null!;
    private Window _window = null!;
    private EventPump _pump = null!;
    private InjectedInput _injected = null!;
    private OpenedScreen _screen = null!;
    private WindowInput _input = null!;
    private long _clicks;
    private long _atMilliseconds;

    [OneTimeSetUp]
    public void CreateTheAppAndAHiddenWindow()
    {
        _app = new App(createGpuDevice: false);
        _window = new Window(_app, Title, Width, Height, visible: false, focusable: false);
        _pump = new EventPump(_app);
        _injected = new InjectedInput(_window);
    }

    [OneTimeTearDown]
    public void DisposeTheWindowAndTheApp()
    {
        _window.Dispose();
        _app.Dispose();
    }

    [SetUp]
    public void OpenTheScreenBehindTheWindow()
    {
        _clicks = 0;
        _atMilliseconds = 0;
        _screen = new OpenedScreen(() => _clicks++);
        _input = new WindowInput(_screen.View, _screen.Keys, new InMemoryClipboard(), () => _atMilliseconds);

        // One tick and one frame before any test, so the screen is showing published rows and every widget
        // has the box the pointer is tested against: a table with no rows has no header to press.
        ScreenFrames.TakeTheNextTickOf(_screen.World, _screen.View);
        _screen.View.Tree.LayOut(Width, Height);

        // The pointer starts in the furthest corner, so a test that puts it on a widget is what first hovers
        // that widget rather than the zero a window reports before any mouse has moved.
        _injected.MoveMouse(Width - 1, Height - 1, 0, 0);
        DrawTheNextFrame();
    }

    [TearDown]
    public void CloseTheScreen() => _screen.Dispose();

    // The bug this catches: a sample whose window takes the mouse but never hands it to the screen, so a
    // player can see the tabs and never choose one, which no test by widget ID would notice.
    [Test]
    public void ClickingTheSecondTabsHeader_AtItsOwnPixels_ChoosesThatTab()
    {
        var tabs = _screen.View.Tree.StateOf<TabsWidget>(_screen.View.Tree.WidgetOf(Tabs));
        Assert.That(tabs.Chosen, Is.Zero, "the tab the screen opens on");
        var header = tabs.HeaderOf(TheSecondTab);

        ClickAt(header.X + (header.Width / 2), header.Y + (header.Height / 2));

        Assert.That(tabs.Chosen, Is.EqualTo(TheSecondTab));
    }

    // The bug this catches: a table a player cannot sort by hand, because the press that sorts it is a press
    // on a header and nothing carries the window's presses onto the headers.
    [Test]
    public void ClickingATableHeader_AtItsOwnPixels_SortsTheTableByThatColumn()
    {
        var table = _screen.View.Tree.StateOf<TableWidget>(_screen.View.Tree.WidgetOf(Table));
        Assert.That(table.SortedColumn, Is.EqualTo(TableWidget.SourceOrder), "the order the rows arrive in");
        var header = table.HeaderOf(ReadingColumn);

        ClickAt(header.X + (header.Width / 2), header.Y + (header.Height / 2));

        Assert.That(table.SortedColumn, Is.EqualTo(ReadingColumn));
    }

    // The bug this catches: a wheel the window reports and the screen never hears of, leaving a table of
    // thousands of rows showing only the rows a layout happened to start it on.
    [Test]
    public void TurningTheWheelOverTheTable_ScrollsIt()
    {
        var table = _screen.View.Tree.StateOf<TableWidget>(_screen.View.Tree.WidgetOf(Table));
        var box = _screen.View.Tree.PixelRectangleOf(_screen.View.Tree.WidgetOf(Table));
        Assert.That(table.ScrollOffset, Is.Zero, "the top of the table");

        _injected.MoveMouse(box.X + (box.Width / 2), box.Y + (box.Height / 2), 0, 0);
        DrawTheNextFrame();
        _injected.ScrollWheel(0, ARollOfTheWheel);
        DrawTheNextFrame();

        Assert.That(table.ScrollOffset, Is.GreaterThan(0));
    }

    // The bug this catches: a button that looks pressed under the pointer and orders nothing, because what a
    // press asks the game for is run between frames and the sample never runs it for a press of its own.
    [Test]
    public void ClickingTheStepButton_AtItsOwnPixels_GivesTheCommandItsLayoutBound()
    {
        var box = _screen.View.Tree.PixelRectangleOf(_screen.View.Tree.WidgetOf(StepButton));

        ClickAt(box.X + (box.Width / 2), box.Y + (box.Height / 2));

        Assert.That(_clicks, Is.EqualTo(1));
    }

    // The bug this catches: a field a player clicks into and cannot type in, because the characters the
    // system made of the keys reach the window and stop there.
    [Test]
    public void TypingAfterClickingTheField_PutsTheCharactersInIt()
    {
        var box = _screen.View.Tree.PixelRectangleOf(_screen.View.Tree.WidgetOf(NoteField));
        ClickAt(box.X + (box.Width / 2), box.Y + (box.Height / 2));

        _injected.TypeText(Typed);
        DrawTheNextFrame();

        Assert.That(
            _screen.View.Tree.TextOf(_screen.View.Tree.WidgetOf(NoteField)).ToString(), Is.EqualTo(Typed));
    }

    // The bug this catches: a screen no keyboard reaches, because the keys the packs bind are read against
    // the game's own bindings and never told to the screen as the move they name.
    [Test]
    public void PressingTheKeyBoundToTheNextWidget_GivesTheFirstWidgetTheKeyboard()
    {
        var key = TheKeyBoundTo(NavigationActions.IdOf(NavigationAction.FocusTheNext));
        Assert.That(
            _screen.View.Tree.Focused, Is.EqualTo(WidgetTree.NoWidget), "nothing holds the keyboard yet");

        PressAndRelease(key);

        Assert.That(
            _screen.View.Tree.IdOf(_screen.View.Tree.Focused),
            Is.EqualTo(StepButton),
            "the first widget of the screen that takes the keyboard");
    }

    // The bug this catches: a player using the keyboard alone who can move onto the button and never press
    // it, because what a key activated is named for the owner to run and the sample runs only clicks.
    [Test]
    public void ActivatingTheFocusedStepButtonByKey_GivesTheCommandItsLayoutBound()
    {
        PressAndRelease(TheKeyBoundTo(NavigationActions.IdOf(NavigationAction.FocusTheNext)));
        Assert.That(_screen.View.Tree.IdOf(_screen.View.Tree.Focused), Is.EqualTo(StepButton));

        PressAndRelease(TheKeyBoundTo(NavigationActions.IdOf(NavigationAction.Activate)));

        Assert.That(_clicks, Is.EqualTo(1));
    }

    /// <summary>
    /// The key the loaded packs put one action on, read off the bindings rather than written down here: the
    /// keys are the packs' to say, so a pack that moves one moves these tests with it.
    /// </summary>
    private Key TheKeyBoundTo(NamespacedId action)
    {
        foreach (var key in Enum.GetValues<Key>())
        {
            if (_screen.Keys.TryAction(key, _pump.Input, out var bound) && bound.Equals(action))
            {
                return key;
            }
        }

        Assert.Fail($"No pack beside the sample binds a key to '{action}'.");
        return default;
    }

    // A click as the window reports one: the pointer moved onto the spot, pressed there and let go there,
    // each in a frame of its own, because a press and a release in one frame is not what a mouse does.
    private void ClickAt(int x, int y)
    {
        _injected.MoveMouse(x, y, 0, 0);
        DrawTheNextFrame();
        _injected.PressMouseButton(MouseButton.Left, x, y);
        DrawTheNextFrame();
        _injected.ReleaseMouseButton(MouseButton.Left, x, y);
        DrawTheNextFrame();
    }

    private void PressAndRelease(Key key)
    {
        _injected.PressKey(key);
        DrawTheNextFrame();
        _injected.ReleaseKey(key);
        DrawTheNextFrame();
    }

    // One frame of the run as the host runs it: the window's events are pumped, handed to the screen through
    // the sample's one connection, the system is asked for text while a field holds the keyboard, what a
    // press asked the game for is run between frames, and the screen is laid out again so the next frame's
    // pointer is tested against the boxes this one left.
    private void DrawTheNextFrame()
    {
        _atMilliseconds++;
        _pump.NextFrame();
        var taken = _input.WhatTheScreenTookOfTheWindowsInput(_pump.Input);
        AskTheSystemForText(taken.TextIsBeingTyped);
        _ = _input.PressWhatWasClicked();
        _screen.View.Draw(Width, Height, TreeJson.ADrawList());
    }

    // What a host does with what the screen took: a window delivers no typed character until text input has
    // been started on it, so a field holding the keyboard is what starts it (GameHost.Input.cs).
    private void AskTheSystemForText(bool beingTyped)
    {
        if (_window.TextInputStarted == beingTyped)
        {
            return;
        }

        if (beingTyped)
        {
            _window.StartTextInput();
        }
        else
        {
            _window.StopTextInput();
        }
    }
}
