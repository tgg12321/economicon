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

    // The one record a lit draw with no record set of its own reads, and whether this renderer has sent it.
    private readonly MeshBuffer<PackedCellRecord> _oneIdentityCell;
    private bool _identityCellSent;
    private SDL_GPUGraphicsPipeline* _scene;
    private int _meshCount;

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct MeshDraw(
        MeshVersion Version, MeshMaterial Material, CellSets Cells, bool Opaque, MeshInstance Instance);

    // No pipeline bound yet in this pass, which is no kind of item.
    private const int NoPipeline = -1;

    // One record, once: a white cell at no height with no glow, which the lit shader reads for every vertex
    // of a mesh that carries no cell numbers of its own, so the lit shaders need no second form without the
    // lookup.
    private void SendTheIdentityCellOnce(SDL_GPUCommandBuffer* commands)
    {
        if (_identityCellSent)
        {
            return;
        }

        _oneIdentityCell.Upload(
            commands, [PackedCellRecord.Of(new CellRecord(new Rgba(255, 255, 255, 255), 0f, 0f))]);
        _identityCellSent = true;
    }

    /// <summary>
    /// Takes back what a frame the GPU never ran had carried. The sprite and instance streams are filled
    /// again by the next frame whatever happened to this one, but the identity cell is sent once, and a frame
    /// that was cancelled or failed to submit sent it nowhere.
    /// </summary>
    internal void ForgetWhatACancelledFrameCarried() => _identityCellSent = false;

    internal void Add(
        MeshVersion version, MeshMaterial material, in CellSets cells, Matrix4x4 transform,
        Matrix4x4 model, Rgba tint, int key)
    {
        if (_meshCount == _meshes.Length)
        {
            throw new InvalidOperationException($"A frame holds at most {_meshes.Length} mesh instances.");
        }

        var opaque = material.Texture is null && material.Opacity == 1 &&
            tint.Alpha == 255 && material.Colour.Alpha == 255;
        var colour = tint.Fractions;
        if (material.Parameters is { } parameters)
        {
            parameters.Capture(ref _shaderDraws[_meshCount], model);
            _drawsShaders = true;
            opaque &= parameters.IsOpaque;
            colour *= material.Colour.Fractions * material.Opacity;
        }

        _meshes[_meshCount] = new MeshDraw(
            version, material, cells, opaque, new MeshInstance(transform, colour, NormalRotation.Of(model)));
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
        if (which == RenderPass.Scene && _sky.Parameters is not null)
        {
            DrawSky(commands, pass);
            counted.AddSky();
        }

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

        internal void AddSky() => _batches++;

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
        if (mesh.Material.Parameters is { Program: var shader })
        {
            shader.Pipeline(mesh.Opaque).DrawPack(commands, pass, mesh.Version.Vertices, mesh.Version.Indices,
                _meshBuffer, (uint)meshes, ref _shaderDraws[_slots[drawn[batch]]], _view, mesh.Instance.Tint,
                shader.Samplers, _nearest, shader.Extra ? mesh.Version.Extra : null);
            return after;
        }

        while (after < end && SameMesh(drawn[after], mesh))
        {
            after++;
        }

        var material = mesh.Material;
        var pipeline = material.Texture is not null ? _textured
            : material.IsLit ? (mesh.Opaque ? _litOpaque : _litTransparent)
            : mesh.Opaque ? _opaque : _transparent;
        var colour = material.Colour.Fractions * material.Opacity;
        // A draw that is not blending reads one set as both sides of it, at a fraction of zero: the lit
        // shader then needs no second form without the blend, and a draw with no records of its own reads
        // the engine's one identity record as both.
        var from = mesh.Cells.Cells?.Buffer ?? _oneIdentityCell;
        pipeline.Draw(commands, pass, mesh.Version.Vertices, mesh.Version.Indices, _meshBuffer,
            (uint)meshes, (uint)(after - batch), colour, light, from,
            mesh.Cells.BlendedWith?.Buffer ?? from, mesh.Cells.Blend, material.Texture, _nearest);
        return after;
    }

    private bool SameMesh(int item, in MeshDraw first)
    {
        if (_kinds[item] != (byte)DrawnKind.Mesh)
        {
            return false;
        }

        ref readonly var next = ref _meshes[_slots[item]];
        return next.Version == first.Version && next.Material == first.Material
            && next.Cells == first.Cells && next.Opaque == first.Opaque;
    }
}
