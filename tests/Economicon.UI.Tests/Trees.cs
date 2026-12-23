// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>
/// Trees the table tests build: a table in a row inside the root column, both of which pass the whole screen
/// through to it. Every behaviour these tests hold the table to must hold with containers above it, so the
/// table they drive is nested rather than added to the root.
/// </summary>
internal static class Trees
{
    /// <summary>The row a nested table sits in, which takes the whole screen the root column gives it.</summary>
    internal static int BodyUnderTheRoot(WidgetTree tree) =>
        tree.Add(WidgetTree.Root, tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });

    /// <summary>Puts a table in a container, growing to fill it.</summary>
    internal static int TableIn(WidgetTree tree, int container, TableWidget table) =>
        tree.Add(
            container,
            tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Grow = 1 },
            tree.PayloadForTable(table));

    internal static int WithTable(WidgetTree tree, TableWidget table) =>
        TableIn(tree, BodyUnderTheRoot(tree), table);

    /// <summary>Puts a chart in a container, growing to fill it.</summary>
    internal static int ChartIn(WidgetTree tree, int container, LineChartWidget chart) =>
        tree.Add(
            container,
            tree.KindFor(WidgetTree.LineChart),
            new WidgetLayout { Grow = 1 },
            tree.PayloadForChart(chart));

    internal static int WithChart(WidgetTree tree, LineChartWidget chart) =>
        ChartIn(tree, BodyUnderTheRoot(tree), chart);

    /// <summary>Puts a bar chart in a container, growing to fill it.</summary>
    internal static int BarChartIn(WidgetTree tree, int container, BarChartWidget chart) =>
        tree.Add(
            container,
            tree.KindFor(WidgetTree.BarChart),
            new WidgetLayout { Grow = 1 },
            tree.PayloadForBarChart(chart));

    internal static int WithBarChart(WidgetTree tree, BarChartWidget chart) =>
        BarChartIn(tree, BodyUnderTheRoot(tree), chart);
}
