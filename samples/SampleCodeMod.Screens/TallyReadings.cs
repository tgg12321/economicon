// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;

namespace SampleCodeMod.Screens;

/// <summary>
/// The mod's own view model: its tally as its screen shows it. It is marked and bound with the engine's own
/// attributes, so the build writes the same by-name lookup into this mod's assembly as it writes into a
/// game's own, and it fills itself from the publication the mod's simulation half registers, through the
/// same writer interface every other reader uses.
/// </summary>
[ViewModel]
public sealed partial class TallyReadings : IPublicationWriter<PartReading>
{
    /// <summary>
    /// How many parts the mod tallies, which is how many rows its publication hands over. The module names
    /// the parts it was written for, so this count is the mod's own and not whatever a load happens to hold.
    /// </summary>
    private const int ThePartsTallied = 2;

    // Which column of the publication each field of a row is filled from, in the order the module declared
    // them (TallyModule.TalliesPublished).
    private const int TalliedColumn = 0;

    private readonly Publication<PartReading> _reader;

    /// <summary>
    /// Keeps <paramref name="bufferCount"/> buffers of the parts' rows, which is what the mod's publication
    /// hands over.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than the hand-over needs (<see cref="PublicationHandover{T}.MinimumBufferCount"/>).
    /// </exception>
    public TallyReadings(int bufferCount)
    {
        this.Handover = new PublicationHandover<PartReading>(bufferCount, ThePartsTallied);
        _reader = new Publication<PartReading>(this.Handover, this);
    }

    /// <summary>The buffers the tally's rows are published into and handed back from.</summary>
    public PublicationHandover<PartReading> Handover { get; }

    /// <summary>The tick the rows now held came from, or -1 before the first one was taken.</summary>
    public long Tick { get; private set; } = -1;

    /// <summary>
    /// The parts as the newest publication left them, one row each: what the mod has tallied and what a tick
    /// adds. This is the name the mod's layout file binds its table to.
    /// </summary>
    [Bound]
    public partial RowsOf<PartReading> Parts { get; }

    /// <summary>
    /// Subscribes to the tally by the ID the mod's module published it under, from the calling thread. The
    /// world is not kept: presentation reads the buffers it is handed and never live simulation state.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world published the mod's tally.</exception>
    public void Subscribe(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Subscribe(TallyModule.TalliesPublished, _reader);
    }

    /// <summary>
    /// Takes the newest publication into the bound rows and gives its buffer straight back, or leaves the
    /// rows as they were and answers false when the simulation has finished none since the last take.
    /// Allocates nothing: it is on the frame path.
    /// </summary>
    public bool TakeTheNewest()
    {
        if (!this.Handover.TryTake(out var published))
        {
            return false;
        }

        this.Parts.Take(published.Rows);
        Tick = published.Tick;
        this.Handover.Release();
        return true;
    }

    /// <summary>
    /// Refused: a tally is counted in whole numbers, so no column of this publication holds
    /// <see cref="Fixed64"/> values.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<PartReading> rows) =>
        throw new NotSupportedException(FormattableString.Invariant(
            $"The mod's tally is counted in whole numbers, so column {column} of it is no column of ")
            + "fractional values.");

    /// <summary>
    /// Refused: the tally is a store of a row per part and not of entities, so no row of it is of one.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Write(ReadOnlySpan<EntityId> ids, Span<PartReading> rows) =>
        throw new NotSupportedException(
            "The mod's tally is a store of a row per part, so no row of it is of an entity.");

    /// <summary>
    /// Copies a tick's numbers into the rows, in the order the mod's publication declared its columns: what
    /// has been tallied first, the step second.
    /// </summary>
    public void Write(int column, ReadOnlySpan<long> values, Span<PartReading> rows)
    {
        for (var row = 0; row < values.Length; row++)
        {
            if (column == TalliedColumn)
            {
                rows[row].Tallied = values[row];
            }
            else
            {
                rows[row].Step = values[row];
            }
        }
    }
}
