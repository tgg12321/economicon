// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Benchmarks.Tests;

// How the benchmark program decides its exit code. CI's NativeAOT job runs it on a shared runner, whose ticks
// are too noisy to judge a time, so there only a crash and an allocated byte may fail the job
// (work/build-modes/goal.md, outcome 5). The default run, on the owner's PC, keeps the whole budget.
public class ProgramTests
{
    private static readonly DiagLoadCost WithinBudget = Cost(median: 57, percentile99: 181, maximum: 1_698, threadBytes: 0);
    private static readonly DiagLoadCost OverTheTimeBudget = Cost(median: 57, percentile99: 181, maximum: 7_272, threadBytes: 0);
    private static readonly DiagLoadCost AByteAllocated = Cost(median: 57, percentile99: 181, maximum: 1_698, threadBytes: 1);

    [Test]
    public void JudgesTheTime_WithNoArgument_IsTrue() => Assert.That(Program.JudgesTheTime([]), Is.True);

    [Test]
    public void JudgesTheTime_WithTheAllocationOnlyFlag_IsFalse() =>
        Assert.That(Program.JudgesTheTime([Program.AllocationOnlyFlag]), Is.False);

    [Test]
    public void RunsTheSerializeLoadCheck_OnlyWithItsFlagAlone()
    {
        Assert.That(Program.RunsTheSerializeLoadCheck([Program.SerializeLoadFlag]), Is.True);
        Assert.That(Program.RunsTheSerializeLoadCheck([]), Is.False);
        Assert.That(Program.RunsTheSerializeLoadCheck([Program.AllocationOnlyFlag]), Is.False);
        Assert.That(Program.RunsTheSerializeLoadCheck([Program.SerializeLoadFlag, Program.AllocationOnlyFlag]), Is.False);
    }

    // The flag is the other program's whole command line, so beside another argument it is a mistake that
    // names both ways to run it.
    [Test]
    public void JudgesTheTime_WithTheSerializeLoadFlagBesideAnother_ThrowsNamingBothFlags() =>
        Assert.That(
            () => Program.JudgesTheTime([Program.SerializeLoadFlag, Program.AllocationOnlyFlag]),
            Throws.InstanceOf<ArgumentException>()
                .With.Message.Contains(Program.AllocationOnlyFlag).And.Message.Contains(Program.SerializeLoadFlag));

    [TestCase("--allocation")]
    [TestCase("--help")]
    [TestCase("")]
    public void JudgesTheTime_WithAnArgumentItDoesNotKnow_ThrowsNamingTheOneItDoes(string argument) =>
        Assert.That(
            () => Program.JudgesTheTime([argument]),
            Throws.InstanceOf<ArgumentException>().With.Message.Contains(Program.AllocationOnlyFlag));

    [Test]
    public void JudgesTheTime_WithMoreThanOneArgument_Throws() =>
        Assert.That(
            () => Program.JudgesTheTime([Program.AllocationOnlyFlag, Program.AllocationOnlyFlag]),
            Throws.InstanceOf<ArgumentException>());

    [Test]
    public void ExitCodeFor_ATickOverTheTimeBudget_IsNotZeroWhenTheTimeIsJudged() =>
        Assert.That(Program.ExitCodeFor(OverTheTimeBudget, judgesTheTime: true), Is.Not.Zero);

    // What the CI step needs: a noisy tick on a shared runner is not a failure.
    [Test]
    public void ExitCodeFor_ATickOverTheTimeBudget_IsZeroWhenTheTimeIsNotJudged() =>
        Assert.That(Program.ExitCodeFor(OverTheTimeBudget, judgesTheTime: false), Is.Zero);

    [TestCase(true)]
    [TestCase(false)]
    public void ExitCodeFor_AByteAllocatedOnTheTicksThread_IsNotZeroEitherWay(bool judgesTheTime) =>
        Assert.That(Program.ExitCodeFor(AByteAllocated, judgesTheTime), Is.Not.Zero);

    [TestCase(true)]
    [TestCase(false)]
    public void ExitCodeFor_ARunInsideTheBudget_IsZeroEitherWay(bool judgesTheTime) =>
        Assert.That(Program.ExitCodeFor(WithinBudget, judgesTheTime), Is.Zero);

    private static DiagLoadCost Cost(int median, int percentile99, int maximum, long threadBytes) => new(
        TimeSpan.FromMicroseconds(median),
        TimeSpan.FromMicroseconds(percentile99),
        TimeSpan.FromMicroseconds(maximum),
        threadBytes,
        ProcessBytes: 6_192);
    // A published binary stands outside the checkout, so the font check is given its file rather than
    // finding one: the flag alone is no run.
    [Test]
    public void FontFileToLoad_OnlyWithItsFlagAndAFileBesideIt()
    {
        Assert.That(Program.FontFileToLoad([Program.FontLoadFlag, "a.ttf"]), Is.EqualTo("a.ttf"));
        Assert.That(Program.FontFileToLoad([Program.FontLoadFlag]), Is.Null);
        Assert.That(Program.FontFileToLoad([Program.SerializeLoadFlag, "a.ttf"]), Is.Null);
        Assert.That(Program.FontFileToLoad([]), Is.Null);
    }
}
