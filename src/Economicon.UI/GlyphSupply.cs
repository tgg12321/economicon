// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;

namespace Economicon.UI;

/// <summary>
/// The glyphs a frame can draw, and the bounded intake that keeps them coming. The frame thread takes the
/// glyphs the atlas already holds and asks for the ones it does not; a thread of the caller's rasterizes what
/// one frame's budget allows, which is why a glyph nobody has rasterized yet costs the frame nothing but a
/// skipped glyph (design section 4.2: heavy one-off work never runs inside a frame).
/// </summary>
/// <remarks>
/// The atlas handed in is the supply's to rasterize onto: nothing else may call
/// <see cref="GlyphAtlas.TryRasterize"/> or <see cref="GlyphAtlas.Clear"/> on it again, and a page may be
/// written out (<see cref="GlyphAtlas.WritePage"/>) or its statistics read only while no
/// <see cref="Rasterize"/> call is running. Reading its own <see cref="Statistics"/> is for the frame thread
/// and needs no such care.
/// <para>
/// A face that throws leaves its exception on the thread that called <see cref="Rasterize"/>, never on the
/// frame thread, and the glyph it threw on is dropped so one bad glyph cannot hold up the ones behind it.
/// </para>
/// </remarks>
public sealed partial class GlyphSupply
{
    /// <summary>
    /// How many glyphs one frame can ask for. A frame that needs more new glyphs than this sees the rest in
    /// the frames after it, which is where a frame's budget would have put them anyway.
    /// </summary>
    private const int AskedPerFrame = 1024;

    private readonly GlyphAtlas _atlas;
    private readonly JsonLinesLogger _logger;
    private readonly int _pixelBudgetPerFrame;

    // What the frame thread has asked for and the rasterizing thread has not taken yet, and what the
    // rasterizing thread has placed and the frame thread has not taken yet. One thread writes each ring and
    // one reads it, so the handover needs no lock and the frame thread never waits for the rasterizing.
    private readonly GlyphKey[] _askedKeys = new GlyphKey[AskedPerFrame];
    private readonly IFontFace?[] _askedFaces = new IFontFace[AskedPerFrame];
    private readonly GlyphKey[] _placedKeys = new GlyphKey[AskedPerFrame];
    private readonly AtlasGlyph[] _placedGlyphs = new AtlasGlyph[AskedPerFrame];
    private readonly int[] _placedAfterRefills = new int[AskedPerFrame];

    // The frame thread's own: where every glyph it can draw sits, and which ones this frame has asked for.
    private readonly Dictionary<GlyphKey, AtlasGlyph> _placed = [];
    private readonly HashSet<GlyphKey> _askedThisFrame = [];

    private long _asked;
    private long _taken;
    private long _given;
    private long _received;
    private int _frame;
    private int _frameThread;
    private int _seenRefills;
    private int _pending;

    // The rasterizing thread's own.
    private int _rasterizingFrame = -1;
    private int _spent;
    private bool _refilledThisFrame;
    private bool _reportedThisFrame;
    private int _rasterizing;

    // What the rasterizing thread lets the frame thread read: a count is published as the glyph it counts is
    // placed, so a snapshot taken while the rasterizing works can be a glyph behind on one of them.
    private int _publishedPages;
    private long _publishedFractionUsed;
    private int _publishedCached;
    private int _publishedRasterized;
    private int _publishedEvicted;
    private int _publishedRefills;

    /// <summary>Takes over an atlas and the budget one frame's rasterizing may spend on it.</summary>
    /// <param name="atlas">The atlas to keep filled, which becomes the supply's.</param>
    /// <param name="pixelBudgetPerFrame">
    /// How many pixels of coverage, padding counted in, one frame may rasterize. A glyph larger than the
    /// whole budget is rasterized on its own in a frame, so no glyph is ever stuck.
    /// </param>
    /// <param name="logger">Where a refill and a frame whose glyphs cannot fit are recorded.</param>
    /// <exception cref="ArgumentNullException"><paramref name="atlas"/> or <paramref name="logger"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The budget is not positive.</exception>
    public GlyphSupply(GlyphAtlas atlas, int pixelBudgetPerFrame, JsonLinesLogger logger)
    {
        ArgumentNullException.ThrowIfNull(atlas);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelBudgetPerFrame);

        _atlas = atlas;
        _logger = logger;
        _pixelBudgetPerFrame = pixelBudgetPerFrame;
        Publish();
    }

    /// <summary>How many pixels of coverage, padding counted in, one frame may rasterize.</summary>
    public int PixelBudgetPerFrame => _pixelBudgetPerFrame;

    /// <summary>
    /// What the atlas can say about itself, for the frame thread. Reading it allocates nothing.
    /// </summary>
    public AtlasStatistics Statistics => new(
        Volatile.Read(ref _publishedPages),
        BitConverter.Int64BitsToDouble(Volatile.Read(ref _publishedFractionUsed)),
        Volatile.Read(ref _publishedCached),
        Volatile.Read(ref _publishedRasterized),
        Volatile.Read(ref _pending),
        Volatile.Read(ref _publishedEvicted),
        Volatile.Read(ref _publishedRefills));

    /// <summary>
    /// Opens a frame on the frame thread: it takes in the glyphs the rasterizing has placed since the last
    /// one and starts this frame's count of glyphs asked for. The first call claims the calling thread as the
    /// frame thread, the one <see cref="Rasterize"/> refuses to run on.
    /// </summary>
    /// <exception cref="InvalidOperationException">Another thread has already started a frame.</exception>
    public void StartFrame()
    {
        ClaimTheFrameThread();
        _askedThisFrame.Clear();
        Volatile.Write(ref _pending, 0);

        // A refill empties the atlas, so every place the frame thread knew is gone with it, and the glyphs
        // placed before it are not where they were. The frame asks again for the ones it draws.
        var refills = Volatile.Read(ref _publishedRefills);
        if (refills != _seenRefills)
        {
            _placed.Clear();
            _seenRefills = refills;
        }

        TakePlacedGlyphs(refills);
        Volatile.Write(ref _frame, _frame + 1);
    }

    /// <summary>
    /// Where a glyph sits, for the frame thread. A glyph the atlas does not hold yet is asked for and
    /// answered false: it is counted in <see cref="AtlasStatistics.Pending"/> and a later frame draws it.
    /// Allocates nothing.
    /// </summary>
    /// <param name="font">Which font the glyph belongs to; the caller's own numbering.</param>
    /// <param name="pixelSize">The size asked for, which <see cref="GlyphAtlas.PixelSizeFor"/> rounds.</param>
    /// <param name="glyph">The glyph, as <see cref="IFontFace.GlyphFor"/> gave it.</param>
    /// <param name="face">The face of <paramref name="font"/>, which rasterizes the glyph.</param>
    /// <param name="placed">Where the glyph sits, or the default where the atlas does not hold it yet.</param>
    /// <exception cref="ArgumentNullException"><paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The size is not one <see cref="GlyphAtlas.PixelSizeFor"/> accepts.
    /// </exception>
    public bool TryGet(int font, int pixelSize, int glyph, IFontFace face, out AtlasGlyph placed)
    {
        ArgumentNullException.ThrowIfNull(face);

        var key = new GlyphKey(font, GlyphAtlas.PixelSizeFor(pixelSize), glyph);
        if (_placed.TryGetValue(key, out placed))
        {
            return true;
        }

        if (_askedThisFrame.Add(key))
        {
            Volatile.Write(ref _pending, _askedThisFrame.Count);
            Ask(key, face);
        }

        placed = default;
        return false;
    }

    /// <summary>
    /// Rasterizes what is left of this frame's budget, on the thread that calls it, and answers how many
    /// glyphs it placed. The glyphs a frame asked for that the budget does not reach wait for the frames
    /// after it. Call it again in the same frame to spend what the first call left.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The frame thread called it, or another thread is rasterizing for this atlas already.
    /// </exception>
    public int Rasterize()
    {
        if (Volatile.Read(ref _frameThread) == Environment.CurrentManagedThreadId)
        {
            throw new InvalidOperationException(
                "Rasterizing a glyph is heavy one-off work and never runs on the frame thread "
                + "(design section 4.2). Call it from a thread of its own.");
        }

        if (Interlocked.Exchange(ref _rasterizing, 1) != 0)
        {
            throw new InvalidOperationException("One thread at a time rasterizes for an atlas.");
        }

        try
        {
            return RasterizeWithinTheBudget();
        }
        finally
        {
            Volatile.Write(ref _rasterizing, 0);
        }
    }

    private void ClaimTheFrameThread()
    {
        var thread = Environment.CurrentManagedThreadId;
        var claimed = Volatile.Read(ref _frameThread);
        if (claimed == 0)
        {
            Volatile.Write(ref _frameThread, thread);
        }
        else if (claimed != thread)
        {
            throw new InvalidOperationException(
                FormattableString.Invariant(
                    $"Thread {claimed} started this atlas's frames, so thread {thread} may not: one thread draws the frames."));
        }
    }

    private void TakePlacedGlyphs(int refills)
    {
        var given = Volatile.Read(ref _given);
        while (_received != given)
        {
            var slot = (int)(_received & (AskedPerFrame - 1));

            // A glyph placed before a refill the frame thread has already seen is not where it was, and one
            // placed after a refill it has not seen yet belongs to an atlas it knows nothing about. Either
            // way the frame asks again and the rasterizing answers from the cache.
            if (_placedAfterRefills[slot] == refills)
            {
                _placed[_placedKeys[slot]] = _placedGlyphs[slot];
            }

            _received++;
        }

        Volatile.Write(ref _received, _received);
    }

    private void Ask(in GlyphKey key, IFontFace face)
    {
        var asked = _asked;
        if (asked - Volatile.Read(ref _taken) >= AskedPerFrame)
        {
            return;
        }

        var slot = (int)(asked & (AskedPerFrame - 1));
        _askedKeys[slot] = key;
        _askedFaces[slot] = face;
        Volatile.Write(ref _asked, asked + 1);
    }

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
