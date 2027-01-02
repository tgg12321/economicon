// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

internal sealed unsafe partial class MeshPipeline : IDisposable
{
    private readonly App _app;
    private readonly SDL_GPUTextureFormat _colourFormat;
    private readonly SDL_GPUTextureFormat _depthFormat;
    private readonly MeshShading _shading;
    private SDL_GPUGraphicsPipeline* _pipeline;

    internal MeshPipeline(
        App app, SDL_GPUTextureFormat colourFormat, SDL_GPUTextureFormat depthFormat, MeshShading shading, bool opaque,
        SDL_GPUSampleCount samples = default, PackShader? program = null)
    {
        _app = app;
        _colourFormat = colourFormat;
        _depthFormat = depthFormat;
        _shading = shading;
        var name = shading switch
        {
            MeshShading.Pack => program!.Description.Id.ToString(),
            MeshShading.Textured => "MeshTextured",
            MeshShading.Lit => "MeshLit",
            _ => "Mesh",
        };
        // The lit vertex shader reads per-cell records from two graphics storage buffers - the set that
        // shades the surface and the set it is blended to - and takes the fraction between them in a uniform
        // buffer of its own (progress.md, T1's and T6's decision records).
        var vertex = GpuCommands.CreateShader(
            app, name + ".vert", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 0,
            program is not null ? 2u : shading == MeshShading.Lit ? 1u : 0u,
            storageBuffers: shading == MeshShading.Lit ? 2u : 0u, supplied: program?.Vertex);
        try
        {
            // The lit shader takes the material's colour and the pass's light in two buffers of their own.
            var fragment = GpuCommands.CreateShader(app, name + ".frag",
                SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT,
                (uint?)program?.Sampling.Length ?? (shading == MeshShading.Textured ? 1u : 0u),
                shading is MeshShading.Lit or MeshShading.Pack ? 2u : 1u, supplied: program?.Fragment);
            try
            {
                _pipeline = Create(vertex, fragment, opaque, program?.ExtraRows ?? 0, samples);
            }
            finally
            {
                SDL_ReleaseGPUShader(app.Device, fragment);
            }
        }
        finally
        {
            SDL_ReleaseGPUShader(app.Device, vertex);
        }
    }

    private SDL_GPUGraphicsPipeline* Create(SDL_GPUShader* vertex, SDL_GPUShader* fragment, bool opaque, int extraRows, SDL_GPUSampleCount samples)
    {
        var streams = stackalloc SDL_GPUVertexBufferDescription[]
        {
            new() { pitch = (uint)sizeof(MeshVertex) },
            new()
            {
                slot = 1,
                pitch = (uint)sizeof(MeshInstance),
                input_rate = SDL_GPUVertexInputRate.SDL_GPU_VERTEXINPUTRATE_INSTANCE,
            },
            new() { slot = 2, pitch = (uint)(extraRows * sizeof(Vector4)) },
        };
        var attributes = stackalloc SDL_GPUVertexAttribute[AttributesAtMost];
        var described = DescribeAttributes(attributes, _shading, extraRows);
        var target = SpriteQueue.PremultipliedAlphaTarget(_colourFormat);
        var info = new SDL_GPUGraphicsPipelineCreateInfo
        {
            multisample_state = new() { sample_count = samples },
            vertex_shader = vertex,
            fragment_shader = fragment,
            vertex_input_state = new()
            {
                vertex_buffer_descriptions = streams,
                num_vertex_buffers = extraRows > 0 ? 3u : 2u,
                vertex_attributes = attributes,
                num_vertex_attributes = described,
            },
            primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
            depth_stencil_state = new()
            {
                enable_depth_test = true,
                enable_depth_write = opaque,
                compare_op = SDL_GPUCompareOp.SDL_GPU_COMPAREOP_LESS_OR_EQUAL,
            },
            target_info = new()
            {
                color_target_descriptions = &target,
                num_color_targets = 1,
                has_depth_stencil_target = true,
                depth_stencil_format = _depthFormat,
            },
        };
        var pipeline = SDL_CreateGPUGraphicsPipeline(_app.Device, &info);
        return pipeline is not null ? pipeline : throw GpuCommands.Failure("create the mesh pipeline");
    }

    private const int LitAttributes = 11;
    private const int AttributesAtMost = 13 + ShaderInputs.MaxExtraRows;

    /// <summary>Writes the attributes that variant's shaders read, and says how many that was.</summary>
    private static uint DescribeAttributes(SDL_GPUVertexAttribute* attributes, MeshShading shading, int extraRows)
    {
        attributes[0] = new() { format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3 };
        for (uint i = 0; i < 5; i++)
        {
            attributes[i + 1] = new()
            {
                buffer_slot = 1,
                location = i + 1,
                offset = i * (uint)sizeof(Vector4),
                format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT4,
            };
        }

        switch (shading)
        {
            case MeshShading.Pack:
            case MeshShading.Textured:
                // The vertex's texture coordinates, which follow its position and its normal.
                attributes[6] = new()
                {
                    location = 6,
                    offset = 2 * (uint)sizeof(Vector3),
                    format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2,
                };
                if (shading == MeshShading.Textured)
                {
                    return 7;
                }

                return DescribePackAttributes(attributes, extraRows);

            case MeshShading.Lit:
                return DescribeTheLitAttributes(attributes);

            default:
                return 6;
        }
    }

    private static uint DescribePackAttributes(SDL_GPUVertexAttribute* attributes, int extraRows)
    {
        attributes[7] = new()
        {
            location = 7,
            offset = (uint)sizeof(Vector3),
            format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3,
        };
        attributes[8] = new()
        {
            location = 8,
            offset = (2 * (uint)sizeof(Vector3)) + (uint)sizeof(Vector2),
            format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_UINT,
        };
        for (uint row = 0; row < 4; row++)
        {
            attributes[row + 9] = new()
            {
                buffer_slot = 1,
                location = row + 10,
                offset = (5 * (uint)sizeof(Vector4)) + (row * (uint)sizeof(Vector3)),
                format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3,
            };
        }

        for (uint row = 0; row < extraRows; row++)
        {
            attributes[row + 13] = new()
            {
                location = row == 0 ? 9 : row + 13,
                buffer_slot = 2,
                offset = row * (uint)sizeof(Vector4),
                format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT4,
            };
        }

        return 13 + (uint)extraRows;
    }

    // What the lit variant reads beyond the position, the instance matrix and the tint: the vertex's own
    // normal, the three rows of the instance's model-to-world rotation, and the vertex's cell number.
    private static uint DescribeTheLitAttributes(SDL_GPUVertexAttribute* attributes)
    {
        attributes[6] = new()
        {
            location = 6,
            offset = (uint)sizeof(Vector3),
            format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3,
        };
        for (uint row = 0; row < 3; row++)
        {
            attributes[row + 7] = new()
            {
                buffer_slot = 1,
                location = row + 7,
                offset = (5 * (uint)sizeof(Vector4)) + (row * (uint)sizeof(Vector3)),
                format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT3,
            };
        }

        attributes[10] = new()
        {
            location = 10,
            offset = (2 * (uint)sizeof(Vector3)) + (uint)sizeof(Vector2),
            format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_UINT,
        };
        return LitAttributes;
    }

    internal void Draw(
        SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass,
        MeshBuffer<MeshVertex> vertices, MeshBuffer<uint> indices, MeshBuffer<MeshInstance> instances,
        uint first, uint count, Vector4 colour, SceneLightConstants light,
        MeshBuffer<PackedCellRecord>? cells = null, MeshBuffer<PackedCellRecord>? blendedWith = null,
        float blend = 0f, float glow = 1f, Texture? texture = null, SDL_GPUSampler* sampler = null)
    {
        var streams = stackalloc SDL_GPUBufferBinding[]
        {
            new() { buffer = vertices.Buffer },
            new() { buffer = instances.Buffer, offset = first * (uint)sizeof(MeshInstance) },
        };
        var elements = new SDL_GPUBufferBinding { buffer = indices.Buffer };
        SDL_BindGPUGraphicsPipeline(pass, _pipeline);
        if (texture is not null)
        {
            var picture = new SDL_GPUTextureSamplerBinding { texture = texture.Handle, sampler = sampler };
            SDL_BindGPUFragmentSamplers(pass, 0, &picture, 1);
        }

        SDL_PushGPUFragmentUniformData(commands, 0, (nint)(&colour), (uint)sizeof(Vector4));
        if (_shading == MeshShading.Lit)
        {
            SDL_PushGPUFragmentUniformData(commands, 1, (nint)(&light), (uint)sizeof(SceneLightConstants));

            // The lit shader always reads a record from each of the two sets and stands between them by this
            // fraction. A draw that is not blending is bound one set as both, and a draw with no record set
            // of its own the engine's single identity record, which leaves the surface exactly as the mesh
            // and the material describe it.
            var fraction = new Vector4(blend, glow, 0, 0);
            SDL_PushGPUVertexUniformData(commands, 0, (nint)(&fraction), (uint)sizeof(Vector4));
            var records = stackalloc SDL_GPUBuffer*[] { cells!.Buffer, blendedWith!.Buffer };
            SDL_BindGPUVertexStorageBuffers(pass, 0, records, 2);
        }

        SDL_BindGPUVertexBuffers(pass, 0, streams, 2);
        SDL_BindGPUIndexBuffer(pass, &elements, SDL_GPUIndexElementSize.SDL_GPU_INDEXELEMENTSIZE_32BIT);
        SDL_DrawGPUIndexedPrimitives(pass, indices.Count, count, 0, 0, 0);
    }

    public void Dispose()
    {
        if (_pipeline is not null)
        {
            SDL_ReleaseGPUGraphicsPipeline(_app.Device, _pipeline);
            _pipeline = null;
        }
    }
}
