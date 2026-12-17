// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Persistence;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Session.Tests;

/// <summary>
/// What a session does once a tick of its world has failed: it refuses to advance before it has taken the
/// turn off the transport or recorded a command, so the turn is still waiting and a restored session plays
/// it (work/m2-faulted-world/goal.md, "What a faulted world refuses").
/// </summary>
public class FaultedWorldSessionTests
{
    // The tick the system throws on: the world's first, so the turn held back is the turn for it.
    private const long FailingTick = 0;

    private const long PostedAmount = 1;

    /// <summary>
    /// The bug this catches: a session polling a faulted world, which takes the turn for the tick off the
    /// transport, records its commands and then throws out of <see cref="World.Advance"/>, so the turn is
    /// spent on a tick that never ran and the restored session plays the tick without it.
    /// </summary>
    [Test]
    public void TryAdvance_OfAFaultedWorld_IsRefusedWithTheFaultAndLeavesTheTurnWaiting()
    {
        using var play = new FaultedPlay();
        var fault = play.World.Fault;
        var before = TheStateOf(play.World);

        var refused = Assert.Throws<WorldFaultedException>(() => play.Session.TryAdvance());

        Assert.Multiple(() =>
        {
            Assert.That(refused!.RefusedCall, Is.EqualTo(nameof(PlaySession.TryAdvance)));
            Assert.That(refused.Fault, Is.SameAs(fault));
            Assert.That(refused.Message, Does.Contain($"'{FaultingModule.FailingSystem}'")
                .And.Contain(FaultingModule.Thrown));

            // The world is where the failed tick left it, and the first fault is still its own.
            Assert.That(play.World.Fault, Is.SameAs(fault));
            Assert.That(TheStateOf(play.World), Is.EqualTo(before));

            // Nothing of the turn was spent: the turn is still on the transport, unread, no command was
            // recorded and the session still waits on the tick.
            Assert.That(Plays.TurnsSentTo(play.Held), Is.EqualTo(TheTurnOfTheFailingTick));
            Assert.That(play.Log.RecordedCommandCount, Is.Zero);
            Assert.That(play.Session.WaitingOnTurnForTick, Is.EqualTo(FailingTick));
        });
    }

    /// <summary>
    /// The bug this catches: the turn a refused poll was holding being gone by the time the world is back,
    /// so the restored session runs the tick with no commands and every peer's world parts from it.
    /// </summary>
    [Test]
    public void TryAdvance_AfterARestoreOfAFaultedWorld_PlaysTheTurnTheRefusalKept()
    {
        using var play = new FaultedPlay();
        Assert.Throws<WorldFaultedException>(() => play.Session.TryAdvance());

        play.Restore();
        var ran = play.Session.TryAdvance();
        play.Log.Flush();

        Assert.Multiple(() =>
        {
            Assert.That(ran, Is.True);
            Assert.That(play.World.Fault, Is.Null);
            Assert.That(play.Session.Tick, Is.EqualTo(FailingTick + 1));

            // The command of the held turn reached the world and the log, which is the turn being played.
            Assert.That(play.Orders.Amount[0], Is.EqualTo(PostedAmount));
            Assert.That(
                Plays.CommandsLoggedIn(play.Logged.ToArray()),
                Is.EqualTo(new[] { TheCommandOfTheTurn }));
        });
    }

    // The one turn the ordering peer gathered and sent for the failing tick, as it still stands on the
    // transport: one command, the posted order, in the bytes the peer put on the wire.
    private static string[] TheTurnOfTheFailingTick =>
    [
        string.Create(
            CultureInfo.InvariantCulture,
            $"turn for tick {FailingTick} with 1 commands in 49 bytes"),
    ];

    private static string TheCommandOfTheTurn => string.Create(
        CultureInfo.InvariantCulture,
        $"tick {FailingTick} slot 0 sequence 0 {Plays.PostType} payload "
        + $"{Convert.ToHexString(Plays.PayloadOf(new Order(Row: 0, Amount: PostedAmount)))}");

    // Everything the refusal must leave as it was: the tick, the stores as they stand and as the trail holds
    // them, and the world's own command queue. The world faulted on its first tick, so it has closed no hash
    // tick and FinalStateHash would throw; the trail covers what it does hold.
    private static string TheStateOf(World world) => string.Create(
        CultureInfo.InvariantCulture,
        $"tick {world.Tick} stores {world.StateHashNow():X16} "
        + $"trail [{string.Join(" | ", Plays.TrailOf(world))}] queued {world.QueuedCommandCount}");

    // A session whose world faulted on its first tick while the turn for that tick was still in the
    // transport: the world is advanced by hand so that the session's own poll is the call under test.
    private sealed class FaultedPlay : IDisposable
    {
        private readonly WorldHost _host = new();
        private readonly HeldTransport _held;
        private readonly WorldSnapshot _before;

        internal FaultedPlay()
        {
            Orders = new OrdersModule();
            World = _host.Build(Orders, new FaultingModule(FailingTick));
            Logged = new MemoryStream();
            Log = Plays.LogWriter(Logged);
            _held = new HeldTransport(Plays.Network().PeerAt(0));
            Session = Plays.Builder(World, _held, commandLog: Log).Build();
            _before = WorldSnapshot.Of(World);

            // The turn for the failing tick is gathered and sent, then held back, so it is waiting on the
            // transport while the world breaks under it.
            Plays.Post(Session, slot: 0, row: 0, amount: PostedAmount);
            _held.HoldsTheTurn = true;
            Assert.That(Session.TryAdvance(), Is.False);
            _held.HoldsTheTurn = false;

            Assert.Throws<InvalidOperationException>(World.Advance);
            Assert.That(World.Fault, Is.Not.Null);
        }

        internal OrdersModule Orders { get; }

        internal HeldTransport Held => _held;

        internal World World { get; }

        internal PlaySession Session { get; }

        internal CommandLogWriter Log { get; }

        internal MemoryStream Logged { get; }

        internal void Restore() => _before.RestoreInto(World);

        public void Dispose()
        {
            Log.Dispose();
            Logged.Dispose();
            _host.Dispose();
        }
    }
}
