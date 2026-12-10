// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>
/// A colour as red, green, blue and alpha, one byte each: the order a target's pixels read back in and the
/// order a picture file keeps them. A colour that is not opaque is premultiplied, each channel already
/// multiplied by the alpha, which is what the engine's blending expects (work/m4-render-core/progress.md, T1).
/// </summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct Rgba(byte Red, byte Green, byte Blue, byte Alpha);
