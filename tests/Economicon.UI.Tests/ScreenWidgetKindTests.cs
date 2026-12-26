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

    private const string View = ScreenPacks.View;

    // The reading rows below, ordered by their station column smallest first.
    private static readonly int[] SmallestStationFirst = [1, 2, 0];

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

        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize);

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
        Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldTheWidgetKindHasNot));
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
        Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldTheWidgetKindHasNot));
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

        screens.Open(tree, new NamespacedId(Screen), face, PixelSize);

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

    // A tabs widget and, under it, the content of each tab: two widgets the strip holds and shows one of.
    private const string ATabStrip = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main" },
          { "type": "engine:widget", "id": "testpack.screens:sheets",
            "screen": "testpack.screens:main", "kind": "engine:tabs",
            "headers": ["Trade", "Stock"], "headerHeight": { "pixels": 24 }, "headerPadding": { "pixels": 6 } },
          { "type": "engine:widget", "id": "testpack.screens:trade",
            "screen": "testpack.screens:main", "kind": "engine:column",
            "holder": "testpack.screens:sheets" },
          { "type": "engine:widget", "id": "testpack.screens:stock",
            "screen": "testpack.screens:main", "kind": "engine:column",
            "holder": "testpack.screens:sheets" }
        ]
        """;

    [Test]
    public void Build_APackOfATabStrip_HoldsTheHeadersAndTheStripTheEquivalentCodeBuilds()
    {
        using var folder = TestFolder.Create();
        var face = new FixedAdvanceFontFace();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        var load = ScreenPacks.Written(screens, folder, ATabStrip);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();

        screens.Open(tree, new NamespacedId(Screen), face, PixelSize);

        var strip = tree.ChildOf(WidgetTree.Root, 0);
        var tabs = tree.StateOf<TabsWidget>(strip);
        var inCode = new TabsWidget(["Trade", "Stock"], 24, 6, face, PixelSize);
        var box = new LaidOutRect(0, 0, 200, 24);
        tabs.LayOut(box, face: null);
        inCode.LayOut(box, face: null);
        Assert.Multiple(() =>
        {
            Assert.That(tabs.TabCount, Is.EqualTo(2));
            Assert.That(tabs.HeaderHeight, Is.EqualTo(24));
            Assert.That(tabs.HeaderPadding, Is.EqualTo(6));
            Assert.That(tabs.Chosen, Is.Zero, "the first tab, as the equivalent code's strip starts");
            Assert.That(tabs.GlyphsOf(0).ToArray(), Is.EqualTo(inCode.GlyphsOf(0).ToArray()));
            Assert.That(tabs.GlyphsOf(1).ToArray(), Is.EqualTo(inCode.GlyphsOf(1).ToArray()));
            Assert.That(
                tree.ChildCountOf(strip), Is.EqualTo(2), "one child per header, which the strip shows one of");
        });
    }

    [TestCase(@"""headerHeight"": { ""pixels"": 24 }", "headers", TestName = "with no headers at all")]
    [TestCase(@"""headers"": [""Trade""], ""headerPadding"": { ""pixels"": 6 }", "headerHeight", TestName = "with no header height")]
    public void Load_ATabStripMissingAPropertyItsKindNeeds_ReportsThatFieldAndTheLine(
        string written, string field)
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        var aStripMissingAProperty = $$"""
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:sheets",
                "screen": "testpack.screens:main", "kind": "engine:tabs", {{written}} }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, aStripMissingAProperty);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.MissingField));
            Assert.That(load.Errors[0].Message, Does.Contain(field));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(3));
        });
    }

    // A tooltip and the button it is about: the tooltip is a widget of the screen like any other and names
    // the widget the pointer has to rest on for it to open.
    private const string AButtonAndItsTooltip = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main" },
          { "type": "engine:widget", "id": "testpack.screens:save",
            "screen": "testpack.screens:main", "kind": "engine:button", "text": "Save" },
          { "type": "engine:widget", "id": "testpack.screens:note",
            "screen": "testpack.screens:main", "kind": "engine:tooltip",
            "text": "Writes the world to disk", "widestLine": { "pixels": 180 },
            "padding": { "left": 6, "top": 4, "right": 6, "bottom": 4 },
            "belongsTo": "testpack.screens:save" }
        ]
        """;

    [Test]
    public void Build_APackOfATooltipAboutAButton_HoldsTheNoteAndTheWidgetItIsAbout()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        var load = ScreenPacks.Written(screens, folder, AButtonAndItsTooltip);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();

        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize);

        var button = tree.ChildOf(WidgetTree.Root, 0);
        var tooltip = tree.StateOf<TooltipWidget>(tree.ChildOf(WidgetTree.Root, 1));
        Assert.Multiple(() =>
        {
            Assert.That(tooltip.Text.Text, Is.EqualTo("Writes the world to disk"));
            Assert.That(tooltip.WidestLine, Is.EqualTo(180));
            Assert.That(tooltip.Padding, Is.EqualTo(new Padding(6, 4, 6, 4)));
            Assert.That(
                tree.WidgetOf(tooltip.Owner),
                Is.EqualTo(button),
                "the widget the file said it is about, which is the one the pointer rests on to open it");
        });
    }

    [Test]
    public void Load_ATooltipAboutAWidgetNoPackDeclares_ReportsThePackTheFileAndTheLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        var aTooltipAboutNothing = AButtonAndItsTooltip.Replace(
            @"""belongsTo"": ""testpack.screens:save""",
            @"""belongsTo"": ""testpack.screens:absent""",
            StringComparison.Ordinal);

        var load = ScreenPacks.Written(screens, folder, aTooltipAboutNothing);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.WidgetNotOnTheScreen));
            Assert.That(load.Errors[0].Message, Does.Contain("testpack.screens:absent"));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(9), "the line 'belongsTo' was written on");
        });
    }

    [Test]
    public void Load_AButtonSaidToBeAboutAnotherWidget_ReportsThatItsKindIsAboutNoneAtAll()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string AButtonAboutAButton = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:save",
                "screen": "testpack.screens:main", "kind": "engine:button", "text": "Save" },
              { "type": "engine:widget", "id": "testpack.screens:again",
                "screen": "testpack.screens:main", "kind": "engine:button", "text": "Again",
                "belongsTo": "testpack.screens:save" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, AButtonAboutAButton);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldTheWidgetKindHasNot));
            Assert.That(load.Errors[0].Message, Does.Contain("engine:button"));
        });
    }

    [Test]
    public void Load_ATooltipWithNoWidestLine_ReportsTheFieldItsKindNeeds()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        var aTooltipWithNoWidestLine = AButtonAndItsTooltip.Replace(
            @"""widestLine"": { ""pixels"": 180 },", string.Empty, StringComparison.Ordinal);

        var load = ScreenPacks.Written(screens, folder, aTooltipWithNoWidestLine);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.MissingField));
            Assert.That(load.Errors[0].Message, Does.Contain("widestLine"));
        });
    }

    // A table of the two-column readings and a list of the one-column stations, each bound to the view
    // model's own list property: the columns' kinds come from those rows, and the file gives each its width
    // and the name a click on sorts the table by.
    private const string ATableAndAList = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main",
            "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:readings",
            "screen": "testpack.screens:main", "kind": "engine:table", "binding": "Readings",
            "rowHeight": { "pixels": 18 },
            "columns": [ { "header": "Station", "width": 90 }, { "header": "Degrees", "width": 60 } ] },
          { "type": "engine:widget", "id": "testpack.screens:stations",
            "screen": "testpack.screens:main", "kind": "engine:list", "binding": "Stations",
            "rowHeight": { "pixels": 16 } }
        ]
        """;

    [Test]
    public void Build_APackOfATableOverABoundList_HoldsTheColumnsAndRowsTheEquivalentCodeBuilds()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, ATableAndAList);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();

        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view));

        var table = tree.StateOf<TableWidget>(tree.ChildOf(WidgetTree.Root, 0));
        var area = new LaidOutRect(0, 0, 150, 100);
        table.LayOut(area, area);
        Assert.Multiple(() =>
        {
            Assert.That(table.Rows, Is.SameAs(view.Readings), "the rows the view model's own list property holds");
            Assert.That(table.RowHeight, Is.EqualTo(18));
            Assert.That(table.HeaderOf(0).Width, Is.EqualTo(90), "the width the file gave the first column");
            Assert.That(table.HeaderOf(1).Width, Is.EqualTo(60));
            Assert.That(table.Rows.KindOf(0), Is.EqualTo(ColumnKind.Whole), "the kind the row's own field is");
            Assert.That(table.Rows.KindOf(1), Is.EqualTo(ColumnKind.FixedPoint));
            Assert.That(table.HeaderHeight, Is.EqualTo(18), "a header strip, which a click on sorts by");
        });
    }

    [Test]
    public void Build_APackOfATableWhoseColumnWritesPlaces_ShowsThatColumnRoundedToThatMany()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var aTableOfOnePlace = ATableAndAList.Replace(
            @"{ ""header"": ""Degrees"", ""width"": 60 }",
            @"{ ""header"": ""Degrees"", ""width"": 60, ""places"": { ""shown"": 1 } }",
            StringComparison.Ordinal);
        var load = ScreenPacks.Written(screens, folder, aTableOfOnePlace);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view));

        // 20.75 degrees, which to one place is 20.8 and to every place is 20.7500000000.
        view.Readings.Take([new Reading { Entity = 3, Degrees = Fixed64.FromRaw(83L << 30) }]);
        var area = new LaidOutRect(0, 0, 150, 100);
        var table = tree.StateOf<TableWidget>(tree.ChildOf(WidgetTree.Root, 0));
        table.LayOut(area, area);

        Assert.That(table.TextOf(table.Cells[1]).ToString(), Is.EqualTo("20.8"));
    }

    [Test]
    public void Load_ATableColumnOfMorePlacesThanAValueHas_ReportsThePackTheFileAndTheLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var aTableOfElevenPlaces = ATableAndAList.Replace(
            @"{ ""header"": ""Degrees"", ""width"": 60 }",
            @"{ ""header"": ""Degrees"", ""width"": 60, ""places"": { ""shown"": 11 } }",
            StringComparison.Ordinal);

        var load = ScreenPacks.Written(screens, folder, aTableOfElevenPlaces);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldOutOfRange));
            Assert.That(load.Errors[0].Message, Does.Contain("column 1 of this one writes 11"));
            Assert.That(load.Errors[0].Where.Line, Is.GreaterThan(0), "the line of the file it is on");
        });
    }

    [Test]
    public void SortBy_AColumnOfATableAPackBuilt_OrdersItsRowsAsTheEquivalentCodeBuiltTableDoes()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, ATableAndAList);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();
        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view));
        view.Readings.Take([Degrees(3, 20), Degrees(1, 5), Degrees(2, 9)]);
        var table = tree.StateOf<TableWidget>(tree.ChildOf(WidgetTree.Root, 0));

        table.SortBy(0, SortDirection.Ascending);

        Assert.Multiple(() =>
        {
            Assert.That(table.SortedColumn, Is.Zero);
            Assert.That(table.SortedRows.ToArray(), Is.EqualTo(SmallestStationFirst), "by the station column");
        });
    }

    [Test]
    public void Build_APackOfAListOverABoundList_HoldsTheOneColumnOfRowsTheEquivalentCodeBuilds()
    {
        using var folder = TestFolder.Create();
        var view = new WarmthView();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, ATableAndAList);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();

        screens.Open(tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(view));

        var list = tree.StateOf<ListWidget>(tree.ChildOf(WidgetTree.Root, 1));
        Assert.Multiple(() =>
        {
            Assert.That(list.Rows, Is.SameAs(view.Stations));
            Assert.That(list.RowHeight, Is.EqualTo(16));
            Assert.That(list.Rows.ColumnCount, Is.EqualTo(1), "a list shows one column, as the code's does");
        });
    }

    [Test]
    public void Load_ATableWithOneColumnForARowOfTwo_ReportsThePackTheFileAndTheLine()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var aTableShortOfAColumn = ATableAndAList.Replace(
            @"[ { ""header"": ""Station"", ""width"": 90 }, { ""header"": ""Degrees"", ""width"": 60 } ]",
            @"[ { ""header"": ""Station"", ""width"": 90 } ]",
            StringComparison.Ordinal);

        var load = ScreenPacks.Written(screens, folder, aTableShortOfAColumn);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.BindingOfAnotherKind));
            Assert.That(load.Errors[0].Message, Does.Contain("Readings").And.Contain("1").And.Contain("2"));
        });
    }

    [Test]
    public void Load_AListOverRowsOfTwoColumns_ReportsThatAListShowsOne()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var aListOverATablesRows = ATableAndAList.Replace(
            @"""kind"": ""engine:list"", ""binding"": ""Stations""",
            @"""kind"": ""engine:list"", ""binding"": ""Readings""",
            StringComparison.Ordinal);

        var load = ScreenPacks.Written(screens, folder, aListOverATablesRows);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.BindingOfAnotherKind));
    }

    [Test]
    public void Load_ATableBoundToNoRowsAtAll_ReportsThatItReadsItsRowsFromAListProperty()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenPacks.Views());
        var aTableBoundToNothing = ATableAndAList.Replace(
            @"""kind"": ""engine:table"", ""binding"": ""Readings""",
            @"""kind"": ""engine:table""",
            StringComparison.Ordinal);

        var load = ScreenPacks.Written(screens, folder, aTableBoundToNothing);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.MissingField));
            Assert.That(load.Errors[0].Message, Does.Contain("binding"));
        });
    }

    // One widget of every kind the engine registers, with whatever that kind reads of a file. A kind added
    // later and left out of this is a kind no layout file can reach, which the test below is what catches.
    private const string AWidgetOfEveryKind = """
        [
          { "type": "engine:screen", "id": "testpack.screens:main",
            "view": "testpack.screens:warmth" },
          { "type": "engine:widget", "id": "testpack.screens:sheets",
            "screen": "testpack.screens:main", "kind": "engine:tabs",
            "headers": ["Trade"], "headerHeight": { "pixels": 24 } },
          { "type": "engine:widget", "id": "testpack.screens:row",
            "screen": "testpack.screens:main", "kind": "engine:row",
            "holder": "testpack.screens:sheets" },
          { "type": "engine:widget", "id": "testpack.screens:body",
            "screen": "testpack.screens:main", "kind": "engine:column" },
          { "type": "engine:widget", "id": "testpack.screens:scroll",
            "screen": "testpack.screens:main", "kind": "engine:scroll" },
          { "type": "engine:widget", "id": "testpack.screens:place",
            "screen": "testpack.screens:main", "kind": "engine:text", "binding": "Place" },
          { "type": "engine:widget", "id": "testpack.screens:warm",
            "screen": "testpack.screens:main", "kind": "engine:button",
            "text": "Warm", "command": "warm" },
          { "type": "engine:widget", "id": "testpack.screens:freezing",
            "screen": "testpack.screens:main", "kind": "engine:checkbox",
            "text": "Freezing", "binding": "Freezing" },
          { "type": "engine:widget", "id": "testpack.screens:name",
            "screen": "testpack.screens:main", "kind": "engine:text-field" },
          { "type": "engine:widget", "id": "testpack.screens:count",
            "screen": "testpack.screens:main", "kind": "engine:number-field",
            "wholeRange": { "lowest": 0, "highest": 100 } },
          { "type": "engine:widget", "id": "testpack.screens:note",
            "screen": "testpack.screens:main", "kind": "engine:tooltip",
            "text": "Warms the place", "widestLine": { "pixels": 180 },
            "belongsTo": "testpack.screens:warm" },
          { "type": "engine:widget", "id": "testpack.screens:readings",
            "screen": "testpack.screens:main", "kind": "engine:table", "binding": "Readings",
            "rowHeight": { "pixels": 18 },
            "columns": [ { "header": "Station", "width": 90 }, { "header": "Degrees", "width": 60 } ] },
          { "type": "engine:widget", "id": "testpack.screens:stations",
            "screen": "testpack.screens:main", "kind": "engine:list", "binding": "Stations",
            "rowHeight": { "pixels": 16 } },
          { "type": "engine:widget", "id": "testpack.screens:warmth-over-time",
            "screen": "testpack.screens:main", "kind": "engine:line-chart",
            "pointsHeld": { "points": 64 },
            "series": [ { "binding": "Warmth", "colour": "#50a0c8" }, { "binding": "average" } ] },
          { "type": "engine:widget", "id": "testpack.screens:degrees-by-station",
            "screen": "testpack.screens:main", "kind": "engine:bar-chart",
            "binding": "Readings", "column": { "index": 1 } }
        ]
        """;

    /// <summary>
    /// The proof of goal.md's first <i>Done when</i> item, "for every engine widget kind": a kind registered
    /// in <see cref="WidgetTypes"/> that no layout file can build is one a modder cannot put on a screen, so
    /// a kind added later without a path through a file fails here rather than passing unnoticed.
    /// </summary>
    [Test]
    public void Build_OneWidgetOfEveryKindTheEngineRegisters_BuildsEveryOneOfThemFromTheFile()
    {
        using var folder = TestFolder.Create();
        var types = new WidgetTypes();
        var screens = new ScreenLibrary(types, ScreenPacks.Views());
        var load = ScreenPacks.Written(screens, folder, AWidgetOfEveryKind);
        Assert.That(load.Errors, Is.Empty, Faults(load));
        var tree = new WidgetTree();

        screens.Open(
            tree, new NamespacedId(Screen), new FixedAdvanceFontFace(), PixelSize, Bound(new WarmthView()));

        Assert.That(
            KindsBuiltIn(tree, types, WidgetTree.Root),
            Is.EquivalentTo(EveryKindRegisteredIn(types)),
            "every kind the engine registers has a widget of its own in the pack above; a kind that is not "
                + "built from it is one no layout file can reach");
    }

    private static List<NamespacedId> EveryKindRegisteredIn(WidgetTypes types)
    {
        var registered = new List<NamespacedId>(types.Count);
        for (var kind = 0; kind < types.Count; kind++)
        {
            registered.Add(types.IdOfKind(kind));
        }

        return registered;
    }

    // Every widget under one, as IDs rather than this run's dense indices, which is what the pack named.
    private static List<NamespacedId> KindsBuiltIn(WidgetTree tree, WidgetTypes types, int widget)
    {
        var built = new List<NamespacedId>();
        for (var child = 0; child < tree.ChildCountOf(widget); child++)
        {
            var at = tree.ChildOf(widget, child);
            built.Add(types.IdOfKind(tree.KindOf(at)));
            built.AddRange(KindsBuiltIn(tree, types, at));
        }

        return built;
    }

    private static Reading Degrees(long station, long degrees) =>
        new() { Entity = station, Degrees = Fixed64.FromRaw(degrees << 32) };

    private static ScreenBindings Bound(WarmthView view) =>
        ScreenBindings.Of(
            ViewModelType.Of<WarmthView>(new NamespacedId(View)),
            new BoundValues<WarmthView>(view),
            text: view.Text,
            truth: view.Truth,
            rows: view.Rows,
            gives: view.Give,
            whole: view.Whole,
            point: view.FixedPoint);

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.Message));
}
