// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

internal sealed unsafe partial class MeshPipeline
{
    internal void DrawPack(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass,
        MeshBuffer<MeshVertex> vertices, MeshBuffer<uint>? indices, MeshBuffer<MeshInstance> instances,
        uint first, ref ShaderDraw draw, in ShaderView view, Vector4 tint, uint samplers, SDL_GPUSampler* sampler,
        MeshBuffer<Vector4>? extra = null)
    {
        var streams = stackalloc SDL_GPUBufferBinding[]
        {
            new() { buffer = vertices.Buffer },
            new() { buffer = instances.Buffer, offset = first * (uint)sizeof(MeshInstance) },
            new() { buffer = extra is null ? null : extra.Buffer },
        };
        var engine = new ShaderConstants(view, draw.Model, tint);
        SDL_BindGPUGraphicsPipeline(pass, _pipeline);
        SDL_BindGPUVertexBuffers(pass, 0, streams, extra is null ? 2u : 3u);
        fixed (ShaderDraw.Rows* values = &draw.Values)
        {
            SDL_PushGPUVertexUniformData(commands, 0, (nint)values, (uint)sizeof(ShaderDraw.Rows));
            SDL_PushGPUFragmentUniformData(commands, 0, (nint)values, (uint)sizeof(ShaderDraw.Rows));
        }

        SDL_PushGPUVertexUniformData(commands, 1, (nint)(&engine), (uint)sizeof(ShaderConstants));
        SDL_PushGPUFragmentUniformData(commands, 1, (nint)(&engine), (uint)sizeof(ShaderConstants));
        if (samplers > 0)
        {
            var bindings = stackalloc SDL_GPUTextureSamplerBinding[ShaderInputs.MaxTextures];
            for (var i = 0; i < samplers; i++)
            {
                var texture = draw.Textures[i]!;
                texture.ThrowIfDisposed();
                bindings[i] = new() { texture = texture.Handle, sampler = sampler };
            }

            SDL_BindGPUFragmentSamplers(pass, 0, bindings, samplers);
        }

        if (indices is null)
        {
            SDL_DrawGPUPrimitives(pass, 3, 1, 0, 0);
            return;
        }

        var elements = new SDL_GPUBufferBinding { buffer = indices.Buffer };
        SDL_BindGPUIndexBuffer(pass, &elements, SDL_GPUIndexElementSize.SDL_GPU_INDEXELEMENTSIZE_32BIT);
        SDL_DrawGPUIndexedPrimitives(pass, indices.Count, 1, 0, 0, 0);
    }
}
