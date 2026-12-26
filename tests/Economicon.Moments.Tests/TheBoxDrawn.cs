// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Host;
using Economicon.Render;
using Economicon.UI;
using Economicon.UI.Tests;

namespace Economicon.Moments.Tests;

/// <summary>
/// The note box drawn over a game's frames, the way a game's program draws it: a view of the game's own,
/// which lays nothing out - the report surface does that in the host's interface step - and only writes the
/// box's draw list and draws it in a real font. What a test here looks at is the pixels this put on the
/// window, read back out of the PNG a report wrote.
/// </summary>
internal sealed class TheBoxDrawn : IDisposable
{
    /// <summary>The size the box's text is drawn at, which no test depends on.</summary>
    internal const int PixelSize = 13;

    private const int AtlasPageSize = 1024;
    private const int AtlasPages = 4;
    private const int GlyphPixelsPerPass = 256 * 1024;
    private const int LargestFontBytes = 4 * 1024 * 1024;
    private const int MostQuads = 64;
    private const int MostGlyphRuns = 32;
    private const int MostGlyphs = 512;

    private readonly GlyphSupply _glyphs;
    private readonly int _font;

    private readonly UiDrawList _list = new(
        new DrawQuad[MostQuads], new DrawGlyphRun[MostGlyphRuns], new LaidOutGlyph[MostGlyphs]);

    private TextDrawer? _text;
    private UiDrawer? _drawer;

    /// <summary>
    /// A drawer for the box, reading the real font the repo commits so the box's own glyphs are rasterized
    /// and carried to the GPU as a game's are. <paramref name="log"/> is where the text system's
    /// diagnostics go.
    /// </summary>
    internal TheBoxDrawn(JsonLinesLog log)
    {
        var logger = log.CreateLogger("engine:text");
        var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, logger);
        _font = fonts.Register(TheFont, TestFonts.Syncopate());

        // Read here and not on a thread of its own: the box's widgets lay their text out as they are built,
        // which is before any frame of a test has run.
        _ = fonts.Load();
        this.Face = fonts.TryFace(_font, out var face)
            ? face!
            : throw new InvalidOperationException("The box's font was registered but never read.");
        _glyphs = new GlyphSupply(
            new GlyphAtlas(AtlasPageSize, AtlasPages, padding: 1), fonts, GlyphPixelsPerPass, logger);
    }

    /// <summary>The view the box is drawn in, which is the game's and not the engine's.</summary>
    internal static NamespacedId View => new("thisgame:the-note-box");

    /// <summary>The font the box is measured and drawn in, which the box is built with.</summary>
    internal IFontFace Face { get; }

    /// <summary>
    /// Draws <paramref name="box"/> over whatever the frame already holds. A closed box draws nothing, so
    /// the game's own frames are untouched once it has gone.
    /// </summary>
    internal void Draw(ViewFrame frame, NoteBox box)
    {
        if (!box.IsOpen)
        {
            return;
        }

        _text ??= new TextDrawer(frame.Renderer, _glyphs);
        _drawer ??= new UiDrawer(frame.Renderer, _text);

        // The pass the interface draws into takes its camera from whoever draws into it first, and here that
        // is the box: a game with a scene of its own has already put one over the target's pixels
        // (samples/SampleScene.Run/DevelopmentToolsOverTheScene.cs).
        var (width, height) = frame.SizeInPixels;
        frame.Renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(width, height));
        _text.StartFrame();
        _list.StartFrame(box.Tree.RectangleOf(WidgetTree.Root));
        box.Tree.WriteDrawList(_list);
        _drawer.Draw(_list, UiScale.One, _font);
    }

    /// <summary>
    /// Rasterizes whatever glyphs the last frame asked for and carries the atlas pages to the GPU, answering
    /// how many were rasterized. Heavy one-off work the engine refuses on the thread that draws (design
    /// section 4.2), so it runs on a thread of its own between frames, as a game runs it on its loading
    /// thread.
    /// </summary>
    internal int SendGlyphsToTheGpu()
    {
        if (_text is not { } text)
        {
            return 0;
        }

        var sent = 0;
        new ThreadOfItsOwn(() => sent = text.SendGlyphsToTheGpu()).Join();
        return sent;
    }

    /// <summary>
    /// How many atlas pages still have rows on their way to the GPU. The drawer refuses to be given up while
    /// any has, so this is what a teardown waits on and not how many glyphs were rasterized: the last glyph
    /// of a box is rasterized frames before the page carrying it has landed (<c>TextDrawer.Dispose</c>).
    /// </summary>
    internal int PagesWaitingForTheGpu => _text?.Report.PagesWaitingForTheGpu ?? 0;

    public void Dispose() => _text?.Dispose();

    private static NamespacedId TheFont => new("thisgame:the-note-boxs-font");
}
