// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The baselines the repository commits (<c>benchmarks/baselines.jsonl</c>): every entry in it was recorded
/// before a run's shape was part of a baseline's identity, and every one of them must still read and still be
/// found by the identity it was recorded under - its scenario and its machine, with no shape
/// (work/m4-frame-bench/progress.md, T8). Without this test a change to the identity could leave the owner's
/// whole history unreachable and every scenario reporting a missing baseline.
/// </summary>
public class CommittedBaselinesTests
{
    [Test]
    public void TheCommittedBaselines_EveryEntry_IsFoundUnderItsOwnNameAndMachineWithNoShape()
    {
        var stored = BaselineFile.ReadFrom(CommittedBaselines.Path);

        Assert.Multiple(() =>
        {
            foreach (var entry in CommittedBaselines.Entries())
            {
                Assert.That(
                    stored.Of(entry.Machine, entry.Scenario),
                    Is.EqualTo(entry.Baseline),
                    $"{entry.Scenario} on {entry.Machine}");
                Assert.That(entry.MeasuredUnder, Is.Null, entry.Scenario);
            }
        });
    }

    // A run of a scenario that declares a shape finds no committed entry and is told the file holds it under
    // none: the owner's history is never read as though it had measured this run's work, and never written
    // over (goal.md, "it cannot overwrite history under an unchanged identity").
    [Test]
    public void TheCommittedBaselines_LookedUpUnderAShape_AreNoneAndAreNamedAsHeldUnderNoShape()
    {
        var entry = CommittedBaselines.Entries()[0];
        var stored = BaselineFile.ReadFrom(CommittedBaselines.Path);

        Assert.Multiple(() =>
        {
            Assert.That(stored.Of(entry.Machine, entry.Scenario, "vulkan, 2560x1440"), Is.Null);
            Assert.That(
                stored.StoredUnderOtherShapes(entry.Machine, entry.Scenario, "vulkan, 2560x1440"),
                Is.EqualTo(new[] { BaselineFile.NoShape }));
        });
    }

    // The file holds the scenes this goal measures nothing yet: their first baselines are the owner's to
    // record on a quiet machine (goal.md, *Owner-PC baselines*), and a run that found one here would be
    // reading a number no measured pass stands behind.
    [TestCase(PresentationSuite.FrameLoadName)]
    [TestCase(PresentationSuite.HeaviestWorldName)]
    [TestCase($"{PresentationAcceptance.Name}:frame-load")]
    public void TheCommittedBaselines_AScenePlannedForTheOwnersPc_HasNoEntryYet(string scenario)
    {
        var scenarios = new List<string>();
        foreach (var entry in CommittedBaselines.Entries())
        {
            scenarios.Add(entry.Scenario);
        }

        Assert.That(scenarios, Does.Not.Contain(scenario));
    }
}
