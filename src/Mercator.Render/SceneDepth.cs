// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>
/// Which depth format a renderer's scene pass draws against. The renderer asks its device once, when it is
/// created, and every scene pipeline and every target's depth texture takes the answer.
/// </summary>
internal static unsafe class SceneDepth
{
    /// <summary>
    /// A 32-bit float depth target, which keeps two surfaces a ten-thousandth of a planet's radius apart 37
    /// depth steps apart at 4 radii, where a 16-bit one rounds them to the same value
    /// (work/lit-planets/progress.md, the T3 decision record).
    /// </summary>
    internal const SDL_GPUTextureFormat Precise = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_D32_FLOAT;

    /// <summary>
    /// The one depth format SDL guarantees as a depth-stencil target on every backend. SDL guarantees only
    /// one of D24_UNORM and D32_FLOAT besides it, so <see cref="Precise"/> has to be asked for.
    /// </summary>
    internal const SDL_GPUTextureFormat Everywhere = SDL_GPUTextureFormat.SDL_GPU_TEXTUREFORMAT_D16_UNORM;

    /// <summary>Whether a GPU device takes that format as a 2D depth-stencil target.</summary>
    internal delegate bool Offered(SDL_GPUTextureFormat format);

    internal static SDL_GPUTextureFormat Choose(Offered offered) => offered(Precise) ? Precise : Everywhere;

    internal static Offered OfferedBy(App app) => format => SDL_GPUTextureSupportsFormat(
        app.Device,
        format,
        SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
        SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET);

    /// <summary>The format in SDL's own words, for the log and the frame report.</summary>
    internal static string Name(SDL_GPUTextureFormat format) => format == Precise ? "d32_float" : "d16_unorm";
}
