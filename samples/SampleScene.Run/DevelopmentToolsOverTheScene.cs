// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using Economicon.Content;
using Economicon.Core;
using Economicon.DevTools;
using Economicon.Host;
using Economicon.Sim;
using Economicon.UI;
using SampleBasePack;
using SampleScene.Presentation;

namespace SampleScene.Run;

/// <summary>
/// The engine's development tools over the sample's scene, which is the whole of what a game's own program
/// writes to have them: the two packs their screens and their keys come out of added to the load order, the
/// tools handed to the host as its interface step, and one more view that draws their widget tree over
/// whatever the scene drew. This file is compiled only into a development build of the sample
/// (<c>EconomiconDevelopmentTools</c> in the project file), so a release build of the same program has
/// neither this composition nor the assembly it reaches (work/m5-devtools-console/progress.md, T6).
/// </summary>
/// <remarks>
/// The tools lay themselves out and work their own keyboard and pointer (<see cref="DevelopmentTools"/>), so
/// all that is left here is drawing: a text drawer and a glyph atlas of their own, separate from the scene's,
/// because the console holds far more text than a tick's digits and an atlas is sized for what is written
/// into it.
/// </remarks>
internal sealed class DevelopmentToolsOverTheScene : IDisposable
{
    /// <summary>How tall the tools' text is drawn, in logical pixels.</summary>
    internal const int PixelSize = 13;

    /// <summary>The one line the sample's console runs, which orders the command its own module registered.</summary>
    internal const string TheLineItRuns = "recolour";

    /// <summary>What a line this sample has no entry for is answered with.</summary>
    internal const string TheReasonALineIsRefused =
        "the sample's console runs 'recolour' and nothing else: its world is advanced on a thread of its own, "
        + "so nothing here may read it.";

    /// <summary>What the console answers a line it ordered the recolour for.</summary>
    internal const string TheAnswerToTheLineItRuns = "the sample's figures will be recoloured at the next tick.";

    // How much the tools' drawing may hold in one frame. The console's transcript is the largest of it: two
    // dozen lines of up to the characters a typed line holds, every one of them a glyph of its own.
    private const int MostQuads = 1024;
    private const int MostGlyphRuns = 512;
    private const int MostGlyphs = 32 * 1024;

    // How wide and tall one page of the tools' glyph atlas is, in pixels, and how many pages it has: room for
    // every character of the console and the panel at PixelSize, with the pages the engine's own screens use.
    private const int AtlasPageSize = 1024;
    private const int AtlasPages = 2;

    // How much glyph coverage one pass of the loading thread may rasterize, in pixels. Larger than the
    // scene's, because a screen of text arrives at once where a tick is a handful of digits.
    private const int GlyphPixelsPerPass = 256 * 1024;

#if ECONOMICON_ZONES
    /// <summary>
    /// What a frame of this run has to pass to be a hitch: twice the 6.9 ms a frame has at 144 fps, which is
    /// the "no frame over" half of the goal's own budget (work/m5-inspector-profiler/goal.md,
    /// <i>Performance</i>). A development build watches for them; a shipped one compiles the zones out and
    /// shows system timing alone.
    /// </summary>
    private const double TheHitchBudgetMilliseconds = 13.9;
#endif

    private readonly GameHost _host;
    private readonly ToolsScreen _screen;
    private readonly SampleTunables _tunables;
    private readonly DevelopmentTools _tools;
    private readonly GlyphSupply _glyphs;
    private readonly int _font;
    private readonly UiDrawList _list = new(
        new DrawQuad[MostQuads], new DrawGlyphRun[MostGlyphRuns], new LaidOutGlyph[MostGlyphs]);

    private TextDrawer? _text;
    private UiDrawer? _drawer;

    private DevelopmentToolsOverTheScene(
        GameHost host,
        ToolsScreen screen,
        SampleTunables tunables,
        GlyphSupply glyphs,
        int font,
        IFontFace face)
    {
        _host = host;
        _screen = screen;
        _tunables = tunables;
        _glyphs = glyphs;
        _font = font;
        _tools = new DevelopmentTools(screen, host, face, PixelSize);
    }

    /// <summary>
    /// The view the tools are drawn as, which is registered after the scene's so that their widgets land over
    /// its figures.
    /// </summary>
    internal static NamespacedId View => new("economicon.devtools:over-the-scene");

    /// <summary>
    /// The pack folders a development build adds to its load order: the tools' own, which travels beside the
    /// assembly, and the engine's interface pack, whose bindings are the keys a screen is navigated and a
    /// field is edited with.
    /// </summary>
    internal static ImmutableArray<string> ThePacksItAdds =>
        [ToolsScreen.PackFolder, Path.Combine(AppContext.BaseDirectory, "packs", "economicon.ui")];

    /// <summary>What those packs call themselves, which is how a load order names them.</summary>
    internal static ImmutableArray<string> ThePackIdsItAdds => ["economicon.devtools", "economicon.ui"];

    /// <summary>
    /// The def types those packs are read against, registered by whoever draws the screens exactly as the
    /// scene's own look is (<see cref="SampleLookModule"/>): the tools bring a pack, not code that reads one.
    /// </summary>
    internal static IModule TheDefTypesItNeeds => new ToolsDefsModule();

    /// <summary>How many sprites one frame of the tools may put on the GPU, on top of the scene's own.</summary>
    internal static int MostSpritesAFrame => MostQuads + MostGlyphs;

    /// <summary>What the last frame drew of the tools, which is how a run reports them with no window open.</summary>
    internal ToolsDrawn Drawn { get; private set; }

    /// <summary>
    /// What the tunables panel lists: every tunable of the run's own world with its type, range and value,
    /// one to a line. A run reports it, so an agent reads the panel without a window being opened
    /// (.claude/rules/visibility.md).
    /// </summary>
    internal string TunablesListed => _tunables.Listing;

    /// <summary>Whether the tools are open over the scene right now.</summary>
    internal bool AreOpen => _screen.IsOpen;

    /// <summary>
    /// Whether every glyph the tools have asked for has been drawn, which is what a picture of them waits
    /// for. Closed tools are ready, there being nothing of them to draw.
    /// </summary>
    internal bool Ready =>
        !_screen.IsOpen
        || (_text is { } text && text.Report is { GlyphsPending: 0, PagesWaitingForTheGpu: 0 } report
            && report.GlyphsDrawn > 0);

    /// <summary>
    /// Builds the tools over <paramref name="host"/> out of the screens and the theme the load published,
    /// hands them to it as its interface step, and answers the composition the caller disposes and then
    /// draws with <see cref="DrawOverWhateverIsShowing"/>. The font is the one the sample's own packs ship,
    /// read again for the tools' own atlas.
    /// </summary>
    /// <exception cref="InvalidOperationException">The sample's packs hold no font to draw the tools in.</exception>
    internal static DevelopmentToolsOverTheScene Over(
        GameHost host, PackSet packs, JsonLinesLog log, ScreenLibrary screens, ThemeLibrary themes)
    {
        var fonts = new FontLibrary(
            TrueTypeFonts.Read, SampleSceneRun.LargestFontBytes, log.CreateLogger("engine:text"));
        var registered = fonts.RegisterFromPacks(packs.Lookup, SceneView.TickFont);
        if (registered.Error is { } error)
        {
            throw new InvalidOperationException($"The tools' font could not be found in the packs: {error}.");
        }

        SceneLoadingThread.Once(() => fonts.Load());
        if (!fonts.TryFace(registered.Font, out var face))
        {
            throw new InvalidOperationException("The tools' font was registered but never read.");
        }

        var tunables = new SampleTunables(() => host.Commands);
        var screen = new ToolsScreen(
            screens, themes, new TimeControls(host), TheConsole(host), tunables.Change,
            new StateQueries(host));
        var tools = new DevelopmentToolsOverTheScene(
            host,
            screen,
            tunables,
            new GlyphSupply(
                new GlyphAtlas(AtlasPageSize, AtlasPages, padding: 1),
                fonts,
                GlyphPixelsPerPass,
                log.CreateLogger("engine:text")),
            registered.Font,
            face);
        host.InputStep = tools._tools.WhatTheToolsTook;
#if ECONOMICON_ZONES
        // A development build watches its own frames: one over the budget keeps the zones it was in and the
        // profiler panel lists them, with no switch for the developer to find. Compiled out of a shipped
        // build with the zones themselves (quality/Economicon.props, design section 9).
        host.Profiler = new Profiler(TimeProvider.System, CapturedHitches.ZonesAHitch);
        host.CaptureHitchesOver(TimeSpan.FromMilliseconds(TheHitchBudgetMilliseconds));
#endif
        return tools;
    }

    /// <summary>
    /// Reads into the panel every tunable <paramref name="world"/>'s modules registered. Called where the
    /// world is built, which is before the thread that advances it is started, so nothing here ever reads a
    /// running world.
    /// </summary>
    internal void ReadTheTunablesOf(World world) => _tunables.ReadFrom(world);

    /// <summary>
    /// Draws the tools over whatever <paramref name="host"/> is already showing. Called after the game's own
    /// views are open: a pass is given its camera by the first view that draws into it, and the tools draw
    /// into the one the scene's own overlays go in.
    /// </summary>
    internal void DrawOverWhateverIsShowing(GameHost host) => host.OpenView(View, this.Draw);

    /// <summary>
    /// Registers the tools' view model, which the load that reads their pack checks every binding of their
    /// layout files against. Called before that load, as the tools ask.
    /// </summary>
    internal static void RegisterTheViewModel(ViewModelTypes views) => ToolsScreen.RegisterTheViewModel(views);

    /// <summary>
    /// Rasterizes the glyphs the tools' frames asked for and carries the atlas pages to the GPU, answering
    /// how many were rasterized. Heavy one-off work, so a caller runs it on a thread of its own and never on
    /// the thread that draws; nothing to do until the first frame has built the drawer.
    /// </summary>
    internal int SendGlyphsToTheGpu() => _text?.SendGlyphsToTheGpu() ?? 0;

    /// <summary>
    /// Lets the atlas pages the tools' text drew from go. They are the host's renderer's textures, so this
    /// happens before the host that owns it is disposed.
    /// </summary>
    public void Dispose() => _text?.Dispose();

    // The sample's own console: the one command its module registered, ordered through the same mapping the
    // key bound to it goes through, so a line typed into the tools and a press of that key reach the world
    // the same way. A run's world is advanced on a thread of its own, so nothing here reads it and no line
    // asks it anything; a game that serves control hands the tools the registry its serve runs lines through.
    private static ConsoleRun TheConsole(GameHost host) =>
        (line, answer) =>
        {
            if (!line.SequenceEqual(TheLineItRuns))
            {
                return Written(TheReasonALineIsRefused, answer);
            }

            host.Commands.Submit(SampleSceneModule.Recolour);
            return Written(TheAnswerToTheLineItRuns, answer);
        };

    // One answer written where the tools asked for it, cut to the room they gave. The answers are all lines
    // this type already holds, so a frame that runs one allocates nothing.
    private static int Written(ReadOnlySpan<char> shown, Span<char> answer)
    {
        var written = shown[..Math.Min(shown.Length, answer.Length)];
        written.CopyTo(answer);
        return written.Length;
    }

    // One frame of the tools: what moved written into their widgets, their draw list written and drawn over
    // whatever the scene put in the frame. The tools lay themselves out in the host's interface step, before
    // this runs, so a click reported there was tested against the boxes this frame draws. The pass's camera
    // is the scene's: a pass takes one camera per frame and the scene's view set it over the target's pixels
    // before this view was reached.
    private void Draw(ViewFrame frame)
    {
        if (!_screen.IsOpen)
        {
            this.Drawn = default;
            return;
        }

        _text ??= new TextDrawer(frame.Renderer, _glyphs);
        _drawer ??= new UiDrawer(frame.Renderer, _text);
        _text.StartFrame();

        // Told again every frame, so a set taken at a click shows in the listing on the next one. The
        // listing is one string the tunables hold, so telling the panel what it already says costs nothing.
        _screen.ListTheTunables(_tunables.Listing);
        _ = _screen.Refresh(_host.Tick);
        _list.StartFrame(_screen.Tree.RectangleOf(WidgetTree.Root));
        _screen.Tree.WriteDrawList(_list);
        _drawer.Draw(_list, UiScale.One, _font);
        this.Drawn = new ToolsDrawn(_list.Quads.Length, _list.Glyphs.Length);
    }
}
