// SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Immutable;
using System.Numerics;
using System.Diagnostics;
using System.Text;
using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.DrivenHost;
using Economicon.Host;
using Economicon.Net;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Samples;
using Economicon.Session;
using Economicon.Sim;
using Economicon.UI;
using SampleScreen.Presentation;
using SampleScreenPack;

namespace SampleScreen.Run;

/// <summary>
/// The sample game, composed the way a game's own executable composes one: the pack beside the program, a
/// world holding the sample screen's module, a session the sim is advanced through, and a host whose view
/// lays out the screen that pack declares and draws the list the view writes. One composition serves both
/// ways of running it: a window, and a picture written to a file.
/// </summary>
internal static class SampleScreenRun
{
    /// <summary>Room for a font file of any size a pack beside this program ships.</summary>
    public const int LargestFontBytes = 1 << 20;

    /// <summary>How wide and tall one page of the glyph atlas is, in pixels: enough for a screen of labels.</summary>
    public const int AtlasPageSize = 512;

    /// <summary>How much glyph coverage one pass may rasterize, in pixels.</summary>
    public const int GlyphPixelsPerFrame = 4096;

    /// <summary>How tall the screen's text is laid out and drawn, in pixels.</summary>
    public const int PixelSize = 16;

    // A picture read back off the GPU is red, green, blue and the transparency the frame left behind.
    private const int BytesAPixel = 4;

    // The report a capture leaves beside its picture, under the picture's own name.
    private const string ReportExtension = ".json";

    // The most characters any one widget of the screen shows, which sizes the glyphs a frame may write. The
    // same stride a table or a list keeps per cell, which is the widest of them.
    private static int MostCharactersAWidgetShows => TableWidget.CharactersPerCell;

    // The most headers one strip of tabs on the screen shows, each of which is a quad and a run of its own.
    private const int MostHeadersAStripShows = 8;

    // The most quads one widget of the screen writes: a text field writes its face, its selection, its caret
    // and the box of what an input method is composing, which is the most any kind writes.
    private const int MostQuadsAWidgetWrites = 4;

    // The table's own shape as the layout file writes it: four columns, each with a header, and rows this
    // tall.
    private const int TableColumns = 4;

    private const int TableRowHeight = 56;

    // The tick a capture's simulation is held on before its frames begin, which is the first one it runs.
    private const long FirstTick = 0;

    // The most rows the table can lay out: as many as the whole screen holds at the table's row height, plus
    // the part-row at each end. Counted against the screen and not against the table's own box, so a mod
    // that makes the table taller (T8) needs no new number here, and against the screen's own logical height
    // rather than the 1080 the layout file is written in, because a scale below 1 gives the picture more
    // logical units than that and so more rows to lay out.
    private static int MostTableRowsLaidOut(int screenHeight) => (screenHeight / TableRowHeight) + 2;

    /// <summary>
    /// The bound action a click on the screen's step button gives, which the host maps to the sample's one
    /// command type. An action ID and not the command itself: a key bound to the same action in a pack gives
    /// the same order with the same payload, which is what the host's own map is for.
    /// </summary>
    public static NamespacedId StepAction => new("samplescreen:step");

    // How far one click steps the lines on, which is the payload of every command this screen gives.
    private const long OneStep = 1;

    /// <summary>What the picture is painted over where no widget stands.</summary>
    public static Rgba Background => new(12, 12, 12, 255);

    /// <summary>What the owner sees in the title bar of a shown run.</summary>
    public static string WindowTitle => "Economicon sample screen";

    /// <summary>The font the screen's text is set in, which the pack ships and a later pack may replace.</summary>
    public static NamespacedId ScreenFont => new("samplescreen:syncopate");

    /// <summary>
    /// Where the program's content sits: beside the program itself, never relative to the folder it was
    /// started from, so a run from anywhere finds the same pack.
    /// </summary>
    public static string BesideTheProgram => Path.Combine(AppContext.BaseDirectory, "samples");

    /// <summary>
    /// Runs the sample screen as <paramref name="arguments"/> asks for and says what it drew: the frames the
    /// line asked for, and on until the screen shows a publication at or past the tick asked for, giving up
    /// after <paramref name="longestWait"/>. A shown window then draws on until it is closed. The pack comes
    /// out of <paramref name="content"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The pack in that folder could not be loaded, it publishes no screen of the name asked for, its font
    /// could not be read, or a picture was asked for where one cannot be written; the message names which.
    /// </exception>
    public static SampleScreenReport Draw(
        SampleScreenArguments arguments, TimeSpan longestWait, string content, TextWriter error)
    {
        ArgumentNullException.ThrowIfNull(error);
        ArgumentNullException.ThrowIfNull(arguments);
        RefuseADestinationItCannotWrite(arguments.Capture);

        using var log = new JsonLinesLog(Stream.Null, 0, Microsoft.Extensions.Logging.LogLevel.Information);
        using var metrics = new MetricSampler(8);
        using var packs = OpenPacks(arguments.Modded, content, arguments.Mods);

        var (code, keys, screens, themes, defs, screenId) = WhatThePacksSay(packs, arguments, log);
        var (fonts, font, glyphs) = TheTextOf(packs, log);
        using var host = TheHost(log, arguments);
        var view = TheViewOf(screens, themes, screenId, fonts, font, host, code);
        var list = TheDrawList(view, screens, screenId, arguments.Width, arguments.Scale.LogicalAt(arguments.Height));

        // After the host, so its atlas pages go before the renderer whose textures they are, however the
        // frames below end.
        using var screen = new DrawnScreen(view, list, glyphs, font, arguments.Scale, code);

        // And after the screen, so the thread that rasterizes for it stops before the drawer it rasterizes
        // into. A frame wakes it and never waits for it: a frame costs what it draws, never what a glyph
        // costs (design section 4.2).
        using var glyphWork = new GlyphWorkThread(() => screen.SendGlyphsToTheGpu());

        // The point of each frame where the screen stands still, for a run a client drives; a run nobody
        // drives serves nothing and pays for nothing.
        using var served = arguments.Control is null ? null : new ServedScreen(view);

        var clock = TheClockFor(arguments);
        host.StartSimulation(
            1, 16, 128, jobs => Start(host, view, screen, log, metrics, jobs, clock, code, defs), clock);

        // After the simulation has started, which is what gives the host a command map at all: the one action
        // the screen's button gives, carrying the one step a click orders.
        host.Commands.Add(
            StepAction, SampleScreenModule.StepCommand, static payload => payload.WriteInt64(OneStep));

        // And after the command map, because a press the window's pointer makes gives that command: the
        // window's own input now reaches the screen over the engine's one connection, and the sample's own
        // code of it is this line and the press it runs between frames.
        var windowInput = TheWindowsInputOn(view, keys, arguments, host);
        var ui = TheFramesOf(
            host, view, screen, glyphWork, served, windowInput, arguments, clock, longestWait, error);
        var report = ReportOf(arguments, content, packs, host, view, screen, windowInput, ui);
        if (arguments.Capture is { } file && report.Complete)
        {
            Write(host, file, arguments, report);
        }

        return report;
    }

    // The frames the line asked for, and the one failure a loaded pack can still cause inside them: a screen
    // that draws more of something than the draw list this run sized for it (Program). The screen is told, so
    // that what reaches whoever wrote the pack is that shortage and not an atlas page nobody could release
    // (DrawnScreen.Dispose).
    private static PassReport TheFramesOf(
        GameHost host,
        ScreenView view,
        DrawnScreen screen,
        GlyphWorkThread glyphWork,
        ServedScreen? served,
        WindowInput? windowInput,
        SampleScreenArguments arguments,
        CaptureClock? clock,
        TimeSpan longestWait,
        TextWriter error)
    {
        try
        {
            return DrawOnTheWayTheLineAsked(
                host, view, screen, glyphWork, served, windowInput, arguments, clock, longestWait, error);
        }
        catch (ArgumentException)
        {
            screen.AFrameFailed();
            throw;
        }
    }

    // Everything the packs say that the run is composed from, all read before the host: the code they carry,
    // the keys, the screens and the look, and which screen the line asked for. Before the host because a name
    // no pack publishes is a mistake in the line, and a machine that can make no device would otherwise
    // report rendering as what failed and hide it. The keys are read for a run with a window, which is the
    // only run a person is at: a picture and a driven run answer no keyboard, so neither pays for reading the
    // bindings. The code comes first of all: a pack that carries it declares its own def types and view
    // models, and the load below checks every layout file against them.
    private static (PacksOwnCode Code, InputBindings? Keys, ScreenLibrary Screens, ThemeLibrary Themes,
        DefDatabase Defs, NamespacedId Screen)
        WhatThePacksSay(PackSet packs, SampleScreenArguments arguments, JsonLinesLog log)
    {
        var code = PacksOwnCode.Of(packs, new TextLibrary(log.CreateLogger("engine:text")));
        var keys = arguments.Window ? new InputBindings() : null;
        var (screens, themes, defs) = TheScreensOf(packs, keys, code);
        return (code, keys, screens, themes, defs, TheScreenAsked(arguments, screens));
    }

    // The window's input on the screen, for the one kind of run a person is at, and nothing at all for a
    // picture or a driven run: those answer no pointer and no keyboard, and a pointer reported into a picture
    // would hover whatever the window says it sits over before any mouse has moved.
    //
    // The screen is laid out once here, before the first frame: the pointer is reported before a frame draws
    // and is tested against the boxes the last layout gave, which the engine asks a screen's owner to see to
    // (ScreenInput, "Lay the screen out first"). Every frame lays it out again at the size that frame is.
    //
    // The keys are the load's own and not the host's, because the screen a run was asked for is checked
    // against the packs before the host exists: this run keeps no player settings, so the host's own
    // bindings hold nothing and refuse a rebinding anyway.
    private static WindowInput? TheWindowsInputOn(
        ScreenView view, InputBindings? keys, SampleScreenArguments arguments, GameHost host)
    {
        if (keys is null)
        {
            return null;
        }

        view.Tree.LayOut(arguments.Width, arguments.Height, arguments.Scale);

        // The owner's own clock, which is what a hover and a double click on this screen are measured
        // against: no world's time and no tick reaches a screen.
        var since = Stopwatch.StartNew();
        var input = new WindowInput(view, keys, new InMemoryClipboard(), () => since.ElapsedMilliseconds);
        input.TakeTheInputOf(host);
        return input;
    }

    // A capture is one picture of one tick, so its simulation stands still on the tick the line named:
    // without that the frames go on while the world ticks past, and which state the chart and the table had
    // reached when the words settled is a matter of how busy the machine was. A window and a served run keep
    // real time, which is what a player and a client drive.
    //
    // Held on the first tick and not on the tick asked for, because the frames let it through one tick at a
    // time and the hold has to be in place before the simulation's own thread exists: a clock whose target is
    // the last tick lets that thread run the whole way there while this one is still starting the frames, and
    // the chart then holds only the publications a frame landed on, because a hand-over keeps the newest
    // publication and never a queue of them (work/m5-sample-screen/progress.md, T13).
    private static CaptureClock? TheClockFor(SampleScreenArguments arguments) =>
        arguments.Capture is null ? null : new CaptureClock(FirstTick);

    // The screen as a frame lays it out, bound to the view model the simulation publishes into. The step it
    // orders goes through the host's own map of a click to a command, which the host has only once the
    // simulation has started: a click can only happen on a frame, and no frame is drawn before that, so the
    // map is there whenever the delegate runs.
    private static ScreenView TheViewOf(
        ScreenLibrary screens,
        ThemeLibrary themes,
        NamespacedId screenId,
        FontLibrary fonts,
        int font,
        GameHost host,
        PacksOwnCode code) =>
        new(screens,
            screenId,
            TheFaceOf(fonts, font),
            PixelSize,
            SampleScreenModule.DefaultLines,
            SampleScreenModule.DefaultEntries,
            PublicationHandover<PublishedLine>.MinimumBufferCount,
            themes.Resolve(ScreenTheme),
            () => host.Commands.Submit(StepAction),
            screen => code.BindingsFor(screens, screen));

    // Room for everything one frame of any screen of the load can write. A widget writes a run of text and up
    // to MostQuadsAWidgetWrites quads of its own; a strip of tabs writes one more quad and one more run per
    // header; a list writes one more quad and one more run per row it lays out, which is never more rows than
    // the publication holds plus the part-row at each end. Counted at the most each can be rather than at what
    // the screen holds now, so a widget a mod adds (T8) needs no new number here.
    internal static UiDrawList TheDrawList(
        ScreenView view, ScreenLibrary screens, NamespacedId asked, int widthInPixels, int screenHeight)
    {
        var rows = SampleScreenModule.DefaultLines + 2;

        // The table writes a background quad and a box a cell, and a run of text a cell, with a header of
        // each per column on top.
        var tableRows = MostTableRowsLaidOut(screenHeight);
        var cells = tableRows * TableColumns;
        var tableQuads = cells + tableRows + TableColumns;
        var tableRuns = cells + TableColumns;

        // Each chart writes a quad per grid line and a run per label, on both of its axes, with its plot's
        // own backing quad on top of those, and one polyline per series. A series is reduced to at most two
        // points for each pixel column of its plot, which is never wider than the whole picture.
        var most = TheMostAnyScreenOfTheLoadWrites(view, screens, asked);
        var chartLabels = most.Charts * 2 * ChartAxis.LargestTickCount;
        var slots = most.Widgets + MostHeadersAStripShows + rows + tableRuns + chartLabels;
        var quads = (most.Widgets * MostQuadsAWidgetWrites)
            + MostHeadersAStripShows + rows + tableQuads + chartLabels + most.Charts;
        return new UiDrawList(
            new DrawQuad[quads + 1],
            new DrawGlyphRun[slots],
            new LaidOutGlyph[slots * MostCharactersAWidgetShows],
            new DrawPolyline[most.Series],
            new Vector2[2 * most.Series * widthInPixels]);
    }

    // The most widgets, line charts and series any screen the load published holds, which is the room a frame
    // can need: a button carries the screen it opens (WidgetDef.Opens), so the screen a run opens on is not
    // the only screen its frames write into this list, and the first frame after such a press would overflow a
    // list sized for the screen it left. Each screen is opened once here, before the first frame, and the one
    // the line asked for last, so the run starts where it was asked to; a screen of the load that cannot be
    // opened at all fails the run here, by the same message a press on its button would have given.
    private static (int Widgets, int Charts, int Series) TheMostAnyScreenOfTheLoadWrites(
        ScreenView view, ScreenLibrary screens, NamespacedId asked)
    {
        var most = (Widgets: 0, Charts: 0, Series: 0);
        foreach (var screen in screens.Screens)
        {
            view.Open(screen.Id);
            var charts = TheChartsOf(view);
            most = (Math.Max(most.Widgets, view.Widgets),
                Math.Max(most.Charts, charts.Charts),
                Math.Max(most.Series, charts.Series));
        }

        view.Open(asked);
        return most;
    }

    // The line charts the screen now open holds and the series they draw between them, counted off the tree
    // rather than taken from the one chart and two series the base layout writes. A pack may patch a chart
    // with another series or declare a chart of its own (T15), and the room its lines and its labels need is
    // read off the tree, as every other count above is.
    private static (int Charts, int Series) TheChartsOf(ScreenView view)
    {
        var tree = view.Tree;
        var lineChart = tree.KindFor(WidgetTree.LineChart);
        var charts = 0;
        var series = 0;
        for (var widget = 0; widget < tree.Count; widget++)
        {
            if (tree.KindOf(widget) != lineChart)
            {
                continue;
            }

            charts++;
            series += tree.StateOf<LineChartWidget>(widget).SeriesCount;
        }

        return (charts, series);
    }

    // Every quad, line and glyph the interface pass may put on the GPU in one frame. The screen is small and
    // the number is generous: a pass that ran out of room would drop what it drew rather than report it.
    private static int MostSpritesAFrameDraws => 4096;

    // A run spends a device, a simulation and a few seconds before it has a picture to write, so a destination
    // it can already tell it cannot write is refused before any of that, with no frame drawn and nothing
    // touched on disk. What only the write itself can discover is reported there instead (Program). A run
    // asked for no picture has no destination to refuse.
    private static void RefuseADestinationItCannotWrite(string? file)
    {
        if (file is null)
        {
            return;
        }

        var full = Path.GetFullPath(file);
        if (Directory.Exists(full))
        {
            throw new InvalidOperationException(
                $"The sample cannot write its picture to '{file}': that path is a folder.");
        }

        if (File.Exists(full) && (File.GetAttributes(full) & FileAttributes.ReadOnly) != FileAttributes.None)
        {
            throw new InvalidOperationException(
                $"The sample cannot write its picture to '{file}': that file is read-only.");
        }
    }

    // The pack the run draws from, or a failure naming where it was looked for and what was wrong with it:
    // nothing else the run does makes sense without its content.
    internal static PackSet OpenPacks(bool modded, string content, ImmutableArray<string> mods = default)
    {
        var roots = SampleScreenPacks.RootsFor(modded, content, mods);

        // The player's order is the sample's own list of IDs, and a player order has to name every pack of
        // the load exactly once: a run that was given mod folders therefore leaves it off and lets the load
        // order itself by what each pack depends on. The sample knows no mod's ID and reads none out of a
        // folder to write one.
        var packs = mods.IsDefaultOrEmpty
            ? PackSet.Open(roots, playerOrder: SampleScreenPacks.LoadOrderFor(modded))
            : PackSet.Open(roots);
        if (packs.Ok)
        {
            return packs;
        }

        var errors = string.Join("; ", packs.Errors.Select(error => error.Message));
        packs.Dispose();
        throw new InvalidOperationException(
            $"The sample screen's pack under '{string.Join("', '", roots)}' could not be loaded: {errors}");
    }


    // The host a run draws through: a window of the size that was asked for when one was, and an invisible
    // one of that size when a picture was, so both draw the same frame through the same renderer. A window is
    // hidden and unfocusable unless the line asked to see it: the owner plays on the machine agents work on.
    private static GameHost TheHost(JsonLinesLog log, SampleScreenArguments arguments) =>
        new(
            log,
            new RendererSettings(
                FramesInFlight: 2,
                SpritesPerFrame: MostSpritesAFrameDraws,
                RendererSettings.DefaultUploadBytesPerFrame),
            arguments.Width,
            arguments.Height,
            windowTitle: arguments.Window ? WindowTitle : null,
            visible: arguments.Show,
            focusable: arguments.Show);

    /// <summary>The look the sample's pack declares, which a later pack patches the colours of.</summary>
    public static NamespacedId ScreenTheme => new("samplescreen:plain");

    // Reads the screens, the look and the keys the packs declare, as any game reads its content: the defs are
    // bound and checked here, on the thread that opened the packs, before any frame. Every stage runs over
    // the one load, so a style class a layout names is checked against the styles of the same packs. The keys
    // are read into <paramref name="keys"/> for a run that answers a keyboard, and left unread for one that
    // draws a picture and answers nothing.
    internal static (ScreenLibrary Screens, ThemeLibrary Themes, DefDatabase Defs) TheScreensOf(
        PackSet packs, InputBindings? keys = null, PacksOwnCode? code = null)
    {
        // The sample's own def types and whatever a loaded pack brought of its own, in one list: a pack that
        // carries code declares the kinds of content it brings through the same call the sample's do, so its
        // own defs are read and checked here rather than reported as being of an unknown kind.
        IModule[] modules = [new ScreenDefsModule(), .. code?.Modules ?? []];

        // And its view models beside the sample's: a screen's view and every binding of its widgets is
        // checked against these when the layout loads, so a binding a mod's view model has not is a fault of
        // that pack and not a widget that opens showing nothing.
        var views = ScreenView.ViewModels();
        code?.Register(views);

        var screens = new ScreenLibrary(new WidgetTypes(), views);
        var themes = new ThemeLibrary();
        var defTypes = ModuleDefTypes.Of(modules);
        var values = ModuleRuleValues.Of(modules);
        var load = keys is null
            ? ContentLoad.Of(packs, defTypes, values, themes.Load, screens.Load)
            : ContentLoad.Of(packs, defTypes, values, keys.Load, themes.Load, screens.Load);
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                "The sample screen's layout could not be read: "
                + string.Join("; ", load.Errors.Select(error => error.Message)));
        }

        return (screens, themes, load.Database!);
    }

    // The screen the line asked for, refused here with the screens the packs do publish rather than left to
    // fail inside the view: a name no pack declared is a mistake in the line or in the pack.
    private static NamespacedId TheScreenAsked(SampleScreenArguments arguments, ScreenLibrary screens)
    {
        var asked = new NamespacedId(arguments.Screen);
        if (screens.Screens.Any(screen => screen.Id.Equals(asked)))
        {
            return asked;
        }

        var published = screens.Screens.Select(screen => screen.Id.ToString()).Order(StringComparer.Ordinal);
        throw new InvalidOperationException(
            $"No pack beside the sample publishes a screen of ID '{asked}'. "
            + $"Published: {string.Join(", ", published)}.");
    }

    // Everything the screen's words are made of: the library the font is read into, the font itself and the
    // atlas a frame's glyphs are rasterized into. All of it is built here, off the frame path, because
    // reading a font file is file work and a frame never waits on one (design section 4.2).
    private static (FontLibrary Fonts, int Font, GlyphSupply Glyphs) TheTextOf(PackSet packs, JsonLinesLog log)
    {
        var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, log.CreateLogger("engine:text"));
        return (
            fonts,
            TheFontOf(packs, fonts),
            new GlyphSupply(
                new GlyphAtlas(AtlasPageSize, pageCount: 1, padding: 1),
                fonts,
                GlyphPixelsPerFrame,
                log.CreateLogger("engine:text")));
    }

    // The font the screen's text is measured in, read from the packs here and never on a frame.
    internal static int TheFontOf(PackSet packs, FontLibrary fonts)
    {
        var registered = fonts.RegisterFromPacks(packs.Lookup, ScreenFont);
        if (registered.Error is { } error)
        {
            throw new InvalidOperationException($"The sample screen's font could not be found: {error}.");
        }

        fonts.Load();
        return registered.Font;
    }

    internal static IFontFace TheFaceOf(FontLibrary fonts, int font) =>
        fonts.TryFace(font, out var face)
            ? face!
            : throw new InvalidOperationException("The sample screen's font was registered but never read.");

    // The world the sample's lines are simulated in, built on the thread that owns it, which is where the
    // view is opened too: the subscription has to be in place before the world's first publish.
    private static SessionPort Start(
        GameHost host,
        ScreenView view,
        DrawnScreen screen,
        JsonLinesLog log,
        MetricSampler metrics,
        JobScheduler jobs,
        CaptureClock? clock,
        PacksOwnCode code,
        DefDatabase defs)
    {
        var world = new WorldBuilder([new SampleScreenModule(), .. code.Modules])
        {
            // The defs the load bound, so a module of a pack fills its own stores from its own content. The
            // sample's own module reads none of them.
            Defs = defs,

            // One seed: nothing the sample's lines do is drawn from the world's randomness, so a run of the
            // same line reads the same values whatever seed it was given.
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = log,
            Metrics = metrics,
            Jobs = jobs,
            Profiler = new Profiler(TimeProvider.System, 8),
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleScreenModule.DefaultLines,
            TimedTickCapacity = 1,
        }.Build();

        OpenTheScreensPublications(host, view, screen, world);

        // And a pack's own screens to a pack's own publications, on this thread and for the same reason: a
        // screen of a pack reads the buffers the simulation handed it and never the world itself.
        code.Subscribe(world);

        var network = new LoopbackNetwork(
            1, PlaySessionBuilder.DefaultMessageByteLimit, LoopbackNetwork.DefaultInboxByteCapacity);
        var session = new PlaySessionBuilder(world, network.PeerAt(0))
        {
            SlotCount = 1,
            TurnDelay = 1,
            CommandTypes = [SampleScreenModule.StepCommand],
        }.Build();

        // Here, and not after the simulation has started: this runs on the thread that starts it, before the
        // thread that reads the clock exists, so the session the clock follows is in place before its first
        // tick and neither thread shares it with the other.
        clock?.Follows(() => session.Tick);
        return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick, world.StateHashNow);
    }

    // The three publications the screen reads, each as a view of its own, and the lines' one last: views are
    // drawn in the order they were opened, so the entries and the spread of this frame's publications are in
    // the view model before the frame that lays the screen out reads them.
    private static void OpenTheScreensPublications(
        GameHost host, ScreenView view, DrawnScreen screen, World world)
    {
        host.OpenView(
            SampleScreenModule.Entries,
            view.EntryHandover,
            () => view.SubscribeToEntries(world),
            () => ScreenView.UnsubscribeFromEntries(world),
            (_, lease) => view.ShowEntries(lease.Tick, lease.Rows));
        host.OpenView(
            SampleScreenModule.Range,
            view.RangeHandover,
            () => view.SubscribeToTheRange(world),
            () => ScreenView.UnsubscribeFromTheRange(world),
            (_, lease) => view.ShowTheRange(lease.Tick, lease.Rows));
        host.OpenView(
            SampleScreenModule.Lines,
            view.Handover,
            () => view.SubscribeToLines(world),
            () => ScreenView.UnsubscribeFromLines(world),
            screen.Draw);
    }

    // Draws the frames the line asked for and on until every publication at or past the tick asked for has
    // reached the screen and every word of it is on the screen. No frame waits for either: each lays out and
    // draws what has arrived and asks the glyph thread for the rest (design section 4.2), which is the policy
    // a shown window keeps too. A glyph pass that failed ends the wait at once rather than after all of it.
    private static PassReport DrawUntilTheScreenShowsTheTickAsked(
        GameHost host,
        ScreenView view,
        DrawnScreen screen,
        GlyphWorkThread glyphWork,
        WindowInput? windowInput,
        SampleScreenArguments arguments,
        CaptureClock? clock,
        TimeSpan longestWait)
    {
        HoldTheFirstFrameBack(arguments.LateFirstFrame);
        var waited = Stopwatch.StartNew();

        // A capture is let through the ticks one at a time, because the chart's history is the publications
        // the screen was handed and a frame is handed only the newest one waiting for it: a run that let the
        // world tick on while it drew would plot the few publications its frames happened to land on, and how
        // many that is depends on how busy the machine is. A window and a served run have no clock to hold
        // and draw whatever has arrived.
        for (var tick = 0; clock is { } held && tick < arguments.Tick; tick++)
        {
            held.RunOnTo(tick);
            DrawUntilTheScreenCatchesUp(
                host, screen, glyphWork, windowInput, tick, frames: 1, view, waited, longestWait);
        }

        clock?.RunOnTo(arguments.Tick);
        var ui = DrawUntilTheScreenCatchesUp(
            host, screen, glyphWork, windowInput, arguments.Tick, arguments.Frames, view, waited, longestWait);
        RefuseAGlyphPassThatFailed(glyphWork);

        // The picture is read back off the GPU after the last frame, so a capture waits for that frame to
        // finish and its report describes a finished frame: the same frame the picture came from.
        host.WaitForFrame();
        return ui;
    }

    // Holds the run before its first frame, the way a cold machine's first frame is held by the device, the
    // pipeline and the first page of glyphs it has to make. Spun rather than slept, because nothing in this
    // repository sleeps (quality/BannedSymbols.txt) and a frame a slow machine is busy with burns the
    // processor the same way. Before the wait above starts: lateness asked for on purpose is not the run
    // waiting for its screen.
    private static void HoldTheFirstFrameBack(TimeSpan lateness)
    {
        var spin = default(SpinWait);
        var late = Stopwatch.StartNew();
        while (late.Elapsed < lateness)
        {
            spin.SpinOnce();
        }
    }

    // Frames until the screen shows <paramref name="tick"/> on all three of its publications with every word
    // of it drawn, at least <paramref name="frames"/> of them, or until the run's whole wait has gone.
    private static PassReport DrawUntilTheScreenCatchesUp(
        GameHost host,
        DrawnScreen screen,
        GlyphWorkThread glyphWork,
        WindowInput? windowInput,
        long tick,
        int frames,
        ScreenView view,
        Stopwatch waited,
        TimeSpan longestWait)
    {
        var drawn = 0;
        PassReport ui;
        do
        {
            ui = TheInterfacePassOf(host.NextFrame(Background));
            drawn++;

            // Between frames, which is where opening a screen and reading the loaded defs belong.
            _ = windowInput?.PressWhatWasClicked();

            // The frame asks for the glyphs it could not draw and goes on; a later frame draws them once the
            // thread that rasterizes them and carries their page to the GPU has caught up.
            glyphWork.Wake();
        }
        while ((drawn < frames
                || !EveryPublicationHasReached(view, tick)
                || !EveryWordIsOnTheScreen(screen))
            && glyphWork.Failure is null
            && !host.StopRequested
            && waited.Elapsed < longestWait);

        return ui;
    }

    // Whether all three of the screen's publications have reached the tick asked for. All three and not only
    // the lines the run waits on: the table, the list and the chart are published apart, so a frame can show
    // one of them a tick behind the others, and a picture of that frame is a picture of no single tick.
    private static bool EveryPublicationHasReached(ScreenView view, long tick) =>
        view.ShownTick >= tick && view.ShownEntryTick >= tick && view.ShownRangeTick >= tick;

    // Whether the last frame put every word the screen says on it: it drew glyphs, none it asked for is still
    // waiting, and no page of the atlas is still on its way to the GPU.
    private static bool EveryWordIsOnTheScreen(DrawnScreen screen)
    {
        var text = screen.Text;
        return text.GlyphsDrawn > 0 && text.GlyphsPending == 0 && text.PagesWaitingForTheGpu == 0;
    }

    // A pass fails on the glyph thread and not on the one that asked for it, so without this a run whose
    // glyphs never reached the GPU would report a screen it never drew the words of.
    private static void RefuseAGlyphPassThatFailed(GlyphWorkThread glyphWork)
    {
        if (glyphWork.Failure is { } failure)
        {
            throw new InvalidOperationException(
                "The sample screen's glyphs could not be carried to the GPU.", failure);
        }
    }

    // The interface pass of one frame, kept as a value: a frame report's passes are a span over the host's
    // own buffer and the next frame writes over it.
    private static PassReport TheInterfacePassOf(FrameReport frame) => frame.Passes[(int)RenderPass.Ui];

    // How a run goes on once the screen is showing the tick its line asked for: a shown window draws until it
    // is closed, a served run draws and answers until a client stops it, and a capture stops here with the
    // frame its picture is read off. The last frame of interface is what the report describes either way.
    private static PassReport DrawOnTheWayTheLineAsked(
        GameHost host,
        ScreenView view,
        DrawnScreen screen,
        GlyphWorkThread glyphWork,
        ServedScreen? served,
        WindowInput? windowInput,
        SampleScreenArguments arguments,
        CaptureClock? clock,
        TimeSpan longestWait,
        TextWriter error)
    {
        var ui = DrawUntilTheScreenShowsTheTickAsked(
            host, view, screen, glyphWork, windowInput, arguments, clock, longestWait);
        if (arguments.Show)
        {
            return DrawUntilClosed(host, glyphWork, windowInput);
        }

        // A run folder and a screen to serve are asked for by the same option, so the screen is there
        // whenever the folder is.
        return served is { } driven && arguments.Control is { } runFolder
            ? ServeUntilStopped(host, driven, glyphWork, runFolder, error)
            : ui;
    }

    // A controlled run hands its frames to a client. The screen is drawn ready before the serve opens, so
    // the first tree a client reads holds the whole screen; from there every tick, every input and every
    // picture is the client's to ask for. Each request runs between two frames on this thread, so nothing
    // reads live simulation state and no second loop advances the world.
    private static PassReport ServeUntilStopped(
        GameHost host, ServedScreen served, GlyphWorkThread glyphWork, string runFolder, TextWriter error)
    {
        var ui = new PassReport(RenderPass.Ui, DrawCalls: 0, Batches: 0, SpritesDrawn: 0);

        // The screen is served after each frame the run draws, which is where it stands still: the frame
        // itself laid it out (DrawnScreen), so an input applied here reaches the screen that frame drew and
        // shows in the first frame begun after it. The glyph thread is woken there too, because a client's
        // own frames are the only ones a served run draws and an input can put a word on the screen that no
        // frame before it asked for.
        var ticks = new DrivenTicks(
            host,
            Background,
            () =>
            {
                glyphWork.Wake();
                served.Serve(host.Report.HostFrame);
            });
        using var control = HostControl.AskedFor(
            runFolder,
            folder =>
            [
                .. HostControl.MethodsFor(ticks, host.RequestStop, folder),
                .. ScreenControl.MethodsFor(
                    () => served.Reads,
                    () => served.AtMilliseconds,
                    () => ticks.Draw(Background),
                    new DrivenClick((_, id, at) => served.ClickAndGiveWhatIsBound(id, at))),
            ],
            error)
            ?? throw new InvalidOperationException($"The sample could not serve control from '{runFolder}'.");
        while (!host.StopRequested && control.Failed is null)
        {
            // Through the run and not the host: a client is told how many frames the run has drawn, and a
            // loop drawing behind its back would leave its own out of that count.
            ui = TheInterfacePassOf(ticks.Draw(Background));
            control.RunWhatArrived();
        }

        RefuseAGlyphPassThatFailed(glyphWork);
        return control.Failed is null ? ui : throw new InvalidOperationException(control.Failed);
    }

    // A shown window draws on until it is closed. NextFrame pumps the events, so closing and resizing are the
    // host's own lifetime handling and nothing this program repeats.
    private static PassReport DrawUntilClosed(
        GameHost host, GlyphWorkThread glyphWork, WindowInput? windowInput)
    {
        var ui = new PassReport(RenderPass.Ui, DrawCalls: 0, Batches: 0, SpritesDrawn: 0);
        while (!host.StopRequested)
        {
            ui = TheInterfacePassOf(host.NextFrame(Background));

            // Between frames, which is where opening a screen and reading the loaded defs belong.
            _ = windowInput?.PressWhatWasClicked();
            glyphWork.Wake();
        }

        RefuseAGlyphPassThatFailed(glyphWork);
        return ui;
    }

    private static SampleScreenReport ReportOf(
        SampleScreenArguments arguments,
        string content,
        PackSet packs,
        GameHost host,
        ScreenView view,
        DrawnScreen screen,
        WindowInput? windowInput,
        PassReport ui) =>
        new(SampleScreenPacks.BasePackIn(content),
            [.. packs.Packs.Select(pack => pack.Manifest.Id)],
            arguments.Variant,
            view.Screen?.ToString() ?? arguments.Screen,
            view.Widgets,
            arguments.Capture,
            arguments.Width,
            arguments.Height,
            TheScaleAsked(arguments),
            windowInput is not null,
            (int)host.Report.HostFrame,
            arguments.Tick,
            view.ShownTick,
            host.GpuBackend,
            host.Report.ToJson(),
            TheInterfaceFrameOf(view, ui),
            screen.Text);

    // The scale the run laid the screen out at, as the exact ratio it is: a float would round it and a
    // reference picture is named after the case it was drawn for, which this is what names.
    private static string TheScaleAsked(SampleScreenArguments arguments) =>
        FormattableString.Invariant($"{arguments.Scale.Numerator}/{arguments.Scale.Denominator}");

    // What the last frame of interface cost, as the engine writes it. Read after the last frame and never on
    // the frame path, as every other part of the report is.
    private static string TheInterfaceFrameOf(ScreenView view, PassReport ui)
    {
        using var written = new MemoryStream();
        UiFrameReportJson.Write(UiFrameReport.Of(view.Tree, ui), written);
        return Encoding.UTF8.GetString(written.ToArray());
    }

    // The picture, and the report beside it under the picture's own name, so a run leaves the two together
    // while stdout still carries the report for whoever watches the program itself. Both are read off the GPU
    // and written here, after the last frame, and never on the frame path.
    private static void Write(
        GameHost host, string file, SampleScreenArguments arguments, SampleScreenReport report)
    {
        var pixels = new byte[arguments.Width * arguments.Height * BytesAPixel];
        host.ReadPixels(pixels);
        if (Path.GetDirectoryName(Path.GetFullPath(file)) is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
        }

        using (var destination = File.Create(file))
        {
            new PngEncoder().WriteRgba(destination, arguments.Width, arguments.Height, pixels);
        }

        File.WriteAllText(Path.ChangeExtension(file, ReportExtension), report.ToJson());
    }
}
