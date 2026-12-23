// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;

namespace Economicon.Host;

/// <summary>
/// Carries one outbound event type from the simulation thread to the frame: the tick callback a
/// <see cref="SessionPort"/> was given copies what a tick published into it, and the frame reads the events
/// back in the order they were published, each with the tick it was published in.
/// </summary>
public sealed class OutboundEvents<T>
    where T : unmanaged
{
    // Single producer and consumer, as the driver's order ring is: the simulation owns a slot until it
    // publishes _taken, and only the frame moves _read. Neither side waits for the other.
    private readonly Carried[] _carried;
    private long _taken;
    private long _read;
    private int _dropped;

    internal OutboundEvents(NamespacedId id, int capacity)
    {
        Id = id;
        _carried = new Carried[capacity];
    }

    internal NamespacedId Id { get; }

    internal int Capacity => _carried.Length;

    /// <summary>
    /// Copy the events a tick published, from the simulation thread, during that tick's callback only. Events
    /// the buffer has no room for are dropped and counted in the host's report; the tick never waits.
    /// </summary>
    public void Take(long tick, ReadOnlySpan<T> published)
    {
        for (var i = 0; i < published.Length; i++)
        {
            if (_taken - Volatile.Read(ref _read) == _carried.Length)
            {
                // Keep the oldest and drop the rest of this tick, not just this one event: carrying a later
                // event over a gap would hand the frame a tick's events out of publish order.
                Interlocked.Add(ref _dropped, published.Length - i);
                return;
            }

            ref var slot = ref _carried[_taken % _carried.Length];
            slot.Tick = tick;
            slot.Payload = published[i];
            Volatile.Write(ref _taken, _taken + 1);
        }
    }

    /// <summary>
    /// Read the oldest event the frame has not read yet, from the frame thread only. False, and a tick of -1,
    /// when every event taken so far has been read.
    /// </summary>
    public bool TryRead(out long tick, out T payload)
    {
        if (_read == Volatile.Read(ref _taken))
        {
            tick = -1;
            payload = default;
            return false;
        }

        ref var slot = ref _carried[_read % _carried.Length];
        tick = slot.Tick;
        payload = slot.Payload;
        Volatile.Write(ref _read, _read + 1);
        return true;
    }

    internal int TakeDrops() => Interlocked.Exchange(ref _dropped, 0);

    private struct Carried
    {
        internal long Tick;
        internal T Payload;
    }
}
