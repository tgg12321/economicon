// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// What one series cost the last frame, so an agent can see whether a chart is reading its whole history
/// every frame or only the point that arrived.
/// </summary>
/// <param name="PointsHeld">How many points the ring holds.</param>
/// <param name="PointsRead">
/// How many of those points the series read between the previous reduction and the end of the last one.
/// Appending reads the point itself and the one it pushes out, so a steady frame reads two; a frame that
/// had to cut the history into new columns reads every point held, which is the cost the reduction exists
/// to avoid.
/// </param>
/// <param name="PointsDrawn">
/// How many points the last reduction handed the caller: at most two for each pixel column of the plot.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ChartSeriesReport(int PointsHeld, int PointsRead, int PointsDrawn);
