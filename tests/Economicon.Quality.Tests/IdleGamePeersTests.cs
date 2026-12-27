// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;
using Economicon.Testing;
using IdleGame;
using NUnit.Framework;
using TheWorldsCommand = Economicon.Sim.Command;

namespace Economicon.Quality.Tests;

/// <summary>
/// The idle game played on four peers at once, each with its own load of the game's pack and its own bot
/// sending the commands of the slot it holds. The run has to end on one state on all four, the group has to
/// say how many checkpoints it compared to find that, and a drift planted in one peer's store has to be
/// caught and named, so the agreement is a result and not a check that cannot fail
/// (work/m7-acceptance/goal.md, "Several players' machines agree").
/// </summary>
// The allocation case counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class IdleGamePeersTests
{
    /// <summary>The game's own pack, which each of the four peers opens for itself.</summary>
    private static string TheGamesPack => Path.Combine(Worktree.Root, "samples", "IdleGame", "pack");

    /// <summary>How many ticks the peers play, which the run of them with both mods plays too.</summary>
    private const int Ticks = IdleGamePeers.TicksOfARun;

    /// <summary>
    /// The peer a drift is planted in, and the tick it is planted at. Ore is the good the drift switches the
    /// auto-sell of, and no workshop has dug any by then (its recipe takes four ticks), so the switch is the
    /// whole of the difference and no sale follows it.
    /// </summary>
    private const int DriftingPeer = 2;
    private const int DriftsAt = 2;

    private static readonly NamespacedId Ore = new("idle:ore");

    /// <summary>The store the drift lands in, which is the one the group has to name.</summary>
    private static readonly NamespacedId TheOrdersStore = IdleModule.AutoSell;

    // A tick of four peers is four worlds advanced and four sets of store hashes compared. The warm-up is
    // long because the bots decide a tick's commands from spans of several stores: at fifty ticks the
    // measurement still reads a few hundred bytes of the runtime recompiling that code, and at a thousand
    // it reads none (measured, progress.md T3).
    private const int WarmUpTicks = 1_000;
    private const int MeasuredTicks = 500;

    /// <summary>Room for the planted order's payload, which the byte format writes in five bytes.</summary>
    private const int PlantedPayloadBytes = 16;

    // The bug this catches: anything in the game that a lockstep peer reaches differently from the machine it
    // was written on - a command one peer applies and another does not, state a system keeps outside its
    // stores, a draw keyed by something other than the seed and the tick.
    [Test]
    public void FourPeersWithBots_PlayingTheGameTogether_EndOnOneStateWithNoMismatch()
    {
        using var peers = new IdleGamePeers([TheGamesPack]);

        peers.Play(Ticks);

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"four peers, {Ticks} ticks: hash {peers.HashOf(0):x16} over {peers.Group.CheckpointsCompared} checkpoints compared, {peers.EarnedBy(0)} coins earned, {peers.RefusalsOf(0)} commands refused"));
        Assert.Multiple(() =>
        {
            Assert.That(peers.Group.Mismatches, Is.Empty);
            Assert.That(peers.Group.CheckpointsCompared, Is.EqualTo(Ticks));
            Assert.That(peers.HashOf(1), Is.EqualTo(peers.HashOf(0)));
            Assert.That(peers.HashOf(2), Is.EqualTo(peers.HashOf(0)));
            Assert.That(peers.HashOf(3), Is.EqualTo(peers.HashOf(0)));

            // The bots' commands really went round the group: every peer judged every one of them, whichever
            // peer it came from, and the run earned what they played for.
            Assert.That(peers.RefusalsOf(0), Is.Positive, "no peer was asked for anything it had to refuse");
            Assert.That(peers.RefusalsOf(1), Is.EqualTo(peers.RefusalsOf(0)));
            Assert.That(peers.RefusalsOf(2), Is.EqualTo(peers.RefusalsOf(0)));
            Assert.That(peers.RefusalsOf(3), Is.EqualTo(peers.RefusalsOf(0)));
            Assert.That(peers.EarnedBy(0), Is.Positive, "the bots never sold anything");
        });
    }

    // The bug this catches: a group that compares nothing and reports agreement - the checkpoint walk reading
    // one peer's trail as every peer's, or a hash of too little of the world to differ.
    [Test]
    public void ACommandThatReachedOnePeerOnly_IsCaughtAtItsTick_AndNamesThePeerAndTheStore()
    {
        using var peers = new IdleGamePeers([TheGamesPack]);
        peers.Play(DriftsAt);

        PlantAnOrderIn(peers, DriftingPeer);
        peers.Play(Ticks - DriftsAt);

        var mismatch = peers.Group.Mismatches[0];
        Assert.Multiple(() =>
        {
            Assert.That(peers.Group.Mismatches, Has.Count.EqualTo(1), "a peer that agrees was named");
            Assert.That(mismatch.Tick, Is.EqualTo(DriftsAt));
            Assert.That(mismatch.Peer, Is.EqualTo(DriftingPeer));
            Assert.That(mismatch.Store, Is.EqualTo(TheOrdersStore));
            Assert.That(mismatch.Found, Is.Not.EqualTo(mismatch.Expected));

            // The three the drift left alone still hold one state, which is what makes naming any of them wrong.
            Assert.That(peers.HashOf(1), Is.EqualTo(peers.HashOf(0)));
            Assert.That(peers.HashOf(3), Is.EqualTo(peers.HashOf(0)));
            Assert.That(peers.HashOf(DriftingPeer), Is.Not.EqualTo(peers.HashOf(0)));
        });
    }

    // The bug this catches: a garbage collection in the tick of a game played over a network - a payload
    // buffer grown per command, a span copied on its way to the session, a bot that allocates to decide.
    [Test]
    public void AWarmedTickOfFourPeersWithBots_AllocatesNothing()
    {
        using var peers = new IdleGamePeers([TheGamesPack]);
        var ticksRun = 0;

        var bytes = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => ticksRun += peers.PlayOneTick() ? 1 : 0);

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);

            // Every tick of the measured run was a tick of four peers compared at a checkpoint, which is the
            // path the bytes are counted of.
            Assert.That(ticksRun, Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(peers.Group.CheckpointsCompared, Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(peers.Group.Mismatches, Is.Empty);
        });
    }

    /// <summary>
    /// Sends one peer's world a standing order no other peer was told about, as a command of the player's own
    /// that reached one machine and not the rest. It switches ore's auto-sell to whatever that peer does not
    /// have it at, so the order changes state whatever the bots have done with it, and a sequence number no
    /// turn can carry keeps it out of the way of the slot's own commands.
    /// </summary>
    private static void PlantAnOrderIn(IdleGamePeers peers, int peer)
    {
        var world = peers.WorldOf(peer);
        var ore = peers.RowOfGood(Ore);
        var orders = (TableStore)world.GetStore(TheOrdersStore);
        var stock = (TableStore)world.GetStore(IdleModule.Stock);
        Assert.That(
            stock.Read<long>(IdleModule.StockCount)[ore],
            Is.Zero,
            "the drift would sell the stock it switches the selling of, and name the stock store instead");

        var payload = new ByteWriter(PlantedPayloadBytes);
        StandingOrder.Write(
            payload,
            new StandingOrder(ore, On: orders.Read<long>(IdleModule.SellingEachTick)[ore] == 0));
        world.Submit(new TheWorldsCommand(
            IdleModule.SwitchAutoSell,
            playerSlot: 0,
            world.Tick,
            sequence: long.MaxValue,
            payload.Written));
    }
}
