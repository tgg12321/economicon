// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// What a view outside a world reads it through: the publications its modules registered, the subscription
/// a reader asks for from its own thread, and how often each has been copied (design section 4.2). The copy
/// itself is <see cref="PublishStep"/>, in the tick's own <see cref="SystemPhase.Publish"/>.
/// </summary>
public sealed partial class World
{
    /// <summary>How many publications the world's modules registered.</summary>
    public int PublicationCount => _publications.All.Length;

    /// <summary>
    /// The ID of the publication at <paramref name="order"/>, which is ordinal ID order whatever order the
    /// modules registered them in, so the same number names the same publication in every run and on every
    /// machine.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="order"/> is negative or is not under <see cref="PublicationCount"/>.
    /// </exception>
    public NamespacedId GetPublication(int order)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(order);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(order, PublicationCount);
        return _publications.All[order].Id;
    }

    /// <summary>
    /// Subscribes <paramref name="reader"/> to the publication a module registered under
    /// <paramref name="publication"/>: from the next <see cref="SystemPhase.Publish"/> on, the tick's
    /// columns are copied into its rows and handed over (design section 4.2). Called from the reader's own
    /// thread while the world advances, and it never waits: the sim takes the subscription up at the next
    /// copy. One view at a time, so a second subscription to one ID replaces the first.
    /// </summary>
    /// <exception cref="ArgumentException">No module registered a publication under <paramref name="publication"/>.</exception>
    public void Subscribe(NamespacedId publication, Publication reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        Registered(publication).Requested(reader);
    }

    /// <summary>
    /// How many times the world has copied the publication registered under <paramref name="publication"/>,
    /// which is 0 for one no view has subscribed to.
    /// </summary>
    /// <exception cref="ArgumentException">No module registered a publication under <paramref name="publication"/>.</exception>
    public long CopyCountOf(NamespacedId publication) => Registered(publication).CopyCount;

    private RegisteredPublication Registered(NamespacedId publication) =>
        _publications.Find(publication) ?? throw new ArgumentException(
            $"The world has no publication '{publication}'.", nameof(publication));
}
