// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using Mercator.Render;
using Mercator.UI;

namespace Mercator.Cli;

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
/// <see cref="SceneWorkThread"/>, which a frame wakes and never waits for (design section 4.2).
/// <see cref="Refilling"/> is the same scene over an atlas page too small to hold its glyphs, so the page is
/// thrown out and filled again while frames draw, and its second font arrives part way through the run; it
/// fills what that page holds before its first frame too, so the frame a pass measures first draws from an
/// atlas and not from an empty one.
/// </remarks>
public sealed partial class TextLoad : IDisposable
{
    /// <summary>The glyphs on screen every frame (goal.md, <c>Performance</c>).</summary>
    public const int Glyphs = TextScreen.Glyphs;

    /// <summary>The glyphs that are a different glyph every frame: the digits of the counts.</summary>
    public const int ChangingGlyphs = TextScreen.ChangingGlyphs;

    /// <summary>How wide the scenario's own offscreen target is, in pixels.</summary>
    public const int SceneWidth = 2_560;

    /// <summary>How tall the scenario's own offscreen target is, in pixels.</summary>
    public const int SceneHeight = 1_440;

    /// <summary>The body text's size in pixels: at 16, 20,000 glyphs is a 2560 by 1440 screen nearly full.</summary>
    public const int BodySize = TextScreen.BodySize;

    /// <summary>The headings' size in pixels.</summary>
    public const int HeadingSize = TextScreen.HeadingSize;

    // A 512 page holds every glyph the scene uses and a 128 page cannot, so the refilling run throws its page
    // out and fills it again over and over (TextScreen.CachedPageSize).
    private const int RefillingPageSize = 128;

    // Frames the setup may take to fill the atlas.
    private const int MostFramesFillingTheAtlas = 64;

    // What the refilling run's atlas has to hold before its first frame: one glyph, on the GPU. Its page is
    // too small for the scene by design, so there is no fuller state to wait for; what matters is that the
    // font has been read and a page has made the round trip, because a frame never waits and a run whose
    // first font read outlasted its whole pass drew not one glyph and still reported a median
    // (work/speed-test-isolation/progress.md, T10).
    private const int GlyphsTheRefillingAtlasMustHoldFirst = 1;

    private static readonly Rgba ClearColour = new(16, 24, 40, 255);

    private readonly TextScreen _screen;
    private readonly TextScene _scene;
    private readonly SceneWorkThread _work;
    private readonly ReadOnlyMemory<byte> _fontFile = TextScreen.ReadTheFontFile();

    private readonly int _width;
    private readonly int _height;
    private readonly bool _refilling;
    private readonly int _secondFontAtFrame;

    internal Action<long> FrameTick(TimeProvider time) => FramePass.Bind(RunTick, () => _lastFrame!, _scene.Renderer, time).Tick;

    private FrameReport? _lastFrame;
    private TextFrameReport _lastText;
    private int _frame;
    private int _fontsRead;
    private bool _atlasFilled;

    private TextLoad(int width, int height, bool refilling, int secondFontAtFrame)
    {
        _screen = new TextScreen(width, height);
        _width = width;
        _height = height;
        _refilling = refilling;
        _secondFontAtFrame = secondFontAtFrame;
        _scene = BuildTheScene(width, height, refilling, _fontFile);
        _work = new SceneWorkThread(SceneWorkThread.GlyphWork, RunOnePass);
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
    /// again while the frames draw, filled with as much as that page holds before the first frame, and whose
    /// second font is read at frame
    /// <paramref name="secondFontAtFrame"/>. The caller names that frame because the font load has to land
    /// in a frame its own run measures, and only the caller knows which frames those are.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A target that cannot be drawn into.</exception>
    /// <exception cref="PlatformException">SDL could not start, or could not draw this scene.</exception>
    public static TextLoad Refilling(int width, int height, int secondFontAtFrame) =>
        new(width, height, refilling: true, secondFontAtFrame);

    /// <inheritdoc cref="TextScreen.CountFor"/>
    public static int CountFor(int frame, int row) => TextScreen.CountFor(frame, row);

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
    /// Writes every row's count again, lays the whole screen out, draws it and waits for the GPU to finish
    /// the frame. The first tick also fills the atlas with what its page holds, which the scenario's warm-up
    /// frames absorb; every tick after it allocates nothing.
    /// </summary>
    /// <exception cref="PlatformException">SDL would not draw the frame.</exception>
    /// <exception cref="InvalidOperationException">
    /// The scene's glyphs never all reached the atlas, or a pass of the thread they are rasterized on failed.
    /// </exception>
    public void RunTick()
    {
        if (!_atlasFilled)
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

    // The work thread's pass: the font the refilling run adds part way through, whatever the library has not
    // read yet, then the glyphs this frame asked for and the atlas rows they filled.
    private void RunOnePass()
    {
        if (_refilling
            && Volatile.Read(ref _frame) >= _secondFontAtFrame
            && _scene.Fonts.Count <= TextScreen.HeadingFont)
        {
            _scene.Fonts.Register(TextScreen.HeadingFontId, _fontFile);
        }

        Volatile.Write(ref _fontsRead, _fontsRead + _scene.Fonts.Load());
        _scene.Drawer.SendGlyphsToTheGpu();

        // After the glyphs this pass rasterized have gone to the GPU, so the pictures hold what the atlas
        // holds now and not what it held one pass ago.
        if (Interlocked.Exchange(ref _pagesToWrite, null) is { } folder)
        {
            _scene.Drawer.WritePages(folder);
        }
    }

    // Frames and passes in turn until the atlas holds what the run's page can hold of the scene and its pages
    // are on the GPU: every glyph of the scene for the cached run, one glyph for the refilling run, whose page
    // cannot hold the scene. The frames here are drawn and thrown away; the scenario's warm-up absorbs them.
    private void FillTheAtlas()
    {
        var wanted = _refilling ? GlyphsTheRefillingAtlasMustHoldFirst : Glyphs;
        for (var attempt = 0; attempt < MostFramesFillingTheAtlas; attempt++)
        {
            DrawOneFrame(frame: 0);
            if (_lastText.GlyphsDrawn >= wanted && _lastText.PagesWaitingForTheGpu == 0)
            {
                _atlasFilled = true;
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
                $"The text scene's glyphs never reached its atlas: {_lastText.GlyphsDrawn} of the {wanted} it waited for drawn after {MostFramesFillingTheAtlas} frames."));
    }

    private void DrawOneFrame(int frame)
    {
        _scene.Drawer.StartFrame();
        _scene.Renderer.BeginFrame(_scene.Target, ClearColour, clears: 1);
        _scene.Renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(_width, _height));
        _screen.Draw(_scene.Drawer, _scene.Fonts, frame);
        _lastFrame = _scene.Renderer.EndFrame();
        _lastText = _scene.Drawer.Report;
    }
}
