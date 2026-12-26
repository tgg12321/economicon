// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.DevTools;
using Economicon.Host;
using Economicon.Persistence;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// Everything the scene does before its first measured frame: the <c>core-load</c> recording written by a run
/// of the shipped scenario and timed tick by tick, that recording opened on the playback, the host started
/// over it and held, the tools opened on their own key with the scrubber panel showing, and the setup frames
/// that fill the glyph atlas.
/// </summary>
internal sealed partial class ReplayScrubLoad
{
    // The world the scene's log writes under: one world, which is the playback's.
    private const int WorldOfTheScene = 1;

    // Ticks of the recording left out of its own median, after the world's fill ticks: core-load's own
    // warm-up, where the free list and the tables reach the shape a long run holds them in
    // (EngineSuite.CoreLoadBudgets). Measuring the reference over the same shape of ticks core-load measures
    // its own over is what makes the two medians comparable.
    private const int WarmUpTicksOfTheRecording = 300;

    // How long the setup gives the host to answer the control that holds the playback: generous, because it
    // is a deadline against a hang on a PC the owner games on and not a budget.
    private static readonly TimeSpan GiveUpOnTheControl = TimeSpan.FromSeconds(60);

    private readonly ModuleCatalog _catalog = null!;
    private readonly TimeControls _controls = null!;

    /// <summary>The ticks the recorded run timed, which its own median is taken from.</summary>
    internal long RecordedTicksTimed => _recordedTicks.Count;

    // The recording, written by the same run the econ run verb writes one with, over the shipped core-load
    // scenario at the shape's own world size and thread count. Hitch capture is off and no trace is written:
    // what this run's median is used for is the plain cost of a core-load tick on these eight threads, read
    // against the playback's, so nothing the goal does not ask for is in it.
    private ScenarioRun TheRecordedRun()
    {
        var file = ScenarioFile.ReadFrom(EngineSuite.ShippedCoreLoadScenario);
        var scenario = file with
        {
            Ticks = _shape.RecordingTicks,
            Settings = file.Settings with
            {
                MaximumEntities = _shape.Entities,
                WorkerThreads = _shape.Threads,
            },
        };
        var run = ScenarioRun.Start(
            scenario,
            _catalog,
            RunFolder.New(_runs.Path, TimeProvider.System),
            TimeProvider.System,
            _jobs,
            writesTrace: false,
            capturesHitches: false);
        try
        {
            this.RecordEveryTickOf(run);
            return run;
        }
        catch
        {
            run.Dispose();
            throw;
        }
    }

    // Every tick of the recording, each timed on the wall clock the bench times a tick by
    // (ScenarioMeasurement). The world's fill ticks and core-load's own warm-up are left out: they are the
    // world's setup and not a tick at the size it churns at.
    private void RecordEveryTickOf(ScenarioRun run)
    {
        var untimed = TheFillTicks() + int.Min(WarmUpTicksOfTheRecording, _shape.RecordingTicks / 2);
        for (var tick = 0; tick < _shape.RecordingTicks; tick++)
        {
            var at = Stopwatch.GetTimestamp();
            var advanced = run.AdvanceTick();
            var took = Stopwatch.GetTimestamp() - at;
            if (!advanced)
            {
                throw new InvalidOperationException(
                    "A tick of the recorded run did not advance: "
                    + string.Join("; ", run.Errors.Select(error => error.Message)));
            }

            if (tick >= untimed)
            {
                _recordedTicks.Add(ScenarioMeasurement.Nanoseconds(took, Stopwatch.Frequency));
            }
        }
    }

    // The ticks the world spends reaching the size it churns at, each spawning one churn's worth and removing
    // none (CoreLoadModule.FillTicks).
    private int TheFillTicks() => _shape.Entities / _shape.ChurnPerTick;

    // The recording as the run left it on disk. The run still holds the file open for writing, so it is
    // opened for sharing rather than through File.OpenRead, as the engine suite's replay scenario opens it.
    private Replay TheRecordingItWrote()
    {
        // Flushed and not finished: every command and checkpoint of every tick reaches the file, while the run
        // keeps its report open so its own numbers stay readable.
        _recordedRun.FlushTheReplay();

        using var file = new FileStream(
            _recordedRun.Folder.PathOf(RunFiles.Replay),
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite);
        _replayBytes = file.Length;
        return Replay.ReadFrom(file, new ReplayReadLimits());
    }

    // The playback the scrub builds, and builds again for a jump behind where it stands. It runs on the
    // scene's own pool of eight - the pool the recorded run ticked on - so the two tick medians of one pass
    // are of the same threads. Called on the scrub's own thread.
    private ReplayedRun ThePlaybackOf(Replay replay)
    {
        // A sampler of its own for every world: a world registers its series into the sampler it is given and
        // a sampler takes the series of one world alone. They are disposed with the scene, once the scrub's
        // thread has been joined.
        var metrics = new MetricSampler(SamplesKept);
        lock (_playbackMetrics)
        {
            _playbackMetrics.Add(metrics);
        }

        return ReplayedRun.Of(
            replay,
            _catalog.New,
            new ReplayWorldHost
            {
                Time = TimeProvider.System,
                Log = _log,
                Metrics = metrics,
                Profiler = new Profiler(TimeProvider.System, SamplesKept, _shape.Threads),
                Jobs = _jobs,
            });
    }

    // The catalog the recording and the playback are both built from: the engine's own core-load module at the
    // shape's size. Its ID and version are the module's own whatever its size, so the recording's module list
    // is the playback's and a smaller world replays exactly as the full one does.
    private ModuleCatalog TheCatalogOfTheShape() =>
        new(() => new CoreLoadModule(_shape.Entities, _shape.ChurnPerTick, _shape.FieldRows));

    private GameHost TheHost() =>
        new(
            _log,
            new RendererSettings(
                RendererSettings.DefaultFramesInFlight,
                MostPanelQuads + MostPanelGlyphs,
                RendererSettings.DefaultUploadBytesPerFrame),
            _shape.Width,
            _shape.Height,
            windowTitle: null,
            visible: _shape.VisibleWindow);

    // The font the panel is drawn in and the atlas its characters are rasterized into, as the devtools scenes
    // read them: the benchmark font beside the binary, registered first and so numbered first.
    private static (FontLibrary Fonts, GlyphSupply Glyphs) TheFontAndItsGlyphs(JsonLinesLog log)
    {
        var logger = log.CreateLogger("bench:replay-scrub");
        var fonts = new FontLibrary(TrueTypeFonts.Read, TextScreen.LargestFontBytes, logger);
        fonts.Register(TextScreen.BodyFontId, TextScreen.ReadTheFontFile());
        fonts.Load();
        return (
            fonts,
            new GlyphSupply(
                new GlyphAtlas(AtlasPageSize, AtlasPages, AtlasPadding), fonts, GlyphPixelsPerPass, logger));
    }

    private static IFontFace TheFaceOf(FontLibrary fonts)
    {
        if (!fonts.TryFace(Font, out var face))
        {
            throw new PlatformException("The replay-scrub scene's font could not be read.");
        }

        return face;
    }

    // No line is typed into this scene's console and none is run: what the row measures is the scrubber panel
    // beside a jump, and a game whose console answers nothing answers exactly this way.
    private static int NoLineIsRun(ReadOnlySpan<char> line, Span<char> answer)
    {
        _ = line;
        return Written("this scene runs no console line.", answer);
    }

    // No tunable is driven by this scene, and a game whose modules registered none answers exactly this way.
    private static int NoTunableIsChanged(ReadOnlySpan<char> tunable, ReadOnlySpan<char> value, Span<char> answer)
    {
        _ = tunable;
        _ = value;
        return Written("this scene registers no tunables.", answer);
    }

    // The panel's own Open: the scene plays back one recording it wrote itself, so nothing is opened by name
    // here. Never called by a pass, which types no name into the panel and clicks nothing.
    private static int TheRecordingIsAlreadyOpen(ReadOnlySpan<char> named, Span<char> answer)
    {
        _ = named;
        return Written("this scene plays back one recording of its own.", answer);
    }

    // One answer written where the tools asked for it, cut to the room they gave.
    private static int Written(ReadOnlySpan<char> shown, Span<char> answer)
    {
        var written = shown[..Math.Min(shown.Length, answer.Length)];
        written.CopyTo(answer);
        return written.Length;
    }

    // Everything between a built host and the first frame a caller runs: the renderer's own rectangle texel
    // carried to the GPU, the host's simulation started over the playback and held there, the panel's view
    // opened, the tools opened on the key their pack binds, the recording opened, and setup frames enough to
    // fill the glyph atlas.
    private void StartTheFrames()
    {
        HostStart.CarryTheRectangleTexelToTheGpu(_host, _shape.Width, _shape.Height);
        _host.InputStep = this.TakeTheFramesInput;
        _host.OpenView(PanelViewId, this.DrawThePanel);
        _host.StartSimulation(
            HostWorkers,
            OrderCapacity,
            OrderPayloadBytes,
            _ => new SessionPort(
                _scrub.TryPlayTheNextTick,
                (_, type, _) => _scrub.RefuseACommand(type),
                () => _scrub.NextTick,
                _scrub.StateHashNow,
                takeEvents: null,
                _scrub.WriteTheState));

        ToolsOverAHost.OpenOnTheirOwnKey(_host, _screen, this.RunFrame);
        this.HoldThePlayback();
        this.OpenTheRecording();
        this.FillTheAtlas();
    }

    // The playback held at the tick it has finished, through the tools' own controls, so the only ticks of the
    // pass are the jump's: a run going on at its own rate would play ticks of its own beside the jump and the
    // playback's tick times would be two measurements under one name.
    private void HoldThePlayback()
    {
        if (!_controls.Pause())
        {
            throw new InvalidOperationException("The playback would not take the control that holds it.");
        }

        var giveUpAt = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * GiveUpOnTheControl.TotalSeconds);
        while (_controls.Waiting)
        {
            if (Stopwatch.GetTimestamp() > giveUpAt)
            {
                throw new InvalidOperationException(
                    "The playback never answered the control that holds it.");
            }

            this.RunFrame();
            _ = _controls.ReadWhatTheRunAnswered();
        }
    }

    // The recording open on the playback, and the world it holds built, before the first frame a caller runs:
    // building it is the longest piece of work the playback's thread does and no frame of a pass may pay for
    // it. The playback then stands before the first tick of the recording, which is where the jump starts.
    private void OpenTheRecording()
    {
        _scrub.Open(_recording);
        _scrub.WaitUntilItStands();
        if (_scrub.Stop is { } stop)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"The scene's own recording was refused at tick {stop.Tick}: {stop.Reason}"));
        }
    }

    // Every character the panel draws reaches the atlas and the GPU before the first frame a caller runs, so
    // no measured frame rasterizes, uploads or allocates for something it has not seen. The frames this takes
    // are the scene's own and are forgotten afterwards.
    private void FillTheAtlas()
    {
        var quiet = 0;
        var frames = 0;
        while (quiet < QuietFramesThatFillTheAtlas)
        {
            if (frames >= MostSetupFrames)
            {
                throw new InvalidOperationException(FormattableString.Invariant(
                    $"The scene's glyphs were still arriving after {frames} frames of warm-up."));
            }

            var cached = _text?.Report.Atlas.GlyphsCached ?? 0;
            this.RunFrame();
            _work.WaitForThePassAskedFor();
            var settled = _text is { Report: var text }
                && text.Atlas.GlyphsCached == cached
                && text.GlyphsPending == 0
                && text.PagesWaitingForTheGpu == 0;
            quiet = settled ? quiet + 1 : 0;
            frames++;
        }

        _frame = 0;
        _framesRun = 0;
        _framesWhileJumping = 0;
    }

    // What the host runs after its pump and before its bindings resolve, which is the one point of a frame on
    // the thread that draws where the tools' tree may be swapped (GameHost.InputStep).
    private TakenInput TakeTheFramesInput(InputState input)
    {
        var took = _tools.WhatTheToolsTook(input);
        _ = _controls.ReadWhatTheRunAnswered();
        return took;
    }

    // The panel's own view: the tools' tree refreshed - which is where the panel reads where the playback
    // stands - laid out over the window and written to a draw list.
    private void DrawThePanel(ViewFrame frame)
    {
        var drawer = this.TheDrawerOf(frame);
        _text!.StartFrame();
        frame.Renderer.UseCamera(
            RenderPass.Ui, OrthographicCamera.OverPixels(_shape.Width, _shape.Height));
        if (!_screen.IsOpen)
        {
            _panelQuads = 0;
            _panelGlyphs = 0;
            return;
        }

        _ = _screen.Refresh(_host.Tick);
        _panelList.StartFrame(_screen.Tree.RectangleOf(WidgetTree.Root));
        _screen.Tree.WriteDrawList(_panelList);
        drawer.Draw(_panelList, UiScale.One, Font);
        _panelQuads = _panelList.Quads.Length;
        _panelGlyphs = _panelList.Glyphs.Length;
    }

    // The one text drawer and interface drawer the view uses, made on the first frame a renderer exists in and
    // kept from then on: a measured frame makes neither.
    private UiDrawer TheDrawerOf(ViewFrame frame)
    {
        _text ??= new TextDrawer(frame.Renderer, _glyphs);
        return _drawer ??= new UiDrawer(frame.Renderer, _text);
    }

    private void RunOneGlyphPass() => _text?.SendGlyphsToTheGpu();

    // Frames until the atlas pages the last frames rasterized have reached the GPU, so the textures they are
    // carried into are disposed with no write still in flight (Economicon.Render.Texture.Dispose). The glyph
    // thread has stopped by now, so the pages left are whatever its last pass handed over.
    private void DrawUntilTheGpuHasEverything()
    {
        for (var frame = 0; frame < MostSetupFrames && _text?.Report.PagesWaitingForTheGpu > 0; frame++)
        {
            _ = _host.NextFrame(default);
        }
    }

    // Tolerant of what a half-built scene left unmade, as a scene holding SDL's process-wide state must be.
    // The playback goes before the pool its chunks run on and before the log its parts write to; the glyph
    // thread stops before the host that owns the atlas pages' textures.
    private void Release()
    {
        _work?.Dispose();
        this.DrawUntilTheGpuHasEverything();
        _scrub?.Dispose();
        _playbackTicks?.Dispose();
        _text?.Dispose();
        _host?.Dispose();
        _recordedRun?.Dispose();
        _runs?.Dispose();
        _jobs?.Dispose();
        foreach (var metrics in _playbackMetrics)
        {
            metrics.Dispose();
        }

        _log.Dispose();
    }
}
