// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// How the widget screen is built: how many panels a widget count holds, and the panels themselves, a level
/// of the tree at a time.
/// </summary>
public sealed partial class WidgetsLoad
{
    // The widgets a screen of this many panels holds: the root, a grid row every twenty panels, and the
    // panels themselves.
    private static int WidgetsOf(int panels) => 1 + GridRowsFor(panels) + (WidgetsPerPanel * panels);

    private static int GridRowsFor(int panels) => ((panels - 1) / PanelsPerRow) + 1;

    // The count the budget names is exact, so the screen holds as many whole panels as fit and makes the rest
    // up with labels. A grid row costs a widget of its own every twenty panels, so the largest number of
    // panels that fits is searched for rather than divided out.
    private static int PanelsThatFit(int widgets)
    {
        var panels = (widgets - 1) / WidgetsPerPanel;
        while (WidgetsOf(panels) > widgets)
        {
            panels--;
        }

        return panels;
    }

    // Everything a frame of the whole screen draws, which is what the renderer holds room for.
    private static int SpritesOf(int panels, int extraLabels) =>
        ((QuadsPerPanel + GlyphsPerPanel) * panels) + (LongestLabel * extraLabels);

    private static string LabelFor(string what, int panel) =>
        string.Create(CultureInfo.InvariantCulture, $"{what} {panel}");

    /// <summary>
    /// The screen: a grid of panels, every panel a column holding a label, a button, a checkbox, a list and
    /// tabs whose first tab holds a table, with a tooltip of the button's own.
    /// </summary>
    /// <remarks>
    /// A widget's children are one span of the tree, so the screen is built a level at a time: the root's
    /// grid rows and tooltips first, then each row's panel columns, then what each panel holds, then the
    /// areas its tabs hold, then the table in the first of them.
    /// </remarks>
    private void BuildTheScreen(int extraLabels, int widthInPixels)
    {
        var columnOfPanel = new int[_buttons.Length];
        var tabsOfPanel = new int[_buttons.Length];

        AddTheGridRowsAndTheTooltips();
        AddThePanelColumns(columnOfPanel);
        AddWhatAPanelHolds(columnOfPanel, tabsOfPanel, extraLabels);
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
            _tree.Add(WidgetTree.Root, rowKind, new WidgetLayout { Grow = 1 });
        }

        // A tooltip is drawn over everything else, so it belongs to the screen rather than to the panel whose
        // button owns it.
        var tooltipKind = _tree.KindFor(WidgetTree.Tooltip);
        for (var panel = 0; panel < _tooltips.Length; panel++)
        {
            _tooltips[panel] = new TooltipWidget(
                LabelFor("tip", panel), _scene.Face, PixelSize, LongestLabel, new Padding(4, 2, 4, 2));
            _tree.Add(WidgetTree.Root, tooltipKind, new WidgetLayout(), _tooltips[panel]);
        }
    }

    // A column a panel, spread over the grid rows in order, so every row but the last holds a full twenty.
    private void AddThePanelColumns(int[] columnOfPanel)
    {
        var columnKind = _tree.KindFor(WidgetTree.Column);
        for (var panel = 0; panel < columnOfPanel.Length; panel++)
        {
            var gridRow = _tree.ChildOf(WidgetTree.Root, panel / PanelsPerRow);
            columnOfPanel[panel] = _tree.Add(gridRow, columnKind, new WidgetLayout { Grow = 1 });
        }
    }

    // What every panel holds, and the labels that make the widget count exact, which go to the last panel.
    private void AddWhatAPanelHolds(int[] columnOfPanel, int[] tabsOfPanel, int extraLabels)
    {
        var textKind = _tree.KindFor(WidgetTree.Text);
        for (var panel = 0; panel < columnOfPanel.Length; panel++)
        {
            var column = columnOfPanel[panel];
            _tree.Add(
                column,
                textKind,
                new WidgetLayout { Height = LabelHeight },
                new TextWidget(LabelFor("label", panel), _scene.Face, PixelSize));
            _buttons[panel] = _tree.Add(
                column,
                _tree.KindFor(WidgetTree.Button),
                new WidgetLayout { Height = LabelHeight },
                new ButtonWidget(LabelFor("button", panel), _scene.Face, PixelSize));
            _tree.Add(
                column,
                _tree.KindFor(WidgetTree.Checkbox),
                new WidgetLayout { Height = LabelHeight },
                new CheckboxWidget(LabelFor("checkbox", panel), _scene.Face, PixelSize)
                {
                    Checked = (panel % 2) == 0,
                });

            _lists[panel] = new ListWidget(
                new TableLoadRows(SourceRows, 1), RowHeight, _scene.Face, PixelSize);
            _lists[panel].Select(panel % SourceRows);
            _tree.Add(
                column,
                _tree.KindFor(WidgetTree.List),
                new WidgetLayout { Height = RowsShown * RowHeight },
                _lists[panel]);
            tabsOfPanel[panel] = _tree.Add(
                column,
                _tree.KindFor(WidgetTree.Tabs),
                new WidgetLayout { Grow = 1 },
                new TabsWidget(TabHeaders, TabHeaderHeight, TabHeaderPadding, _scene.Face, PixelSize));
        }

        AddTheLabelsNoPanelCouldHold(columnOfPanel[^1], textKind, extraLabels);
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
                new TextWidget(LabelFor("more", label), _scene.Face, PixelSize));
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
            scrollOfPanel[panel] = _tree.Add(tabsOfPanel[panel], scrollKind, new WidgetLayout { Grow = 1 });
            _tree.Add(tabsOfPanel[panel], rowKind, new WidgetLayout { Grow = 1 });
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
                _scene.Face,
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
                table);
            _tables[panel] = table;
        }
    }

    // The rows the lists and the tables of the screen laid out, read off the widgets after the frame rather
    // than added up during it.
    private int RowsLaidOut()
    {
        var rows = 0;
        for (var panel = 0; panel < _buttons.Length; panel++)
        {
            rows += _lists[panel].RowsLaidOut + _tables[panel].RowsLaidOut;
        }

        return rows;
    }
}
