// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

public abstract class PackMaterialFixture
{
    protected string Folder { get; private set; } = string.Empty;

    [SetUp]
    public void CreatePack()
    {
        Folder = Directory.CreateTempSubdirectory("economicon-material-").FullName;
        Directory.CreateDirectory(Path.Combine(Folder, "defs"));
        File.WriteAllText(Path.Combine(Folder, PackManifest.FileName),
            """{"id":"paint","version":"1.0.0","gameVersions":"(,)"}""");
    }

    [TearDown]
    public void RemovePack() => Directory.Delete(Folder, recursive: true);

    protected PackSet Open(string fields, string? patch = null, string? added = null)
    {
        File.WriteAllText(Path.Combine(Folder, "defs", "material.json"),
            $$$"""
            [
            {"type":"engine:material","id":"paint:brick","add":{{{fields}}}}
            ]
            """);
        if (patch is null)
        {
            return PackSet.Open([Folder]);
        }

        var mod = Path.Combine(Folder, "mod");
        Directory.CreateDirectory(Path.Combine(mod, "defs"));
        File.WriteAllText(Path.Combine(mod, PackManifest.FileName),
            """{"id":"mod","version":"1.0.0","gameVersions":"(,)","dependencies":["paint"]}""");
        File.WriteAllText(Path.Combine(mod, "defs", "change.json"),
            $$$"""
            [
            {"type":"engine:material","id":"paint:brick","patch":{{{patch}}}}
            ]
            """);
        if (added is not null)
        {
            File.WriteAllText(Path.Combine(mod, "defs", "added.json"),
                $$$"""[{"type":"engine:material","id":"mod:painted","add":{{{added}}}}]""");
        }

        return PackSet.Open([Folder, mod]);
    }

    protected static ContentLoad Load(PackSet packs, PackMaterials materials) =>
        ContentLoad.Of(packs, ModuleDefTypes.Of(new Module()), new RuleValueCatalogue([]), materials.Load);

    private sealed class Module : IModule
    {
        public NamespacedId Id => new("paint:module");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
        }

        public void RegisterDefTypes(DefTypeRegistry defTypes) =>
            defTypes.Add<MaterialDef>(PackMaterials.DefType, MaterialJson.Default);
    }
}
