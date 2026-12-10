// SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using NUnit.Framework;

namespace Economicon.Render.Tests;

// No GPU device is needed: the compiled forms travel inside Economicon.Render.
public class CompiledShaderTests
{
    // Each form is told by how it begins: a DXIL container, SPIR-V's magic number (bytes 03 02 23 07) and
    // Metal's source text. A form filed under another backend's name cannot pass.
    [TestCase("TexturedQuad.vert", "direct3d12", "DXBC")]
    [TestCase("TexturedQuad.frag", "direct3d12", "DXBC")]
    [TestCase("TexturedQuad.vert", "vulkan", "\u0003\u0002#\u0007")]
    [TestCase("TexturedQuad.frag", "vulkan", "\u0003\u0002#\u0007")]
    [TestCase("TexturedQuad.vert", "metal", "#include <metal_stdlib>")]
    [TestCase("TexturedQuad.frag", "metal", "#include <metal_stdlib>")]
    public void Load_OfAShaderForABackend_GivesTheFormThatBackendTakes(string shader, string gpuBackend, string start)
    {
        var code = CompiledShader.Load(shader, gpuBackend);

        Assert.That(code, Has.Length.GreaterThan(start.Length));
        Assert.That(Encoding.Latin1.GetString(code, 0, start.Length), Is.EqualTo(start));
    }

    [TestCase("TexturedQuad.vert", "opengl")]
    [TestCase("NoSuchShader.frag", "vulkan")]
    public void Load_WhereNoCompiledFormExists_ThrowsNamingTheBackendAndTheShader(string shader, string gpuBackend)
    {
        Assert.That(
            () => CompiledShader.Load(shader, gpuBackend),
            Throws.InstanceOf<NotSupportedException>()
                .With.Message.Contains(shader).And.Message.Contains(gpuBackend));
    }
}
