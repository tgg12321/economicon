// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Economicon.Sim;
using Economicon.UI;

namespace IdleGameCodeMod.Screens;

/// <summary>
/// The mod's own view model: the salvage yard's heap as the mod's screen shows it. It is marked and bound
/// with the engine's own attributes, so the build writes the same by-name lookup into this mod's assembly as
/// it writes into the game's own, and it fills itself from the publication the mod's simulation side
/// registers through the same writer interface every other reader uses.
/// </summary>
[ViewModel]
public sealed partial class SalvageReadings : IPublicationWriter<HeapReading>
{
    /// <summary>The yard is one heap, so the publication it is read from carries one row.</summary>
    private const int TheHeapsOneRow = 1;

    private readonly Publication<HeapReading> _reader;

    /// <summary>
    /// Keeps <paramref name="bufferCount"/> buffers of the heap's one row, which is what the mod's
    /// publication hands over.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// Fewer buffers than the hand-over needs (<see cref="PublicationHandover{T}.MinimumBufferCount"/>).
    /// </exception>
    public SalvageReadings(int bufferCount)
    {
        this.Handover = new PublicationHandover<HeapReading>(bufferCount, TheHeapsOneRow);
        _reader = new Publication<HeapReading>(this.Handover, this);
    }

    /// <summary>The buffers the heap's counts are published into and handed back from.</summary>
    public PublicationHandover<HeapReading> Handover { get; }

    /// <summary>The tick the row now held came from, or -1 before the first one was taken.</summary>
    public long Tick { get; private set; } = -1;

    /// <summary>
    /// The heap as the newest publication left it: one row, how much scrap is on it and how much has been
    /// taken off it. This is the name the mod's layout file binds its table to.
    /// </summary>
    [Bound]
    public partial RowsOf<HeapReading> Heap { get; }

    /// <summary>
    /// Subscribes to the heap by the ID the mod's module registered, from the calling thread. The world is
    /// not kept: presentation reads the buffers it is handed and never live simulation state.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="world"/> is null.</exception>
    /// <exception cref="ArgumentException">No module of the world registered the mod's heap.</exception>
    public void Subscribe(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        world.Subscribe(SalvageModule.TheHeapPublished, _reader);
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

        this.Heap.Take(published.Rows);
        Tick = published.Tick;
        this.Handover.Release();
        return true;
    }

    /// <summary>
    /// Refused: the heap is counted in whole units, so no column of this publication holds
    /// <see cref="Fixed64"/> values.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Write(int column, ReadOnlySpan<Fixed64> values, Span<HeapReading> rows) =>
        throw new NotSupportedException(FormattableString.Invariant(
            $"The salvage yard's heap is counted in whole units, so column {column} of it is no column of ")
            + "fractional values.");

    /// <summary>
    /// Refused: the heap is a store of one row and not of entities, so no row of it is of one.
    /// </summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public void Write(ReadOnlySpan<EntityId> ids, Span<HeapReading> rows) =>
        throw new NotSupportedException(
            "The salvage yard's heap is the mod's own store of one row, so no row of it is of an entity.");

    /// <summary>
    /// Copies a tick's counts into the row, in the order the mod's publication declared its columns: what is
    /// on the heap first, what has been taken off it second.
    /// </summary>
    public void Write(int column, ReadOnlySpan<long> values, Span<HeapReading> rows)
    {
        for (var row = 0; row < values.Length; row++)
        {
            if (column == 0)
            {
                rows[row].OnTheHeap = values[row];
            }
            else
            {
                rows[row].TakenOut = values[row];
            }
        }
    }
}
