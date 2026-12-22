// SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.CodeAnalysis;

namespace Economicon.Analyzers;

/// <summary>
/// The nested row source the generator writes for each list property: its columns, the cell a table reads
/// out of a row, and the comparison that says which rows moved.
/// </summary>
internal static partial class ViewModelSource
{
    private static IEnumerable<string> RowsHeldBy(BoundProperty property) =>
    [
        "/// <summary>",
        $"/// The rows the bound property {property.Name} holds: one column per field of the row, in the order",
        "/// they are declared. A row is a plain struct, so no column of it holds text.",
        "/// </summary>",
        $"private sealed class {RowsClassOf(property)} : global::Economicon.UI.RowsOf<{property.Row}>",
        "{",
        $"    public override int ColumnCount => {property.Columns.Length};",
        "",
        .. Indented(
        [
            "/// <inheritdoc/>",
            $"protected override {ColumnKind} KindOfColumn(int column)",
            "{",
            "    return column switch",
            "    {",
            .. property.Columns.Select((column, index) => $"        {index} => {ColumnKind}.{column.Kind},"),
            $"        _ => throw {ThrownForColumnCount(property)},",
            "    };",
            "}",
            "",
            .. CellsOf(property, BoundKind.Text),
            "",
            .. CellsOf(property, BoundKind.Whole),
            "",
            .. CellsOf(property, BoundKind.FixedPoint),
            "",
            .. MovedRowsOf(property),
        ]),
        "}",
    ];

    // The comparison a take makes once per copy. It reads the row's members, never its bytes, so padding
    // between members cannot read as a change, and the loop lives in the generated class, so a row costs no
    // call. A row type with no column has nothing that could differ.
    private static IEnumerable<string> MovedRowsOf(BoundProperty property) =>
    [
        "/// <inheritdoc/>",
        $"protected override void MarkRowsThatMoved(global::System.ReadOnlySpan<{property.Row}> was,",
        $"    global::System.ReadOnlySpan<{property.Row}> now, global::System.Span<bool> moved)",
        "{",
        .. property.Columns.Length == 0
            ? (IEnumerable<string>)["    moved.Clear();"]
            : [
                "    for (var row = 0; row < moved.Length; row++)",
                "    {",
                "        moved[row] =",
                .. property.Columns.Select((column, index) => string.Concat(
                    index == 0 ? "            " : "            || ",
                    $"was[row].{column.Field} != now[row].{column.Field}",
                    index == property.Columns.Length - 1 ? ";" : string.Empty)),
                "    }",
            ],
        "}",
    ];

    // The base class checks the row, the column and the kind before it asks, so a cell that arrives here is
    // one this source has; a row type with no column of the kind answers nothing at all.
    private static IEnumerable<string> CellsOf(BoundProperty property, BoundKind kind)
    {
        var read = Reads(kind);
        var cells = property.Columns
            .Select((column, index) => (column, index))
            .Where(found => found.column.Kind == kind)
            .ToArray();

        if (cells.Length == 0)
        {
            return
            [
                "/// <inheritdoc/>",
                $"protected override {read.Type} {read.Method}Of(int row, int column) =>",
                $"    throw {ThrownForColumn(property, read.None)};",
            ];
        }

        return
        [
            "/// <inheritdoc/>",
            $"protected override {read.Type} {read.Method}Of(int row, int column)",
            "{",
            "    return column switch",
            "    {",
            .. cells.Select(found => $"        {found.index} => Rows[row].{found.column.Field},"),
            $"        _ => throw {ThrownForColumn(property, read.None)},",
            "    };",
        "}",
        ];
    }

    private static string ThrownForColumnCount(BoundProperty property) =>
        "new global::System.ArgumentOutOfRangeException(nameof(column), column, "
        + $"\"The rows of {property.Name} have {property.Columns.Length} "
        + $"{(property.Columns.Length == 1 ? "column" : "columns")}.\")";

    private static string ThrownForColumn(BoundProperty property, string none) =>
        "new global::System.ArgumentOutOfRangeException(nameof(column), column, "
        + $"\"The rows of {property.Name} have no {none} column at that index.\")";

    private static string RowsClassOf(BoundProperty property) => property.Member.TrimStart('@') + "Rows";
}
