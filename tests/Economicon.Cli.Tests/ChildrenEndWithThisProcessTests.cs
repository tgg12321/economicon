// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// Whether econ can tie the processes it starts to its own life, which on Windows it does with a job object
/// and nowhere else can (goal.md, <c>Done when</c>, item 3). That a child really goes when the parent is
/// stopped is read off real processes in <c>ChildrenEndWithTheParentTests</c>.
/// </summary>
// The arrangement is of this whole process and is made once, so no other fixture may be measuring beside it.
[NonParallelizable]
internal sealed class ChildrenEndWithThisProcessTests
{
    /// <summary>
    /// Said rather than guessed, because what econ does when a run is stopped differs by it: on Windows every
    /// child goes with the parent, and elsewhere a child finishes the pass it was measuring.
    /// </summary>
    [Test]
    public void Arranged_OnThisMachine_HoldsOnWindowsAndNowhereElse()
    {
        Assert.That(ChildrenEndWithThisProcess.Arranged(), Is.EqualTo(OperatingSystem.IsWindows()));
    }

    /// <summary>
    /// Called before every child econ starts (<see cref="ChildProcess"/>), so a suite of forty scenarios
    /// calls it forty times: the arrangement is made once and the calls after it say the same thing.
    /// </summary>
    [Test]
    public void Arranged_AskedAgain_SaysTheSameAndMakesNoSecondArrangement()
    {
        var first = ChildrenEndWithThisProcess.Arranged();

        Assert.That(ChildrenEndWithThisProcess.Arranged(), Is.EqualTo(first));
        Assert.That(ChildrenEndWithThisProcess.Arranged(), Is.EqualTo(first));
    }
}
