// SPDX-License-Identifier: AGPL-3.0-only

namespace Economicon.Render;

/// <summary>
/// The engine's shaders as each GPU backend takes them. They are compiled from HLSL when the engine is built
/// and travel inside this assembly: nothing compiles a shader while a game runs.
/// </summary>
public static class CompiledShader
{
    /// <summary>The compiled form of a shader, such as "TexturedQuad.vert", for one of SDL's GPU backends.</summary>
    /// <exception cref="NotSupportedException">The shader has no compiled form for that backend.</exception>
    public static byte[] Load(string shader, string gpuBackend) => Load(shader, gpuBackend, out _);

    internal static byte[] Load(string shader, string gpuBackend, out ShaderForm form)
    {
        ArgumentNullException.ThrowIfNull(shader);
        ArgumentNullException.ThrowIfNull(gpuBackend);

        form = ShaderForm.Of(gpuBackend) ?? throw NoCompiledForm(shader, gpuBackend);
        using var compiled =
            typeof(CompiledShader).Assembly.GetManifestResourceStream($"{shader}.{form.FileExtension}")
            ?? throw NoCompiledForm(shader, gpuBackend);

        var code = new byte[compiled.Length];
        compiled.ReadExactly(code);
        return code;
    }

    private static NotSupportedException NoCompiledForm(string shader, string gpuBackend) =>
        new($"The shader '{shader}' has no compiled form for the GPU backend '{gpuBackend}'.");
}
