// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// What a widget asks of the container it sits in, in logical pixels: how big it is, how much space it keeps
/// inside its own edges, and how far apart it sets its children. A width or height of zero asks for the
/// container's content box on that axis, which is what a screen-filling widget wants.
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct WidgetLayout(int Width, int Height, Padding Padding, int Gap);
