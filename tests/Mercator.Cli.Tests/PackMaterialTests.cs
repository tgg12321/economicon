// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Render;
using NUnit.Framework;

namespace Mercator.Cli.Tests;

[NonParallelizable]
public class PackMaterialTests : PackMaterialFixture
{
    [TestCase("""{ "shader":"engine:absent","colour":[1,2,3,255],"opacity":1 }""", "shader")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255],"opacity":1,"shine":1 }""", "shine")]
    [TestCase("""{ "shader":"engine:mesh","colour":false,"opacity":1 }""", "colour")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255] }""", "opacity")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255],"opacity":1.1 }""", "opacity")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,256],"opacity":1 }""", "colour")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255],"opacity":1,"glow":{"strength":1001} }""", "glow")]
    [TestCase("""{ "shader":"engine:mesh-textured","colour":[1,2,3,255],"opacity":1 }""", "texture")]
    [TestCase("""{ "shader":"engine:mesh-textured","colour":[1,2,3,255],"opacity":1,"texture":"bad" }""", "texture")]
    [TestCase("""{ "shader":"engine:mesh","colour":[1,2,3,255],"opacity":1,"texture":"paint:a" }""", "texture")]
    [TestCase("""{ "shader":"engine:mesh-lit","colour":[1,2,3,255],"opacity":1,"texture":"paint:a" }""", "texture")]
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

    [TestCase("\"opacity\": -0.25", "opacity")]
    [TestCase("\"shader\": \"engine:mesh-textured\"", "texture")]
    public void InvalidPatch_NamesTheModField(string patch, string field)
    {
        using var packs = Open("""{"shader":"engine:mesh","colour":[1,2,3,255],"opacity":1}""", $$"""
            {
              {{patch}}
            }
            """);
        var error = Load(packs, new PackMaterials()).Errors.Single();
        Assert.That(error.Ids, Does.Contain("paint:brick").And.Contain(field));
        Assert.That(error.Where.Pack, Is.EqualTo("mod"));
        Assert.That(error.Where.Path, Is.EqualTo("defs/change.json"));
        Assert.That(error.Where.Line, Is.EqualTo(3));
    }
}
