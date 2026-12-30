// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using NUnit.Framework;

namespace Mercator.Cli.Tests;

/// <summary>
/// How long one pass of a suite may run before whoever started it calls the process stuck, derived from the
/// suite handed in. A flat two minutes stopped a healthy pass of the engine's own suite twice on a hosted
/// macOS runner once the suite had sixteen scenarios (work/m1-jobs/progress.md, T11), which is what a limit
/// that grows with the suite is for.
/// </summary>
public class PassTimeLimitTests
{
    // A tick a budget allows a tenth of a second, measured ten thousand times: a suite whose declared cost is
    // over a thousand seconds, so what it is allowed cannot be the cold start alone.
    private const int ManyTicks = 10_000;

    private static readonly TickBudget ATenthOfASecondATick = new(
        Median: TimeSpan.FromMilliseconds(50),
        Percentile99: TimeSpan.FromMilliseconds(80),
        Maximum: TimeSpan.FromMilliseconds(100));

    // What EngineSuite's diagnostics variants declare: a tick may cost anything, because the budget to be
    // read against their numbers is the one the owner is asked for from them.
    private static readonly TickBudget NoTickBudget = new(
        Median: TimeSpan.MaxValue, Percentile99: TimeSpan.MaxValue, Maximum: TimeSpan.MaxValue);

    // A suite nobody would declare, to pin the boundary: a tick allowed a day, a thousand times over.
    private static readonly TickBudget ADayATick = new(
        Median: TimeSpan.FromDays(1), Percentile99: TimeSpan.FromDays(1), Maximum: TimeSpan.FromDays(1));

    // A suite of one short scenario is allowed what the flat two minutes allowed every suite: a pass starts
    // the runtime cold and builds whatever its scenarios build before a tick of it is measured, and a
    // detector that fires on that is worse than no detector.
    [Test]
    public void OfAPassOf_ASuiteWhoseTicksDeclareAlmostNothing_StillAllowsTheColdStartAndTheSetUp()
    {
        var limit = PassTimeLimit.OfAPassOf([Scenario("test:short", 1, 1, ATenthOfASecondATick)]);

        Assert.That(limit, Is.GreaterThanOrEqualTo(TimeSpan.FromMinutes(2)));
    }

    // The failure this comes from: a suite whose own budgets allow more than the detector did, judged by a
    // number that knew nothing about it.
    [Test]
    public void OfAPassOf_ASuiteWhoseBudgetsAllowMoreThanTheColdStart_IsOverWhatThoseBudgetsAllow()
    {
        var declared = ManyTicks * ATenthOfASecondATick.Maximum;

        var limit = PassTimeLimit.OfAPassOf([Scenario("test:long", 0, ManyTicks, ATenthOfASecondATick)]);

        Assert.That(limit, Is.GreaterThan(declared));
    }

    // The point of deriving it: the suite the engine ships grew by five scenarios in one goal, and nothing had
    // to be raised by hand.
    [Test]
    public void OfAPassOf_ASuiteWithOneMoreScenarioInIt_AllowsMoreThanTheSuiteWithoutIt()
    {
        var one = Scenario("test:one", 0, ManyTicks, ATenthOfASecondATick);
        var another = Scenario("test:another", 0, ManyTicks, ATenthOfASecondATick);

        Assert.That(PassTimeLimit.OfAPassOf([one, another]), Is.GreaterThan(PassTimeLimit.OfAPassOf([one])));
    }

    // A budget of TimeSpan.MaxValue cannot be multiplied by a tick count without overflowing, and three
    // scenarios of the engine's own suite declare one.
    [Test]
    public void OfAPassOf_AScenarioWhoseBudgetAllowsATickAnyTime_AllowsItATickAllTheSame()
    {
        var withNoBudget = Scenario("test:no-budget", 0, ManyTicks, NoTickBudget);

        Assert.That(
            PassTimeLimit.OfAPassOf([withNoBudget]),
            Is.GreaterThan(PassTimeLimit.OfAPassOf([Scenario("test:one-tick", 0, 1, NoTickBudget)])));
    }

    // The boundary: a mod's suite is as long as the mod made it, and a limit longer than an hour would not
    // be a detector at all.
    [Test]
    public void OfAPassOf_ASuiteDeclaringMoreThanADetectorCouldWaitFor_IsTheLongestOne()
    {
        var limit = PassTimeLimit.OfAPassOf([Scenario("test:absurd", 0, 1_000, ADayATick)]);

        Assert.That(limit, Is.EqualTo(TimeSpan.FromHours(1)));
    }

    // A nightly pass runs where there is no GPU, and the acceptance's composed frame took 1.44 s there at the
    // median: every scene of the inventory is allowed longer than its frames took on the slowest hosted runner.
    [Test]
    public void OfAPassOf_AnyNightlyAcceptanceScene_AllowsTheFramesAMachineWithoutAGpuDrew()
    {
        using var acceptance = new PresentationAcceptance(nightly: true);
        var slowestFrameMeasured = TimeSpan.FromMilliseconds(1_440);

        Assert.Multiple(() =>
        {
            foreach (var scene in acceptance.Scenarios())
            {
                Assert.That(
                    PassTimeLimit.OfAPassOf([scene], nightly: true),
                    Is.GreaterThan((scene.WarmUpTicks + scene.MeasuredTicks) * slowestFrameMeasured * 1.5),
                    scene.Name);
            }
        });
    }

    // A scenario that keeps measuring until an event of its own has happened may take every tick it allows
    // itself, so that is what its limit is read off and not the ticks it hopes to need.
    [Test]
    public void OfAPassOf_AScenarioThatMayExtendItsWindow_AllowsTheLongestWindowItMayTake()
    {
        var extended = new BenchmarkScenario(
            "test:extended", 0, ManyTicks, ATenthOfASecondATick, static _ => static _ => { })
        {
            MostMeasuredTicks = ManyTicks + (ManyTicks / 2),
            MoreMeasuredTicksNeeded = static () => true,
        };
        var declared = extended.MostMeasuredTicks * ATenthOfASecondATick.Maximum;

        Assert.That(PassTimeLimit.OfAPassOf([extended]), Is.GreaterThan(declared));
        Assert.That(
            PassTimeLimit.OfAPassOf([extended]),
            Is.GreaterThan(PassTimeLimit.OfAPassOf([Scenario("test:plain", 0, ManyTicks, ATenthOfASecondATick)])));
    }

    // The combined scene was stopped at 53 minutes in four nightly jobs, and the report said it "measured
    // nothing". A frame of it took 1.27 s on the slowest hosted machine that finished it; the slowest that did
    // not is put at 1.52 s, by how much longer it took over art-load.
    [Test]
    public void OfAPassOf_TheNightlysCombinedScene_OutlastsItsLongestWindowOnTheSlowestMachineSeen()
    {
        using var acceptance = new PresentationAcceptance(nightly: true);
        var scene = acceptance.Scenarios().Single(
            scenario => scenario.Name.EndsWith(":frame-load", StringComparison.Ordinal));
        var aFrame = TimeSpan.FromMilliseconds(1_520);

        Assert.That(
            PassTimeLimit.OfAPassOf([scene], nightly: true),
            Is.GreaterThan((scene.WarmUpTicks + FrameLoad.MostFramesTheArtMayTake) * aFrame));
    }

    // And a detector still: whatever a nightly pass declares, it is stopped inside the 180 minutes the whole
    // step has, with room for the other scenes.
    [Test]
    public void OfAPassOf_ANightlyPassDeclaringMoreThanADetectorCouldWaitFor_IsStoppedWithinTheStepsTime()
    {
        var limit = PassTimeLimit.OfAPassOf([Scenario("test:absurd", 0, 1_000, ADayATick)], nightly: true);

        Assert.That(limit, Is.EqualTo(TimeSpan.FromMinutes(90)));
    }

    // The regression itself: the engine's own suite is allowed more than the two minutes that stopped a
    // healthy pass of it twice on a hosted runner.
    [Test]
    public void OfAPassOf_TheEnginesOwnSuite_AllowsMoreThanTheTwoMinutesThatStoppedIt()
    {
        using var engine = new EngineSuite();

        Assert.That(PassTimeLimit.OfAPassOf(engine.Scenarios()), Is.GreaterThan(TimeSpan.FromMinutes(2)));
    }

    // Nothing here runs a tick: the limit is read off what a scenario declares.
    private static BenchmarkScenario Scenario(string name, int warmUpTicks, int measuredTicks, TickBudget budget) =>
        new(name, warmUpTicks, measuredTicks, budget, static _ => static _ => { });
}
