// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

// The line segments one frame was given and the GPU objects that draw them: the engine's line pipeline for
// each kind of pass and the buffers a frame's segment records are written into. Everything is made once, at
// the size whoever created the renderer asked for, so a frame allocates nothing.
internal sealed unsafe partial class SpriteQueue
{
    // How many vertex inputs a segment's record carries: its two ends, its clip, its half-width and its tint.
    private const int LineFields = 4;

    private const string LineVertexShader = "Line.vert";
    private const string LineFragmentShader = "Line.frag";

    private readonly LineInstance[] _lines;

    // Each line's own run of those segments. A line's segments share a sort key and nothing can come between
    // them, so the frame orders and gathers a line as one item: the sixteen series of a chart are 16 items to
    // sort and not 80,000.
    private readonly LineRun[] _lineRuns;
    private int _lineRunCount;
    private SDL_GPUGraphicsPipeline* _linePipeline;
    private SDL_GPUTransferBuffer* _lineStaging;
    private SDL_GPUBuffer* _lineRecords;
    private int _lineCount;

    /// <summary>
    /// Takes the segments between consecutive points as one line of that width, each cut to the pass's clip.
    /// The caller has judged the pass, the points and the width. A segment the clip leaves nothing of is not
    /// taken, so it costs the GPU nothing and is not counted as drawn.
    /// </summary>
    /// <exception cref="InvalidOperationException">The frame already holds as many segments as it can.</exception>
    internal void AddLine(RenderPass pass, ReadOnlySpan<Vector2> points, float width, Rgba tint, int sortKey)
    {
        var which = (int)pass;
        var left = _clipLeft[which];
        var top = _clipTop[which];
        var right = _clipRight[which];
        var bottom = _clipBottom[which];

        var record = LineInstance.Of(width / 2f, left, top, right, bottom, tint);
        var taken = _lineCount;

        // The quad a segment is drawn as reaches half a width past each end and half a width to each side, so
        // the segment that cannot touch the clip is the one whose ends are that far outside it.
        var reach = width / 2f;
        for (var point = 1; point < points.Length; point++)
        {
            var from = points[point - 1];
            var to = points[point];
            if (MathF.Max(from.X, to.X) + reach <= left || MathF.Min(from.X, to.X) - reach >= right
                || MathF.Max(from.Y, to.Y) + reach <= top || MathF.Min(from.Y, to.Y) - reach >= bottom)
            {
                continue;
            }

            if (taken == _lines.Length)
            {
                throw new InvalidOperationException(
                    $"A frame of this renderer draws at most {_lines.Length} line segments, which it already holds.");
            }

            _lines[taken++] = record.Between(from, to);
        }

        if (taken == _lineCount)
        {
            return;
        }

        _lineRuns[_lineRunCount] = new LineRun(_lineCount, taken - _lineCount);
        _kinds[Items] = (byte)DrawnKind.Line;
        _slots[Items] = _lineRunCount;
        _keys[Items] = KeyOf(which, sortKey);
        _itemsPerPass[which]++;
        _lineRunCount++;
        _lineCount = taken;
    }

    // Where a line's segments begin among the frame's, and how many of them the clip left.
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct LineRun(int First, int Segments);

    // A submitted copy can still read staging, and earlier draws can still read the records. Cycle both
    // writes, as the sprite records are cycled: each frame replaces the whole prefix its draws will read.
    private Span<LineInstance> MapLines()
    {
        var mapped = SDL_MapGPUTransferBuffer(_app.Device, _lineStaging, cycle: true);
        return mapped == 0
            ? throw GpuCommands.Failure("map the frame's line buffer")
            : new Span<LineInstance>((void*)mapped, _lineCount);
    }

    private void CopyLines(SDL_GPUCommandBuffer* commands)
    {
        var copy = SDL_BeginGPUCopyPass(commands);
        if (copy is null)
        {
            throw GpuCommands.Failure("begin the copy pass for the frame's line segments");
        }

        var source = new SDL_GPUTransferBufferLocation { transfer_buffer = _lineStaging };
        var destination = new SDL_GPUBufferRegion
        {
            buffer = _lineRecords,
            size = (uint)(_lineCount * LineInstance.Bytes),
        };
        SDL_UploadToGPUBuffer(copy, &source, &destination, cycle: true);
        SDL_EndGPUCopyPass(copy);
    }

    private long BindLines(
        SDL_GPURenderPass* pass, SDL_GPUCommandBuffer* commands, RenderPass which, Matrix4x4 worldToClip)
    {
        var binding = Stopwatch.GetTimestamp();
        SDL_BindGPUGraphicsPipeline(pass, which == RenderPass.Scene ? _drawnThrough.Lines : _linePipeline);
        SDL_PushGPUVertexUniformData(commands, 0, (nint)(&worldToClip), (uint)sizeof(Matrix4x4));
        return Stopwatch.GetTimestamp() - binding;
    }

    private long DrawLineBatch(SDL_GPURenderPass* pass, int firstSegment, int segments)
    {
        var batching = Stopwatch.GetTimestamp();
        var records = new SDL_GPUBufferBinding
        {
            buffer = _lineRecords,
            offset = (uint)(firstSegment * LineInstance.Bytes),
        };
        SDL_BindGPUVertexBuffers(pass, first_slot: 0, &records, 1);
        var primitives = Stopwatch.GetTimestamp();
        SDL_DrawGPUPrimitives(pass, CornersPerSprite, (uint)segments, first_vertex: 0, first_instance: 0);
        var drawn = Stopwatch.GetTimestamp();
        _primitiveTicks += drawn - primitives;
        return drawn - batching;
    }

    internal static SDL_GPUGraphicsPipeline* CreateLinePipeline(
        App app, SDL_GPUTextureFormat colour, SDL_GPUTextureFormat depth, bool scene, SDL_GPUSampleCount samples = default)
    {
        var vertex = GpuCommands.CreateShader(
            app, LineVertexShader, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_VERTEX, samplers: 0, uniformBuffers: 1);
        try
        {
            var fragment = GpuCommands.CreateShader(
                app, LineFragmentShader, SDL_GPUShaderStage.SDL_GPU_SHADERSTAGE_FRAGMENT, samplers: 0, uniformBuffers: 0);
            try
            {
                return CreateLinePipeline(app, vertex, fragment, colour, depth, scene, samples);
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

    // The four fields of a segment's record, in the order the shader declares them.
    private static void LineAttributes(SDL_GPUVertexAttribute* attributes)
    {
        attributes[0] = new() { location = 0, format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT4 };
        attributes[1] = new()
        {
            location = 1,
            format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT4,
            offset = LineInstance.ClipOffset,
        };
        attributes[2] = new()
        {
            location = 2,
            format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_FLOAT,
            offset = LineInstance.HalfWidthOffset,
        };
        attributes[3] = new()
        {
            location = 3,
            format = SDL_GPUVertexElementFormat.SDL_GPU_VERTEXELEMENTFORMAT_UBYTE4_NORM,
            offset = LineInstance.TintOffset,
        };
    }

    private static SDL_GPUGraphicsPipeline* CreateLinePipeline(
        App app, SDL_GPUShader* vertex, SDL_GPUShader* fragment, SDL_GPUTextureFormat colour,
        SDL_GPUTextureFormat depth, bool scene, SDL_GPUSampleCount samples)
    {
        var records = new SDL_GPUVertexBufferDescription
        {
            pitch = LineInstance.Bytes,
            input_rate = SDL_GPUVertexInputRate.SDL_GPU_VERTEXINPUTRATE_INSTANCE,
        };
        var attributes = stackalloc SDL_GPUVertexAttribute[LineFields];
        LineAttributes(attributes);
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
                num_vertex_attributes = LineFields,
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
        return created is not null ? created : throw GpuCommands.Failure("create the line pipeline");
    }

    // The staging buffer a frame's segment records are written into, and the vertex buffer the GPU reads them
    // from. Dispose releases whichever of the two was made.
    private void CreateLineBuffers(int segmentsPerFrame)
    {
        var bytes = (uint)checked(segmentsPerFrame * LineInstance.Bytes);
        var upload = new SDL_GPUTransferBufferCreateInfo
        {
            usage = SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD,
            size = bytes,
        };
        _lineStaging = SDL_CreateGPUTransferBuffer(_app.Device, &upload);
        if (_lineStaging is null)
        {
            throw GpuCommands.Failure($"create a line staging buffer of {bytes} bytes");
        }

        var records = new SDL_GPUBufferCreateInfo
        {
            usage = SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_VERTEX,
            size = bytes,
        };
        _lineRecords = SDL_CreateGPUBuffer(_app.Device, &records);
        if (_lineRecords is null)
        {
            throw GpuCommands.Failure($"create a line buffer of {bytes} bytes");
        }
    }

    private void DisposeLines()
    {
        if (_lineRecords is not null)
        {
            SDL_ReleaseGPUBuffer(_app.Device, _lineRecords);
            _lineRecords = null;
        }

        if (_lineStaging is not null)
        {
            SDL_ReleaseGPUTransferBuffer(_app.Device, _lineStaging);
            _lineStaging = null;
        }

        if (_linePipeline is not null)
        {
            SDL_ReleaseGPUGraphicsPipeline(_app.Device, _linePipeline);
            _linePipeline = null;
        }
    }
}
