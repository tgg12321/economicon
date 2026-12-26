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
internal sealed partial class SampleScreenView
    : IPublicationWriter<PublishedLine>, IPublicationWriter<PublishedEntry>, IPublicationWriter<PublishedRange>
{
    private readonly Publication<PublishedLine> _lines;
    private readonly Publication<PublishedEntry> _entries;
    private readonly Publication<PublishedRange> _range;
    private readonly Action _stepTheLines;

    /// <summary>
    /// Keeps <paramref name="bufferCount"/> buffers of <paramref name="lines"/> rows and of
    /// <paramref name="entries"/> rows, which is what the sample's two publications hand over, and orders a
    /// step through <paramref name="stepTheLines"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="stepTheLines"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than a hand-over needs, fewer than one line, or fewer than one entry.
    /// </exception>
    internal SampleScreenView(int bufferCount, int lines, int entries, Action stepTheLines)
    {
        ArgumentNullException.ThrowIfNull(stepTheLines);
        ArgumentOutOfRangeException.ThrowIfLessThan(lines, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(entries, 1);
        _stepTheLines = stepTheLines;
        this.Handover = new PublicationHandover<PublishedLine>(bufferCount, lines, previousValues: false);
        this.EntryHandover =
            new PublicationHandover<PublishedEntry>(bufferCount, entries, previousValues: false);
        this.RangeHandover = new PublicationHandover<PublishedRange>(bufferCount, 1, previousValues: false);
        _lines = new Publication<PublishedLine>(this.Handover, this);
        _entries = new Publication<PublishedEntry>(this.EntryHandover, this);
        _range = new Publication<PublishedRange>(this.RangeHandover, this);
    }

    /// <summary>The buffers a frame takes the sample's lines from and gives back once it has read them.</summary>
    internal PublicationHandover<PublishedLine> Handover { get; }

    /// <summary>The same for the table's entries, which arrive in a publication of their own.</summary>
    internal PublicationHandover<PublishedEntry> EntryHandover { get; }

    /// <summary>The same for the one row the chart's two series follow.</summary>
    internal PublicationHandover<PublishedRange> RangeHandover { get; }

    /// <summary>The lines as the newest publication left them, which is what the screen's list shows.</summary>
    [Bound]
    public partial RowsOf<PublishedLine> Lines { get; }

    /// <summary>The entries as the newest publication left them, which is what the table shows.</summary>
    [Bound]
    public partial RowsOf<PublishedEntry> Entries { get; }

    /// <summary>
    /// The highest reading the lines held at the newest publication, which the chart's first series records
    /// a point of per publication. A value and not a row: a chart series follows one published number.
    /// </summary>
    [Bound]
    public partial Fixed64 Highest { get; set; }

    /// <summary>The lowest, which the chart's second series records.</summary>
    [Bound]
    public partial Fixed64 Lowest { get; set; }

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
    internal void SubscribeToLines(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Subscribe(SampleScreenModule.Lines, _lines);
    }

    /// <summary>The same for the table's entries, which are a publication of their own.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the sample's entries.</exception>
    internal void SubscribeToEntries(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Subscribe(SampleScreenModule.Entries, _entries);
    }

    /// <summary>The same for the spread of readings the chart follows.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the sample's range.</exception>
    internal void SubscribeToTheRange(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Subscribe(SampleScreenModule.Range, _range);
    }

    /// <summary>
    /// Takes the one row of a range publication into the bound values the chart's series follow. Called from
    /// the frame that took that publication, so the values move once a publication and not once a frame.
    /// </summary>
    internal void ShowTheRange(PublishedRange range)
    {
        this.Highest = range.Highest;
        this.Lowest = range.Lowest;
    }

    /// <summary>Copies a tick's highest and lowest reading into the one row, on the simulation thread.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The range carries no fractional column of that number.</exception>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<PublishedRange> rows)
    {
        if (column == SampleScreenModule.RangeHighestColumn)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Highest = values[row];
            }

            return;
        }

        if (column != SampleScreenModule.RangeLowestColumn)
        {
            throw new ArgumentOutOfRangeException(
                nameof(column),
                column,
                "The sample's range publishes its highest and its lowest reading as fractional columns, and "
                    + "that is no column of either.");
        }

        for (var row = 0; row < values.Length; row++)
        {
            rows[row].Lowest = values[row];
        }
    }

    /// <summary>
    /// Refused: the sample's range publishes two readings, so no column of it holds whole numbers.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Write(int column, ReadOnlySpan<long> values, Span<PublishedRange> rows) =>
        throw new NotSupportedException(FormattableString.Invariant(
            $"The sample's range publishes fractional readings, so column {column} of it is no column of ")
            + "whole numbers.");

    /// <summary>Takes nothing: the range is a store's own row and carries no entity.</summary>
    public void Write(ReadOnlySpan<EntityId> ids, Span<PublishedRange> rows)
    {
        // Never called for a publication of table store columns (IPublicationWriter), and the row carries no
        // entity to put one in.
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

    /// <summary>Copies a tick's readings and shares into the table's rows, on the simulation thread.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The entries carry no fractional column of that number.</exception>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<PublishedEntry> rows)
    {
        if (column == SampleScreenModule.EntryReadingColumn)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Reading = values[row];
            }

            return;
        }

        if (column != SampleScreenModule.EntryShareColumn)
        {
            throw new ArgumentOutOfRangeException(
                nameof(column),
                column,
                "The sample's entries publish their reading and its share as fractional columns, and that "
                    + "is no column of either.");
        }

        for (var row = 0; row < values.Length; row++)
        {
            rows[row].Share = values[row];
        }
    }

    /// <summary>Copies a tick's numbers and groups into the table's rows, on the simulation thread.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The entries carry no whole column of that number.</exception>
    public void Write(int column, ReadOnlySpan<long> values, Span<PublishedEntry> rows)
    {
        if (column == SampleScreenModule.EntryNumberColumn)
        {
            for (var row = 0; row < values.Length; row++)
            {
                rows[row].Number = values[row];
            }

            return;
        }

        if (column != SampleScreenModule.EntryGroupColumn)
        {
            throw new ArgumentOutOfRangeException(
                nameof(column),
                column,
                "The sample's entries publish their number and their group as whole columns, and that is no "
                    + "column of either.");
        }

        for (var row = 0; row < values.Length; row++)
        {
            rows[row].Group = values[row];
        }
    }

    /// <summary>
    /// Takes nothing: the table's rows are a store's own and the publication of a store's columns reports no
    /// entity at all.
    /// </summary>
    public void Write(ReadOnlySpan<EntityId> ids, Span<PublishedEntry> rows)
    {
        // Never called for a publication of table store columns (IPublicationWriter), and the rows carry no
        // entity to put one in.
    }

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
