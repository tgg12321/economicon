// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Mercator.Quality.Tests;

/// <summary>
/// Only so many builds have a turn at once, whichever test program they belong to, and a turn given back goes to
/// the build that has waited longest. That a killed test program gives its turns back is in
/// <see cref="ProgramsLeftRunningTests"/>, which has a program to kill.
/// </summary>
public class BuildTurnsTests
{
    /// <summary>Many times the wait between two looks at the turns. A give-up wait, not a budget.</summary>
    private static readonly TimeSpan UntilATurnComes = TimeSpan.FromSeconds(20);

    private ScratchFolder _folder = null!;

    [SetUp]
    public void MakeAFolder() => _folder = ScratchFolder.Create();

    [TearDown]
    public void RemoveTheFolder() => _folder.Dispose();

    [Test]
    public async Task TakeAsync_WithEveryTurnHeldByAnotherProgram_WaitsUntilOneIsGivenBack()
    {
        // Two sets of turns over one folder, as two test programs have.
        var another = new BuildTurns(_folder.Root, atOnce: 2);
        using var held = await another.TakeAsync();
        var givenBack = await another.TakeAsync();

        // The first look is over by the time the call returns, so a turn it could have had is already here.
        var waiting = new BuildTurns(_folder.Root, atOnce: 2).TakeAsync();
        Assert.That(waiting.IsCompleted, Is.False, "a third build got one of two turns");

        givenBack.Dispose();
        using var taken = await waiting.WaitAsync(UntilATurnComes);
    }

    [Test]
    public async Task TakeAsync_WithTwoWaiting_GivesTheTurnToTheOneThatAskedFirst()
    {
        var turns = new BuildTurns(_folder.Root, atOnce: 1);
        var held = await turns.TakeAsync();
        var first = turns.TakeAsync();
        var second = turns.TakeAsync();

        held.Dispose();
        using (await first.WaitAsync(UntilATurnComes))
        {
            Assert.That(second.IsCompleted, Is.False, "the second had a turn while the first still held it");
        }

        using var last = await second.WaitAsync(UntilATurnComes);
    }
}
