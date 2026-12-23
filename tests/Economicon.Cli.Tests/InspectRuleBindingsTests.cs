// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Core.Jobs;
using Economicon.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SampleBasePack;

namespace Economicon.Cli.Tests;

public class InspectRuleBindingsTests
{
    private static ModuleCatalog TheModules =>
        new(() => new SampleModule(), () => new DemandModule(), () => new EngineDefsModule());

    [Test]
    public void Inspect_OfASnapshotWhoseIndependentModulesBindItsRules_RestoresTheWorld()
    {
        using var packs = PackFolder.Create();
        using var snapshots = SnapshotFolder.Create();
        var pack = TheDemandPack(packs);
        var path = TheSnapshot(snapshots, pack, withDemand: true);

        var code = Inspect(path, pack, out var output, out var error);

        Assert.Multiple(() =>
        {
            Assert.That(code, Is.Zero, error);
            Assert.That(error, Is.Empty);
            Assert.That(output, Does.Contain("demand:rates"));
        });
    }

    [Test]
    public void Inspect_OfASnapshotWhoseModulesDoNotBindARulesValue_RefusesTheWorld()
    {
        using var packs = PackFolder.Create();
        using var snapshots = SnapshotFolder.Create();
        var pack = TheDemandPack(packs);
        var path = TheSnapshot(snapshots, pack, withDemand: false);

        var refusal = Assert.Throws<WorldLoadException>(() => Inspect(path, pack, out _, out _));

        Assert.That(refusal!.Message, Does.Contain(DemandModule.Rate).And.Contain("no module of this world bound"));
    }

    private static string TheSnapshot(SnapshotFolder folder, string pack, bool withDemand)
    {
        IModule[] modules = withDemand ? [new SampleModule(), new DemandModule()] : [new SampleModule()];
        var content = ScenarioContent.LoadedFrom(
            [BasePack.Folder, pack], TheModules.DefTypes(), TheModules.RuleValues(), []);
        Assert.That(content.Defs, Is.Not.Null, string.Join(Environment.NewLine, content.Faults));
        using var jobs = new JobScheduler(threadCount: 1);
        using var metrics = new MetricSampler(capacity: 1);
        using var log = new JsonLinesLog(Stream.Null, world: 1, LogLevel.Warning);
        var world = new WorldBuilder(modules)
        {
            Defs = content.Defs!,
            // The world without demand was saved before any rule needing that value was loaded.
            Rules = withDemand ? content.Rules : CompiledRules.None(content.Rules.Values),
            Seed = new WorldSeed(5),
            Time = TimeProvider.System,
            Jobs = jobs,
            Metrics = metrics,
            Log = log,
            Profiler = new Profiler(TimeProvider.System, capacity: 1),
            ChunkSize = 4,
            TimedTickCapacity = 1,
            MaximumLiveEntityIds = 16,
        }.Build();
        return folder.Write("rules.snapshot", world, chunkBytes: 256);
    }

    private static int Inspect(string path, string pack, out string output, out string error)
    {
        using var written = new StringWriter();
        using var problems = new StringWriter();
        var code = Program.Run(
            ["inspect", path, "ids", "--json", "--pack", BasePack.Folder, "--pack", pack],
            written, problems, TimeProvider.System, TheModules);
        output = written.ToString();
        error = problems.ToString();
        return code;
    }

    private static string TheDemandPack(PackFolder folder) => folder.Pack(
        "demand", PackFolder.Manifest("demandmod", dependencies: "sample"), ("defs/things.json", $$"""
        [{
          "type": "sample:thing",
          "id": "demandmod:thing",
          "count": 3,
          "rate": 2.25,
          "enabled": true,
          "label": "demand",
          "output": "{{SampleModule.Rate}} * {{DemandModule.Rate}}",
          "needs": "sample:thing-001",
          "steps": [1],
          "measure": { "weight": 0.5, "limit": 2 }
        }]
        """));
}
