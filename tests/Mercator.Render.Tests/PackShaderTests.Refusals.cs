// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Mercator.Render.Tests;

public sealed partial class PackShaderTests
{
    [TestCase("extra", "\"float3\"")]
    [TestCase("vertex", """{"msl":"../outside"}""")]
    [TestCase("fragment", """{"spv":"missing"}""")]
    [TestCase("layout", "42")]
    [TestCase("vertex", """{"dxil":"","spv":"","msl":""}""")]
    [TestCase("fragment", """{"dxil":"","spv":"","msl":""}""")]
    [TestCase("vertex", """{"dxil":"../escape","spv":"../escape","msl":"../escape"}""")]
    [TestCase("fragment", """{"dxil":"missing","spv":"missing","msl":"missing"}""")]
    [TestCase("defaults", """{"numbers":[{"name":"amount","value":true}]}""")]
    [TestCase("defaults", """{"numbers":[{"name":"amount"}]}""")]
    [TestCase("defaults", """{"colours":[{"name":"paint","value":[256,0,0,255]}]}""")]
    [TestCase("defaults", """{"numbers":[{"name":"","value":1}]}""")]
    [TestCase("defaults", """{"textures":[{"name":"mask","value":"bad"}]}""")]
    [TestCase("defaults", """{"textures":[{"name":"mask","value":"base:absent"}]}""")]
    [TestCase("defaults", """{"colours":[{"name":"x","value":[0,0,0,0]}],"numbers":[{"name":"x","value":1}]}""")]
    public void Patch_RefusesAtTheFieldWrittenByTheMod(string field, string value)
    {
        using var packs = Open(Shader(), mod: "\"patch\":{\"" + field + "\":" + value + "}");
        Refused(packs, "mod", "defs/change.json", field);
    }

    [TestCase("vertex", "vert")]
    [TestCase("fragment", "frag")]
    public void Replace_MissingBackendFormNamesTheMod(string field, string stage)
    {
        var replacement = Shader().Replace(Forms("Mesh." + stage), "{}", StringComparison.Ordinal);
        using var packs = Open(Shader(), mod: "\"replace\":" + replacement);
        Refused(packs, "mod", "defs/change.json", field);
    }

    [TestCase("numbers", "1", 9)]
    [TestCase("colours", "[0,0,0,0]", 9)]
    [TestCase("textures", "\"base:mask\"", 17)]
    public void TooManyInputs_RefusesTheList(string field, string value, int count)
    {
        var entries = Enumerable.Range(0, count).Select(i => $$$"""{"name":"item{{{i}}}","value":{{{value}}}}""");
        var defaults = $$$"""{"{{{field}}}":[{{{string.Join(',', entries)}}}]}""";
        using var packs = Open(Shader(defaults));
        Refused(packs, "base", "defs/surface.json", "defaults." + field);
    }

    [TestCase("power", "colours", "[1,2,3,4]")]
    [TestCase("unknown", "numbers", "1")]
    public void Override_RefusesWrongTypeOrUnknownName(string name, string group, string value)
    {
        using var packs = Open(Shader(), $$$"""{"{{{group}}}":[{"name":"{{{name}}}","value":{{{value}}}}]}""");
        Refused(packs, "base", "defs/surface.json", "values." + group);
    }

    [Test]
    public void SwappedStages_RejectsVertexCodeInFragment()
    {
        using var packs = Open(Shader().Replace("Mesh.frag", "Mesh.vert", StringComparison.Ordinal));
        Refused(packs, "base", "defs/surface.json", "fragment.");
    }

    [TestCase(0)]
    [TestCase(64)]
    [TestCase(1048577)]
    public void BadCode_RefusesTheFormBeforeDrawing(int bytes)
    {
        foreach (var file in Directory.EnumerateFiles(_folder, "Mesh.frag.*"))
        {
            File.WriteAllBytes(file, new byte[bytes]);
        }

        using var packs = Open(Shader());
        Refused(packs, "base", "defs/surface.json", "fragment.");
    }

    private static void Refused(Mercator.Content.PackSet packs, string pack, string path, string field)
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, 0, LogLevel.Information);
        using var renderer = new Renderer(app, new RendererSettings(2, 4, 16384), log);
        var load = Load(packs, new PackMaterials(), renderer);
        Assert.That(load.Ok, Is.False);
        var fault = load.Errors[0];
        Assert.That(fault.Where.Pack, Is.EqualTo(pack), fault.ToString());
        Assert.That(fault.Where.Path, Is.EqualTo(path));
        Assert.That(fault.Where.Line, Is.Positive);
        Assert.That(fault.Ids.Last(), Does.StartWith(field));
        using var report = Report(renderer);
        var error = report.RootElement.GetProperty("shaderRefusals")[0];
        Assert.That(error.GetProperty("message").GetString(), Is.EqualTo(fault.Message));
        Assert.That(report.RootElement.GetProperty("shaders").GetArrayLength(), Is.Zero);
    }
}
