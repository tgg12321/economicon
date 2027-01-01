// SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.Json.Serialization;
using Mercator.Content;
using Mercator.Core;
using Mercator.Platform;
using Mercator.Sim;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

[NonParallelizable]
public sealed partial class PackShaderTests
{
    private string _root = null!;
    private string _folder = null!;
    private const string White = """{"name":"paint","value":[255,255,255,255]}""";
    private const string Blue = """{"name":"paint","value":[0,0,255,255]}""";
    private const string Defaults = $$"""{"colours":[{{White}}],"numbers":[{"name":"power","value":1}]}""";
    private static readonly NamespacedId Surface = new("base:surface");

    [SetUp]
    public void WritePack()
    {
        _root = Directory.CreateTempSubdirectory("mercator-shaders-").FullName;
        _folder = Path.Combine(_root, "base");
        Directory.CreateDirectory(Path.Combine(_folder, "defs"));
        File.WriteAllText(Path.Combine(_folder, PackManifest.FileName),
            """{"id":"base","version":"1.0.0","gameVersions":"(,)"}""");
        CopyStages("Mesh");
    }

    [TearDown]
    public void RemovePack() => Directory.Delete(_root, recursive: true);

    private void CopyProbe(string file)
    {
        foreach (var form in new[] { "dxil", "spv", "msl" })
        {
            using var compiled = typeof(PackShaderTests).Assembly.GetManifestResourceStream($"{file}.{form}")!;
            using var copy = File.Create(Path.Combine(_folder, $"{file}.{form}"));
            compiled.CopyTo(copy);
        }
    }

    private void CopyStages(string name)
    {
        foreach (var backend in new[] { "direct3d12", "vulkan", "metal" })
        {
            foreach (var stage in new[] { "vert", "frag" })
            {
                var bytes = CompiledShader.Load($"{name}.{stage}", backend, out var form);
                File.WriteAllBytes(Path.Combine(_folder, $"{name}.{stage}.{form.FileExtension}"), bytes);
            }
        }
    }

    private static string Forms(string stem) =>
        $$"""{"dxil":"{{stem}}.dxil","spv":"{{stem}}.spv","msl":"{{stem}}.msl"}""";

    private static string Shader(string defaults = Defaults, string name = "Mesh") => $$"""
        {"layout":1,"vertex":{{Forms(name + ".vert")}},"fragment":{{Forms(name + ".frag")}},"defaults":{{defaults}}}
        """;

    private PackSet Open(string shader, string overrides = "{}", string? mod = null)
    {
        File.WriteAllText(Path.Combine(_folder, "defs", "surface.json"), $$$"""
            [
            {"type":"engine:shader","id":"base:ink","add":{{{shader}}}},
            {"type":"engine:material","id":"base:surface","shader":"base:ink","colour":[255,255,255,255],
             "opacity":1,"values":{{{overrides}}}}
            ]
            """);
        if (mod is null)
        {
            return PackSet.Open([_folder]);
        }

        var folder = Path.Combine(_root, "mod");
        Directory.CreateDirectory(Path.Combine(folder, "defs"));
        File.WriteAllText(Path.Combine(folder, PackManifest.FileName),
            """{"id":"mod","version":"1.0.0","gameVersions":"(,)","dependencies":["base"]}""");
        File.WriteAllText(Path.Combine(folder, "defs", "change.json"),
            $$$"""[{"type":"engine:shader","id":"base:ink",{{{mod}}}}]""");
        return PackSet.Open([_folder, folder]);
    }

    private static ContentLoad Load(PackSet packs, PackMaterials materials, Renderer renderer) =>
        materials.LoadWithShaders(packs, ModuleDefTypes.Of(new Module()), new RuleValueCatalogue([]), renderer);

    private sealed class Module : IModule
    {
        public NamespacedId Id => new("base:module");
        public ModuleVersion Version => new(1, 0, 0);
        public IReadOnlyList<NamespacedId> DependsOn => [];
        public void Register(ModuleBuilder builder)
        {
        }

        public void RegisterDefTypes(DefTypeRegistry defTypes)
        {
            defTypes.Add<ShaderDef>(ShaderDef.DefType, ShaderJson.Default);
            defTypes.Add<MaterialDef>(PackMaterials.DefType, ShaderJson.Default);
        }
    }

    [Test]
    public void Replace_ReportsWinningPackAndDefaults()
    {
        using var packs = Open(Shader(), mod: "\"replace\":" + Shader($$"""{"colours":[{{Blue}}]}"""));
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log);
        var materials = new PackMaterials();
        var load = Load(packs, materials, renderer);
        Assert.That(load.Ok, Is.True, string.Join(", ", load.Errors));
        materials.Prepare(renderer);
        Assert.That(materials.TryResolve(Surface, out var material), Is.True);
        Assert.That(new EngineShaders().ForMesh(material).Id.ToString(), Is.EqualTo("base:ink"));
        using var report = Report(renderer);
        var shader = report.RootElement.GetProperty("shaders")[0];
        Assert.That(shader.GetProperty("pack").GetString(), Is.EqualTo("mod"));
        Assert.That(shader.GetProperty("id").GetString(), Is.EqualTo("base:ink"));
        Assert.That(shader.GetProperty("defaults").GetProperty("colours")[0].GetProperty("value").GetRawText(),
            Is.EqualTo("[0,0,255,255]"));
    }

    private static JsonDocument Report(Renderer renderer)
    {
        using var target = renderer.CreateOffscreenTarget(8, 8);
        renderer.BeginFrame(target, default, 1);
        var json = renderer.EndFrame().ToJson();
        TestContext.Out.WriteLine(json);
        return JsonDocument.Parse(json);
    }

    [JsonSerializable(typeof(ShaderDef))]
    [JsonSerializable(typeof(MaterialDef))]
    private sealed partial class ShaderJson : JsonSerializerContext;
}
