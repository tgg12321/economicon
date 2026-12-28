// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Mercator.Render;

// Where one lit draw reads its per-cell records: the set that shades it, the set it is blended to and how far
// between the two it stands, 0 at the first and 1 at the second. A world recorded in steps draws between two
// of them (goal.md, Done when). Both sets may be absent, which is a mesh carrying no cell numbers.
[StructLayout(LayoutKind.Auto)]
internal readonly record struct CellSets(CellRecords? Cells, CellRecords? BlendedWith, float Blend);
