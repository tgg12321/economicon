// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// Every run records its command log, single-player included (design section 4.7): what the session gathered
/// into each tick's turn, in the order that tick applied it, the commands the world rejected among them.
/// </summary>
public class PlaySessionCommandLogTests
{
    private const int Slots = OrdersModule.Rows;

    /// <summary>The engine's own reload command type, as a host reads it.</summary>
    private static readonly NamespacedId ReloadType = new(ContentReloads.CommandType);

    // What the world applies in its first tick when the commands below are submitted before it, in the
    // order a tick orders them: player slot, then sequence. The session submitted them in another order.
    private static readonly string[] AppliedOrder =
    [
        "tick 0 slot 0 sequence 0 play:post payload 000000000100000000000000",
        "tick 0 slot 0 sequence 1 play:post payload 000000000200000000000000",
        "tick 0 slot 1 sequence 0 play:post payload 010000000300000000000000",
    ];

    private static readonly string[] OneRejectedCommand =
        ["tick 0 slot 0 sequence 0 play:post payload 040000000100000000000000"];

    [Test]
    public void TryAdvance_WithACommandLog_RecordsATicksCommandsInTheOrderThatTickAppliesThem()
    {
        using var host = new WorldHost();
        var orders = new OrdersModule();
        using var into = new MemoryStream();
        using var log = Plays.LogWriter(into);
        var session = Plays.Loopback(host.Build(orders), Slots, commandLog: log);

        // Not in (player slot, sequence) order: slot 1 posts between slot 0's two commands.
        Plays.Post(session, slot: 0, row: 0, amount: 1);
        Plays.Post(session, slot: 1, row: 1, amount: 3);
        Plays.Post(session, slot: 0, row: 0, amount: 2);
        Plays.Run(session, ticks: 1);
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(Plays.CommandsLoggedIn(into.ToArray()), Is.EqualTo(AppliedOrder));

            // The world applied them in that order too: row 0 holds slot 0's digits, 1 then 2.
            Assert.That(orders.Amount[0], Is.EqualTo(12));
        });
    }

    [Test]
    public void TryAdvance_WithACommandLog_RecordsACommandTheWorldsOwnChecksRejected()
    {
        using var host = new WorldHost();
        var orders = new OrdersModule();
        using var into = new MemoryStream();
        using var log = Plays.LogWriter(into);
        var session = Plays.Loopback(host.Build(orders), Slots, commandLog: log);

        // A row the ledger does not have: the action rejects it, and the run goes on.
        Plays.Post(session, slot: 0, row: OrdersModule.Rows, amount: 1);
        Plays.Run(session, ticks: 1);
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(log.RecordedCommandCount, Is.EqualTo(1));
            Assert.That(Plays.CommandsLoggedIn(into.ToArray()), Is.EqualTo(OneRejectedCommand));

            // Nothing was posted: the command was recorded but changed nothing.
            Assert.That(orders.Amount, Has.All.Zero);
        });
    }

    [Test]
    public void TryAdvance_OfTicksWithNoCommands_RecordsNoRecordsAtAll()
    {
        using var host = new WorldHost();
        using var into = new MemoryStream();
        using var log = Plays.LogWriter(into);
        var session = Plays.Loopback(host.Build(new OrdersModule()), Slots, commandLog: log);

        Plays.Run(session, ticks: 10);
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(log.RecordedCommandCount, Is.Zero);
            Assert.That(Plays.CommandsLoggedIn(into.ToArray()), Is.Empty);
            Assert.That(session.Tick, Is.EqualTo(10));
        });
    }

    [Test]
    public void TryAdvance_WithACommandLog_LeavesTheSameHashTrailAsARunWithNoLog()
    {
        using var loggedHost = new WorldHost();
        using var unloggedHost = new WorldHost();
        using var into = new MemoryStream();
        using var log = Plays.LogWriter(into);
        var logged = loggedHost.Build(new OrdersModule());
        var unlogged = unloggedHost.Build(new OrdersModule());

        Plays.PostAndRun(Plays.Loopback(logged, Slots, commandLog: log), ticks: 5);
        Plays.PostAndRun(Plays.Loopback(unlogged, Slots), ticks: 5);

        Assert.That(Plays.TrailOf(logged), Is.EqualTo(Plays.TrailOf(unlogged)));
    }

    [Test]
    public void TryAdvance_WithAReloadTheHostStagedAndSubmitted_RecordsItAsTheTicksOwnCommand()
    {
        using var host = new WorldHost();
        var orders = new OrdersModule();
        var world = host.Build(orders);
        using var into = new MemoryStream();
        using var log = Plays.LogWriter(into, alsoCarrying: [ReloadType]);
        var session = Plays.Loopback(world, Slots, commandLog: log);

        // What a host does when a candidate is ready: stage it, then submit the command the staging gives it
        // for the tick about to run. The session records whatever that tick applies, this included.
        var staged = world.StageReload(DefDatabase.None(), Plays.FingerprintOf(orders));
        world.Submit(ReloadType, playerSlot: 0, targetTick: world.Tick, sequence: 0, staged, ContentReload.Write);
        Plays.Run(session, ticks: 1);
        log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(Plays.CommandsLoggedIn(into.ToArray()), Is.EqualTo(new[] { TheRecordOf(staged) }));
            Assert.That(world.Reloads, Is.EqualTo(1));
            Assert.That(
                world.LastReload!.Value.Fingerprint, Is.EqualTo(Plays.FingerprintOf(orders).Value));
        });
    }

    [Test]
    public void Build_WithALogThatCarriesLessPayloadThanTheSession_IsRefusedNamingBothLimits()
    {
        using var host = new WorldHost();
        using var into = new MemoryStream();
        using var log = Plays.LogWriter(into, payloadByteLimit: 8);
        var network = Plays.Network();
        var builder = Plays.Builder(host.Build(new OrdersModule()), network.PeerAt(0), commandLog: log);

        var refusal = Assert.Throws<ArgumentOutOfRangeException>(() => _ = builder.Build());

        Assert.That(refusal.Message, Does.Contain("8 payload bytes").And.Contain("1024"));
    }

    // The one line the log holds for a reload: the tick that applied it, the slot and sequence it was
    // submitted with, the engine's reload command type, and the staging it names as its payload.
    private static string TheRecordOf(in ContentReload reload)
    {
        var payload = new ByteWriter(ContentReload.ByteCount);
        ContentReload.Write(payload, in reload);
        return $"tick 0 slot 0 sequence 0 {ReloadType} payload {Convert.ToHexString(payload.Written)}";
    }
}
