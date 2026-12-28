// SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using System.Text;
using Mercator.Core;
using Mercator.Platform;
using Microsoft.Extensions.Logging;
using NUnit.Framework;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render.Tests;

/// <summary>
/// The goal's first risk on its own: a vertex shader reading one record per cell. The probe draws four
/// stripes, every vertex of a stripe carrying that stripe's cell number, and the records alone decide the
/// colours. Nothing here goes through the renderer, so the proof stands whatever material later carries the
/// lookup.
/// </summary>
[NonParallelizable]
public class CellRecordTests
{
    private const int Width = 64;
    private const int Height = 32;
    private const int Cells = 4;
    private const int StripeWidth = Width / Cells;
    private const int VerticesPerStripe = 6;

    private static readonly Rgba[] RecordColours =
    [
        new(255, 0, 0, 255),
        new(0, 255, 0, 255),
        new(0, 0, 255, 255),
        new(255, 255, 255, 255),
    ];

    [Test]
    public unsafe void VertexShader_ReadsTheRecordOfTheCellTheVertexCarries_EachStripeTakesItsOwnColour()
    {
        using var app = new App();
        using var log = new JsonLinesLog(Stream.Null, world: 0, LogLevel.Information);
        var renderer = new Renderer(app, new RendererSettings(1, 1, 16384), log);
        using var target = renderer.CreateOffscreenTarget(Width, Height);
        using var vertices = new MeshBuffer<ProbeVertex>(app, Cells * VerticesPerStripe);
        using var records = new StorageRecords(target.Device, Cells);
        using var pipeline = new ProbePipeline(target.Device, app.GpuBackend);

        var commands = GpuCommands.Acquire(app);
        vertices.Upload(commands, Stripes());
        records.Upload(commands, Colours());
        var pass = target.BeginClearedPass(commands, new Rgba(0, 0, 0, 255));
        pipeline.Draw(pass, vertices, records);
        SDL_EndGPURenderPass(pass);
        GpuCommands.WaitForAndRelease(app, GpuCommands.SubmitWithFence(commands, "the cell record probe"), "the probe");

        var pixels = new byte[Width * Height * OffscreenTarget.BytesPerPixel];
        target.ReadPixels(pixels);
        SaveThePicture(target);
        Assert.Multiple(() =>
        {
            for (var cell = 0; cell < Cells; cell++)
            {
                var stripe = new PixelBlock(cell * StripeWidth, 0, StripeWidth, Height);
                Assert.That(
                    Pixels.CountOtherThan(pixels, Width, stripe, RecordColours[cell]), Is.Zero,
                    $"Stripe {cell} did not take the colour of record {cell}.");
            }
        });
    }

    /// <summary>
    /// Writes the probe beside the tests' own output, so an agent can look at the stripes rather than only at
    /// the counts (.claude/rules/visibility.md).
    /// </summary>
    private static void SaveThePicture(OffscreenTarget target)
    {
        using var writes = new PictureWrites();
        writes.Save(target, Path.Combine(AppContext.BaseDirectory, "cell-records.png"));
        writes.WaitForEveryPicture();
    }

    /// <summary>Four side-by-side stripes in clip space, each vertex carrying the stripe's cell number.</summary>
    private static ProbeVertex[] Stripes()
    {
        var stripes = new ProbeVertex[Cells * VerticesPerStripe];
        for (var cell = 0; cell < Cells; cell++)
        {
            var left = -1f + (cell * 2f / Cells);
            var right = left + (2f / Cells);
            ProbeVertex Corner(float x, float y) => new(x, y, (uint)cell);
            ProbeVertex[] corners =
            [
                Corner(left, -1), Corner(right, -1), Corner(right, 1),
                Corner(left, -1), Corner(right, 1), Corner(left, 1),
            ];
            corners.CopyTo(stripes, cell * VerticesPerStripe);
        }

        return stripes;
    }

    /// <summary>One record a cell: the colour the GPU takes as four fractions of a full channel.</summary>
    private static CellColour[] Colours()
    {
        var colours = new CellColour[Cells];
        for (var cell = 0; cell < Cells; cell++)
        {
            var colour = RecordColours[cell];
            colours[cell] = new(
                colour.Red / 255f, colour.Green / 255f, colour.Blue / 255f, colour.Alpha / 255f);
        }

        return colours;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct ProbeVertex(float X, float Y, uint Cell);

    // std430 wants a four-component vector 16-byte aligned, which four floats on their own already are
    // (https://wiki.libsdl.org/SDL3/SDL_GPUBufferUsageFlags).
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct CellColour(float Red, float Green, float Blue, float Alpha);

    /// <summary>A buffer the vertex shader reads records from, which needs SDL's graphics-storage usage.</summary>
    private sealed unsafe class StorageRecords : IDisposable
    {
        private readonly SDL_GPUDevice* _device;
        private readonly uint _bytes;
        private SDL_GPUTransferBuffer* _staging;

        internal SDL_GPUBuffer* Buffer { get; private set; }

        internal StorageRecords(SDL_GPUDevice* device, int count)
        {
            _device = device;
            _bytes = (uint)(count * sizeof(CellColour));
            var info = new SDL_GPUBufferCreateInfo
            {
                size = _bytes,
                usage = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_GRAPHICS_STORAGE_READ,
            };
            Buffer = SDL_CreateGPUBuffer(device, &info);
            if (Buffer is null)
            {
                throw GpuCommands.Failure("create the record buffer");
            }

            var upload = new SDL_GPUTransferBufferCreateInfo
            {
                size = _bytes,
                usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD,
            };
            _staging = SDL_CreateGPUTransferBuffer(device, &upload);
            if (_staging is null)
            {
                Dispose();
                throw GpuCommands.Failure("create the record staging buffer");
            }
        }

        internal void Upload(SDL_GPUCommandBuffer* commands, ReadOnlySpan<CellColour> records)
        {
            var mapped = SDL_MapGPUTransferBuffer(_device, _staging, cycle: true);
            if (mapped == 0)
            {
                throw GpuCommands.Failure("map the record staging buffer");
            }

            records.CopyTo(new Span<CellColour>((void*)mapped, records.Length));
            SDL_UnmapGPUTransferBuffer(_device, _staging);
            var copy = SDL_BeginGPUCopyPass(commands);
            var source = new SDL_GPUTransferBufferLocation { transfer_buffer = _staging };
            var destination = new SDL_GPUBufferRegion { buffer = Buffer, size = _bytes };
            SDL_UploadToGPUBuffer(copy, &source, &destination, cycle: true);
            SDL_EndGPUCopyPass(copy);
        }

        public void Dispose()
        {
            if (_staging is not null)
            {
                SDL_ReleaseGPUTransferBuffer(_device, _staging);
                _staging = null;
            }

            if (Buffer is not null)
            {
                SDL_ReleaseGPUBuffer(_device, Buffer);
                Buffer = null;
            }
        }
    }

    /// <summary>The probe's own pipeline: a position and a cell number in, one storage buffer read in the vertex stage.</summary>
    private sealed unsafe class ProbePipeline : IDisposable
    {
        private readonly SDL_GPUDevice* _device;
        private SDL_GPUGraphicsPipeline* _pipeline;

        internal ProbePipeline(SDL_GPUDevice* device, string? gpuBackend)
        {
            _device = device;
            var vertex = CreateShader(device, gpuBackend, "CellProbe.vert", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, 1);
            try
            {
                var fragment = CreateShader(device, gpuBackend, "CellProbe.frag", SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, 0);
                try
                {
                    _pipeline = Create(vertex, fragment);
                }
                finally
                {
                    SDL_ReleaseGPUShader(device, fragment);
                }
            }
            finally
            {
                SDL_ReleaseGPUShader(device, vertex);
            }
        }

        internal void Draw(SDL_GPURenderPass* pass, MeshBuffer<ProbeVertex> vertices, StorageRecords records)
        {
            var stream = new SDL_GPUBufferBinding { buffer = vertices.Buffer };
            var buffer = records.Buffer;
            SDL_BindGPUGraphicsPipeline(pass, _pipeline);
            SDL_BindGPUVertexBuffers(pass, 0, &stream, 1);
            SDL_BindGPUVertexStorageBuffers(pass, 0, &buffer, 1);
            SDL_DrawGPUPrimitives(pass, Cells * VerticesPerStripe, 1, 0, 0);
        }

        private SDL_GPUGraphicsPipeline* Create(SDL_GPUShader* vertex, SDL_GPUShader* fragment)
        {
            var stream = new SDL_GPUVertexBufferDescription { pitch = (uint)sizeof(ProbeVertex) };
            var attributes = stackalloc SDL_GPUVertexAttribute[]
            {
                new() { format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT2 },
                new()
                {
                    location = 1,
                    offset = 2 * sizeof(float),
                    format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_UINT,
                },
            };

            // No blending: the records' colours must reach the pixels unchanged for an exact comparison.
            var colour = new SDL_GPUColorTargetDescription { format = OffscreenTarget.Format };
            var info = new SDL_GPUGraphicsPipelineCreateInfo
            {
                vertex_shader = vertex,
                fragment_shader = fragment,
                vertex_input_state = new()
                {
                    vertex_buffer_descriptions = &stream,
                    num_vertex_buffers = 1,
                    vertex_attributes = attributes,
                    num_vertex_attributes = 2,
                },
                primitive_type = SDL_GPUPrimitiveType.SDL_GPU_PRIMITIVETYPE_TRIANGLELIST,
                target_info = new() { color_target_descriptions = &colour, num_color_targets = 1 },
            };
            var pipeline = SDL_CreateGPUGraphicsPipeline(_device, &info);
            return pipeline is not null ? pipeline : throw GpuCommands.Failure("create the probe pipeline");
        }

        /// <summary>The probe's own compiled shaders, which travel in this test assembly rather than the engine's.</summary>
        private static SDL_GPUShader* CreateShader(
            SDL_GPUDevice* device, string? gpuBackend, string name, SDL_GPUShaderStage stage, uint storageBuffers)
        {
            var form = gpuBackend is null ? null : ShaderForm.Of(gpuBackend);
            if (form is null)
            {
                throw new NotSupportedException($"No probe shader is compiled for the GPU backend '{gpuBackend}'.");
            }

            using var compiled = typeof(CellRecordTests).Assembly.GetManifestResourceStream($"{name}.{form.FileExtension}")
                ?? throw new NotSupportedException($"The probe shader '{name}' has no compiled form for '{gpuBackend}'.");
            var code = new byte[compiled.Length];
            compiled.ReadExactly(code);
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
                    num_storage_buffers = storageBuffers,
                };
                var created = SDL_CreateGPUShader(device, &shader);
                return created is not null ? created : throw GpuCommands.Failure($"create the shader {name}");
            }
        }

        public void Dispose()
        {
            if (_pipeline is not null)
            {
                SDL_ReleaseGPUGraphicsPipeline(_device, _pipeline);
                _pipeline = null;
            }
        }
    }
}
