// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Render;
using Economicon.Sim;
using SampleBasePack;

namespace SampleScene.Presentation;

/// <summary>
/// The sample's scene as a frame draws it: one pack-backed sprite per published figure, placed where the
/// figure stands and tinted by the colour it published. It reads the host's completed publication leases
/// and never the live stores the sim writes, which is what lets it draw while a tick runs.
/// </summary>
public sealed class SceneView
{
    private readonly Publication<PublishedSceneFigure> _reader;
    private ArtTexture? _figure;

    /// <summary>
    /// Keeps <paramref name="bufferCount"/> buffers of <paramref name="figures"/> rows, each with room for
    /// the tick before's values as well, which is what the scene's publication hands over.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than the hand-over needs (<see cref="PublicationHandover{T}.MinimumBufferCount"/>), or
    /// fewer than one figure.
    /// </exception>
    public SceneView(int figures, int bufferCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(figures, 1);
        this.Handover = new PublicationHandover<PublishedSceneFigure>(bufferCount, figures, previousValues: true);
        _reader = new Publication<PublishedSceneFigure>(this.Handover, new PublishedSceneWriter());
    }

    /// <summary>The picture every figure is drawn with, which a pack ships and a later pack may replace.</summary>
    public static NamespacedId FigureArt => new("sample:figure");

    /// <summary>How many pixels wide and tall the figure's picture is, and how much of it a sprite shows.</summary>
    public static int FigureTexels => 8;

    /// <summary>How many pixels a figure covers on screen, and how far apart two whole units stand.</summary>
    public static int FigurePixels => 16;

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

    private static byte Channel(long tint, int bit) => ((tint >> bit) & 1) == 1 ? (byte)255 : (byte)64;

    private void Draw(ViewFrame frame, ViewLease<PublishedSceneFigure> lease, OrthographicCamera camera)
    {
        frame.Renderer.UseCamera(RenderPass.Scene, camera);
        this.ShownTick = lease.Tick;

        // Asked for once and kept: a load takes a lock and memoizes by ID, and a handle exists from the
        // moment it is asked for, so a frame drawn before the picture reaches the GPU skips its sprites.
        _figure ??= frame.Renderer.LoadTexture(FigureArt);
        var figures = lease.Rows;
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
