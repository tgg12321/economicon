// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Platform;
using Economicon.Quality.Tests;
using Economicon.Render;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.UI.Rendering.Tests;

/// <summary>
/// The pictures the owner opens to see what the keyboard's mark looks like: one screen of a label, a button,
/// a checkbox and a list, with every widget's text numbered so a reader can tell which is which, drawn once
/// with the button focused and once with the list focused. Each is written twice and the two files are the
/// same bytes, so the committed pictures never churn and the summary can link them.
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class FocusPictureTests
{
    private const int Width = 480;
    private const int Height = 200;

    private const int Font = 0;
    private const int PixelSize = 16;
    private const int AtlasPageSize = 512;
    private const int AtlasPadding = 1;
    private const int PixelBudget = 256 * 1024;
    private const int LargestFontBytes = 4 * 1024 * 1024;

    private const int MostQuads = 64;
    private const int MostGlyphRuns = 32;
    private const int MostGlyphs = 512;

    private const int Padding = 12;
    private const int Gap = 16;
    private const int LabelWidth = 130;
    private const int RowHeight = 28;
    private const int ListWidth = 220;
    private const int ListRowHeight = 24;

    // Guard against failure to converge: a page is rasterized, staged and carried over as many frames as the
    // per-frame upload limit takes, so a test draws until its glyphs are on the GPU.
    private const int MostFramesWaitingForTheGlyphs = 64;

    private static readonly object[] Rows = [new[] { "4 one", "5 two", "6 three" }];

    private static NamespacedId FontId => new("testpack:focus");

    private App _app = null!;
    private JsonLinesLog _log = null!;
    private Renderer _renderer = null!;
    private OffscreenTarget _target = null!;
    private byte[] _pixels = null!;
    private GlyphAtlas _atlas = null!;
    private TextDrawer _text = null!;
    private UiDrawer _drawer = null!;
    private WidgetTree _tree = null!;
    private UiDrawList _list = null!;
    private int _button;
    private int _rows;

    [OneTimeSetUp]
    public void CreateTheApp()
    {
        _app = new App();
        _log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
    }

    [OneTimeTearDown]
    public void DisposeTheLogAndTheApp()
    {
        _log.Dispose();
        _app.Dispose();
    }

    [SetUp]
    public void BuildTheScreen()
    {
        _renderer = new Renderer(_app, Settings, _log);
        _target = _renderer.CreateOffscreenTarget(Width, Height);
        _pixels = new byte[Width * Height * OffscreenTarget.BytesPerPixel];
        var logger = _log.CreateLogger("engine:text");
        var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, logger);
        fonts.Register(FontId, TestFonts.Syncopate());

        // Read here rather than on the work thread: the widgets lay their text out as they are built.
        fonts.Load();
        if (!fonts.TryFace(Font, out var face))
        {
            throw new InvalidOperationException("The screen's font could not be read.");
        }

        _atlas = new GlyphAtlas(AtlasPageSize, pageCount: 1, AtlasPadding);
        _text = new TextDrawer(_renderer, new GlyphSupply(_atlas, fonts, PixelBudget, logger));
        _drawer = new UiDrawer(_renderer, _text);
        _list = new UiDrawList(
            new DrawQuad[MostQuads], new DrawGlyphRun[MostGlyphRuns], new LaidOutGlyph[MostGlyphs]);
        CreateTheScreen(face);
    }

    [TearDown]
    public void DisposeTheDrawerTheTargetAndTheRenderer()
    {
        FinishThePageUploads();
        _text.Dispose();
        _target.Dispose();
        _renderer.Dispose();
    }

    private static RendererSettings Settings =>
        new(
            RendererSettings.DefaultFramesInFlight,
            MostQuads + MostGlyphs,
            RendererSettings.DefaultUploadBytesPerFrame);

    private static WidgetLooks Looks => WidgetLooks.Neutral;

    /// <summary>What the frame is cleared to, which is what shows between the widgets.</summary>
    private static Rgba ClearColour => new(16, 16, 16, 255);

    /// <summary>
    /// The two pictures, written where the owner can open them: the mark round a button, and the mark round
    /// the list Tab reaches next. Each is written twice and the two files compared, and the two differ from
    /// one another, so the mark really moved with the focus.
    /// </summary>
    [Test]
    public void Draw_TheFocusOnTheButtonThenOnTheList_WritesAPictureOfEachThatIsTheSameBytesTwice()
    {
        _tree.Focus(_button);
        var onTheButton = DrawAndWrite("focus-on-the-button");
        Assert.That(
            ColourAt(TopLeftOf(_button)), Is.EqualTo(Looks.FocusMark), "the mark round the focused button");

        _tree.FocusTheNext();
        _tree.FocusTheNext();
        var onTheList = DrawAndWrite("focus-on-the-list");

        Assert.Multiple(() =>
        {
            Assert.That(_tree.Focused, Is.EqualTo(_rows), "Tab walked on from the button to the list");
            Assert.That(ColourAt(TopLeftOf(_rows)), Is.EqualTo(Looks.FocusMark), "the mark round the list");
            Assert.That(
                ColourAt(TopLeftOf(_button)),
                Is.Not.EqualTo(Looks.FocusMark),
                "the button the focus left is not marked any more");
            Assert.That(onTheButton, Is.Not.EqualTo(onTheList), "the two pictures");
        });
    }

    /// <summary>
    /// One screen of a label, a button, a checkbox and a list, each numbered in its own text so the owner can
    /// tell from the picture alone which widget the mark is round.
    /// </summary>
    /// <remarks>
    /// A widget's children are one span of the tree, so the top row is added before what it holds.
    /// </remarks>
    private void CreateTheScreen(IFontFace face)
    {
        _tree = new WidgetTree();
        _tree.SetLayout(
            WidgetTree.Root,
            new WidgetLayout { Padding = new Padding(Padding, Padding, Padding, Padding), Gap = Gap });
        var top = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = RowHeight, Gap = Gap });
        _rows = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.List),
            new WidgetLayout { Width = ListWidth, Height = 3 * ListRowHeight },
            new ListWidget(new WrittenRows(Rows), ListRowHeight, face, PixelSize));

        _tree.Add(
            top,
            _tree.KindFor(WidgetTree.Text),
            new WidgetLayout { Width = LabelWidth, Height = RowHeight },
            new TextWidget("1 text", face, PixelSize));
        _button = _tree.Add(
            top,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Width = LabelWidth, Height = RowHeight },
            new ButtonWidget("2 button", face, PixelSize));
        _tree.Add(
            top,
            _tree.KindFor(WidgetTree.Checkbox),
            new WidgetLayout { Width = LabelWidth, Height = RowHeight },
            new CheckboxWidget("3 box", face, PixelSize) { Checked = true });

        _tree.LayOut(Width, Height);
    }

    /// <summary>The first pixel inside a widget's box, which the mark along its top edge covers.</summary>
    private (int X, int Y) TopLeftOf(int widget)
    {
        var box = _tree.PixelRectangleOf(widget);
        return (box.X + 1, box.Y);
    }

    /// <summary>
    /// Draws the screen until its glyphs are on the GPU, writes the picture twice and answers the bytes,
    /// having checked that the two writes made the same file.
    /// </summary>
    private byte[] DrawAndWrite(string name)
    {
        DrawUntilTheGlyphsAreDrawn();
        var first = File.ReadAllBytes(SaveThePicture(name));
        var again = File.ReadAllBytes(SaveThePicture(name));
        Assert.That(again, Is.EqualTo(first), FormattableString.Invariant($"{name} written twice"));
        return first;
    }

    private Rgba ColourAt((int X, int Y) at)
    {
        var pixel = ((at.Y * Width) + at.X) * OffscreenTarget.BytesPerPixel;
        return new Rgba(_pixels[pixel], _pixels[pixel + 1], _pixels[pixel + 2], _pixels[pixel + 3]);
    }

    /// <summary>
    /// Writes the picture where the owner can open it, beside the goal's own files, and answers the path so
    /// the test reports it and the summary can link it.
    /// </summary>
    private string SaveThePicture(string name)
    {
        var folder = Path.Combine(Worktree.Root, "work", "m5-keyboard-text-entry", "pictures");
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, FormattableString.Invariant($"{name}.png"));
        using var writes = new PictureWrites();
        writes.Save(_target, path);
        writes.WaitForEveryPicture();
        return path;
    }

    // The frame's interface, read once every glyph it asked for has landed on a page the GPU has.
    private void DrawUntilTheGlyphsAreDrawn()
    {
        for (var frame = 0; frame < MostFramesWaitingForTheGlyphs; frame++)
        {
            DrawOneFrame();
            var text = _text.Report;
            if (text.GlyphsDrawn > 0 && text.GlyphsPending == 0 && text.PagesWaitingForTheGpu == 0)
            {
                _renderer.WaitForSubmittedFrames();
                _target.ReadPixels(_pixels);
                return;
            }

            RasterizeAndSendOnAThreadOfItsOwn();
            GlyphUploads.WaitForAChunk(_renderer);
        }

        throw new InvalidOperationException(FormattableString.Invariant(
            $"{MostFramesWaitingForTheGlyphs} frames left glyphs waiting for pages the GPU has."));
    }

    // A frame of the whole screen, as a game draws one: laid out, written and drawn.
    private void DrawOneFrame()
    {
        _text.StartFrame();
        _tree.LayOut(Width, Height);
        _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(_list, Looks);
        _renderer.BeginFrame(_target, ClearColour, clears: 1);
        _renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(Width, Height));
        _drawer.Draw(_list, UiScale.One, Font);
        _renderer.EndFrame();
    }

    // Rasterizing a glyph and sending a page are heavy one-off work the engine refuses on the thread that
    // opens the frames (design section 4.2), so a test does them where a game's loading thread would.
    private void RasterizeAndSendOnAThreadOfItsOwn()
    {
        var work = new ThreadOfItsOwn(() => _text.SendGlyphsToTheGpu());
        work.Join();
    }

    // A page texture still carrying rows refuses to be disposed, and only a frame carries them.
    private void FinishThePageUploads()
    {
        for (var frame = 0;
            frame < MostFramesWaitingForTheGlyphs && _text.Report.PagesWaitingForTheGpu > 0;
            frame++)
        {
            GlyphUploads.WaitForAChunk(_renderer);
            _renderer.BeginFrame(_target, ClearColour, clears: 1);
            _renderer.EndFrame();
        }
    }
}
