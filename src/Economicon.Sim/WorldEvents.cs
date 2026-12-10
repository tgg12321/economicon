// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics.CodeAnalysis;
using Economicon.Core;

namespace Economicon.Sim;

/// <summary>
/// The sim event types of one world and the events of the tick being run (design section 4.7). One buffer a
/// type, each holding its tick's events in publish order; the buffers are cleared when the tick closes, so
/// the event queue is empty at every tick boundary and nothing of it is world state. It also holds the
/// thread the world's systems are running on, which is the only thread that may publish.
/// </summary>
internal sealed class WorldEvents
{
    /// <summary>How many of one type's events a tick may publish unless the host says otherwise.</summary>
    internal const int DefaultCapacity = 8192;

    // No managed thread has this ID, so it stands for "no system of this world is running".
    private const int NoThread = 0;

    private readonly List<IEventBuffer> _buffers = [];

    internal WorldEvents(int capacity) => Capacity = capacity;

    /// <summary>How many of one type's events a tick may publish.</summary>
    internal int Capacity { get; }

    /// <summary>
    /// The thread the world's systems are running on, which is the one a publish must come from;
    /// <see cref="NoThread"/> between two ticks.
    /// </summary>
    internal int PublishingThread { get; private set; } = NoThread;

    /// <summary>Whether no event of any type is waiting to be read: true at every tick boundary.</summary>
    internal bool NoneQueued
    {
        get
        {
            foreach (var buffer in _buffers)
            {
                if (buffer.PublishedCount != 0)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>
    /// The buffer of event type <paramref name="id"/> as this world holds it, made when
    /// <paramref name="module"/> is the first to name it. With <paramref name="registering"/> the module
    /// takes the type as its own; without it the module only names a type another module registers.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The type is registered with another payload, or two modules registered it.
    /// </exception>
    internal WorldEvent<T> Of<T>(NamespacedId id, NamespacedId module, bool registering)
        where T : unmanaged
    {
        var found = Find(id);
        if (found is null)
        {
            found = new WorldEvent<T>(id, module, this, Capacity);
            _buffers.Add(found);
        }

        if (found is not WorldEvent<T> buffer)
        {
            throw new ArgumentException(
                $"Event type '{id}' carries another payload than {typeof(T)}: the module that registered it "
                + "named the payload its events really carry, and every module that reads them names the same "
                + "one.",
                nameof(id));
        }

        if (!registering)
        {
            return buffer;
        }

        if (found.RegisteredBy != default)
        {
            // In ID order: what a host prints may not depend on which module happened to register first.
            var left = found.RegisteredBy;
            throw new ArgumentException(
                $"Two event types have the event type ID '{id}': one from module "
                + $"'{(left <= module ? left : module)}' and one from module "
                + $"'{(left <= module ? module : left)}'.",
                nameof(id));
        }

        found.RegisteredBy = module;
        return buffer;
    }

    /// <summary>
    /// Refuses an event type a module named but no module registered: nothing would ever publish it, so the
    /// module that reads it is reading a type its world does not have.
    /// </summary>
    /// <exception cref="WorldLoadException">A module named a type no module registered.</exception>
    internal void RefuseATypeNoModuleRegistered()
    {
        foreach (var buffer in _buffers)
        {
            if (buffer.RegisteredBy == default)
            {
                throw new WorldLoadException(
                    $"Module '{buffer.AskedBy}' reads event type '{buffer.Id}', which no module registered: a "
                    + "pack that reads another pack's events names the type that pack registered, and the "
                    + "world is built with that pack in it.");
            }
        }
    }

    /// <summary>
    /// The same registration as <see cref="Of{T}"/>, with the type's events also handed to the host when a
    /// tick closes: how a module says that presentation, logs or metrics receive them (design section 4.7).
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The type is registered with another payload, or two modules registered it.
    /// </exception>
    internal WorldEvent<T> Outbound<T>(NamespacedId id, NamespacedId module)
        where T : unmanaged
    {
        var buffer = Of<T>(id, module, registering: true);
        buffer.HandToTheHost();
        return buffer;
    }

    /// <summary>
    /// Registers the engine's own rejection type, before any module has named anything: a pack reads it by
    /// its ID alone, and a module that registers it fails the load as any second registration does. Its
    /// per-tick capacity is the command queue's rather than the world's, because the step publishes one
    /// event per rejected command and a tick cannot reject more commands than the queue holds: no run of
    /// refused commands can fail a tick on the event capacity.
    /// </summary>
    internal WorldEvent<CommandRejected> AddTheRejectionType(NamespacedId module, int commandCapacity)
    {
        var buffer = new WorldEvent<CommandRejected>(
            new NamespacedId(CommandRejections.EventType), module, this, commandCapacity);
        buffer.HandToTheHost();
        ((IEventBuffer)buffer).RegisteredBy = module;
        _buffers.Add(buffer);
        return buffer;
    }

    /// <summary>The world's systems are running on the calling thread, which may publish until it stops.</summary>
    internal void PublishingOnThisThread() => PublishingThread = Environment.CurrentManagedThreadId;

    /// <summary>No system of the world is running, so nothing may publish.</summary>
    internal void NoPublishing() => PublishingThread = NoThread;

    /// <summary>
    /// Closes the tick: every buffer goes back to empty, so the next tick starts with none and the queue is
    /// empty at the boundary. Hands back how many events of every type the tick published, which the world
    /// records on its metrics.
    /// </summary>
    internal int CloseTick()
    {
        var published = 0;
        foreach (var buffer in _buffers)
        {
            published += buffer.PublishedCount;
            buffer.ClearForTheNextTick();
        }

        return published;
    }

    /// <summary>
    /// Drops the events of a tick that threw, which <see cref="World.Advance"/> does where that tick would
    /// have closed: the queue is empty at every tick boundary (design section 4.7), the next tick reads none
    /// of a tick that did not happen, and the host goes on reading the last tick that ran to its end.
    /// </summary>
    internal void DropTheFailedTicksEvents()
    {
        foreach (var buffer in _buffers)
        {
            buffer.DropTheFailedTicksEvents();
        }
    }

    /// <summary>Why <paramref name="publisher"/> may not publish an event of <paramref name="type"/> here.</summary>
    /// <exception cref="InvalidOperationException">Always.</exception>
    [DoesNotReturn]
    internal void ThrowCannotPublishHere(in SystemContext publisher, NamespacedId type)
    {
        if (publisher.Access is null)
        {
            throw new InvalidOperationException(
                $"An event of type '{type}' cannot be published with a context no world gave out: a system "
                + "publishes with the context it was run with.");
        }

        // Before the thread cases: a chunk runs on a worker as readily as on the system's own thread, and
        // the caller is told what it really did rather than which thread it happened to land on.
        if (publisher.Jobs.RunsAChunkOnThisThread())
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"System '{publisher.System}' cannot publish an event of type '{type}' from inside a chunk in tick {publisher.Tick}: chunks run on several threads in no fixed order, so the events would come in a different order from run to run. Publish on the system's own thread, before or after its parallel call."));
        }

        if (PublishingThread == NoThread)
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"System '{publisher.System}' cannot publish an event of type '{type}' in tick {publisher.Tick}: no system of its world is running. An event is published during a system's own run, and a host between two ticks reads the tick's outbound events instead."));
        }

        throw new InvalidOperationException(FormattableString.Invariant(
            $"System '{publisher.System}' cannot publish an event of type '{type}' in tick {publisher.Tick} from another thread than the one running it: the order a tick's events are read in is the order they were published in, which several threads would not agree on."));
    }

    /// <summary>
    /// Fails the tick because <paramref name="type"/> has published its whole per-tick
    /// <paramref name="capacity"/>: an event is never dropped to make room.
    /// </summary>
    /// <exception cref="InvalidOperationException">Always.</exception>
    [DoesNotReturn]
    internal static void ThrowPastTheCapacity(in SystemContext publisher, NamespacedId type, int capacity)
    {
        throw new InvalidOperationException(FormattableString.Invariant(
            $"System '{publisher.System}' published more than {capacity} events of type '{type}' in tick {publisher.Tick}, which is every one the tick may publish of a type: no event is dropped to make room. Build the world with a larger event capacity, or publish fewer."));
    }

    private IEventBuffer? Find(NamespacedId id)
    {
        foreach (var buffer in _buffers)
        {
            if (buffer.Id == id)
            {
                return buffer;
            }
        }

        return null;
    }
}
