// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Every widget kind the engine registers, built from a layout file (goal work/m5-layout-files, T3): the
/// state a pack's widget keeps is the state the equivalent code builds, kind by kind, and a kind that reads a
/// property the file left out or wrote wrongly reports it at load with the pack, the file and the line.
/// </summary>
public class ScreenWidgetKindTests
{
    private const int PixelSize = 13;

    private const string Screen = "testpack.screens:main";

    // A scroll container holding one text field: the container the tree lays out itself and the kind that
    // reads nothing of the file at all, so the two of them need no property beyond kind and holder.
    private const string AScrollAndAField = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main" },
          { "type": "engine:widget", "id": "testpack.screens:body",
            "screen": "testpack.screens:main", "kind": "engine:scroll" },
          { "type": "engine:widget", "id": "testpack.screens:name",
            "screen": "testpack.screens:main", "kind": "engine:text-field",
            "holder": "testpack.screens:body" }
        ]
        """;

    // A number field of each of the engine's two exact numbers: the range it is read against is the one
    // record the file wrote, so the kind of number is the field that was written and never a word to spell.
    private const string TwoNumberFields = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main" },
          { "type": "engine:widget", "id": "testpack.screens:count",
            "screen": "testpack.screens:main", "kind": "engine:number-field",
            "wholeRange": { "lowest": 0, "highest": 100 } },
          { "type": "engine:widget", "id": "testpack.screens:price",
            "screen": "testpack.screens:main", "kind": "engine:number-field",
            "stepRange": { "lowest": 0.25, "highest": 9.5 } }
        ]
        """;

    [Test]
    public void Build_APackOfNumberFieldsOverEachKindOfNumber_HoldsTheRangesTheFileGaveThem()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        var load = ScreenPacks.Written(screens, folder, TwoNumberFields);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();

        screens.Build(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize);

        Assert.Multiple(() =>
        {
            Assert.That(
                tree.StateOf<NumberFieldWidget>(tree.ChildOf(WidgetTree.Root, 0)).Range,
                Is.EqualTo(NumberRange.OfWholeNumbers(0, 100)));
            Assert.That(
                tree.StateOf<NumberFieldWidget>(tree.ChildOf(WidgetTree.Root, 1)).Range,
                Is.EqualTo(NumberRange.OfSteps(Fixed64.FromRaw(1L << 30), Fixed64.FromRaw(19L << 31))));
        });
    }

    [Test]
    public void Load_ANumberFieldWithNoRangeAtAll_ReportsThePackTheFileAndTheLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string ANumberFieldWithNoRange = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:count",
                "screen": "testpack.screens:main", "kind": "engine:number-field" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ANumberFieldWithNoRange);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.MissingField));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(3));
            Assert.That(load.Errors[0].Message, Does.Contain("wholeRange").And.Contain("stepRange"));
        });
    }

    [Test]
    public void Load_ANumberFieldOverBothKindsOfNumber_ReportsThatItIsReadAsOneOrTheOther()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string ANumberFieldOverBoth = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:count",
                "screen": "testpack.screens:main", "kind": "engine:number-field",
                "wholeRange": { "lowest": 0, "highest": 100 },
                "stepRange": { "lowest": 0.25, "highest": 9.5 } }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ANumberFieldOverBoth);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.UnknownField));
    }

    [Test]
    public void Load_ATextFieldGivenANumberFieldsRange_ReportsThatItReadsNoNumber()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string ATextFieldWithARange = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:name",
                "screen": "testpack.screens:main", "kind": "engine:text-field",
                "wholeRange": { "lowest": 0, "highest": 100 } }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ATextFieldWithARange);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.UnknownField));
    }

    [Test]
    public void Build_APackOfAScrollContainerHoldingATextField_IsTheTreeTheEquivalentCodeBuilds()
    {
        using var folder = TestFolder.Create();
        var face = new FixedAdvanceFontFace();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        var load = ScreenPacks.Written(screens, folder, AScrollAndAField);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();

        screens.Build(tree, new NamespacedId(Screen), face, PixelSize);

        var scroll = tree.ChildOf(WidgetTree.Root, 0);
        var field = tree.StateOf<TextFieldWidget>(tree.ChildOf(scroll, 0));
        Assert.Multiple(() =>
        {
            Assert.That(tree.KindOf(scroll), Is.EqualTo(tree.KindFor(WidgetTree.Scroll)));
            Assert.That(field.PixelSize, Is.EqualTo(PixelSize));
            Assert.That(field.Enabled, Is.True, "as a field the equivalent code builds starts");
            Assert.That(
                field.Editable.MostCharacters,
                Is.EqualTo(new TextFieldWidget(face, PixelSize).Editable.MostCharacters),
                "and holding as much as the equivalent code's field does");
        });
    }

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.Message));
}
