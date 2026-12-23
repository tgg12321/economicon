// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;
using Economicon.UI;
using Microsoft.Extensions.Logging;
using SampleBasePack;
using SampleScene.Presentation;

namespace Economicon.Cli;

/// <summary>
/// The combined frame the acceptance measures: the sample's own scene, drawn from what its session published
/// through the host, with the three load shapes in the same frame - 100,000 moving sprites over 8 textures,
/// 10,000 changing instances of a 1,000-triangle mesh over 4 materials, and 20,000 glyphs of which 2,000
/// change (work/m4-frame-bench/goal.md, <c>frame-load</c>). Every measured frame draws all of it; running the
/// three apart and adding their statistics is not the proof.
/// </summary>
/// <remarks>
/// The sample is composed, not rebuilt: its packs, its look, its world and its <see cref="SceneView"/> are
/// the sample's own, opened as a view of the host, and the load content is a second view drawn after it in
/// the same frame. The sample view gives the scene and interface passes their cameras, so the load view gives
/// only the overlays theirs. Everything a frame draws with is made on the frame the host first hands a
/// renderer over, and the setup frames before the first measured one carry it to the GPU: a measured frame
/// draws, and never loads, waits or allocates.
/// </remarks>
internal sealed partial class FrameLoad : IDisposable
{
    /// <summary>How wide the acceptance target is, in pixels.</summary>
    internal const int SceneWidth = 2_560;

    /// <summary>How tall the acceptance target is, in pixels.</summary>
    internal const int SceneHeight = 1_440;

    /// <summary>The moving sprites the acceptance frame draws (goal.md, <c>Performance</c>).</summary>
    internal const int SceneSprites = SpriteField.SceneSprites;

    /// <summary>
    /// The mesh instances the acceptance frame draws: one a tile of the 100 by 100 field, and the patch of
    /// ground under each of the sample's figures.
    /// </summary>
    internal const int MeshInstancesAFrame = (100 * 100) + SampleSceneModule.DefaultFigures;

    /// <summary>
    /// The frames a pass draws before the measured ones, for the reason the host rows have theirs: something
    /// of SDL's or the runtime's is paid once between the 64th and the 512th frame
    /// (<see cref="PresentationSuite"/>).
    /// </summary>
    internal const int Warmup = 512;

    /// <summary>The measured frames a pass runs: the 10,000 the acceptance asks of every drawn scene,
    /// rounded up to a whole power of two.</summary>
    internal const int Measured = 10_240;

    /// <summary>The workers the sample's own world runs on, which is what the sample itself starts.</summary>
    internal const int Workers = 1;

    /// <summary>The ticks a second the host runs the sample's session at: the fastest speed it allows.</summary>
    internal const int Rate = 40;

    // What the picture is painted over where nothing is drawn.
    private static readonly Rgba Background = new(12, 12, 12, 255);

    // Point sampling for the art sprites, which is what the art-load scene tells the renderer about its own
    // (SpritesLoad).
    private static readonly Material ArtMaterial = new(TextureFilter.Nearest);

    // A face of the readouts' own font file, registered while the measured frames run: FontLibrary.Load
    // reads and parses the file on the thread the glyphs are rasterized on, which is the real font load the
    // measured window has to contain (goal.md, "Loading and refill remain inside the measured proof"). The
    // readouts draw their body and heading faces and not this one, so nothing a frame draws changes with it.
    private static readonly NamespacedId FontReadWhileDrawing = new("benchpack:font-read-while-drawing");

    // The view the load content is drawn through, registered after the sample's own.
    private static readonly NamespacedId LoadView = new("benchpack:frame-load");

    // The orders one tick of the sample's session carries and the bytes they hold, which is what the sample's
    // own program gives it.
    private const int OrderCapacity = 16;
    private const int OrderPayloadBytes = 128;

    // Frames the setup may take to carry every texture, the mesh and the whole atlas to the GPU and to reach
    // a published tick. A load is tens of frames at the engine's upload rate; this leaves room for a slower
    // machine and still fails a scene that will never be ready rather than hanging the run.
    private const int MostSetupFrames = 4_096;

    private readonly bool _modded;
    private readonly FrameLoadBuffers _buffers;
    private readonly int _width;
    private readonly int _height;

    private readonly JsonLinesLog _log = new(Stream.Null, 1, LogLevel.Information);
    private readonly MetricSampler _metrics = new(8);
    private readonly SpriteField _sprites;
    private readonly MeshField _mesh;
    private readonly TextScreen _screen;
    private readonly FontLibrary _fonts;
    private readonly GlyphSupply _glyphs;
    private readonly ReadOnlyMemory<byte> _fontFile;
    private readonly ArtField _art;
    private readonly PackSet _packs;
    private readonly SceneView _view;
    private readonly GameHost _host;

    private TextWorkThread? _work;
    private TextDrawer? _text;
    private UploadRun? _meshUpload;
    private IRenderer? _theRenderer;
    private FramePass? _pass;
    private bool _resourceWorkAsked;
    private int _setupFrames;
    private FrameReport _render = null!;
    private OrthographicCamera _overlays;
    private int _appliedRate;
    private bool _paused;

    private int _frames;
    private int _measuredFrames;
    private int _frameWaits;
    private int _framesWithNoPublicationTick;
    private int _framesShortOfTheWholeScene;
    private int _leastScenePassSprites = int.MaxValue;
    private int _leastOverlayPassSprites = int.MaxValue;
    private int _leastUiPassSprites = int.MaxValue;
    private int _leastGlyphsDrawn = int.MaxValue;
    private int _mostSpritesSkipped;
    private int _mostMeshInstancesSkipped;
    private int _leastArtDrawn = int.MaxValue;
    private int _framesWhileTheArtArrived;
    private int _framesWhileTheGlyphsCameBack;
    private int _leastGlyphsWhileTheAtlasRefilled = int.MaxValue;
    private int _mostUploadBytesAFrame;
    private int _refillsSeen;
    private int _fontsRead;
    private long _firstShownTick = -1;
    private long _lastShownTick = -1;

    /// <summary>
    /// Opens the sample's packs for <paramref name="modded"/>, builds the host at
    /// <paramref name="width"/> by <paramref name="height"/> over the caller's
    /// <paramref name="buffers"/>, and lays out the load content for <paramref name="sprites"/> sprites and
    /// the textures of <paramref name="art"/>, whose files are written before this and loaded while the
    /// measured frames draw. No GPU resource of the content is made yet: the host hands a renderer over
    /// inside a frame alone.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A scene the content cannot be laid out over.</exception>
    /// <exception cref="InvalidOperationException">The sample's packs or its look could not be read.</exception>
    /// <exception cref="PlatformException">SDL could not start, or could not draw this scene.</exception>
    internal FrameLoad(
        bool modded, int sprites, int width, int height, FrameLoadBuffers buffers, GeneratedArt art)
    {
        ArgumentNullException.ThrowIfNull(art);

        _modded = modded;
        _buffers = buffers;
        _width = width;
        _height = height;

        // Before the host: content nothing can draw is refused with no GPU device made and SDL never started.
        _sprites = new SpriteField(sprites, width, height);
        _mesh = MeshField.OverPixels(width, height);
        _screen = new TextScreen(width, height);
        _art = new ArtField(art.Ids);
        _fontFile = TextScreen.ReadTheFontFile();

        // SDL is process-wide and a half-built scene would hold it for good, so whatever was made before a
        // failure is released here rather than waiting for a caller that has no object to dispose.
        PackSet? packs = null;
        GameHost? host = null;
        try
        {
            packs = OpenThePacks(modded);
            _fonts = TheReadoutsFonts(_log, _fontFile);
            _glyphs = TextScreen.SupplyOver(_fonts, _log.CreateLogger("bench:text"));
            host = TheHost(_log, buffers, width, height, packs, art);

            // After the host, whose bindings the packs' binding defs are read into: which key and which
            // button the sample's scene answers is the packs' business, as it is in the sample's own program.
            _view = new SceneView(
                buffers.PublicationRows,
                buffers.PublicationBuffers,
                TheLookOfTheSampleScene(packs, _log, host.Bindings));
        }
        catch
        {
            host?.Dispose();
            packs?.Dispose();
            _sprites.Dispose();
            _mesh.Dispose();
            _metrics.Dispose();
            _log.Dispose();
            throw;
        }

        _packs = packs;
        _host = host;
    }

    /// <summary>
    /// The frames this load draws before it starts observing, the scenario's own (<see cref="Warmup"/>)
    /// unless a caller asks for fewer: on a machine without a GPU one frame of this scene takes seconds, so
    /// a check that reads what a measured frame drew cannot wait 512 of them out
    /// (work/m4-frame-bench/progress.md, T3).
    /// </summary>
    internal int WarmupFrames { get; init; } = Warmup;

    /// <summary>
    /// The frames the scene took to be ready to measure, before any warm-up: a machine with no GPU draws each
    /// of them slowly, so what a run cost before it measured anything is in the report too.
    /// </summary>
    internal int SetupFrames => _setupFrames;

    /// <summary>The measured frames the pass has drawn.</summary>
    internal int MeasuredFrames => _measuredFrames;

    /// <summary>The publication tick the latest frame drew, or -1 before any drew one.</summary>
    internal long LastShownTick => _lastShownTick;

    /// <summary>Measured frames that waited on the GPU for their own submission instead of leaving it in flight.</summary>
    internal int FrameWaits => _frameWaits;

    /// <summary>Measured frames that found no published tick to draw.</summary>
    internal int FramesWithNoPublicationTick => _framesWithNoPublicationTick;


    public void Dispose()
    {
        // The glyph thread writes to the atlas pages' textures, so it stops before anything it writes to
        // goes; every texture and mesh belongs to the host's renderer, so all of them go before the host.
        _work?.Dispose();

        // Before the atlas pages and the upload run are released: the renderer refuses to release a mesh or
        // a texture it is writing to, and a pass cut short leaves the measured window's own mesh update and
        // its refilled atlas pages half carried over.
        DrawUntilTheGpuHasEverything();
        _text?.Dispose();
        _meshUpload?.Dispose();
        _sprites.Dispose();
        _mesh.Dispose();
        _host.Dispose();
        _packs.Dispose();
        _metrics.Dispose();
        _log.Dispose();
    }


    // What one frame of the load content does, drawn after the sample's own scene into the same frame: the
    // sprites move and are drawn into the scene pass the sample gave a camera, the mesh instances follow them
    // there, the brackets go into the overlays this view gives a camera of its own, and the readouts into the
    // interface pass. Nothing here allocates once the first frame has made the resources.
    private void DrawTheLoad(ViewFrame frame)
    {
        var renderer = frame.Renderer;
        _sprites.Prepare(renderer);
        _mesh.Prepare(renderer);
        _text ??= new TextDrawer(renderer, _glyphs);
        _meshUpload ??= TheMeshUpdateWaitingForItsFrame(renderer);
        _theRenderer ??= renderer;

        _mesh.ThrowIfTheGeometryFailed();
        _sprites.MoveAndDraw(renderer);
        _art.Draw(renderer, RenderPass.Scene, ArtMaterial, _width, _height, SpriteField.Textures);
        _mesh.DrawTheTiles(renderer, _frames);
        _meshUpload.Draw(renderer, _mesh.FirstMaterial, _mesh.Centre);
        renderer.UseCamera(RenderPass.Overlays, _overlays);
        _mesh.DrawTheBrackets(renderer);
        _text.StartFrame();
        _screen.Draw(_text, _fonts, _frames);
    }

    // The glyph thread's pass: the sample's tick glyphs and the readouts' own, rasterized and carried to the
    // GPU off the frame thread, as the sample's program and the text scene both do (design section 4.2).
    private void RunOneGlyphPass()
    {
        AskForTheResourceWorkOfTheMeasuredWindow();

        // The readouts' own fonts are read here and not at setup, as the text scene reads its: a frame that
        // finds a face missing draws without it, and the setup frames go on until every glyph has arrived.
        _fontsRead += _fonts.Load();
        _view.SendGlyphsToTheGpu();
        _text!.SendGlyphsToTheGpu();
    }


    // What one measured frame does: pump, draw both views, and observe what the frame held. Nothing here
    // allocates.
    private void Frame()
    {
        _frames++;
        _render = _host.NextFrame(Background);
        _work!.Wake();
        if (_frames <= this.WarmupFrames)
        {
            ObserveTheTickThisFrameShowed(measured: false);
            return;
        }

        _measuredFrames++;
        if (_render.CompletedFrame == _render.SubmittedFrame)
        {
            // The queue was drained when the frame ended, so this frame waited on the GPU for its own
            // submission instead of leaving it in flight (the host rows check the same thing).
            _frameWaits++;
        }

        ObserveTheTickThisFrameShowed(measured: true);
        ObserveWhatThisFrameDrew();
        ObserveTheResourceWorkThisFrameSaw();
    }

    private void ObserveTheTickThisFrameShowed(bool measured)
    {
        if (_host.Report.PublicationTick is not { } shown)
        {
            if (measured)
            {
                _framesWithNoPublicationTick++;
            }

            return;
        }

        if (_firstShownTick < 0 || (measured && _measuredFrames == 1))
        {
            _firstShownTick = shown;
        }

        _lastShownTick = shown;
    }

    // Every measured frame holds the whole composition or the pass says so: the sprites of the field, the
    // sample's figures and the mesh's horizon line in the scene pass, the brackets over them, every glyph of
    // the readouts and the tick's own digits in the interface pass, and one mesh instance a tile with the
    // ground under each figure. A frame short of any of them drew less than the scene it reports.
    private void ObserveWhatThisFrameDrew()
    {
        var scene = _render.Passes[(int)RenderPass.Scene];
        var overlays = _render.Passes[(int)RenderPass.Overlays].SpritesDrawn;
        var ui = _render.Passes[(int)RenderPass.Ui].SpritesDrawn;
        var text = _text!.Report;
        var glyphs = text.GlyphsDrawn;

        // The art sprites this frame held: every texture the field asked the frame for was either drawn or
        // skipped for want of its pixels, so what is left of the scene pass is the composition's own however
        // much of the load had arrived.
        var artAsked = _art.AskedWhenItLastDrew;
        var artDrawn = artAsked - _render.SpritesSkipped;
        var newMeshes = _meshUpload!.Drawn;

        // The refill empties the atlas while the frames draw, so the frames until its glyphs are back draw
        // fewer of them. Those frames are counted as their own number and are not frames short of the scene:
        // what the refill may not do is cost a frame its budget (goal.md).
        var glyphsComingBack = text.Atlas.Pending > 0 || text.PagesWaitingForTheGpu > 0;

        _leastScenePassSprites = Math.Min(_leastScenePassSprites, scene.SpritesDrawn - artDrawn);
        _leastOverlayPassSprites = Math.Min(_leastOverlayPassSprites, overlays);
        _leastArtDrawn = Math.Min(_leastArtDrawn, artDrawn);
        if (glyphsComingBack)
        {
            // The glyphs of a frame drawn while the refilled atlas is filling again are the refill's number
            // and not the screen's, so they are kept as the refill's own (FrameLoad.Resources).
            _leastGlyphsWhileTheAtlasRefilled = Math.Min(_leastGlyphsWhileTheAtlasRefilled, glyphs);
        }
        else
        {
            _leastUiPassSprites = Math.Min(_leastUiPassSprites, ui);
            _leastGlyphsDrawn = Math.Min(_leastGlyphsDrawn, glyphs);
        }

        _mostSpritesSkipped = Math.Max(_mostSpritesSkipped, _render.SpritesSkipped);
        _mostMeshInstancesSkipped = Math.Max(_mostMeshInstancesSkipped, _render.MeshInstancesSkipped);
        if (scene.SpritesDrawn - artDrawn != this.ScenePassSprites
            || overlays != MeshField.SpritesAFrame - MeshField.SpritesInTheScenePass
            || scene.MeshInstancesDrawn != this.MeshInstances + newMeshes
            || _render.SpritesSkipped > artAsked
            || _render.MeshInstancesSkipped > 0
            || (!glyphsComingBack && (ui < TextScreen.Glyphs || glyphs != TextScreen.Glyphs)))
        {
            _framesShortOfTheWholeScene++;
        }
    }

    // Read straight after the frame the pass has just drawn, while the host's and the renderer's reports still
    // hold it: the pass keeps this until the GPU reports the frame finished (FrameEvidence).
    private FrameEvidence Evidence() => new(
        _render.SubmittedFrame,
        _host.Report.PublicationTick,
        _render.CpuTimeToSubmit,
        CpuFrameTime: default,
        _render.DrawCalls,
        _render.SpritesDrawn,
        _render.MeshInstancesDrawn);

    // The pass ends with frames still in flight; draining them lets the last of them be measured too.
    private void Drain() => _host.WaitForFrame();
}
