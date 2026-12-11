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

    /// <summary>
    /// Copies one column of this tick's values into the rows the reader will take, converting them as the
    /// reader's rows hold them. Every column of a publication has the row count the first one copied.
    /// </summary>
    public abstract void Copy(int column, ReadOnlySpan<Fixed64> values);

    /// <summary>The same for a column of counts.</summary>
    public abstract void Copy(int column, ReadOnlySpan<long> values);

    /// <summary>
    /// Hands the rows the copies filled over as the publication of <paramref name="tick"/>, and starts the
    /// next one. Never waits.
    /// </summary>
    public abstract void Publish(long tick);

    /// <summary>
    /// The world has taken this reader's subscription up, so the next publication is the first of it: what
    /// was published before belongs to ticks this subscription was not copied on.
    /// </summary>
    internal abstract void Subscribed();
}
