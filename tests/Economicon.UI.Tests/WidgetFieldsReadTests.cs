// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// A field a layout writes on a widget whose kind reads none of it: every kind says which fields of a widget
/// def it reads (<see cref="WidgetType.FieldsItReads"/>), and a load names the pack, the screen, the widget
/// and the field of anything written past that, so a value nothing would ever read is a fault of the pack
/// rather than a modder wondering why it does nothing (goal.md of work/panel-look, <i>Done when</i>). A kind
/// a mod registers says what it reads through the same member the engine's own kinds say it through.
/// </summary>
public class WidgetFieldsReadTests
{
    private const string Screen = "testpack.screens:main";

    /// <summary>
    /// Every field of <see cref="WidgetFields"/>, as a layout file writes it. A column reads none of them,
    /// so each is a fault on one, and a value added to the enum with nothing here to write it is caught by
    /// <see cref="EveryFieldAKindCanRead_IsWrittenByOneOfTheseCases"/>.
    /// </summary>
    private static readonly (WidgetFields Field, string Name, string Written)[] EveryFieldWrittenOnAColumn =
    [
        (WidgetFields.Text, "text", @"""text"": ""Trade"""),
        (WidgetFields.Says, "says", @"""says"": ""testpack.screens:greeting"""),
        (WidgetFields.Headers, "headers", @"""headers"": [""Trade""]"),
        (WidgetFields.HeaderHeight, "headerHeight", @"""headerHeight"": { ""pixels"": 24 }"),
        (WidgetFields.HeaderPadding, "headerPadding", @"""headerPadding"": { ""pixels"": 6 }"),
        (WidgetFields.WholeRange, "wholeRange", @"""wholeRange"": { ""lowest"": 0, ""highest"": 100 }"),
        (WidgetFields.StepRange, "stepRange", @"""stepRange"": { ""lowest"": 0.25, ""highest"": 9.5 }"),
        (WidgetFields.WidestLine, "widestLine", @"""widestLine"": { ""pixels"": 180 }"),
        (WidgetFields.Padding, "padding", @"""padding"": { ""left"": 8, ""top"": 8, ""right"": 8, ""bottom"": 8 }"),
        (WidgetFields.Columns, "columns", @"""columns"": [ { ""header"": ""Station"", ""width"": 90 } ]"),
        (WidgetFields.RowHeight, "rowHeight", @"""rowHeight"": { ""pixels"": 18 }"),
        (WidgetFields.Series, "series", @"""series"": [ { ""binding"": ""Whole"" } ]"),
        (WidgetFields.PointsHeld, "pointsHeld", @"""pointsHeld"": { ""points"": 60 }"),
        (WidgetFields.Column, "column", @"""column"": { ""index"": 0 }"),
        (WidgetFields.Colour, "colour", @"""colour"": ""#ff0000"""),
    ];

    [Test]
    public void Load_AColumnWrittenWithAPadding_NamesTheScreenTheWidgetAndTheField()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string AColumnWithAPadding = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:body",
                "screen": "testpack.screens:main", "kind": "engine:column",
                "padding": { "left": 8, "top": 8, "right": 8, "bottom": 8 } }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, AColumnWithAPadding);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldTheWidgetKindHasNot));
            Assert.That(load.Errors[0].Where.Line, Is.EqualTo(5), "the line 'padding' was written on");
            Assert.That(load.Errors[0].Message, Does.Contain("padding"), "the field nothing reads");
            Assert.That(load.Errors[0].Message, Does.Contain("engine:column"), "the kind that reads none");
            Assert.That(load.Errors[0].Message, Does.Contain("testpack.screens:body"), "the widget");
            Assert.That(load.Errors[0].Message, Does.Contain(Screen), "and the screen it is on");
        });
    }

    /// <summary>
    /// One fault of this kind per field, whatever else is wrong with the value: a field naming a text no
    /// pack words or a view model property none has is wrong twice over, and the checks that find the second
    /// are not this one's.
    /// </summary>
    [TestCaseSource(nameof(EveryFieldWrittenOnAColumn))]
    public void Load_AColumnWrittenWithAnyFieldAKindReads_ReportsThatFieldByName(
        (WidgetFields Field, string Name, string Written) field)
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());

        var load = ScreenPacks.Written(screens, folder, AColumnWritten(field.Written));

        var unread = load.Errors
            .Where(fault => fault.Kind == ContentErrorKind.FieldTheWidgetKindHasNot)
            .ToArray();
        Assert.That(unread, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(unread[0].Message, Does.Contain(field.Name));
            Assert.That(unread[0].Message, Does.Contain("engine:column"));
            Assert.That(unread[0].Where.Line, Is.EqualTo(5), "the line the field was written on");
        });
    }

    [Test]
    public void EveryFieldAKindCanRead_IsWrittenByOneOfTheseCases()
    {
        Assert.That(
            EveryFieldWrittenOnAColumn.Select(field => field.Field),
            Is.EquivalentTo(Enum.GetValues<WidgetFields>().Where(field => field != WidgetFields.None)),
            "a field a kind can read with nothing here to write it would go unreported unnoticed");
    }

    [Test]
    public void Load_AWidgetWrittenWithTheOneFieldItsKindReads_ReportsNothing()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string ATextSayingARunOfItsOwn = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:greeting",
                "screen": "testpack.screens:main", "kind": "engine:text", "text": "Trade" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, ATextSayingARunOfItsOwn);

        Assert.That(load.Errors, Is.Empty, Faults(load));
    }

    [Test]
    public void Load_ATextFieldGivenANumberFieldsRange_ReportsThatItReadsNoRangeAtAll()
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
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldTheWidgetKindHasNot));
            Assert.That(load.Errors[0].Message, Does.Contain("wholeRange"));
            Assert.That(
                load.Errors[0].Message,
                Does.Contain("engine:text-field"),
                "the kind that reads none, which the number field of the same code does read");
        });
    }

    [Test]
    public void Load_AModsOwnKindWrittenWithTheFieldItSaysItReads_ReportsNothing()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(GaugeType.RegisteredBesideTheEngines(), new ViewModelTypes());

        var load = ScreenPacks.Written(screens, folder, AGaugeWritten(@"""text"": ""Warmth"""));

        Assert.That(load.Errors, Is.Empty, Faults(load));
    }

    [Test]
    public void Load_AModsOwnKindWrittenWithAFieldItSaysNothingAbout_ReportsItAsTheEnginesKindsAre()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(GaugeType.RegisteredBesideTheEngines(), new ViewModelTypes());

        var load = ScreenPacks.Written(screens, folder, AGaugeWritten(@"""rowHeight"": { ""pixels"": 18 }"));

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.Multiple(() =>
        {
            Assert.That(load.Errors[0].Kind, Is.EqualTo(ContentErrorKind.FieldTheWidgetKindHasNot));
            Assert.That(load.Errors[0].Message, Does.Contain("rowHeight"));
            Assert.That(load.Errors[0].Message, Does.Contain(GaugeType.Gauge.ToString()), "the mod's own kind");
            Assert.That(load.Errors[0].Message, Does.Contain("'text'"), "and the one field it does read");
        });
    }

    [Test]
    public void Load_AColumnWrittenWithTwoFieldsNothingReads_ReportsBothInTheOneRun()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());

        var load = ScreenPacks.Written(
            screens, folder, AColumnWritten(@"""rowHeight"": { ""pixels"": 18 }, ""colour"": ""#ff0000"""));

        Assert.That(load.Errors, Has.Length.EqualTo(2), Faults(load));
        Assert.That(
            load.Errors.Select(fault => fault.Kind),
            Is.All.EqualTo(ContentErrorKind.FieldTheWidgetKindHasNot));
    }

    [Test]
    public void Load_APaddedColumnHoldingATextWidget_ReportsThePaddingAndNothingAboutWhatItHolds()
    {
        using var folder = TestFolder.Create();
        var screens = new ScreenLibrary(new WidgetTypes(), new ViewModelTypes());
        const string APaddedColumnHoldingAText = """
            [
              { "type": "engine:screen", "id": "testpack.screens:main" },
              { "type": "engine:widget", "id": "testpack.screens:body",
                "screen": "testpack.screens:main", "kind": "engine:column",
                "padding": { "left": 8, "top": 8, "right": 8, "bottom": 8 } },
              { "type": "engine:widget", "id": "testpack.screens:greeting",
                "screen": "testpack.screens:main", "kind": "engine:text",
                "holder": "testpack.screens:body", "text": "Trade" }
            ]
            """;

        var load = ScreenPacks.Written(screens, folder, APaddedColumnHoldingAText);

        Assert.That(load.Errors, Has.Length.EqualTo(1), Faults(load));
        Assert.That(
            load.Errors[0].Kind,
            Is.EqualTo(ContentErrorKind.FieldTheWidgetKindHasNot),
            "and nothing saying the text is held by a widget no pack declares");
    }

    private static string AColumnWritten(string written) => $$"""
        [
          { "type": "engine:screen", "id": "testpack.screens:main" },
          { "type": "engine:widget", "id": "testpack.screens:body",
            "screen": "testpack.screens:main", "kind": "engine:column",
            {{written}} }
        ]
        """;

    private static string AGaugeWritten(string written) => $$"""
        [
          { "type": "engine:screen", "id": "testpack.screens:main" },
          { "type": "engine:widget", "id": "testpack.screens:warmth",
            "screen": "testpack.screens:main", "kind": "{{GaugeType.Gauge}}",
            {{written}} }
        ]
        """;

    private static string Faults(ContentLoad load) =>
        string.Join("; ", load.Errors.Select(fault => fault.Message));
}
