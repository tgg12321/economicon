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
/// The picture the owner opens to see what a text field looks like: one screen of a numbered label, the
/// field holding the keyboard with a word selected in it, and a second field beside it holding none, drawn
/// in the neutral colours. It is written twice and the two files are the same bytes, so the committed
/// picture never churns and the summary can link it.
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class TextFieldPictureTests
{
    private const int Width = 420;
    private const int Height = 120;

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
    private const int LabelWidth = 90;
    private const int FieldWidth = 140;
    private const int RowHeight = 28;

    /// <summary>What the field holding the keyboard shows, with its last word selected in the picture.</summary>
    private const string Typed = "grain depot";

    private const string SelectedWord = "depot";

    // Guard against failure to converge: a page is rasterized, staged and carried over as many frames as the
    // per-frame upload limit takes, so a test draws until its glyphs are on the GPU.
    private const int MostFramesWaitingForTheGlyphs = 64;

    private static NamespacedId FontId => new("testpack:text-field");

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
    private TextFieldWidget _typedIn = null!;
    private int _field;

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
    /// The picture, written where the owner can open it: the field with a word selected in it and the caret
    /// at that word's end, beside a field that holds neither.
    /// </summary>
    [Test]
    public void Draw_AFieldWithAWordSelected_WritesAPictureThatIsTheSameBytesTwice()
    {
        _tree.Focus(_field);
        _typedIn.Editable.Move(CaretStep.WordLeft, extendingTheSelection: true);
        _tree.LayOut(Width, Height);

        DrawUntilTheGlyphsAreDrawn();
        var first = File.ReadAllBytes(SaveThePicture("text-field-with-a-selection"));
        var again = File.ReadAllBytes(SaveThePicture("text-field-with-a-selection"));

        Assert.Multiple(() =>
        {
            Assert.That(
                _typedIn.Editable.SelectedText.ToString(),
                Is.EqualTo(SelectedWord),
                "the word the picture shows selected");
            Assert.That(again, Is.EqualTo(first), "the picture written twice");
            Assert.That(
                ColourAt(InsideTheSelection()),
                Is.EqualTo(Looks.TextField.Selection),
                "the selection behind the word");
            Assert.That(
                ColourAt(TheFirstPixelOf(_field)),
                Is.EqualTo(Looks.FocusMark),
                "the mark round the field holding the keyboard");
        });
    }

    /// <summary>
    /// One screen of a numbered label, the field the picture is about, and a second field beside it, each
    /// numbered in its own text so the owner can tell from the picture alone which is which.
    /// </summary>
    /// <remarks>
    /// A widget's children are one span of the tree, so the row is added before what it holds.
    /// </remarks>
    private void CreateTheScreen(IFontFace face)
    {
        _tree = new WidgetTree();
        _tree.SetLayout(
            WidgetTree.Root,
            new WidgetLayout { Padding = new Padding(Padding, Padding, Padding, Padding), Gap = Gap });
        var row = _tree.Add(
            WidgetTree.Root, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Height = RowHeight, Gap = Gap });

        _tree.Add(
            row,
            _tree.KindFor(WidgetTree.Text),
            new WidgetLayout { Width = LabelWidth, Height = RowHeight },
            new TextWidget("1 name", face, PixelSize));
        _typedIn = new TextFieldWidget(face, PixelSize);
        _typedIn.Editable.Show(Typed);
        _field = _tree.Add(
            row,
            _tree.KindFor(WidgetTree.TextField),
            new WidgetLayout { Width = FieldWidth, Height = RowHeight },
            _typedIn);
        var empty = new TextFieldWidget(face, PixelSize);
        empty.Editable.Show("2 empty");
        _tree.Add(
            row,
            _tree.KindFor(WidgetTree.TextField),
            new WidgetLayout { Width = FieldWidth, Height = RowHeight },
            empty);

        _tree.LayOut(Width, Height);
    }

    /// <summary>The first pixel inside the widget's box, which the focus mark along its edge covers.</summary>
    private (int X, int Y) TheFirstPixelOf(int widget)
    {
        var box = _tree.PixelRectangleOf(widget);
        return (box.X + 1, box.Y);
    }

    /// <summary>
    /// A pixel inside the selected word and under the text's own line, where the selection shows and no
    /// glyph of the word covers it: a few lines below the baseline, a third of the way into the word, and
    /// inside the focus mark that runs along the field's own bottom edge.
    /// </summary>
    private (int X, int Y) InsideTheSelection()
    {
        var box = _tree.PixelRectangleOf(_field);
        var before = TextLayout.PenAfter(
            _typedIn.Editable.Text[..(Typed.Length - SelectedWord.Length)], _typedIn.Face, PixelSize);
        var word = TextLayout.PenAfter(_typedIn.Editable.Text, _typedIn.Face, PixelSize) - before;
        return (box.X + before + (word / 3), box.Y + box.Height - Looks.FocusMarkThickness - 2);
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
