// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Core.Tests;

public class BenchmarkScenarioTests
{
    private static readonly TickBudget Budget = new(
        Median: TimeSpan.FromMicroseconds(200),
        Percentile99: TimeSpan.FromMicroseconds(400),
        Maximum: TimeSpan.FromMilliseconds(2));

    [Test]
    public void Constructor_ANameTickCountsAndABudget_KeepsThem()
    {
        var scenario = new BenchmarkScenario(
            "testmod:workshop", warmUpTicks: 100, measuredTicks: 10_000, Budget, static _ => static _ => { });

        Assert.That(
            (scenario.Name, scenario.WarmUpTicks, scenario.MeasuredTicks, scenario.Budget),
            Is.EqualTo(("testmod:workshop", 100, 10_000, Budget)));
    }

    // A tick of a simulation allocates nothing, so a scenario says nothing about allocation unless it is one
    // of the few that may: econ bench fails every other one on a single byte.
    [Test]
    public void Constructor_AScenarioThatSaysNothingAboutAllocation_MayNotAllocate()
    {
        var scenario = new BenchmarkScenario(
            "testmod:workshop", warmUpTicks: 100, measuredTicks: 10_000, Budget, static _ => static _ => { });

        Assert.That(scenario.MayAllocate, Is.False);
    }

    [Test]
    public void MayAllocate_AScenarioThatLoadsRatherThanTicks_SaysSoForWhoeverJudgesIt()
    {
        var scenario = new BenchmarkScenario(
            "testmod:load", warmUpTicks: 1, measuredTicks: 1, Budget, static _ => static _ => { })
        {
            MayAllocate = true,
        };

        Assert.That(scenario.MayAllocate, Is.True);
    }

    [Test]
    public void Constructor_AScenarioThatSaysNothingAboutItsTickThread_LeavesItToMayAllocate()
    {
        var scenario = new BenchmarkScenario(
            "testmod:workshop", warmUpTicks: 100, measuredTicks: 10_000, Budget, static _ => static _ => { });

        Assert.That(scenario.TickThreadMustAllocateNothing, Is.False);
    }

    // A drawn scenario that loads while it draws reports the bytes of the threads the loading runs on and
    // still allows its frame thread none: the two flags together are the only way to say that.
    [Test]
    public void TickThreadMustAllocateNothing_AScenarioThatLoadsWhileItTicks_SaysSoBesideMayAllocate()
    {
        var scenario = new BenchmarkScenario(
            "testmod:load", warmUpTicks: 1, measuredTicks: 1, Budget, static _ => static _ => { })
        {
            MayAllocate = true,
            TickThreadMustAllocateNothing = true,
        };

        Assert.That(scenario.MayAllocate, Is.True);
        Assert.That(scenario.TickThreadMustAllocateNothing, Is.True);
    }

    [Test]
    public void Start_HandedAClock_ReturnsTheTickTheScenarioMadeWithIt()
    {
        var clock = new FakeTime();
        TimeProvider? handed = null;
        var ticksRun = new List<long>();
        var scenario = new BenchmarkScenario(
            "testmod:workshop",
            warmUpTicks: 0,
            measuredTicks: 1,
            Budget,
            time =>
            {
                handed = time;
                return ticksRun.Add;
            });

        var runTick = scenario.Start(clock);
        runTick(7);

        Assert.That(handed, Is.SameAs(clock));
        Assert.That(ticksRun, Is.EqualTo([7L]));
    }

    // Every reason a name can fail the one rule the engine has for an ID (NamespacedId): the scenario's own
    // message names it, so a mod sees what is wrong with the name it chose and not only that it is wrong.
    [TestCase("workshop", "it has no colon")]
    [TestCase(":workshop", "its pack, before the colon, is empty")]
    [TestCase("testmod:", "its name, after the colon, is empty")]
    [TestCase("testmod:workshop:cold", "it has more than one colon")]
    [TestCase("testmod:Workshop", "'W' at 8 is not allowed")]
    [TestCase("testmod:work shop", "' ' at 12 is not allowed")]
    public void Constructor_NameNotPackName_ThrowsNamingTheScenario(string name, string reason)
    {
        Assert.That(
            () => new BenchmarkScenario(name, warmUpTicks: 0, measuredTicks: 1, Budget, static _ => static _ => { }),
            Throws.ArgumentException.With.Message.StartsWith(
                $"Benchmark scenario '{name}' must be named 'pack:name': {reason}"));
    }

    [Test]
    public void Constructor_NameOverTheIdLengthLimit_ThrowsNamingTheLimit()
    {
        var name = "testmod:" + new string('w', NamespacedId.MaxLength);

        Assert.That(
            () => new BenchmarkScenario(name, warmUpTicks: 0, measuredTicks: 1, Budget, static _ => static _ => { }),
            Throws.ArgumentException.With.Message.StartsWith(
                $"Benchmark scenario '{name}' must be named 'pack:name': it is 136 characters, over the limit of 128"));
    }

    [Test]
    public void Constructor_NoName_ThrowsNamingName()
    {
        Assert.That(
            () => new BenchmarkScenario(name: null!, warmUpTicks: 0, measuredTicks: 1, Budget, static _ => static _ => { }),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("name"));
    }

    [Test]
    public void Constructor_NoStart_ThrowsNamingStart()
    {
        Assert.That(
            () => new BenchmarkScenario("testmod:workshop", warmUpTicks: 0, measuredTicks: 1, Budget, start: null!),
            Throws.ArgumentNullException.With.Property("ParamName").EqualTo("start"));
    }

    // The median of no tick is no number.
    [TestCase(0)]
    [TestCase(-1)]
    public void Constructor_NoMeasuredTick_ThrowsNamingMeasuredTicks(int measuredTicks)
    {
        Assert.That(
            () => new BenchmarkScenario("testmod:workshop", warmUpTicks: 0, measuredTicks, Budget, static _ => static _ => { }),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("measuredTicks"));
    }

    [Test]
    public void Constructor_FewerWarmUpTicksThanNone_ThrowsNamingWarmUpTicks()
    {
        Assert.That(
            () => new BenchmarkScenario(
                "testmod:workshop", warmUpTicks: -1, measuredTicks: 1, Budget, static _ => static _ => { }),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("warmUpTicks"));
    }

    // The bench's rule is that a measured tick allocates nothing, and a scenario says nothing to the
    // contrary unless it states an allowance of its own.
    [Test]
    public void Constructor_NoAllowanceStated_AllowsAMeasuredTickNoByte()
    {
        var scenario = new BenchmarkScenario(
            "testmod:workshop", warmUpTicks: 0, measuredTicks: 1, Budget, static _ => static _ => { });

        Assert.That(scenario.BytesAllowedPerTick, Is.Zero);
    }

    [Test]
    public void BytesAllowedPerTick_AnAllowanceStated_KeepsIt()
    {
        var scenario = new BenchmarkScenario(
            "testmod:workshop", warmUpTicks: 0, measuredTicks: 1, Budget, static _ => static _ => { })
        {
            BytesAllowedPerTick = 512,
        };

        Assert.That(scenario.BytesAllowedPerTick, Is.EqualTo(512));
    }

    // A negative allowance would be stricter than the rule it is an exception to, which is already exact.
    [Test]
    public void BytesAllowedPerTick_FewerBytesThanNone_ThrowsNamingTheAllowance()
    {
        Assert.That(
            () => new BenchmarkScenario(
                "testmod:workshop", warmUpTicks: 0, measuredTicks: 1, Budget, static _ => static _ => { })
            {
                BytesAllowedPerTick = -1,
            },
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("value"));
    }

    // A scenario whose window is a count of ticks never extends it, so the most it may measure is that count.
    [Test]
    public void MostMeasuredTicks_NoExtensionStated_IsTheMeasuredTicks()
    {
        var scenario = new BenchmarkScenario(
            "testmod:workshop", warmUpTicks: 0, measuredTicks: 7, Budget, static _ => static _ => { });

        Assert.Multiple(() =>
        {
            Assert.That(scenario.MostMeasuredTicks, Is.EqualTo(7));
            Assert.That(scenario.MoreMeasuredTicksNeeded is null, Is.True);
        });
    }

    // A longest window shorter than the window the scenario states would shorten it, which no extension may do.
    [Test]
    public void MostMeasuredTicks_FewerThanTheMeasuredTicks_ThrowsNamingTheLongestWindow()
    {
        Assert.That(
            () => new BenchmarkScenario(
                "testmod:workshop", warmUpTicks: 0, measuredTicks: 7, Budget, static _ => static _ => { })
            {
                MostMeasuredTicks = 6,
            },
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("value"));
    }

    // A suite that measures somebody else's scene may name a shorter window than the scene states, because a
    // window is a fact about the machine the scene was written for: the same full-size work over fewer ticks
    // is what a machine without the GPU the scene expects can run (work/m4-frame-bench/progress.md, T9). The
    // shorter window is a new identity, since what the pass was measured under says how many ticks it was.
    [Test]
    public void MeasuredAs_FewerTicksThanTheSceneStates_IsTheShorterWindowUnderTheNewName()
    {
        var scene = new BenchmarkScenario(
            "testmod:workshop", warmUpTicks: 100, measuredTicks: 10_000, Budget, static _ => static _ => { });

        var measured = scene.MeasuredAs(
            "nightly:workshop", measuredTicks: 512, Budget, static () => { }, measuredUnder: () => "512 ticks");

        Assert.Multiple(() =>
        {
            Assert.That(measured.MeasuredTicks, Is.EqualTo(512));
            Assert.That(measured.MostMeasuredTicks, Is.EqualTo(512));

            // The warm-up is the scene's own: a scene whose loading lands on a frame counted from its start
            // would miss its own window under another warm-up.
            Assert.That(measured.WarmUpTicks, Is.EqualTo(100));
            Assert.That(measured.MeasuredUnder!(), Is.EqualTo("512 ticks"));
        });
    }

    // A suite that measures an acceptance's row again reads what the scene said of its own times, so the word
    // travels with it under every name (work/m4-frame-bench/questions.md, Q17).
    [TestCase(true)]
    [TestCase(false)]
    public void MeasuredAs_ASceneThatSaysItsTimesAreTooSmallToJudge_StillSaysSo(bool tooSmall)
    {
        var scene = new BenchmarkScenario(
            "testmod:workshop", warmUpTicks: 0, measuredTicks: 7, Budget, static _ => static _ => { })
        {
            TimesTooSmallToJudgeAgainstABaseline = tooSmall,
        };

        var measured = scene.MeasuredAs("acceptance:workshop", measuredTicks: 7, Budget, static () => { });

        Assert.That(measured.TimesTooSmallToJudgeAgainstABaseline, Is.EqualTo(tooSmall));
    }

    // No window at all measures nothing, whatever name it is measured under.
    [Test]
    public void MeasuredAs_NoMeasuredTickAtAll_ThrowsNamingTheWindow()
    {
        var scene = new BenchmarkScenario(
            "testmod:workshop", warmUpTicks: 0, measuredTicks: 7, Budget, static _ => static _ => { });

        Assert.That(
            () => scene.MeasuredAs("nightly:workshop", measuredTicks: 0, Budget, static () => { }),
            Throws.TypeOf<ArgumentOutOfRangeException>().With.Property("ParamName").EqualTo("measuredTicks"));
    }
}
