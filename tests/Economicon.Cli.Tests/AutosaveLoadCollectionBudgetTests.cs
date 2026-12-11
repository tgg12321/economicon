// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The no-collection budget of <c>autosave-load</c>'s measured ticks, judged on the counts the run reports.
/// <c>econ bench</c> judges it, where the process runs nothing but the suite; a pass inside another host only
/// reports the counts (work/m2-snapshots/questions.md, Q2). A full-size pass that really collects is too slow
/// and too much the machine's to be a test, so the judgement is tested as what it is: a function of the counts.
/// </summary>
public class AutosaveLoadCollectionBudgetTests
{
    // The bug this catches is the bench passing a run whose measured ticks collected the oldest generation.
    [TestCase(1)]
    [TestCase(41)]
    public void CollectionBudgetFaults_OfAnyCollectionOfGeneration2_IsAFaultNamingHowMany(long collections)
    {
        var faults = AutosaveLoad.CollectionBudgetFaults(CountsWith(collections));

        Assert.That(
            faults,
            Is.EqualTo(new[]
            {
                $"the measured ticks saw {collections} garbage collections of generation 2, where the budget allows none.",
            }));
    }

    // And the bench failing a run that met the budget, whatever the younger generations did.
    [Test]
    public void CollectionBudgetFaults_OfNoCollectionOfGeneration2_IsNothing()
    {
        var faults = AutosaveLoad.CollectionBudgetFaults(CountsWith(collectionsOfGeneration2: 0));

        Assert.That(faults, Is.Empty);
    }

    private static Dictionary<string, long> CountsWith(long collectionsOfGeneration2) =>
        new(StringComparer.Ordinal)
        {
            ["collectionsOfGeneration0"] = 7,
            ["collectionsOfGeneration1"] = 3,
            ["collectionsOfGeneration2"] = collectionsOfGeneration2,
        };
}
