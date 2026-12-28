// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Core;
using NUnit.Framework;

namespace Mercator.Render.Tests;

// One App at a time in a process, so this fixture never runs beside another.
[NonParallelizable]
public class LitMeshTests
{
    private static Rgba White => new(255, 255, 255, 255);

    private static Rgba Ambient => new(64, 64, 64, 255);

    [TestCase(0f, 0f, 0f, TestName = "ADirectionOfNoLength")]
    [TestCase(float.NaN, 0f, -1f, TestName = "ADirectionThatIsNotANumber")]
    [TestCase(0f, float.PositiveInfinity, -1f, TestName = "ADirectionWithoutEnd")]
    public void SceneLight_WithSuchADirectionToTheSun_SaysWhichPartIsAtFault(float x, float y, float z)
    {
        var light = new SceneLight(new Vector3(x, y, z), White, Ambient);

        var fault = Assert.Throws<ArgumentOutOfRangeException>(() => light.ThrowIfItCannotLightAScene("light"));

        Assert.That(fault!.Message, Does.Contain("towards the sun"));
    }

    [Test]
    public void SceneLight_WithADirectionOfAnyLength_IsAcceptedAndPointsTheSameWay()
    {
        var light = new SceneLight(new Vector3(0, 0, -7), White, Ambient);

        Assert.Multiple(() =>
        {
            Assert.DoesNotThrow(() => light.ThrowIfItCannotLightAScene("light"));
            Assert.That(light.UnitToTheSun, Is.EqualTo(new Vector3(0, 0, -1)));
        });
    }

    // A mod reaches the lit shader by name, so the catalogue lists it with the inputs a material def may give
    // it: a colour and an opacity, and no texture (questions.md, A1).
    [Test]
    public void ShaderListing_HoldsTheLitMeshShaderWithItsTypedParameters()
    {
        var shaders = new EngineShaders();

        Assert.Multiple(() =>
        {
            Assert.That(shaders.LitMesh, Is.EqualTo(new NamespacedId("engine:mesh-lit")));
            Assert.That(
                shaders.Resolve(shaders.LitMesh)!.Parameters,
                Is.EquivalentTo(new Dictionary<string, ShaderParameter>(StringComparer.Ordinal)
                {
                    ["colour"] = ShaderParameter.Colour,
                    ["opacity"] = ShaderParameter.Number,
                }));
            Assert.That(shaders.ForMesh(MeshMaterial.Lit(White, opacity: 1)).Id, Is.EqualTo(shaders.LitMesh));
            Assert.That(shaders.ToJson(), Does.Contain("engine:mesh-lit"));
        });
    }

    [Test]
    public void LitMaterial_IsLitAndCarriesNoTexture()
    {
        var material = MeshMaterial.Lit(White, opacity: 0.5f);

        Assert.Multiple(() =>
        {
            Assert.That(material.IsLit, Is.True);
            Assert.That(material.Texture, Is.Null);
            Assert.That(material.Opacity, Is.EqualTo(0.5f));
            Assert.That(new MeshMaterial(White, texture: null, opacity: 1).IsLit, Is.False);
        });
    }
}
