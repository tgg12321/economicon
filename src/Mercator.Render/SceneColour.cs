// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>The colour formats a bright scene and its bloom are drawn in.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly unsafe record struct SceneColour(SDL_GPUTextureFormat Scene, SDL_GPUTextureFormat Bloom)
{
    internal const SDL_GPUTextureFormat Light = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R16G16B16A16_FLOAT;
    internal const SDL_GPUTextureFormat SmallLight = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R11G11B10_UFLOAT;

    internal const string SceneName = "r16g16b16a16_float";

    internal delegate bool Offered(SDL_GPUTextureFormat format);

    /// <summary>Null on a device that cannot hold light brighter than white.</summary>
    internal static SceneColour? Choose(Offered offered) =>
        offered(Light) ? new SceneColour(Light, offered(SmallLight) ? SmallLight : Light) : null;

    internal static Offered OfferedBy(App app) => format => SDL_GPUTextureSupportsFormat(
        app.Device,
        format,
        SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
        SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER);
}
