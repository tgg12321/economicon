// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Sim;
using Economicon.Testing;
using NUnit.Framework;

namespace IdleGame.Soak.Tests;

/// <summary>
/// What a tick of the soak allocates: nothing. A soak plays sixteen million ticks, so a byte a tick would be
/// sixteen megabytes of collector work the run's own figures would then be measured through
/// (.claude/rules/performance.md).
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class SoakAllocationTests
{
    /// <summary>
    /// How many ticks a measured run is warmed up over. Long, because the runtime recompiles the bots'
    /// decision code well past the fifty ticks the engine's own allocation tests warm up over: measured on
    /// the four-peer run, the same bots read bytes at 50 warm-up ticks and none at 2,000
    /// (work/m7-acceptance/progress.md, T3).
    /// </summary>
    private const int WarmUpTicks = 2_000;

    /// <summary>How many ticks the bytes are counted over.</summary>
    private const int MeasuredTicks = 500;

    [TestCase(SoakBots.Greedy)]
    [TestCase(SoakBots.Random)]
    public void AWarmedTickOfASoakedSeed_AllocatesNothing(string bot)
    {
        IModule[] modules = [new IdleModule()];
        using var game = new SoakedSeed(GameContent.Of(modules, []), modules, seed: 20_261_226);
        var play = game.Playing(bot);

        var bytes = Allocation.Measure(WarmUpTicks, MeasuredTicks, _ => game.PlayOneTick(play));

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);

            // Every measured tick was a tick the world really advanced and checked its rules on, which is the
            // path the bytes are counted of.
            Assert.That(game.TicksPlayed, Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(game.World.ChecksRun, Is.EqualTo(WarmUpTicks + MeasuredTicks));
            Assert.That(game.Broken, Is.Null);
        });
    }
}
