// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Economicon.Platform;
using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

/// <summary>
/// The sprites one frame was given, and the GPU objects that draw them: the engine's sprite pipeline, a
/// sampler for each filter, and the buffers a frame's sprite records are written into. Everything is made
/// once, at the size whoever created the renderer asked for, so a frame allocates nothing.
/// </summary>
internal sealed unsafe partial class SpriteQueue : IDisposable
{
    // The passes of RenderPass, which a frame runs in the order they are declared.
    internal const int PassCount = (int)RenderPass.Ui + 1;

    private const string VertexShader = "Sprite.vert";
    private const string FragmentShader = "Sprite.frag";

    // Four corners of a triangle strip, taken from the vertex's own number in the shader.
    private const uint CornersPerSprite = 4;

    private readonly App _app;
    private readonly int _capacity;

    // The frame's sprites, one array per thing that reads them, all made once at the renderer's own capacity:
    // the record the GPU reads, what each sprite is batched by, and the key it is ordered by. One array each
    // rather than one array of records, because the sort walks the keys alone and the gather below copies the
    // records alone (progress.md, T8).
    private readonly SpriteInstance[] _records;
    private readonly Batched[] _batchedBy;
    private readonly ulong[] _keys;
    private readonly int[] _itemsPerPass = new int[PassCount];
    private readonly SpriteOrder _order;

    private SDL_GPUGraphicsPipeline* _pipeline;
    private SDL_GPUSampler* _nearest;
    private SDL_GPUSampler* _linear;
    private SDL_GPUTransferBuffer* _staging;
    private SDL_GPUBuffer* _instances;
    private int _count;

    // What the frame's draws spent inside SDL, for the frame trace: the pipeline and uniform binds, the whole
    // batch (its buffer and sampler binds included) and the draw call alone. The frame thread owns all three.
    private long _bindTicks;
    private long _drawCallTicks;
    private long _primitiveTicks;

    /// <summary>Creates the pipeline, the samplers and the buffers for a frame of at most that many sprites.</summary>
    /// <exception cref="PlatformException">SDL could not create one of them.</exception>
    /// <exception cref="NotSupportedException">The sprite shaders have no compiled form for the App's GPU backend.</exception>
    internal SpriteQueue(App app, int spritesPerFrame, int meshesPerFrame = 1)
    {
        _app = app;
        _capacity = spritesPerFrame;
        _records = new SpriteInstance[spritesPerFrame];
        _batchedBy = new Batched[spritesPerFrame];
        _keys = new ulong[checked(spritesPerFrame + meshesPerFrame)];
        _slots = new int[_keys.Length];
        _order = new SpriteOrder(_keys.Length);
        _meshes = new MeshDraw[meshesPerFrame];
        _sorted = new MeshInstance[meshesPerFrame];

        try
        {
            _pipeline = CreatePipeline(false);
            _scene = CreatePipeline(true);
            _opaque = new MeshPipeline(app);
            _transparent = new MeshPipeline(app, opaque: false);
            _textured = new MeshPipeline(app, opaque: false, textured: true);
            _meshBuffer = new MeshBuffer<MeshInstance>(app, meshesPerFrame);
            _nearest = CreateSampler(SDL_GPUFilter.SDL_GPU_FILTER_NEAREST);
            _linear = CreateSampler(SDL_GPUFilter.SDL_GPU_FILTER_LINEAR);
            CreateInstanceBuffers(spritesPerFrame);
        }
        catch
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

        // The record the GPU reads is built here, where the sprites are walked in the order they were given:
        // building it in the gather below instead meant touching a sprite twice, the second time out of
        // order (progress.md, T8).
        _records[_count] = SpriteInstance.Of(sprite, texture);
        _batchedBy[_count] = new Batched(texture, material);
        _slots[_count + _meshCount] = _count;
        _keys[_count + _meshCount] = KeyOf(pass, sprite.SortKey);
        _itemsPerPass[(int)pass]++;
        _count++;
    }

    // What a sprite is ordered by: its pass above its sort key, so one sort puts the frame's passes in the
    // order RenderPass declares them and the sprites of each pass from the lowest key to the highest. The
    // key's sign bit is flipped, so a negative key is drawn before a positive one rather than after it.
    private static ulong KeyOf(RenderPass pass, int sortKey) =>
        ((ulong)(uint)pass << 32) | ((uint)sortKey ^ 0x8000_0000u);

    /// <summary>
    /// Gathers the frame's sprites pass by pass and sends their records to the GPU in that order, in one copy
    /// pass before any of the frame's drawing.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not map or upload the frame's sprite records.</exception>
    /// <summary>Reads the SDL time this frame's draws spent and starts the next frame's count.</summary>
    internal (long Bind, long DrawCalls, long Primitives) TakeDrawTicks()
    {
        var spent = (_bindTicks, _drawCallTicks, _primitiveTicks);
        _bindTicks = 0;
        _drawCallTicks = 0;
        _primitiveTicks = 0;
        return spent;
    }

    internal void Upload(SDL_GPUCommandBuffer* commands)
    {
        _order.Take(_keys.AsSpan(0, _count + _meshCount), _itemsPerPass);
        if (_meshCount != 0)
        {
            UploadMeshes(commands);
        }

        if (_count == 0)
        {
            return;
        }

        // A submitted copy can still read staging, and earlier draws can still read instances.
        // Cycle both writes. Each frame replaces the entire prefix that its draws will read.
        var mapped = SDL_MapGPUTransferBuffer(_app.Device, _staging, cycle: true);
        if (mapped == 0)
        {
            throw GpuCommands.Failure("map the frame's sprite buffer");
        }

        var records = new Span<SpriteInstance>((void*)mapped, _count);
        var drawn = _order.Drawn;
        var next = 0;
        foreach (var index in drawn)
        {
            var slot = _slots[index];
            if (slot >= 0)
            {
                records[next++] = _records[slot];
            }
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
        SDL_UploadToGPUBuffer(copy, &source, &destination, cycle: true);
        SDL_EndGPUCopyPass(copy);
    }

    /// <summary>Forgets the frame's sprites, so the next frame starts empty.</summary>
    internal void Reset()
    {
        _meshes.AsSpan(0, _meshCount).Clear();
        _meshCount = 0;
        _count = 0;
        _itemsPerPass.AsSpan().Clear();
    }

    public void Dispose()
    {
        _meshBuffer?.Dispose();
        _opaque?.Dispose();
        _textured?.Dispose();
        _transparent?.Dispose();
        if (_scene is not null)
        {
            SDL_ReleaseGPUGraphicsPipeline(_app.Device, _scene);
            _scene = null;
        }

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

    private static bool SharesABatchWith(in Batched one, in Batched other) =>
        ReferenceEquals(one.Texture, other.Texture) && one.Material == other.Material;

    private long DrawBatch(SDL_GPURenderPass* pass, in Batched batched, int firstSprite, int sprites)
    {
        var batching = Stopwatch.GetTimestamp();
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
        var primitives = Stopwatch.GetTimestamp();
        SDL_DrawGPUPrimitives(pass, CornersPerSprite, (uint)sprites, first_vertex: 0, first_instance: 0);
        var drawn = Stopwatch.GetTimestamp();
        _primitiveTicks += drawn - primitives;
        return drawn - batching;
    }

    private SDL_GPUGraphicsPipeline* CreatePipeline(bool scene)
    {
        // A pipeline keeps what it needs of its shaders, so they are released once it is made.
        var vertex = GpuCommands.CreateShader(_app, VertexShader, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, samplers: 0, uniformBuffers: 1);
        try
        {
            var fragment = GpuCommands.CreateShader(_app, FragmentShader, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, samplers: 1, uniformBuffers: 0);
            try
            {
                return CreatePipeline(vertex, fragment, scene);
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

    private SDL_GPUGraphicsPipeline* CreatePipeline(SDL_GPUShader* vertex, SDL_GPUShader* fragment, bool scene)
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
                depth_stencil_format = scene ? OffscreenTarget.DepthFormat : default,
            },
        };
        var created = SDL_CreateGPUGraphicsPipeline(_app.Device, &pipeline);
        return created is not null ? created : throw GpuCommands.Failure("create the sprite pipeline");
    }

    // Premultiplied alpha: result = source + destination * (1 - source alpha), on the colour and on the alpha
    // (work/m4-render-core/progress.md, T3).
    internal static SDL_GPUColorTargetDescription PremultipliedAlphaTarget() => new()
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
}
