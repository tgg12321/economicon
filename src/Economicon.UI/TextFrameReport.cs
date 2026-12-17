// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// What one frame's text drawing did, so an agent can see why text on screen is not what it expected
/// without a window.
/// </summary>
/// <param name="GlyphsDrawn">How many glyphs the frame handed the renderer as sprites.</param>
/// <param name="GlyphsPending">
/// How many glyphs the frame asked to draw and could not: the atlas does not hold them yet, or the page they
/// are on has not reached the GPU yet. A later frame draws them.
/// </param>
/// <param name="PagesWaitingForTheGpu">
/// How many pages are not settled on the GPU: pixels of theirs are on their way, or the page was cleared to
/// make room and has not reached the GPU whole again. Nothing is drawn from a cleared page until it has,
/// while a glyph added to a settled page draws straight away, so a frame of settled text has none here.
/// </param>
/// <param name="Atlas">What the atlas behind the text can say about itself.</param>
/// <param name="AtlasPages">
/// The files the atlas's pages have been written to, in page order, the paths
/// <see cref="TextDrawer.WritePages"/> last answered with. Empty until a caller asks for the pictures.
/// </param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct TextFrameReport(
    int GlyphsDrawn,
    int GlyphsPending,
    int PagesWaitingForTheGpu,
    AtlasStatistics Atlas,
    ReadOnlyMemory<string> AtlasPages);
