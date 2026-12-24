// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;

namespace TestMod.Presentation;

/// <summary>
/// The mod's own view model: the floor's warmth as the list a table shows. It is marked and bound with the
/// engine's own attributes, so the generator writes the same by-name lookup into a mod's assembly as it does
/// into the engine's own (goal.md, <c>Moddability</c>), and it fills itself from the publication
/// <see cref="FloorModule"/> registers through the same writer interface every other reader uses.
/// </summary>
[ViewModel]
public sealed partial class WarmthReadings : IPublicationWriter<WarmthReading>
{
    private readonly Publication<WarmthReading> _reader;

    /// <summary>
    /// Keeps <paramref name="bufferCount"/> buffers of the floor's cells, each with room for the tick
    /// before's warmth as well, which is what the mod's publication hands over.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than the hand-over needs (<see cref="PublicationHandover{T}.MinimumBufferCount"/>).
    /// </exception>
    public WarmthReadings(int bufferCount)
    {
        this.Handover = new PublicationHandover<WarmthReading>(
            bufferCount, FloorModule.Width * FloorModule.Height, previousValues: true);
        _reader = new Publication<WarmthReading>(this.Handover, this);
    }

    /// <summary>The buffers the floor's cells are published into and handed back from.</summary>
    public PublicationHandover<WarmthReading> Handover { get; }

    /// <summary>The tick the rows now held came from, or -1 before the first one was taken.</summary>
    public long Tick { get; private set; } = -1;

    /// <summary>The floor's cells as the newest publication left them, a row a cell.</summary>
    [Bound]
    public partial RowsOf<WarmthReading> Cells { get; }

    /// <summary>
    /// How warm the whole floor has grown, which is what the mod's own line chart follows: the sum of every
    /// cell's warmth as the newest publication left it.
    /// </summary>
    [Bound]
    public partial long FloorWarmth { get; set; }

    /// <summary>The tick the rows now held came from, as a screen shows it, or empty before the first.</summary>
    [Bound]
    public partial string TakenAt { get; set; }

    /// <summary>Whether the rows now held cover the whole floor, which is what a screen shows them as.</summary>
    [Bound]
    public partial bool WholeFloor { get; set; }

    /// <summary>
    /// Subscribes to the mod's floor by the ID its module registered, from the calling thread. The world is
    /// not kept: presentation reads the buffers it is handed and never live simulation state.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the mod's floor.</exception>
    public void Subscribe(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Subscribe(FloorModule.WarmthView, _reader);
    }

    /// <summary>
    /// Takes the newest publication into the bound list and gives its buffer straight back, or leaves the
    /// rows as they were and answers false when the simulation has finished none since the last take.
    /// </summary>
    public bool TakeTheNewest()
    {
        if (!this.Handover.TryTake(out var published))
        {
            return false;
        }

        this.Cells.Take(published.Rows);
        FloorWarmth = WarmthOf(published.Rows);
        Tick = published.Tick;
        TakenAt = Tick.ToString(CultureInfo.InvariantCulture);
        WholeFloor = this.Cells.RowCount == FloorModule.Width * FloorModule.Height;
        this.Handover.Release();
        return true;
    }

    private static long WarmthOf(ReadOnlySpan<WarmthReading> cells)
    {
        var warmth = 0L;
        foreach (var cell in cells)
        {
            warmth = checked(warmth + cell.Warmth);
        }

        return warmth;
    }

    /// <summary>
    /// Refused: the mod's floor publishes whole numbers of warmth, so no column of it holds
    /// <see cref="Fixed64"/> values.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<WarmthReading> rows) =>
        throw new NotSupportedException(FormattableString.Invariant(
            $"The mod's floor publishes whole numbers of warmth, so column {column} of it is no column of ")
            + "fractional values.");

    /// <summary>
    /// Refused: the mod's floor is a store of cells and not of entities, so no row of it is of one.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Write(ReadOnlySpan<EntityId> ids, Span<WarmthReading> rows) =>
        throw new NotSupportedException(
            "The mod's floor publishes the cells of its own store, so no row of it is of an entity.");

    /// <summary>
    /// Copies a tick's warmth into the rows, and numbers each row with its cell: the floor's rows are its
    /// cells in order, so a row's place in the publication is the cell it shows.
    /// </summary>
    public void Write(int column, ReadOnlySpan<long> values, Span<WarmthReading> rows)
    {
        for (var cell = 0; cell < values.Length; cell++)
        {
            rows[cell].Cell = cell;
            rows[cell].Warmth = values[cell];
        }
    }
}
