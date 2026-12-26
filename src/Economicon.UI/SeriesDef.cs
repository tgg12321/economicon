// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.UI;

/// <summary>
/// One series of a line chart written in a layout file: the view model property whose history it records, or
/// none where the game fills the history itself, and the colour it is drawn in. The series are drawn in the
/// order the file wrote them.
/// </summary>
public sealed record SeriesDef
{
    /// <summary>
    /// The name of the bound property of the screen's view model this series records, one point for each
    /// publication in which that property moved. Resolved to the view model's own index at load, like
    /// <see cref="WidgetDef.Binding"/>, so a name no view model has is a fault of the pack. Left out, the
    /// series follows no property and holds whatever the game filled it with
    /// (<see cref="ChartSeries.Fill"/>), which is how a history of ticks no publication carried is drawn.
    /// </summary>
    public string? Binding { get; init; }

    /// <summary>
    /// The colour the series is drawn in, written as <c>#rrggbb</c> or <c>#rrggbbaa</c>, or nothing to leave
    /// it to the theme, which draws it in the accent of the chart's own style.
    /// </summary>
    public string? Colour { get; init; }
}
