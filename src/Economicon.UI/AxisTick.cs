// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// One tick a chart draws: its value, the pixel of the plot it falls on, and where its label was written in
/// the caller's character buffer.
/// </summary>
/// <param name="Value">The tick's value, a multiple of the axis's step.</param>
/// <param name="Pixel">
/// How far into the plot the tick falls, from its left edge for <see cref="AxisDirection.Across"/> and from
/// its top edge for <see cref="AxisDirection.Up"/>.
/// </param>
/// <param name="LabelStart">Where the label starts in the character buffer the caller passed.</param>
/// <param name="LabelLength">How many characters of it the label took.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct AxisTick(double Value, int Pixel, int LabelStart, int LabelLength);
