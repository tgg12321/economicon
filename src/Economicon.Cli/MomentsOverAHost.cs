// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Host;
using Economicon.Moments;
using Economicon.Platform;
using Economicon.Reports;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// The engine's moment reports composed over a host the way a game's own program composes them, which is what
/// the scene that measures the report flow is built on
/// (<c>SampleScene.Run.TheMomentsOfTheSample</c>): the outstanding requests, the note box built out of the
/// report pack's own screen and theme, the report surface handed to the host as its interface step, and one
/// more view that draws the box over whatever the game is already drawing.
/// </summary>
/// <remarks>
/// Composed here through the public surface rather than by referencing the sample's program, because the
/// scene has to own the save's own write to hold the background completion and measure the frames that run
/// while it is held (<see cref="MomentReportLoad"/>, progress.md, T6). A text drawer and a glyph atlas of its
/// own, for the reason the sample's own composition has them: an atlas is sized for what is written into it,
/// and the box holds a sentence where the scene holds a tick's digits.
/// </remarks>
internal sealed class MomentsOverAHost : IDisposable
{
    /// <summary>How tall the box's text is drawn, in logical pixels: the size the sample draws it at.</summary>
    internal const int PixelSize = 13;

    // How much the box's drawing may hold in one frame: the panel, the field, the two controls and the line
    // it says, with room over for a note of the length a report keeps. The sample's own numbers.
    private const int MostQuads = 64;
    private const int MostGlyphRuns = 32;
    private const int MostGlyphs = 1024;

    // One page of the box's glyph atlas and how many pages it has: room for every character a report keeps.
    private const int AtlasPageSize = 1024;
    private const int AtlasPages = 2;

    // How much glyph coverage one pass of the glyph thread may rasterize, in pixels: a box of text arrives at
    // once, where a tick is a handful of digits.
    private const int GlyphPixelsPerPass = 256 * 1024;

    private readonly GameHost _host;
    private readonly MomentRequests _requests;
    private readonly NoteBox _box;
    private readonly MomentReporting _reporting;
    private readonly GlyphSupply _glyphs;
    private readonly int _font;

    private readonly UiDrawList _list = new(
        new DrawQuad[MostQuads], new DrawGlyphRun[MostGlyphRuns], new LaidOutGlyph[MostGlyphs]);

    private TextDrawer? _text;
    private UiDrawer? _drawer;
    private bool _theListHasBeenWritten;

    private MomentsOverAHost(
        GameHost host,
        MomentRequests requests,
        NoteBox box,
        GlyphSupply glyphs,
        int font,
        RunFacts run,
        CopyTheState copyTheWorld,
        JsonLinesLog log)
    {
        _host = host;
        _requests = requests;
        _box = box;
        _glyphs = glyphs;
        _font = font;
        _reporting = new MomentReporting(
            host,
            requests,
            box,
            run,
            TheMachineItDrawsWith(host),
            copyTheWorld,
            log.CreateLogger(LogCategory));
    }

    /// <summary>What the box's draw list being written is called where a slow frame names its parts.</summary>
    internal const string TheListOfTheBox = "box:list";

    /// <summary>And what putting that list on the GPU is called, which is where its glyphs reach it.</summary>
    internal const string TheBoxOnTheGpu = "box:gpu";

    /// <summary>What the scene's log calls the lines the report surface writes.</summary>
    internal const string LogCategory = "bench:moment-report";

    /// <summary>The pack folder the load order adds: the engine's own, which holds the key and the box.</summary>
    internal static string ThePackItAdds => MomentReporting.PackFolder;

    /// <summary>What that pack calls itself, which is how a load order names it.</summary>
    internal static string ThePackIdItAdds => "economicon.moments";

    /// <summary>The view the box is drawn in, opened after the scene's own so the box lands over it.</summary>
    internal static NamespacedId View => new("bench:the-note-box");

    /// <summary>How many sprites one frame of the box may put on the GPU, on top of the scene's own.</summary>
    internal static int MostSpritesAFrame => MostQuads + MostGlyphs;

    /// <summary>Whether the box is up right now, which is when it holds the whole keyboard.</summary>
    internal bool TheBoxIsOpen => _box.IsOpen;

    /// <summary>
    /// Whether what the box is drawn through is warmed: the text drawer with its glyph atlas pages and its
    /// buffers made, and the box's draw list written once. A frame that does either did work that happens
    /// once a run, and the frame of a press is where a player would be watching it
    /// (<see cref="WriteTheBoxsDrawListOnce"/>).
    /// </summary>
    internal bool TheBoxsDrawingIsWarmed => _drawer is not null && _theListHasBeenWritten;

    /// <summary>How the newest report is going, or none before the first press.</summary>
    internal HowTheReportIsGoing? TheReport => _reporting.TheReport;

    /// <summary>The request a press began and the note has not been submitted for, or none.</summary>
    internal MomentBeingCollected? Collecting => _reporting.Collecting;

    /// <summary>Why the last press got no report, or none when it got one.</summary>
    internal string? Refused => _reporting.Refused;

    /// <inheritdoc cref="MomentReporting.OneTimePiecesMade"/>
    internal int OneTimePiecesMade => _reporting.OneTimePiecesMade;

    /// <inheritdoc cref="MomentReporting.TheLongestPieceTookToMake"/>
    internal TimeSpan TheLongestPieceTookToMake => _reporting.TheLongestPieceTookToMake;

    /// <summary>The atlas pages of the box's text still on their way to the GPU.</summary>
    internal int PagesWaitingForTheGpu => _text?.Report.PagesWaitingForTheGpu ?? 0;

    /// <summary>
    /// Registers the note box's view model, which the load that reads its pack checks every binding of the
    /// pack's layout against. Called before that load, as the box asks.
    /// </summary>
    internal static void RegisterTheViewModel(ViewModelTypes views) => NoteBox.RegisterTheViewModel(views);

    /// <summary>
    /// The report surface over <paramref name="host"/>, built out of what the load published and handed to it
    /// as its interface step. Reports go under <paramref name="reportsFolder"/> and carry the lines
    /// <paramref name="recentLog"/> kept; <paramref name="copyTheWorld"/> is the caller's own copy of its
    /// world, run on the simulation's thread between two ticks, and <paramref name="face"/> the font the box
    /// is drawn in.
    /// </summary>
    internal static MomentsOverAHost Over(
        GameHost host,
        JsonLinesLog log,
        ScreenLibrary screens,
        ThemeLibrary themes,
        FontLibrary fonts,
        int font,
        IFontFace face,
        string reportsFolder,
        MomentReportLimits limits,
        RecentLines? recentLog,
        RunFacts run,
        CopyTheState copyTheWorld)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(log);

        return new MomentsOverAHost(
            host,
            new MomentRequests(reportsFolder, TimeProvider.System, limits, recentLog),
            new NoteBox(screens, themes, TimeProvider.System, face, PixelSize),
            new GlyphSupply(
                new GlyphAtlas(AtlasPageSize, AtlasPages, padding: 1),
                fonts,
                GlyphPixelsPerPass,
                log.CreateLogger("bench:note-box-text")),
            font,
            run,
            copyTheWorld,
            log);
    }

    /// <summary>
    /// What the report took of this frame's input, which is what a game hands its host as its interface step.
    /// Called every frame, open box or not.
    /// </summary>
    internal TakenInput WhatTheReportTook(InputState input) => _reporting.WhatTheReportTook(input);

    /// <summary>
    /// Whether every piece of the work a press needs only once has been made, which the frame step makes one
    /// of a frame. A scene draws until this is true before it measures anything.
    /// </summary>
    internal bool ThePressIsPreparedFor => _reporting.ThePressIsPreparedFor;

    /// <summary>Draws the box over whatever the host is already showing.</summary>
    internal void DrawOverWhateverIsShowing() => _host.OpenView(View, this.Draw);

    /// <summary>
    /// Writes the box's draw list once, outside any frame that draws it. The first write of a list walks the
    /// whole of the widget drawing path - every kind's own writing, and the runs of glyphs its text laid out -
    /// for the first time, which the frame of the first press used to pay for. Nothing is drawn and nothing
    /// of the renderer is touched, so a game calls it while it stands up, as this scene does.
    /// </summary>
    /// <remarks>
    /// The box has to be built, bound and laid out by then, which it is once the report surface says it has
    /// prepared everything a press needs (<see cref="ThePressIsPreparedFor"/>). The list is written over
    /// again by the first frame that draws the box, so what is written here is never shown.
    /// </remarks>
    internal void WriteTheBoxsDrawListOnce()
    {
        _list.StartFrame(_box.Tree.RectangleOf(WidgetTree.Root));
        _box.Tree.WriteDrawList(_list);
        _theListHasBeenWritten = true;
    }

    /// <summary>Where one of the box's controls stands in the window, for the line that clicks it.</summary>
    internal (int X, int Y, int Width, int Height) WhereTheBoxsControlIs(string id)
    {
        var over = _box.Tree.RectangleOf(_box.Tree.WidgetOf(id));
        return (over.X, over.Y, over.Width, over.Height);
    }

    /// <summary>
    /// Rasterizes the glyphs the box's frames asked for and carries its atlas pages to the GPU, answering how
    /// many were rasterized. Heavy one-off work, so a caller runs it off the thread that draws.
    /// </summary>
    internal int SendGlyphsToTheGpu() => _text?.SendGlyphsToTheGpu() ?? 0;

    /// <summary>
    /// Lets the outstanding requests and the atlas pages the box drew from go. The pages are the host's
    /// renderer's textures, so this happens before the host that owns it is disposed.
    /// </summary>
    public void Dispose()
    {
        _requests.Dispose();
        _text?.Dispose();
    }

    // The machine the run is on, with the graphics device and driver the host made: only the host knows
    // those and only once the device exists, so they are read after it has one.
    private static MachineFacts TheMachineItDrawsWith(GameHost host) =>
        MachineFacts.OfThisMachine() with
        {
            GraphicsDevice = host.GpuDevice,
            GraphicsDriver = host.GpuBackend,
        };

    // One frame of the box: its draw list written and drawn over whatever the scene put in the frame. The
    // report surface lays the box out in the host's interface step, before this runs, so a click reported
    // there was tested against the boxes this frame draws. A closed box puts nothing in the frame.
    private void Draw(ViewFrame frame)
    {
        // Made whether or not the box is over the game, and so in the first frame of the scene rather than in
        // the frame of the first press: the atlas pages and the buffers the box is drawn through are GPU
        // resources, and a press that made them made them where the player was watching (progress.md, T4).
        _text ??= new TextDrawer(frame.Renderer, _glyphs);
        _drawer ??= new UiDrawer(frame.Renderer, _text);
        if (!_box.IsOpen)
        {
            return;
        }

        using (OpenZone(TheListOfTheBox))
        {
            _text.StartFrame();
            _list.StartFrame(_box.Tree.RectangleOf(WidgetTree.Root));
            _box.Tree.WriteDrawList(_list);
            _theListHasBeenWritten = true;
        }

        using (OpenZone(TheBoxOnTheGpu))
        {
            _drawer.Draw(_list, UiScale.One, _font);
        }
    }

    // A zone of the profiler the host is drawing with, or none where it is recording nothing: opening one
    // then reads no clock (Economicon.Core.Zone).
    private Zone OpenZone(string name) => _host.Profiler is { } zones ? zones.OpenZone(name) : default;
}
