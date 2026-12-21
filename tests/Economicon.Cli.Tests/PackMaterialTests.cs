// SPDX-License-Identifier: AGPL-3.0-only

using Economicon.Content;
using Economicon.Core;
using Economicon.Render;
using Economicon.Sim;
using NUnit.Framework;

namespace Economicon.Cli.Tests;

[NonParallelizable]
public class PackMaterialTests
{
    private string _folder = string.Empty;

    [SetUp]
    public void CreatePack()
    {
        _folder = Directory.CreateTempSubdirectory("economicon-material-").FullName;
        Directory.CreateDirectory(Path.Combine(_folder, "defs"));
        File.WriteAllText(Path.Combine(_folder, PackManifest.FileName),
            """{"id":"paint","version":"1.0.0","gameVersions":"(,)"}""");
    }

    [TearDown]
    public void RemovePack() => Directory.Delete(_folder, recursive: true);

    [TestCase("""{ "shader":"engine:absent","colour":[1,2,3,255],"opacity":1 }""", "shader")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255],"opacity":1,"shine":1 }""", "shine")]
    [TestCase("""{ "shader":"engine:mesh","colour":false,"opacity":1 }""", "colour")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255] }""", "opacity")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255],"opacity":1.1 }""", "opacity")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,256],"opacity":1 }""", "colour")]
    [TestCase("""{ "shader":"engine:mesh-textured","colour":[1,2,3,255],"opacity":1 }""", "texture")]
    [TestCase("""{ "shader":"engine:mesh-textured","colour":[1,2,3,255],"opacity":1,"texture":"bad" }""", "texture")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255],"opacity":1,"texture":"paint:a" }""", "texture")]
    public void InvalidMaterial_NamesItsSource(string fields, string parameter)
    {
        using var packs = Open(fields);
        var load = Load(packs, new PackMaterials());
        Assert.That(load.Ok, Is.False);
        var error = load.Errors.First();
        Assert.That(error.Ids, Is.EqualTo(new[] { "engine:material", "paint:brick", parameter }));
        Assert.That(error.Where.Pack, Is.EqualTo("paint"));
        Assert.That(error.Where.Path, Is.EqualTo("defs/material.json"));
        Assert.That(error.Where.Line, Is.EqualTo(2));
    }

    private PackSet Open(string fields)
    {
        File.WriteAllText(Path.Combine(_folder, "defs", "material.json"),
            $$$"""
            [
            {"type":"engine:material","id":"paint:brick","add":{{{fields}}}}
            ]
            """);
        return PackSet.Open([_folder]);
    }

    private static ContentLoad Load(PackSet packs, PackMaterials materials) =>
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
