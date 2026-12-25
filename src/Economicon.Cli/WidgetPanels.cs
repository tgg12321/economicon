// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The screen the drawn-interface scenes are built on: a grid of panels of every widget kind the engine has,
/// each panel a column holding a label, a button, a checkbox, a list, tabs over a table and a tooltip of its
/// own. <see cref="WidgetsLoad"/> walks the pointer over it, and the typing scene types into a field on it
/// and moves the focus across it, so both scenes measure frames of the same screen.
/// </summary>
/// <remarks>
/// A widget's children are one span of the tree, so the screen is built a level at a time: the root's grid
/// rows and tooltips first, then each row's panel columns, then what each panel holds, then the areas its
/// tabs hold, then the table in the first of them.
/// </remarks>
public sealed class WidgetPanels
{
    /// <summary>The rows a panel's list and a panel's table each show.</summary>
    public const int RowsShown = 3;

    /// <summary>The tabs a panel's tabs widget holds, which is what its header strip lays out.</summary>
    public const int TabsPerPanel = 2;

    /// <summary>
    /// The widgets one panel is: its own column, a label, a button, a checkbox, a list, the tabs, the two
    /// areas the tabs hold (a scroll container of the table, and the other tab), the table, and the tooltip
    /// the button owns.
    /// </summary>
    public const int WidgetsPerPanel = 10;

    /// <summary>
    /// The text's size in pixels, as the other interface scenes use, which is also the size a scene lays its
    /// own extra widgets out at.
    /// </summary>
    public const int PixelSize = 8;

    /// <summary>The height in logical units a label, a button and a checkbox are given.</summary>
    public const int LabelHeight = 14;

    /// <summary>The smallest screen the grid can be: the root, one grid row and one whole panel.</summary>
    public const int SmallestScene = 2 + WidgetsPerPanel;

    // The panels a grid row holds, which with the rows is what fixes a panel's share of the screen: twenty
    // across 2,560 pixels leaves a panel wide enough for two columns of a table.
    private const int PanelsPerRow = 20;

    // A table and a list lay out the rows their box shows and up to two beyond it, so a panel's buffers hold
    // that many slots of quads, runs and glyphs and are never grown again.
    private const int RowsBeyondTheBox = 2;

    // The rows the sources hold, which is more than a panel shows, so every list and table has rows it keeps
    // out of sight as a real screen does.
    private const int SourceRows = 16;

    // The heights the rest of a panel's parts are given in logical units at the text's size.
    private const int RowHeight = 12;
    private const int TabHeaderHeight = 14;
    private const int TabHeaderPadding = 4;

    // The longest string the screen lays out ("checkbox 1999" and the like), which is what a label's, a
    // header's and a note's glyphs are counted by.
    private const int LongestLabel = 16;

    // The columns a panel's table shows: a name and a whole number, two of the three kinds a table formats.
    private const int TableColumns = 2;

    private static readonly string[] TableHeaders = ["good", "stock"];
    private static readonly string[] TabHeaders = ["rows", "other"];

    private readonly WidgetTree _tree;
    private readonly IFontFace _face;

    /// <summary>The button of each panel, which is what the pointer rests on to open that panel's note.</summary>
    private readonly int[] _buttons;

    /// <summary>The note each panel's button owns, which a report asks whether a frame left open.</summary>
    private readonly TooltipWidget[] _tooltips;

    /// <summary>The list and the table of each panel, whose rows a layout lays out and a report counts.</summary>
    private readonly ListWidget[] _lists;
    private readonly TableWidget[] _tables;

    /// <summary>
    /// Builds the grid into <paramref name="tree"/>, which must be empty: as many whole panels as
    /// <paramref name="widgets"/> holds, and labels in the last panel for the widgets no whole panel could.
    /// </summary>
    /// <param name="tree">The screen the panels are added to.</param>
    /// <param name="face">The font every label, row, header and note is laid out in.</param>
    /// <param name="widgets">The widgets the grid is to hold, the root among them.</param>
    /// <param name="widthInPixels">How wide the target is, which fixes a table's column widths.</param>
    /// <param name="addOneMore">
    /// Adds a widget of the scene's own beside those labels, inside the last panel's column. A scene that
    /// wants none passes null, and the grid then holds exactly <paramref name="widgets"/> widgets; one that
    /// passes a builder must ask for one widget fewer.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="tree"/> or <paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="widgets"/> is fewer than <see cref="SmallestScene"/>.
    /// </exception>
    public WidgetPanels(
        WidgetTree tree,
        IFontFace face,
        int widgets,
        int widthInPixels,
        Action<WidgetTree, int>? addOneMore = null)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(face);
        ArgumentOutOfRangeException.ThrowIfLessThan(widgets, SmallestScene, nameof(widgets));

        _tree = tree;
        _face = face;
        var panels = PanelsThatFit(widgets);
        _buttons = new int[panels];
        _tooltips = new TooltipWidget[panels];
        _lists = new ListWidget[panels];
        _tables = new TableWidget[panels];
        BuildTheScreen(widgets - WidgetsOf(panels), widthInPixels, addOneMore);
    }

    /// <summary>The panels of every widget kind the screen holds.</summary>
    public int Panels => _buttons.Length;

    /// <summary>The widgets a screen of this many panels holds: the root, a grid row every twenty panels, and the panels themselves.</summary>
    public static int WidgetsOf(int panels) => 1 + GridRowsFor(panels) + (WidgetsPerPanel * panels);

    /// <summary>
    /// The whole panels a screen of that many widgets holds. The count a budget names is exact, so the
    /// screen holds as many whole panels as fit and makes the rest up with labels. A grid row costs a widget
    /// of its own every twenty panels, so the largest number of panels that fits is searched for rather than
    /// divided out.
    /// </summary>
    public static int PanelsThatFit(int widgets)
    {
        var panels = (widgets - 1) / WidgetsPerPanel;
        while (WidgetsOf(panels) > widgets)
        {
            panels--;
        }

        return panels;
    }

    /// <summary>Everything a frame of the whole screen draws, which is what the renderer holds room for.</summary>
    public static int SpritesOf(int panels, int extraLabels) =>
        ((QuadsPerPanel + GlyphsPerPanel) * panels) + (LongestLabel * extraLabels);

    /// <summary>What a frame of the screen can put in a draw list's quads.</summary>
    public static int QuadsOf(int panels) => QuadsPerPanel * panels;

    /// <summary>What a frame of the screen can put in a draw list's glyph runs.</summary>
    public static int GlyphRunsOf(int panels, int extraLabels) => (GlyphRunsPerPanel * panels) + extraLabels;

    /// <summary>What a frame of the screen can put in a draw list's glyphs.</summary>
    public static int GlyphsOf(int panels, int extraLabels) =>
        (GlyphsPerPanel * panels) + (LongestLabel * extraLabels);

    // The row slots a list or a table holds: the rows its box shows and the two a realization keeps beyond it.
    private static int RowSlots => RowsShown + RowsBeyondTheBox;

    // What one panel can put in a frame's draw list, counted from what each kind writes: the button's face,
    // the checkbox's box and its tick, the list's background and a quad a row slot, the table's column
    // headers and a background and a cell box a row slot, the tabs' strip and a header a tab, and the
    // tooltip's note.
    private static int QuadsPerPanel =>
        1 + 2 + (1 + RowSlots) + (TableColumns + (RowSlots * (1 + TableColumns))) + (1 + TabsPerPanel) + 1;

    // A glyph run a text: the three labels, a row slot of the list, every cell of the table, a column header,
    // a tab header and the tooltip's note.
    private static int GlyphRunsPerPanel =>
        3 + RowSlots + (RowSlots * TableColumns) + TableColumns + TabsPerPanel + 1;

    // The characters those runs can hold: a row's and a cell's text is as long as a table cell may be, and
    // the labels, the headers and the note are the strings the screen itself writes.
    private static int GlyphsPerPanel =>
        ((RowSlots + (RowSlots * TableColumns)) * TableWidget.CharactersPerCell)
        + ((3 + TableColumns + TabsPerPanel + 1) * LongestLabel);

    private static int GridRowsFor(int panels) => ((panels - 1) / PanelsPerRow) + 1;

    private static string LabelFor(string what, int panel) =>
        string.Create(CultureInfo.InvariantCulture, $"{what} {panel}");

    // What names one widget of the screen, so that an agent reaches a panel's button by "button-7" rather
    // than by where that panel happens to sit in the tree.
    private static string IdFor(string what, int panel) =>
        string.Create(CultureInfo.InvariantCulture, $"{what}-{panel}");

    /// <summary>The button of that panel, which is the widget a pointer rests on to open its note.</summary>
    public int ButtonOf(int panel) => _buttons[panel];

    /// <summary>The note that panel's button owns.</summary>
    public TooltipWidget TooltipOf(int panel) => _tooltips[panel];

    /// <summary>
    /// The rows the lists and the tables of the screen laid out, read off the widgets after the frame rather
    /// than added up during it.
    /// </summary>
    public int RowsLaidOut()
    {
        var rows = 0;
        for (var panel = 0; panel < _buttons.Length; panel++)
        {
            rows += _lists[panel].RowsLaidOut + _tables[panel].RowsLaidOut;
        }

        return rows;
    }

    private void BuildTheScreen(
        int extraLabels, int widthInPixels, Action<WidgetTree, int>? addOneMore)
    {
        var columnOfPanel = new int[_buttons.Length];
        var tabsOfPanel = new int[_buttons.Length];

        AddTheGridRowsAndTheTooltips();
        AddThePanelColumns(columnOfPanel);
        AddWhatAPanelHolds(columnOfPanel, tabsOfPanel, extraLabels, addOneMore);
        var scrollOfPanel = AddTheAreasTheTabsHold(tabsOfPanel);
        AddTheTables(scrollOfPanel, widthInPixels / Math.Min(PanelsPerRow, _buttons.Length));

        for (var panel = 0; panel < _buttons.Length; panel++)
        {
            _tooltips[panel].Owner = _tree.HandleOf(_buttons[panel]);
        }
    }

    private void AddTheGridRowsAndTheTooltips()
    {
        var rowKind = _tree.KindFor(WidgetTree.Row);
        for (var row = 0; row < GridRowsFor(_buttons.Length); row++)
        {
            _tree.Add(WidgetTree.Root, rowKind, new WidgetLayout { Grow = 1 }, id: IdFor("grid-row", row));
        }

        // A tooltip is drawn over everything else, so it belongs to the screen rather than to the panel whose
        // button owns it.
        var tooltipKind = _tree.KindFor(WidgetTree.Tooltip);
        for (var panel = 0; panel < _tooltips.Length; panel++)
        {
            _tooltips[panel] = new TooltipWidget(
                LabelFor("tip", panel), _face, PixelSize, LongestLabel, new Padding(4, 2, 4, 2));
            _tree.Add(
                WidgetTree.Root, tooltipKind, new WidgetLayout(), _tooltips[panel], id: IdFor("tip", panel));
        }
    }

    // A column a panel, spread over the grid rows in order, so every row but the last holds a full twenty.
    private void AddThePanelColumns(int[] columnOfPanel)
    {
        var columnKind = _tree.KindFor(WidgetTree.Column);
        for (var panel = 0; panel < columnOfPanel.Length; panel++)
        {
            var gridRow = _tree.ChildOf(WidgetTree.Root, panel / PanelsPerRow);
            columnOfPanel[panel] = _tree.Add(
                gridRow, columnKind, new WidgetLayout { Grow = 1 }, id: IdFor("panel", panel));
        }
    }

    // What every panel holds, the labels that make the widget count exact, which go to the last panel, and
    // beside them whatever the scene adds of its own.
    private void AddWhatAPanelHolds(
        int[] columnOfPanel, int[] tabsOfPanel, int extraLabels, Action<WidgetTree, int>? addOneMore)
    {
        var textKind = _tree.KindFor(WidgetTree.Text);
        for (var panel = 0; panel < columnOfPanel.Length; panel++)
        {
            var column = columnOfPanel[panel];
            _tree.Add(
                column,
                textKind,
                new WidgetLayout { Height = LabelHeight },
                new TextWidget(LabelFor("label", panel), _face, PixelSize),
                id: IdFor("label", panel));
            _buttons[panel] = _tree.Add(
                column,
                _tree.KindFor(WidgetTree.Button),
                new WidgetLayout { Height = LabelHeight },
                new ButtonWidget(LabelFor("button", panel), _face, PixelSize),
                id: IdFor("button", panel));
            _tree.Add(
                column,
                _tree.KindFor(WidgetTree.Checkbox),
                new WidgetLayout { Height = LabelHeight },
                new CheckboxWidget(LabelFor("checkbox", panel), _face, PixelSize)
                {
                    Checked = (panel % 2) == 0,
                },
                id: IdFor("checkbox", panel));

            _lists[panel] = new ListWidget(new TableLoadRows(SourceRows, 1), RowHeight, _face, PixelSize);
            _lists[panel].Select(panel % SourceRows);
            _tree.Add(
                column,
                _tree.KindFor(WidgetTree.List),
                new WidgetLayout { Height = RowsShown * RowHeight },
                _lists[panel],
                id: IdFor("list", panel));
            tabsOfPanel[panel] = _tree.Add(
                column,
                _tree.KindFor(WidgetTree.Tabs),
                new WidgetLayout { Grow = 1 },
                new TabsWidget(TabHeaders, TabHeaderHeight, TabHeaderPadding, _face, PixelSize),
                id: IdFor("tabs", panel));
        }

        var lastColumn = columnOfPanel[^1];
        AddTheLabelsNoPanelCouldHold(lastColumn, textKind, extraLabels);
        addOneMore?.Invoke(_tree, lastColumn);
    }

    // The widgets no whole panel could hold, as labels in the last panel, so the screen holds exactly the
    // count the budget names.
    private void AddTheLabelsNoPanelCouldHold(int column, int textKind, int labels)
    {
        for (var label = 0; label < labels; label++)
        {
            _tree.Add(
                column,
                textKind,
                new WidgetLayout { Height = LabelHeight },
                new TextWidget(LabelFor("more", label), _face, PixelSize),
                id: IdFor("more", label));
        }
    }

    // The two areas a panel's tabs hold: a scroll container the table sits in, so the rows the tab has no
    // room for are clipped away, and a plain row for the tab nothing is on.
    private int[] AddTheAreasTheTabsHold(int[] tabsOfPanel)
    {
        var scrollOfPanel = new int[tabsOfPanel.Length];
        var scrollKind = _tree.KindFor(WidgetTree.Scroll);
        var rowKind = _tree.KindFor(WidgetTree.Row);
        for (var panel = 0; panel < tabsOfPanel.Length; panel++)
        {
            scrollOfPanel[panel] = _tree.Add(
                tabsOfPanel[panel], scrollKind, new WidgetLayout { Grow = 1 }, id: IdFor("scroll", panel));
            _tree.Add(
                tabsOfPanel[panel], rowKind, new WidgetLayout { Grow = 1 }, id: IdFor("second-tab", panel));
        }

        return scrollOfPanel;
    }

    private void AddTheTables(int[] scrollOfPanel, int panelWidth)
    {
        var tableKind = _tree.KindFor(WidgetTree.Table);
        Span<int> columnWidths = stackalloc int[TableColumns];
        columnWidths.Fill(Math.Max(1, panelWidth / TableColumns));
        for (var panel = 0; panel < scrollOfPanel.Length; panel++)
        {
            var table = new TableWidget(
                new TableLoadRows(SourceRows, TableColumns),
                columnWidths,
                RowHeight,
                _face,
                PixelSize,
                TableHeaders);
            table.SortBy(1, SortDirection.Ascending);
            table.Select(panel % SourceRows);
            _tree.Add(
                scrollOfPanel[panel],
                tableKind,
                new WidgetLayout
                {
                    Width = columnWidths[0] * TableColumns,
                    Height = table.HeaderHeight + (RowsShown * RowHeight),
                },
                table,
                id: IdFor("table", panel));
            _tables[panel] = table;
        }
    }
}
