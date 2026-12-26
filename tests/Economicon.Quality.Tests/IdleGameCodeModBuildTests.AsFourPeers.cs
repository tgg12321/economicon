// SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Economicon.Core;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Quality.Tests;

/// <summary>
/// The game and both its mods played on four peers at once, each peer loading all three packs for itself and
/// a bot of the game's own sending the commands of the slot it holds. The modded run has to end on one state
/// on all four peers, and on a state the unmodded run of the same length does not reach: a mod the peers
/// agree on only because the game's own state is all that is compared is a mod no lockstep game could carry
/// (work/m7-acceptance/goal.md, "Several players' machines agree"; "Moddability").
/// </summary>
public partial class IdleGameCodeModBuildTests
{
    // The bug this catches: a mod a shared game cannot carry - code whose result depends on the machine that
    // ran it, a draw not keyed by the world's seed, state a system keeps outside its stores - and a
    // comparison blind to what a mod adds, which would report a modded world and an unmodded one as one state.
    [Test]
    public void FourPeersWithBots_PlayingTheGameAndBothMods_EndOnOneStateOfTheirOwn()
    {
        using var modded = new IdleGamePeers([TheGamesPack, TheDataModsPack, TheBuiltPack()]);
        using var unmodded = new IdleGamePeers([TheGamesPack]);

        modded.Play(IdleGamePeers.TicksOfARun);
        unmodded.Play(IdleGamePeers.TicksOfARun);

        TestContext.Out.WriteLine(string.Create(
            CultureInfo.InvariantCulture,
            $"four peers, {IdleGamePeers.TicksOfARun} ticks: both mods end on {modded.HashOf(0):x16}, the game alone on {unmodded.HashOf(0):x16}"));
        Assert.Multiple(() =>
        {
            Assert.That(modded.Group.Mismatches, Is.Empty);
            Assert.That(modded.Group.CheckpointsCompared, Is.EqualTo(IdleGamePeers.TicksOfARun));
            Assert.That(modded.HashOf(1), Is.EqualTo(modded.HashOf(0)));
            Assert.That(modded.HashOf(2), Is.EqualTo(modded.HashOf(0)));
            Assert.That(modded.HashOf(3), Is.EqualTo(modded.HashOf(0)));

            // The mods' commands went round the group too, and the run they played is not the game's own.
            Assert.That(modded.RefusalsOf(3), Is.EqualTo(modded.RefusalsOf(0)));
            Assert.That(modded.HashOf(0), Is.Not.EqualTo(unmodded.HashOf(0)));
            Assert.That(unmodded.Group.Mismatches, Is.Empty);

            // The C# mod's own system ticked on the last peer as well as the first, so the state the four
            // agreed on is a state its code wrote and not the game's own with a different load beside it.
            Assert.That(TheScrapSalvagedBy(modded, peer: 0), Is.EqualTo(IdleGamePeers.TicksOfARun * ScrapEachTick));
            Assert.That(TheScrapSalvagedBy(modded, peer: 3), Is.EqualTo(IdleGamePeers.TicksOfARun * ScrapEachTick));
        });
    }

    /// <summary>Every unit the C# mod has ever salvaged on <paramref name="peer"/>, in the heap and out of it.</summary>
    private static long TheScrapSalvagedBy(IdleGamePeers peers, int peer)
    {
        var heap = (TableStore)peers.WorldOf(peer).GetStore(new NamespacedId(Heap));
        return heap.Read<long>(ScrapInTheHeapColumn)[0] + heap.Read<long>(ScrapTakenOutColumn)[0];
    }
}
