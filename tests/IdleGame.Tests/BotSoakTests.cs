// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// A hundred thousand ticks of each bot on four seeds, with the game's rules checked every tick: nothing the
/// bots do over a run that long may take a count below nought, run a sum off the end of what a whole number
/// holds, or leave a unit or a coin the game cannot say where it came from. The greedy bot has to get far
/// enough to start the run over, and what its figures reached is held against the headroom the game's curves
/// were drawn to leave.
/// </summary>
[TestFixture]
[Category("Slow")]
internal sealed class BotSoakTests
{
    private const int Ticks = 100_000;

    /// <summary>
    /// The most coins a run could earn over these ticks if it were fully built from the first one: every kind
    /// at its cap makes 3,960 units a tick, which is 1,120,000 coins a tick at resting prices (progress.md,
    /// T1). A figure the game reaches above this says a curve climbs faster than those numbers promised.
    /// </summary>
    private const long Promised = 1_120_000L * Ticks;

    /// <summary>Room for every workshop the caps allow, standing at once.</summary>
    private const int LiveEntityIds = 1_024;

    private static readonly NamespacedId NewVenture = new("idle:new-venture");

    [TestCase(1UL)]
    [TestCase(777UL)]
    [TestCase(20_261_222UL)]
    [TestCase(ulong.MaxValue)]
    public void GreedyBot_PlayingAHundredThousandTicks_StartsOverAndKeepsItsBooks(ulong seed)
    {
        using var game = new IdleWorld(IdleWorld.Content(), seed, mostLiveEntityIds: LiveEntityIds);
        var bot = new GreedyBot(game.World, game.Defs);
        var peaks = new Peaks(game);

        game.Advance(Ticks, () =>
        {
            peaks.Watch();
            bot.Play();
        });
        peaks.Watch();

        TestContext.Out.WriteLine(
            FormattableString.Invariant(
                $"seed {seed}: {game.TimesRestarted(NewVenture)} restarts, {peaks.Coins} coins at most, {peaks.Stock} units of a good at most, {game.Refusals} commands refused"));
        Assert.Multiple(() =>
        {
            Assert.That(game.TimesRestarted(NewVenture), Is.Positive, "the greedy bot never started over");
            Assert.That(peaks.Coins, Is.InRange(1, Promised), "the coins it held passed what the curves promised");
            Assert.That(peaks.Stock, Is.InRange(1, Promised), "the stock it held passed what the curves promised");
        });
        Books.AssertTheRunAddsUp(game);
    }

    [TestCase(1UL)]
    [TestCase(777UL)]
    [TestCase(20_261_222UL)]
    [TestCase(ulong.MaxValue)]
    public void RandomBot_PlayingAHundredThousandTicks_KeepsItsBooks(ulong seed)
    {
        using var game = new IdleWorld(IdleWorld.Content(), seed, mostLiveEntityIds: LiveEntityIds);
        var bot = new RandomBot(game.World, game.Defs);
        var peaks = new Peaks(game);

        game.Advance(Ticks, () =>
        {
            peaks.Watch();
            bot.Play();
        });
        peaks.Watch();

        TestContext.Out.WriteLine(
            FormattableString.Invariant(
                $"seed {seed}: {peaks.Coins} coins at most, {peaks.Stock} units of a good at most, {game.Refusals} commands refused"));
        Assert.Multiple(() =>
        {
            Assert.That(game.Refusals, Is.Positive, "the random bot was refused nothing");
            Assert.That(peaks.Coins, Is.InRange(0, Promised), "the coins it held passed what the curves promised");
            Assert.That(peaks.Stock, Is.InRange(0, Promised), "the stock it held passed what the curves promised");
        });
        Books.AssertTheRunAddsUp(game);
    }
}
