// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// One point of a chart series: the value a property held and the simulation tick it was published at.
/// </summary>
/// <remarks>
/// The tick travels with the value because a chart samples publications rather than ticks: a publication
/// the frame thread never read leaves no point, so points arrive with gaps between their ticks, and only
/// the tick says where along the axis a point belongs. The value is a double because presentation converts
/// the simulation's whole numbers and fixed-point ratios once, when the point is appended.
/// </remarks>
/// <param name="Tick">The simulation tick the value was published at.</param>
/// <param name="Value">The value as published, never a reduced or rounded one.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ChartPoint(long Tick, double Value);
