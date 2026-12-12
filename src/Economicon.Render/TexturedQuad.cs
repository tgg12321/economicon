// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Text;
using Economicon.Platform;
using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

/// <summary>
/// A rectangle with a picture on it, which fills the middle of the target it is drawn to: a quarter of the
/// target's width and height in from each edge. Dispose it before its <see cref="App"/>.
/// </summary>
public sealed unsafe class TexturedQuad : IDisposable
{
    private const string VertexShader = "TexturedQuad.vert";
    private const string FragmentShader = "TexturedQuad.frag";

    private const int CornerCount = 4;

    // What the vertex shader takes for a corner: where it is, then which point of the picture lies on it.
    private const int FloatsPerCorner = 4;
    private const uint BytesPerCorner = FloatsPerCorner * sizeof(float);
    private const uint TexCoordOffset = 2 * sizeof(float);

    private readonly App _app;
    private SDL_GPUGraphicsPipeline* _pipeline;
    private SDL_GPUSampler* _sampler;
    private SDL_GPUTexture* _texture;
    private SDL_GPUBuffer* _corners;

    /// <summary>Creates the quad on the App's GPU device, with a picture of RGBA pixels, top row first.</summary>
    /// <exception cref="PlatformException">SDL could not create the quad on the GPU.</exception>
    /// <exception cref="NotSupportedException">The quad's shaders have no compiled form for the App's GPU backend.</exception>
    public TexturedQuad(App app, int textureWidth, int textureHeight, ReadOnlySpan<byte> texturePixels)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(textureWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(textureHeight);
        var byteCount = checked(textureWidth * textureHeight * OffscreenTarget.BytesPerPixel);
        if (texturePixels.Length != byteCount)
        {
            throw new ArgumentException(
                $"A {textureWidth} by {textureHeight} texture is made from {byteCount} bytes, not {texturePixels.Length}.",
                nameof(texturePixels));
        }

        _app = app;
        try
        {
            _pipeline = CreatePipeline();
            _sampler = CreateSampler();
            _texture = CreateTexture(textureWidth, textureHeight);
            _corners = CreateCornerBuffer();
            Upload(texturePixels, textureWidth, textureHeight);
        }
        catch (PlatformException)
        {
            Dispose();
            throw;
        }
    }

    // In clip space, where the target spans -1 to 1 and up is positive, as a strip of two triangles: left
    // top, right top, left bottom, right bottom. The picture's own coordinates run 0 to 1 from its left top.
    private static ReadOnlySpan<float> Corners =>
    [
        -0.5f, 0.5f, 0f, 0f,
        0.5f, 0.5f, 1f, 0f,
        -0.5f, -0.5f, 0f, 1f,
        0.5f, -0.5f, 1f, 1f,
    ];

    public void Dispose()
    {
        if (_corners is not null)
        {
            SDL_ReleaseGPUBuffer(_app.Device, _corners);
            _corners = null;
        }

        if (_texture is not null)
        {
            SDL_ReleaseGPUTexture(_app.Device, _texture);
            _texture = null;
        }

        if (_sampler is not null)
        {
            SDL_ReleaseGPUSampler(_app.Device, _sampler);
            _sampler = null;
        }

        if (_pipeline is not null)
        {
            SDL_ReleaseGPUGraphicsPipeline(_app.Device, _pipeline);
            _pipeline = null;
        }
    }

    internal void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_pipeline is null, this);

    /// <summary>Draws the quad in a render pass whose one colour target has <see cref="OffscreenTarget.Format"/>.</summary>
    internal void Draw(SDL_GPURenderPass* pass)
    {
        SDL_BindGPUGraphicsPipeline(pass, _pipeline);
        var corners = new SDL_GPUBufferBinding { buffer = _corners };
        SDL_BindGPUVertexBuffers(pass, first_slot: 0, &corners, 1);
        var picture = new SDL_GPUTextureSamplerBinding { texture = _texture, sampler = _sampler };
        SDL_BindGPUFragmentSamplers(pass, first_slot: 0, &picture, 1);
        SDL_DrawGPUPrimitives(pass, CornerCount, num_instances: 1, first_vertex: 0, first_instance: 0);
    }

    private SDL_GPUGraphicsPipeline* CreatePipeline()
    {
        // A pipeline keeps what it needs of its shaders, so they are released once it is made.
        var vertex = CreateShader(VertexShader, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, samplerCount: 0);
        try
        {
            var fragment = CreateShader(FragmentShader, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, samplerCount: 1);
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

    private SDL_GPUShader* CreateShader(string name, SDL_GPUShaderStage stage, uint samplerCount)
    {
        var code = CompiledShader.Load(name, _app.DeviceBackend, out var form);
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
                num_samplers = samplerCount,
            };
            var created = SDL_CreateGPUShader(_app.Device, &shader);
            return created is not null ? created : throw Failure($"create the shader {name}");
        }
    }

    private SDL_GPUGraphicsPipeline* CreatePipeline(SDL_GPUShader* vertex, SDL_GPUShader* fragment)
    {
        var cornerBuffer = new SDL_GPUVertexBufferDescription
        {
            pitch = BytesPerCorner,
            input_rate = SDL_GPUVertexInputRate.SDL_GPU_VERTEXINPUTRATE_VERTEX,
        };
        var attributes = stackalloc SDL_GPUVertexAttribute[]
        {
            new() { location = 0, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2 },
            new() { location = 1, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2, offset = TexCoordOffset },
        };
        var colourTarget = new SDL_GPUColorTargetDescription { format = OffscreenTarget.Format };

        // Everything left at its zero is SDL's plainest: filled triangles, both faces, no blending, no depth.
        var pipeline = new SDL_GPUGraphicsPipelineCreateInfo
        {
            vertex_shader = vertex,
            fragment_shader = fragment,
            vertex_input_state = new()
            {
                vertex_buffer_descriptions = &cornerBuffer,
                num_vertex_buffers = 1,
                vertex_attributes = attributes,
                num_vertex_attributes = 2,
            },
            primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLESTRIP,
            target_info = new() { color_target_descriptions = &colourTarget, num_color_targets = 1 },
        };
        var created = SDL_CreateGPUGraphicsPipeline(_app.Device, &pipeline);
        return created is not null ? created : throw Failure("create the quad's pipeline");
    }

    private SDL_GPUSampler* CreateSampler()
    {
        // Nearest: a pixel takes the one texel under its centre, so its colour is that texel's own bytes.
        var sampler = new SDL_GPUSamplerCreateInfo
        {
            min_filter = SDL_GPUFilter.SDL_GPU_FILTER_NEAREST,
            mag_filter = SDL_GPUFilter.SDL_GPU_FILTER_NEAREST,
            mipmap_mode = SDL_GPUSamplerMipmapMode.SDL_GPU_SAMPLERMIPMAPMODE_NEAREST,
            address_mode_u = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE,
            address_mode_v = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE,
            address_mode_w = SDL_GPUSamplerAddressMode.SDL_GPU_SAMPLERADDRESSMODE_CLAMP_TO_EDGE,
        };
        var created = SDL_CreateGPUSampler(_app.Device, &sampler);
        return created is not null ? created : throw Failure("create the quad's sampler");
    }

    private SDL_GPUTexture* CreateTexture(int width, int height)
    {
        var texture = new SDL_GPUTextureCreateInfo
        {
            type = SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
            format = OffscreenTarget.Format,
            usage = SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_SAMPLER,
            width = (uint)width,
            height = (uint)height,
            layer_count_or_depth = 1,
            num_levels = 1,
        };
        var created = SDL_CreateGPUTexture(_app.Device, &texture);
        return created is not null ? created : throw Failure($"create a {width} by {height} texture");
    }

    private SDL_GPUBuffer* CreateCornerBuffer()
    {
        var buffer = new SDL_GPUBufferCreateInfo
        {
            usage = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX,
            size = CornerCount * BytesPerCorner,
        };
        var created = SDL_CreateGPUBuffer(_app.Device, &buffer);
        return created is not null ? created : throw Failure("create the quad's vertex buffer");
    }

    // Sends the picture and the corners to the GPU through one staging buffer, the picture first.
    private void Upload(ReadOnlySpan<byte> texturePixels, int textureWidth, int textureHeight)
    {
        var corners = MemoryMarshal.AsBytes(Corners);
        var staging = Stage(texturePixels, corners);
        try
        {
            var commands = SDL_AcquireGPUCommandBuffer(_app.Device);
            if (commands is null)
            {
                throw Failure("acquire a command buffer");
            }

            var copy = SDL_BeginGPUCopyPass(commands);
            var pictureSource = new SDL_GPUTextureTransferInfo { transfer_buffer = staging };
            var picture = new SDL_GPUTextureRegion { texture = _texture, w = (uint)textureWidth, h = (uint)textureHeight, d = 1 };
            SDL_UploadToGPUTexture(copy, &pictureSource, &picture, cycle: false);
            var cornerSource = new SDL_GPUTransferBufferLocation { transfer_buffer = staging, offset = (uint)texturePixels.Length };
            var cornerBuffer = new SDL_GPUBufferRegion { buffer = _corners, size = (uint)corners.Length };
            SDL_UploadToGPUBuffer(copy, &cornerSource, &cornerBuffer, cycle: false);
            SDL_EndGPUCopyPass(copy);

            if (!SDL_SubmitGPUCommandBuffer(commands))
            {
                throw Failure("submit the quad's upload");
            }
        }
        finally
        {
            // SDL keeps the buffer until the commands that read it have run.
            SDL_ReleaseGPUTransferBuffer(_app.Device, staging);
        }
    }

    private SDL_GPUTransferBuffer* Stage(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
    {
        var size = first.Length + second.Length;
        var upload = new SDL_GPUTransferBufferCreateInfo
        {
            usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD,
            size = (uint)size,
        };
        var staging = SDL_CreateGPUTransferBuffer(_app.Device, &upload);
        if (staging is null)
        {
            throw Failure($"create an upload buffer of {size} bytes");
        }

        var mapped = SDL_MapGPUTransferBuffer(_app.Device, staging, cycle: false);
        if (mapped == 0)
        {
            var failure = Failure("map the upload buffer");
            SDL_ReleaseGPUTransferBuffer(_app.Device, staging);
            throw failure;
        }

        var staged = new Span<byte>((void*)mapped, size);
        first.CopyTo(staged);
        second.CopyTo(staged[first.Length..]);
        SDL_UnmapGPUTransferBuffer(_app.Device, staging);
        return staging;
    }

    private static PlatformException Failure(string action) => new($"SDL could not {action}: {SDL_GetError()}");
}
