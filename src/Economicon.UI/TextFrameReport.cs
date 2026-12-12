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
/// How many pages have pixels on their way to the GPU. While a page is here, the glyphs that landed on it
/// last are not drawn yet, so a frame that shows every glyph has none.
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
