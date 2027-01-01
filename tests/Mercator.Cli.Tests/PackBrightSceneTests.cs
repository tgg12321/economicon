// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Content;
using Mercator.Core;
using Mercator.Render;
using Mercator.Sim;
using NUnit.Framework;

namespace Mercator.Cli.Tests;

public class PackBrightSceneTests
{
    private const string Shipped =
        """{"exposure":1,"bloomThreshold":1,"bloomStrength":0.5,"bloomWidth":0.25,"coarseBloom":false}""";

    private static readonly NamespacedId Dusk = new("sky:dusk");

    private string _folder = string.Empty;

    [SetUp]
    public void CreateTheFolder() => _folder = Directory.CreateTempSubdirectory("mercator-bright-scene-").FullName;

    [TearDown]
    public void RemoveTheFolder() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void Load_OfAPackAndAModThatPatchesIt_GivesTheSceneTheModLeft()
    {
        var scenes = new PackBrightScenes();
        var load = Load(scenes, Shipped, """{"bloomStrength":2,"coarseBloom":true}""");

        Assert.Multiple(() =>
        {
            Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));
            Assert.That(scenes.TryResolve(Dusk, out var scene), Is.True);
            Assert.That(scene, Is.EqualTo(new BrightScene(1, 1, 2, 0.25f) { CoarseBloom = true }));
            Assert.That(scenes.TryResolve(new NamespacedId("sky:noon"), out _), Is.False);
        });
    }

    [TestCase("""{"exposure":0}""", "exposure")]
    [TestCase("""{"bloomThreshold":-1}""", "bloomThreshold")]
    [TestCase("""{"bloomStrength":-0.5}""", "bloomStrength")]
    [TestCase("""{"bloomWidth":1.5}""", "bloomWidth")]
    public void Load_OfAPatchNothingCanBeDrawnWith_NamesTheModAndTheField(string patch, string field)
    {
        var scenes = new PackBrightScenes();
        var error = Load(scenes, Shipped, patch).Errors.Single();

        Assert.Multiple(() =>
        {
            Assert.That(error.Ids, Is.EqualTo(new[] { "engine:bright-scene", "sky:dusk", field }));
            Assert.That(error.Where.Pack, Is.EqualTo("mod"));
            Assert.That(error.Where.Path, Is.EqualTo("defs/scene.json"));
            Assert.That(scenes.TryResolve(Dusk, out _), Is.False);
        });
    }

    private ContentLoad Load(PackBrightScenes scenes, string shipped, string patch)
    {
        var sky = Pack("sky", """{"id":"sky","version":"1.0.0","gameVersions":"(,)"}""", "add", shipped);
        var mod = Pack(
            "mod", """{"id":"mod","version":"1.0.0","gameVersions":"(,)","dependencies":["sky"]}""", "patch", patch);
        using var packs = PackSet.Open([sky, mod]);
        return ContentLoad.Of(packs, ModuleDefTypes.Of(new Module()), new RuleValueCatalogue([]), scenes.Load);
    }

    private string Pack(string name, string manifest, string verb, string fields)
    {
        var pack = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.Combine(pack, "defs"));
        File.WriteAllText(Path.Combine(pack, PackManifest.FileName), manifest);
        File.WriteAllText(
            Path.Combine(pack, "defs", "scene.json"),
            $$"""[{"type":"engine:bright-scene","id":"sky:dusk","{{verb}}":{{fields}}}]""");
        return pack;
    }

    private sealed class Module : IModule
    {
        public NamespacedId Id => new("sky:module");

        public ModuleVersion Version => new(1, 0, 0);

        public IReadOnlyList<NamespacedId> DependsOn => [];

        public void Register(ModuleBuilder builder)
        {
        }

        public void RegisterDefTypes(DefTypeRegistry defTypes) =>
            defTypes.Add<BrightSceneDef>(PackBrightScenes.DefType, BrightSceneJson.Default);
    }
}
