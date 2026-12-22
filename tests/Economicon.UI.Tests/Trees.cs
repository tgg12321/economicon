// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI.Tests;

/// <summary>Trees the table tests build: one table under the root, taking the whole screen.</summary>
internal static class Trees
{
    internal static int WithTable(WidgetTree tree, TableWidget table) =>
        tree.Add(
            WidgetTree.Root,
            tree.KindFor(WidgetTree.Table),
            new WidgetLayout { Grow = 1 },
            tree.PayloadForTable(table));
}
