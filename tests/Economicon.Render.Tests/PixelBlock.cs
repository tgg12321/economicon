// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render.Tests;

/// <summary>A rectangle of a picture's pixels, from its left top pixel.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly record struct PixelBlock(int Left, int Top, int Width, int Height);
