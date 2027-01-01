// SPDX-License-Identifier: AGPL-3.0-only

using System.Numerics;
using SDL;
using static SDL.SDL3;

namespace Mercator.Render;

internal sealed unsafe partial class SpriteQueue
{
    private const int NoValues = -1;

    private readonly MeshMaterial[] _skies = new MeshMaterial[Renderer.MostViews];
    private readonly int[] _skyValues = new int[Renderer.MostViews];
    private readonly nint[] _samplers = new nint[SamplerChoice.Count];

    // Draws given the same unchanged parameters share one copy of their values, and so one draw call.
    private ShaderDraw[] _values = [];
    private int _valuesHeld;
    private long _valuesFrame = 1;

    private MeshBuffer<MeshVertex>? _skyVertices;
    private MeshBuffer<MeshInstance>? _skyInstances;
    private uint _viewsWithSkies;
    private uint _viewsWithShaders;
    private MeshPipeline? _boundPipeline;
    private int _boundValues;

    internal bool ViewDrawsShaders => (_viewsWithShaders & (1u << _view)) != 0;

    internal void PrepareShaders()
    {
        if (_skyInstances is not null)
        {
            return;
        }

        _values = new ShaderDraw[_meshes.Length + Renderer.MostViews];
        for (var at = 0; at < SamplerChoice.Count; at++)
        {
            _samplers[at] = (nint)CreateSampler(SamplerChoice.At(at));
        }

        _skyVertices = new MeshBuffer<MeshVertex>(_app, 3);
        _skyInstances = new MeshBuffer<MeshInstance>(_app, Renderer.MostViews);
    }

    internal void Sky(in MeshMaterial material)
    {
        if (SkyOf(_view) is not null)
        {
            throw new InvalidOperationException("A view has one sky.");
        }

        _skies[_view] = material;
        _skyValues[_view] = Hold(material.Parameters!);
        _viewsWithSkies |= 1u << _view;
    }

    internal PackShader? SkyOf(int view) => _skies[view].Parameters?.Program;

    private int Hold(ShaderParameters parameters)
    {
        _viewsWithShaders |= 1u << _view;
        if (parameters.HeldInFrame != _valuesFrame)
        {
            _values[_valuesHeld] = parameters.Values;
            parameters.HeldInFrame = _valuesFrame;
            parameters.HeldAt = _valuesHeld++;
        }

        return parameters.HeldAt;
    }

    internal void UploadSkies(SDL_GPUCommandBuffer* commands)
    {
        if (_viewsWithSkies == 0)
        {
            return;
        }

        _skyVertices!.Upload(commands,
        [
            new(new Vector3(-1, -1, 1), default, Vector2.UnitY, 0),
            new(new Vector3(3, -1, 1), default, new Vector2(2, 1), 0),
            new(new Vector3(-1, 3, 1), default, new Vector2(0, -1), 0),
        ]);
        Span<MeshInstance> skies = stackalloc MeshInstance[_view + 1];
        for (var view = 0; view < skies.Length; view++)
        {
            skies[view] = new MeshInstance(
                Matrix4x4.Identity, _skies[view].Light, ModelToWorld.Of(Matrix4x4.Identity));
        }

        _skyInstances!.Upload(commands, skies);
    }

    private void DrawSky(SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, int view, in ShaderView seen)
    {
        var shader = SkyOf(view)!;
        BindPack(commands, pass, shader.Pipeline(solid: false, _isBright), shader, _skyValues[view], seen, firstInView: true);
        MeshPipeline.DrawPack(pass, _skyVertices!, null, _skyInstances!, (uint)view, 1, null);
    }

    private void BindPack(
        SDL_GPUCommandBuffer* commands, SDL_GPURenderPass* pass, MeshPipeline pipeline, PackShader shader, int values,
        in ShaderView seen, bool firstInView)
    {
        if (firstInView)
        {
            MeshPipeline.PushView(commands, seen);
        }

        if (firstInView || _boundPipeline != pipeline)
        {
            pipeline.Bind(pass);
            _boundPipeline = pipeline;
        }

        if (firstInView || _boundValues != values)
        {
            MeshPipeline.PushValues(commands, pass, ref _values[values], shader, _samplers);
            _boundValues = values;
        }
    }

    private void DisposeShaders()
    {
        _skyInstances?.Dispose();
        _skyVertices?.Dispose();
        foreach (ref var sampler in _samplers.AsSpan())
        {
            if (sampler != 0)
            {
                SDL_ReleaseGPUSampler(_app.Device, (SDL_GPUSampler*)sampler);
                sampler = 0;
            }
        }
    }

    private void ResetShaders()
    {
        if (_viewsWithShaders == 0)
        {
            return;
        }

        _skies.AsSpan().Clear();
        _values.AsSpan(0, _valuesHeld).Clear();
        _valuesHeld = 0;
        _valuesFrame++;
        _viewsWithSkies = 0;
        _viewsWithShaders = 0;
    }
}
