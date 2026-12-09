// SPDX-License-Identifier: AGPL-3.0-only

using SDL;

namespace Economicon.Render;

/// <summary>How one GPU backend takes a shader: the compiled file's extension, SDL's format and the entry point.</summary>
internal sealed record ShaderForm(string FileExtension, SDL_GPUShaderFormat Format, string EntryPoint)
{
    /// <summary>The form one of SDL's GPU backends takes, or null for a backend no shader is compiled for.</summary>
    public static ShaderForm? Of(string gpuBackend) => gpuBackend switch
    {
        "direct3d12" => new("dxil", SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_DXIL, "main"),
        "vulkan" => new("spv", SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_SPIRV, "main"),

        // Metal allows no function called main, so the translation to Metal's language renames it.
        "metal" => new("msl", SDL_GPUShaderFormat.SDL_GPU_SHADERFORMAT_MSL, "main0"),
        _ => null,
    };
}
