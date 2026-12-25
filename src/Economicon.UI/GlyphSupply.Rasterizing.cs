// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.UI;

/// <summary>
/// What the rasterizing thread does for a <see cref="GlyphSupply"/>: spend one frame's pixel budget on the
/// glyphs the frame asked for, empty the atlas when it has no room left, and publish what it placed. Nothing
/// here runs on the frame thread.
/// </summary>
public sealed partial class GlyphSupply
{
    private int RasterizeWithinTheBudget()
    {
        var frame = Volatile.Read(ref _frame);
        if (frame != _rasterizingFrame)
        {
            _rasterizingFrame = frame;
            _spent = 0;
            _refilledThisFrame = false;
            _reportedThisFrame = false;
            _atlas.StartFrame();
        }

        // Asked for by the frame thread rather than forced by a glyph with nowhere to go
        // (RefillOnTheNextPass): the atlas is emptied here, before this pass rasterizes anything, so the
        // glyphs this frame asks for come back into an empty atlas instead of being thrown out with it.
        if (Interlocked.Exchange(ref _refillAsked, 0) == 1
            && !_refilledThisFrame
            && _atlas.Statistics.GlyphsCached > 0)
        {
            Refill(frame);
        }

        var placed = 0;
        while (_taken != Volatile.Read(ref _asked))
        {
            var slot = (int)(_taken & (AskedPerFrame - 1));
            var key = _askedKeys[slot];
            var face = _askedFaces[slot]!;
            if (_atlas.TryFind(key.Font, key.PixelSize, key.Glyph, out var found))
            {
                // The frame thread lost the place at a refill, or never took it in: it is told again.
                Give(key, found);
                Take(slot);
                continue;
            }

            var box = face.MetricsOf(key.Glyph, key.PixelSize);
            var cost = CostOf(box);
            if (_spent > 0 && _spent + cost > _pixelBudgetPerFrame)
            {
                break;
            }

            Take(slot);
            RasterizeOne(key, face, cost, frame);
            placed++;
            Publish();
        }

        Publish();
        return placed;
    }

    private void RasterizeOne(in GlyphKey key, IFontFace face, int cost, int frame)
    {
        _spent += cost;
        if (_atlas.TryRasterize(key.Font, key.PixelSize, key.Glyph, face, out var placed))
        {
            Give(key, placed);
            return;
        }

        // An atlas with nothing in it has nothing to make room with, so there is nothing to report but that
        // this glyph does not fit it at all.
        if (!_refilledThisFrame && _atlas.Statistics.GlyphsCached > 0)
        {
            Refill(frame);
            if (_atlas.TryRasterize(key.Font, key.PixelSize, key.Glyph, face, out placed))
            {
                Give(key, placed);
                return;
            }
        }

        // Nothing can be done for this glyph in this frame: an empty atlas had no room for it either, or it
        // has already been emptied once this frame and emptying it again would lose the glyphs just placed.
        // One line a frame, however many of the frame's glyphs are left over.
        if (_reportedThisFrame)
        {
            return;
        }

        _reportedThisFrame = true;
        GlyphsDoNotFit(
            _logger,
            frame,
            Volatile.Read(ref _pending),
            key.Glyph,
            key.PixelSize,
            _atlas.PageCount,
            _atlas.PageSize);
    }

    private void Refill(int frame)
    {
        var lost = _atlas.Statistics.GlyphsCached;
        _atlas.Clear();
        _refilledThisFrame = true;
        AtlasRefilled(_logger, frame, lost);

        // The frame thread drops what it knew about the atlas as soon as it reads the new refill count, and
        // every glyph placed from here on is stamped with it.
        Publish();
    }

    private int CostOf(in GlyphMetrics box) =>
        (box.Width + (2 * _atlas.Padding)) * (box.Height + (2 * _atlas.Padding));

    private void Take(int slot)
    {
        _askedFaces[slot] = null;
        Volatile.Write(ref _taken, _taken + 1);
    }

    private void Give(in GlyphKey key, in AtlasGlyph placed)
    {
        var given = _given;
        if (given - Volatile.Read(ref _received) >= AskedPerFrame)
        {
            // The frame thread has not kept up: it asks again for what it is missing and is told then.
            return;
        }

        var slot = (int)(given & (AskedPerFrame - 1));
        _placedKeys[slot] = key;
        _placedGlyphs[slot] = placed;
        _placedAfterRefills[slot] = Volatile.Read(ref _publishedRefills);
        Volatile.Write(ref _given, given + 1);
    }

    private void Publish()
    {
        var statistics = _atlas.Statistics;
        Volatile.Write(ref _publishedPages, statistics.Pages);
        Volatile.Write(ref _publishedFractionUsed, BitConverter.DoubleToInt64Bits(statistics.FractionUsed));
        Volatile.Write(ref _publishedCached, statistics.GlyphsCached);
        Volatile.Write(ref _publishedRasterized, statistics.RasterizedThisFrame);
        Volatile.Write(ref _publishedEvicted, statistics.Evicted);
        Volatile.Write(ref _publishedRefills, statistics.Refills);
    }

    [LogMessage(LogLevel.Information, "Refilled the glyph atlas at frame {Frame}, {Lost} glyphs thrown out")]
    private static partial void AtlasRefilled(JsonLinesLogger logger, long frame, long lost);

    [LogMessage(
        LogLevel.Error,
        "Frame {Frame} asks for {Asked} glyphs that do not all fit the atlas: glyph {Glyph} at {PixelSize} "
        + "pixels has nowhere to go in {Pages} pages of {PageSize} pixels square")]
    private static partial void GlyphsDoNotFit(
        JsonLinesLogger logger, long frame, long asked, long glyph, long pixelSize, long pages, long pageSize);
}
