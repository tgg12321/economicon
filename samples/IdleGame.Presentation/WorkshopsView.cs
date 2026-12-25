// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Render;
using Economicon.Sim;

namespace IdleGame.Presentation;

/// <summary>
/// The game's workshops as a frame draws them: a yard of pack-coloured ground, one patch per workshop, with
/// the workshop's own picture standing on it. It reads the rows the game published at a tick boundary and
/// never the stores a tick writes, which is what lets it draw while a tick runs (design section 4.2).
/// </summary>
/// <remarks>
/// The view is its own publication writer: the rows it draws from are whole numbers of a workshop's kind, so
/// there is nothing to convert and no second class to hold the conversion.
/// </remarks>
public sealed class WorkshopsView : IPublicationWriter<long>
{
    // A square: four corners and the two triangles over them.
    private const int YardCorners = 4;
    private const int YardIndices = 6;

    /// <summary>How far along a kind's colour each of the three channels is turned up.</summary>
    private const byte Lit = 255;
    private const byte Dim = 64;

    /// <summary>
    /// How deep the yard lies, between the near plane at 0 and the far plane at 1. Behind the workshops: a
    /// scene sprite tests depth at 0.5 and an opaque mesh writes it, so a yard any nearer than that would
    /// hide the workshops standing on it (<see cref="IRenderer.DrawMesh"/>).
    /// </summary>
    private const float YardDepth = 0.75f;

    private readonly PackMaterials _materials;

    // Read once: an ID keeps the text it was read from in pieces, so naming the def on every frame would
    // allocate a frame's worth of strings for an answer that never changes.
    private readonly NamespacedId _yard = YardMaterial;
    private readonly NamespacedId _picture = WorkshopPicture;
    private readonly Publication<long> _reader;

    private ArtTexture? _art;
    private Mesh? _ground;
    private Task? _groundUpload;

    /// <summary>
    /// Keeps <paramref name="bufferCount"/> buffers of <paramref name="workshops"/> rows, which is the most
    /// workshops one game stands at once.
    /// </summary>
    /// <param name="workshops">How many workshops a frame may be handed, at least one.</param>
    /// <param name="bufferCount">
    /// How many buffers the hand-over keeps, at least
    /// <see cref="PublicationHandover{T}.MinimumBufferCount"/>.
    /// </param>
    /// <param name="materials">
    /// The material defs a load bound, which is where the yard's colour comes from: read off the frame thread
    /// and handed over, because reading packs is heavy one-off work and never belongs on the thread that
    /// draws (design section 4.2). The view prepares the pictures those defs name on its first frame and
    /// reads nothing from a file itself.
    /// </param>
    /// <exception cref="ArgumentNullException"><paramref name="materials"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Fewer buffers than the hand-over needs, or fewer than one workshop.</exception>
    public WorkshopsView(int workshops, int bufferCount, PackMaterials materials)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(workshops, 1);
        ArgumentNullException.ThrowIfNull(materials);
        _materials = materials;
        this.Handover = new PublicationHandover<long>(bufferCount, workshops);
        _reader = new Publication<long>(this.Handover, this);
    }

    /// <summary>
    /// The picture every workshop is drawn with, which the game's pack ships and a later pack may replace by
    /// shipping a file of its own at the same path.
    /// </summary>
    public static NamespacedId WorkshopPicture => new("idle:workshop");

    /// <summary>
    /// The material the yard under a workshop is drawn with. What colour that is, and whether it carries a
    /// picture, is the def's and a mod's business: nothing here says it.
    /// </summary>
    public static NamespacedId YardMaterial => new("idle.look:yard");

    /// <summary>How many pixels of yard one workshop stands on, across and down.</summary>
    public static int CellPixels => 24;

    /// <summary>How many pixels of that yard the workshop's own picture covers.</summary>
    public static int WorkshopPixels => 16;

    /// <summary>How many pixels wide and tall the workshop's picture is, and how much of it a sprite shows.</summary>
    public static int PictureTexels => 8;

    /// <summary>The buffers a frame takes the workshops from and gives back once it has drawn them.</summary>
    public PublicationHandover<long> Handover { get; }

    /// <summary>
    /// The tick whose workshops the last frame drew, or null while none has arrived. A run reports it so
    /// what a picture shows can be told from outside without a window being opened.
    /// </summary>
    public long? ShownTick { get; private set; }

    /// <summary>How many workshops the last frame drew, which is how many the game published.</summary>
    public int Drawn { get; private set; }

    /// <summary>
    /// Whether the frames have every resource the workshops are drawn with: the picture and the yard's
    /// geometry each arrive on their own, in the background, so a frame drawn before they do is a frame
    /// short of them rather than a frame that waited. Reading it costs nothing and waits for nothing.
    /// </summary>
    public bool Ready =>
        _art is { IsReady: true } && _ground is { IsReady: true } && _materials.TryResolve(_yard, out _);

    /// <summary>
    /// Why a resource the workshops are drawn with will never arrive, or null while one is merely still
    /// coming, so a run that gives up waiting can say what was wrong.
    /// </summary>
    public Exception? Failure => _art?.Failure ?? _materials.Failure(_yard);

    /// <summary>
    /// The colour a workshop of this kind is drawn in. The three low bits of the kind's own number, counted
    /// from one, drive the three channels, so neighbouring kinds are told apart at a glance and none of the
    /// colours is chosen here: what the game looks like is the pack's business and a mod's, and the picture
    /// this tints is a file a pack ships.
    /// </summary>
    public static Rgba ColourOf(long kind) =>
        new(Channel(kind, 0), Channel(kind, 1), Channel(kind, 2), 255);

    /// <summary>
    /// Registers the workshops as a view of <paramref name="host"/> and subscribes to the publication
    /// <see cref="IdleModule"/> registered in <paramref name="world"/>. The world is handed over only so the
    /// subscription can be made and dropped; no frame reads it.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="host"/> or <paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the game's workshops.</exception>
    public void Open(GameHost host, World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        this.Open(
            host,
            () => this.Subscribe(world),
            () => world.Unsubscribe(IdleModule.StandingWorkshops));
    }

    /// <summary>
    /// Registers the workshops as a view of <paramref name="host"/>, with the host calling
    /// <paramref name="subscribe"/> on the thread that owns the world and <paramref name="unsubscribe"/> when
    /// the view closes. A game hands the world instead; this is for a caller that publishes the rows itself,
    /// which is how what a frame draws is tested without a session behind it.
    /// </summary>
    /// <exception cref="ArgumentNullException">Any argument is null.</exception>
    public void Open(GameHost host, Action subscribe, Action unsubscribe)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(subscribe);
        ArgumentNullException.ThrowIfNull(unsubscribe);
        host.OpenView(IdleModule.StandingWorkshops, this.Handover, subscribe, unsubscribe, this.Draw);
    }

    /// <summary>
    /// Subscribes to the game's workshops by the ID its module registered, from the calling thread: from the
    /// world's next publish on, each tick's workshops are copied into these buffers. The world is not kept -
    /// presentation reads the buffers it is handed and never live sim state.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the game's workshops.</exception>
    public void Subscribe(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Subscribe(IdleModule.StandingWorkshops, _reader);
    }

    /// <summary>Carries a tick's workshop kinds across as the whole numbers they are.</summary>
    public void Write(int column, ReadOnlySpan<long> values, Span<long> rows) => values.CopyTo(rows);

    /// <summary>
    /// Nothing to record: a row is of one workshop, and which entity that is says nothing about how it is
    /// drawn. The sim calls this once per archetype table of the publication.
    /// </summary>
    public void Write(ReadOnlySpan<EntityId> ids, Span<long> rows)
    {
    }

    /// <summary>
    /// Refused: a workshop publishes the whole number of its kind, so no column of the publication holds
    /// fractional values.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<long> rows) =>
        throw new NotSupportedException(FormattableString.Invariant(
            $"The workshops publish the whole number of a kind, so column {column} of them is no column of ")
            + "fractional values.");

    /// <summary>A tint that changes nothing, so a material's own colour is what reaches the picture.</summary>
    private static Rgba Unchanged => new(255, 255, 255, 255);

    private static byte Channel(long kind, int bit) => (((kind + 1) >> bit) & 1) == 1 ? Lit : Dim;

    /// <summary>
    /// Asks for the yard's geometry and its materials on the first frame and never again. Neither call
    /// waits: creating a mesh only reserves room, preparing materials only asks for the pictures they name,
    /// and copying the geometry and sending it to the GPU is the renderer's own background work. Frames
    /// before it arrives draw the workshops alone.
    /// </summary>
    private void PrepareTheYard(ViewFrame frame)
    {
        if (_ground is null)
        {
            _ground = frame.Renderer.CreateMesh(YardCorners, YardIndices);

            // A square a cell's size with its left-top corner on the origin, so placing a patch of yard is
            // the same arithmetic as placing a sprite. Fresh arrays: the renderer copies them on its own
            // thread and nothing else may touch them meanwhile.
            _groundUpload = _ground.UpdateAsync(
                new Vector3[] { new(0, 0, 0), new(1, 0, 0), new(1, 1, 0), new(0, 1, 0) },
                new Vector3[YardCorners],
                new Vector2[YardCorners],
                new uint[] { 0, 1, 2, 0, 2, 3 });
            _materials.Prepare(frame.Renderer);
        }
        else if (_groundUpload is { IsCompleted: true } upload)
        {
            // Finished, so this waits for nothing. It is here so geometry the renderer refused is heard
            // instead of being lost as a mesh that merely never arrives.
            _groundUpload = null;
            upload.GetAwaiter().GetResult();
        }
    }

    private void Draw(ViewFrame frame, ViewLease<long> lease)
    {
        var (width, height) = frame.SizeInPixels;

        // Laid out from the frame it is handed, never from the host's own size, so the same view draws a
        // window's frame and an offscreen picture of whatever size was asked for.
        frame.Renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(width, height));
        this.ShownTick = lease.Tick;

        // Asked for once and kept: a load takes a lock and memoizes by ID, and a handle exists from the
        // moment it is asked for, so a frame drawn before the picture reaches the GPU skips its sprites.
        _art ??= frame.Renderer.LoadTexture(_picture);
        this.PrepareTheYard(frame);
        var kinds = lease.Rows;
        this.Drawn = kinds.Length;
        var columns = Math.Max(1, width / CellPixels);

        // All the yard first, as one run of the one mesh and the one material, so it reaches the GPU as a
        // single batch of instances and every workshop stands on its own patch.
        if (_ground is not null && _materials.TryResolve(_yard, out var material))
        {
            var cell = Matrix4x4.CreateScale(CellPixels, CellPixels, 1);
            for (var row = 0; row < kinds.Length; row++)
            {
                var place = PlaceOf(row, columns);
                frame.Renderer.DrawMesh(
                    _ground,
                    material,
                    cell * Matrix4x4.CreateTranslation(place.X, place.Y, YardDepth),
                    Unchanged);
            }
        }

        // Then every workshop, which are one batch of the one picture however many kinds they are: the kind
        // reaches the GPU as the sprite's own tint and not as a material of its own.
        var inset = (CellPixels - WorkshopPixels) / 2f;
        for (var row = 0; row < kinds.Length; row++)
        {
            frame.Renderer.DrawSprite(
                RenderPass.Scene,
                _art,
                new Material(TextureFilter.Nearest),
                new Sprite(
                    PlaceOf(row, columns) + new Vector2(inset, inset),
                    new Vector2(WorkshopPixels, WorkshopPixels),
                    new TexelRect(0, 0, PictureTexels, PictureTexels),
                    ColourOf(kinds[row])));
        }
    }

    /// <summary>
    /// Where the workshop of this row stands: the yard is filled row by row in the order the game published
    /// the workshops, which is the order they were founded and bought in, so a workshop keeps its place for
    /// as long as it stands.
    /// </summary>
    private static Vector2 PlaceOf(int row, int columns) =>
        new((row % columns) * CellPixels, (row / columns) * CellPixels);
}
