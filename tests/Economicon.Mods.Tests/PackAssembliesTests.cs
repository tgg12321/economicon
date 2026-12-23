// SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using Economicon.Content;
using Economicon.Content.Tests;
using NUnit.Framework;
using static Economicon.Mods.Tests.StandInPacks;

namespace Economicon.Mods.Tests;

/// <summary>
/// One pack's code context under the load it really sees. A pack's module registers systems that run on the
/// job scheduler's worker threads, and a system may be the first thing to touch one of the pack's private
/// libraries, so two of a pack's files can be asked for from two threads at the same moment.
/// </summary>
[TestFixture]
public sealed class PackAssembliesTests
{
    private const string ThePack = "testtwofiles";

    // Eight at once over a handful of rounds: more takers than the two the acceptance asks for, because a
    // record of what was taken that is not guarded loses or duplicates an entry only when the takers land
    // inside the same instant.
    private const int Takers = 8;

    private const int Rounds = 8;

    /// <summary>
    /// The fault this catches: two threads first taking a pack's files at the same moment each load the
    /// bytes, which gives the run two of every type in that file - the fault this whole goal is about - or
    /// leaves the record of what was taken broken for every later load.
    /// </summary>
    [Test]
    public void Take_WithThreadsFirstTakingTwoOfThePacksFilesAtOnce_LoadsEachFileOnce()
    {
        using var folder = TestFolder.Create();
        CodePackAt(folder, ThePack, LateLibrary);
        LibraryInPackAt(folder, ThePack, "one");
        using var packs = PackSet.Open([folder.PathOf(ThePack)]);

        var seen = AssembliesTakenByThreadsAtOnce(packs.Opened[0], Rounds);

        Assert.That(seen, Is.EqualTo(Enumerable.Repeat(2, Rounds).ToArray()));
    }

    // How many different assemblies the takers of one round came back with, per round: two files, so two,
    // however many threads asked and in whatever order they got there. A fresh context each round, because a
    // context that has already taken a file never races over it again.
    private static int[] AssembliesTakenByThreadsAtOnce(ContentPack pack, int rounds)
    {
        var perRound = new int[rounds];
        for (var round = 0; round < rounds; round++)
        {
            var context = PackCodeSet.Of(pack, dynamicCodeSupported: true).ContextOf(pack.Pack)!;
            using var together = new Barrier(Takers);
            var taken = new Assembly?[Takers];
            var takers = new Task[Takers];
            for (var taker = 0; taker < Takers; taker++)
            {
                var mine = taker;
                var path = mine % 2 == 0 ? FileOf(LateLibrary) : $"code/{LibraryFile}";
                takers[mine] = Task.Run(() =>
                {
                    together.SignalAndWait();
                    taken[mine] = context.Take(path);
                });
            }

            Task.WaitAll(takers);
            perRound[round] = taken.Distinct().Count();
        }

        return perRound;
    }
}
