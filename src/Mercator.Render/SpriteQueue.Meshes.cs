// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

internal sealed unsafe partial class SpriteQueue
{
    // Each stable sort entry addresses its own stream's record, whose kind _kinds names. Every stream stays
    // dense even when every pair of neighbours changes pipeline.
    private readonly int[] _slots;
    private readonly MeshDraw[] _meshes;
    private readonly MeshInstance[] _sorted;
    private readonly MeshPipeline _opaque;
    private readonly MeshPipeline _transparent;
    private readonly MeshPipeline _textured;
    private readonly MeshPipeline _litOpaque;
    private readonly MeshPipeline _litTransparent;
    private readonly MeshBuffer<MeshInstance> _meshBuffer;
    private SDL_GPUGraphicsPipeline* _scene;
    private int _meshCount;

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct MeshDraw(MeshVersion Version, MeshMaterial Material, bool Opaque, MeshInstance Instance);

    // No pipeline bound yet in this pass, which is no kind of item.
    private const int NoPipeline = -1;

    internal void Add(
        MeshVersion version, MeshMaterial material, Matrix4x4 transform, NormalRotation normals, Rgba tint, int key)
    {
        if (_meshCount == _meshes.Length)
        {
            throw new InvalidOperationException($"A frame holds at most {_meshes.Length} mesh instances.");
        }

        var opaque = material.Texture is null && material.Opacity == 1 &&
            tint.Alpha == 255 && material.Colour.Alpha == 255;
        _meshes[_meshCount] = new MeshDraw(version, material, opaque, new MeshInstance(transform, tint.Fractions, normals));
        _kinds[Items] = (byte)DrawnKind.Mesh;
        _slots[Items] = _meshCount;
        _keys[Items] = KeyOf(RenderPass.Scene, key);
        _itemsPerPass[(int)RenderPass.Scene]++;
        _meshCount++;
    }

    internal PassReport Draw(
        SDL_GPURenderPass* pass, SDL_GPUCommandBuffer* commands, RenderPass which, Matrix4x4 worldToClip,
        SceneLightConstants light)
    {
        var (first, end) = _order.Of(which);
        var drawn = _order.Drawn;
        var counted = new Counted();

        // Which pipeline is bound, as the kind of item that bound it, or none: a mesh binds one of its own, so
        // the sprites or lines after it bind again.
        var bound = NoPipeline;
        var batch = first;
        while (batch < end)
        {
            var after = (DrawnKind)_kinds[drawn[batch]] switch
            {
                DrawnKind.Mesh => DrawMeshRun(pass, commands, drawn, batch, end, light, ref bound),
                DrawnKind.Line => DrawLineRun(pass, commands, which, worldToClip, drawn, batch, end, ref bound),
                _ => DrawSpriteRun(pass, commands, which, worldToClip, drawn, batch, end, ref bound),
            };
            var kind = (DrawnKind)_kinds[drawn[batch]];
            counted.Add(kind, kind == DrawnKind.Line ? SegmentsOf(drawn[batch..after]) : after - batch);
            batch = after;
        }

        return counted.Report(which);
    }

    // What one pass drew, counted as its batches are drawn, so the three kinds are summed in one place.
    [StructLayout(LayoutKind.Auto)]
    private struct Counted()
    {
        private int _batches;
        private int _sprites;
        private int _meshes;
        private int _meshBatches;
        private int _segments;
        private int _lineBatches;

        internal void Add(DrawnKind kind, int items)
        {
            _batches++;
            switch (kind)
            {
                case DrawnKind.Mesh:
                    _meshes += items;
                    _meshBatches++;
                    break;

                case DrawnKind.Line:
                    _segments += items;
                    _lineBatches++;
                    break;

                default:
                    _sprites += items;
                    break;
            }
        }

        internal readonly PassReport Report(RenderPass which) => new(which, _batches, _batches, _sprites)
        {
            MeshInstancesDrawn = _meshes,
            MeshBatches = _meshBatches,
            MeshDrawCalls = _meshBatches,
            LineSegmentsDrawn = _segments,
            LineBatches = _lineBatches,
            LineDrawCalls = _lineBatches,
        };
    }

    private int DrawMeshRun(
        SDL_GPURenderPass* pass, SDL_GPUCommandBuffer* commands, ReadOnlySpan<int> drawn, int batch, int end,
        SceneLightConstants light, ref int bound)
    {
        var after = DrawMesh(commands, pass, drawn, batch, end, _places[batch], light);
        bound = NoPipeline;
        return after;
    }

    // Every neighbouring line of the pass is one draw call: all lines go through the one pipeline, and the
    // clip travels in each segment's own record, so nothing but another kind of item ends the run.
    private int DrawLineRun(
        SDL_GPURenderPass* pass, SDL_GPUCommandBuffer* commands, RenderPass which, Matrix4x4 worldToClip,
        ReadOnlySpan<int> drawn, int batch, int end, ref int bound)
    {
        if (bound != (int)DrawnKind.Line)
        {
            _bindTicks += BindLines(pass, commands, which, worldToClip);
            bound = (int)DrawnKind.Line;
        }

        var after = batch + 1;
        while (after < end && _kinds[drawn[after]] == (byte)DrawnKind.Line)
        {
            after++;
        }

        _drawCallTicks += DrawLineBatch(pass, _places[batch], SegmentsOf(drawn[batch..after]));
        return after;
    }

    // How many segments the lines of one batch hold between them.
    private int SegmentsOf(ReadOnlySpan<int> lines)
    {
        var segments = 0;
        foreach (var line in lines)
        {
            segments += _lineRuns[_slots[line]].Segments;
        }

        return segments;
    }

    private int DrawSpriteRun(
        SDL_GPURenderPass* pass, SDL_GPUCommandBuffer* commands, RenderPass which, Matrix4x4 worldToClip,
        ReadOnlySpan<int> drawn, int batch, int end, ref int bound)
    {
        if (bound != (int)DrawnKind.Sprite)
        {
            _bindTicks += BindSprites(pass, commands, which, worldToClip);
            bound = (int)DrawnKind.Sprite;
        }

        var batched = _batchedBy[_slots[drawn[batch]]];
        var after = batch + 1;
        while (after < end && _kinds[drawn[after]] == (byte)DrawnKind.Sprite
            && SharesABatchWith(_batchedBy[_slots[drawn[after]]], batched))
        {
            after++;
        }

        _drawCallTicks += DrawBatch(pass, batched, _places[batch], after - batch);
        return after;
    }

    private long BindSprites(
        SDL_GPURenderPass* pass, SDL_GPUCommandBuffer* commands, RenderPass which, Matrix4x4 worldToClip)
    {
        var binding = Stopwatch.GetTimestamp();
        SDL_BindGPUGraphicsPipeline(pass, which == RenderPass.Scene ? _scene : _pipeline);
        SDL_PushGPUVertexUniformData(commands, 0, (nint)(&worldToClip), (uint)sizeof(Matrix4x4));
        return Stopwatch.GetTimestamp() - binding;
    }

    private int DrawMesh(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, ReadOnlySpan<int> drawn,
        int batch, int end, int meshes, SceneLightConstants light)
    {
        var after = batch + 1;
        ref readonly var mesh = ref _meshes[_slots[drawn[batch]]];
        while (after < end && SameMesh(drawn[after], mesh))
        {
            after++;
        }

        var material = mesh.Material;
        var pipeline = material.Texture is not null ? _textured
            : material.IsLit ? (mesh.Opaque ? _litOpaque : _litTransparent)
            : mesh.Opaque ? _opaque : _transparent;
        var colour = material.Colour.Fractions * material.Opacity;
        pipeline.Draw(commands, pass, mesh.Version.Vertices, mesh.Version.Indices, _meshBuffer,
            (uint)meshes, (uint)(after - batch), colour, light, material.Texture, _nearest);
        return after;
    }

    private bool SameMesh(int item, in MeshDraw first)
    {
        if (_kinds[item] != (byte)DrawnKind.Mesh)
        {
            return false;
        }

        ref readonly var next = ref _meshes[_slots[item]];
        return next.Version == first.Version && next.Material == first.Material && next.Opaque == first.Opaque;
    }
}
