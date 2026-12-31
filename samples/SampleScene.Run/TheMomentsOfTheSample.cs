// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Content;
using Mercator.Core;
using Mercator.Host;
using Mercator.Moments;
using Mercator.Persistence;
using Mercator.Platform;
using Mercator.Reports;
using Mercator.Samples;
using Mercator.Session;
using Mercator.Sim;
using Mercator.UI;
using SampleScene.Presentation;

namespace SampleScene.Run;

/// <summary>
/// The engine's moment reports in the sample, which is the whole of what a game's own program writes to have
/// them: the report's pack added to the load order, so the key one is collected on comes out of data and a
/// mod moves it; the note box built out of what that load published; the report surface handed to the host
/// as its interface step; the world copied for the report on the thread that owns it; and one more view that
/// draws the box over whatever the scene drew. A run that names no reports folder composes none of this.
/// </summary>
/// <remarks>
/// A text drawer and a glyph atlas of its own, separate from the scene's and from the development tools',
/// for the same reason theirs is separate: an atlas is sized for what is written into it, and the box holds
/// a sentence where the scene holds a tick's digits.
/// </remarks>
internal sealed class TheMomentsOfTheSample : IDisposable
{
    /// <summary>How tall the box's text is drawn, in logical pixels: the size the tools' text is drawn at.</summary>
    internal const int PixelSize = 13;

    // How much the box's drawing may hold in one frame: the panel, the field, the two controls and the line
    // it says, with room over for a note of the length a report keeps.
    private const int MostQuads = 64;
    private const int MostGlyphRuns = 32;
    private const int MostGlyphs = 1024;

    // How wide and tall one page of the box's glyph atlas is, in pixels, and how many pages it has: room for
    // a note of every character a report keeps, at PixelSize.
    private const int AtlasPageSize = 1024;
    private const int AtlasPages = 2;

    // How much glyph coverage one pass of the loading thread may rasterize, in pixels. A box of text arrives
    // at once, as the tools' panel does, where a tick is a handful of digits.
    private const int GlyphPixelsPerPass = 256 * 1024;

    private readonly MomentRequests _requests;
    private readonly NoteBox _box;
    private readonly MomentReporting _reporting;
    private readonly GlyphSupply _glyphs;
    private readonly int _font;

    private readonly UiDrawList _list = new(
        new DrawQuad[MostQuads], new DrawGlyphRun[MostGlyphRuns], new LaidOutGlyph[MostGlyphs]);

    // The world and the session a report's copy is taken from, which exist only once the simulation has been
    // built: a request before that is refused rather than answered with a copy of nothing.
    private World? _world;
    private PlaySession? _session;

    // The fingerprint of the content this run loaded, written into the save's own head so a reader who
    // brings the wrong packs is refused by the save and not only by the manifest beside it.
    private readonly ContentFingerprint _content;

    private TextDrawer? _text;
    private UiDrawer? _drawer;
    private bool _drewItsLastFrame;

    private TheMomentsOfTheSample(
        GameHost host,
        MomentRequests requests,
        NoteBox box,
        GlyphSupply glyphs,
        int font,
        RunFacts run,
        ContentFingerprint content,
        JsonLinesLog log)
    {
        _content = content;
        _requests = requests;
        _box = box;
        _glyphs = glyphs;
        _font = font;
        _reporting = new MomentReporting(
            host,
            requests,
            box,
            run,
            TheFactsOfThisRun.TheMachineItDrawsWith(host),
            this.CopyTheWorld,
            log.CreateLogger(LogCategory));
    }

    /// <summary>What the run's log calls the lines the report surface writes.</summary>
    internal const string LogCategory = "mercator.moments";

    /// <summary>
    /// The pack folder every build of the program adds to its load order: the engine's own, which holds the
    /// key a report is collected on and the defs the note box is built out of.
    /// </summary>
    internal static string ThePackItAdds => MomentReporting.PackFolder;

    /// <summary>What that pack calls itself, which is how a load order names it.</summary>
    internal static string ThePackIdItAdds => "mercator.moments";

    /// <summary>
    /// The view the box is drawn in, opened after the scene's own and after the tools' so the box lands over
    /// everything the frame already holds.
    /// </summary>
    internal static NamespacedId View => new("sample.scene:the-note-box");

    /// <summary>How many sprites one frame of the box may put on the GPU, on top of the scene's own.</summary>
    internal static int MostSpritesAFrame => MostQuads + MostGlyphs;

    /// <summary>Whether the box is up right now, which is when it holds the whole keyboard.</summary>
    internal bool TheBoxIsOpen => _box.IsOpen;

    /// <summary>How the report this run asked for is going, or none where it has asked for none.</summary>
    internal HowTheReportIsGoing? TheReport => _reporting.TheReport;

    /// <summary>
    /// How many atlas pages of the box's text still have rows on their way to the GPU. The drawer refuses to
    /// be given up while any has, so this is what a run draws out before letting go of it, and not how many
    /// glyphs were rasterized: the last glyph of a box is rasterized frames before the page carrying it has
    /// landed (<c>TextDrawer.Dispose</c>).
    /// </summary>
    internal int PagesWaitingForTheGpu => _text?.Report.PagesWaitingForTheGpu ?? 0;

    /// <summary>
    /// Builds the report surface over <paramref name="host"/> out of what the load published, hands it to it
    /// as its interface step, and answers the composition the caller disposes and then draws with
    /// <see cref="DrawOverWhateverIsShowing"/>. Reports go under <paramref name="reportsFolder"/> and carry
    /// the lines <paramref name="recentLog"/> kept. The font is the one the sample's own packs ship, read
    /// again for the box's own atlas.
    /// </summary>
    /// <exception cref="InvalidOperationException">The sample's packs hold no font to draw the box in.</exception>
    internal static TheMomentsOfTheSample Over(
        GameHost host,
        PackSet packs,
        JsonLinesLog log,
        ScreenLibrary screens,
        ThemeLibrary themes,
        string reportsFolder,
        RecentLines? recentLog,
        RunFacts run,
        ContentFingerprint content)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(log);
        var logger = log.CreateLogger("engine:text");
        var fonts = new FontLibrary(TrueTypeFonts.Read, SampleSceneRun.LargestFontBytes, logger);
        var registered = fonts.RegisterFromPacks(packs.Lookup, SceneView.TickFont);
        if (registered.Error is { } error)
        {
            throw new InvalidOperationException($"The note box's font could not be found in the packs: {error}.");
        }

        GlyphWorkThread.Once(() => fonts.Load());
        if (!fonts.TryFace(registered.Font, out var face))
        {
            throw new InvalidOperationException("The note box's font was registered but never read.");
        }

        var moments = new TheMomentsOfTheSample(
            host,
            new MomentRequests(reportsFolder, TimeProvider.System, new MomentReportLimits(), recentLog),
            new NoteBox(screens, themes, TimeProvider.System, face, PixelSize),
            new GlyphSupply(
                new GlyphAtlas(AtlasPageSize, AtlasPages, padding: 1), fonts, GlyphPixelsPerPass, logger),
            registered.Font,
            run,
            content,
            log);
        return moments;
    }

    /// <summary>
    /// Tells the surface which world and session a report's copy is taken from. Called where the world is
    /// built, on the thread that owns it and before the thread that advances it exists.
    /// </summary>
    internal void TheRunPlays(World world, PlaySession session)
    {
        _world = world;
        _session = session;
    }

    /// <summary>
    /// What the report took of this frame's input, which is what a game hands its host as its interface
    /// step. Called every frame, open box or not: this is where a press is read, where a copy of the world
    /// and a finished report are taken, and where the box closes once its last word has stood.
    /// </summary>
    internal TakenInput WhatTheReportTook(InputState input) => _reporting.WhatTheReportTook(input);

    /// <summary>Asks for a report of this moment, as the key bound to it does.</summary>
    internal void AskForAReport() => _reporting.AskForAReport();

    /// <summary>Draws the box over whatever <paramref name="host"/> is already showing.</summary>
    internal void DrawOverWhateverIsShowing(GameHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.OpenView(View, this.Draw);
    }

    /// <summary>
    /// Where one of the box's controls stands in the window, for a run whose line drives the flow itself.
    /// Empty while the box is closed, there being nothing to point at.
    /// </summary>
    internal (int X, int Y, int Width, int Height) WhereTheBoxsControlIs(string id)
    {
        var over = _box.Tree.RectangleOf(_box.Tree.WidgetOf(id));
        return (over.X, over.Y, over.Width, over.Height);
    }

    /// <summary>
    /// Registers the note box's view model, which the load that reads its pack checks every binding of the
    /// pack's layout against. Called before that load, as the box asks.
    /// </summary>
    internal static void RegisterTheViewModel(ViewModelTypes views) => NoteBox.RegisterTheViewModel(views);

    /// <summary>
    /// Rasterizes the glyphs the box's frames asked for and carries the atlas pages to the GPU, answering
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
    /// Lets the outstanding requests and the atlas pages the box drew from go. The pages are the host's
    /// renderer's textures, so this happens before the host that owns it is disposed.
    /// </summary>
    public void Dispose()
    {
        _requests.Dispose();
        if (_drewItsLastFrame)
        {
            _text?.Dispose();
        }
    }

    // The copy of the world a report carries, taken on the simulation thread between two ticks: the snapshot
    // and the saved stores are copies, and the writing, compressing and file are left to the report's own
    // thread (Mercator.Host.CopyTheState). A request that arrives before the simulation was built is told
    // there was nothing to copy rather than given a copy of nothing.
    private StateOfTheMoment CopyTheWorld(long tick)
    {
        if (_world is not { } world || _session is not { } session)
        {
            return new StateOfTheMoment(tick, Write: null, NotCopied: "the run had not built its world yet");
        }

        var contents = new SaveContents
        {
            Snapshot = WorldSnapshot.Of(world),
            Modules = SavedModule.AllOf(world),
            Stores = SavedStoreVersion.AllOf(world),
            Session = session.StateToSave(),
            Content = _content,
        };
        return new StateOfTheMoment(tick, to => SaveWriter.Write(to, contents), NotCopied: null);
    }

    // One frame of the box: its draw list written and drawn over whatever the scene and the tools put in the
    // frame. The report surface lays the box out in the host's interface step, before this runs, so a click
    // reported there was tested against the boxes this frame draws. A closed box draws nothing at all.
    private void Draw(ViewFrame frame)
    {
        if (!_box.IsOpen)
        {
            return;
        }

        _text ??= new TextDrawer(frame.Renderer, _glyphs);
        _drawer ??= new UiDrawer(frame.Renderer, _text);
        _text.StartFrame();
        _list.StartFrame(_box.Tree.RectangleOf(WidgetTree.Root));
        _box.Tree.WriteDrawList(_list);
        _drawer.Draw(_list, UiScale.One, _font);
    }
}
