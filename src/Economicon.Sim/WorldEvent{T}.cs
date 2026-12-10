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

    // Taken once, of the world's per-tick event capacity: publishing never grows it, which is what the
    // world's 0 bytes a tick needs.
    private readonly T[] _published;

    private readonly NamespacedId _askedBy;

    private NamespacedId _registeredBy;
    private int _count;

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

    void IEventBuffer.ClearForTheNextTick() => _count = 0;
}
