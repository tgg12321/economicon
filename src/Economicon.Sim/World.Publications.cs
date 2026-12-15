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
    /// <summary>
    /// The metric series carrying what the tick's copy of its publications took, in nanoseconds: the time
    /// the frame's budget is stated on (design section 4.2), sampled on every tick of every world whose
    /// modules registered a publication and on no other. A host or a mod finds it on
    /// <see cref="Metrics"/> under this name.
    /// </summary>
    public const string PublicationCopyNanosecondSeries = "engine:publications.copy_nanoseconds";

    /// <summary>The rows that copy handed over, over every publication a view had subscribed to.</summary>
    public const string PublicationRowSeries = "engine:publications.rows";

    /// <summary>
    /// The bytes of the reader's own rows it filled, the values of the tick before included where a
    /// publication hands them over.
    /// </summary>
    public const string PublicationByteSeries = "engine:publications.bytes";

    /// <summary>
    /// How many times the sim side blocked, spun or retried handing those publications over
    /// (<see cref="PublicationHandover{T}.SimWaits"/>): 0, which is the half of the frame's promise the sim
    /// keeps.
    /// </summary>
    public const string PublicationSimWaitSeries = "engine:publications.sim_waits";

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
    /// copy. One view at a time, so a second subscription to one ID replaces the first. A faulted world
    /// takes a subscription and hands the view nothing, because it copies nothing until it is restored and
    /// runs a tick (<see cref="Fault"/>).
    /// </summary>
    /// <exception cref="ArgumentException">
    /// No module registered a publication under <paramref name="publication"/>, or
    /// <paramref name="reader"/> keeps room for the values of the tick before where the publication
    /// publishes none, or the other way about.
    /// </exception>
    public void Subscribe(NamespacedId publication, Publication reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        var registered = Registered(publication);
        if (reader.PreviousValues != registered.PreviousValues)
        {
            throw new ArgumentException(
                $"Publication '{publication}' "
                + (registered.PreviousValues
                    ? "publishes the values of the tick before as well, which this reader keeps no room for"
                    : "publishes the values of this tick only, and this reader keeps room for the tick "
                        + "before's as well")
                + ": a reader keeps room for exactly what the publication it subscribes to copies.",
                nameof(reader));
        }

        registered.Requested(reader);
    }

    /// <summary>
    /// Stops the publication registered under <paramref name="publication"/> being copied, from the next
    /// <see cref="SystemPhase.Publish"/> on. Called from the reader's own thread while the world advances,
    /// and it never waits: the sim takes the ask up at the next copy, and a publication no view is
    /// subscribed to costs the world nothing.
    /// </summary>
    /// <exception cref="ArgumentException">No module registered a publication under <paramref name="publication"/>.</exception>
    public void Unsubscribe(NamespacedId publication) => Registered(publication).Dropped();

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
