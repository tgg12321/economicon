// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Host;
using Economicon.Sim;
using Economicon.UI;
using SampleScreenPack;

namespace SampleScreen.Presentation;

/// <summary>
/// The sample's screen as a frame lays it out: the widget tree the pack's layout file declares, laid out at
/// the size of the picture being drawn and written to the draw list the frame hands it. It reads the host's
/// completed publication leases and never the live stores the sim writes, which is what lets it lay out
/// while a tick runs.
/// </summary>
/// <remarks>
/// Nothing here draws. The screen is written to a draw list and the program that composes the host is what
/// gives that list to the renderer (goal.md, <i>Only engine UI</i>), so this assembly reaches no renderer at
/// all and a game's own interface code need not either.
/// </remarks>
public sealed class ScreenView
{
    private readonly WidgetTree _tree = new();
    private readonly Publication<PublishedLine> _reader;

    /// <summary>
    /// Opens <paramref name="screen"/> out of <paramref name="screens"/> into a tree of its own and keeps
    /// buffers for the lines the sample publishes. The screen is built here, before any frame: a screen name
    /// no loaded pack published is a failure of the run and not of a frame.
    /// </summary>
    /// <param name="screens">The screens the loaded packs published.</param>
    /// <param name="screen">The <c>pack:name</c> of the one to open.</param>
    /// <param name="face">The font its text is measured and laid out in.</param>
    /// <param name="pixelSize">How tall that text is laid out, in pixels.</param>
    /// <param name="lines">How many lines the sample's publication holds.</param>
    /// <param name="bufferCount">How many buffers the hand-over keeps.</param>
    /// <exception cref="ArgumentNullException"><paramref name="screens"/> or <paramref name="face"/> is null.</exception>
    /// <exception cref="ArgumentException">No loaded pack published a screen of that ID.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than the hand-over needs, or fewer than one line.
    /// </exception>
    public ScreenView(
        ScreenLibrary screens, NamespacedId screen, IFontFace face, int pixelSize, int lines, int bufferCount)
    {
        ArgumentNullException.ThrowIfNull(screens);
        ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);
        this.Handover = new PublicationHandover<PublishedLine>(bufferCount, lines, previousValues: false);
        _reader = new Publication<PublishedLine>(this.Handover, new PublishedLineWriter());
        screens.Open(_tree, screen, face, pixelSize);
    }

    /// <summary>The buffers a frame takes the sample's lines from and gives back once it has read them.</summary>
    public PublicationHandover<PublishedLine> Handover { get; }

    /// <summary>The screen the tree is showing, which is the one the run was asked for.</summary>
    public NamespacedId? Screen => _tree.Screen;

    /// <summary>The widgets the screen holds, the tree's own root among them.</summary>
    public int Widgets => _tree.Count;

    /// <summary>
    /// The tick whose lines the last frame read, or null while none has arrived. A run reports it so what a
    /// frame drew can be told from outside without a window being opened.
    /// </summary>
    public long? ShownTick { get; private set; }

    /// <summary>
    /// Subscribes to the sample's lines by the ID its module registered, from the calling thread: from the
    /// world's next publish on, each tick's lines are copied into these buffers.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the sample's lines.</exception>
    public void Subscribe(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Subscribe(SampleScreenModule.Lines, _reader);
    }

    /// <summary>Drops that subscription, from the thread that owns the world.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    public static void Unsubscribe(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Unsubscribe(SampleScreenModule.Lines);
    }

    /// <summary>
    /// Lays the screen out for one frame and writes it to <paramref name="list"/>, allocating nothing. The
    /// tick the frame's lines came from is kept for the run's report.
    /// </summary>
    /// <param name="lease">The newest publication, valid only during this frame.</param>
    /// <param name="widthInPixels">How wide the picture being drawn is.</param>
    /// <param name="heightInPixels">How tall it is.</param>
    /// <param name="list">What the frame draws, which the caller gives the renderer.</param>
    /// <exception cref="ArgumentNullException"><paramref name="list"/> is null.</exception>
    public void Frame(ViewLease<PublishedLine> lease, int widthInPixels, int heightInPixels, UiDrawList list)
    {
        ArgumentNullException.ThrowIfNull(list);

        // Before the first publication a lease's tick is -1, which is no tick a run can report having drawn.
        this.ShownTick = lease.Tick < 0 ? null : lease.Tick;
        _tree.LayOut(widthInPixels, heightInPixels);
        list.StartFrame(_tree.RectangleOf(WidgetTree.Root));
        _tree.WriteDrawList(list);
    }
}
