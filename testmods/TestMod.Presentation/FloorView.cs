// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Economicon.Core;
using Economicon.Host;
using Economicon.Platform;
using Economicon.Render;
using Economicon.Sim;

namespace TestMod.Presentation;

/// <summary>
/// The reader's side of the mod's floor (design section 4.2): the buffers a frame reads each cell's warmth
/// from, the conversion of the sim's whole numbers into the floats it draws with, and the subscription to
/// the publication <see cref="FloorModule"/> registers. Everything here goes through the engine's public
/// API, as a modder's own presentation assembly would.
/// </summary>
/// <remarks>
/// The conversion runs on the sim thread, inside the copy, because the sim calls this writer; the floats it
/// produces are allowed because this assembly sets no sim tier.
/// </remarks>
public sealed class FloorView : IPublicationWriter<FloorCell>
{
    private readonly Publication<FloorCell> _reader;

    // The one texel every cell of the floor is drawn with, made in the view's own first draw because a
    // texture is made through a frame's renderer and a host that only takes pictures runs a frame no sooner.
    // It is freed with the device the host shuts down, as a view's own textures are.
    private Texture? _white;

    /// <summary>Send the workshop's selection value to the game's command on a bound click.</summary>
    public static void MapSelection(ActionCommands commands, NamespacedId command)
    {
        ArgumentNullException.ThrowIfNull(commands);
        commands.Add(new NamespacedId("testpack.bindings:select"), command, writer => writer.WriteByte(97));
    }

    /// <summary>
    /// Registers the floor as a view of the mod's own, drawn at one pixel per cell from the warmth the
    /// mod's module published. Laid out from the frame it is handed, never from the host's own size, so the
    /// same view draws a window's frame and an offscreen picture of whatever size was asked for.
    /// </summary>
    public void Open(GameHost host, World world)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(world);
        host.OpenView(FloorModule.WarmthView, Handover, () => Subscribe(world),
            () => world.Unsubscribe(FloorModule.WarmthView), (frame, lease) =>
            {
                var white = _white ??= frame.Renderer.CreateTexture(1, 1, new byte[] { 255, 255, 255, 255 });
                var (width, height) = frame.Size;
                frame.Renderer.UseCamera(RenderPass.Scene, OrthographicCamera.OverPixels(width, height));
                var cells = lease.Rows;
                for (var i = 0; i < cells.Length; i++)
                {
                    var position = new Vector2(i % FloorModule.Width, i / FloorModule.Width);
                    var warmth = byte.CreateSaturating(cells[i].Warmth);
                    frame.Renderer.DrawSprite(RenderPass.Scene, white, new Material(TextureFilter.Nearest),
                        new Sprite(position, Vector2.One, new TexelRect(0, 0, 1, 1), new Rgba(warmth, 0, 0, 255)));
                }
            });
    }

    /// <summary>
    /// Keeps <paramref name="bufferCount"/> buffers of the floor's cells, each with room for the tick
    /// before's warmth as well, which is what the mod's publication hands over.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than the hand-over needs (<see cref="PublicationHandover{T}.MinimumBufferCount"/>).
    /// </exception>
    public FloorView(int bufferCount)
    {
        this.Handover = new PublicationHandover<FloorCell>(
            bufferCount, FloorModule.Width * FloorModule.Height, previousValues: true);
        _reader = new Publication<FloorCell>(this.Handover, this);
    }

    /// <summary>The buffers a frame takes the floor's cells from and gives back once it has drawn them.</summary>
    public PublicationHandover<FloorCell> Handover { get; }

    /// <summary>
    /// Subscribes to the mod's floor by the ID its module registered, from the calling thread: from the
    /// world's next publish on, each tick's cells are copied into these buffers. The world is not kept -
    /// presentation reads the buffers it is handed and never live sim state.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the mod's floor.</exception>
    public void Subscribe(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Subscribe(FloorModule.WarmthView, _reader);
    }

    /// <summary>
    /// Refused: the mod's floor publishes whole numbers of warmth, so no column of it holds
    /// <see cref="Fixed64"/> values.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<FloorCell> rows) =>
        throw new NotSupportedException(FormattableString.Invariant(
            $"The mod's floor publishes whole numbers of warmth, so column {column} of it is no column of ")
            + "fractional values.");

    /// <summary>
    /// Refused: the mod's floor is a store of cells and not of entities, so no row of it is of one.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Write(ReadOnlySpan<EntityId> ids, Span<FloorCell> rows) =>
        throw new NotSupportedException(
            "The mod's floor publishes the cells of its own store, so no row of it is of an entity.");

    /// <summary>Converts a tick's warmth, cell by cell, into the floats a frame draws from.</summary>
    public void Write(int column, ReadOnlySpan<long> values, Span<FloorCell> rows)
    {
        for (var cell = 0; cell < values.Length; cell++)
        {
            // No cast: a long widens to a float on its own, rounding to the nearest and an exact half to the
            // even float, which is the rounding the engine's own conversion uses (progress.md, T2).
            rows[cell].Warmth = values[cell];
        }
    }
}
