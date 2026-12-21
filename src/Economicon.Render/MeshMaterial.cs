// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.Render;

/// <summary>Unlit scene colour, premultiplied and multiplied by each instance tint.</summary>
[StructLayout(LayoutKind.Auto)]
public readonly record struct MeshMaterial(Rgba Colour);
