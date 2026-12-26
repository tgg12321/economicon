// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.DevTools;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;
using Economicon.UI;

namespace Economicon.Cli;

/// <summary>
/// Everything the scene does between a written recording and its first measured frame: the host started over
/// the playback and held there, the tools opened on their own key with the scrubber panel showing, the
/// recording opened, and the setup frames that carry the panel's every digit into the glyph atlas. The
/// recording itself is written in <c>ReplayScrubLoad.Recording.cs</c>.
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

    // The widget of the tools' own pack the setup clicks to hold the playback, which is how a developer holds
    // one (.claude/rules/visibility.md: a screen is driven by widget ID).
    private const string HoldButton = "economicon.devtools:pause";

    // How far a jump of the setup's own carries the playback before the measured window. The panel writes the
    // tick the playback stands at, so the atlas holds only the digits of the ticks it has drawn: a four-digit
    // count carries every digit through it, and a digit first drawn inside the window would be rasterized
    // there and cost the glyph thread bytes the row is held to none of (progress.md, T7).
    private const int TicksThatWarmThePanel = 1_234;

    // How many frames that warm jump may take before the scene gives up on it. It is a jump of a thousand
    // ticks beside frames of tens of microseconds, so it takes tens of thousands of them.
    private const int MostFramesWarmingThePanel = 1 << 20;

    // How long the setup gives the host to answer the control that holds the playback: generous, because it
    // is a deadline against a hang on a PC the owner games on and not a budget.
    private static readonly TimeSpan GiveUpOnTheControl = TimeSpan.FromSeconds(60);

    private readonly ModuleCatalog _catalog = null!;
    private readonly TimeControls _controls = null!;
    private WorkerBytes _workers = null!;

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
        this.WarmThePanelOverAJumpOfItsOwn();
        this.FillTheAtlas();
    }

    // The playback held at the tick it has finished, through the tools' own controls, so the only ticks of the
    // pass are the jump's: a run going on at its own rate would play ticks of its own beside the jump and the
    // playback's tick times would be two measurements under one name.
    private void HoldThePlayback()
    {
        var refusal = _screen.ClickAndGiveWhatIsBound(HoldButton, _tools.AtMilliseconds);
        if (refusal != InputRefusal.None)
        {
            throw new InvalidOperationException(
                $"The button that holds the playback was not clicked: {refusal}.");
        }

        // The tools read what the run answered in their own refresh, which is inside the frame below.
        var giveUpAt = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * GiveUpOnTheControl.TotalSeconds);
        while (_controls.Waiting)
        {
            if (Stopwatch.GetTimestamp() > giveUpAt)
            {
                throw new InvalidOperationException("The playback never answered the control that holds it.");
            }

            this.RunFrame();
        }

        if (!_controls.Paused)
        {
            throw new InvalidOperationException("The playback did not hold where the control asked it to.");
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

    // A jump of the setup's own, with frames drawn all the way through it, so the panel has written the tick
    // in every digit before the measured window begins. The playback is then carried back to the recording's
    // first tick, which rebuilds its world, so the measured jump re-simulates the whole recording as a jump
    // from a standing start does.
    private void WarmThePanelOverAJumpOfItsOwn()
    {
        _scrub.JumpTo(long.Min(TicksThatWarmThePanel, _shape.TickJumpedTo - 1));
        for (var frame = 0; frame < MostFramesWarmingThePanel && _scrub.Jumping; frame++)
        {
            this.RunFrame();
            _work.WaitForThePassAskedFor();
        }

        _scrub.WaitUntilItStands();
        _scrub.JumpTo(0);
        _scrub.WaitUntilItStands();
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

        // One reading of the pool for every pass, made here so the threads it meets are the threads that will
        // run the jump's ticks, as every core-load scenario's reading is (EngineSuite.CoreLoadScenario).
        _workers = new WorkerBytes(_jobs, _shape.Threads);
        _frame = 0;
        _framesRun = 0;
        _framesWhileJumping = 0;
    }

    // What the host runs after its pump and before its bindings resolve, which is the one point of a frame on
    // the thread that draws where the tools' tree may be swapped (GameHost.InputStep).
    private TakenInput TakeTheFramesInput(InputState input) => _tools.WhatTheToolsTook(input);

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
