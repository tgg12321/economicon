// SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel;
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
    /// The one way this can fail is Windows refusing, and a verb has to be able to report that: every other
    /// way starting a child fails is an engine error with a message, not a Win32Exception out of the top of
    /// econ (<see cref="ChildProcess"/>, work/bench-ab/progress.md, T5).
    /// </summary>
    [Test]
    public void WhatWindowsRefused_AnErrorWindowsAnswered_IsAnEngineErrorSayingWhatCouldNotBeDone()
    {
        var refused = ChildrenEndWithThisProcess.WhatWindowsRefused("make the job", AccessIsDenied);

        Assert.That(refused, Is.InstanceOf<InvalidOperationException>());
        Assert.That(
            refused.Message,
            Does.Contain("econ could not make the job").And.Contain("Nothing was measured"));

        // The code itself, for a refusal nobody has seen before: the message Windows gives is the one a
        // reader looks up, and the error is kept inside the engine error rather than thrown as one.
        Assert.That(refused.InnerException, Is.InstanceOf<Win32Exception>());
        Assert.That(((Win32Exception)refused.InnerException!).NativeErrorCode, Is.EqualTo(AccessIsDenied));
    }

    /// <summary>What Windows answers when a process may not be put in a job (ERROR_ACCESS_DENIED).</summary>
    private const int AccessIsDenied = 5;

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
