// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// What one of a frame's ordered items is, so the pass that draws them in key order knows which stream and
/// which pipeline each belongs to. A frame holds one stream per kind, each dense, so the kinds may alternate
/// at every item without leaving a gap in any of them.
/// </summary>
internal enum DrawnKind : byte
{
    Sprite,
    Mesh,
    Line,
}
