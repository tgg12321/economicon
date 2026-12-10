// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The thread count <c>econ</c> hands a job scheduler when nobody says otherwise: the logical processors the
/// process may use less one, and never fewer than one (design section 4.5).
/// </summary>
public class JobThreadsTests
{
    // One core still gets the thread that makes the call; from two cores up one is left to everything else.
    [TestCase(1, 1)]
    [TestCase(2, 1)]
    [TestCase(3, 2)]
    [TestCase(16, 15)]
    [TestCase(32, 31)]
    public void DefaultFor_AMachinesLogicalProcessors_IsOneFewerAndAtLeastOne(int logicalProcessors, int threads)
    {
        Assert.That(JobThreads.DefaultFor(logicalProcessors), Is.EqualTo(threads));
    }

    [Test]
    public void Default_OnThisMachine_IsTheDefaultForTheProcessorsThisProcessMayUse()
    {
        Assert.That(JobThreads.Default, Is.EqualTo(JobThreads.DefaultFor(Environment.ProcessorCount)));
    }
}
