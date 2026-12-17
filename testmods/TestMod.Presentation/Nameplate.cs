// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.UI;

namespace TestMod.Presentation;

/// <summary>
/// The stand-in for a presentation mod's text (design principle 3): the nameplate a widget workshop screws
/// to its door, painted with whatever it is called. It registers its font under its own ID and reaches the
/// fonts, the layout and the drawing through the engine's public API alone, so text the engine's own code
/// can draw but a mod cannot does not exist.
/// </summary>
public sealed class Nameplate : IDisposable
{
    /// <summary>How wide the plate is, in pixels.</summary>
    public const int Width = 96;

    /// <summary>How tall the plate is, in pixels.</summary>
    public const int Height = 24;

    /// <summary>How far from the plate's left top edge the text starts, in pixels.</summary>
    public const int Margin = 2;

    // Big enough to read on the plate and small enough that a line of it fits between the margins.
    private const int PixelSize = 12;

    // More glyphs than a name on a plate this size can hold, so a long one is cut off by the layout rather
    // than by the room the mod keeps for it. The buffer is filled every frame and never grows.
    private const int MostGlyphs = 64;

    // One page, big enough for every glyph of one name at this size, so the plate's text is one draw call.
    private const int PageSize = 128;

    // A pixel of nothing around each glyph, so sampling one never reaches its neighbour.
    private const int Padding = 1;

    // The whole page's worth of glyphs in one go, since the plate rasterizes its name once at load and
    // never again: a budget that spread this over frames would only delay the first painted plate.
    private const int PixelBudgetPerFrame = PageSize * PageSize;

    // The biggest font file this mod would ever ship, which the library refuses to read past.
    private const int LargestFontBytes = 1024 * 1024;

    private readonly Renderer _renderer;
    private readonly OffscreenTarget _plate;
    private readonly FontLibrary _fonts;
    private readonly GlyphAtlas _atlas;
    private readonly GlyphSupply _glyphs;
    private readonly TextDrawer _text;
    private readonly int _font;
    private readonly LaidOutGlyph[] _laidOutGlyphs = new LaidOutGlyph[MostGlyphs];

    private LaidOutText _laidOut;

    /// <summary>
    /// Screws the plate to the GPU device <paramref name="app"/> owns and registers <paramref name="file"/>
    /// as the mod's own font. The font is read by <see cref="ReadItsFont"/>, not here.
    /// </summary>
    public Nameplate(App app, JsonLinesLog log, ReadOnlyMemory<byte> file)
    {
        ArgumentNullException.ThrowIfNull(log);

        // The engine numbers a game or mod tunes, passed in rather than read from a constant inside the
        // renderer (goal.md *Moddability*). One frame in flight and room for every glyph of a name: a plate
        // is tiny and painted on demand, so it wants the shortest path to its pixels.
        _renderer = new Renderer(
            app,
            new RendererSettings(FramesInFlight: 1, MostGlyphs, RendererSettings.DefaultUploadBytesPerFrame),
            log);
        _plate = _renderer.CreateOffscreenTarget(Width, Height);

        var logger = log.CreateLogger(FontId.ToString());
        _fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, logger);
        _font = _fonts.Register(FontId, file);
        _atlas = new GlyphAtlas(PageSize, pageCount: 1, Padding);
        _glyphs = new GlyphSupply(_atlas, _fonts, PixelBudgetPerFrame, logger);
        _text = new TextDrawer(_renderer, _glyphs);
    }

    /// <summary>The ID the mod's font is registered under, which is the mod's own namespace.</summary>
    public static NamespacedId FontId => new("testmod:nameplate");

    /// <summary>What the plate is painted over where no glyph is drawn.</summary>
    public static Rgba Background => new(12, 12, 12, 255);

    /// <summary>What the engine's font library says about the mod's font, so its state can be looked at.</summary>
    public RegisteredFont Font => _fonts.Registered(_font);

    /// <summary>What the layout measured the last painted name to be.</summary>
    public LaidOutText LaidOut => _laidOut;

    /// <summary>What the last painted frame's text drawing did, glyph by glyph and page by page.</summary>
    public TextFrameReport Text => _text.Report;

    /// <summary>
    /// Reads the font file registered with the plate. Runs on a thread of the caller's own, as a game's
    /// loading thread would: reading a font file is heavy one-off work the engine refuses on the frame
    /// thread. Answers how many fonts it read.
    /// </summary>
    public int ReadItsFont() => _fonts.Load();

    /// <summary>
    /// Rasterizes the glyphs the painted names have asked for and gives the pages that hold them to the
    /// renderer. Runs on a thread of the caller's own, for the same reason as <see cref="ReadItsFont"/>.
    /// Answers how many glyphs it rasterized.
    /// </summary>
    public int RasterizeAndCarryGlyphs() => _text.SendGlyphsToTheGpu();

    /// <summary>
    /// Paints the plate with one name and reads its pixels back. A glyph whose page has not reached the GPU
    /// yet is left out, which <see cref="Text"/> says, so painting never waits for one.
    /// </summary>
    public FrameReport Paint(ReadOnlySpan<char> name, Rgba ink, Span<byte> pixels)
    {
        _text.StartFrame();
        _renderer.BeginFrame(_plate, Background, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(Width, Height));
        if (_fonts.TryFace(_font, out var face))
        {
            _laidOut = TextLayout.Of(name, face!, PixelSize, Width - (2 * Margin), _laidOutGlyphs);
            _text.Draw(
                RenderPass.Ui,
                _laidOutGlyphs.AsSpan(0, _laidOut.GlyphCount),
                _font,
                PixelSize,
                new Vector2(Margin, Margin),
                ink);
        }

        var report = _renderer.EndFrame();
        _plate.ReadPixels(pixels);
        return report;
    }

    /// <summary>Takes the plate down.</summary>
    public void Dispose()
    {
        _text.Dispose();
        _plate.Dispose();
        _renderer.Dispose();
    }
}
