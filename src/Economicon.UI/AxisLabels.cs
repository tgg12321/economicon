// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// What laying an axis's labels out came to, so a chart can place them and an agent can see how much of the
/// axis the plot's size left room for.
/// </summary>
/// <param name="Kept">How many ticks were labelled, which are the first <paramref name="Kept"/> written.</param>
/// <param name="Dropped">
/// How many of the axis's ticks were left unlabelled because their labels would have overlapped at this
/// pixel size and plot size.
/// </param>
/// <param name="WidestLabel">
/// The widest of the axis's labels, in pixels: the room a chart leaves beside the plot for them. It is the
/// widest of all of them, dropped ones included, because that is the width the dropping itself was decided
/// against; a gutter a few pixels wider than the labels left in it is not a thing a reader can see.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct AxisLabels(int Kept, int Dropped, int WidestLabel);
