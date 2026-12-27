// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace IdleGame.Tests;

/// <summary>
/// What catching a game up on the time it was away costs in memory: nothing a tick, as every other tick of
/// the simulation costs nothing. Its own fixture, alone, because memory the runtime shares between threads is
/// charged to whichever thread is calling.
/// </summary>
[TestFixture]
[NonParallelizable]
internal sealed class CatchUpAllocationTests
{
    [Test]
    public void RunOneSlice_OverANormalGame_AllocatesNothingPerTick()
    {
        using var game = new IdleWorld(
            IdleWorld.Content(IdleWorld.Pack("many")),
            mostLiveEntityIds: 1_024);

        // A slice of one tick, so the bytes the measurement reports are the bytes of one tick of the
        // catch-up: what the tick itself allocates and what the catch-up adds around it, which is the
        // progress it records in the game's own series after every tick (CatchUp).
        var catchUp = new CatchUp(game.World, ticksMissed: 128, ticksPerSlice: 1);

        var bytes = Allocation.Measure(warmUpRuns: 16, measuredRuns: 64, _ => catchUp.RunOneSlice());

        Assert.Multiple(() =>
        {
            Assert.That(bytes, Is.Zero);
            Assert.That(catchUp.Progress, Is.EqualTo(new CatchUpProgress(80, 128, 80)));
        });
    }
}
