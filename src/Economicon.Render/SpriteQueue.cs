// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Economicon.Platform;
using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

/// <summary>
/// The sprites one frame was given, and the GPU objects that draw them: the engine's sprite pipeline, a
/// sampler for each filter, and the buffers a frame's sprite records are written into. Everything is made
/// once, at the size whoever created the renderer asked for, so a frame allocates nothing.
/// </summary>
internal sealed unsafe class SpriteQueue : IDisposable
{
    // The passes of RenderPass, which a frame runs in the order they are declared.
    internal const int PassCount = (int)RenderPass.Ui + 1;

    private const string VertexShader = "Sprite.vert";
    private const string FragmentShader = "Sprite.frag";

    // Four corners of a triangle strip, taken from the vertex's own number in the shader.
    private const uint CornersPerSprite = 4;

    private readonly App _app;
    private readonly int _capacity;
    private readonly Submission[] _submissions;

    // The submissions' indices, gathered pass by pass, and where each pass's own run of them begins.
    private readonly int[] _order;
    private readonly int[] _passStarts = new int[PassCount + 1];

    private SDL_GPUGraphicsPipeline* _pipeline;
    private SDL_GPUSampler* _nearest;
    private SDL_GPUSampler* _linear;
    private SDL_GPUTransferBuffer* _staging;
    private SDL_GPUBuffer* _instances;
    private int _count;

    /// <summary>Creates the pipeline, the samplers and the buffers for a frame of at most that many sprites.</summary>
    /// <exception cref="PlatformException">SDL could not create one of them.</exception>
    /// <exception cref="NotSupportedException">The sprite shaders have no compiled form for the App's GPU backend.</exception>
    internal SpriteQueue(App app, int spritesPerFrame)
    {
        _app = app;
        _capacity = spritesPerFrame;
        _submissions = new Submission[spritesPerFrame];
        _order = new int[spritesPerFrame];

        try
        {
            _pipeline = CreatePipeline();
            _nearest = CreateSampler(SDL_GPUFilter.SDL_GPU_FILTER_NEAREST);
            _linear = CreateSampler(SDL_GPUFilter.SDL_GPU_FILTER_LINEAR);
            CreateInstanceBuffers(spritesPerFrame);
        }
        catch (PlatformException)
        {
            Dispose();
            throw;
        }
    }

    /// <summary>Takes one sprite for a pass. The caller has judged the pass, the texture and the sprite.</summary>
    /// <exception cref="InvalidOperationException">The frame already holds as many sprites as it can.</exception>
    internal void Add(RenderPass pass, Texture texture, Material material, in Sprite sprite)
    {
        if (_count == _capacity)
        {
            throw new InvalidOperationException(
                $"A frame of this renderer draws at most {_capacity} sprites, which it already holds.");
        }

        _submissions[_count++] = new Submission(pass, texture, material, sprite);
    }

    /// <summary>
    /// Gathers the frame's sprites pass by pass and sends their records to the GPU in that order, in one copy
    /// pass before any of the frame's drawing.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not map or upload the frame's sprite records.</exception>
    internal void Upload(SDL_GPUCommandBuffer* commands)
    {
        GatherByPass();
        if (_count == 0)
        {
            return;
        }

        // The frame before this one has finished on the GPU (the renderer waits for its fence), so nothing
        // reads these bytes and the buffer does not have to be cycled.
        var mapped = SDL_MapGPUTransferBuffer(_app.Device, _staging, cycle: false);
        if (mapped == 0)
        {
            throw GpuCommands.Failure("map the frame's sprite buffer");
        }

        var records = new Span<SpriteInstance>((void*)mapped, _count);
        for (var index = 0; index < _count; index++)
        {
            ref var submitted = ref _submissions[_order[index]];
            records[index] = SpriteInstance.Of(submitted.Sprite, submitted.Texture);
        }

        SDL_UnmapGPUTransferBuffer(_app.Device, _staging);

        var copy = SDL_BeginGPUCopyPass(commands);
        if (copy is null)
        {
            throw GpuCommands.Failure("begin the copy pass for the frame's sprites");
        }

        var source = new SDL_GPUTransferBufferLocation { transfer_buffer = _staging };
        var destination = new SDL_GPUBufferRegion
        {
            buffer = _instances,
            size = (uint)(_count * SpriteInstance.Bytes),
        };
        SDL_UploadToGPUBuffer(copy, &source, &destination, cycle: false);
        SDL_EndGPUCopyPass(copy);
    }

    /// <summary>
    /// Draws one pass's sprites, in the order they were given, as one draw call per run of sprites that share
    /// a texture and a material, and says what it drew for the frame's report.
    /// </summary>
    internal PassReport Draw(
        SDL_GPURenderPass* pass, SDL_GPUCommandBuffer* commands, RenderPass which, Vector4 worldToClip)
    {
        var first = _passStarts[(int)which];
        var end = _passStarts[(int)which + 1];
        if (first == end)
        {
            return new PassReport(which, DrawCalls: 0, Batches: 0, SpritesDrawn: 0);
        }

        SDL_BindGPUGraphicsPipeline(pass, _pipeline);
        SDL_PushGPUVertexUniformData(commands, slot_index: 0, (nint)(&worldToClip), (uint)sizeof(Vector4));

        var batches = 0;
        var batch = first;
        while (batch < end)
        {
            var batched = _submissions[_order[batch]];
            var after = batch + 1;
            while (after < end && SharesABatchWith(_submissions[_order[after]], batched))
            {
                after++;
            }

            DrawBatch(pass, batched, batch, after - batch);
            batch = after;
            batches++;
        }

        // One draw call per batch is the sprite path's own shape: every batch is a single instanced draw.
        return new PassReport(which, DrawCalls: batches, batches, SpritesDrawn: end - first);
    }

    /// <summary>Forgets the frame's sprites, so the next frame starts empty.</summary>
    internal void Reset() => _count = 0;

    public void Dispose()
    {
        if (_instances is not null)
        {
            SDL_ReleaseGPUBuffer(_app.Device, _instances);
            _instances = null;
        }

        if (_staging is not null)
        {
            SDL_ReleaseGPUTransferBuffer(_app.Device, _staging);
            _staging = null;
        }

        if (_linear is not null)
        {
            SDL_ReleaseGPUSampler(_app.Device, _linear);
            _linear = null;
        }

        if (_nearest is not null)
        {
            SDL_ReleaseGPUSampler(_app.Device, _nearest);
            _nearest = null;
        }

        if (_pipeline is not null)
        {
            SDL_ReleaseGPUGraphicsPipeline(_app.Device, _pipeline);
            _pipeline = null;
        }
    }

    private static bool SharesABatchWith(in Submission one, in Submission other) =>
        ReferenceEquals(one.Texture, other.Texture) && one.Material == other.Material;

    // Stable, and over four passes rather than a comparison sort: each pass's sprites keep the order they
    // were given in, which is what the renderer promises.
    private void GatherByPass()
    {
        _passStarts.AsSpan().Clear();
        for (var index = 0; index < _count; index++)
        {
            _passStarts[(int)_submissions[index].Pass + 1]++;
        }

        for (var pass = 1; pass <= PassCount; pass++)
        {
            _passStarts[pass] += _passStarts[pass - 1];
        }

        Span<int> next = stackalloc int[PassCount];
        for (var pass = 0; pass < PassCount; pass++)
        {
            next[pass] = _passStarts[pass];
        }

        for (var index = 0; index < _count; index++)
        {
            _order[next[(int)_submissions[index].Pass]++] = index;
        }
    }

    private void DrawBatch(SDL_GPURenderPass* pass, in Submission batched, int firstSprite, int sprites)
    {
        // A batch is where in the instance buffer the pass starts reading: T1 measured this against pushing
        // the first sprite's index as uniform data and chose the binding offset.
        var records = new SDL_GPUBufferBinding
        {
            buffer = _instances,
            offset = (uint)(firstSprite * SpriteInstance.Bytes),
        };
        SDL_BindGPUVertexBuffers(pass, first_slot: 0, &records, 1);

        var picture = new SDL_GPUTextureSamplerBinding
        {
            texture = batched.Texture.Handle,
            sampler = batched.Material.Filter == TextureFilter.Linear ? _linear : _nearest,
        };
        SDL_BindGPUFragmentSamplers(pass, first_slot: 0, &picture, 1);
        SDL_DrawGPUPrimitives(pass, CornersPerSprite, (uint)sprites, first_vertex: 0, first_instance: 0);
    }

    private SDL_GPUGraphicsPipeline* CreatePipeline()
    {
        // A pipeline keeps what it needs of its shaders, so they are released once it is made.
        var vertex = CreateShader(VertexShader, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, samplers: 0, uniformBuffers: 1);
        try
        {
            var fragment = CreateShader(FragmentShader, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, samplers: 1, uniformBuffers: 0);
            try
            {
                return CreatePipeline(vertex, fragment);
            }
            finally
            {
                SDL_ReleaseGPUShader(_app.Device, fragment);
            }
        }
        finally
        {
            SDL_ReleaseGPUShader(_app.Device, vertex);
        }
    }

    private SDL_GPUShader* CreateShader(string name, SDL_GPUShaderStage stage, uint samplers, uint uniformBuffers)
    {
        var code = CompiledShader.Load(name, _app.GpuBackend, out var form);
        fixed (byte* codeStart = code)
        fixed (byte* entryPoint = Encoding.UTF8.GetBytes(form.EntryPoint + '\0'))
        {
            var shader = new SDL_GPUShaderCreateInfo
            {
                code = codeStart,
                code_size = (nuint)code.Length,
                entrypoint = entryPoint,
                format = form.Format,
                stage = stage,
                num_samplers = samplers,
                num_uniform_buffers = uniformBuffers,
            };
            var created = SDL_CreateGPUShader(_app.Device, &shader);
            return created is not null ? created : throw GpuCommands.Failure($"create the shader {name}");
        }
    }

    private SDL_GPUGraphicsPipeline* CreatePipeline(SDL_GPUShader* vertex, SDL_GPUShader* fragment)
    {
        var records = new SDL_GPUVertexBufferDescription
        {
            pitch = SpriteInstance.Bytes,
            input_rate = SDL_GPUVertexInputRate.SDL_GPU_VERTEXINPUTRATE_INSTANCE,
        };
        var attributes = stackalloc SDL_GPUVertexAttribute[]
        {
            new() { location = 0, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT4 },
            new()
            {
                location = 1,
                format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT4,
                offset = SpriteInstance.TexCoordRectangleOffset,
            },
            new()
            {
                location = 2,
                format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_UBYTE4_NORM,
                offset = SpriteInstance.TintOffset,
            },
        };

        var colourTarget = PremultipliedAlphaTarget();
        var pipeline = new SDL_GPUGraphicsPipelineCreateInfo
        {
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
            target_info = new() { color_target_descriptions = &colourTarget, num_color_targets = 1 },
        };
        var created = SDL_CreateGPUGraphicsPipeline(_app.Device, &pipeline);
        return created is not null ? created : throw GpuCommands.Failure("create the sprite pipeline");
    }

    // Premultiplied alpha: result = source + destination * (1 - source alpha), on the colour and on the alpha
    // (work/m4-render-core/progress.md, T3).
    private static SDL_GPUColorTargetDescription PremultipliedAlphaTarget() => new()
    {
        format = OffscreenTarget.Format,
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

    private SDL_GPUSampler* CreateSampler(SDL_GPUFilter filter)
    {
        var sampler = new SDL_GPUSamplerCreateInfo
        {
            min_filter = filter,
            mag_filter = filter,
            mipmap_mode = SDL_GPUSamplerMipmapMode.SDL_GPU_SAMPLERMIPMAPMODE_NEAREST,
            address_mode_u = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE,
            address_mode_v = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE,
            address_mode_w = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE,
        };
        var created = SDL_CreateGPUSampler(_app.Device, &sampler);
        return created is not null ? created : throw GpuCommands.Failure($"create the sprite sampler for {filter}");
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

    /// <summary>One sprite as the frame was given it, before it is gathered into its pass.</summary>
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Submission(RenderPass Pass, Texture Texture, Material Material, Sprite Sprite);
}
