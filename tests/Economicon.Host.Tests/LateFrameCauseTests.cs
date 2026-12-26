// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Host.Tests;

/// <summary>
/// The whole table a frame's cause is read off: one judgement over one frame's numbers, with no clock and no
/// quiet PC anywhere in it, so the same numbers give the same cause on every machine
/// (work/even-frames/goal.md, <i>A late frame says why</i>).
/// </summary>
[TestFixture]
public sealed class LateFrameCauseTests
{
    // The budget every case below is judged against, so each case's numbers read as plain milliseconds
    // either side of it.
    private const int BudgetMilliseconds = 10;

    [TestCase(8, 0, 0, 0, 8, LateFrameCause.NotLate, Description = "well inside the budget")]
    [TestCase(10, 0, 0, 0, 10, LateFrameCause.NotLate, Description = "exactly the budget is not over it")]
    [TestCase(20, 0, 0, 0, 19, LateFrameCause.TheEnginesOwnWork, Description = "the thread ran the whole frame")]
    [TestCase(20, 0, 0, 0, 11, LateFrameCause.TheEnginesOwnWork, Description = "its own work alone is over")]
    [TestCase(
        25, 5, 0, 2, 12, LateFrameCause.TheEnginesOwnWork,
        Description = "over even with both the wait and the pause out")]
    [TestCase(20, 0, 12, 0, 8, LateFrameCause.WaitingForTheScreen, Description = "the window held the image back")]
    [TestCase(20, 12, 0, 0, 8, LateFrameCause.WaitingForTheScreen, Description = "the GPU had not finished a frame")]
    [TestCase(20, 6, 6, 0, 8, LateFrameCause.WaitingForTheScreen, Description = "the two waits together")]
    [TestCase(
        20, 12, 0, 0, null, LateFrameCause.WaitingForTheScreen,
        Description = "the waits explain it with no processor time to read")]
    [TestCase(20, 0, 0, 12, 8, LateFrameCause.ACollectionByTheRuntime, Description = "a collection took it over")]
    [TestCase(
        20, 5, 0, 6, 9, LateFrameCause.ACollectionByTheRuntime,
        Description = "a wait and then a collection, which is what is left")]
    [TestCase(
        20, 0, 0, 12, null, LateFrameCause.ACollectionByTheRuntime,
        Description = "the pause explains it with no processor time to read")]
    [TestCase(
        20, 0, 0, 0, 2, LateFrameCause.NoProcessorForTheThread,
        Description = "the thread ran for a tenth of the frame")]
    [TestCase(
        20, 0, 0, 0, 10, LateFrameCause.NoProcessorForTheThread,
        Description = "the work it did fits the budget exactly")]
    [TestCase(
        25, 5, 0, 2, 3, LateFrameCause.NoProcessorForTheThread,
        Description = "a wait, a pause, and the rest off the processor")]
    [TestCase(
        20, 0, 0, 0, null, LateFrameCause.NotExplained,
        Description = "nothing outside the engine, and no processor time to tell the two apart")]
    [TestCase(
        20, 5, 0, 2, null, LateFrameCause.NotExplained,
        Description = "a wait and a pause that do not account for it, and no processor time")]
    public void WhyItWasLate_OverTheWholeTableOfCauses_NamesExactlyOne(
        int frameMilliseconds,
        int waitedForTheGpuMilliseconds,
        int waitedForTheDisplayMilliseconds,
        int collectionPauseMilliseconds,
        int? processorMilliseconds,
        LateFrameCause cause)
    {
        var numbers = new FrameNumbers(
            TimeSpan.FromMilliseconds(frameMilliseconds),
            TimeSpan.FromMilliseconds(waitedForTheGpuMilliseconds),
            TimeSpan.FromMilliseconds(waitedForTheDisplayMilliseconds),
            TimeSpan.FromMilliseconds(collectionPauseMilliseconds),
            processorMilliseconds is { } given ? TimeSpan.FromMilliseconds(given) : null);

        Assert.That(
            numbers.WhyItWasLate(TimeSpan.FromMilliseconds(BudgetMilliseconds)), Is.EqualTo(cause));
    }

    [Test]
    public void WhyItWasLate_WithAProcessorTimeReadHigherThanTheFramesOwnWork_StillBlamesTheEngine()
    {
        // The processor time is the cycles of the frame over a rate measured to about two per cent
        // (progress.md, the T2 decision record), so a frame that ran on the processor throughout can read
        // back as a shade longer than the frame itself. That must not fall out of the table.
        var numbers = new FrameNumbers(
            TimeSpan.FromMilliseconds(20),
            TimeSpan.Zero,
            TimeSpan.Zero,
            TimeSpan.Zero,
            TimeSpan.FromMilliseconds(20.4));

        Assert.That(
            numbers.WhyItWasLate(TimeSpan.FromMilliseconds(BudgetMilliseconds)),
            Is.EqualTo(LateFrameCause.TheEnginesOwnWork));
    }
}
