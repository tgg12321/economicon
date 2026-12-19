// SPDX-License-Identifier: AGPL-3.0-only

using NUnit.Framework;

namespace Economicon.Cli.Tests;

/// <summary>
/// The fast half of the reload-under-load scenario: that it is declared over the same ticks as the load it
/// reloads under, and that the one value its editor saves really changes. The whole run is a measurement, so
/// it belongs to <c>econ bench</c> and not to a test.
/// </summary>
[NonParallelizable]
public class ReloadUnderLoadTests
{
    [Test]
    public void Scenarios_TheReloadUnderLoad_RunsTheSameTicksAsCoreLoadAndKeepsItsOwnHitchLimit()
    {
        using var engine = new EngineSuite();
        var scenarios = engine.Scenarios();
        var reload = scenarios.Single(scenario => string.Equals(scenario.Name, EngineSuite.ReloadUnderLoadName, StringComparison.Ordinal));
        var coreLoad = scenarios.Single(scenario => string.Equals(scenario.Name, EngineSuite.CoreLoadName, StringComparison.Ordinal));

        Assert.Multiple(() =>
        {
            // The reload has to land inside the measured ticks, and its tick times have to be readable
            // against core-load's baseline: both only hold while the two run the same ticks.
            Assert.That(reload.WarmUpTicks, Is.EqualTo(coreLoad.WarmUpTicks));
            Assert.That(reload.MeasuredTicks, Is.EqualTo(coreLoad.MeasuredTicks));

            // The owner's answer to Q1 (work/m3-hot-reload/questions.md) gives this scenario a maximum of its
            // own, 100 ms, because the background load's gen2 collection suspends the tick thread for up to
            // 91 ms and no setting inside this goal's reach removes it. Every other scenario, core-load
            // included, keeps the 13.9 ms hitch limit, so the two are deliberately not equal.
            Assert.That(reload.Budget.Maximum, Is.EqualTo(TimeSpan.FromMilliseconds(100)));
            Assert.That(reload.Budget.Maximum, Is.GreaterThan(coreLoad.Budget.Maximum));

            // The goal sets this scenario one tick limit only: no tick over its maximum. A median or a
            // 99th percentile of its own would be a budget nobody approved (PassTimeLimit's idiom).
            Assert.That(reload.Budget.Median, Is.EqualTo(TimeSpan.MaxValue));
            Assert.That(reload.Budget.Percentile99, Is.EqualTo(TimeSpan.MaxValue));
            Assert.That(reload.MayAllocate, Is.False, "the tick thread of a reload pass must allocate nothing");
        });
    }

    [Test]
    public void TheEditedTextOf_ADefFile_RaisesTheFirstCountByOneAndLeavesTheRestAlone()
    {
        const string before = """
            {
              "type": "contentreadmod:thing",
                "count": 41,
                "rate": 3,
                "note": "count 41",
            }
            """;

        var after = ReloadUnderLoad.TheEditedTextOf(before);

        Assert.That(after, Is.EqualTo(before.Replace("\"count\": 41,", "\"count\": 42,", StringComparison.Ordinal)));
    }

    [Test]
    public void TheEditedTextOf_TextWithNoCountField_SaysWhatItLookedFor()
    {
        var thrown = Assert.Throws<InvalidOperationException>(() => ReloadUnderLoad.TheEditedTextOf("{}"));

        Assert.That(thrown!.Message, Does.Contain("count"));
    }
}
