// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Platform;
using Mercator.Quality.Tests;
using Mercator.Render;
using Mercator.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod.Presentation;

namespace Mercator.UI.Rendering.Tests;

/// <summary>
/// The pictures the owner opens: one screen holding every widget this goal built, drawn at rest, with the
/// pointer resting on its button, and with that button held down, in the engine's own neutral colours and
/// with every widget's text numbered so a reader can tell which is which (goal.md of work/m5-widgets,
/// <i>How the owner will check it</i>). Each picture is written twice and the two files are the same bytes,
/// so the committed pictures never churn and the summary can link them.
/// </summary>
// One App at a time in a process, so this fixture never runs beside another that makes one.
[NonParallelizable]
public class WidgetPictureTests
{
    private const int Width = 800;
    private const int Height = 360;

    private const int Font = 0;
    private const int PixelSize = 16;
    private const int AtlasPageSize = 512;
    private const int AtlasPadding = 1;
    private const int PixelBudget = 256 * 1024;
    private const int LargestFontBytes = 4 * 1024 * 1024;

    private const int MostQuads = 128;
    private const int MostGlyphRuns = 64;
    private const int MostGlyphs = 1_024;

    private const int Padding = 8;
    private const int LabelWidth = 150;
    private const int RowHeight = 28;
    private const int TabsWidth = 360;
    private const int TabsHeight = 176;
    private const int HeaderHeight = 24;
    private const int HeaderPadding = 6;
    private const int ListWidth = 240;
    private const int ListHeight = 120;
    private const int BarWidth = 360;
    private const int TableRowHeight = 24;

    /// <summary>How many rows the table and the list show, which is what each column of them holds.</summary>
    private const int Rows = 5;
    private const int WarmthShown = 6;
    private const int Warmest = 10;

    /// <summary>
    /// What the rows of the screen are kept apart by: room for a tooltip to open under the button without
    /// covering the row below it, so one picture shows every widget and the tooltip whole.
    /// </summary>
    private const int Gap = 48;

    // Guard against failure to converge: a page is rasterized, staged and carried over as many frames as the
    // per-frame upload limit takes, so a test draws until its glyphs are on the GPU.
    private const int MostFramesWaitingForTheGlyphs = 64;

    /// <summary>The goal folder the theme pictures are written under, beside its own files.</summary>
    private const string Goal = "m5-themes-text";

    private static readonly int[] ColumnWidths = [170, 110];
    private static readonly string[] TableHeaders = ["6 good", "7 stock"];
    private static readonly string[] TabHeaders = ["4 tabs", "5 other"];
    private static readonly object[] Goods =
        [new[] { "one", "two", "three", "four", "five" }, new long[] { 3, 1, 4, 1, 5 }];

    private static readonly object[] Names = [new[] { "8 one", "9 two", "10 three", "11 four", "12 five" }];

    private static NamespacedId FontId => new("testpack:pictures");

    /// <summary>
    /// A pale neutral theme and a deep one, each styling every kind the screen holds, loaded as a pack's
    /// defs the way a game's own theme is. Greys alone, so the two differ in nothing but what the theme sets.
    /// </summary>
    private static readonly ResolvedTheme Pale = AThemeOf("#c8c8c8", "#b4b4b4", "#dcdcdc", "#1e1e1e", "#8296b4");

    private static readonly ResolvedTheme Deep = AThemeOf("#0a0a0a", "#141414", "#1e1e1e", "#f0f0f0", "#283c5a");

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
    private TooltipWidget _tooltip = null!;
    private int _button;
    private int _atMilliseconds;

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

    /// <summary>What the frame is cleared to, which is what shows between the widgets.</summary>
    private static Rgba ClearColour => new(16, 16, 16, 255);

    /// <summary>
    /// The three pictures of the screen, written where the owner can open them. Each is written twice and
    /// the two files are compared, so the picture a committed file holds is the picture this screen always
    /// draws; and the three differ from one another, so each really shows the state it is named for.
    /// </summary>
    [Test]
    public void Draw_TheScreenAtRestThenHoveredThenPressed_WritesAPictureOfEachThatIsTheSameBytesTwice()
    {
        var atRest = DrawAndWrite("widgets-at-rest");
        Assert.That(ColourAtTheFaceOfTheButton(), Is.EqualTo(NeutralLook.Surface), "at rest");

        HoverTheButtonUntilItsTooltipOpens();
        var hovered = DrawAndWrite("widgets-hovered");
        Assert.That(ColourAtTheFaceOfTheButton(), Is.EqualTo(NeutralLook.HoveredSurface), "hovered");
        Assert.That(
            _tooltip.IsOpen(_tree, NeutralLook.TooltipDelay),
            Is.True,
            "the tooltip the rested pointer opened");

        PressTheButton();
        var pressed = DrawAndWrite("widgets-pressed");

        Assert.Multiple(() =>
        {
            Assert.That(ColourAtTheFaceOfTheButton(), Is.EqualTo(NeutralLook.PressedSurface), "pressed");
            Assert.That(atRest, Is.Not.EqualTo(hovered), "the picture at rest against the hovered one");
            Assert.That(hovered, Is.Not.EqualTo(pressed), "the hovered picture against the pressed one");
        });
    }

    private LaidOutRect ButtonBox => _tree.PixelRectangleOf(_button);

    /// <summary>
    /// The same screen in two neutral themes, which is what the owner opens to see a theme reach every
    /// widget: the two pictures differ, and the button's face is the surface each theme sets, so a widget
    /// that kept a colour of its own would leave the two pictures alike.
    /// </summary>
    [Test]
    public void Draw_TheSameScreenInTwoNeutralThemes_WritesAPictureOfEachAndTheyDiffer()
    {
        _tree.Restyle(Pale);
        var pale = DrawAndWrite("widgets-pale-theme", Goal);
        var paleFace = ColourAt(ButtonBox.X + 1, ButtonBox.Y + 1);

        _tree.Restyle(Deep);
        var deep = DrawAndWrite("widgets-deep-theme", Goal);

        Assert.Multiple(() =>
        {
            Assert.That(paleFace, Is.EqualTo(new Rgba(180, 180, 180, 255)), "the button's face in the pale theme");
            Assert.That(
                ColourAt(ButtonBox.X + 1, ButtonBox.Y + 1),
                Is.EqualTo(new Rgba(20, 20, 20, 255)),
                "and in the deep one");
            Assert.That(pale, Is.Not.EqualTo(deep), "the picture of each theme");
        });
    }

    /// <summary>
    /// One theme styling every kind this screen holds, the mod's own bar included, with the colours given.
    /// </summary>
    private static ResolvedTheme AThemeOf(
        string background, string surface, string accent, string foreground, string picked)
    {
        var everything = $$"""
            "background": "{{background}}",
            "surface": "{{surface}}",
            "accent": "{{accent}}",
            "foreground": "{{foreground}}"
            """;
        return Themes.Resolved(
            Themes.Style(WidgetTree.Text, $"\"foreground\": \"{foreground}\""),
            Themes.Style(WidgetTree.Button, everything),
            Themes.Style(WidgetTree.Checkbox, everything),
            Themes.Style(WidgetTree.Tabs, everything),
            Themes.Style(WidgetTree.Tooltip, everything),
            Themes.Style(WarmthBarType.Kind, everything),
            Themes.Style(WidgetTree.List, $$"""
                "background": "{{background}}",
                "surface": "{{surface}}",
                "accent": "{{picked}}",
                "foreground": "{{foreground}}"
                """),
            Themes.Style(WidgetTree.Table, $$"""
                "background": "{{background}}",
                "surface": "{{surface}}",
                "accent": "{{picked}}",
                "foreground": "{{foreground}}"
                """),
            Themes.Style(
                WidgetTree.Table,
                $$"""
                "surface": "{{surface}}",
                "accent": "{{accent}}"
                """,
                TableWidget.HeaderStyleClass));
    }

    /// <summary>
    /// The button's own face, read a mark's thickness inside its box: a press gives the button the keyboard,
    /// and the mark that follows lies along the box's edges.
    /// </summary>
    private Rgba ColourAtTheFaceOfTheButton() =>
        ColourAt(
            ButtonBox.X + NeutralLook.FocusMarkThickness + 1,
            ButtonBox.Y + NeutralLook.FocusMarkThickness + 1);

    /// <summary>
    /// One screen of every widget: a text, a button and a checkbox across the top, tabs holding a table of
    /// goods under them, a list beside the tabs, the mod's own warmth bar along the bottom, and a tooltip
    /// belonging to the button. Every widget shows a look of its own - the checkbox is ticked, the table is
    /// sorted by its second column with a row picked, and the list has a row picked - so one screen holds
    /// every colour this goal gave the widgets.
    /// </summary>
    /// <remarks>
    /// A widget's children are one span of the tree, so every container is added before any of them is
    /// filled: the root's rows first, then what each row holds.
    /// </remarks>
    private void CreateTheScreen(IFontFace face)
    {
        _tree = new WidgetTree(WarmthBarType.RegisteredBesideTheEngineKinds());
        _tree.SetLayout(
            WidgetTree.Root, new WidgetLayout { Padding = new Padding(Padding, Padding, Padding, Padding), Gap = Gap });
        var top = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Row),
            new WidgetLayout { Height = RowHeight, Gap = Padding });
        var middle = _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WidgetTree.Row),
            new WidgetLayout { Height = TabsHeight, Gap = Padding });
        _tree.Add(
            WidgetTree.Root,
            _tree.KindFor(WarmthBarType.Kind),
            new WidgetLayout { Width = BarWidth, Height = RowHeight },
            new WarmthBar(face, PixelSize, Warmest) { Warmth = WarmthShown });
        _tooltip = new TooltipWidget("13 tooltip", face, PixelSize, LabelWidth, new Padding(6, 4, 6, 4));
        _tree.Add(WidgetTree.Root, _tree.KindFor(WidgetTree.Tooltip), new WidgetLayout(), _tooltip);

        AddTheTextTheButtonAndTheCheckbox(top, face);
        var tabs = _tree.Add(
            middle,
            _tree.KindFor(WidgetTree.Tabs),
            new WidgetLayout { Width = TabsWidth, Height = TabsHeight },
            new TabsWidget(TabHeaders, HeaderHeight, HeaderPadding, face, PixelSize));
        AddTheList(middle, face);
        AddTheTableAndTheOtherTab(tabs, face);

        _tooltip.Owner = _tree.HandleOf(_button);
        _tree.LayOut(Width, Height);
    }

    private void AddTheTextTheButtonAndTheCheckbox(int container, IFontFace face)
    {
        _tree.Add(
            container,
            _tree.KindFor(WidgetTree.Text),
            new WidgetLayout { Width = LabelWidth, Height = RowHeight },
            new TextWidget("1 text", face, PixelSize));
        _button = _tree.Add(
            container,
            _tree.KindFor(WidgetTree.Button),
            new WidgetLayout { Width = LabelWidth, Height = RowHeight },
            new ButtonWidget("2 button", face, PixelSize));
        _tree.Add(
            container,
            _tree.KindFor(WidgetTree.Checkbox),
            new WidgetLayout { Width = 2 * LabelWidth, Height = RowHeight },
            new CheckboxWidget("3 checkbox", face, PixelSize) { Checked = true });
    }

    /// <summary>
    /// The table sits in a scroll container, so the rows the tab has no room for are clipped away rather
    /// than drawn over the widgets below it.
    /// </summary>
    private void AddTheTableAndTheOtherTab(int tabs, IFontFace face)
    {
        var container = _tree.Add(tabs, _tree.KindFor(WidgetTree.Scroll), new WidgetLayout { Grow = 1 });
        _tree.Add(tabs, _tree.KindFor(WidgetTree.Row), new WidgetLayout { Grow = 1 });
        var table = new TableWidget(
            new WrittenRows(Goods), ColumnWidths, TableRowHeight, face, PixelSize, TableHeaders);
        table.SortBy(1, SortDirection.Ascending);
        table.Select(2);
        _tree.Add(
            container,
            _tree.KindFor(WidgetTree.Table),
            new WidgetLayout
            {
                Width = ColumnWidths[0] + ColumnWidths[1],
                Height = HeaderHeight + (Rows * TableRowHeight),
            },
            table);
    }

    private void AddTheList(int container, IFontFace face)
    {
        var rows = new ListWidget(new WrittenRows(Names), TableRowHeight, face, PixelSize);
        rows.Select(1);
        _tree.Add(
            container,
            _tree.KindFor(WidgetTree.List),
            new WidgetLayout { Width = ListWidth, Height = ListHeight },
            rows);
    }

    /// <summary>
    /// The pointer onto the button and then resting there past the delay, which is what opens its tooltip:
    /// the frames carry the clock, so the second report is the same point at a later time.
    /// </summary>
    private void HoverTheButtonUntilItsTooltipOpens()
    {
        ReportThePointerOnTheButton();
        _atMilliseconds += NeutralLook.TooltipDelay;
        ReportThePointerOnTheButton();
    }

    private void PressTheButton() => ReportThePointerOnTheButton(wentDown: true, isDown: true);

    private void ReportThePointerOnTheButton(bool wentDown = false, bool isDown = false)
    {
        var box = ButtonBox;
        _tree.ReportPointer(
            new PointerFrame(box.X + (box.Width / 2), box.Y + (box.Height / 2))
            {
                WentDown = wentDown,
                IsDown = isDown,
                AtMilliseconds = _atMilliseconds,
            });
    }

    /// <summary>
    /// Draws the screen until its glyphs are on the GPU, writes the picture twice and answers the bytes,
    /// having checked that the two writes made the same file. The second goes beside the tests' own output: a
    /// scanner still reading the first when it was written over failed the test (2026-12-27).
    /// </summary>
    private byte[] DrawAndWrite(string name, string goal = "m5-widgets")
    {
        DrawUntilTheGlyphsAreDrawn();
        var first = File.ReadAllBytes(SaveThePicture(name, Path.Combine(Worktree.Root, "work", goal, "pictures")));
        var again = File.ReadAllBytes(SaveThePicture(name, Path.Combine(AppContext.BaseDirectory, "again")));
        Assert.That(again, Is.EqualTo(first), FormattableString.Invariant($"{name} written twice"));
        return first;
    }

    private Rgba ColourAt(int x, int y)
    {
        var at = ((y * Width) + x) * OffscreenTarget.BytesPerPixel;
        return new Rgba(_pixels[at], _pixels[at + 1], _pixels[at + 2], _pixels[at + 3]);
    }

    /// <summary>
    /// Writes the picture into a folder and answers the path. The first of each goes beside the goal's own files,
    /// where the owner can open it and the summary can link it.
    /// </summary>
    private string SaveThePicture(string name, string folder)
    {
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
        _tree.WriteDrawList(_list);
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
