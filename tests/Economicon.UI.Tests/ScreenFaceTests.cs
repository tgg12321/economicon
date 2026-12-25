// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.UI.Tests;

/// <summary>
/// Drawing a running screen in another font: every widget kind that shows text lays it out in the face the
/// screen was restyled in, exactly as a screen built in that face from the start would. A widget that kept
/// the face it was made with would name that font's glyphs while the frame draws the new font's, which shows
/// wrong letters.
/// </summary>
public class ScreenFaceTests
{
    private const int Screen = 400;
    private const int PixelSize = 14;
    private const int RowHeight = 20;

    /// <summary>Long enough over a widget for its note to open.</summary>
    private const int Rested = 60_000;

    private static readonly object[] Rows = [new[] { "Grain", "Wool" }, new long[] { 42, 7 }];

    private static IEnumerable<TestCaseData> KindsThatShowText()
    {
        yield return Kind(WidgetTree.Text, face => new TextWidget("Grain depot", face, PixelSize));
        yield return Kind(WidgetTree.Button, face => new ButtonWidget("Build", face, PixelSize));
        yield return Kind(WidgetTree.Checkbox, face => new CheckboxWidget("Paused", face, PixelSize));
        yield return Kind(
            WidgetTree.List, face => new ListWidget(new WrittenRows([Rows[0]]), RowHeight, face, PixelSize));
        yield return Kind(WidgetTree.Tabs, face => new TabsWidget(["Stock"], RowHeight, 2, face, PixelSize));
        yield return Kind(WidgetTree.TextField, AFieldWithASelection);
        yield return Kind(WidgetTree.NumberField, ANumberField);
        yield return Kind(
            WidgetTree.Table,
            face => new TableWidget(
                new WrittenRows(Rows), [200, 200], RowHeight, face, PixelSize, ["Good", "Held"]));
        yield return Kind(WidgetTree.LineChart, ALineChart);
        yield return Kind(WidgetTree.BarChart, ABarChart);
    }

    [TestCaseSource(nameof(KindsThatShowText))]
    public void Restyle_InAnotherFace_DrawsTheWidgetAsOneBuiltInThatFace(
        string kind, Func<IFontFace, object> state)
    {
        ArgumentNullException.ThrowIfNull(state);
        var (before, after) = (PackFaces.OfTheBasePack(), PackFaces.OfTheMod());
        var tree = ScreenOf(kind, state(before));
        var old = Drawn(tree);

        tree.Restyle(ResolvedTheme.Nothing, after);
        var switched = Drawn(tree);

        AssertItIsDrawnAs(switched, Drawn(ScreenOf(kind, state(after))), old);
    }

    [Test]
    public void Restyle_InAnotherFace_DrawsAnOpenNoteAsOneBuiltInThatFace()
    {
        var (before, after) = (PackFaces.OfTheBasePack(), PackFaces.OfTheMod());
        var tree = ScreenWithAnOpenNote(before);
        var old = Drawn(tree);

        tree.Restyle(ResolvedTheme.Nothing, after);
        var switched = Drawn(tree);

        AssertItIsDrawnAs(switched, Drawn(ScreenWithAnOpenNote(after)), old);
    }

    [Test]
    public void Restyle_WithNoFaceAfterOne_DrawsEachWidgetInTheFaceItWasMadeWith()
    {
        var tree = ScreenOf(
            WidgetTree.Text.ToString(), new TextWidget("Grain", PackFaces.OfTheBasePack(), PixelSize));
        var own = Drawn(tree);
        tree.Restyle(ResolvedTheme.Nothing, PackFaces.OfTheMod());
        _ = Drawn(tree);

        tree.Restyle(ResolvedTheme.Nothing);

        Assert.That(Drawn(tree).Glyphs, Is.EqualTo(own.Glyphs));
    }

    private static void AssertItIsDrawnAs(Frame switched, Frame built, Frame old) => Assert.Multiple(() =>
    {
        Assert.That(built.Glyphs, Is.Not.EqualTo(old.Glyphs), "the two fonts lay this text out differently");
        Assert.That(switched.Glyphs, Is.EqualTo(built.Glyphs), "every glyph and where it stands");
        Assert.That(switched.Runs, Is.EqualTo(built.Runs), "every run of text and where it starts");
        Assert.That(switched.Quads, Is.EqualTo(built.Quads), "every box measured from the text");
    });

    private static TestCaseData Kind(NamespacedId kind, Func<IFontFace, object> state) =>
        new TestCaseData(kind.ToString(), state).SetArgDisplayNames(kind.ToString());

    private static WidgetTree ScreenOf(string kind, object state)
    {
        var tree = new WidgetTree();
        var widget = tree.Add(
            WidgetTree.Root,
            tree.KindFor(new NamespacedId(kind)),
            new WidgetLayout { Width = Screen, Height = Screen / 2 },
            state);
        if (state is TabsWidget)
        {
            tree.Add(widget, tree.KindFor(WidgetTree.Column), new WidgetLayout { Grow = 1 });
        }

        return tree;
    }

    private static WidgetTree ScreenWithAnOpenNote(IFontFace face)
    {
        var tree = ScreenOf(WidgetTree.Button.ToString(), new ButtonWidget("Build", face, PixelSize));
        var note = new TooltipWidget("Costs 12", face, PixelSize, Screen, new Padding(2, 2, 2, 2))
        {
            Owner = tree.HandleOf(tree.ChildOf(WidgetTree.Root, 0)),
        };
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Tooltip), default, note);
        tree.LayOut(Screen, Screen);
        tree.ReportPointer(new PointerFrame(1, 1));
        tree.ReportPointer(new PointerFrame(1, 1) { AtMilliseconds = Rested });
        return tree;
    }

    private static TextFieldWidget AFieldWithASelection(IFontFace face)
    {
        var field = new TextFieldWidget(face, PixelSize);
        field.Editable.Show("Granary");
        field.Editable.Move(CaretStep.ToTheStart, extendingTheSelection: true);
        return field;
    }

    private static NumberFieldWidget ANumberField(IFontFace face)
    {
        var field = new NumberFieldWidget(face, PixelSize, NumberRange.OfWholeNumbers(0, 1000));
        field.ShowTheWholeNumber(500);
        return field;
    }

    private static LineChartWidget ALineChart(IFontFace face)
    {
        var chart = new LineChartWidget(face, PixelSize);
        var series = new ChartSeries(capacity: 4, plotColumns: Screen);
        series.Append(1, 10);
        series.Append(2, 40);
        chart.Add(series, colour: null);
        return chart;
    }

    private static BarChartWidget ABarChart(IFontFace face)
    {
        var chart = new BarChartWidget(face, PixelSize);
        chart.Show([10, 40, 25], colour: null);
        return chart;
    }

    private static Frame Drawn(WidgetTree tree)
    {
        var list = new UiDrawList(
            new DrawQuad[64],
            new DrawGlyphRun[32],
            new LaidOutGlyph[1024],
            new DrawPolyline[4],
            new Vector2[2 * Screen]);
        tree.LayOut(Screen, Screen);
        list.StartFrame(tree.RectangleOf(WidgetTree.Root));
        tree.WriteDrawList(list);
        return new Frame(list.Glyphs.ToArray(), list.GlyphRuns.ToArray(), list.Quads.ToArray());
    }

    private sealed record Frame(LaidOutGlyph[] Glyphs, DrawGlyphRun[] Runs, DrawQuad[] Quads);
}
