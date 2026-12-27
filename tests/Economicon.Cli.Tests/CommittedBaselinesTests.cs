// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The baselines the repository commits (<c>benchmarks/baselines.jsonl</c>): every one of them must still read
/// and still be found by the identity it was recorded under - its scenario, its machine and the shape of the
/// run, which the entries recorded before a shape was part of the identity do not have
/// (work/m4-frame-bench/progress.md, T8). Without this test a change to the identity could leave the owner's
/// whole history unreachable and every scenario reporting a missing baseline.
/// </summary>
public class CommittedBaselinesTests
{
    // The entries recorded before a run's shape was part of a baseline's identity, and the engine scenes
    // recorded since, which draw nothing and so name no shape: idle:catch-up is the last of
    // them. History is never written over or removed, so the count only grows with such a scene's first record.
    private const int RecordedWithNoShape = 72;

    [Test]
    public void TheCommittedBaselines_EveryEntry_IsFoundUnderItsOwnNameMachineAndShape()
    {
        var stored = BaselineFile.ReadFrom(CommittedBaselines.Path);

        Assert.Multiple(() =>
        {
            foreach (var entry in CommittedBaselines.Entries())
            {
                Assert.That(
                    stored.Of(entry.Machine, entry.Scenario, entry.MeasuredUnder),
                    Is.EqualTo(entry.Baseline),
                    $"{entry.Scenario} on {entry.Machine}");
            }
        });
    }

    [Test]
    public void TheCommittedBaselines_RecordedBeforeShapes_AreAllStillHeldWithNone() =>
        Assert.That(
            CommittedBaselines.Entries().Count(entry => entry.MeasuredUnder is null),
            Is.EqualTo(RecordedWithNoShape));

    // The owner's records of the acceptance scenes name the work they measured, so a run of different work is
    // never compared with them.
    [Test]
    public void TheCommittedBaselines_TheAcceptanceScenes_EachNameTheShapeTheyWereMeasuredUnder()
    {
        var acceptance = CommittedBaselines.Entries()
            .Where(entry => entry.Scenario.StartsWith($"{PresentationAcceptance.Name}:", StringComparison.Ordinal))
            .ToList();

        Assert.Multiple(() =>
        {
            Assert.That(
                acceptance.Select(entry => entry.Scenario),
                Does.Contain($"{PresentationAcceptance.Name}:frame-load"));
            Assert.That(acceptance.Select(entry => entry.MeasuredUnder), Has.None.Null);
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

    // The short scenes share their names with the acceptance ones but for the suite, and measure a shorter pass
    // of other work. Each has its first record since 2026-12-27, stored under the shape it was measured in, so
    // neither is ever read as the other's.
    [TestCase(PresentationSuite.FrameLoadName)]
    [TestCase(PresentationSuite.HeaviestWorldName)]
    public void TheCommittedBaselines_AShortSceneOfThePresentationSuite_NamesTheShapeItWasMeasuredUnder(string scenario)
    {
        var shapes = new List<string>();
        foreach (var entry in CommittedBaselines.Entries())
        {
            if (string.Equals(entry.Scenario, scenario, StringComparison.Ordinal))
            {
                shapes.Add(entry.MeasuredUnder ?? string.Empty);
            }
        }

        Assert.Multiple(() =>
        {
            Assert.That(shapes, Is.Not.Empty);
            Assert.That(shapes, Has.None.Empty);
        });
    }
}
