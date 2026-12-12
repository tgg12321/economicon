// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Economicon.Net;

/// <summary>
/// One peer's messages, in the order they were sent, until that peer polls for them. Bytes are appended at
/// the tail of one array, each message as [i32 length][i32 sender][bytes]; when the tail cannot take a
/// message that the capacity still can, the queued bytes are packed to the front, the way
/// Economicon.Sim's CommandQueue packs its payloads. So one capacity number bounds a peer's inbox, memory
/// stands for the traffic there really is, a message is never split, and nothing allocates.
/// </summary>
internal sealed class Inbox(int peer, int byteCapacity, int messageByteLimit)
{
    private const int RecordHeaderBytes = sizeof(int) + sizeof(int);

    private readonly byte[] _bytes = new byte[byteCapacity];

    // Where the message polled for next starts, and where the next message sent will go.
    private int _head;
    private int _tail;

    /// <summary>The bytes an inbox takes to hold one message of <paramref name="messageByteLimit"/> bytes.</summary>
    internal static int LeastCapacityFor(int messageByteLimit) => RecordHeaderBytes + messageByteLimit;

    /// <summary>Queues a copy of <paramref name="message"/> behind what this peer has not polled for yet.</summary>
    /// <exception cref="ArgumentException">The message is over the limit one message may carry.</exception>
    /// <exception cref="InvalidOperationException">The inbox holds as many unpolled bytes as it has room for.</exception>
    internal void Put(int fromPeer, ReadOnlySpan<byte> message)
    {
        if (message.Length > messageByteLimit)
        {
            throw new ArgumentException(
                $"A message of {Number(message.Length)} bytes to peer {Number(peer)} is over the "
                + $"{Number(messageByteLimit)} bytes a message of this transport may carry.",
                nameof(message));
        }

        var record = RecordHeaderBytes + message.Length;
        var queued = _tail - _head;
        if (record > _bytes.Length - queued)
        {
            throw new InvalidOperationException(
                $"A message of {Number(message.Length)} bytes to peer {Number(peer)} does not fit that "
                + $"peer's inbox, which holds {Number(queued)} of the {Number(_bytes.Length)} bytes that "
                + "are its capacity. That peer has not polled for what was sent to it.");
        }

        if (record > _bytes.Length - _tail)
        {
            PackTheQueuedBytes();
        }

        BitConverter.TryWriteBytes(_bytes.AsSpan(_tail), message.Length);
        BitConverter.TryWriteBytes(_bytes.AsSpan(_tail + sizeof(int)), fromPeer);
        message.CopyTo(_bytes.AsSpan(_tail + RecordHeaderBytes));
        _tail += record;
    }

    /// <summary>Takes the message queued longest into <paramref name="into"/>; false when none is queued.</summary>
    /// <exception cref="ArgumentException">The waiting message does not fit the buffer.</exception>
    internal bool TryTake(Span<byte> into, out int fromPeer, out int byteCount)
    {
        if (_head == _tail)
        {
            fromPeer = -1;
            byteCount = 0;
            return false;
        }

        var length = BitConverter.ToInt32(_bytes.AsSpan(_head));
        if (length > into.Length)
        {
            throw new ArgumentException(
                $"A message of {Number(length)} bytes waiting for peer {Number(peer)} does not fit the "
                + $"{Number(into.Length)} bytes of the buffer it was to be received into.",
                nameof(into));
        }

        fromPeer = BitConverter.ToInt32(_bytes.AsSpan(_head + sizeof(int)));
        _bytes.AsSpan(_head + RecordHeaderBytes, length).CopyTo(into);
        _head += RecordHeaderBytes + length;
        byteCount = length;
        return true;
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    // The copy costs what is queued, which over loopback is a tick's worth, and a peer that drains its inbox
    // every tick never pays it: the inbox is empty, so head and tail go back to 0 with nothing to move.
    private void PackTheQueuedBytes()
    {
        _bytes.AsSpan(_head, _tail - _head).CopyTo(_bytes.AsSpan(0));
        _tail -= _head;
        _head = 0;
    }
}
