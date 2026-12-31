// SPDX-License-Identifier: AGPL-3.0-only

using System.Buffers;
using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Unicode;
using Mercator.Content;
using Mercator.Core;
using Mercator.DevTools;
using Mercator.Host;
using Mercator.HotReload;
using Mercator.Persistence;
using Mercator.Platform;
using Mercator.Samples;
using Mercator.Sim;
using Mercator.UI;
using SampleBasePack;
using SampleScene.Presentation;

namespace SampleScene.Run;

/// <summary>
/// The engine's development tools over the sample's scene, which is the whole of what a game's own program
/// writes to have them: the two packs their screens and their keys come out of added to the load order, the
/// tools handed to the host as its interface step, and one more view that draws their widget tree over
/// whatever the scene drew. This file is compiled only into a development build of the sample
/// (<c>MercatorDevelopmentTools</c> in the project file), so a release build of the same program has
/// neither this composition nor the assembly it reaches (work/m5-devtools-console/progress.md, T6).
/// </summary>
/// <remarks>
/// The tools lay themselves out and work their own keyboard and pointer (<see cref="DevelopmentTools"/>), so
/// all that is left here is drawing: a text drawer and a glyph atlas of their own, separate from the scene's,
/// because the console holds far more text than a tick's digits and an atlas is sized for what is written
/// into it.
/// <para>
/// Every member below whose body names a type of the tools or of the reload driver is marked never to be
/// inlined, the way <c>GameHost.Audio.cs</c> keeps SDL's device out of the frame of a host making no sound.
/// A run with the mode off calls none of them, but the compiler of a release build inlined three of them
/// into the bodies that decide whether to call them, and the assembly was loaded when those were compiled
/// (work/m5-mod-dev-mode/progress.md, T9). Debug kept them as calls, so this showed only in release.
/// </para>
/// </remarks>
internal sealed class DevelopmentToolsOverTheScene : IDisposable
{
    /// <summary>How tall the tools' text is drawn, in logical pixels.</summary>
    internal const int PixelSize = 13;

    /// <summary>The line the sample's console runs to order the command its own module registered.</summary>
    internal const string TheLineItRuns = "recolour";

    /// <summary>
    /// What a line this sample has no entry for is answered with. Under the characters one line of the
    /// transcript holds (<see cref="ToolsScreen.MostCharactersALineHolds"/>), which a longer reason is cut to.
    /// </summary>
    internal const string TheReasonALineIsRefused =
        "the sample's console runs 'recolour' and the methods of this run a frame can answer: its world is "
        + "advanced on a thread of its own and this console runs inside a frame, so a line that would read a "
        + "store or draw is refused rather than raced.";

    /// <summary>What the console answers a line it ordered the recolour for.</summary>
    internal const string TheAnswerToTheLineItRuns = "the sample's figures will be recoloured at the next tick.";

    // How much the tools' drawing may hold in one frame. The console's transcript is the largest of it: two
    // dozen lines of up to the characters a typed line holds, every one of them a glyph of its own.
    private const int MostQuads = 1024;
    private const int MostGlyphRuns = 512;
    private const int MostGlyphs = 32 * 1024;

    // And how many lines, with the points they hold between them: the plots are the only tool that draws a
    // line, one series for each plot their pack declares, and a plot's series is the samples it reads of it
    // reduced to a point a pixel column (StateQueries.SamplesAPlotReads). A chart handed a list with no room
    // for its line throws rather than drawing less of it (LineChartWidget.ThrowIfTheListHasNoRoom), which
    // took the whole run down on the first plot a developer added (work/m5-acceptance/progress.md, T4).
    private const int MostLines = ToolsScreen.MostPlots;
    private const int MostLinePoints = ToolsScreen.MostPlots * StateQueries.SamplesAPlotReads;

    // How wide and tall one page of the tools' glyph atlas is, in pixels, and how many pages it has: room for
    // every character of the console and the panel at PixelSize, with the pages the engine's own screens use.
    private const int AtlasPageSize = 1024;
    private const int AtlasPages = 2;

    // How many of the run's reloads the driver holds at once, which is what a reader of the run can page
    // through. A modder who edits all day reads the latest page and the count of the rest.
    private const int MostReloadsHeld = 32;

    /// <summary>The slot the host's own orders come from, which is the one player of a sample run.</summary>
    private const int ThePlayersSlot = 0;

    // How much glyph coverage one pass of the loading thread may rasterize, in pixels. Larger than the
    // scene's, because a screen of text arrives at once where a tick is a handful of digits.
    private const int GlyphPixelsPerPass = 256 * 1024;

    // A property and not a static field: a presentation assembly keeps no static state of its own, so
    // that two runs in one process never share any (PresentationArchitectureTests).
    private static NamespacedId TheReloadCommand => new(ContentReloads.CommandType);

    private readonly GameHost _host;
    private readonly ToolsScreen _screen;
    private readonly ConsoleOverTheRun _console;
    private readonly SampleTunables _tunables;
    private readonly JsonLinesLog _log;
    private readonly IReadOnlyList<string> _roots;
    private readonly IModule[] _modules;
    private readonly ImmutableArray<string> _loadOrder;
    private readonly DevelopmentTools _tools;
    private readonly GlyphSupply _glyphs;
    private readonly int _font;
    private readonly UiDrawList _list = new(
        new DrawQuad[MostQuads],
        new DrawGlyphRun[MostGlyphRuns],
        new LaidOutGlyph[MostGlyphs],
        new DrawPolyline[MostLines],
        new Vector2[MostLinePoints]);

    private readonly PresentationReloadOverTheScene _saves;
    private readonly ScreenReads _reads = new();

    private TextDrawer? _text;
    private UiDrawer? _drawer;
    private PackReloads? _reloads;
    private bool _drewItsLastFrame;

    private DevelopmentToolsOverTheScene(
        GameHost host,
        ToolsScreen screen,
        ConsoleOverTheRun console,
        SampleTunables tunables,
        GlyphSupply glyphs,
        int font,
        IFontFace face,
        JsonLinesLog log,
        IReadOnlyList<string> roots,
        IModule[] modules,
        ImmutableArray<string> loadOrder,
        ScreenLibrary screens,
        ThemeLibrary themes,
        TextLibrary texts,
        FontLibrary fonts)
    {
        _host = host;
        _screen = screen;
        _console = console;
        _tunables = tunables;
        _glyphs = glyphs;
        _font = font;
        _log = log;
        _roots = roots;
        _modules = modules;
        _loadOrder = loadOrder;
        _tools = new DevelopmentTools(screen, host, face, PixelSize);
        _saves = PresentationReloadOverTheScene.Over(
            screen, face, PixelSize, roots, loadOrder, modules, screens, themes, texts, fonts, glyphs, log);
    }

    /// <summary>
    /// The view the tools are drawn as, which is registered after the scene's so that their widgets land over
    /// its figures.
    /// </summary>
    internal static NamespacedId View => new("mercator.devtools:over-the-scene");

    /// <summary>
    /// The pack folders a development build adds to its load order: the tools' own, which travels beside the
    /// assembly, and the engine's interface pack, whose bindings are the keys a screen is navigated and a
    /// field is edited with.
    /// </summary>
    internal static ImmutableArray<string> ThePacksItAdds
    {
        // Never inlined: this body names the tools' own screen, and a release build put it inside
        // SampleSceneRun.ThePacksTheToolsAdd, which every run compiles whether the mode is on or off.
        [MethodImpl(MethodImplOptions.NoInlining)]
        get => [ToolsScreen.PackFolder, Path.Combine(AppContext.BaseDirectory, "packs", "mercator.ui")];
    }

    /// <summary>What those packs call themselves, which is how a load order names them.</summary>
    internal static ImmutableArray<string> ThePackIdsItAdds => ["mercator.devtools", "mercator.ui"];

    /// <summary>How many sprites one frame of the tools may put on the GPU, on top of the scene's own.</summary>
    internal static int MostSpritesAFrame => MostQuads + MostGlyphs;

    /// <summary>What the last frame drew of the tools, which is how a run reports them with no window open.</summary>
    internal ToolsDrawn Drawn { get; private set; }

    /// <summary>
    /// What the reloads of the run's pack folders came to, which is how a run reports them with no window
    /// open: nothing at all before the world is built, there being no folder watched until then.
    /// </summary>
    internal ReloadsSeen Reloads => _reloads is { } reloads
        ? new ReloadsSeen(reloads.Recorded, reloads.WhyTheWorldKeptItsContent, TheSavesReport(_saves.Reload))
        : default;

    /// <summary>
    /// What the saves in those pack folders came to: how many were seen, how many reads they started, how
    /// many reached the screen and what the last refused read reported. A run reports it, so an agent reads
    /// a modder's edit arriving without a window being opened (.claude/rules/visibility.md).
    /// </summary>
    internal PresentationReload Saves => _saves.Reload;

    /// <summary>
    /// How a client of this run reads the tools' screen as a widget tree and drives it by widget ID, or
    /// null while they are closed, there being no screen of theirs to read. The reads are of whatever tree
    /// is on view at the frame they are served at, so a screen built again out of a saved layout is read as
    /// it stands.
    /// </summary>
    internal ScreenReads? ReadsWhileTheToolsAreOpen => _screen.IsOpen ? _reads : null;

    /// <summary>
    /// When the frame being served is, on the clock the tools' own frames are timed by, so a click a client
    /// asks for rests the hover where a real press of the pointer would.
    /// </summary>
    internal long AtMilliseconds => _tools.AtMilliseconds;

    /// <summary>
    /// What the tunables panel lists: every tunable of the run's own world with its type, range and value,
    /// one to a line. A run reports it, so an agent reads the panel without a window being opened
    /// (.claude/rules/visibility.md).
    /// </summary>
    internal string TunablesListed => _tunables.Listing;

    /// <summary>Whether the tools are open over the scene right now.</summary>
    internal bool AreOpen => _screen.IsOpen;

    /// <summary>
    /// How many of the atlas pages the tools' text drew from still carry a write no frame has submitted.
    /// A run's teardown draws on until this is nothing: the pages are the renderer's textures, and one
    /// given up while a write of it is in flight refuses to be let go
    /// (<c>SampleSceneRun.TheLastGlyphsLanded</c>).
    /// </summary>
    internal int PagesWaitingForTheGpu => _text?.Report.PagesWaitingForTheGpu ?? 0;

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
    /// and answers the composition the caller disposes, hands to the host as its interface step and then
    /// draws with <see cref="DrawOverWhateverIsShowing"/>. The font is the one the sample's own packs ship,
    /// read again for the tools' own atlas. <c>scrubbed</c> is the recording this run is scrubbing, which
    /// the panel opens, jumps in and reads where it stands, or null for a run that scrubs none and whose
    /// panel says so.
    /// </summary>
    /// <exception cref="InvalidOperationException">The sample's packs hold no font to draw the tools in.</exception>
    internal static DevelopmentToolsOverTheScene Over(
        GameHost host,
        PackSet packs,
        IReadOnlyList<string> roots,
        IModule[] modules,
        ImmutableArray<string> loadOrder,
        JsonLinesLog log,
        ScreenLibrary screens,
        ThemeLibrary themes,
        TextLibrary texts,
        TheRecordingTheSampleScrubs? scrubbed)
    {
        var fonts = new FontLibrary(
            TrueTypeFonts.Read, SampleSceneRun.LargestFontBytes, log.CreateLogger("engine:text"));
        var registered = fonts.RegisterFromPacks(packs.Lookup, SceneView.TickFont);
        if (registered.Error is { } error)
        {
            throw new InvalidOperationException($"The tools' font could not be found in the packs: {error}.");
        }

        GlyphWorkThread.Once(() => fonts.Load());
        if (!fonts.TryFace(registered.Font, out var face))
        {
            throw new InvalidOperationException("The tools' font was registered but never read.");
        }

        var tunables = new SampleTunables(() => host.Commands);
        var console = new ConsoleOverTheRun(host);
        var screen = new ToolsScreen(
            screens, themes, new TimeControls(host), console.Run, tunables.Change,
            new StateQueries(host), scrubbing: TheScrubbingOf(scrubbed));
        var tools = new DevelopmentToolsOverTheScene(
            host,
            screen,
            console,
            tunables,
            new GlyphSupply(
                new GlyphAtlas(AtlasPageSize, AtlasPages, padding: 1),
                fonts,
                GlyphPixelsPerPass,
                log.CreateLogger("engine:text")),
            registered.Font,
            face,
            log,
            roots,
            modules,
            loadOrder,
            screens,
            themes,
            texts,
            fonts);
        return tools;
    }

    /// <summary>
    /// The one step a game's program takes into the tools while its world is built, which is before the
    /// thread that advances it is started, so nothing here ever reads a running world: the panel reads every
    /// tunable the world's modules registered, and the engine's reload driver goes over the pack folders
    /// that world's content was read from. Answers the step the simulation thread runs after every tick
    /// that closed, or null where there is no folder to watch.
    /// </summary>
    /// <param name="world">The world just built, whose content a reload of those folders swaps.</param>
    /// <param name="submit">
    /// How an order reaches that world's session, which is the session's own <c>Submit</c>: the command
    /// that puts a staged candidate in use is submitted from the thread that advances the world, between
    /// two ticks, so the swap lands at the start of the next tick and never inside one.
    /// </param>
    internal Action<long>? WhileTheWorldIsBuilt(World world, SubmitOrder submit)
    {
        ArgumentNullException.ThrowIfNull(submit);
        _tunables.ReadFrom(world);
        _reloads = PackReloads.Over(world, _log, _roots, _modules, MostReloadsHeld, _loadOrder);
        return _reloads is { } reloads ? _ => TheReloadOf(reloads, submit) : null;
    }

    /// <summary>
    /// Tells the console which methods of this run's own control API it may run, which a program serving
    /// control hands it once the run is being driven. Only the ones a frame can answer are handed over: the
    /// console runs inside the frame it is drawn in, so a line that would read a store the simulation thread
    /// owns, or wait for a frame of its own, is refused instead (work/m5-acceptance/questions.md, A4).
    /// </summary>
    /// <param name="methods">The run's methods, each with the name a typed line calls it by.</param>
    internal void RunsTheseFromItsConsole(IReadOnlyList<(string Name, ControlMethod Method)> methods) =>
        _console.Runs(methods);

    /// <summary>
    /// The one step a game in mod-development mode takes every frame: whatever a modder saved in its pack
    /// folders is taken, the read it is waiting for started, and the screen a finished read built again put
    /// on view, before the tools take the frame's own input and lay themselves out. The host runs it after
    /// the pump and before the bindings resolve (<see cref="GameHost.InputStep"/>), which is the one point
    /// of a frame on the thread that draws where the tools' tree may be swapped. The program hands the host
    /// one interface step (<c>SampleSceneRun.TheInterfaceOverTheScene</c>), which is where this and the note
    /// box's own step meet.
    /// </summary>
    /// <param name="input">The frame's input, which the tools answer as they always have.</param>
    internal TakenInput WhatTheToolsTookOfTheFrame(InputState input)
    {
        _saves.TakeWhateverWasSaved();
        return _tools.WhatTheToolsTook(input);
    }

    /// <summary>
    /// Clicks one widget of the tools by ID and gives whatever command it was bound to, for a client driving
    /// them over the control API. The tree a frame served is the tools' own, which they hold themselves, so
    /// the click goes through their screen and not through the tree handed in.
    /// </summary>
    internal InputRefusal ClickAndGiveWhatIsBound(WidgetTree _, string widget, long atMilliseconds) =>
        _screen.ClickAndGiveWhatIsBound(widget, atMilliseconds);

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
    /// <remarks>Never inlined, for the reason <see cref="ThePacksItAdds"/> is not: the caller is
    /// <c>SampleSceneRun.TheInterfaceThisRunDraws</c>, which a run with the mode off compiles too.</remarks>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void RegisterTheViewModel(ViewModelTypes views) => ToolsScreen.RegisterTheViewModel(views);

    /// <summary>
    /// Rasterizes the glyphs the tools' frames asked for and carries the atlas pages to the GPU, answering
    /// how many were rasterized. Heavy one-off work, so a caller runs it on a thread of its own and never on
    /// the thread that draws; nothing to do until the first frame has built the drawer.
    /// </summary>
    internal int SendGlyphsToTheGpu() => _text?.SendGlyphsToTheGpu() ?? 0;

    /// <summary>
    /// Says that no frame follows and the pages have landed, so disposing this may let them go. A run that
    /// failed never says it, and its pages are left to the host's own shutdown.
    /// </summary>
    internal void TheRunDrewItsLastFrame() => _drewItsLastFrame = true;

    /// <summary>
    /// Lets the atlas pages the tools' text drew from go. They are the host's renderer's textures, so this
    /// happens before the host that owns it is disposed.
    /// </summary>
    /// <remarks>
    /// Never inlined, for the reason <see cref="ThePacksItAdds"/> is not. A run with the mode off composes
    /// no tools and so disposes none, but its <c>using</c> ends in this call all the same, and a release
    /// build that inlined it read the reload driver's own field type and loaded that assembly.
    /// </remarks>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Dispose()
    {
        _reloads?.Dispose();
        _saves.Dispose();
        _reads.Dispose();
        if (_drewItsLastFrame)
        {
            _text?.Dispose();
        }
    }

    // How the panel drives the recording this run is scrubbing, which is the whole of what a game's own
    // program hands the tools to have a scrubber: open one by name, take it to a tick, and read where it
    // stands. Null for a run that scrubs nothing, whose panel then says it has nothing to scrub.
    private static ReplayScrubbing? TheScrubbingOf(TheRecordingTheSampleScrubs? scrubbed) =>
        scrubbed is null
            ? null
            : new ReplayScrubbing
            {
                Open = scrubbed.OpenTheRecordingNamed,
                JumpTo = scrubbed.JumpTo,
                WhereItStands = () => WhereItStands(scrubbed),
            };

    // What the panel reads once a frame, off what the playback publishes for exactly that: a value, read
    // without waiting for a tick and without allocating, so the frame that draws a jump's progress costs
    // nothing (.claude/rules/performance.md). The reason it takes no command stands whether a recording is
    // open or not: a host whose simulation is a playback never takes a command of the tools'.
    private static ScrubbedPlayback WhereItStands(TheRecordingTheSampleScrubs scrubbed)
    {
        var where = scrubbed.Report;
        return new ScrubbedPlayback
        {
            Tick = where.Tick,
            LastTick = where.LastTick,
            GoingTo = where.GoingTo,
            Jumping = where.Jumping,
            OrdersCarried = scrubbed.OrdersCarried,
            Stopped = where.Stopped,
            StoppedAt = where.StoppedAt,
            Failure = where.Failure,
            TakesNoCommand = ReplayScrub.TakesNoCommand,
        };
    }

    // What the saves came to on the presentation side, as the engine writes that report itself. Asked once,
    // when the run is over and its report is written, so nothing of this is a frame's work.
    private static string TheSavesReport(PresentationReload saves)
    {
        using var written = new MemoryStream();
        PresentationReloadJson.Write(saves, written);
        return Encoding.UTF8.GetString(written.ToArray());
    }

    // What an edit to one of the watched folders came to, asked once the tick that closed is behind it: a
    // candidate the background read staged is put in use by a command of this tick.
    private static void TheReloadOf(PackReloads reloads, SubmitOrder submit)
    {
        if (reloads.TickClosed(out var reload))
        {
            _ = submit(ThePlayersSlot, TheReloadCommand, reload);
        }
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

        // And the same of why the world is still running on the content it had: one string the driver holds,
        // written by the thread that advances the world, so a frame that shows what it already showed costs
        // a read and a comparison and nothing else.
        _ = _screen.ShowWhyTheWorldKeptItsContent(_reloads?.WhyTheWorldKeptItsContent);
        _ = _screen.Refresh(_host.Tick);
        _list.StartFrame(_screen.Tree.RectangleOf(WidgetTree.Root));
        _screen.Tree.WriteDrawList(_list);
        _drawer.Draw(_list, UiScale.One, _font);
        this.Drawn = new ToolsDrawn(_list.Quads.Length, _list.Glyphs.Length);

        // Last of all, where the tree stands still for this frame: a client reading or driving the tools is
        // answered the tree this frame drew, laid out and restyled, and never half of two of them.
        _reads.ServeTheFrame(_screen.Tree, _host.Report.HostFrame);
    }

    /// <summary>
    /// The sample's own console: the command its module registered, ordered through the same mapping the key
    /// bound to it goes through so a line typed into the tools and a press of that key reach the world the
    /// same way, and the methods of this run's own control API that a frame can answer, run through the very
    /// code a client over the socket reaches. Anything else a developer types is refused by name.
    /// </summary>
    /// <remarks>
    /// A line runs on the thread that draws, inside the frame the tools are drawn in: the run's world is
    /// advanced on a thread of its own, so a line that would read one of its stores is refused rather than
    /// raced, and a frame cannot be drawn from inside one, so a line that waits for a frame is refused too.
    /// Running the rest of the registry from here needs a console whose answer arrives at a later frame
    /// (work/m5-acceptance/questions.md, A4).
    /// </remarks>
    private sealed class ConsoleOverTheRun(GameHost host)
    {
        // The JSON a method wrote, kept between lines so a second line writes into the same buffer. A line is
        // a developer's own keystroke and not a frame's work, so the decoding below is not a per-frame cost.
        private readonly ArrayBufferWriter<byte> _written = new(ToolsScreen.MostCharactersALineHolds);
        private readonly char[] _decoded = new char[ToolsScreen.MostCharactersALineHolds];

        private IReadOnlyList<(string Name, ControlMethod Method)> _methods = [];

        /// <summary>What this console may run of the run, besides the command the module registered.</summary>
        internal void Runs(IReadOnlyList<(string Name, ControlMethod Method)> methods)
        {
            ArgumentNullException.ThrowIfNull(methods);
            _methods = methods;
        }

        /// <summary>One line, and what the tools write into their transcript for it.</summary>
        internal int Run(ReadOnlySpan<char> line, Span<char> answer)
        {
            if (line.SequenceEqual(TheLineItRuns))
            {
                host.Commands.Submit(SampleSceneModule.Recolour);
                return Written(TheAnswerToTheLineItRuns, answer);
            }

            for (var i = 0; i < _methods.Count; i++)
            {
                if (line.SequenceEqual(_methods[i].Name))
                {
                    return this.TheAnswerTo(_methods[i].Method, _methods[i].Name, answer);
                }
            }

            return Written(TheReasonALineIsRefused, answer);
        }

        // What one method of the run answers, as the JSON a control client is sent: the method is given a
        // request with no arguments, which is what every method a frame answers takes.
        private int TheAnswerTo(ControlMethod method, string name, Span<char> answer)
        {
            _written.ResetWrittenCount();
            using (var json = new Utf8JsonWriter(_written))
            {
                method(new ControlRequest(name, default, default), json);
            }

            // Cut to the room the transcript gave, which a long answer runs out of: the cut is made on the
            // characters and not the bytes, so a line never ends inside one.
            _ = Utf8.ToUtf16(
                _written.WrittenSpan, _decoded, out _, out var characters, replaceInvalidSequences: false,
                isFinalBlock: false);
            return Written(_decoded.AsSpan(0, characters), answer);
        }

        // One answer written where the tools asked for it, cut to the room they gave.
        private static int Written(ReadOnlySpan<char> shown, Span<char> answer)
        {
            var written = shown[..Math.Min(shown.Length, answer.Length)];
            written.CopyTo(answer);
            return written.Length;
        }
    }
}
