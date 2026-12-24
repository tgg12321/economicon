// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Testing;
using NUnit.Framework;

namespace Economicon.Reports.Tests;

/// <summary>
/// What a run says as it ends costs nothing on the heap. A process that stopped because there was no memory
/// left is the one that most needs to say what brought it down and that there is no report, so neither line
/// may need a string of its own to say it (goal.md).
/// </summary>
// Allocation.Measure counts the bytes of one thread, so nothing else may run beside this fixture.
[NonParallelizable]
public class CrashEndingAllocationTests
{
    private const int WarmUpRuns = 10;
    private const int MeasuredRuns = 1_000;

    /// <summary>
    /// An error of there being no memory left. The runtime's own is reserved to the runtime, so this is the
    /// kind .NET gives code that has to raise one, and it is an <see cref="OutOfMemoryException"/> too.
    /// </summary>
    private static readonly InsufficientMemoryException NoMemoryLeft =
        new("Insufficient memory to continue the execution of the program.");

    /// <summary>What stopped the report: on a disk with nothing left on it, a write that will not fit.</summary>
    private static readonly IOException NoRoomForTheReport = new("There is not enough space on the disk.");

    [Test]
    public void SayingWhatARunStoppedOnAndThatThereIsNoReport_AllocatesNothing()
    {
        var allocated = Allocation.Measure(WarmUpRuns, MeasuredRuns, _ => SayTheRunEnded());

        Assert.That(allocated, Is.Zero);
    }

    // Written to nowhere at all, so that what is measured is the engine's own path to the words and not the
    // console's encoding of them.
    private static void SayTheRunEnded()
    {
        CrashGuard.SayTheRunStoppedOn(TextWriter.Null, NoMemoryLeft);
        CrashGuard.SayThereIsNoReportBecause(TextWriter.Null, NoRoomForTheReport);
    }
}
