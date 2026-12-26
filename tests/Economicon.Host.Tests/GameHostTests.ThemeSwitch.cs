// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Content.Tests;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;
using Economicon.UI.Tests;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Economicon.Host.Tests;

public partial class GameHostTests
{
    /// <summary>
    /// Switching the look and the wording of a hosted game with a table on screen (goal work/m5-themes-text,
    /// T9): the load runs off the frame thread, the frames after it warm the glyphs the new set draws, and
    /// the whole screen - every widget's style and every text it says - changes in one frame. Until that
    /// frame every frame draws the old look and the old wording, so no frame is half of each.
    /// </summary>
    [Test]
    public void Switch_AHostedScreenWithATable_ChangesEveryWidgetInOneFrameAndNoneBefore()
    {
        using var screen = new SwitchedScreen();
        screen.SwitchTo(SwitchedScreen.Pale, "en");
        var pale = screen.WhatIsOnScreen();
        var palePicture = screen.Picture();

        screen.Begin(SwitchedScreen.Deep, "zz");
        var frames = screen.FramesUntilTheScreenChanges();

        Assert.Multiple(() =>
        {
            Assert.That(frames.Changed, Is.GreaterThan(0), "the frame the whole screen changed in");
            Assert.That(
                frames.Before,
                Is.All.EqualTo(pale),
                "every frame of the switch before that one drew the old look and the old wording");
            Assert.That(
                screen.Theme,
                Is.EqualTo(new NamespacedId(SwitchedScreen.Deep)),
                "the theme every widget is styled by");
            Assert.That(screen.Title, Is.EqualTo(SwitchedScreen.DeepTitle), "the label's wording");
            Assert.That(screen.ButtonLabel, Is.EqualTo(SwitchedScreen.DeepCount), "the button's wording");
            Assert.That(screen.Picture(), Is.Not.EqualTo(palePicture), "the picture");
            Assert.That(screen.SwitchFrames, Is.EqualTo(frames.Changed - 1), "the frames the switch took");
        });
    }

    /// <summary>
    /// The glyphs the new set draws are all in the atlas before it is put in use, and warming them threw
    /// none of the glyphs on screen out: a switch that refilled the atlas would blank the picture it is
    /// meant to be hiding behind (goal.md, <i>Risks and unknowns</i>).
    /// </summary>
    [Test]
    public void Switch_WhileTheScreenIsDrawn_WarmsEveryGlyphOfTheNewSetWithoutRefillingTheAtlas()
    {
        using var screen = new SwitchedScreen();
        screen.SwitchTo(SwitchedScreen.Pale, "en");

        screen.Begin(SwitchedScreen.Deep, "zz");
        var frames = screen.FramesUntilTheScreenChanges();

        Assert.Multiple(() =>
        {
            Assert.That(screen.Refills, Is.Zero, "atlas refills, which throw out the glyphs on screen");
            Assert.That(
                screen.GlyphsWarmed,
                Is.EqualTo(screen.GlyphsToWarm),
                "the glyphs the new set draws, all warmed before it was put in use");
            Assert.That(frames.Changed, Is.LessThanOrEqualTo(SwitchedScreen.MostFramesAWarmingTakes));
            Assert.That(
                screen.GlyphsPending,
                Is.Zero,
                "the glyphs the first frame of the new look left out, the table's own cells among them");
        });
    }

    /// <summary>
    /// A hosted screen whose look and wording come from a pack and can be switched while it is drawn: two
    /// themes over a label, a button and a table, two languages, and a font each theme draws its text in.
    /// Everything is loaded through the one content load a game runs, and the frames are pumped by hand.
    /// </summary>
    private sealed class SwitchedScreen : IDisposable
    {
        internal const string Pack = "testpack.look";
        internal const string Pale = "testpack.look:pale";
        internal const string Deep = "testpack.look:deep";

        /// <summary>The wordings the second language has, which is what the screen says after the switch.</summary>
        internal const string DeepTitle = "The whole of what this screen is for, said at length";

        internal const string DeepCount = "The store holds 7 crates of its own";

        /// <summary>How many frames a warming may take before the switch goes ahead without the rest.</summary>
        internal const int MostFramesAWarmingTakes = 60;

        private const int Width = 128;
        private const int Height = 96;
        private const int PixelSize = 8;
        private const int AtlasPageSize = 256;
        private const int GlyphPixelBudget = 16 * 1024;
        private const int MostQuads = 64;
        private const int MostGlyphRuns = 32;
        private const int MostGlyphs = 512;
        private const int LargestFontBytes = 4 * 1024;
        private const int Crates = 7;

        private const int LabelHeight = 12;
        private const int RowHeight = 12;
        private const int TableWidth = 96;

        /// <summary>The most frames a switch may be driven for before the test gives up on it.</summary>
        private const int MostFramesDriven = 240;

        private static readonly object[] TableRows = [new[] { "one", "two" }, new long[] { 3, 1 }];
        private static readonly string[] TableHeaders = ["first", "second"];

        private readonly TestFolder _folder = TestFolder.Create();
        private readonly JsonLinesLog _log = new(Stream.Null, world: 0, LogLevel.Warning);
        private readonly PackSet _packs;
        private readonly GameHost _host;
        private readonly WidgetTree _tree = new();
        private readonly UiDrawList _list = new(
            new DrawQuad[MostQuads], new DrawGlyphRun[MostGlyphRuns], new LaidOutGlyph[MostGlyphs]);

        private readonly byte[] _pixels = new byte[Width * Height * OffscreenTarget.BytesPerPixel];
        private readonly FontLibrary _fonts;
        private readonly GlyphSupply _glyphs;
        private readonly TextLibrary _texts;
        private readonly PresentationContent _content;
        private readonly PresentationSwitch _switching;
        private readonly StockView _view;
        private readonly BoundValues<StockView> _bound;
        private readonly TextWidget _title;
        private readonly ButtonWidget _button;

        private ThreadOfItsOwn? _loading;
        private TextDrawer? _text;
        private UiDrawer? _drawer;
        private PresentationSet? _drawnWith;
        private int _font = PackFontResult.NoFont;

        internal SwitchedScreen()
        {
            _packs = PackSet.Open([TestPacks.PackAt(
                _folder,
                Pack,
                null,
                ("defs/themes.json", LookDefs),
                ("defs/texts.json", WordingDefs),
                ($"{FontLibrary.FontFolder}/{Pack}/body.ttf", "boxfont 2"),
                ($"{FontLibrary.FontFolder}/{Pack}/display.ttf", "boxfont 4"))]);
            Assert.That(_packs.Errors, Is.Empty);
            var themes = new ThemeLibrary();
            _texts = new TextLibrary(_log.CreateLogger("engine:text"));
            var load = ContentLoad.Of(
                _packs,
                ModuleDefTypes.Of(new ThemeModule()),
                new RuleValueCatalogue([]),
                themes.Load,
                _texts.Load);
            Assert.That(load.Errors, Is.Empty);

            _fonts = new FontLibrary(BoxFontFile.Read, LargestFontBytes, _log.CreateLogger("engine:text"));
            _content = new PresentationContent(themes, _fonts, _packs.Lookup, NoIconIsAsked);
            var faults = new List<ContentError>();
            Assert.That(_content.RegisterTheFontsTheStylesName(faults), Is.EqualTo(2));
            Assert.That(faults, Is.Empty);
            new ThreadOfItsOwn(() => _fonts.Load()).Join();

            _host = new GameHost(
                _log,
                new RendererSettings(2, MostQuads + MostGlyphs, RendererSettings.DefaultUploadBytesPerFrame),
                Width,
                Height);
            try
            {
                _glyphs = new GlyphSupply(
                    new GlyphAtlas(AtlasPageSize, pageCount: 1, padding: 1),
                    _fonts,
                    GlyphPixelBudget,
                    _log.CreateLogger("engine:text"));
                _switching = new PresentationSwitch(
                    _texts,
                    _fonts,
                    _glyphs,
                    MostFramesAWarmingTakes,
                    _log.CreateLogger("engine:ui"),
                    work => _loading = new ThreadOfItsOwn(work));
                _view = new StockView(_host, new NamespacedId("testpack.look:order")) { Crates = Crates };
                _bound = new BoundValues<StockView>(_view);
                (_title, _button) = BuildTheScreen();
                _host.OpenView(new NamespacedId("testpack.look:screen"), Draw);
            }
            catch
            {
                _host.Dispose();
                throw;
            }
        }

        /// <summary>The theme every widget of the screen is styled by, as the last frame drew it.</summary>
        internal NamespacedId Theme => _tree.Theme.Theme;

        internal string Title => _title.Text;

        internal string ButtonLabel => _button.Label.Text;

        internal int SwitchFrames => _switching.FramesTaken;

        internal int GlyphsToWarm => _switching.GlyphsToWarm;

        internal int GlyphsWarmed => _switching.GlyphsWarmed;

        /// <summary>How many glyphs the last frame drew without, because they were not on the GPU yet.</summary>
        internal int GlyphsPending => _text!.Report.GlyphsPending;

        internal int Refills => _switching.Refills;

        private static string LookDefs => $$"""
            [
              { "type": "engine:ui-theme", "id": "{{Pale}}" },
              { "type": "engine:ui-theme", "id": "{{Deep}}" },
              {{StyleOf(Pale, "pale-text", "engine:text", "#f0f0f0", "#ffffff", "#1b1b1b", "body")}},
              {{StyleOf(Pale, "pale-button", "engine:button", "#f0f0f0", "#ffffff", "#1b1b1b", "body")}},
              {{StyleOf(Pale, "pale-table", "engine:table", "#f0f0f0", "#ffffff", "#1b1b1b", "body")}},
              {{StyleOf(Deep, "deep-text", "engine:text", "#101010", "#202020", "#e6e6e6", "display")}},
              {{StyleOf(Deep, "deep-button", "engine:button", "#101010", "#202020", "#e6e6e6", "display")}},
              {{StyleOf(Deep, "deep-table", "engine:table", "#101010", "#202020", "#e6e6e6", "display")}}
            ]
            """;

        private static string WordingDefs => $$"""
            [
              { "type": "engine:ui-language", "id": "{{Pack}}:english", "code": "en", "isDefault": true },
              { "type": "engine:ui-language", "id": "{{Pack}}:long-words", "code": "zz", "isDefault": false },
              {{Wording("title", "en", "This screen")}},
              {{Wording("title", "zz", "The whole of what this screen is for, said at length")}},
              {{Wording("count", "en", "{Crates} crates")}},
              {{Wording("count", "zz", "The store holds {Crates} crates of its own")}}
            ]
            """;

        public void Dispose()
        {
            _loading?.Join();
            FinishThePageUploads();

            // The atlas pages are the host's renderer's textures, so they go before the host that owns it.
            _text?.Dispose();
            _host.Dispose();
            _packs.Dispose();
            _log.Dispose();
            _folder.Dispose();
        }

        /// <summary>Switches to that look and wording and drives frames until the screen shows it.</summary>
        internal void SwitchTo(string theme, string language)
        {
            Begin(theme, language);
            Assert.That(
                FramesUntilTheScreenChanges().Changed,
                Is.GreaterThan(0),
                FormattableString.Invariant($"the screen never took '{theme}' in '{language}'"));
        }

        /// <summary>Starts the switch and waits for the load it runs off the frame thread.</summary>
        internal void Begin(string theme, string language)
        {
            _switching.Begin(_content.Switching(new NamespacedId(theme), language), UiScale.One, _tree);
            Assert.That(_switching.State, Is.Not.EqualTo(SwitchState.Refused));
        }

        /// <summary>
        /// Drives frames until the screen draws something other than what it drew before the switch, and
        /// answers which frame that was and what every frame before it drew. The frame the screen changed in
        /// is the one frame the whole set reached it, so a mixed picture would show as a frame before it
        /// that is neither the old screen nor the new one.
        /// </summary>
        internal (int Changed, List<(NamespacedId Theme, string Title, string Button)> Before)
            FramesUntilTheScreenChanges()
        {
            var before = WhatIsOnScreen();
            var drawn = new List<(NamespacedId, string, string)>();
            for (var frame = 1; frame <= MostFramesDriven; frame++)
            {
                Frame();
                if (WhatIsOnScreen() != before)
                {
                    return (frame, drawn);
                }

                drawn.Add(WhatIsOnScreen());
            }

            return (0, drawn);
        }

        /// <summary>The look and the wording the screen is drawn in, as a frame left them.</summary>
        internal (NamespacedId Theme, string Title, string Button) WhatIsOnScreen() =>
            (Theme, Title, ButtonLabel);

        /// <summary>The picture of the last frame, for a test that compares what was drawn.</summary>
        internal byte[] Picture() => [.. _pixels];

        // One style of one theme, with the colours and the font that theme draws every kind in: these
        // scenes are about a whole set arriving at once, so the kinds differ only in what the engine's own
        // widgets read.
        private static string StyleOf(
            string theme, string name, string widget, string background, string surface,
            string foreground, string font) => $$"""
            {
              "type": "engine:ui-style", "id": "{{Pack}}:{{name}}",
              "theme": "{{theme}}", "widget": "{{widget}}",
              "background": "{{background}}", "surface": "{{surface}}", "foreground": "{{foreground}}",
              "accent": "{{surface}}", "hoveredSurface": "{{surface}}",
              "font": "{{Pack}}:{{font}}", "fontSize": { "pixels": {{PixelSize}} }
            }
            """;

        private static string Wording(string text, string language, string value) => $$"""
            {
              "type": "engine:ui-text", "id": "{{Pack}}:{{text}}.{{language}}",
              "text": "{{Pack}}:{{text}}", "language": "{{language}}", "value": "{{value}}"
            }
            """;

        // Nothing these themes style names an icon, so being asked for one would mean a style named one.
        private static ArtTexture NoIconIsAsked(NamespacedId icon) =>
            throw new InvalidOperationException($"No texture should have been asked for, and '{icon}' was.");

        private (TextWidget Title, ButtonWidget Button) BuildTheScreen()
        {
            var face = TheFaceOfTheFirstFont();
            _tree.SetLayout(
                WidgetTree.Root, new WidgetLayout { Padding = new Padding(4, 4, 4, 4), Gap = 4 });
            var title = new TextWidget(string.Empty, face, PixelSize);
            _tree.Add(
                WidgetTree.Root, _tree.KindFor(WidgetTree.Text), new WidgetLayout { Height = LabelHeight },
                title);
            var button = new ButtonWidget(string.Empty, face, PixelSize);
            _tree.Add(
                WidgetTree.Root, _tree.KindFor(WidgetTree.Button), new WidgetLayout { Height = LabelHeight },
                button);
            _tree.Add(
                WidgetTree.Root,
                _tree.KindFor(WidgetTree.Table),
                new WidgetLayout { Width = TableWidth, Height = 3 * RowHeight },
                new TableWidget(
                    new WrittenRows(TableRows), [48, 48], RowHeight, face, PixelSize, TableHeaders));

            _bound.Says(title, _texts, new NamespacedId($"{Pack}:title"));
            _bound.Says(button.Label, _texts, new NamespacedId($"{Pack}:count"));
            _bound.Fills(button.Label, "Crates", _view.Whole);
            _tree.LayOut(Width, Height);
            return (title, button);
        }

        // The face the pack's first font was read into, which is what the widgets lay their text out with
        // until a theme says which font each of them draws in.
        private IFontFace TheFaceOfTheFirstFont() =>
            _fonts.TryFace(0, out var face)
                ? face!
                : throw new InvalidOperationException("The pack's first font could not be read.");

        // One frame of the whole screen, as a game draws one: take the set the switch has put in use, lay
        // the screen out, write its draw list, draw it, and then move the switch along, which is where the
        // frame's own glyphs have already been asked for (PresentationSwitch.Advance).
        private void Draw(ViewFrame frame)
        {
            _text ??= new TextDrawer(frame.Renderer, _glyphs);
            _drawer ??= new UiDrawer(frame.Renderer, _text);
            frame.Renderer.UseCamera(RenderPass.Ui, OrthographicCamera.OverPixels(Width, Height));
            _text.StartFrame();
            TakeWhateverSetIsInUse();
            _tree.LayOut(Width, Height);
            _list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
            _tree.WriteDrawList(_list);
            if (_font != PackFontResult.NoFont)
            {
                _drawer.Draw(_list, UiScale.One, _font);
            }

            _switching.Advance();
        }

        // What a game writes to put a new look and wording on screen: one comparison a frame, and when the
        // switch has published a set the screen is not drawn in, every widget's style is resolved again and
        // every text it says is filled again, both before this frame draws anything.
        private void TakeWhateverSetIsInUse()
        {
            if (_switching.InUse is not { } set || ReferenceEquals(set, _drawnWith))
            {
                return;
            }

            _drawnWith = set;
            _font = set.Art.FontOf(set.Theme.StyleOf(WidgetTree.Text, null));
            Assert.That(_fonts.TryFace(_font, out var face), Is.True, "the font the new look is drawn in");
            _tree.Restyle(set.Theme, face!);
            _bound.Reword();
        }

        // A page texture still carrying rows refuses to be disposed, and only a frame carries them.
        private void FinishThePageUploads()
        {
            for (var frame = 0;
                frame < MostFramesDriven && _text is { Report.PagesWaitingForTheGpu: > 0 };
                frame++)
            {
                Frame();
            }
        }

        private void Frame()
        {
            _loading?.Join();
            _loading = null;
            _host.NextFrame(new Rgba(0, 0, 0, 255));
            _host.WaitForFrame();
            new ThreadOfItsOwn(() => _text?.SendGlyphsToTheGpu()).Join();
            _host.ReadPixels(_pixels);
        }
    }
}
