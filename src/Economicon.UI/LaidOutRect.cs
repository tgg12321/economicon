// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// A laid-out area in logical units, measured from the top left of the screen. A rectangle may reach outside
/// the area it was laid out in: a row scrolled half out of view keeps its whole height, and whoever draws it
/// clips.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct LaidOutRect(int X, int Y, int Width, int Height);
