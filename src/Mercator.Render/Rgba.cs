// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;

namespace Mercator.Render;

/// <summary>
/// A colour as red, green, blue and alpha, one byte each: the order a target's pixels read back in and the
/// order a picture file keeps them. A colour that is not opaque is premultiplied, each channel already
/// multiplied by the alpha, which is what the engine's blending expects (work/m4-render-core/progress.md, T1).
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct Rgba(byte Red, byte Green, byte Blue, byte Alpha)
{
    /// <summary>The four channels as fractions from 0 to 1, which is what a shader's constants hold.</summary>
    internal Vector4 Fractions => new Vector4(Red, Green, Blue, Alpha) / 255f;
}
