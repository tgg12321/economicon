// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Render;
using Economicon.Sim;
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
    private readonly PackMaterials _look;
    private ArtTexture? _figure;
    private Mesh? _ground;
    private Task? _groundUpload;

    /// <summary>
    /// Keeps <paramref name="bufferCount"/> buffers of <paramref name="figures"/> rows, each with room for
    /// the tick before's values as well, which is what the scene's publication hands over.
    /// </summary>
    /// <paramref name="look"/> holds the material defs a loaded pack declared, <see cref="GroundMaterial"/>
    /// among them; the view prepares it on its first frame, so a caller reads the packs and hands it over
    /// loaded but unprepared.
    /// <exception cref="ArgumentNullException"><paramref name="look"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than the hand-over needs (<see cref="PublicationHandover{T}.MinimumBufferCount"/>), or
    /// fewer than one figure.
    /// </exception>
    public SceneView(int figures, int bufferCount, PackMaterials look)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(figures, 1);
        ArgumentNullException.ThrowIfNull(look);
        _look = look;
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

    /// <summary>The buffers a frame takes the scene's figures from and gives back once it has drawn them.</summary>
    public PublicationHandover<PublishedSceneFigure> Handover { get; }

    /// <summary>
    /// The tick whose figures the last frame drew, or null while none has arrived. A run reports it so what
    /// a picture shows can be told from outside without a window being opened.
    /// </summary>
    public long? ShownTick { get; private set; }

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
        host.OpenView(
            SampleSceneModule.Figures, this.Handover, subscribe, unsubscribe,
            (frame, lease) => this.Draw(frame, lease, camera));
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
            _look.Prepare(frame.Renderer);
        }
        else if (_groundUpload is { IsCompleted: true } upload)
        {
            // Finished, so this waits for nothing. It is here so geometry the renderer refused is heard
            // instead of being lost as a mesh that merely never arrives.
            _groundUpload = null;
            upload.GetAwaiter().GetResult();
        }
    }

    private void Draw(ViewFrame frame, ViewLease<PublishedSceneFigure> lease, OrthographicCamera camera)
    {
        frame.Renderer.UseCamera(RenderPass.Scene, camera);
        this.ShownTick = lease.Tick;

        // Asked for once and kept: a load takes a lock and memoizes by ID, and a handle exists from the
        // moment it is asked for, so a frame drawn before the picture reaches the GPU skips its sprites.
        _figure ??= frame.Renderer.LoadTexture(FigureArt);
        this.PrepareTheGround(frame);
        var figures = lease.Rows;

        // All the ground first, as one run of the one mesh and the one material, so it reaches the GPU as a
        // single batch of instances and every figure is drawn over its own patch.
        if (_ground is not null && _look.TryResolve(GroundMaterial, out var material))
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
    }
}
