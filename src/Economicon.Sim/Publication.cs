// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A subscriber's publication as the world holds it: where a tick's columns are copied and handed over,
/// without the world naming the reader's row type. A reader makes a <see cref="Publication{T}"/>, which is
/// the only kind of these, and subscribes it to a publication ID
/// (<see cref="World.Subscribe(NamespacedId, Publication)"/>).
/// </summary>
/// <remarks>
/// A world's publications have row types of their own, so what it holds them all in cannot be generic. That
/// is what this base is for, and why it cannot be derived from outside the assembly.
/// </remarks>
public abstract class Publication
{
    private protected Publication()
    {
    }

    /// <summary>
    /// Whether the reader kept room for each row's value from the tick before, which is what a publication
    /// its module opted into interpolation for is copied into
    /// (<see cref="PublicationDeclaration.PreviousValues"/>).
    /// </summary>
    internal abstract bool PreviousValues { get; }

    /// <summary>The most rows one publication may have, which is what the reader's buffers hold.</summary>
    internal abstract int RowCapacity { get; }

    /// <summary>What one row of the reader's own row type costs, which is what the world counts bytes in.</summary>
    internal abstract int RowByteSize { get; }

    /// <summary>The rows the latest publish handed over, and 0 before the first one.</summary>
    internal abstract int RowsPublished { get; }

    /// <summary>
    /// How many times the hand-over's sim side blocked, spun or retried
    /// (<see cref="PublicationHandover{T}.SimWaits"/>).
    /// </summary>
    internal abstract long SimWaits { get; }

    /// <summary>
    /// Copies values of one column of this tick into the rows the reader will take, converting them as the
    /// reader's rows hold them. Each call appends to the column, so a publication of entities copies every
    /// column once per archetype table; every column of one publication ends up covering the same rows.
    /// </summary>
    public abstract void Copy(int column, ReadOnlySpan<Fixed64> values);

    /// <summary>The same for a column of counts.</summary>
    public abstract void Copy(int column, ReadOnlySpan<long> values);

    /// <summary>
    /// Hands the rows the copies filled over as the publication of <paramref name="tick"/>, and starts the
    /// next one. Never waits.
    /// </summary>
    public void Publish(long tick) => this.Publish(tick, []);

    /// <summary>
    /// Copies the entity of each of the next rows, which is what a publication of entities appends once per
    /// archetype table beside the table's component columns.
    /// </summary>
    internal abstract void CopyIds(ReadOnlySpan<EntityId> ids);

    /// <summary>
    /// Hands the rows over as the publication of <paramref name="tick"/>, with
    /// <paramref name="fromRows"/> saying where in the publication before it each row's previous value is:
    /// empty for rows that keep their place, which is a publication of table store columns, and otherwise
    /// one entry a row, negative for a row whose entity was not in the publication before.
    /// </summary>
    internal abstract void Publish(long tick, ReadOnlySpan<int> fromRows);

    /// <summary>
    /// Refuses a copy whose columns do not cover the same rows, which <see cref="Publish(long)"/> would
    /// refuse. The world asks once the tick's columns are copied and before it hands any publication of the
    /// tick over, so a tick this refuses hands nothing over.
    /// </summary>
    /// <exception cref="InvalidOperationException">The columns copied for this tick do not cover the same rows.</exception>
    internal abstract void CheckTheCopy();

    /// <summary>
    /// The world has taken this reader's subscription up, so the next publication is the first of it: what
    /// was published before belongs to ticks this subscription was not copied on.
    /// </summary>
    internal abstract void Subscribed();

    /// <summary>
    /// The copy of a tick is about to start, so nothing of the tick before it is left in what the copy
    /// builds up. The world calls it before the first column of every tick rather than relying on the
    /// hand-over of the tick before: a tick whose copy threw leaves the publication as empty as it leaves
    /// the rest of the world's per-tick state (<see cref="World.Advance"/>).
    /// </summary>
    internal abstract void StartTheTick();
}
