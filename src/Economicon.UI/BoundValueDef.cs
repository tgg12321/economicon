// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One value of a view model as a pack declares it (<see cref="ViewDef.Shows"/>): the name a binding reaches
/// it by and the kind of value it holds, which is what tells a load whether the widget bound to it shows that
/// kind at all.
/// </summary>
public sealed record BoundValueDef
{
    /// <summary>The name a <see cref="WidgetDef.Binding"/> or a <see cref="SeriesDef.Binding"/> reaches it by.</summary>
    public required string Name { get; init; }

    /// <summary>
    /// The kind of value it holds, written as one of <see cref="BoundKind"/>'s names in camel case:
    /// <c>text</c>, <c>whole</c>, <c>fixedPoint</c>, <c>truth</c> or <c>rows</c>.
    /// </summary>
    public required string Holds { get; init; }

    /// <summary>
    /// How many columns each of its rows holds, for a value holding <see cref="BoundKind.Rows"/>: what a
    /// table's written columns and a bar chart's column number are checked against. Left out for every other
    /// kind, none of which holds rows.
    /// </summary>
    public ColumnCountDef? Columns { get; init; }
}
