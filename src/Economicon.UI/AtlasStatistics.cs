// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace Economicon.UI;

/// <summary>
/// What a glyph atlas can say about itself, for a report an agent reads rather than a window someone looks
/// at (design doc, principle 7).
/// </summary>
/// <param name="Pages">How many pages hold at least one glyph.</param>
/// <param name="FractionUsed">
/// The part of those pages the glyphs and their padding take, from 0 to 1. It counts only the pages in use,
/// so it says how full the atlas is now and not how much room a page the atlas has never opened still has.
/// </param>
/// <param name="GlyphsCached">How many glyphs the atlas holds.</param>
/// <param name="RasterizedThisFrame">
/// How many glyphs were rasterized since <see cref="GlyphAtlas.StartFrame"/> was last called.
/// </param>
/// <param name="Pending">
/// How many of the glyphs this frame asked for the atlas did not hold, each counted once however many times
/// the frame asked for it, and at most as many as one frame can ask for: past that a frame leaves them to the
/// frames after it and counts them nowhere here, while
/// <see cref="TextFrameReport.GlyphsPending"/> still counts every glyph it could not draw. An atlas counts
/// none of its own: <see cref="GlyphSupply"/> is what a frame asks.
/// </param>
/// <param name="Evicted">
/// How many cached glyphs the atlas has thrown out to make room. A refill throws out every one of them, and
/// the frames after it ask again for the ones they still draw.
/// </param>
/// <param name="Refills">How many times the atlas has been emptied to be filled again.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct AtlasStatistics(
    int Pages,
    double FractionUsed,
    int GlyphsCached,
    int RasterizedThisFrame,
    int Pending,
    int Evicted,
    int Refills);
