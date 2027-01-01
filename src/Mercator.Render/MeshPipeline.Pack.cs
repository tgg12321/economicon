// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

internal sealed unsafe partial class MeshPipeline
{
    internal void Bind(SDL_GPURenderPass* pass) => SDL_BindGPUGraphicsPipeline(pass, _pipeline);

    internal static void PushView(SDL_GPUCommandBuffer* commands, in ShaderView seen)
    {
        fixed (ShaderView* rows = &seen)
        {
            SDL_PushGPUVertexUniformData(commands, 1, (nint)rows, (uint)sizeof(ShaderView));
            SDL_PushGPUFragmentUniformData(commands, 1, (nint)rows, (uint)sizeof(ShaderView));
        }
    }

    internal static void PushValues(
        SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, ref ShaderDraw draw, PackShader shader,
        ReadOnlySpan<nint> samplers)
    {
        fixed (ShaderDraw.Rows* rows = &draw.Values)
        {
            SDL_PushGPUVertexUniformData(commands, 0, (nint)rows, (uint)sizeof(ShaderDraw.Rows));
            SDL_PushGPUFragmentUniformData(commands, 0, (nint)rows, (uint)sizeof(ShaderDraw.Rows));
        }

        var sampling = shader.Sampling;
        if (sampling.Length == 0)
        {
            return;
        }

        var bindings = stackalloc SDL_GPUTextureSamplerBinding[ShaderInputs.MaxTextures];
        for (var at = 0; at < sampling.Length; at++)
        {
            var texture = draw.Textures[at]!;
            texture.ThrowIfDisposed();
            bindings[at] = new() { texture = texture.Handle, sampler = (SDL_GPUSampler*)samplers[sampling[at].Index] };
        }

        SDL_BindGPUFragmentSamplers(pass, 0, bindings, (uint)sampling.Length);
    }

    internal static void DrawPack(
        SDL_GPURenderPass* pass, MeshBuffer<MeshVertex> vertices, MeshBuffer<uint>? indices,
        MeshBuffer<MeshInstance> instances, uint first, uint count, MeshBuffer<Vector4>? extra)
    {
        var streams = stackalloc SDL_GPUBufferBinding[]
        {
            new() { buffer = vertices.Buffer },
            new() { buffer = instances.Buffer, offset = first * (uint)sizeof(MeshInstance) },
            new() { buffer = extra is null ? null : extra.Buffer },
        };
        SDL_BindGPUVertexBuffers(pass, 0, streams, extra is null ? 2u : 3u);
        if (indices is null)
        {
            SDL_DrawGPUPrimitives(pass, vertices.Count, count, 0, 0);
            return;
        }

        var elements = new SDL_GPUBufferBinding { buffer = indices.Buffer };
        SDL_BindGPUIndexBuffer(pass, &elements, SDL_GPUIndexElementSize.SDL_GPU_INDEXELEMENTSIZE_32BIT);
        SDL_DrawGPUIndexedPrimitives(pass, indices.Count, count, 0, 0, 0);
    }
}
