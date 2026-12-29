// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Content;
using Mercator.Core;
using Mercator.Core.Jobs;
using Mercator.Host;
using Mercator.Sim;
using Mercator.UI;
using SampleScreen.Presentation;
using SampleScreenPack;

namespace Mercator.Cli;

/// <summary>
/// How the <c>ui-frame-load</c> scene is put together and brought to the point where a frame can be measured:
/// the sample's packs, its look and its font, the world its screen is published from, and the setup frames
/// that carry every character the screen shows to the GPU and rest the pointer on its chart. None of it runs
/// on a measured frame.
/// </summary>
internal sealed partial class UiFrameLoad
{
    /// <summary>
    /// Starts the sample's world on the simulation thread, opens the screen's three publications as views,
    /// and draws setup frames until every one of them has arrived and every character the screen can show is
    /// in the atlas and on the GPU. Leaves a pointer resting on the chart, so the note about it is open on
    /// every frame drawn afterwards. Nothing of this runs on a measured frame.
    /// </summary>
    /// <exception cref="TimeoutException">The session never reached the scene's speed.</exception>
    /// <exception cref="InvalidOperationException">
    /// The screen's glyphs or its publications never all arrived, or a glyph pass failed.
    /// </exception>
    internal void Start()
    {
        _host.StartSimulation(Workers, OrderCapacity, OrderPayloadBytes, this.PlayTheSamplesWorld);

        // The world's first tick fills the stores and the tick after it is the first a frame can bind: a
        // frame before that would have nothing to compare.
        HostStart.Until(() => _host.Tick > 1);
        _host.QueueSpeed(_rate);
        HostStart.Until(() => _host.TryReadSpeed(out _, out _));

        // The first frame is what builds the drawer the glyphs are rasterized into, so the thread that
        // rasterizes them exists only once there is one.
        _ = _host.NextFrame(Background);
        _host.WaitForFrame();
        _work = new SceneWorkThread(SceneWorkThread.GlyphWork, this.RunOneGlyphPass);
        this.DrawUntilTheScreenIsReady();
        this.SortByEveryColumnOnce();
        this.Restart();
    }

    // Where the sample's content sits beside whatever draws it, which the project reference brings here.
    private static string BesideTheBinary => Path.Combine(AppContext.BaseDirectory, "samples");

    // The sample's packs in the order its own program loads them: the engine's navigation keys under its
    // base pack, with no mod over either, which is the screen the milestone is accepted on.
    private static PackSet OpenTheSamplesPacks()
    {
        var roots = SampleScreenPacks.RootsFor(modded: false, BesideTheBinary);
        var packs = PackSet.Open(roots, playerOrder: SampleScreenPacks.LoadOrderFor(modded: false));
        if (packs.Ok)
        {
            return packs;
        }

        var errors = string.Join("; ", packs.Errors.Select(error => error.Message));
        packs.Dispose();
        throw new InvalidOperationException(FormattableString.Invariant(
            $"The sample screen's packs under '{string.Join("', '", roots)}' could not be loaded: {errors}"));
    }

    // The screens and the look the packs declare, read as any game reads its content, with the engine's own
    // presentation def types brought by the module the binary already registers them through.
    private static (ScreenLibrary Screens, ThemeLibrary Themes, DefDatabase Defs) TheScreensOf(PackSet packs)
    {
        IModule[] modules = [new PresentationDefsModule()];
        var screens = new ScreenLibrary(new WidgetTypes(), ScreenView.ViewModels());
        var themes = new ThemeLibrary();
        var load = ContentLoad.Of(
            packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules), themes.Load, screens.Load);
        if (!load.Ok)
        {
            throw new InvalidOperationException(
                "The sample screen's layout could not be read: "
                + string.Join("; ", load.Errors.Select(error => error.Message)));
        }

        return (screens, themes, load.Database!);
    }

    // Everything the screen's words are made of, built here because reading a font file is file work and a
    // frame never waits on one (design section 4.2).
    private static (FontLibrary Fonts, int Font, GlyphSupply Glyphs) TheTextOf(PackSet packs, JsonLinesLog log)
    {
        var logger = log.CreateLogger("engine:text");
        var fonts = new FontLibrary(TrueTypeFonts.Read, LargestFontBytes, logger);
        var registered = fonts.RegisterFromPacks(packs.Lookup, SampleScreenPacks.Font);
        if (registered.Error is { } error)
        {
            throw new InvalidOperationException(
                FormattableString.Invariant($"The sample screen's font could not be found: {error}."));
        }

        fonts.Load();
        return (
            fonts,
            registered.Font,
            new GlyphSupply(
                new GlyphAtlas(AtlasPageSize, pageCount: 1, padding: 1), fonts, GlyphPixelsPerFrame, logger));
    }

    private static IFontFace TheFaceOf(FontLibrary fonts, int font) =>
        fonts.TryFace(font, out var face)
            ? face!
            : throw new InvalidOperationException("The sample screen's font was registered but never read.");

    // The one widget of a kind the screen holds, or a failure naming the kind: the scene drives the table,
    // the chart and the note by what they are and never by an ID of the sample's own content, so a pack that
    // renamed one still runs here and a pack that added a second is refused rather than half driven.
    private static int TheOnlyWidgetOfKind(WidgetTree tree, NamespacedId kind)
    {
        var wanted = tree.KindFor(kind);
        var found = WidgetTree.NoWidget;
        for (var widget = 0; widget < tree.Count; widget++)
        {
            if (tree.KindOf(widget) != wanted)
            {
                continue;
            }

            if (found != WidgetTree.NoWidget)
            {
                throw new InvalidOperationException(FormattableString.Invariant(
                    $"The screen holds more than one {kind}, so the scene cannot tell which one to drive."));
            }

            found = widget;
        }

        return found != WidgetTree.NoWidget
            ? found
            : throw new InvalidOperationException(
                FormattableString.Invariant($"The screen holds no {kind} for the scene to drive."));
    }

    // The tooltip the screen gives one widget, or a failure saying it has none: a screen holds a note per
    // widget that has one, so the note this scene opens is found by what it belongs to.
    private static int TheNoteAbout(WidgetTree tree, int owner)
    {
        var tooltip = tree.KindFor(WidgetTree.Tooltip);
        for (var widget = 0; widget < tree.Count; widget++)
        {
            if (tree.KindOf(widget) == tooltip
                && tree.WidgetOf(tree.StateOf<TooltipWidget>(widget).Owner) == owner)
            {
                return widget;
            }
        }

        throw new InvalidOperationException(FormattableString.Invariant(
            $"The screen gives {tree.IdOf(owner)} no note for the scene to open."));
    }

    // The sample's own world and session, built on the thread that owns them, which is where the screen's
    // views are opened too: a subscription has to be in place before the world's first publish.
    private SessionPort PlayTheSamplesWorld(JobScheduler jobs)
    {
        var world = new WorldBuilder([new SampleScreenModule()])
        {
            Defs = _defs,

            // One seed: nothing the sample's lines do is drawn from the world's randomness.
            Seed = new WorldSeed(1),
            Time = TimeProvider.System,
            Log = _log,
            Metrics = _metrics,
            Jobs = jobs,
            Profiler = new Profiler(TimeProvider.System, 8),
            ChunkSize = 16,
            MaximumLiveEntityIds = SampleScreenModule.DefaultLines,
            TimedTickCapacity = 1,
        }.Build();

        // The order the sample's own program opens them in: views are drawn in the order they were opened,
        // so this frame's entries and spread are in the view model before the frame that lays the screen out.
        _host.OpenView(
            SampleScreenModule.Entries,
            _view.EntryHandover,
            () => _view.SubscribeToEntries(world),
            () => ScreenView.UnsubscribeFromEntries(world),
            (_, lease) => _view.ShowEntries(lease.Tick, lease.Rows));
        _host.OpenView(
            SampleScreenModule.Range,
            _view.RangeHandover,
            () => _view.SubscribeToTheRange(world),
            () => ScreenView.UnsubscribeFromTheRange(world),
            (_, lease) => _view.ShowTheRange(lease.Tick, lease.Rows));
        _host.OpenView(
            SampleScreenModule.Lines,
            _view.Handover,
            () => _view.SubscribeToLines(world),
            () => ScreenView.UnsubscribeFromLines(world),
            this.Draw);

        var session = OnePlayerSession.Over(world, null);
        return new SessionPort(session.TryAdvance, session.Submit, () => session.Tick, world.StateHashNow);
    }

    // What the engine itself does of a frame: the player's wheel and header press, the layout over whatever

    // One pass of the thread the screen's glyphs are rasterized and carried to the GPU on. Nothing to do
    // before the first frame, which is what builds the drawer they are rasterized into.
    private void RunOneGlyphPass() => _text?.SendGlyphsToTheGpu();

    // The pointer rested over the middle of the chart, so the note about it is open on every frame the scene
    // draws afterwards: two pointer frames, the second long enough after the first that any delay a
    // tooltip's style can ask for has passed. The pointer is not reported again, so no measured frame pays
    // for moving it.
    private void RestThePointerOnTheChart()
    {
        var chart = _view.Tree.IdOf(_chart);
        var landed = _view.Tree.PointAt(chart, 0);
        var rested = _view.Tree.PointAt(chart, RestedLongEnough);
        if (landed != InputRefusal.None || rested != InputRefusal.None)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"The pointer could not reach {chart}: {landed}, then {rested}."));
        }
    }

    // Frames until all three publications have reached the screen, the note about the chart is open and
    // every character the screen can show is in the atlas and on the GPU, so no measured frame rasterizes,
    // uploads or allocates for one it has not seen.
    private void DrawUntilTheScreenIsReady()
    {
        var quiet = 0;
        for (var setup = 0; setup < MostSetupFrames; setup++)
        {
            var cached = _text?.Report.Atlas.GlyphsCached ?? 0;

            // Not before the first frame: a chart answers the pointer only once a frame has drawn a reading
            // for it to be over, which is a frame after the first publication arrived.
            if (!this.TheNoteIsOpen())
            {
                this.RestThePointerOnTheChart();
            }

            this.FrameOfTheEnginesOwn();
            _host.WaitForFrame();
            _work!.WaitForThePassAskedFor();
            if (_work.Failure is { } failure)
            {
                throw new InvalidOperationException(
                    "The sample screen could not carry its glyphs to the GPU.", failure);
            }

            var report = _text!.Report;
            var settled = report.GlyphsPending == 0
                && report.PagesWaitingForTheGpu == 0
                && cached == report.Atlas.GlyphsCached;
            quiet = settled ? quiet + 1 : 0;
            if (quiet >= QuietFramesThatFillTheAtlas
                && this.EveryPublicationHasArrived()
                && this.TheNoteIsOpen())
            {
                return;
            }
        }

        throw new InvalidOperationException(FormattableString.Invariant(
            $"The sample screen was still not ready after {MostSetupFrames} setup frames: {this.Report()}"));
    }

    // Every column sorted by once before the pass begins, each over a frame of its own. A sort reads a
    // column's keys into an array it grows on first use, and the columns of whole numbers and of fractional
    // ones grow it apart, so a measured sort would otherwise pay for the growth of whichever kind it was the
    // first of (the same warm-up SampleScreenFrameAllocationTests runs, for the same reason).
    private void SortByEveryColumnOnce()
    {
        for (var column = 0; column < TheTable().Rows.ColumnCount; column++)
        {
            TheTable().SortBy(column, SortDirection.Ascending);
            _ = _host.NextFrame(Background);
            _host.WaitForFrame();
            _work!.Wake();
        }
    }

    private bool EveryPublicationHasArrived() =>
        _view.ShownTick is not null && _view.ShownEntryTick is not null && _view.ShownRangeTick is not null;

    // Forgets the setup frames, so the first frame a caller runs is the pass's first and the pass's counts
    // are only the pass's. The layout, the sorted order and the open note stay as they are.
    private void Restart()
    {
        _frame = 0;
        _sortsRun = 0;
        _framesWithNewRows = 0;
        _framesThatScrolled = 0;
        _changes = 0;
        _compared = 0;
        _rebuilt = 0;
        _rowsLaidOut = 0;
        _widgetsLaidOutAgain = 0;
        _glyphRunsRebuilt = 0;
        _changesOfAFrame = 0;
        _publicationsShown = 0;
    }
}
