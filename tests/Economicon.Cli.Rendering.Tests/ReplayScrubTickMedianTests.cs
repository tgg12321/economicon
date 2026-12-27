// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Rendering.Tests;

/// <summary>
/// The one limit of the <c>replay-scrub</c> scene that is wall clock against wall clock: the playback's tick
/// median against the median of the run that recorded it. The scene measures both over a real playback, so a
/// test that ran one would be judging what else this PC was doing (goal.md, <c>Done when</c>, "The scenes
/// measure what they say"); the comparison itself is handed its two medians here instead, which is what makes
/// it a fact about the rule and not about the machine.
/// </summary>
public class ReplayScrubTickMedianTests
{
    // The median of the run that recorded the replay, in nanoseconds: a round number the tenth divides, so
    // the cases below sit exactly on the limit and a nanosecond over it.
    private const long RecordedMedian = 1_000_000;

    private const long TheLimit = RecordedMedian * ReplayScrubLoad.ATenthOverTheRecordedRun / 100;

    /// <summary>
    /// A playback whose tick median is inside the tenth the goal allows, and one exactly at it, are not the
    /// scene's fault: the limit is the recorded run's median plus a tenth, and the tenth is allowed.
    /// </summary>
    [TestCase(RecordedMedian)]
    [TestCase(TheLimit - 1)]
    [TestCase(TheLimit)]
    public void TickMedianFault_AtOrUnderTheTenthTheGoalAllows_IsNone(long playbackMedian)
    {
        Assert.That(ReplayScrubLoad.TickMedianFault(playbackMedian, RecordedMedian), Is.Null);
    }

    /// <summary>
    /// A nanosecond over the tenth is a fault, and it says both medians and the limit, so a reader of the
    /// report knows by how much the playback missed.
    /// </summary>
    [Test]
    public void TickMedianFault_OneNanosecondOverTheTenth_SaysBothMediansAndTheLimit()
    {
        var fault = ReplayScrubLoad.TickMedianFault(TheLimit + 1, RecordedMedian);

        Assert.That(
            fault,
            Is.EqualTo(
                $"the playback's tick median of {TheLimit + 1} ns is over its limit of "
                + $"{ReplayScrubLoad.ATenthOverTheRecordedRun} % of the recorded run's median of "
                + $"{RecordedMedian} ns"));
    }

    /// <summary>
    /// A recorded run that timed no tick leaves nothing to judge the playback against, which is a fault of
    /// the pass rather than a pass inside its limit: the number the scene reports would otherwise be read as
    /// a verdict nothing stood behind.
    /// </summary>
    [Test]
    public void TickMedianFault_WhereTheRecordedRunTimedNoTick_SaysNothingJudgesThePlayback()
    {
        Assert.That(
            ReplayScrubLoad.TickMedianFault(RecordedMedian, 0),
            Is.EqualTo(
                "the run that recorded the replay timed no tick, so nothing says whether the playback's "
                + "median is within its tenth"));
    }
}
