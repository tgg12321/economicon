// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// What a nightly pass makes of every interface row of the acceptance inventory: each is read against the
/// baseline its own runner stored, by the nightly allowance rather than the owner's; the absolute frame
/// budgets and the GPU-inclusive times are reported and judged by nothing, because they are the owner's GPU's
/// and the runners draw in software; and every row still allows its frame thread not one byte
/// (goal.md, *Done when*, nightly rows; work/m4-frame-bench/goal.md, nightly timing policy).
/// </summary>
/// <remarks>
/// Nothing here draws a frame: the rows are judged over measurements written out here, which is the only way
/// to read the policy of sixteen full-size drawn scenes in the fast tier. What a real pass of them measures
/// is the nightly run itself.
/// </remarks>
// A suite holds the latest pass of its scenes, which own SDL's process-wide state, so the suites made here
// never stand beside another fixture's. None of them starts a pass.
[NonParallelizable]
public class NightlyInterfaceRowTests
{
    /// <summary>
    /// Every UI scene of the milestone, as the acceptance measures it: the drawn table, the layout frame,
    /// the widgets, the typing, the theme switch, the chart, the binding frame and the whole interface frame
    /// (goal.md, *Done when*, nightly rows).
    /// </summary>
    private static readonly string[] TheInterfaceScenes =
    [
        "presentation-acceptance:layout-load-frame",
        "presentation-acceptance:drawn-table-load",
        "presentation-acceptance:widgets-load",
        "presentation-acceptance:typing-load",
        "presentation-acceptance:theme-switch",
        "presentation-acceptance:chart-load",
        "presentation-acceptance:bind-load",
        "presentation-acceptance:ui-frame-load",
    ];

    /// <summary>
    /// The row whose zero-byte rule is the scene's own: the frames that start a theme switch and put its
    /// glyph set in use allocate a little on the frame thread by design, and a pass's bytes are judged as one
    /// sum, so the scene counts the two kinds of frame apart and faults on the first byte of one that is not a
    /// switch (<c>ThemeSwitchLoad.Faults</c>; work/m5-themes-text/goal.md, <c>Performance</c>).
    /// </summary>
    private const string TheThemeSwitch = "presentation-acceptance:theme-switch";

    /// <summary>Every other interface row, which the bench's own zero-byte rule holds to not one byte.</summary>
    private static readonly string[] TheRowsTheBenchHoldsToZeroBytesItself =
        [.. TheInterfaceScenes.Where(row => !string.Equals(row, TheThemeSwitch, StringComparison.Ordinal))];

    // The baseline this runner is taken to have stored for the row, and the times a run of it measured. A
    // whole number of nanoseconds, so a share of it is exact and a run one nanosecond past the share is one
    // nanosecond past it (ScenarioJudgement.AddTheDifference).
    private const long TheBaseline = 1_000_000;

    private static readonly ScenarioBaseline TheRunnersBaseline =
        new(TheBaseline, TheBaseline, TheBaseline);

    // A second a frame: far past every budget any row of the inventory states, which is what llvmpipe really
    // reaches on four of the drawn scenes (work/m4-frame-bench/progress.md, T9).
    private const long ASecond = 1_000_000_000;

    /// <summary>
    /// A row of the inventory whose scene is not in it would go unmeasured by the nightly, which measures the
    /// inventory and nothing else: this is the link between the UI scenes and the nightly rows.
    /// </summary>
    [TestCaseSource(nameof(TheInterfaceScenes))]
    public void RequiredScenes_OfTheAcceptance_HoldEveryInterfaceScene(string row)
    {
        using var acceptance = new PresentationAcceptance(nightly: true);

        Assert.That(acceptance.RequiredScenes, Has.Member(row));
    }

    /// <summary>
    /// The nightly allowance, exactly: a median at the share of this runner's baseline is no news and the
    /// nanosecond past it is a note naming the difference. It fails nothing, because speed is judged on the
    /// owner's PC (the owner, 2026-12-27), and without the note a night would say nothing of a slowdown.
    /// </summary>
    [TestCaseSource(nameof(TheInterfaceScenes))]
    public void Judgement_OfANightlyInterfaceRow_NotesAMedianPastTheNightlyShareOfTheRunnersBaseline(string row)
    {
        using var acceptance = new PresentationAcceptance(nightly: true);
        var scenario = TheRowNamed(acceptance, row);
        var atTheShare = TheBaseline * ScenarioJudgement.NightlyMedianPercentOfBaseline / 100;

        var allowed = ScenarioJudgement.Of(
            scenario, AMeasurementWhoseMedianIs(atTheShare), TheRunnersBaseline, nightly: true);
        var pastIt = ScenarioJudgement.Of(
            scenario, AMeasurementWhoseMedianIs(atTheShare + 1), TheRunnersBaseline, nightly: true);

        Assert.Multiple(() =>
        {
            Assert.That(allowed.Passes, Is.True, string.Join("; ", allowed.Failures));
            Assert.That(allowed.Notes, Is.Empty, row);
            Assert.That(pastIt.Passes, Is.True, row);
            Assert.That(pastIt.Notes, Has.Some.Contains("median"), row);
            Assert.That(pastIt.AgainstTheBaseline, Is.Not.Empty, row);
        });
    }

    /// <summary>
    /// The owner's own frame budgets and the GPU-inclusive times are reported and judged by nothing: a row
    /// whose frames took a whole second between completions, and whose slowest CPU frame was a second too,
    /// still passes on the times its runner's history is read against. Every hosted runner but the Mac draws
    /// in software, so judging those numbers would redden every night on the driver's speed alone.
    /// </summary>
    [TestCaseSource(nameof(TheInterfaceScenes))]
    public void Judgement_OfANightlyInterfaceRow_ReportsTheGpuInclusiveTimesAndItsOwnBudgetsWithoutJudgingThem(
        string row)
    {
        using var acceptance = new PresentationAcceptance(nightly: true);
        var scenario = TheRowNamed(acceptance, row);
        var measurement = AMeasurementWhoseMedianIs(TheBaseline) with
        {
            MaximumNanoseconds = ASecond,
            GpuInclusive = new GpuInclusiveFrames(ASecond, ASecond, ASecond),
        };

        var judgement = ScenarioJudgement.Of(scenario, measurement, TheRunnersBaseline, nightly: true);

        Assert.Multiple(() =>
        {
            Assert.That(
                scenario.Budget.Maximum,
                Is.LessThan(TimeSpan.FromSeconds(1)),
                "the row states a budget these times break, which is what makes this test bite");
            Assert.That(judgement.TimeBudgetsJudged, Is.False, row);
            Assert.That(judgement.Passes, Is.True, string.Join("; ", judgement.Failures));
            Assert.That(judgement.Measurement.GpuInclusive, Is.Not.Null, row);
        });
    }

    /// <summary>
    /// The one rule the nightly's looser times do not touch: a byte allocated on the frame thread fails the
    /// row whatever its times did, so a leak of a byte a frame cannot hide behind the nightly allowance.
    /// </summary>
    [TestCaseSource(nameof(TheRowsTheBenchHoldsToZeroBytesItself))]
    public void Judgement_OfANightlyInterfaceRow_FailsOnAByteAllocatedOnItsFrameThread(string row)
    {
        using var acceptance = new PresentationAcceptance(nightly: true);
        var scenario = TheRowNamed(acceptance, row);

        // Both counts, because a row whose loading threads allocate is judged on the frame thread's alone
        // and every other row on the two together (ScenarioJudgement.WhatTheZeroByteRuleSays).
        var measurement = AMeasurementWhoseMedianIs(TheBaseline) with
        {
            AllocatedBytes = 1,
            AllocatedOnTheTickThread = 1,
        };

        var judgement = ScenarioJudgement.Of(scenario, measurement, TheRunnersBaseline, nightly: true);

        Assert.Multiple(() =>
        {
            Assert.That(judgement.Passes, Is.False, row);
            Assert.That(judgement.Failures, Has.Some.Contains("where the budget is zero"), row);
        });
    }

    /// <summary>
    /// The theme switch keeps that rule all the same, in the scene rather than in the bench: the row says
    /// its frames may allocate, so the bench judges no sum of theirs, and the row carries the scene's own
    /// faults, which is where a byte on a frame that is not a switch fails it
    /// (<see cref="TheThemeSwitch"/>). Without the faults on the row its frames would be judged by nothing.
    /// </summary>
    [Test]
    public void Judgement_OfTheNightlyThemeSwitchRow_LeavesTheZeroByteRuleToTheSceneThatCountsSwitchFramesApart()
    {
        using var acceptance = new PresentationAcceptance(nightly: true);

        var scenario = TheRowNamed(acceptance, TheThemeSwitch);

        Assert.Multiple(() =>
        {
            Assert.That(scenario.MayAllocate, Is.True);
            Assert.That(scenario.TickThreadMustAllocateNothing, Is.False);
            Assert.That((object?)scenario.Faults, Is.Not.Null);
        });
    }

    /// <summary>
    /// A row this runner has no baseline for says so in one note and passes: hosted runners are of several
    /// processors, so a night often meets one nothing was recorded on. The one note is also what lets a
    /// recording run store the pass towards a baseline.
    /// </summary>
    [TestCaseSource(nameof(TheInterfaceScenes))]
    public void Judgement_OfANightlyInterfaceRowThisRunnerHasNoBaselineFor_NotesThatAndNothingElse(string row)
    {
        using var acceptance = new PresentationAcceptance(nightly: true);
        var scenario = TheRowNamed(acceptance, row);

        var judgement = ScenarioJudgement.Of(
            scenario, AMeasurementWhoseMedianIs(TheBaseline), baseline: null, nightly: true);

        Assert.Multiple(() =>
        {
            Assert.That(judgement.Passes, Is.True, string.Join("; ", judgement.Failures));
            Assert.That(judgement.OnlyTheBaselineIsMissing, Is.True, string.Join("; ", judgement.Notes));
            Assert.That(judgement.Notes, Has.Some.Contains("missing"), row);
        });
    }

    // The row of a nightly acceptance pass under that name, as `econ bench` would hand it to the judge.
    private static BenchmarkScenario TheRowNamed(PresentationAcceptance acceptance, string row) =>
        acceptance.Scenarios().Single(scenario => string.Equals(scenario.Name, row, StringComparison.Ordinal));

    // A pass of a drawn row with nothing wrong with it but its median: no hitch, not a byte allocated, and a
    // 99th percentile and a maximum at the baseline, so the median is the only thing a judgement can read.
    private static ScenarioMeasurement AMeasurementWhoseMedianIs(long nanoseconds) =>
        new(nanoseconds, TheBaseline, TheBaseline, Hitches: 0, AllocatedBytes: 0);
}
