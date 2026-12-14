// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Json;
using Economicon.Core;
using Economicon.Platform;
using Economicon.Render;
using Economicon.UI;
using Microsoft.Extensions.Logging;

namespace Economicon.Cli;

/// <summary>
/// The <c>text-load</c> scenario: a tick that draws one frame of a screen of readouts - 20,000 glyphs, 2,000
/// of them the digits of 500 counts that change every frame - into a 2,560 by 1,440 offscreen target. It
/// reaches the GPU only through <see cref="IRenderer"/> and the glyphs only through
/// <see cref="TextDrawer"/>, as a presentation mod does. Public so the tests and the suite can run it, as
/// <see cref="SpritesLoad"/> is.
/// </summary>
/// <remarks>
/// The scene's shape is the one goal.md's budget was measured at (work/m4-text/progress.md, T6). Every buffer
/// is made at setup and the atlas is filled before the first measured frame, so a tick writes the counts,
/// lays the text out, draws it and waits for the GPU. Reading a font and rasterizing glyphs run on
/// <see cref="TextWorkThread"/>, which a frame wakes and never waits for (design section 4.2).
/// <see cref="Refilling"/> is the same scene over an atlas page too small to hold its glyphs, so the page is
/// thrown out and filled again while frames draw, and its second font arrives part way through the run.
/// </remarks>
public sealed class TextLoad : IDisposable
{
    /// <summary>The glyphs on screen every frame (goal.md, <c>Performance</c>).</summary>
    public const int Glyphs = 20_000;

    /// <summary>The glyphs that are a different glyph every frame: the digits of the counts.</summary>
    public const int ChangingGlyphs = 2_000;

    /// <summary>How wide the scenario's own offscreen target is, in pixels.</summary>
    public const int SceneWidth = 2_560;

    /// <summary>How tall the scenario's own offscreen target is, in pixels.</summary>
    public const int SceneHeight = 1_440;

    /// <summary>The body text's size in pixels: at 16, 20,000 glyphs is a 2560 by 1440 screen nearly full.</summary>
    public const int BodySize = 16;

    /// <summary>The headings' size in pixels.</summary>
    public const int HeadingSize = 24;

    // Rows of a label and a count in the body font, and section headings in the heading font:
    // Rows * (LabelGlyphs + DigitGlyphs) + Headings * HeadingGlyphs is Glyphs, and Rows * DigitGlyphs is
    // ChangingGlyphs.
    private const int Rows = 500;
    private const int Headings = 25;
    private const int Runs = Headings + Rows;
    private const int DigitGlyphs = 4;
    private const int LabelGlyphs = 34;
    private const int HeadingGlyphs = 40;

    // The width a run wraps at, and the letters a word is grouped into: a row fits on one line of the body
    // font and a heading takes two, so a frame walks both the plain path and the one that moves a word down.
    private const int WrapWidth = 420;
    private const int LettersAWord = 8;

    // The characters of one run: its letters, a space after every whole word but the last, and for a row a
    // space and the digits of its count.
    private const int LabelChars = LabelGlyphs + ((LabelGlyphs - 1) / LettersAWord) + 1;
    private const int RowChars = LabelChars + DigitGlyphs;
    private const int HeadingChars = HeadingGlyphs + ((HeadingGlyphs - 1) / LettersAWord);

    // The engine's own per-frame rasterizing budget (work/m4-text/progress.md, T5). A 512 page holds every
    // glyph the scene uses - the alphabet in both cases and ten digits, at each of two sizes - and a 128 page
    // cannot, so the refilling run throws its page out and fills it again over and over.
    private const int PixelBudgetPerFrame = 65_536;
    private const int CachedPageSize = 512;
    private const int RefillingPageSize = 128;
    private const int Padding = 1;

    private const int BodyFont = 0;
    private const int HeadingFont = 1;

    // Frames the setup may take to fill the atlas, and the largest font file the library will read. A real
    // font file is tens of kilobytes; the limit is there so a file that is not one is refused.
    private const int MostFramesFillingTheAtlas = 64;
    private const int LargestFontBytes = 4 * 1024 * 1024;

    // Both cases, so the atlas holds the letters a label is written in whichever case they fall in.
    private const string Alphabet = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";

    private static readonly NamespacedId BodyFontId = new("benchpack:body");
    private static readonly NamespacedId HeadingFontId = new("benchpack:heading");
    private static readonly Rgba ClearColour = new(16, 24, 40, 255);

    // Opaque white: the glyphs carry their own coverage, so premultiplied alpha leaves the tint as it is.
    private static readonly Rgba TextColour = new(255, 255, 255, 255);

    private readonly TextScene _scene;
    private readonly TextWorkThread _work;
    private readonly ReadOnlyMemory<byte> _fontFile = ReadTheFontFile();

    // One flat buffer for the rows and one for the headings, each run a fixed-length span in it; only a row's
    // last DigitGlyphs characters are written again, by the frame that changes its count. One run's glyphs
    // are laid out into a buffer every run reuses: the longest run is a heading, and a buffer as long as the
    // text is always enough (TextLayout.Of).
    private readonly char[] _rowText;
    private readonly char[] _headingText;
    private readonly LaidOutGlyph[] _glyphs = new LaidOutGlyph[Math.Max(RowChars, HeadingChars)];

    private readonly int _width;
    private readonly int _height;
    private readonly bool _refilling;
    private readonly int _secondFontAtFrame;

    // Where the runs go: as many columns of runs as the target is wrapping widths wide, so every glyph of the
    // scene's own target is on it rather than piled past its bottom edge.
    private readonly int _runsAColumn;
    private readonly int _rowStep;
    private readonly int _columns;

    private FrameReport? _lastFrame;
    private TextFrameReport _lastText;
    private int _frame;
    private int _fontsRead;
    private bool _cached;

    private TextLoad(int width, int height, bool refilling, int secondFontAtFrame)
    {
        ThrowIfTheSceneCannotBeDrawn(width, height);
        _width = width;
        _height = height;
        _refilling = refilling;
        _secondFontAtFrame = secondFontAtFrame;
        _columns = Math.Max(1, width / WrapWidth);
        _runsAColumn = (Runs + _columns - 1) / _columns;
        _rowStep = Math.Max(1, height / _runsAColumn);
        _rowText = TextOf(Rows, RowChars, LabelGlyphs);
        _headingText = TextOf(Headings, HeadingChars, HeadingGlyphs);
        _scene = BuildTheScene(width, height, refilling, _fontFile);
        _work = new TextWorkThread(RunOnePass);
    }

    /// <summary>
    /// The scene over an atlas page that holds every glyph it draws, on the GPU device of an
    /// <see cref="App"/> of its own. The atlas is filled on the first tick, so every tick after it draws the
    /// whole scene from cached glyphs.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A target that cannot be drawn into.</exception>
    /// <exception cref="PlatformException">SDL could not start, or could not draw this scene.</exception>
    public static TextLoad Cached(int width, int height) =>
        new(width, height, refilling: false, secondFontAtFrame: 0);

    /// <summary>
    /// The same scene over an atlas page too small to hold its glyphs, so the page is thrown out and filled
    /// again while the frames draw, and whose second font is read at frame
    /// <paramref name="secondFontAtFrame"/>. The caller names that frame because the font load has to land
    /// in a frame its own run measures, and only the caller knows which frames those are.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A target that cannot be drawn into.</exception>
    /// <exception cref="PlatformException">SDL could not start, or could not draw this scene.</exception>
    public static TextLoad Refilling(int width, int height, int secondFontAtFrame) =>
        new(width, height, refilling: true, secondFontAtFrame);

    /// <summary>SDL's name for the GPU backend the scene drew on, for the pass's report.</summary>
    public string? GpuBackend => _scene.App.GpuBackend;

    /// <summary>The GPU the scene drew on, for the pass's report.</summary>
    public string? GpuDevice => _scene.App.GpuDevice;

    /// <summary>
    /// The ticks this load has run, which is one frame each; none until the first tick. The frames that fill
    /// a cached run's atlas before it starts are setup, not ticks, so they are not counted here.
    /// </summary>
    public long FramesRun { get; private set; }

    /// <summary>
    /// The glyphs the ticks so far reported drawn, which is <see cref="Glyphs"/> a tick once they are all
    /// cached. A frame that skipped a glyph whose page had not reached the GPU leaves it short, so the sum
    /// says the measured frames really drew the load.
    /// </summary>
    public long GlyphsDrawn { get; private set; }

    /// <summary>The fonts the work thread has read, which is two once the scene's second font is in.</summary>
    public int FontsRead => Volatile.Read(ref _fontsRead);

    /// <summary>
    /// What the work thread's last pass threw, or nothing. Glyphs are rasterized and fonts read there, so
    /// without this a run whose glyphs never arrived would report that they had.
    /// </summary>
    public Exception? Failure => _work.Failure;

    /// <summary>
    /// The reports of the last frame as one JSON object - the renderer's under <c>frame</c> and the text
    /// stack's under <c>text</c> - or the JSON <c>null</c> before the first frame. The JSON is built here and
    /// nowhere else, so a measured frame never pays for it.
    /// </summary>
    public string LastFrameJson
    {
        get
        {
            if (_lastFrame is not { } frame)
            {
                return "null";
            }

            using var text = new MemoryStream();
            TextFrameReportJson.Write(_lastText, text);
            using var both = new MemoryStream();
            using (var writer = new Utf8JsonWriter(both))
            {
                writer.WriteStartObject();
                writer.WritePropertyName("frame");
                writer.WriteRawValue(frame.ToJson());
                writer.WritePropertyName("text");
                writer.WriteRawValue(text.ToArray());
                writer.WriteEndObject();
            }

            return Encoding.UTF8.GetString(both.ToArray());
        }
    }

    /// <summary>
    /// Waits until the pass the last tick asked for has run. The cached run's setup waits like this to fill
    /// its atlas before a frame is measured; a caller that drives the refilling run frame by frame waits so
    /// that what each frame reports about the atlas is settled. A measured frame never waits (section 4.2).
    /// </summary>
    public void WaitForTheGlyphWork() => _work.WaitForThePassAskedFor();

    /// <summary>
    /// The bytes the threads a frame hands work to have allocated: the renderer's upload thread, which
    /// carries atlas pages to the GPU, and the thread glyphs are rasterized and fonts are read on. A
    /// measurement of a frame counts both beside the frame thread's own, because no thread can read
    /// another's count and work pushed off the frame is still work the scene does.
    /// </summary>
    public long BytesTheOtherThreadsAllocated =>
        _scene.Renderer.BytesTheUploadThreadAllocated + _work.BytesAllocated;

    /// <summary>
    /// The count row <paramref name="row"/> shows in frame <paramref name="frame"/>: four digits, every one
    /// of them a different digit from the frame before, so each of the 500 rows changes all four of its
    /// glyphs every frame.
    /// </summary>
    public static int CountFor(int frame, int row)
    {
        // The leading digit walks 1 to 9, so the count is four digits wide in every frame.
        var thousands = 1 + (((frame + row) % 9) + 9) % 9;
        return (1000 * thousands)
            + (100 * Digit(frame + (3 * row) + 1))
            + (10 * Digit(frame + (5 * row) + 2))
            + Digit(frame + (7 * row) + 3);
    }

    /// <summary>
    /// Writes every row's count again, lays the whole screen out, draws it and waits for the GPU to finish
    /// the frame. The first tick of the cached scene also fills the atlas, which the scenario's warm-up
    /// frames absorb; every tick after it allocates nothing.
    /// </summary>
    /// <exception cref="PlatformException">SDL would not draw the frame.</exception>
    /// <exception cref="InvalidOperationException">
    /// The scene's glyphs never all reached the atlas, or a pass of the thread they are rasterized on failed.
    /// </exception>
    public void RunTick()
    {
        if (!_refilling && !_cached)
        {
            FillTheAtlas();
        }

        // A pass fails on the thread glyphs are rasterized on, where nothing above it would see the failure:
        // without this a run whose glyphs stopped reaching the GPU would draw fewer and fewer of them and
        // still report a frame time inside its budget.
        if (_work.Failure is { } failure)
        {
            throw new InvalidOperationException(
                "The text scene could not read its font or rasterize its glyphs.", failure);
        }

        DrawOneFrame(_frame);
        FramesRun++;
        GlyphsDrawn += _lastText.GlyphsDrawn;
        Volatile.Write(ref _frame, _frame + 1);
        _work.Wake();
    }

    /// <summary>
    /// Releases the scene's GPU objects and shuts SDL down, so a second pass of the scenario may start its
    /// own <see cref="App"/>: only one may exist in a process at a time.
    /// </summary>
    public void Dispose()
    {
        // The work thread writes to the atlas pages' textures, so it stops before anything it writes to goes.
        _work.Dispose();
        for (var frame = 0;
            frame < MostFramesFillingTheAtlas && _scene.Drawer.Report.PagesWaitingForTheGpu > 0;
            frame++)
        {
            _scene.Renderer.BeginFrame(_scene.Target, ClearColour, clears: 1);
            _scene.Renderer.EndFrame();
        }

        Release(_scene.App, _scene.Log, _scene.Renderer, _scene.Target, _scene.Drawer);
    }

    // Everything the scene draws with, made together and released together.
    private readonly record struct TextScene(
        App App,
        JsonLinesLog Log,
        Renderer Renderer,
        OffscreenTarget Target,
        FontLibrary Fonts,
        TextDrawer Drawer);

    // SDL is process-wide and a half-built scene would hold it for good, so whatever was made before a
    // failure is released here rather than waiting for a caller that has no object to dispose.
    private static TextScene BuildTheScene(
        int width, int height, bool refilling, ReadOnlyMemory<byte> fontFile)
    {
        var app = new App();
        JsonLinesLog? log = null;
        Renderer? renderer = null;
        OffscreenTarget? target = null;
        TextDrawer? drawer = null;
        try
        {
            log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            var logger = log.CreateLogger("text-load");
            renderer = new Renderer(app, new RendererSettings(
                RendererSettings.DefaultFramesInFlight,
                Glyphs,
                RendererSettings.DefaultUploadBytesPerFrame), log);
            target = renderer.CreateOffscreenTarget(width, height);

            var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, logger);
            fonts.Register(BodyFontId, fontFile);

            // The refilling run registers its heading font while frames draw; the cached run has both from
            // the start, so its first measured frame draws every glyph of the scene.
            if (!refilling)
            {
                fonts.Register(HeadingFontId, fontFile);
            }

            var pageSize = refilling ? RefillingPageSize : CachedPageSize;
            var supply = new GlyphSupply(
                new GlyphAtlas(pageSize, pageCount: 1, Padding), fonts, PixelBudgetPerFrame, logger);
            drawer = new TextDrawer(renderer, supply);
            return new TextScene(app, log, renderer, target, fonts, drawer);
        }
        catch
        {
            Release(app, log, renderer, target, drawer);
            throw;
        }
    }

    // In the reverse of the order they were made, and tolerant of what a half-built scene left unmade: the
    // pages and the target belong to the renderer's device, which belongs to the App.
    private static void Release(
        App app, JsonLinesLog? log, Renderer? renderer, OffscreenTarget? target, TextDrawer? drawer)
    {
        drawer?.Dispose();
        target?.Dispose();
        renderer?.Dispose();
        log?.Dispose();
        app.Dispose();
    }

    private static int Digit(int of) => ((of % 10) + 10) % 10;

    // The work thread's pass: the font the refilling run adds part way through, whatever the library has not
    // read yet, then the glyphs this frame asked for and the atlas rows they filled.
    private void RunOnePass()
    {
        if (_refilling
            && Volatile.Read(ref _frame) >= _secondFontAtFrame
            && _scene.Fonts.Count <= HeadingFont)
        {
            _scene.Fonts.Register(HeadingFontId, _fontFile);
        }

        Volatile.Write(ref _fontsRead, _fontsRead + _scene.Fonts.Load());
        _scene.Drawer.SendGlyphsToTheGpu();
    }

    // Frames and passes in turn until the atlas holds every glyph the scene draws and its pages are on the
    // GPU, so the first measured frame is one whose glyphs are all cached. The frames here are drawn and
    // thrown away; the scenario's warm-up absorbs them.
    private void FillTheAtlas()
    {
        for (var attempt = 0; attempt < MostFramesFillingTheAtlas; attempt++)
        {
            DrawOneFrame(frame: 0);
            if (_lastText.GlyphsDrawn == Glyphs && _lastText.PagesWaitingForTheGpu == 0)
            {
                _cached = true;
                return;
            }

            _work.Wake();
            _work.WaitForThePassAskedFor();
            if (_work.Failure is { } failure)
            {
                throw new InvalidOperationException(
                    "The text scene could not read its font or rasterize its glyphs.", failure);
            }
        }

        throw new InvalidOperationException(
            FormattableString.Invariant(
                $"The text scene's glyphs never all reached its atlas: {_lastText.GlyphsDrawn} of {Glyphs} drawn after {MostFramesFillingTheAtlas} frames."));
    }

    private void DrawOneFrame(int frame)
    {
        _scene.Drawer.StartFrame();
        _scene.Renderer.BeginFrame(_scene.Target, ClearColour, clears: 1);
        _scene.Renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(_width, _height));
        DrawTheHeadings();
        DrawTheRows(frame);
        _lastFrame = _scene.Renderer.EndFrame();
        _lastText = _scene.Drawer.Report;
    }

    private void DrawTheHeadings()
    {
        for (var heading = 0; heading < Headings; heading++)
        {
            Draw(
                _headingText.AsSpan(heading * HeadingChars, HeadingChars),
                HeadingFont,
                HeadingSize,
                heading);
        }
    }

    private void DrawTheRows(int frame)
    {
        for (var row = 0; row < Rows; row++)
        {
            var text = _rowText.AsSpan(row * RowChars, RowChars);
            if (!CountFor(frame, row).TryFormat(
                    text[LabelChars..], out var digits, provider: CultureInfo.InvariantCulture)
                || digits != DigitGlyphs)
            {
                throw new InvalidOperationException(
                    FormattableString.Invariant(
                        $"Row {row}'s count in frame {frame} is not {DigitGlyphs} digits wide."));
            }

            Draw(text, BodyFont, BodySize, Headings + row);
        }
    }

    // One run of the screen. A font the library has not been told about yet would be refused by name, so the
    // refilling run's headings draw nothing until its second font is registered.
    private void Draw(ReadOnlySpan<char> text, int font, int pixelSize, int run)
    {
        if (font >= _scene.Fonts.Count || !_scene.Fonts.TryFace(font, out var face))
        {
            return;
        }

        var laidOut = TextLayout.Of(text, face, pixelSize, WrapWidth, _glyphs);
        _scene.Drawer.Draw(RenderPass.Ui, _glyphs.AsSpan(0, laidOut.GlyphCount), font, pixelSize, OriginOf(run), TextColour);
    }

    private Vector2 OriginOf(int run)
    {
        var column = run / _runsAColumn;
        var within = run % _runsAColumn;
        return new Vector2(column * WrapWidth, (within + 1) * _rowStep);
    }

    private static void ThrowIfTheSceneCannotBeDrawn(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
    }

    // The font the scene draws in: a real TrueType file, because a stand-in whose glyphs are boxes rasterizes
    // in a fraction of the time and would understate the budget (progress.md, T10).
    private static byte[] ReadTheFontFile() =>
        File.ReadAllBytes(
            Path.Combine(AppContext.BaseDirectory, "fonts", "syncopate", "Syncopate-Regular.ttf"));

    // One run of text per row or heading, in one buffer: letters in words, then a space and room for the
    // digits where a row has a count. The letters differ from run to run, so the atlas ends up holding the
    // whole alphabet in both cases rather than one word's worth.
    private static char[] TextOf(int runs, int chars, int letters)
    {
        var text = new char[runs * chars];
        Array.Fill(text, ' ');
        for (var run = 0; run < runs; run++)
        {
            var at = run * chars;
            for (var letter = 0; letter < letters; letter++)
            {
                if (letter > 0 && letter % LettersAWord == 0)
                {
                    at++;
                }

                text[at++] = Alphabet[((run * 31) + (letter * 7)) % Alphabet.Length];
            }
        }

        return text;
    }
}
