// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// What a load says about the mistakes in a layout file (goal.md of work/m5-layout-files, <i>Mistakes are
/// caught at load</i>): every mistake the layout stage finds is reported in the one run that reads it, each
/// under a kind of fault of its own and at the pack, file and line of the value that is wrong, so a modder
/// fixes a whole file from one run and a tool can match on what went wrong.
/// </summary>
public class ScreenFaultTests
{
    private const string Screens = "defs/screens.json";

    // What the five mistakes below are reported as, in the order the file wrote them.
    private static readonly ContentErrorKind[] OneOfEachKind =
    [
        ContentErrorKind.UnknownWidgetKind,
        ContentErrorKind.UnknownBinding,
        ContentErrorKind.BindingOfAnotherKind,
        ContentErrorKind.WidgetNotOnTheScreen,
        ContentErrorKind.ScreenNotDeclared,
    ];

    // The lines those five values were written on.
    private static readonly int[] TheLinesTheyAreOn = [7, 9, 11, 14, 16];

    // Five mistakes in one screen, one of each kind the layout stage reports on its own: a widget of a kind
    // nothing registered, a binding the view model has not, a widget showing a kind of value its property
    // does not hold, a widget held by a widget no pack declares, and a widget on a screen no pack declares.
    private const string FiveMistakes = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main",
            "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:body",
            "screen": "testpack.screens:main", "kind": "engine:column" },
          { "type": "engine:widget", "id": "testpack.screens:odd",
            "screen": "testpack.screens:main", "kind": "testpack.screens:nothing" },
          { "type": "engine:widget", "id": "testpack.screens:place",
            "screen": "testpack.screens:main", "kind": "engine:text", "binding": "Plase" },
          { "type": "engine:widget", "id": "testpack.screens:freezing",
            "screen": "testpack.screens:main", "kind": "engine:text", "binding": "Freezing" },
          { "type": "engine:widget", "id": "testpack.screens:stray",
            "screen": "testpack.screens:main", "kind": "engine:text", "text": "Stray",
            "holder": "testpack.screens:gone" },
          { "type": "engine:widget", "id": "testpack.screens:elsewhere",
            "screen": "testpack.screens:other", "kind": "engine:text", "text": "Elsewhere" }
        ]
        """;

    [Test]
    public void Load_APackOfFiveMistakesInOneLayout_ReportsEveryOneOfThemInThatOneRun()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());

        var load = ScreenPacks.Written(screens, folder, FiveMistakes);

        Assert.That(load.Errors, Has.Length.EqualTo(5), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(
                load.Errors.Select(fault => fault.Kind),
                Is.EqualTo(OneOfEachKind),
                "each mistake is its own kind of fault, in the order the file wrote them");
            Assert.That(
                load.Errors.Select(fault => fault.Where.Line),
                Is.EqualTo(TheLinesTheyAreOn),
                "and each points at the line of the value that is wrong");
            Assert.That(
                load.Errors.Select(fault => fault.Where.Pack),
                Is.All.EqualTo(ScreenPacks.Pack));
            Assert.That(load.Errors.Select(fault => fault.Where.Path), Is.All.EqualTo(Screens));
        });
    }

    /// <summary>
    /// A widget of a layout is one def, so two widgets under one ID are the def loader's own fault, reported
    /// before the layout stage runs: no fault of a layout is ever a follow-on of another (design section 7).
    /// </summary>
    [Test]
    public void Load_TwoWidgetsOfOneScreenUnderOneId_ReportsThePackTheFileAndTheLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string OneIdTwice = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:body",
                "screen": "testpack.screens:main", "kind": "engine:column" },
              { "type": "engine:widget", "id": "testpack.screens:body",
                "screen": "testpack.screens:main", "kind": "engine:row" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, OneIdTwice);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.DefIdTwiceInPack));
            Assert.That(load.Errors[0].Message, Does.Contain("testpack.screens:body"));
            Assert.That(load.Errors[0].Where.Pack, Is.EqualTo(ScreenPacks.Pack));
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo(Screens));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(5));
        });
    }

    [Test]
    public void Load_TwoScreensUnderOneId_ReportsThePackTheFileAndTheLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string OneScreenTwice = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:screen", "id": "testpack.screens:main" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, OneScreenTwice);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.DefIdTwiceInPack));
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo(Screens));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(3));
        });
    }

    [Test]
    public void Load_AWidgetWithNoIdAtAll_ReportsThePackTheFileAndTheLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string AWidgetWithNoId = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget",
                "screen": "testpack.screens:main", "kind": "engine:column" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, AWidgetWithNoId);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.MissingField));
            Assert.That(load.Errors[0].Where.Pack, Is.EqualTo(ScreenPacks.Pack));
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo(Screens));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(3));
        });
    }

    [Test]
    public void Load_AWidgetWhoseKindIsNoText_ReportsTheValueOfTheWrongType()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string AKindThatIsANumber = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:body",
                "screen": "testpack.screens:main", "kind": 7 }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, AKindThatIsANumber);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.WrongFieldType));
            Assert.That(load.Errors[0].Where.Pack, Is.EqualTo(ScreenPacks.Pack));
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo(Screens));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(4));
        });
    }

    [Test]
    public void Load_AWidgetAsHighAsALineOfMinusFourPixels_ReportsTheSizeOutOfRangeAtItsLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        const string AHeightBelowZero = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:body",
                "screen": "testpack.screens:main", "kind": "engine:column",
                "height": { "pixels": -4 } }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, AHeightBelowZero);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(load.Errors[0].Message, Does.Contain("height").And.Contain("-4"));
            Assert.That(load.Errors[0].Where.Pack, Is.EqualTo(ScreenPacks.Pack));
            Assert.That(load.Errors[0].Where.Path, Is.EqualTo(Screens));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(5));
        });
    }

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => $"{fault.Where}: {ContentError.NameOf(fault.Kind)}"));
}
