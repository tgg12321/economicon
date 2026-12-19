// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using NUnit.Framework;

namespace Economicon.Sim.Tests;

/// <summary>Existing IDs must retain both the slots and the record types a running world reads.</summary>
public class ReloadLimitsTests
{
    private static readonly string[] BothIds = ["base:a", "base:b"];
    private static readonly string[] FirstId = ["base:a"];
    private DirectoryInfo _folder = null!;

    [SetUp]
    public void CreatePacks()
    {
        _folder = Directory.CreateTempSubdirectory("econ-reload-limits-");
        WritePack("base", "[]");
        WritePack("mod", "[\"base\"]");
    }

    [TearDown]
    public void RemovePacks() => _folder.Delete(recursive: true);

    [Test]
    public void RefusalsForContent_WithAllIdsKeptButSlotsMoved_RefusesAndNamesTheIds()
    {
        WriteDefs("base", """
            [
              { "type": "engine:tunable-default-whole", "id": "base:a", "tunable": "test:a", "value": 1 },
              { "type": "engine:tunable-default-whole", "id": "base:b", "tunable": "test:b", "value": 2 }
            ]
            """);
        WriteDefs("mod", """
            [{ "type": "engine:tunable-default-whole", "id": "base:a", "patch": { "value": 1 } }]
            """);
        var before = Load();
        WriteDefs("mod", """
            [{ "type": "engine:tunable-default-whole", "id": "base:a", "replace": { "tunable": "test:a", "value": 1 } }]
            """);
        var after = Load();

        var refusals = ReloadLimits.RefusalsForContent(before, CompiledRules.None(), after, CompiledRules.None());

        Assert.Multiple(() =>
        {
            Assert.That(after.Count, Is.EqualTo(before.Count));
            Assert.That(before.TryGetSlot(new NamespacedId("base:a"), out var first), Is.True);
            Assert.That(after.TryGetSlot(new NamespacedId("base:a"), out var second), Is.True);
            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(refusals, Has.Length.EqualTo(1));
            Assert.That(refusals[0].Reason, Is.EqualTo(new NamespacedId(ContentReloads.DefSlotsChanged)));
            Assert.That(refusals[0].Ids, Is.EquivalentTo(BothIds));
        });
    }

    [Test]
    public void RefusalsForContent_WithAnExistingIdChangingRuntimeType_RefusesAndNamesTheId()
    {
        WriteDefs("base", """
            [{ "type": "engine:tunable-default-whole", "id": "base:a", "tunable": "test:a", "value": 1 }]
            """);
        var before = Load();
        WriteDefs("base", """
            [{ "type": "engine:tunable-default-fixed", "id": "base:a", "tunable": "test:a", "value": 1 }]
            """);
        var after = Load();

        var refusals = ReloadLimits.RefusalsForContent(before, CompiledRules.None(), after, CompiledRules.None());

        Assert.Multiple(() =>
        {
            Assert.That(before.Get<object>(0).GetType(), Is.Not.EqualTo(after.Get<object>(0).GetType()));
            Assert.That(refusals.Select(refusal => refusal.Reason),
                Does.Contain(new NamespacedId(ContentReloads.DefTypesChanged)));
            var refusal = refusals.Single(item => item.Reason == new NamespacedId(ContentReloads.DefTypesChanged));
            Assert.That(refusal.Ids, Is.EqualTo(FirstId));
            Assert.That(refusal.Message, Does.Contain("base:a").And.Contain("runtime type"));
        });
    }

    private void WritePack(string name, string dependencies)
    {
        Directory.CreateDirectory(Path.Combine(_folder.FullName, name, "defs"));
        File.WriteAllText(Path.Combine(_folder.FullName, name, PackManifest.FileName),
            $$"""{ "id": "{{name}}", "version": "1.0.0", "gameVersions": "(,)", "dependencies": {{dependencies}} }""");
    }

    private void WriteDefs(string pack, string text) =>
        File.WriteAllText(Path.Combine(_folder.FullName, pack, "defs", "values.json"), text);

    private DefDatabase Load()
    {
        using var packs = PackSet.Open([Path.Combine(_folder.FullName, "base"), Path.Combine(_folder.FullName, "mod")]);
        IModule[] modules = [new EngineDefsModule()];
        var loaded = ContentLoad.Of(packs, ModuleDefTypes.Of(modules), ModuleRuleValues.Of(modules));
        Assert.That(loaded.Errors, Is.Empty);
        return loaded.Database!;
    }
}
