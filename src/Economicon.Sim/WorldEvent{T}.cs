// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// A sim event type as one world holds it, with the events of the tick being run (design section 4.7).
/// <see cref="ModuleBuilder.AddEventType"/> hands it to the module that registers the type and
/// <see cref="ModuleBuilder.GetEventType"/> to any other module that names it, so two packs react to each
/// other knowing nothing but the type's ID. A system publishes through the context it runs in; the systems
/// after it in the tick's run order read what it published, and the next tick starts with none.
/// </summary>
/// <typeparam name="T">
/// What one event carries. An unmanaged struct, so an event holds no reference into a world and costs
/// nothing to keep in the buffer the world took once.
/// </typeparam>
public sealed class WorldEvent<T> : IEventBuffer
    where T : unmanaged
{
    private readonly WorldEvents _events;

    private readonly NamespacedId _askedBy;

    // Taken once, of the type's per-tick capacity: publishing never grows either, which is what the world's
    // 0 bytes a tick needs. The tick being run publishes into the first and the host reads the second; an
    // outbound type swaps the two when the tick closes, so neither is ever copied.
    private T[] _published;
    private T[] _handedToTheHost = [];

    private NamespacedId _registeredBy;
    private bool _outbound;
    private int _count;
    private int _handedOutCount;

    internal WorldEvent(NamespacedId id, NamespacedId askedBy, WorldEvents events, int capacity)
    {
        Id = id;
        _askedBy = askedBy;
        _events = events;
        _published = new T[capacity];
    }

    /// <summary>The event type's stable identity, <c>pack:name</c>.</summary>
    public NamespacedId Id { get; }

    /// <summary>
    /// The events of this type published so far in the tick being run, in publish order: the run order of
    /// the systems that published them, and within one system the order it published them in (design
    /// section 4.7). Empty between two ticks, and empty for a system that runs before every publisher of
    /// the tick. Good until the next publish or the end of the tick.
    /// </summary>
    public ReadOnlySpan<T> PublishedThisTick => _published.AsSpan(0, _count);

    /// <summary>
    /// The events of this type the tick that just ran published, in the same order its systems read them:
    /// what the host takes at Publish, once <see cref="World.Advance"/> has returned. They stay where they
    /// are while the next tick runs, which publishes into the other buffer, and are replaced when that tick
    /// closes: presentation reads what the sim published and never the sim's live events. Empty for a type no
    /// module registered as outbound (<see cref="ModuleBuilder.AddOutboundEventType"/>), and empty for a tick
    /// that published none: an outbound event is of its own tick and of no other.
    /// </summary>
    public ReadOnlySpan<T> OutboundLastTick => _handedToTheHost.AsSpan(0, _handedOutCount);

    NamespacedId IEventBuffer.AskedBy => _askedBy;

    NamespacedId IEventBuffer.RegisteredBy
    {
        get => _registeredBy;
        set => _registeredBy = value;
    }

    int IEventBuffer.PublishedCount => _count;

    /// <summary>
    /// Publishes <paramref name="payload"/> as the next event of this type in the tick being run: a system,
    /// or the apply step of an action, telling the systems after it what happened. Nothing is allocated, and
    /// no later tick reads it back.
    /// </summary>
    /// <param name="publisher">The context of the system publishing, on that system's own thread.</param>
    /// <param name="payload">What the event carries.</param>
    /// <exception cref="InvalidOperationException">
    /// No system of the event type's world is running, the call was made on another thread than the one
    /// running it, or it was made from inside a chunk of a parallel call, whose events would come in
    /// whichever order the threads ran. Or the tick has published this type's whole per-tick capacity
    /// (<see cref="WorldBuilder.EventCapacity"/>): an event is never dropped to make room.
    /// </exception>
    public void Publish(in SystemContext publisher, in T payload)
    {
        // One comparison on the tick path: the world marks the thread its systems are running on and takes
        // the mark off between two ticks, so a publish from the host, from a worker or through a context no
        // world gave out all fail here. What is left is a chunk the system's own thread is running, which is
        // a call that thread holds; asking the scheduler the whole chunk question instead costs 34 ns a
        // publish, 340 us of a tick of ten thousand (progress.md, T5).
        if (_events.PublishingThread != Environment.CurrentManagedThreadId
            || publisher.Access is null
            || publisher.Jobs.HoldsACallOnThisThread())
        {
            _events.ThrowCannotPublishHere(in publisher, Id);
        }

        if (_count == _published.Length)
        {
            WorldEvents.ThrowPastTheCapacity(in publisher, Id, _published.Length);
        }

        _published[_count] = payload;
        _count++;
    }

    /// <summary>
    /// The type's events also go to the host when a tick closes, which takes the second buffer the swap
    /// needs. Called while the world is built, so a tick allocates nothing for it.
    /// </summary>
    internal void HandToTheHost()
    {
        _outbound = true;
        _handedToTheHost = new T[_published.Length];
    }

    void IEventBuffer.ClearForTheNextTick()
    {
        if (_outbound)
        {
            // Swapped rather than copied: the tick's events become the ones the host reads and the buffer it
            // was reading takes the next tick's, so closing a tick of ten thousand events costs two
            // references.
            (_published, _handedToTheHost) = (_handedToTheHost, _published);
            _handedOutCount = _count;
        }

        _count = 0;
    }

    // Without the swap an outbound type makes: what the host reads stays the last tick that closed, so a
    // failed tick's half of a tick's events never reaches presentation.
    void IEventBuffer.DropTheFailedTicksEvents() => _count = 0;
}
