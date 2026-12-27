// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// One kind of work waiting for the upload thread. Any thread hands an item over with a single
/// compare-and-swap and is never put behind the upload thread or behind another thread handing one over; the
/// upload thread takes the whole list with one exchange and works through it in the order the items were
/// handed over (Linux's llist, include/linux/llist.h; work/frame-handoff/progress.md, T1).
/// </summary>
internal sealed class UploadHandoff<T>
    where T : class, IWaitingToUpload<T>
{
    // Handed over and not yet taken, newest first.
    private T? _handedOver;

    // The upload thread's own queue, oldest first. Only the upload thread touches these two.
    private T? _head;
    private T? _tail;

    // How many items the handoff has still to finish. The queue itself is no other thread's to read, so this
    // is what tells one whether there is work left in here.
    private int _waiting;

    /// <summary>The item the upload thread is working through, or null when it has none.</summary>
    internal T? Next => _head;

    /// <summary>Whether anything handed over has still to be finished. Readable from any thread.</summary>
    internal bool AnythingWaiting => Volatile.Read(ref _waiting) > 0;

    /// <summary>Hands an item over, taking no lock at all.</summary>
    internal void Add(T item)
    {
        Interlocked.Increment(ref _waiting);

        // The compare-and-swap fails only when another thread handed an item over in between, and then links
        // this one on in front of that one: the order the items are staged in is the order these swaps
        // succeed in, which Take restores.
        var newest = Volatile.Read(ref _handedOver);
        while (true)
        {
            item.NextWaitingToUpload = newest;
            var seen = Interlocked.CompareExchange(ref _handedOver, item, newest);
            if (ReferenceEquals(seen, newest))
            {
                return;
            }

            newest = seen;
        }
    }

    /// <summary>
    /// Moves everything handed over since the last take onto the upload thread's own queue, oldest first and
    /// behind whatever the thread is already working through. A pointer walk over the links the items carry
    /// themselves: nothing is allocated, here or on the thread that handed one over.
    /// </summary>
    internal void Take()
    {
        var newest = Interlocked.Exchange(ref _handedOver, null);
        if (newest is null)
        {
            return;
        }

        // The newest handed over is the last of the batch once it is reversed.
        var last = newest;
        T? oldestFirst = null;
        while (newest is not null)
        {
            var older = newest.NextWaitingToUpload;
            newest.NextWaitingToUpload = oldestFirst;
            oldestFirst = newest;
            newest = older;
        }

        if (_tail is null)
        {
            _head = oldestFirst;
        }
        else
        {
            _tail.NextWaitingToUpload = oldestFirst;
        }

        _tail = last;
    }

    /// <summary>
    /// Takes the item the upload thread has finished off the queue, leaving it linked to nothing, so an item
    /// that has been staged holds nothing else alive.
    /// </summary>
    internal void Finished(T item)
    {
        _head = item.NextWaitingToUpload;
        item.NextWaitingToUpload = null;
        if (_head is null)
        {
            _tail = null;
        }

        Interlocked.Decrement(ref _waiting);
    }
}
