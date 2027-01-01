// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>The colour format a bright scene and its bloom are drawn in.</summary>
internal static unsafe class SceneColour
{
    internal const SDL_GPUTextureFormat Light = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_R16G16B16A16_FLOAT;

    internal const string SceneName = "r16g16b16a16_float";

    internal delegate bool Offered(SDL_GPUTextureFormat format);

    /// <summary>Null on a device that cannot hold light brighter than white.</summary>
    internal static SDL_GPUTextureFormat? Choose(Offered offered) => offered(Light) ? Light : null;

    internal static Offered OfferedBy(App app) => format => SDL_GPUTextureSupportsFormat(
        app.Device,
        format,
        SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
        SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_COLOR_TARGET | SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER);
}
