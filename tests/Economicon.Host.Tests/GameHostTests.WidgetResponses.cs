// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using Economicon.UI;
using Economicon.UI.Tests;
using NUnit.Framework;
using TestMod.Presentation;

namespace Economicon.Host.Tests;

/// <summary>
/// Every answer a widget gives the pointer is in the pixels of the first frame begun after the event, in a
/// running host drawing to a real device: the event is injected, one frame is pumped, and the picture that
/// frame submitted already shows the answer (goal.md of work/m5-widgets, <i>Done when</i> 4 and
/// <i>Decisions already made</i>, "Next frame"). The host's own report says the same, naming the frame the
/// screen responded in.
/// </summary>
/// <remarks>
/// What every one of these answers changes is a quad's colour or where a quad is, never the text itself, so
/// the glyphs are left where an empty atlas leaves them: asked for and drawn by no frame here. The pictures
/// of the widgets with their text drawn are <c>WidgetPictureTests</c>, in the interface's own drawing tests.
/// </remarks>
public partial class GameHostTests
{
    private const int RowHeight = 8;
    private const int RowsInTheList = 8;

    private static readonly int[] ColumnWidths = [10, 10];

    /// <summary>One column of rows, which is what a list shows: eight of them, twice a screen's worth.</summary>
    private static readonly object[] Names = [new[] { "a", "b", "c", "d", "e", "f", "g", "h" }];

    private static readonly string[] Headers = ["good", "stock"];

    // One array per column, which is what a row source a test writes out takes.
    private static readonly object[] Goods = [new[] { "a", "b", "c", "d" }, new[] { "4", "3", "2", "1" }];

    [Test]
    public void NextFrame_ThePointerMovingOntoAButton_ShowsTheHoveredFaceInThatFramesPixels()
    {
        using var screen = new WidgetScreen(static tree => tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Width = 20, Height = 10 },
            new ButtonWidget("buy", new FixedAdvanceFontFace(), 2),
            id: "button"));
        screen.Settle();
        Assert.That(screen.ColourAt(1, 1), Is.EqualTo(NeutralLook.Surface), "the button at rest");

        screen.MoveTo(5, 5);

        Assert.Multiple(() =>
        {
            Assert.That(screen.ColourAt(1, 1), Is.EqualTo(NeutralLook.HoveredSurface));
            screen.AssertItRespondedInThePumpedFrame(withAPress: false);
        });
    }

    [Test]
    public void NextFrame_APressOnAButton_ShowsThePressedFaceInThatFramesPixels()
    {
        using var screen = new WidgetScreen(static tree => tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Width = 20, Height = 10 },
            new ButtonWidget("buy", new FixedAdvanceFontFace(), 2),
            id: "button"));
        screen.MoveTo(5, 5);
        screen.Settle();

        // Inside the mark the press puts round the button it gives the keyboard to, which runs along its edges.
        var insideTheFace = NeutralLook.FocusMarkThickness + 1;
        Assert.That(
            screen.ColourAt(insideTheFace, insideTheFace),
            Is.EqualTo(NeutralLook.HoveredSurface),
            "hovered, not yet pressed");

        screen.PressAt(5, 5);

        Assert.Multiple(() =>
        {
            Assert.That(
                screen.ColourAt(insideTheFace, insideTheFace), Is.EqualTo(NeutralLook.PressedSurface));
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    [Test]
    public void NextFrame_AClickOnACheckbox_ShowsItsTickInThatFramesPixels()
    {
        var checkbox = new CheckboxWidget("tax", new FixedAdvanceFontFace(), 2);
        using var screen = new WidgetScreen(tree => tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Checkbox),
            new WidgetLayout { Width = 30, Height = NeutralLook.CheckboxSize },
            checkbox,
            id: "checkbox"));
        screen.MoveTo(5, 5);
        screen.Settle();
        var middleOfTheBox = NeutralLook.CheckboxSize / 2;
        Assert.That(
            screen.ColourAt(middleOfTheBox, middleOfTheBox),
            Is.EqualTo(NeutralLook.HoveredSurface),
            "an unticked box");

        screen.ClickAt(5, 5);

        Assert.Multiple(() =>
        {
            Assert.That(checkbox.Checked, Is.True, "the click ticked it");
            Assert.That(screen.ColourAt(middleOfTheBox, middleOfTheBox), Is.EqualTo(NeutralLook.Tick));
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    [Test]
    public void NextFrame_AClickOnATabHeader_ShowsThatTabChosenInThatFramesPixels()
    {
        var tabs = new TabsWidget(["one", "two"], headerHeight: 8, headerPadding: 1, new FixedAdvanceFontFace(), 2);
        using var screen = new WidgetScreen(tree =>
        {
            var widget = tree.Add(
                WidgetTree.Root, tree.KindFor(WidgetTree.Tabs), new WidgetLayout { Grow = 1 }, tabs,
                id: "tabs");
            tree.Add(widget, tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 }, id: "first-tab");
            tree.Add(widget, tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 }, id: "second-tab");
            return widget;
        });
        screen.Settle();
        var second = tabs.HeaderOf(1);

        // Inside the mark the click puts round the widget it gives the keyboard to, which lies along the
        // widget's own top edge and would otherwise be what this point reads.
        var insideTheHeader = second.Y + NeutralLook.FocusMarkThickness;
        Assert.That(
            screen.ColourAt(second.X, insideTheHeader), Is.EqualTo(NeutralLook.Header), "a tab not chosen");

        screen.ClickAt(second.X + 1, second.Y + 1);

        Assert.Multiple(() =>
        {
            Assert.That(tabs.Chosen, Is.EqualTo(1), "the click chose the second tab");
            Assert.That(screen.ColourAt(second.X, insideTheHeader), Is.EqualTo(NeutralLook.ChosenHeader));
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    [Test]
    public void NextFrame_AClickOnATableHeader_ShowsTheSortedHeaderInThatFramesPixels()
    {
        var table = GoodsTable();
        using var screen = new WidgetScreen(tree => tree.Add(
            WidgetTree.Root, tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, table,
            id: "table"));
        screen.Settle();
        var header = table.HeaderOf(1);

        // Inside the mark the click puts round the table, which lies along the table's own top edge.
        var insideTheHeader = header.Y + NeutralLook.FocusMarkThickness;
        Assert.That(
            screen.ColourAt(header.X, insideTheHeader), Is.EqualTo(NeutralLook.Header), "an unsorted header");

        screen.ClickAt(header.X + 1, header.Y + 1);

        Assert.Multiple(() =>
        {
            Assert.That(table.SortedColumn, Is.EqualTo(1), "the click sorted by that column");
            Assert.That(screen.ColourAt(header.X, insideTheHeader), Is.EqualTo(NeutralLook.SortedHeader));
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    [Test]
    public void NextFrame_AClickOnATableRow_ShowsThatRowPickedInThatFramesPixels()
    {
        var table = GoodsTable();
        using var screen = new WidgetScreen(tree => tree.Add(
            WidgetTree.Root, tree.KindFor(WidgetTree.Table), new WidgetLayout { Grow = 1 }, table,
            id: "table"));
        screen.Settle();
        var row = FirstRowOf(screen, table);

        // Inside the mark the click puts round the table, which runs down the table's own left edge.
        var insideTheRow = row.X + NeutralLook.FocusMarkThickness + 1;
        Assert.That(
            screen.ColourAt(insideTheRow, row.Y + 1), Is.EqualTo(NeutralLook.Surface), "a row not picked");

        screen.ClickAt(row.X + 1, row.Y + 1);

        Assert.Multiple(() =>
        {
            Assert.That(table.SelectedRow, Is.EqualTo(0), "the click picked the first row shown");
            Assert.That(screen.ColourAt(insideTheRow, row.Y + 1), Is.EqualTo(NeutralLook.SelectedRow));
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    /// <summary>
    /// The wheel moves the rows under the pointer, and the picture of that frame already shows them moved:
    /// the row the list has picked is drawn in its own colour, so where that colour is says where the rows
    /// are. Nothing was pressed in the frame, so nothing was pumped in it either.
    /// </summary>
    [Test]
    public void NextFrame_TheWheelOverAList_ShowsTheRowsMovedInThatFramesPixels()
    {
        var list = new ListWidget(new WrittenRows(Names), RowHeight, new FixedAdvanceFontFace(), 2);
        using var screen = new WidgetScreen(tree => tree.Add(
            WidgetTree.Root, tree.KindFor(WidgetTree.List), new WidgetLayout { Grow = 1 }, list,
            id: "list"));

        // A row the box cannot reach until the wheel has turned, so where its colour is says where the rows
        // are: the list is twice as tall as the screen, and this row is in its second half.
        list.Select(5);
        screen.MoveTo(5, 5);
        screen.Settle();
        Assert.That(
            screen.ColourAt(1, RowHeight), Is.EqualTo(NeutralLook.RowBackground), "the rows before the wheel");

        screen.ScrollAt(5, 5, notches: -1);

        Assert.Multiple(() =>
        {
            Assert.That(
                list.ScrollOffset,
                Is.EqualTo((RowsInTheList * RowHeight) - WidgetScreen.Pixels),
                "the wheel moved the rows to the bottom of the list");
            Assert.That(
                screen.ColourAt(1, RowHeight), Is.EqualTo(NeutralLook.SelectedRow), "the picked row, moved in");
            screen.AssertItRespondedInThePumpedFrame(withAPress: false);
        });
    }

    /// <summary>
    /// A tooltip opens because the pointer rested, which no press and no movement carries: the frame it opens
    /// in is a frame of nothing at all, and the tooltip is in that frame's pixels.
    /// </summary>
    [Test]
    public void NextFrame_ThePointerRestingPastTheTooltipDelay_ShowsTheTooltipInThatFramesPixels()
    {
        var tooltip = new TooltipWidget(
            "buys", new FixedAdvanceFontFace(), 2, widestLine: 12, new Padding(1, 1, 1, 1));
        using var screen = new WidgetScreen(tree =>
        {
            var button = tree.Add(
                WidgetTree.Root,
                tree.KindFor(WidgetTree.Button),
                new WidgetLayout { Width = 20, Height = 10 },
                new ButtonWidget("buy", new FixedAdvanceFontFace(), 2),
                id: "button");
            tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Tooltip), new WidgetLayout(), tooltip, id: "tip");
            tooltip.Owner = tree.HandleOf(button);
            return button;
        });
        screen.MoveTo(5, 5);
        screen.Settle();
        Assert.That(
            screen.ColourAt(tooltip.Box.X, tooltip.Box.Y), Is.Not.EqualTo(NeutralLook.TooltipBackground), "closed");

        screen.WaitOnTheSpotFor(NeutralLook.TooltipDelay);

        Assert.Multiple(() =>
        {
            Assert.That(screen.IsOpen(tooltip), Is.True, "the pointer rested long enough");
            Assert.That(screen.ColourAt(tooltip.Box.X, tooltip.Box.Y), Is.EqualTo(NeutralLook.TooltipBackground));
            screen.AssertItRespondedInThePumpedFrame(withAPress: false);
        });
    }

    /// <summary>
    /// The kind a mod registered of its own answers a click in the same frame the engine's kinds do, and
    /// through the public API alone: the bar is built, registered, clicked and read with what any mod has
    /// (goal.md of work/m5-widgets, <i>Done when</i> 6).
    /// </summary>
    [Test]
    public void NextFrame_AClickOnTheModsOwnWidget_ShowsItsFillMovedInThatFramesPixels()
    {
        var bar = new WarmthBar(new FixedAdvanceFontFace(), 2, warmest: WidgetScreen.Pixels);
        using var screen = new WidgetScreen(tree => tree.Add(
            WidgetTree.Root,
            tree.KindFor(WarmthBarType.Kind),
            new WidgetLayout { Width = WidgetScreen.Pixels, Height = 10 },
            bar,
            id: "warmth-bar"));
        screen.Settle();
        Assert.That(screen.ColourAt(20, 1), Is.EqualTo(WarmthBar.Track), "the bar is cold everywhere");

        screen.ClickAt(24, 5);

        Assert.Multiple(() =>
        {
            Assert.That(bar.Warmth, Is.EqualTo(24), "the click warmed the bar to where it landed");
            Assert.That(screen.ColourAt(20, 1), Is.EqualTo(WarmthBar.Fill), "the fill reached that far");
            Assert.That(screen.ColourAt(28, 1), Is.EqualTo(WarmthBar.Track), "and no further");
            screen.AssertItRespondedInThePumpedFrame(withAPress: true);
        });
    }

    /// <summary>
    /// What a frame of interface cost, as JSON an agent reads without a window: a frame in which the pointer
    /// only moved lays nothing out and rebuilds no text, and the hit test it made and the draw calls it
    /// issued are both there (goal.md of work/m5-widgets, <c>Performance</c>).
    /// </summary>
    [Test]
    public void NextFrame_AFrameInWhichThePointerOnlyMoved_ReportsNoLayoutAndTheOneHitTestItMade()
    {
        using var screen = new WidgetScreen(static tree => tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Width = 20, Height = 10 },
            new ButtonWidget("buy", new FixedAdvanceFontFace(), 2),
            id: "button"));
        screen.Settle();

        screen.MoveTo(5, 5);

        using var document = JsonDocument.Parse(screen.FrameJson());
        var root = document.RootElement;
        Assert.Multiple(() =>
        {
            Assert.That(root.GetProperty("widgetsLaidOut").GetInt32(), Is.Zero, "a hover lays nothing out");
            Assert.That(root.GetProperty("glyphRunsRebuilt").GetInt32(), Is.Zero, "and rebuilds no text");
            Assert.That(root.GetProperty("uiDrawCalls").GetInt32(), Is.Positive, "the interface pass drew");
            Assert.That(root.GetProperty("hitTests").GetInt32(), Is.EqualTo(1), "one point was tested");
        });
    }

    /// <summary>
    /// Which widget the keyboard belongs to, in the same JSON, so an agent running the host without a window
    /// can see where a typed key would land (goal.md, <c>Performance</c>, JSON output).
    /// </summary>
    [Test]
    public void NextFrame_AfterAClickOnAButton_ReportsThatButtonAsTheWidgetHoldingTheKeyboard()
    {
        using var screen = new WidgetScreen(static tree => tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Width = 20, Height = 10 },
            new ButtonWidget("buy", new FixedAdvanceFontFace(), 2),
            id: "button"));
        screen.Settle();
        var before = FocusedWidgetIn(screen.FrameJson());

        screen.ClickAt(5, 5);

        Assert.Multiple(() =>
        {
            Assert.That(before, Is.EqualTo(WidgetTree.NoWidget), "nothing held the keyboard before the click");
            Assert.That(FocusedWidgetIn(screen.FrameJson()), Is.EqualTo(screen.Widget));
        });
    }

    private static int FocusedWidgetIn(string frame)
    {
        using var document = JsonDocument.Parse(frame);
        return document.RootElement.GetProperty("focusedWidget").GetInt32();
    }

    /// <summary>The box of the first row of cells, which is the row under the table's own header strip.</summary>
    private static LaidOutRect FirstRowOf(WidgetScreen screen, TableWidget table)
    {
        var box = screen.Tree.RectangleOf(screen.Widget);
        return new LaidOutRect(box.X, box.Y + table.HeaderHeight, box.Width, table.RowHeight);
    }

    private static TableWidget GoodsTable() =>
        new(Rows(), ColumnWidths, rowHeight: 8, new FixedAdvanceFontFace(), 2, Headers);

    private static WrittenRows Rows() => new(Goods);
}
