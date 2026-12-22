// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Economicon.Render;

namespace Economicon.UI;

/// <summary>A filled rectangle of a UI draw list: a row's background, a cell's box.</summary>
/// <param name="Rectangle">Where it goes, in the tree's coordinates.</param>
/// <param name="Tint">The colour it is filled with, alpha premultiplied, as a sprite's tint is.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct DrawQuad(LaidOutRect Rectangle, Rgba Tint);
