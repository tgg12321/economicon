// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using SDL;
using static SDL.SDL3;

namespace Economicon.Render;

internal sealed unsafe partial class SpriteQueue
{
    // Each stable sort entry addresses either a sprite or the complement of a mesh index.
    // Both streams stay dense even when every pair of neighbours changes pipeline.
    private readonly int[] _slots;
    private readonly MeshDraw[] _meshes;
    private readonly MeshInstance[] _sorted;
    private readonly MeshPipeline _opaque;
    private readonly MeshPipeline _transparent;
    private readonly MeshPipeline _textured;
    private readonly MeshBuffer<MeshInstance> _meshBuffer;
    private SDL_GPUGraphicsPipeline* _scene;
    private int _meshCount;

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct MeshDraw(MeshVersion Version, MeshMaterial Material, bool Opaque, MeshInstance Instance);

    private static Vector4 Colour(Rgba c) => new Vector4(c.Red, c.Green, c.Blue, c.Alpha) / 255f;

    internal void Add(MeshVersion version, MeshMaterial material, Matrix4x4 transform, Rgba tint, int key)
    {
        if (_meshCount == _meshes.Length)
        {
            throw new InvalidOperationException($"A frame holds at most {_meshes.Length} mesh instances.");
        }

        var opaque = material.Texture is null && material.Opacity == 1 &&
            tint.Alpha == 255 && material.Colour.Alpha == 255;
        _meshes[_meshCount] = new MeshDraw(version, material, opaque, new MeshInstance(transform, Colour(tint)));
        _slots[_count + _meshCount] = ~_meshCount;
        _keys[_count + _meshCount] = KeyOf(RenderPass.Scene, key);
        _itemsPerPass[(int)RenderPass.Scene]++;
        _meshCount++;
    }

    private void UploadMeshes(SDL_GPUCommandBuffer* commands)
    {
        var next = 0;
        foreach (var index in _order.Drawn)
        {
            var slot = _slots[index];
            if (slot < 0)
            {
                _sorted[next++] = _meshes[~slot].Instance;
            }
        }

        _meshBuffer.Upload(commands, _sorted.AsSpan(0, next));
    }

    internal PassReport Draw(
        SDL_GPURenderPass* pass, SDL_GPUCommandBuffer* commands, RenderPass which, Vector4 worldToClip)
    {
        var (first, end) = _order.Of(which);
        var drawn = _order.Drawn;
        var batches = 0;
        var meshBatches = 0;
        var meshes = 0;
        // All meshes belong to Scene, the first nonempty pass.
        var sprite = which > RenderPass.Scene ? first - _meshCount : first;
        var bindSprites = true;
        var batch = first;
        while (batch < end)
        {
            var slot = _slots[drawn[batch]];
            var after = batch + 1;
            if (slot < 0)
            {
                after = DrawMesh(commands, pass, drawn, batch, end, meshes);
                meshes += after - batch;
                meshBatches++;
                bindSprites = true;
            }
            else
            {
                if (bindSprites)
                {
                    _bindTicks += BindSprites(pass, commands, which, worldToClip);
                    bindSprites = false;
                }

                var batched = _batchedBy[slot];
                while (after < end && _slots[drawn[after]] >= 0 && SharesABatchWith(_batchedBy[_slots[drawn[after]]], batched))
                {
                    after++;
                }

                _drawCallTicks += DrawBatch(pass, batched, sprite, after - batch);
                sprite += after - batch;
            }

            batch = after;
            batches++;
        }

        return new PassReport(which, batches, batches, end - first - meshes)
        {
            MeshInstancesDrawn = meshes,
            MeshBatches = meshBatches,
            MeshDrawCalls = meshBatches,
        };
    }

    private long BindSprites(
        SDL_GPURenderPass* pass, SDL_GPUCommandBuffer* commands, RenderPass which, Vector4 worldToClip)
    {
        var binding = Stopwatch.GetTimestamp();
        SDL_BindGPUGraphicsPipeline(pass, which == RenderPass.Scene ? _scene : _pipeline);
        SDL_PushGPUVertexUniformData(commands, 0, (nint)(&worldToClip), (uint)sizeof(Vector4));
        return Stopwatch.GetTimestamp() - binding;
    }

    private int DrawMesh(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, ReadOnlySpan<int> drawn,
        int batch, int end, int meshes)
    {
        var after = batch + 1;
        ref readonly var mesh = ref _meshes[~_slots[drawn[batch]]];
        while (after < end && SameMesh(_slots[drawn[after]], mesh))
        {
            after++;
        }

        var material = mesh.Material;
        var pipeline = material.Texture is not null ? _textured : mesh.Opaque ? _opaque : _transparent;
        var colour = Colour(material.Colour) * material.Opacity;
        pipeline.Draw(commands, pass, mesh.Version.Vertices, mesh.Version.Indices, _meshBuffer,
            (uint)meshes, (uint)(after - batch), colour, material.Texture, _nearest);
        return after;
    }

    private bool SameMesh(int slot, in MeshDraw first)
    {
        if (slot >= 0)
        {
            return false;
        }

        ref readonly var next = ref _meshes[~slot];
        return next.Version == first.Version && next.Material == first.Material && next.Opaque == first.Opaque;
    }
}
