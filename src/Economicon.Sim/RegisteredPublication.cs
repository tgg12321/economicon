// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// One publication of a built world: the view subscribed to it, how many times the world has copied it, and
/// what it copies, which is either the columns of table stores
/// (<see cref="RegisteredTablePublication"/>) or the components of entities
/// (<see cref="RegisteredEntityPublication"/>). The copy runs in <see cref="SystemPhase.Publish"/> on the
/// sim thread; a subscription is asked for from the reader's thread and taken up at the next copy.
/// </summary>
internal abstract class RegisteredPublication
{
    // What a reader asked for and the sim has not taken up yet: a publication to copy into, or this
    // publication's own NoView marker to stop copying. One field, so the last ask a reader made is the one
    // the next copy takes up however fast it subscribed and unsubscribed; the reader writes it and the sim
    // takes it, neither waiting on the other.
    private readonly object _noView = new();

    private object? _asked;

    private Publication? _subscriber;

    // The check of the world that owns the publication, when that world checks store access.
    private SystemStoreAccess? _check;

    private protected RegisteredPublication(
        NamespacedId id, NamespacedId module, IWorldStore[] reads, bool previousValues)
    {
        Id = id;
        Module = module;
        Reads = reads;
        PreviousValues = previousValues;
    }

    /// <summary>The publication's stable identity, <c>pack:name</c>.</summary>
    internal NamespacedId Id { get; }

    /// <summary>The module that declared it, which a refusal about its reads names.</summary>
    internal NamespacedId Module { get; }

    /// <summary>The stores it declared to read, resolved to the world's own.</summary>
    internal IWorldStore[] Reads { get; }

    /// <summary>
    /// Whether it also hands over each row's value from the tick before, which its module declared
    /// (<see cref="PublicationDeclaration.PreviousValues"/>).
    /// </summary>
    internal bool PreviousValues { get; }

    /// <summary>How many times the world has copied it, which is 0 for one nobody subscribed to.</summary>
    internal long CopyCount { get; private set; }

    /// <summary>
    /// The rows the latest copy handed over, which is 0 for a tick on which nobody was subscribed: what the
    /// world records as this tick's rows (<see cref="World.PublicationRowSeries"/>).
    /// </summary>
    internal int RowsLastCopied { get; private set; }

    /// <summary>
    /// The bytes of the reader's rows that copy filled, the values of the tick before included where this
    /// publication hands them over (<see cref="World.PublicationByteSeries"/>).
    /// </summary>
    internal long BytesLastCopied { get; private set; }

    /// <summary>
    /// How many times the sim side waited to hand this publication over
    /// (<see cref="World.PublicationSimWaitSeries"/>), and 0 for one nobody is subscribed to, which is not
    /// handed over at all.
    /// </summary>
    internal long SimWaits => _subscriber?.SimWaits ?? 0;

    /// <summary>From here on, a read of a store this publication did not declare is refused.</summary>
    internal void CheckedBy(SystemStoreAccess check) => _check = check;

    /// <summary>
    /// Asks for <paramref name="reader"/> to be the view this publication is copied into, from the reader's
    /// own thread: the next copy takes it up. One view at a time, so a second ask replaces the first.
    /// </summary>
    internal void Requested(Publication reader) => Volatile.Write(ref _asked, reader);

    /// <summary>
    /// Asks for this publication to stop being copied, from the reader's own thread: the next copy takes
    /// the ask up and copies nothing from then on.
    /// </summary>
    internal void Dropped() => Volatile.Write(ref _asked, _noView);

    /// <summary>
    /// Copies the tick's values into the subscriber's rows, without handing them over: the world copies
    /// every publication of the tick before it hands any over (<see cref="HandOver"/>). A publication nobody
    /// subscribed to costs the comparison below and nothing else.
    /// </summary>
    internal void Copy()
    {
        if (Volatile.Read(ref _asked) is not null)
        {
            // One exchange, a full fence, so whatever the reader built is observable before the sim uses it.
            var asked = Interlocked.Exchange(ref _asked, null);
            _subscriber = ReferenceEquals(asked, _noView) ? null : (Publication?)asked;
            _subscriber?.Subscribed();
            this.SubscriberChanged();
        }

        if (_subscriber is null)
        {
            // Nothing was copied, so this tick's rows and bytes are none: a view that unsubscribed must not
            // leave the last tick it was copied on standing as the world's latest numbers.
            RowsLastCopied = 0;
            BytesLastCopied = 0;
            return;
        }

        // Before the first column of the tick, not after the hand-over of the one before it: a tick whose
        // copy threw leaves the world's per-tick state empty (World.Advance), and the rows this tick's
        // columns cover are part of that state.
        _subscriber.StartTheTick();

        _check?.EnterPublication(this);
        try
        {
            this.CopyValues(_subscriber);
        }
        finally
        {
            // Also when a read was refused: the stores the publication declared are nobody's between two
            // copies, and the tick fails with the refusal.
            _check?.LeavePublication(this);
        }

        // Part of the copy rather than of the hand-over, so every refusal a tick's publications can meet
        // comes before the first of them is handed over.
        _subscriber.CheckTheCopy();
    }

    /// <summary>
    /// Hands what <see cref="Copy"/> copied over as the publication of <paramref name="tick"/>, once every
    /// publication of the tick has been copied.
    /// </summary>
    internal void HandOver(long tick)
    {
        if (_subscriber is null)
        {
            return;
        }

        this.Hand(_subscriber, tick);

        // After the hand-over, which is where the rows of the tick are settled: a publication of entities
        // only knows how many rows it has once every archetype table has been copied.
        RowsLastCopied = _subscriber.RowsPublished;
        BytesLastCopied = (long)RowsLastCopied * _subscriber.RowByteSize * (PreviousValues ? 2 : 1);
        CopyCount++;
    }

    /// <summary>Copies every value of this tick into the rows the subscriber will take.</summary>
    private protected abstract void CopyValues(Publication subscriber);

    /// <summary>Hands the copied rows over as the publication of <paramref name="tick"/>.</summary>
    private protected abstract void Hand(Publication subscriber, long tick);

    /// <summary>
    /// A subscription or an unsubscription has been taken up, so whatever the copy kept of the publications
    /// before it is of ticks this subscription was not copied on.
    /// </summary>
    private protected virtual void SubscriberChanged()
    {
    }
}
