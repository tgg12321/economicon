// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A widget a layout file puts on the screen only while one of the view model's readings says so
/// (<c>shownWhile</c>): a line about something that is happening, and the button that ends it, are written
/// once and are on the screen only while it is happening. The reading hides the widget whole - it takes no
/// space, is not drawn, takes no click and takes no keyboard - and a pack naming a reading the view model has
/// not, or one that holds no truth, hears about it at load.
/// </summary>
public class WidgetShownWhileTests
{
    private const int PixelSize = 13;

    private const string Screen = "testpack.screens:main";

    private const string View = ScreenPacks.View;

    private const int AWindow = 400;

    /// <summary>The height each of the three texts below asks for, in logical pixels.</summary>
    private const int LineHeight = 20;

    // Three texts in a column, the middle one on the screen only while the view model reads as freezing, so a
    // test reads where the third sits with the middle one hidden and with it shown.
    private const string AColumnWhoseMiddleLineComesAndGoes = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main",
            "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:body",
            "screen": "testpack.screens:main", "kind": "engine:column" },
          { "type": "engine:widget", "id": "testpack.screens:place",
            "screen": "testpack.screens:main", "kind": "engine:text",
            "holder": "testpack.screens:body", "binding": "Place", "height": { "pixels": 20 } },
          { "type": "engine:widget", "id": "testpack.screens:warning",
            "screen": "testpack.screens:main", "kind": "engine:text",
            "holder": "testpack.screens:body", "text": "Freezing over",
            "shownWhile": "Freezing", "height": { "pixels": 20 } },
          { "type": "engine:widget", "id": "testpack.screens:warm",
            "screen": "testpack.screens:main", "kind": "engine:button",
            "holder": "testpack.screens:body", "text": "Warm", "command": "warm",
            "height": { "pixels": 20 } }
        ]
        """;

    // A button on the screen only while the view model reads as freezing, which is what an agent drives by ID.
    private const string AButtonThatComesAndGoes = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main",
            "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:warm",
            "screen": "testpack.screens:main", "kind": "engine:button",
            "text": "Warm", "command": "warm", "shownWhile": "Freezing",
            "height": { "pixels": 20 } }
        ]
        """;

    [Test]
    public void Build_AWidgetShownWhileAReadingThatIsFalse_LeavesItOffTheScreen()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView { Freezing = false };
        var tree = TheScreenOf(folder, AColumnWhoseMiddleLineComesAndGoes, view, out _);

        Assert.That(tree.IsShown(tree.WidgetOf("testpack.screens:warning")), Is.False);
    }

    [Test]
    public void Build_AWidgetShownWhileAReadingThatIsTrue_PutsItOnTheScreen()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView { Freezing = true };
        var tree = TheScreenOf(folder, AColumnWhoseMiddleLineComesAndGoes, view, out _);

        Assert.That(tree.IsShown(tree.WidgetOf("testpack.screens:warning")), Is.True);
    }

    [Test]
    public void Refresh_TheReadingThatShowsAWidgetTurningTrue_PutsItOnTheScreen()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView { Freezing = false };
        var tree = TheScreenOf(folder, AColumnWhoseMiddleLineComesAndGoes, view, out var bound);
        var warning = tree.WidgetOf("testpack.screens:warning");

        view.Freezing = true;
        var written = bound.Refresh(-1);

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(1), "the one widget whose reading moved");
            Assert.That(tree.IsShown(warning), Is.True);
            Assert.That(bound.Refresh(-1), Is.Zero, "and a frame in which the reading stood still writes none");
        });
    }

    [Test]
    public void Refresh_TheReadingThatShowsAWidgetTurningFalse_TakesItOffTheScreen()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView { Freezing = true };
        var tree = TheScreenOf(folder, AColumnWhoseMiddleLineComesAndGoes, view, out var bound);
        var warning = tree.WidgetOf("testpack.screens:warning");

        view.Freezing = false;
        bound.Refresh(-1);

        Assert.That(tree.IsShown(warning), Is.False);
    }

    /// <summary>
    /// The space is the whole point: a line hidden in the middle of a column leaves no hole where it was, so
    /// the widget under it moves up by its own height and by the container's gap.
    /// </summary>
    [Test]
    public void LayOut_AColumnWhoseMiddleLineIsHidden_LeavesItNeitherSpaceNorGap()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView { Freezing = true };
        var tree = TheScreenOf(folder, AColumnWhoseMiddleLineComesAndGoes, view, out var bound);
        tree.LayOut(AWindow, AWindow);
        var shownAt = tree.RectangleOf(tree.WidgetOf("testpack.screens:warm")).Y;

        view.Freezing = false;
        bound.Refresh(-1);
        tree.LayOut(AWindow, AWindow);

        Assert.Multiple(() =>
        {
            Assert.That(
                tree.RectangleOf(tree.WidgetOf("testpack.screens:warm")).Y,
                Is.EqualTo(shownAt - LineHeight),
                "the button moves up by the hidden line's own height, the column writing no gap");
            Assert.That(
                tree.RectangleOf(tree.WidgetOf("testpack.screens:warning")).Height,
                Is.Zero,
                "and the hidden line holds no box of its own for anything to read");
        });
    }

    [Test]
    public void WidgetUnder_ThePointAHiddenWidgetWasLaidOutAt_FindsWhatIsBehindItInstead()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView { Freezing = true };
        var tree = TheScreenOf(folder, AColumnWhoseMiddleLineComesAndGoes, view, out var bound);
        tree.LayOut(AWindow, AWindow);
        var box = tree.PixelRectangleOf(tree.WidgetOf("testpack.screens:warning"));
        var middle = (X: box.X + (box.Width / 2), Y: box.Y + (box.Height / 2));
        Assert.That(tree.WidgetUnder(middle.X, middle.Y), Is.EqualTo(tree.WidgetOf("testpack.screens:warning")));

        view.Freezing = false;
        bound.Refresh(-1);
        tree.LayOut(AWindow, AWindow);

        Assert.That(
            tree.WidgetUnder(middle.X, middle.Y),
            Is.Not.EqualTo(tree.WidgetOf("testpack.screens:warning")),
            "a hidden widget is hit-tested as it is drawn, which is not at all");
    }

    [Test]
    public void Click_AWidgetTheReadingHides_IsRefusedAsHidden()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView { Freezing = false };
        var tree = TheScreenOf(folder, AButtonThatComesAndGoes, view, out _);
        tree.LayOut(AWindow, AWindow);

        var refusal = tree.Click("testpack.screens:warm", atMilliseconds: 0);

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.Hidden));
            Assert.That(view.Warmth, Is.Zero, "and the command the button gives reached nothing");
        });
    }

    [Test]
    public void Focus_AWidgetTheReadingHides_IsRefusedAsHidden()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView { Freezing = false };
        var tree = TheScreenOf(folder, AButtonThatComesAndGoes, view, out _);
        tree.LayOut(AWindow, AWindow);

        var refusal = tree.Focus("testpack.screens:warm");

        Assert.Multiple(() =>
        {
            Assert.That(refusal, Is.EqualTo(InputRefusal.Hidden));
            Assert.That(tree.Focused, Is.EqualTo(WidgetTree.NoWidget));
        });
    }

    [Test]
    public void FocusTheNext_OnAScreenWhoseOnlyButtonIsHidden_GivesTheKeyboardToNothing()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView { Freezing = false };
        var tree = TheScreenOf(folder, AButtonThatComesAndGoes, view, out _);
        tree.LayOut(AWindow, AWindow);

        var focused = tree.FocusTheNext();

        Assert.Multiple(() =>
        {
            Assert.That(focused, Is.False, "a hidden widget is in no tab sequence");
            Assert.That(tree.Focused, Is.EqualTo(WidgetTree.NoWidget));
        });
    }

    /// <summary>
    /// A container reads the field too, which is how a pack hides a line and its button together: whatever
    /// the container holds is as far off the screen as the container itself.
    /// </summary>
    [Test]
    public void Build_AContainerShownWhileAReadingThatIsFalse_LeavesWhatItHoldsOffTheScreenToo()
    {
        using var folder = TestFolder.Create();
        const string AHiddenRowHoldingAButton = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:body",
                "screen": "testpack.screens:main", "kind": "engine:row",
                "shownWhile": "Freezing", "height": { "pixels": 20 } },
              { "type": "engine:widget", "id": "testpack.screens:warm",
                "screen": "testpack.screens:main", "kind": "engine:button",
                "holder": "testpack.screens:body", "text": "Warm", "command": "warm" }
            ]
            """;
        var view = new WarmthView { Freezing = false };
        var tree = TheScreenOf(folder, AHiddenRowHoldingAButton, view, out _);
        tree.LayOut(AWindow, AWindow);

        Assert.Multiple(() =>
        {
            Assert.That(tree.IsShown(tree.WidgetOf("testpack.screens:body")), Is.False);
            Assert.That(tree.IsShown(tree.WidgetOf("testpack.screens:warm")), Is.False);
            Assert.That(
                tree.Click("testpack.screens:warm", atMilliseconds: 0),
                Is.EqualTo(InputRefusal.Hidden));
        });
    }

    [Test]
    public void Load_AWidgetShownWhileAReadingNoViewModelHas_ReportsThePackTheFileAndTheLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string ShownWhileNothing = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:warning",
                "screen": "testpack.screens:main", "kind": "engine:text",
                "text": "Freezing over", "shownWhile": "Thawing" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ShownWhileNothing);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.UnknownBinding));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(6), "the line 'shownWhile' was written on");
            Assert.That(load.Errors[0].Message, Does.Contain("Thawing"));
            Assert.That(load.Errors[0].Message, Does.Contain("Freezing"), "and the readings it does have");
        });
    }

    [Test]
    public void Load_AWidgetShownWhileAReadingThatHoldsNoTruth_ReportsThePackTheFileAndTheLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string ShownWhileAWholeNumber = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:warning",
                "screen": "testpack.screens:main", "kind": "engine:text",
                "text": "Freezing over", "shownWhile": "Warmth" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ShownWhileAWholeNumber);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.BindingOfAnotherKind));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(6));
            Assert.That(load.Errors[0].Message, Does.Contain("Warmth").And.Contain("Truth"));
        });
    }

    [Test]
    public void Load_AWidgetShownWhileAReadingOnAScreenThatNamesNoViewModel_ReportsThePackTheFileAndTheLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string ShownWhileOnAViewlessScreen = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:warning",
                "screen": "testpack.screens:main", "kind": "engine:text",
                "text": "Freezing over", "shownWhile": "Freezing" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ShownWhileOnAViewlessScreen);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.UnknownBinding));
    }

    /// <summary>
    /// A copy of the screen is what an agent with no window reads, so it says of a hidden widget exactly what
    /// the tree does.
    /// </summary>
    [Test]
    public void Copy_AScreenWhoseWidgetTheReadingHides_ReadsThatWidgetAsNotShown()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView { Freezing = false };
        var tree = TheScreenOf(folder, AColumnWhoseMiddleLineComesAndGoes, view, out _);
        tree.LayOut(AWindow, AWindow);

        var copy = new ScreenCopy();
        copy.Take(tree, frame: 1);

        Assert.That(copy.IsShown(tree.WidgetOf("testpack.screens:warning")), Is.False);
    }

    private static WidgetTree TheScreenOf(
        TestFolder folder, string defs, WarmthView view, out BoundValues<WarmthView> bound)
    {
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, defs);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(
            tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view, out bound));
        return tree;
    }

    private static ScreenBindings Bound(WarmthView view, out BoundValues<WarmthView> bound)
    {
        bound = new BoundValues<WarmthView>(view);
        return ScreenBindings.Of(
            ViewModelType.Of<WarmthView>(new NamespacedId(View)),
            bound,
            text: view.Text,
            truth: view.Truth,
            gives: view.Give);
    }

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.Message));
}
