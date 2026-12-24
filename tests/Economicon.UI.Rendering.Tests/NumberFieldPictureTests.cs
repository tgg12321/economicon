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
/// The picture the owner opens to see what a refused number looks like: one screen of three numbered number
/// fields, the first holding a count its range takes, the second holding letters and the third a number over
/// the highest its range allows, drawn in the neutral colours. It is written twice and the two files are the
/// same bytes, so the committed picture never churns and the summary can link it.
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class NumberFieldPictureTests
{
    private const int Width = 420;
    private const int Height = 150;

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
    private const int Gap = 10;
    private const int LabelWidth = 150;
    private const int FieldWidth = 120;
    private const int RowHeight = 28;

    /// <summary>The highest the three fields take, so the third holds ten times too much.</summary>
    private const int Highest = 1000;

    // Guard against failure to converge: a page is rasterized, staged and carried over as many frames as the
    // per-frame upload limit takes, so a test draws until its glyphs are on the GPU.
    private const int MostFramesWaitingForTheGlyphs = 64;

    private static NamespacedId FontId => new("testpack:number-field");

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
    private NumberFieldWidget _read = null!;
    private NumberFieldWidget _letters = null!;
    private NumberFieldWidget _tooMuch = null!;
    private int _lettersWidget;
    private int _readWidget;
    private int _tooMuchWidget;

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
    /// The picture, written where the owner can open it: a field holding a number it takes, one holding
    /// letters and one holding a number too large, the last two in the face a refused number is marked by.
    /// </summary>
    [Test]
    public void Draw_FieldsHoldingARefusedNumber_WritesAPictureThatIsTheSameBytesTwice()
    {
        _tree.Focus(_lettersWidget);
        _tree.LayOut(Width, Height);

        DrawUntilTheGlyphsAreDrawn();
        var first = File.ReadAllBytes(SaveThePicture("refused-number"));
        var again = File.ReadAllBytes(SaveThePicture("refused-number"));

        Assert.Multiple(() =>
        {
            Assert.That(_read.Refusal, Is.EqualTo(NumberRefusal.None), "the number the first field holds");
            Assert.That(
                _letters.Refusal, Is.EqualTo(NumberRefusal.NotANumber), "the letters the second field holds");
            Assert.That(
                _tooMuch.Refusal,
                Is.EqualTo(NumberRefusal.AboveTheHighest),
                "the number over the highest the third field holds");
            Assert.That(again, Is.EqualTo(first), "the picture written twice");
            Assert.That(
                ColourAt(InsideTheFaceOf(_readWidget)),
                Is.EqualTo(Looks.TextField.Background),
                "the face of the field whose number reads");
            Assert.That(
                ColourAt(InsideTheFaceOf(_lettersWidget)),
                Is.EqualTo(Looks.TextField.RefusedBackground),
                "the face of the field holding letters");
            Assert.That(
                ColourAt(InsideTheFaceOf(_tooMuchWidget)),
                Is.EqualTo(Looks.TextField.RefusedBackground),
                "the face of the field holding too large a number");
        });
    }

    /// <summary>
    /// Three numbered rows, each a label and a number field: the number that reads, the letters, and the
    /// number over the highest, numbered in their own labels so the owner can tell which is which.
    /// </summary>
    /// <remarks>
    /// A widget's children are one span of the tree, so all three rows are added before any of them is
    /// filled: a fourth row added after the first row's label would leave the root's children in two pieces.
    /// </remarks>
    private void CreateTheScreen(IFontFace face)
    {
        _tree = new WidgetTree();
        _tree.SetLayout(
            WidgetTree.Root,
            new WidgetLayout { Padding = new Padding(Padding, Padding, Padding, Padding), Gap = Gap });
        var rows = new[] { ARow(), ARow(), ARow() };
        _read = ANumberField(face);
        _read.ShowTheWholeNumber(240);
        _readWidget = FillTheRow(rows[0], face, "1 a number", _read);
        _letters = ANumberField(face);
        _letters.Editable.Show("12kg");
        _lettersWidget = FillTheRow(rows[1], face, "2 letters", _letters);
        _tooMuch = ANumberField(face);
        _tooMuch.Editable.Show("10000");
        _tooMuchWidget = FillTheRow(rows[2], face, "3 too large", _tooMuch);
        _tree.LayOut(Width, Height);
    }

    private static NumberFieldWidget ANumberField(IFontFace face) =>
        new(face, PixelSize, NumberRange.OfWholeNumbers(0, Highest));

    private int ARow() => _tree.Add(
        WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = RowHeight, Gap = Gap });

    // What one row of the screen holds: its label, then the field itself, whose index the picture's reads
    // go by.
    private int FillTheRow(int row, IFontFace face, string label, NumberFieldWidget field)
    {
        _tree.Add(
            row,
            _tree.KindFor(WidgetTree.Text),
            new WidgetLayout { Width = LabelWidth, Height = RowHeight },
            new TextWidget(label, face, PixelSize));
        return _tree.Add(
            row,
            _tree.KindFor(WidgetTree.NumberField),
            new WidgetLayout { Width = FieldWidth, Height = RowHeight },
            field);
    }

    /// <summary>
    /// A pixel of the field's own face, past the text it holds and inside the focus mark that runs along the
    /// edges of a field holding the keyboard: a few lines in from its right edge and halfway down it.
    /// </summary>
    private (int X, int Y) InsideTheFaceOf(int widget)
    {
        var box = _tree.PixelRectangleOf(widget);
        return (box.X + box.Width - Looks.FocusMarkThickness - 3, box.Y + (box.Height / 2));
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
