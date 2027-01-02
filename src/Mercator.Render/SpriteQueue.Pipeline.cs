// SPDX-License-Identifier: AGPL-3.0-only

using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

// The GPU objects a sprite queue draws through, all made once when the renderer is created: the engine's
// sprite pipeline for each kind of pass, a sampler for each filter, and the buffers a frame's sprite records
// are written into and read from.
internal sealed unsafe partial class SpriteQueue
{
    internal static SDL_GPUGraphicsPipeline* CreatePipeline(
        App app, SDL_GPUTextureFormat colour, SDL_GPUTextureFormat depth, bool scene, SDL_GPUSampleCount samples = default)
    {
        // A pipeline keeps what it needs of its shaders, so they are released once it is made.
        var vertex = GpuCommands.CreateShader(app, VertexShader, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, samplers: 0, uniformBuffers: 1);
        try
        {
            var fragment = GpuCommands.CreateShader(app, FragmentShader, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, samplers: 1, uniformBuffers: 0);
            try
            {
                return CreatePipeline(app, vertex, fragment, colour, depth, scene, samples);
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

    private static SDL_GPUGraphicsPipeline* CreatePipeline(
        App app, SDL_GPUShader* vertex, SDL_GPUShader* fragment, SDL_GPUTextureFormat colour,
        SDL_GPUTextureFormat depth, bool scene, SDL_GPUSampleCount samples)
    {
        var records = new SDL_GPUVertexBufferDescription
        {
            pitch = SpriteInstance.Bytes,
            input_rate = SDL_GPUVertexInputRate.SDL_GPU_VERTEXINPUTRATE_INSTANCE,
        };
        var attributes = stackalloc SDL_GPUVertexAttribute[]
        {
            new() { location = 0, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT4 },
            new() { location = 1, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT4, offset = SpriteInstance.TexCoordRectangleOffset },
            new()
            {
                location = 2,
                format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_UBYTE4_NORM,
                offset = SpriteInstance.TintOffset,
            },
        };
        var colourTarget = PremultipliedAlphaTarget(colour);
        var pipeline = new SDL_GPUGraphicsPipelineCreateInfo
        {
            multisample_state = new() { sample_count = samples },
            vertex_shader = vertex,
            fragment_shader = fragment,
            vertex_input_state = new()
            {
                vertex_buffer_descriptions = &records,
                num_vertex_buffers = 1,
                vertex_attributes = attributes,
                num_vertex_attributes = 3,
            },
            primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLESTRIP,
            depth_stencil_state = new()
            {
                enable_depth_test = scene,
                compare_op = SDL_GPUCompareOp.SDL_GPU_COMPAREOP_LESS_OR_EQUAL,
            },
            target_info = new()
            {
                color_target_descriptions = &colourTarget,
                num_color_targets = 1,
                has_depth_stencil_target = scene,
                depth_stencil_format = scene ? depth : default,
            },
        };
        var created = SDL_CreateGPUGraphicsPipeline(app.Device, &pipeline);
        return created is not null ? created : throw GpuCommands.Failure("create the sprite pipeline");
    }

    // Premultiplied alpha: result = source + destination * (1 - source alpha), on the colour and on the alpha
    // (work/m4-render-core/progress.md, T3).
    internal static SDL_GPUColorTargetDescription PremultipliedAlphaTarget(SDL_GPUTextureFormat format) => new()
    {
        format = format,
        blend_state = new()
        {
            enable_blend = true,
            src_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
            dst_color_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA,
            color_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD,
            src_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE,
            dst_alpha_blendfactor = SDL_GPUBlendFactor.SDL_GPU_BLENDFACTOR_ONE_MINUS_SRC_ALPHA,
            alpha_blend_op = SDL_GPUBlendOp.SDL_GPU_BLENDOP_ADD,
        },
    };

    private SDL_GPUSampler* CreateSampler(SamplerChoice choice)
    {
        const float EveryLevel = 1000;
        var filter = choice.Smooth ? SDL_GPUFilter.SDL_GPU_FILTER_LINEAR : SDL_GPUFilter.SDL_GPU_FILTER_NEAREST;
        var edges = choice.Repeats
            ? SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_REPEAT
            : SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE;
        var sampler = new SDL_GPUSamplerCreateInfo
        {
            min_filter = filter,
            mag_filter = filter,
            mipmap_mode = choice is { Smooth: true, Mipmaps: true }
                ? SDL_GPUSamplerMipmapMode.SDL_GPU_SAMPLERMIPMAPMODE_LINEAR
                : SDL_GPUSamplerMipmapMode.SDL_GPU_SAMPLERMIPMAPMODE_NEAREST,
            address_mode_u = edges,
            address_mode_v = edges,
            address_mode_w = edges,
            max_lod = choice.Mipmaps ? EveryLevel : 0,
        };
        var created = SDL_CreateGPUSampler(_app.Device, &sampler);
        return created is not null ? created : throw GpuCommands.Failure($"create the sampler {choice}");
    }

    // The staging buffer a frame's records are written into, and the vertex buffer the GPU reads them from.
    // Dispose releases whichever of the two was made.
    private void CreateInstanceBuffers(int spritesPerFrame)
    {
        var bytes = (uint)checked(spritesPerFrame * SpriteInstance.Bytes);
        var upload = new SDL_GPUTransferBufferCreateInfo
        {
            usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD,
            size = bytes,
        };
        _staging = SDL_CreateGPUTransferBuffer(_app.Device, &upload);
        if (_staging is null)
        {
            throw GpuCommands.Failure($"create a sprite staging buffer of {bytes} bytes");
        }

        var records = new SDL_GPUBufferCreateInfo
        {
            usage = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX,
            size = bytes,
        };
        _instances = SDL_CreateGPUBuffer(_app.Device, &records);
        if (_instances is null)
        {
            throw GpuCommands.Failure($"create a sprite buffer of {bytes} bytes");
        }
    }
}
