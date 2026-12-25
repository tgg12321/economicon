// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;
using SampleScreenPack;

namespace SampleScreen.Presentation;

/// <summary>
/// What the sample's screen reads: the lines the simulation published, as the one bound list its widgets name.
/// It is marked and bound with the engine's own attributes, so the build writes the by-name lookup a layout
/// file binds through into it, and it fills itself from the publication <see cref="SampleScreenModule"/>
/// registers, through the same writer interface every other reader of a publication uses.
/// </summary>
/// <remarks>
/// The rows are the publication's and nobody else's: nothing here makes a row up, so a screen showing rows is
/// a screen the simulation published rows to (goal.md, <i>the sim side is tier L modules like any game's; the
/// screen sees only published view models</i>).
/// </remarks>
[ViewModel]
internal sealed partial class SampleScreenView : IPublicationWriter<PublishedLine>
{
    private readonly Publication<PublishedLine> _reader;
    private readonly Action _stepTheLines;

    /// <summary>
    /// Keeps <paramref name="bufferCount"/> buffers of <paramref name="lines"/> rows, which is what the
    /// sample's publication hands over, and orders a step through <paramref name="stepTheLines"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="stepTheLines"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than the hand-over needs, or fewer than one line.
    /// </exception>
    internal SampleScreenView(int bufferCount, int lines, Action stepTheLines)
    {
        ArgumentNullException.ThrowIfNull(stepTheLines);
        ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);
        _stepTheLines = stepTheLines;
        this.Handover = new PublicationHandover<PublishedLine>(bufferCount, lines, previousValues: false);
        _reader = new Publication<PublishedLine>(this.Handover, this);
    }

    /// <summary>The buffers a frame takes the sample's lines from and gives back once it has read them.</summary>
    internal PublicationHandover<PublishedLine> Handover { get; }

    /// <summary>The lines as the newest publication left them, which is what the screen's list shows.</summary>
    [Bound]
    public partial RowsOf<PublishedLine> Lines { get; }

    /// <summary>
    /// Orders the lines one step on, which is what a click on the screen's own button gives. Nothing comes
    /// back out of the click and nothing here changes: the order goes to the simulation, and what the
    /// simulation makes of it reaches the screen in a later publication.
    /// </summary>
    [Bound]
    public void Step() => _stepTheLines();

    /// <summary>
    /// Subscribes to the sample's lines by the ID its module registered, from the calling thread: from the
    /// world's next publish on, each tick's lines are copied into these buffers.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the sample's lines.</exception>
    internal void Subscribe(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Subscribe(SampleScreenModule.Lines, _reader);
    }

    /// <summary>Copies a tick's readings into the rows, on the simulation thread, inside the copy.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The lines carry no value with that column's number.</exception>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<PublishedLine> rows)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(column, SampleScreenModule.ReadingColumn);
        for (var row = 0; row < values.Length; row++)
        {
            rows[row].Reading = values[row];
        }
    }

    /// <summary>
    /// Refused: the sample publishes its lines' readings, so no column of its publication holds whole numbers.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Write(int column, ReadOnlySpan<long> values, Span<PublishedLine> rows) =>
        throw new NotSupportedException(FormattableString.Invariant(
            $"The sample's lines publish fractional readings, so column {column} of them is no column of ")
            + "whole numbers.");

    /// <summary>
    /// Takes nothing from the entities each row is of: the lines are shown by their place in the publication,
    /// which is the order they were spawned in, so a row holds the reading and no entity of its own.
    /// </summary>
    public void Write(ReadOnlySpan<EntityId> ids, Span<PublishedLine> rows)
    {
        // A row of one column has nowhere to put an entity. The publication still reports them, once per
        // archetype table, because it is a publication of entities; this reader has no use for them.
    }
}
