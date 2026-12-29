// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Render;
using Mercator.UI;
using Microsoft.Extensions.Logging;

namespace Mercator.Cli;

/// <summary>
/// What a drawn interface scenario draws into: a window-less app with a GPU device, an offscreen target, one
/// real font, and the drawer that puts a <see cref="UiDrawList"/> on the screen. Public so the scenes that
/// use it and their tests can, as <see cref="TextLoad"/> is.
/// </summary>
/// <remarks>
/// A scene is made whole or not at all: SDL is process-wide and a half-built scene would hold it for good.
/// Glyphs are rasterized and carried to the GPU on a thread of their own, which a frame wakes and never
/// waits for (design section 4.2); <see cref="FillTheAtlas"/> runs frames and passes in turn until every
/// glyph a scene draws is cached, so no measured frame pays for rasterizing.
/// </remarks>
public sealed class UiScene : IDisposable
{
    /// <summary>
    /// The font a scene draws in unless its content brings fonts of its own, as the theme-switch scene's does.
    /// </summary>
    public const int Font = 0;

    /// <summary>
    /// What a scene that draws no lines asks for: the renderer's line buffers are made once, at the size it
    /// is given, and it will not be given none.
    /// </summary>
    public const int NoLines = 1;

    // The engine's own per-frame rasterizing budget (work/m4-text/progress.md, T5), and a page that holds the
    // letters, digits and signs an interface draws at the sizes these scenes use.
    private const int PixelBudgetPerFrame = 65_536;
    private const int AtlasPageSize = 512;
    private const int Padding = 1;

    // The largest font file the library will read. A real font file is tens of kilobytes; the limit is there
    // so a file that is not one is refused.
    private const int LargestFontBytes = 4 * 1024 * 1024;

    // Long enough that only glyphs that never arrive run it out. A span of time and not a count of frames,
    // because how many frames an upload takes is up to how busy the PC is.
    private static readonly TimeSpan GiveUpFillingTheAtlasAfter = TimeSpan.FromSeconds(30);

    private static readonly NamespacedId FontId = new("benchpack:ui");
    private static readonly Rgba ClearColour = new(16, 24, 40, 255);

    private readonly App _app;
    private readonly JsonLinesLog _log;
    private readonly Renderer _renderer;
    private readonly OffscreenTarget _target;
    private readonly TextDrawer _text;
    private readonly SceneWorkThread _work;
    private readonly int _width;
    private readonly int _height;

    private FrameReport? _lastFrame;
    private TextFrameReport _lastText;

    private UiScene(string name, int width, int height, int sprites, int lineSegments)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(sprites, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(lineSegments, 1);

        _width = width;
        _height = height;
        _app = new App();
        (_log, _renderer, _target, _text, Drawer, Face, Fonts, Glyphs) =
            BuildTheScene(_app, name, width, height, sprites, lineSegments);
        _work = new SceneWorkThread(SceneWorkThread.GlyphWork, () => _text.SendGlyphsToTheGpu());
        Keyboard = new EventPump(_app);
        Injection = new InjectedInput(_app);
    }

    // Everything the scene draws with, made together and released together.
    private readonly record struct Parts(
        JsonLinesLog Log,
        Renderer Renderer,
        OffscreenTarget Target,
        TextDrawer Text,
        UiDrawer Drawer,
        IFontFace Face,
        FontLibrary Fonts,
        GlyphSupply Glyphs);

    // SDL is process-wide and a half-built scene would hold it for good, so whatever was made before a
    // failure is released here rather than waiting for a caller that has no object to dispose.
    private static Parts BuildTheScene(
        App app, string name, int width, int height, int sprites, int lineSegments)
    {
        JsonLinesLog? log = null;
        Renderer? renderer = null;
        OffscreenTarget? target = null;
        TextDrawer? text = null;
        try
        {
            log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
            var logger = log.CreateLogger(name);
            renderer = new Renderer(
                app,
                new RendererSettings(
                    RendererSettings.DefaultFramesInFlight,
                    sprites,
                    RendererSettings.DefaultUploadBytesPerFrame)
                {
                    LineSegmentsPerFrame = lineSegments,
                },
                log);
            target = renderer.CreateOffscreenTarget(width, height);
            var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, logger);
            fonts.Register(FontId, ReadTheFontFile());

            // Read here rather than on the work thread: a table lays its cells out in this face as it is
            // built, which is before the first frame wakes that thread.
            fonts.Load();
            if (!fonts.TryFace(Font, out var face))
            {
                throw new PlatformException("The interface scene's font could not be read.");
            }

            var supply = new GlyphSupply(
                new GlyphAtlas(AtlasPageSize, pageCount: 1, Padding), fonts, PixelBudgetPerFrame, logger);
            text = new TextDrawer(renderer, supply);
            return new Parts(log, renderer, target, text, new UiDrawer(renderer, text), face, fonts, supply);
        }
        catch
        {
            Release(app, log, renderer, target, text);
            throw;
        }
    }

    /// <summary>
    /// A scene drawing into a <paramref name="width"/> by <paramref name="height"/> offscreen target, whose
    /// renderer holds <paramref name="sprites"/> quads and glyphs and <paramref name="lineSegments"/> line
    /// segments a frame, on a GPU device of its own. A scene that draws no lines still asks for one segment:
    /// the renderer's line buffers are made once, at the size it is given.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A target or a buffer that cannot be drawn into.</exception>
    /// <exception cref="PlatformException">SDL could not start, or could not draw this scene.</exception>
    public static UiScene Of(string name, int width, int height, int sprites, int lineSegments) =>
        new(name, width, height, sprites, lineSegments);

    /// <summary>The face the scene's text is laid out and drawn in.</summary>
    public IFontFace Face { get; }

    /// <summary>The fonts the scene draws in, for a scene whose content brings fonts of its own.</summary>
    internal FontLibrary Fonts { get; }

    /// <summary>The glyphs the scene draws with, which a switch of the look warms its own into.</summary>
    internal GlyphSupply Glyphs { get; }

    /// <summary>The log the scene's parts write to.</summary>
    internal JsonLinesLog Log => _log;

    /// <summary>What puts a draw list on the screen.</summary>
    public UiDrawer Drawer { get; }

    /// <summary>
    /// The keyboard and mouse of the scene's window-less app, pumped by whichever scene drives its own input.
    /// A scene that pumps nothing leaves its input state empty, which costs it nothing.
    /// </summary>
    public EventPump Keyboard { get; }

    /// <summary>
    /// What a scene sends its own keys, text and pointer through, so a measured frame answers an event that
    /// went the whole way round the system rather than a call straight into the screen.
    /// </summary>
    public InjectedInput Injection { get; }

    /// <summary>SDL's name for the GPU backend the scene drew on, for the pass's report.</summary>
    public string? GpuBackend => _app.GpuBackend;

    /// <summary>The GPU the scene drew on, for the pass's report.</summary>
    public string? GpuDevice => _app.GpuDevice;

    /// <summary>The draw calls the last frame's interface pass made, or 0 before the first frame.</summary>
    public int UiDrawCalls =>
        _lastFrame is { } frame ? frame.Passes[(int)RenderPass.Ui].DrawCalls : 0;

    /// <summary>What the last frame's text drawer reported: the glyphs it drew and what the atlas holds.</summary>
    public TextFrameReport LastText => _lastText;

    /// <summary>
    /// The bytes the threads a frame hands work to have allocated: the renderer's upload thread and the
    /// thread glyphs are carried to the GPU on. A measurement counts both beside the frame thread's own,
    /// because no thread can read another's count and work pushed off the frame is still work the scene does.
    /// </summary>
    public long BytesTheOtherThreadsAllocated =>
        _renderer.BytesTheUploadThreadAllocated + _work.BytesAllocated;

    /// <summary>
    /// What a measured pass of a scene was drawn under: the backend, the target's size and the frames left in
    /// flight, which the row's baseline is stored under (<see cref="DrawnUnder"/>).
    /// </summary>
    internal string MeasuredUnder =>
        DrawnUnder.Line(GpuBackend, _width, _height, RendererSettings.DefaultFramesInFlight);

    /// <summary>
    /// The tick a bench row runs: <paramref name="draw"/>, which draws one frame of this scene, timed by the
    /// intervals between its frames' completions on the GPU (<see cref="FramePass"/>).
    /// </summary>
    internal Action<long> FrameTick(Action draw, TimeProvider time) =>
        FramePass.Bind(draw, () => _lastFrame!, _renderer, time).Tick;

    /// <summary>Saves the last frame drawn as a picture at <paramref name="path"/> and answers that path.</summary>
    internal string SavePicture(string path)
    {
        using var pictures = new PictureWrites();
        pictures.Save(_target, path);
        pictures.WaitForEveryPicture();
        return path;
    }

    /// <summary>
    /// Draws one frame of <paramref name="list"/> at <paramref name="scale"/>, its text in the font numbered
    /// <paramref name="font"/>, and waits for the GPU.
    /// </summary>
    /// <exception cref="PlatformException">SDL would not draw the frame.</exception>
    /// <exception cref="InvalidOperationException">A pass of the glyph thread failed.</exception>
    public void DrawOneFrame(UiDrawList list, UiScale scale, int font = Font)
    {
        // A pass fails on the thread glyphs are carried to the GPU on, where nothing above it would see the
        // failure: without this a scene whose glyphs stopped arriving would draw fewer and fewer of them and
        // still report a frame time inside its budget.
        if (_work.Failure is { } failure)
        {
            throw new InvalidOperationException(
                "The interface scene could not carry its glyphs to the GPU.", failure);
        }

        _text.StartFrame();
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(_width, _height));
        Drawer.Draw(list, scale, font);
        _lastFrame = _renderer.EndFrame();
        _lastText = _text.Report;
        _work.Wake();
    }

    /// <summary>
    /// Draws frames and runs glyph passes in turn until every glyph the list asks for is in the atlas and on
    /// the GPU. The frames here are drawn and thrown away; a scenario's warm-up absorbs them.
    /// </summary>
    /// <exception cref="InvalidOperationException">The glyphs never all reached the atlas.</exception>
    public void FillTheAtlas(UiDrawList list, UiScale scale, int font = Font)
    {
        var started = Stopwatch.GetTimestamp();
        do
        {
            DrawOneFrame(list, scale, font);
            if (_lastText.GlyphsPending == 0 && _lastText.PagesWaitingForTheGpu == 0)
            {
                return;
            }

            _work.WaitForThePassAskedFor();
        }
        while (Stopwatch.GetElapsedTime(started) < GiveUpFillingTheAtlasAfter);

        throw new InvalidOperationException(
            FormattableString.Invariant(
                $"The interface scene's glyphs never all reached its atlas: {_lastText.GlyphsPending} glyphs and {_lastText.PagesWaitingForTheGpu} pages still pending after {GiveUpFillingTheAtlasAfter}."));
    }

    /// <summary>
    /// Releases the scene's GPU objects and shuts SDL down, so a second scene may start its own
    /// <see cref="App"/>: only one may exist in a process at a time.
    /// </summary>
    public void Dispose()
    {
        // The work thread writes to the atlas pages' textures, so it stops before anything it writes to goes.
        _work.Dispose();
        Release(_app, _log, _renderer, _target, _text);
    }

    // Tolerant of what a half-built scene left unmade. The renderer goes first because it stops the uploads
    // and waits for its frames, after which a page still being carried is safe to release: a scene closed
    // by a failure has such pages, and the App has to go whatever state they are in. The pages and the
    // target belong to the App's device, so the App goes last.
    private static void Release(
        App app, JsonLinesLog? log, Renderer? renderer, OffscreenTarget? target, TextDrawer? text)
    {
        renderer?.Dispose();
        text?.Dispose();
        target?.Dispose();
        log?.Dispose();
        app.Dispose();
    }

    // A real TrueType file, because a stand-in whose glyphs are boxes rasterizes in a fraction of the time
    // and would understate the budget (work/m4-text/progress.md, T10).
    private static byte[] ReadTheFontFile() =>
        File.ReadAllBytes(
            Path.Combine(AppContext.BaseDirectory, "fonts", "syncopate", "Syncopate-Regular.ttf"));
}
