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
/// <param name="Pending">How many glyphs something has asked for and nothing has rasterized yet.</param>
/// <param name="Evicted">How many cached glyphs the atlas has thrown out to make room.</param>
/// <param name="Refills">How many times the atlas has been emptied and filled again.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct AtlasStatistics(
    int Pages,
    double FractionUsed,
    int GlyphsCached,
    int RasterizedThisFrame,
    int Pending,
    int Evicted,
    int Refills);
