// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// What a whole chart cost the last frame it was written into a draw list, summed over its series, so an
/// agent can see how much a chart holds and how little of it a frame has to touch.
/// </summary>
/// <param name="PointsHeld">
/// How many points the chart's rings hold between them, or how many bars a bar chart was given.
/// </param>
/// <param name="PointsRead">How many of those points the last frame read.</param>
/// <param name="PointsDrawn">
/// How many points the reductions handed the chart - at most two for each pixel column of the plot, per
/// series - or how many bars a bar chart drew.
/// </param>
/// <param name="Segments">
/// How many line segments the chart wrote, which is none for a bar chart. A series of one point still draws a
/// segment, which the renderer draws as the round end of a line, so a chart with one reading shows it.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ChartReport(int PointsHeld, int PointsRead, int PointsDrawn, int Segments);
