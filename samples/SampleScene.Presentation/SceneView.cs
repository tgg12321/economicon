// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;
using Economicon.UI;
using SampleBasePack;

namespace SampleScene.Presentation;

/// <summary>
/// The sample's scene as a frame draws it: a patch of ground under each published figure and a pack-backed
/// sprite on it, placed where the figure stands and tinted by the colour it published. It reads the host's
/// completed publication leases and never the live stores the sim writes, which is what lets it draw while a
/// tick runs.
/// </summary>
public sealed class SceneView
{
    // A square: four corners and the two triangles over them.
    private const int GroundCorners = 4;
    private const int GroundIndices = 6;

    private readonly Publication<PublishedSceneFigure> _reader;
    private readonly SceneLook _look;

    // What the scene plays, or null on a run that was not asked for sound. A run with no sound never calls a
    // line of the audio assembly, so a host built without a device draws exactly as it did before.
    private readonly SceneSounds? _sounds;

    // Read once: an ID keeps the text it was read from in pieces, so naming the def on every frame would
    // allocate a frame's worth of strings for an answer that never changes.
    private readonly NamespacedId _groundMaterial = GroundMaterial;
    private readonly NamespacedId _pointAction = PointAction;

    // The tick's text as the layout placed it, laid out again only when the tick a frame draws changes, so
    // the frames between cost nothing but the drawing.
    private readonly LaidOutGlyph[] _tick = new LaidOutGlyph[MostTickCharacters];
    private int _tickGlyphs;
    private long? _laidOutTick;
    private ArtTexture? _figure;
    private Mesh? _ground;
    private Task? _groundUpload;
    private TextDrawer? _text;

    /// <summary>
    /// Keeps <paramref name="bufferCount"/> buffers of <paramref name="figures"/> rows, each with room for
    /// the tick before's values as well, which is what the scene's publication hands over.
    /// </summary>
    /// <paramref name="look"/> is what the packs give the scene to draw with, read off the frame thread and
    /// handed over: the view prepares the pictures its materials name and builds its text drawer on the first
    /// frame, and reads nothing from a file itself. <paramref name="sounds"/> is what the scene plays, or
    /// null for a run that makes none, in which case no frame reaches a sound at all.
    /// <exception cref="ArgumentNullException"><paramref name="look"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than the hand-over needs (<see cref="PublicationHandover{T}.MinimumBufferCount"/>), or
    /// fewer than one figure.
    /// </exception>
    public SceneView(int figures, int bufferCount, SceneLook look, SceneSounds? sounds = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(figures, 1);
        ArgumentNullException.ThrowIfNull(look);
        _look = look;
        _sounds = sounds;
        this.Handover = new PublicationHandover<PublishedSceneFigure>(bufferCount, figures, previousValues: true);
        _reader = new Publication<PublishedSceneFigure>(this.Handover, new PublishedSceneWriter());
    }

    /// <summary>The picture every figure is drawn with, which a pack ships and a later pack may replace.</summary>
    public static NamespacedId FigureArt => new("sample:figure");

    /// <summary>How many pixels wide and tall the figure's picture is, and how much of it a sprite shows.</summary>
    public static int FigureTexels => 8;

    /// <summary>How many pixels a figure covers on screen, and how far apart two whole units stand.</summary>
    public static int FigurePixels => 16;

    /// <summary>
    /// The material the ground under a figure is drawn with. What colour that is, and whether it carries a
    /// picture, is the def's and a mod's business: nothing here says it.
    /// </summary>
    public static NamespacedId GroundMaterial => new("sample.scene:tile");

    /// <summary>
    /// The font the tick is written in, which a pack ships and a later pack may replace. A caller registers
    /// it under this ID and hands over the number it was given in <see cref="SceneLook"/>.
    /// </summary>
    public static NamespacedId TickFont => new("sample:syncopate");

    /// <summary>How tall the tick's digits are drawn, in pixels.</summary>
    public static int TickPixels => 12;

    /// <summary>
    /// The most glyphs the tick can take, which is every digit of the longest tick a game can reach, with
    /// its sign. A caller sizes its renderer for this many sprites on top of the figures it shows.
    /// </summary>
    public static int MostTickCharacters => 20;

    /// <summary>
    /// The action a click on the scene reaches. Nothing here says which button that is: a binding def in a
    /// pack names the button, and a mod that patches the def moves the marker with it.
    /// </summary>
    public static NamespacedId PointAction => new("sample:scene-point");

    /// <summary>How many pixels wide and tall a marker answering a press is drawn.</summary>
    public static int MarkerPixels => 8;

    /// <summary>
    /// The colour the marker answering the scene's bound key is drawn in, and the colour the marker
    /// answering its bound mouse button is. Neither is a colour a figure's tint, the ground or the
    /// background can take, so what a picture shows can be read back from one pixel.
    /// </summary>
    public static Rgba PressMarkerColour => new(255, 0, 255, 255);

    /// <inheritdoc cref="PressMarkerColour"/>
    public static Rgba PointMarkerColour => new(0, 255, 255, 255);

    /// <summary>
    /// The most markers one frame draws, one per bound action, which a caller sizes its renderer for on top
    /// of the figures and the tick.
    /// </summary>
    public static int MostMarkers => 2;

    /// <summary>How far along the pack's colours one press of the bound key moves every figure.</summary>
    public static long RecolourStep => 1;

    /// <summary>
    /// Sends the scene's recolour command when the action bound to it is pressed, once per press however
    /// long the key is held. Which key that is stays the binding def's business, and the command is the one
    /// the scene's own module registered, so a mod can rebind or re-aim either end without touching code.
    /// </summary>
    public static void MapTheRecolour(ActionCommands commands)
    {
        ArgumentNullException.ThrowIfNull(commands);
        commands.Add(
            SampleSceneModule.Recolour,
            SampleSceneModule.Recolour,
            static payload => SceneRecolour.Write(payload, new SceneRecolour(RecolourStep)));
    }

    /// <summary>
    /// What the last frame's text did: how many glyphs it drew, how many it is still waiting for and how
    /// many atlas pages the GPU has yet to be given, so what a picture shows can be told without opening a
    /// window. Empty until the first frame has run.
    /// </summary>
    public TextFrameReport TextReport => _text?.Report ?? default;

    /// <summary>The buffers a frame takes the scene's figures from and gives back once it has drawn them.</summary>
    public PublicationHandover<PublishedSceneFigure> Handover { get; }

    /// <summary>
    /// The tick whose figures the last frame drew, or null while none has arrived. A run reports it so what
    /// a picture shows can be told from outside without a window being opened.
    /// </summary>
    public long? ShownTick { get; private set; }

    /// <summary>
    /// Whether the frames have every resource the scene draws with. Reading it costs nothing and waits for
    /// nothing, so a run may ask it on each frame it draws; a capture keeps its picture once it is ready,
    /// and prints what is unfinished when it gives up.
    /// </summary>
    public SceneReadiness Readiness
    {
        get
        {
            var text = this.TextReport;
            return new SceneReadiness(
                _figure is { IsReady: true },
                _ground is { IsReady: true } && _look.Materials.TryResolve(_groundMaterial, out _),
                text.GlyphsDrawn > 0 && text.GlyphsPending == 0 && text.PagesWaitingForTheGpu == 0,
                _figure?.Failure ?? _look.Materials.Failure(_groundMaterial));
        }
    }

    /// <summary>
    /// The colour a figure of this tint is drawn in. The three low bits of the tint drive the three
    /// channels, so every colour is distinct and none of them is chosen here: what the scene looks like is
    /// the pack's and a mod's business and not this assembly's.
    /// </summary>
    public static Rgba ColourOf(long tint) =>
        new(Channel(tint, 0), Channel(tint, 1), Channel(tint, 2), 255);

    /// <summary>
    /// Registers the scene as a view of <paramref name="host"/> and subscribes to the publication
    /// <see cref="SampleSceneModule"/> registered in <paramref name="world"/>. The world is handed over only
    /// so the subscription can be made and dropped; no frame reads it.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="host"/> or <paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the sample's scene.</exception>
    public void Open(GameHost host, World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        this.Open(host, () => this.Subscribe(world), () => world.Unsubscribe(SampleSceneModule.Figures));
    }

    /// <summary>
    /// Registers the scene as a view of <paramref name="host"/>, with the host calling
    /// <paramref name="subscribe"/> on the thread that owns the world and <paramref name="unsubscribe"/> when
    /// the view closes. A game hands the world instead; this is for a caller that publishes the scene's rows
    /// itself, which is how what a frame draws is tested without a session behind it.
    /// </summary>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public void Open(GameHost host, Action subscribe, Action unsubscribe)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(subscribe);
        ArgumentNullException.ThrowIfNull(unsubscribe);
        var (width, height) = host.Size;
        var camera = OrthographicCamera.OverPixels(width, height);

        // The pen sits at the left edge, one line above the bottom: a text drawing takes the top of its
        // first line, not its baseline, so a pen on the edge itself would push the digits out of the
        // picture. A whole line of room writes the tick under the scene whatever size the picture is.
        var line = _look.Face.Metrics(TickPixels);
        var tick = new Vector2(1, height - (line.Ascent + line.Descent + line.LineGap));

        // The key's marker sits in the top right corner, away from the figures, which walk out of the left
        // one, and from the tick, which is written along the bottom. A click's marker goes under the pointer.
        var press = new Vector2(Math.Max(0, width - MarkerPixels), 0);
        host.OpenView(
            SampleSceneModule.Figures, this.Handover, subscribe, unsubscribe,
            (frame, lease) => this.Draw(frame, lease, camera, tick, press));
    }

    /// <summary>
    /// Subscribes to the sample's scene by the ID its module registered, from the calling thread: from the
    /// world's next publish on, each tick's figures are copied into these buffers.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the sample's scene.</exception>
    public void Subscribe(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Subscribe(SampleSceneModule.Figures, _reader);
    }

    /// <summary>
    /// Rasterizes the glyphs the frames asked for and sends the atlas pages to the GPU, answering how many
    /// glyphs were rasterized. It is heavy one-off work, so it runs on a thread of the caller's own and
    /// never on the thread that draws (design section 4.2); a frame that finds a glyph missing draws
    /// without it rather than waiting. Nothing to do until the first frame has built the drawer.
    /// </summary>
    public int SendGlyphsToTheGpu() => _text?.SendGlyphsToTheGpu() ?? 0;

    /// <summary>A tint that changes nothing, so a material's own colour is what reaches the picture.</summary>
    private static Rgba Unchanged => new(255, 255, 255, 255);

    private static byte Channel(long tint, int bit) => ((tint >> bit) & 1) == 1 ? (byte)255 : (byte)64;

    /// <summary>
    /// Asks for the ground's geometry and its materials on the first frame and never again. Neither call
    /// waits: creating a mesh only reserves room, preparing materials only asks for the pictures they name,
    /// and copying the geometry and sending it to the GPU is the renderer's own background work. Frames
    /// before it arrives draw the figures alone.
    /// </summary>
    private void PrepareTheGround(ViewFrame frame)
    {
        if (_ground is null)
        {
            _ground = frame.Renderer.CreateMesh(GroundCorners, GroundIndices);

            // A square a figure's size with its left-top corner on the origin, so placing a patch of ground
            // is the same arithmetic as placing a sprite. Fresh arrays: the renderer copies them on its own
            // thread and nothing else may touch them meanwhile.
            _groundUpload = _ground.UpdateAsync(
                new Vector3[] { new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0) },
                new Vector3[GroundCorners],
                new Vector2[GroundCorners],
                new uint[] { 0, 1, 2, 0, 2, 3 });
            _look.Materials.Prepare(frame.Renderer);
        }
        else if (_groundUpload is { IsCompleted: true } upload)
        {
            // Finished, so this waits for nothing. It is here so geometry the renderer refused is heard
            // instead of being lost as a mesh that merely never arrives.
            _groundUpload = null;
            upload.GetAwaiter().GetResult();
        }
    }

    private void Draw(
        ViewFrame frame, ViewLease<PublishedSceneFigure> lease, OrthographicCamera camera, Vector2 tickOrigin,
        Vector2 pressOrigin)
    {
        frame.Renderer.UseCamera(RenderPass.Scene, camera);

        // A pass takes one camera per frame, so the overlays get theirs here and not in each of the two
        // things drawn into them.
        frame.Renderer.UseCamera(RenderPass.Ui, camera);
        this.ShownTick = lease.Tick;

        // Asked for once and kept: a load takes a lock and memoizes by ID, and a handle exists from the
        // moment it is asked for, so a frame drawn before the picture reaches the GPU skips its sprites.
        _figure ??= frame.Renderer.LoadTexture(FigureArt);
        this.PrepareTheGround(frame);
        var figures = lease.Rows;

        // All the ground first, as one run of the one mesh and the one material, so it reaches the GPU as a
        // single batch of instances and every figure is drawn over its own patch.
        if (_ground is not null && _look.Materials.TryResolve(_groundMaterial, out var material))
        {
            var square = Matrix4x4.CreateScale(FigurePixels, FigurePixels, 1);
            for (var row = 0; row < figures.Length; row++)
            {
                frame.Renderer.DrawMesh(
                    _ground,
                    material,
                    square * Matrix4x4.CreateTranslation(
                        figures[row].East * FigurePixels, (figures[row].North + 1) * FigurePixels, 0),
                    Unchanged);
            }
        }

        for (var row = 0; row < figures.Length; row++)
        {
            frame.Renderer.DrawSprite(
                RenderPass.Scene,
                _figure,
                new Material(TextureFilter.Nearest),
                new Sprite(
                    new Vector2(figures[row].East * FigurePixels, figures[row].North * FigurePixels),
                    new Vector2(FigurePixels, FigurePixels),
                    new TexelRect(0, 0, FigureTexels, FigureTexels),
                    ColourOf(figures[row].Tint)));
        }

        this.DrawTheTick(frame, lease.Tick, tickOrigin);
        this.MarkWhatWasPressed(frame, _figure, pressOrigin);
        this.PlayWhatWasPressed(frame);
    }

    /// <summary>
    /// Plays the scene's chime for a press of its recolour, from the frame that saw the press. The host
    /// pumps its sound after the views have drawn, so a chime started here is in the block this frame mixes
    /// and not the next one's. Nothing is read back: the simulation never learns a sound was played.
    /// </summary>
    private void PlayWhatWasPressed(ViewFrame frame)
    {
        if (_sounds is not null && frame.Bindings.Action(SampleSceneModule.Recolour).WasPressed)
        {
            _sounds.PlayTheChime();
        }
    }

    /// <summary>
    /// Answers every bound action this frame's own input state carries a press of, with a marker in the pass
    /// overlays belong in and the frame reported as the response. The scene names the actions; which key or
    /// button reaches one is a binding def's business and a mod's.
    /// </summary>
    private void MarkWhatWasPressed(ViewFrame frame, ArtTexture figure, Vector2 pressOrigin)
    {
        var key = frame.Bindings.Action(SampleSceneModule.Recolour).WasPressed;
        var point = frame.Bindings.Action(_pointAction).WasPressed;
        if (!key && !point)
        {
            return;
        }

        if (key)
        {
            Mark(frame, figure, pressOrigin, PressMarkerColour);
        }

        if (point)
        {
            // Centred on the pointer, so the marker says where the click landed and not merely that one did.
            var half = MarkerPixels / 2f;
            Mark(frame, figure, new Vector2(frame.Input.MouseX - half, frame.Input.MouseY - half), PointMarkerColour);
        }

        frame.Respond();
    }

    private static void Mark(ViewFrame frame, ArtTexture figure, Vector2 origin, Rgba colour) =>
        frame.Renderer.DrawSprite(
            RenderPass.Ui,
            figure,
            new Material(TextureFilter.Nearest),
            new Sprite(
                origin,
                new Vector2(MarkerPixels, MarkerPixels),
                new TexelRect(0, 0, FigureTexels, FigureTexels),
                colour));

    /// <summary>
    /// Writes the tick the frame is drawing over the scene, in the pass overlays belong in, so it sits over
    /// the figures whatever they cover. Digits alone: what else a screen says is the game's business.
    /// </summary>
    private void DrawTheTick(ViewFrame frame, long tick, Vector2 origin)
    {
        // Built on the first frame, as the mesh is, because a drawer owns renderer resources and the host
        // hands a renderer over nowhere else.
        _text ??= new TextDrawer(frame.Renderer, _look.Glyphs);
        _text.StartFrame();
        if (_laidOutTick != tick)
        {
            this.LayOutTheTick(tick);
        }

        _text.Draw(RenderPass.Ui, _tick.AsSpan(0, _tickGlyphs), _look.Font, TickPixels, origin, Unchanged);
    }

    // Writes the tick into the glyph buffer the drawing reads, which allocates nothing: the digits are
    // formatted into the stack and the layout writes into the buffer the view already holds.
    private void LayOutTheTick(long tick)
    {
        Span<char> digits = stackalloc char[MostTickCharacters];
        if (!tick.TryFormat(digits, out var written, provider: CultureInfo.InvariantCulture))
        {
            throw new InvalidOperationException(
                FormattableString.Invariant($"Tick {tick} does not fit in {MostTickCharacters} characters."));
        }

        var laidOut = TextLayout.Of(
            digits[..written], _look.Face, TickPixels, wrapWidth: int.MaxValue, _tick);
        _tickGlyphs = laidOut.GlyphCount;
        _laidOutTick = tick;
    }
}
