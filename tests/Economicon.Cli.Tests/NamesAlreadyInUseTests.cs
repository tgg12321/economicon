// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Core;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using TestMod;

namespace Economicon.Cli.Tests;

/// <summary>
/// Every <c>pack:name</c> the repo already uses follows the one rule the engine has for an ID
/// (<see cref="NamespacedId"/>): the engine suite's scenario names, the stand-in mod's scenario names and the
/// metric names the engine and the mod create. The rule is strict on purpose - lowercase only - so a name
/// anybody chose before it existed has to be read against it once (work/m1-rng-ids/goal.md, *Done when*).
/// </summary>
public class NamesAlreadyInUseTests
{
    private static readonly string[] WorkshopMetrics = ["testmod:widgets", "testmod:earnings"];

    [Test]
    public void ScenariosOfTheEngineSuite_AreNamesTheIdRuleAllows()
    {
        using var engine = new EngineSuite();

        var names = engine.Scenarios().Select(scenario => scenario.Name).ToArray();

        Assert.That(names, Is.Not.Empty);
        Assert.That(names.Select(TextOfTheIdRead), Is.EqualTo(names));
    }

    [Test]
    public void ScenariosOfTheStandInMod_AreNamesTheIdRuleAllows()
    {
        using var workshop = new WorkshopBenchmark();
        using var nightShift = new NightShiftBenchmark();

        var names = new[]
        {
            workshop.Scenario().Name,
            new PricingBenchmark().Scenario().Name,
            new SamplingBenchmark().Scenario().Name,
            nightShift.Scenario().Name,
        };

        Assert.That(names.Select(TextOfTheIdRead), Is.EqualTo(names));
    }

    [Test]
    public void MetricsAndSystemsOfTheEnginesDiagLoad_AreNamesTheIdRuleAllows()
    {
        using var metrics = new MetricSampler(capacity: 1);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        var world = DiagWorld.Of(
            TimeProvider.System, new Profiler(TimeProvider.System, capacity: 1), metrics, log);

        var names = SeriesNamesOf(metrics);
        var systems = Enumerable.Range(0, world.SystemCount).Select(order => world.GetSystem(order).ToString()).ToArray();

        // The load's hundred series and the engine's two about commands, which every world registers.
        Assert.That(names, Has.Length.EqualTo(100 + DiagWorld.EngineSeries.Length));
        Assert.That(names[^DiagWorld.EngineSeries.Length..], Is.EqualTo(DiagWorld.EngineSeries));
        Assert.That(names.Select(TextOfTheIdRead), Is.EqualTo(names));
        // The load's ten systems and the engine's command step, which every world has.
        Assert.That(systems, Has.Length.EqualTo(DiagWorld.Systems + 1));
        Assert.That(systems.Select(TextOfTheIdRead), Is.EqualTo(systems));
    }

    [Test]
    public void MetricsOfTheStandInModsWorkshop_AreNamesTheIdRuleAllows()
    {
        using var metrics = new MetricSampler(capacity: 1);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Information);
        _ = new Workshop(new Profiler(TimeProvider.System, capacity: 1), metrics, log);

        var names = SeriesNamesOf(metrics);

        Assert.That(names, Is.EqualTo(WorkshopMetrics));
        Assert.That(names.Select(TextOfTheIdRead), Is.EqualTo(names));
    }

    // Reading the name as an ID is the whole check: an ID that cannot be read throws, and the text it prints
    // back is the name, so a rule that quietly changed a name would be caught too.
    private static string TextOfTheIdRead(string name) => new NamespacedId(name).ToString();

    private static string[] SeriesNamesOf(MetricSampler metrics)
    {
        var names = new string[metrics.SeriesCount];
        for (var series = 0; series < names.Length; series++)
        {
            names[series] = metrics.GetSeriesName(series);
        }

        return names;
    }
}
