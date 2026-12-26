// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Screens bound from a pack (goal work/m5-layout-files, T2): a layout file names the view model its screen
/// reads, each widget names the property it shows or the command it gives, and both names are resolved to the
/// generated lookup's indices at load, so a name no view model has is a fault of the pack and never a blank
/// widget. What the file built goes down the same <see cref="BoundValues{TView}"/> a screen written in code
/// binds through.
/// </summary>
public class ScreenBindingTests
{
    private const int PixelSize = 13;

    private const string Screen = "testpack.screens:main";

    private const string View = ScreenPacks.View;

    // A text showing a property, a checkbox showing a truth property and a button giving a command: one
    // widget for each of the three ways a file binds.
    private const string ABoundScreen = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main",
            "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:place",
            "screen": "testpack.screens:main", "kind": "engine:text", "binding": "Place" },
          { "type": "engine:widget", "id": "testpack.screens:freezing",
            "screen": "testpack.screens:main", "kind": "engine:checkbox",
            "text": "Freezing", "binding": "Freezing" },
          { "type": "engine:widget", "id": "testpack.screens:warm",
            "screen": "testpack.screens:main", "kind": "engine:button",
            "text": "Warm", "command": "warm" }
        ]
        """;

    [Test]
    public void Build_APackBindingATextAndACheckboxByName_ShowsWhatTheViewModelHolds()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, ABoundScreen);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        view.Place = "Rimehold";
        view.Freezing = true;
        var tree = new WidgetTree();

        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view, out _));

        Assert.Multiple(() =>
        {
            Assert.That(
                tree.StateOf<TextWidget>(tree.ChildOf(WidgetTree.Root, 0)).Text,
                Is.EqualTo("Rimehold"),
                "a bound text starts at what the view model holds, as a code-built screen's does");
            Assert.That(tree.StateOf<CheckboxWidget>(tree.ChildOf(WidgetTree.Root, 1)).Checked, Is.True);
        });
    }

    [Test]
    public void Refresh_AScreenFromAPackWhoseBoundPropertiesMoved_WritesOnlyTheWidgetsThatMoved()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, ABoundScreen);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view, out var bound));

        view.Place = "Stonewater";
        var written = bound.Refresh(-1);

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(1), "only the widget whose property's version moved is written into");
            Assert.That(tree.StateOf<TextWidget>(tree.ChildOf(WidgetTree.Root, 0)).Text, Is.EqualTo("Stonewater"));
            Assert.That(bound.Refresh(-1), Is.Zero, "and a frame in which nothing moved writes into none of them");
        });
    }

    /// <summary>
    /// The click itself is what a code-built screen hands its bindings: whatever reporting the pointer
    /// answered. A widget built from a file carries no size of its own until a layout file can give it one, so
    /// the widget the file wrote is handed over here rather than pointed at.
    /// </summary>
    [Test]
    public void Clicked_TheButtonAPackNamedACommandOn_GivesThatCommandToTheViewModel()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, ABoundScreen);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(
            tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view, out var bound));

        var given = bound.Clicked(tree, tree.ChildOf(WidgetTree.Root, 2));

        Assert.Multiple(() =>
        {
            Assert.That(given, Is.True);
            Assert.That(view.Warmth, Is.EqualTo(1), "the command the file named, and not the other one");
            Assert.That(
                bound.Clicked(tree, tree.ChildOf(WidgetTree.Root, 0)),
                Is.False,
                "and a click on a widget the file named no command on gives nothing");
        });
    }

    [Test]
    public void Load_AWidgetBoundToAPropertyNoViewModelHas_ReportsThePackTheFileAndTheLineOfTheBinding()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string ABindingNoViewModelHas = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:place",
                "screen": "testpack.screens:main", "kind": "engine:text", "binding": "Plase" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ABindingNoViewModelHas);

        Assert.That(load.Errors, Has.Length.EqualTo(1));
        var fault = load.Errors[0];
        Assert.Multiple(() =>
        {
            Assert.That(fault.Kind, Is.EqualTo(ContentErrorKind.UnknownBinding));
            Assert.That(fault.Message, Does.Contain("Plase").And.Contain("Place"));
            Assert.That(fault.Where.Pack, Is.EqualTo(ScreenPacks.Pack));
            Assert.That(fault.Where.Path, Is.EqualTo("defs/screens.json"));
            Assert.That(fault.Where.Line, Is.EqualTo(5), "the line the binding was written on");
            Assert.That(screens.Screens, Is.Empty, "and a load that reported a fault publishes no screen");
        });
    }

    [Test]
    public void Load_AButtonNamingACommandNoViewModelHas_ReportsItWithTheCommandsThereAre()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string ACommandNoViewModelHas = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:warm",
                "screen": "testpack.screens:main", "kind": "engine:button",
                "text": "Warm", "command": "Scorch" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ACommandNoViewModelHas);

        Assert.That(load.Errors, Has.Length.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.UnknownBinding));
            Assert.That(load.Errors[0].Message, Does.Contain("Scorch").And.Contain("Cool, warm"));
        });
    }

    [Test]
    public void Load_ATextWidgetBoundToATruthProperty_ReportsTheKindItShowsAndTheKindTheValueHolds()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string ATextBoundToATruth = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:place",
                "screen": "testpack.screens:main", "kind": "engine:text", "binding": "Freezing" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ATextBoundToATruth);

        Assert.That(load.Errors, Has.Length.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.BindingOfAnotherKind));
            Assert.That(load.Errors[0].Message, Does.Contain("Truth").And.Contain("Text"));
        });
    }

    [Test]
    public void Load_AContainerGivenABinding_ReportsThatItsKindShowsNoBoundValue()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string ABoundColumn = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:warmth" },
              { "type": "engine:widget", "id": "testpack.screens:body",
                "screen": "testpack.screens:main", "kind": "engine:column", "binding": "Place" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ABoundColumn);

        Assert.That(load.Errors, Has.Length.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldTheWidgetKindHasNot));
            Assert.That(load.Errors[0].Message, Does.Contain("engine:column"));
        });
    }

    [Test]
    public void Load_AWidgetBoundOnAScreenThatNamesNoViewModel_ReportsThatTheScreenNamesNone()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string ABindingWithNoViewModel = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:place",
                "screen": "testpack.screens:main", "kind": "engine:text", "binding": "Place" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ABindingWithNoViewModel);

        Assert.That(load.Errors, Has.Length.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.UnknownBinding));
            Assert.That(load.Errors[0].Message, Does.Contain(Screen).And.Contain("view model"));
        });
    }

    [Test]
    public void Load_AScreenNamingAViewModelNothingRegistered_ReportsItWithTheOnesThereAre()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string AViewModelNothingRegistered = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main",
                "view": "testpack.screens:chill" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, AViewModelNothingRegistered);

        Assert.That(load.Errors, Has.Length.EqualTo(1));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.UnknownViewModel));
            Assert.That(load.Errors[0].Message, Does.Contain("testpack.screens:chill").And.Contain(View));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(3), "the line the view model was named on");
        });
    }

    /// <summary>
    /// One mistake reads as one fault: a screen whose view model is written wrongly is reported where it was
    /// written, and the widgets bound on it are not reported again as being on a screen that names none.
    /// </summary>
    [Test]
    public void Load_AScreenWhoseViewModelIsNoId_ReportsThatOnceAndNotItsBoundWidgetsToo()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string AViewModelThatIsNoId = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main", "view": "Warmth View" },
              { "type": "engine:widget", "id": "testpack.screens:place",
                "screen": "testpack.screens:main", "kind": "engine:text", "binding": "Place" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, AViewModelThatIsNoId);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
            Assert.That(load.Errors[0].Message, Does.Contain("view"));
        });
    }

    /// <summary>
    /// A screen whose file names one view model cannot be built against another: the names its widgets were
    /// checked against at load are that view model's, so binding them to a second one would resolve names
    /// nothing checked.
    /// </summary>
    [Test]
    public void Build_AScreenGivenTheBindingsOfAnotherViewModel_IsRefusedWithBothIds()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, ABoundScreen);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var gauge = new GaugeView();
        var bindings = ScreenBindings.Of(
            ViewModelType.Of<GaugeView>(new NamespacedId("testpack.screens:gauge")),
            new BoundValues<GaugeView>(gauge));

        Assert.That(
            () => screens.Open(
                new WidgetTree(), new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, bindings),
            Throws.ArgumentException.With.Message.Contains("testpack.screens:gauge").And.Message.Contains(View));
    }

    /// <summary>
    /// Nor against no view model at all: a load may have known the view model only from what a pack declared
    /// in data (<see cref="ViewDef"/>), which says what the names are and holds no value of any of them, so a
    /// host that registered none is told rather than opening widgets that show nothing (goal.md of
    /// work/m5-layout-files, <i>Decisions already made</i>: never a blank widget).
    /// </summary>
    [Test]
    public void Build_AScreenWrittenAgainstAViewModelGivenNoBindings_IsRefusedNamingTheOneItNeeds()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, ABoundScreen);
        Assert.That(load.Errors, Is.Empty, Faults(load));

        Assert.That(
            () => screens.Open(
                new WidgetTree(), new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize),
            Throws.ArgumentException.With.Message.Contains(View).And.Message.Contains("none"));
    }

    // The bindings a game hands the library: the view model's own readers, so a kind this view model holds
    // none of could not be bound even if a file asked for one.
    /// <summary>
    /// What a game that knows no view model type drives a screen through: a mod's screens hand a game their
    /// <see cref="ScreenBindings"/> and nothing else (<c>IPackScreens.Bindings</c>), so refreshing and
    /// clicking that screen has to go through the same handle the widgets were bound with.
    /// </summary>
    [Test]
    public void Refresh_AScreenDrivenThroughItsBindingsAlone_WritesTheWidgetsWhoseValuesMoved()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, ABoundScreen);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        var bindings = Bound(view, out _);
        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, bindings);

        view.Place = "Stonewater";
        var written = bindings.Refresh(-1);

        Assert.Multiple(() =>
        {
            Assert.That(written, Is.EqualTo(1));
            Assert.That(
                tree.StateOf<TextWidget>(tree.ChildOf(WidgetTree.Root, 0)).Text, Is.EqualTo("Stonewater"));
        });
    }

    [Test]
    public void Clicked_AScreenDrivenThroughItsBindingsAlone_GivesTheCommandTheFileNamed()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, ABoundScreen);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        var bindings = Bound(view, out _);
        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, bindings);

        var given = bindings.Clicked(tree, tree.ChildOf(WidgetTree.Root, 2));

        Assert.Multiple(() =>
        {
            Assert.That(given, Is.True);
            Assert.That(view.Warmth, Is.EqualTo(1));
            Assert.That(
                bindings.Clicked(tree, tree.ChildOf(WidgetTree.Root, 0)),
                Is.False,
                "and a click on a widget the file named no command on gives nothing");
        });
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
