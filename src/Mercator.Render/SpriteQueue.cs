// SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using Mercator.Platform;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

/// <summary>
/// The sprites one frame was given, and the GPU objects that draw them: the engine's sprite pipeline, a
/// sampler for each filter, and the buffers a frame's sprite records are written into. Everything is made
/// once, at the size whoever created the renderer asked for, so a frame allocates nothing.
/// </summary>
internal sealed unsafe partial class SpriteQueue : IDisposable
{
    // The passes of RenderPass, which a frame runs in the order they are declared.
    internal const int PassCount = (int)RenderPass.Ui + 1;

    // The kinds of DrawnKind, one stream of records each.
    private const int DrawnKinds = (int)DrawnKind.Line + 1;

    private const string VertexShader = "Sprite.vert";
    private const string FragmentShader = "Sprite.frag";

    // Four corners of a triangle strip, taken from the vertex's own number in the shader.
    private const uint CornersPerSprite = 4;

    private readonly App _app;
    private readonly SDL_GPUTextureFormat _depthFormat;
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

    // What each of the frame's ordered items is and where in its own stream it sits, so one sort can order
    // sprites, meshes and lines together and the pass that draws them knows which pipeline each needs. The
    // place each record lands in its GPU buffer is filled while the frame's records are gathered, so the
    // drawing does not have to count the items of each kind as it goes.
    private readonly byte[] _kinds;
    private readonly int[] _places;

    // The clip each pass is drawing under, as its four edges rather than a rectangle, because every sprite is
    // tested against them (the draw list measured the same thing in T5). A pass that was given no clip holds
    // the widest edges there are, so the test a sprite passes is the same one either way and the uncut path
    // needs no flag of its own.
    private readonly float[] _clipLeft = new float[PassCount];
    private readonly float[] _clipTop = new float[PassCount];
    private readonly float[] _clipRight = new float[PassCount];
    private readonly float[] _clipBottom = new float[PassCount];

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
    internal SpriteQueue(
        App app, SDL_GPUTextureFormat depthFormat, int spritesPerFrame, int meshesPerFrame = 1, int lineSegmentsPerFrame = 1)
    {
        _app = app;
        _depthFormat = depthFormat;
        _capacity = spritesPerFrame;
        _records = new SpriteInstance[spritesPerFrame];
        _batchedBy = new Batched[spritesPerFrame];
        _keys = new ulong[checked(spritesPerFrame + meshesPerFrame + lineSegmentsPerFrame)];
        _slots = new int[_keys.Length];
        _kinds = new byte[_keys.Length];
        _places = new int[_keys.Length];
        _order = new SpriteOrder(_keys.Length);
        _meshes = new MeshDraw[meshesPerFrame];
        _sorted = new MeshInstance[meshesPerFrame];
        _lines = new LineInstance[lineSegmentsPerFrame];
        _lineRuns = new LineRun[lineSegmentsPerFrame];
        ClipNothing();

        try
        {
            _pipeline = CreatePipeline(false);
            _scene = CreatePipeline(true);
            _linePipeline = CreateLinePipeline(false);
            _sceneLines = CreateLinePipeline(true);
            CreateLineBuffers(lineSegmentsPerFrame);
            _opaque = new MeshPipeline(app, depthFormat, MeshShading.Solid, opaque: true);
            _transparent = new MeshPipeline(app, depthFormat, MeshShading.Solid, opaque: false);
            _textured = new MeshPipeline(app, depthFormat, MeshShading.Textured, opaque: false);
            _litOpaque = new MeshPipeline(app, depthFormat, MeshShading.Lit, opaque: true);
            _litTransparent = new MeshPipeline(app, depthFormat, MeshShading.Lit, opaque: false);
            _meshBuffer = new MeshBuffer<MeshInstance>(app, meshesPerFrame);
            _oneIdentityCell = new MeshBuffer<PackedCellRecord>(app, 1);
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

    /// <summary>Cuts the pass's later sprites to that rectangle, until the frame ends or it is given another.</summary>
    internal void ClipTo(RenderPass pass, in ClipRect clip)
    {
        var which = (int)pass;
        _clipLeft[which] = clip.Position.X;
        _clipTop[which] = clip.Position.Y;
        _clipRight[which] = clip.Position.X + clip.Size.X;
        _clipBottom[which] = clip.Position.Y + clip.Size.Y;
    }

    /// <summary>
    /// Takes one sprite for a pass, cut to the pass's clip. The caller has judged the pass, the texture and
    /// the sprite. A sprite the clip leaves nothing of is not taken.
    /// </summary>
    /// <exception cref="InvalidOperationException">The frame already holds as many sprites as it can.</exception>
    internal void Add(RenderPass pass, Texture texture, Material material, in Sprite sprite)
    {
        var which = (int)pass;
        var left = sprite.Position.X;
        var top = sprite.Position.Y;
        var right = left + sprite.Size.X;
        var bottom = top + sprite.Size.Y;
        if (right <= _clipLeft[which] || left >= _clipRight[which]
            || bottom <= _clipTop[which] || top >= _clipBottom[which])
        {
            return;
        }

        if (_count == _capacity)
        {
            throw new InvalidOperationException(
                $"A frame of this renderer draws at most {_capacity} sprites, which it already holds.");
        }

        // The record the GPU reads is built here, where the sprites are walked in the order they were given:
        // building it in the gather below instead meant touching a sprite twice, the second time out of
        // order (progress.md, T8).
        ref var record = ref _records[_count];
        if (left >= _clipLeft[which] && top >= _clipTop[which]
            && right <= _clipRight[which] && bottom <= _clipBottom[which])
        {
            record.Take(sprite, texture);
        }
        else
        {
            record = SpriteInstance.CutTo(
                sprite, texture, _clipLeft[which], _clipTop[which], _clipRight[which], _clipBottom[which]);
        }

        _batchedBy[_count] = new Batched(texture, material);
        _kinds[Items] = (byte)DrawnKind.Sprite;
        _slots[Items] = _count;
        _keys[Items] = KeyOf(pass, sprite.SortKey);
        _itemsPerPass[which]++;
        _count++;
    }

    // How many items the frame holds across every kind, which is where the next one's order entry goes.
    private int Items => _count + _meshCount + _lineRunCount;

    /// <summary>Whether the frame holds anything for this pass to draw.</summary>
    internal bool Draws(RenderPass pass) =>
        _itemsPerPass[(int)pass] != 0 || (pass == RenderPass.Scene && _sky.Parameters is not null);

    // What a sprite is ordered by: its pass above its sort key, so one sort puts the frame's passes in the
    // order RenderPass declares them and the sprites of each pass from the lowest key to the highest. The
    // key's sign bit is flipped, so a negative key is drawn before a positive one rather than after it.
    private static ulong KeyOf(RenderPass pass, int sortKey) =>
        ((ulong)(uint)pass << 32) | ((uint)sortKey ^ 0x8000_0000u);

    /// <summary>Reads the SDL time this frame's draws spent and starts the next frame's count.</summary>
    internal (long Bind, long DrawCalls, long Primitives) TakeDrawTicks()
    {
        var spent = (_bindTicks, _drawCallTicks, _primitiveTicks);
        _bindTicks = 0;
        _drawCallTicks = 0;
        _primitiveTicks = 0;
        return spent;
    }

    /// <summary>
    /// Gathers the frame's items into the streams the GPU reads, pass by pass, and sends each stream in one
    /// copy pass before any of the frame's drawing.
    /// </summary>
    /// <exception cref="PlatformException">SDL could not map or upload one of the frame's streams.</exception>
    internal void Upload(SDL_GPUCommandBuffer* commands)
    {
        _order.Take(_keys.AsSpan(0, Items), _itemsPerPass);
        GatherEveryStream();
        SendTheIdentityCellOnce(commands);
        if (_meshCount != 0)
        {
            _meshBuffer.Upload(commands, _sorted.AsSpan(0, _meshCount));
        }

        if (_lineCount != 0)
        {
            CopyLines(commands);
        }

        if (_count != 0)
        {
            CopySprites(commands);
        }
    }

    // One walk over the drawing order writes every item's record into its own stream, in that order, and
    // where in the stream it landed: neighbouring items of one kind occupy a run of that stream and one draw
    // call reads the run. The streams and the places used to take a walk each, which read every item's kind
    // and slot again; over a frame-load frame's 130,130 items a walk is about 60 us (progress.md, T16).
    private void GatherEveryStream()
    {
        var sprites = _count == 0 ? default : MapSprites();
        var lines = _lineCount == 0 ? default : MapLines();
        Span<int> next = stackalloc int[DrawnKinds];
        var drawn = _order.Drawn;
        for (var position = 0; position < drawn.Length; position++)
        {
            var index = drawn[position];
            var kind = (DrawnKind)_kinds[index];
            var place = next[(int)kind];
            _places[position] = place;
            var slot = _slots[index];
            var records = 1;
            switch (kind)
            {
                case DrawnKind.Sprite:
                    sprites[place] = _records[slot];
                    break;
                case DrawnKind.Mesh:
                    _sorted[place] = _meshes[slot].Instance;
                    break;
                default:
                    var run = _lineRuns[slot];
                    _lines.AsSpan(run.First, run.Segments).CopyTo(lines[place..]);
                    records = run.Segments;
                    break;
            }

            next[(int)kind] += records;
        }

        if (_lineCount != 0)
        {
            SDL_UnmapGPUTransferBuffer(_app.Device, _lineStaging);
        }

        if (_count != 0)
        {
            SDL_UnmapGPUTransferBuffer(_app.Device, _staging);
        }
    }

    // A submitted copy can still read staging, and earlier draws can still read instances. Cycle both
    // writes. Each frame replaces the entire prefix that its draws will read.
    private Span<SpriteInstance> MapSprites()
    {
        var mapped = SDL_MapGPUTransferBuffer(_app.Device, _staging, cycle: true);
        return mapped == 0
            ? throw GpuCommands.Failure("map the frame's sprite buffer")
            : new Span<SpriteInstance>((void*)mapped, _count);
    }

    private void CopySprites(SDL_GPUCommandBuffer* commands)
    {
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

    /// <summary>Forgets the frame's sprites and clips, so the next frame starts empty and cuts nothing.</summary>
    internal void Reset()
    {
        ResetShaders();
        _meshes.AsSpan(0, _meshCount).Clear();
        _meshCount = 0;
        _lineCount = 0;
        _lineRunCount = 0;
        _count = 0;
        _itemsPerPass.AsSpan().Clear();
        ClipNothing();
    }

    // Edges no sprite can lie outside, so a pass nobody clipped cuts nothing. Half of float.MaxValue, because
    // a sprite's own right edge is its position plus its size and the sum must not reach infinity.
    private void ClipNothing()
    {
        _clipLeft.AsSpan().Fill(-float.MaxValue / 2);
        _clipTop.AsSpan().Fill(-float.MaxValue / 2);
        _clipRight.AsSpan().Fill(float.MaxValue / 2);
        _clipBottom.AsSpan().Fill(float.MaxValue / 2);
    }

    public void Dispose()
    {
        DisposeSky();
        DisposeLines();
        _meshBuffer?.Dispose();
        _oneIdentityCell?.Dispose();
        _opaque?.Dispose();
        _textured?.Dispose();
        _transparent?.Dispose();
        _litOpaque?.Dispose();
        _litTransparent?.Dispose();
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
}
