// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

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
    /// the frames after it, which is where a frame's budget would have put them anyway. It is the capacity of
    /// the handover rings and of the set of what this frame has asked for, so neither ever grows: growing one
    /// allocates, and the frame thread allocates nothing (work/m4-frame-bench/goal.md, *Loading and refill
    /// remain inside the measured proof*).
    /// </summary>
    private const int AskedPerFrame = 1024;

    private readonly GlyphAtlas _atlas;
    private readonly FontLibrary _fonts;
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
    // Each holds every key it can ever be filled with from the moment it is made - the map as many as the
    // atlas has room for, the asked set AskedPerFrame - and neither is ever filled past them, so no frame
    // ever resizes either. Clearing a set keeps what it was made with, so every frame reuses the same room.
    private readonly Dictionary<GlyphKey, AtlasGlyph> _placed;
    private readonly HashSet<GlyphKey> _askedThisFrame = new(AskedPerFrame);

    private long _asked;
    private long _taken;
    private long _given;
    private long _received;
    private int _frame;
    private int _frameThread;
    private int _refillAsked;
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
    /// <param name="fonts">
    /// The fonts a glyph can belong to. Every font number a frame asks for is one this library gave out, and
    /// the face it rasterizes with is the one the library holds for that number, so no two fonts can ever
    /// share a glyph's place in the atlas.
    /// </param>
    /// <param name="pixelBudgetPerFrame">
    /// How many pixels of coverage, padding counted in, one frame may rasterize. A glyph larger than the
    /// whole budget is rasterized on its own in a frame, so no glyph is ever stuck.
    /// </param>
    /// <param name="logger">Where a refill and a frame whose glyphs cannot fit are recorded.</param>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="atlas"/>, <paramref name="fonts"/> or <paramref name="logger"/> is null.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The budget is not positive.</exception>
    public GlyphSupply(
        GlyphAtlas atlas, FontLibrary fonts, int pixelBudgetPerFrame, JsonLinesLogger logger)
    {
        ArgumentNullException.ThrowIfNull(atlas);
        ArgumentNullException.ThrowIfNull(fonts);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelBudgetPerFrame);

        _atlas = atlas;
        _placed = new Dictionary<GlyphKey, AtlasGlyph>(atlas.GlyphsItHasRoomFor);
        _fonts = fonts;
        _logger = logger;
        _pixelBudgetPerFrame = pixelBudgetPerFrame;
        Publish();
    }

    /// <summary>How many pixels of coverage, padding counted in, one frame may rasterize.</summary>
    public int PixelBudgetPerFrame => _pixelBudgetPerFrame;

    /// <summary>
    /// Asks for the atlas to be emptied and filled again on the rasterizing thread's next pass, as it is
    /// when a glyph has nowhere left to go. A caller asks when what its glyphs were rasterized from has
    /// changed under them - another face behind the same font, another language's text - and when it is
    /// measuring what a refill costs its frames (work/m4-frame-bench/goal.md). Nothing is emptied here: the
    /// frames until that pass draw from the places the atlas still holds, and the ones after it ask again for
    /// the glyphs they draw, as they do after any refill. Asking twice before a pass runs empties it once.
    /// An atlas with nothing in it is left alone, as it is when a glyph does not fit it.
    /// </summary>
    public void RefillOnTheNextPass() => Volatile.Write(ref _refillAsked, 1);

    /// <summary>
    /// The atlas the glyphs are kept on, for whoever sends its pages to the GPU on the rasterizing thread.
    /// </summary>
    internal GlyphAtlas Atlas => _atlas;

    /// <summary>
    /// The thread that opened this supply's first frame, or 0 while none has, so anything else that reads or
    /// asks for glyphs between frames can refuse a thread that is not the one drawing them.
    /// </summary>
    internal int FrameThread => Volatile.Read(ref _frameThread);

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
    /// answered false: it is counted in <see cref="AtlasStatistics.Pending"/> and a later frame draws it. A
    /// glyph of a font that is still loading, or that the rasterizer could not read at all, is counted the
    /// same way and nothing is asked for it. Once a frame has counted as many as it can ask for the rest are
    /// answered false and left to the frames after it, counted nowhere here and in
    /// <see cref="TextFrameReport.GlyphsPending"/> as every other glyph a frame could not draw. Allocates
    /// nothing.
    /// </summary>
    /// <param name="font">The number the glyph's font was registered under.</param>
    /// <param name="pixelSize">The size asked for, which <see cref="GlyphAtlas.PixelSizeFor"/> rounds.</param>
    /// <param name="glyph">The glyph, as <see cref="IFontFace.GlyphFor"/> gave it.</param>
    /// <param name="placed">Where the glyph sits, or the default where the atlas does not hold it yet.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// No font is registered under <paramref name="font"/>, or the size is not one
    /// <see cref="GlyphAtlas.PixelSizeFor"/> accepts.
    /// </exception>
    public bool TryGet(int font, int pixelSize, int glyph, out AtlasGlyph placed)
    {
        var key = new GlyphKey(font, GlyphAtlas.PixelSizeFor(pixelSize), glyph);
        return _placed.TryGetValue(key, out placed) || AskFor(key);
    }

    /// <summary>
    /// The same for a glyph of a run, whose size <see cref="GlyphAtlas.PixelSizeFor"/> has already rounded
    /// once for all of them.
    /// </summary>
    internal bool TryGet(in GlyphKey key, out AtlasGlyph placed) =>
        _placed.TryGetValue(key, out placed) || AskFor(key);

    // Counts a glyph the atlas does not hold yet and asks for it, and answers false for its caller to give.
    private bool AskFor(in GlyphKey key)
    {
        // Asked for first, so a font number nobody registered is refused before anything is counted. A null
        // face is a font still being read or one the rasterizer could not read: the glyph is counted
        // pending, and nothing is asked for, because there is nothing that could rasterize it.
        _fonts.TryFace(key.Font, out var face);

        // Counted and asked for only while this frame has room for another: the set is never filled past
        // what it was made with, so the frame thread never resizes it.
        if (_askedThisFrame.Count < AskedPerFrame && _askedThisFrame.Add(key))
        {
            Volatile.Write(ref _pending, _askedThisFrame.Count);
            if (face is not null)
            {
                Ask(key, face);
            }
        }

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

            // Reading a font file is heavier than rasterizing a glyph, so the library refuses this thread too.
            _fonts.FramesAreDrawnOn(thread);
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
            // Only while the map has room for another glyph, or for one it already holds: a glyph with
            // nothing to draw takes no room on a page, so enough of them - a page's worth of spaces at
            // different sizes - could fill the map past what the atlas has room for, and growing it is the
            // frame-thread allocation this room is here to prevent. A placement left out is asked for again
            // like any the frame thread did not keep up with, and a glyph that cannot be in the map at all
            // is simply not drawn.
            if (_placedAfterRefills[slot] == refills
                && (_placed.Count < _atlas.GlyphsItHasRoomFor || _placed.ContainsKey(_placedKeys[slot])))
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
}
