// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Net.Tests;

// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class LoopbackTransportAllocationTests
{
    private const int WarmUpRounds = 100;
    private const int MeasuredRounds = 2_000;
    private const int MessageByteLimit = 64;

    // Two messages a round and three rounds' worth of room: the inbox packs its queued bytes to the front
    // while the measurement runs, so what packing costs is on the count too.
    private const int InboxByteCapacity = 6 * (MessageByteLimit + 8);

    /// <summary>
    /// Every tick of every run sends its commands and its turn over a transport, so a byte here is a byte a
    /// tick (the performance rule).
    /// </summary>
    [Test]
    public void SendAndTryReceive_AfterWarmUp_AllocateNothing()
    {
        var network = new LoopbackNetwork(2, MessageByteLimit, InboxByteCapacity);
        var sender = network.PeerAt(1);
        var receiver = network.PeerAt(0);
        var message = new byte[MessageByteLimit];
        var into = new byte[MessageByteLimit];
        long bytesReceived = 0;

        var allocated = Allocation.Measure(WarmUpRounds, MeasuredRounds, _ =>
        {
            sender.Send(0, message);
            sender.Send(0, message);
            receiver.TryReceive(into, out _, out var first);
            receiver.TryReceive(into, out _, out var second);
            bytesReceived += first + second;
        });

        Assert.That(allocated, Is.Zero);

        // Nothing was skipped: every round sent two messages and received both.
        Assert.That(
            bytesReceived,
            Is.EqualTo(2L * MessageByteLimit * (WarmUpRounds + MeasuredRounds)));
    }

    /// <summary>A peer that polls an empty inbox is the common case: a tick with no message waiting.</summary>
    [Test]
    public void TryReceive_OnAnEmptyInboxAfterWarmUp_AllocatesNothing()
    {
        var network = new LoopbackNetwork(2, MessageByteLimit, InboxByteCapacity);
        var receiver = network.PeerAt(0);
        var into = new byte[MessageByteLimit];
        var received = false;

        var allocated = Allocation.Measure(
            WarmUpRounds, MeasuredRounds, _ => received |= receiver.TryReceive(into, out _, out _));

        Assert.That(allocated, Is.Zero);
        Assert.That(received, Is.False);
    }
}
